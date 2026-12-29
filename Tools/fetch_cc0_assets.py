#!/usr/bin/env python3
"""Fetch CC0 / permissively licensed assets into Assets/_RawDownloads/ with provenance.
Standard library only, Python 3.8+.

  search  polyhaven --type textures|hdris|models [--query rust] [--limit 20]
  get     polyhaven <id> [--res 1k] [--format jpg|png|hdr|exr|fbx|gltf] [--dry-run]
  search  freesound --query "car crash" [--limit 10]          (needs FREESOUND_API_KEY; CC0 results only)
  get     freesound <sound-id> [--dry-run]                    (downloads the HQ OGG preview)
  get     url <https://...file-or-zip> --name N --license CC0-1.0 --author A --source-page URL [--dry-run]
          (use for Kenney.nl, OpenGameArt etc.; you must state the license and where you found it)
  ledger                                                       (print what has been downloaded)

Poly Haven has NO audio. Audio comes from Freesound (CC0 filter) or `get url` (e.g. Kenney packs).
Every download writes <asset>/import.json (provenance + Unity import hints) and appends to
Assets/_RawDownloads/ledger.json. Downloads are gitignored except the ledger: promote an asset into
Assets/_Project/... deliberately, then commit it.
Allowed licenses: CC0-1.0, MIT, Apache-2.0, Unlicense, 0BSD. Anything else needs --allow-license.
"""
import argparse
import datetime
import hashlib
import json
import os
import sys
import urllib.error
import urllib.parse
import urllib.request
import zipfile
from pathlib import Path
from typing import Dict, List, Optional, Tuple

ROOT = Path(__file__).resolve().parent.parent
RAW = ROOT / "Assets" / "_RawDownloads"
UA = {"User-Agent": "fragile-cargo-asset-fetch/1.0 (open-source game prototype)"}
ALLOWED = {"CC0-1.0", "MIT", "Apache-2.0", "Unlicense", "0BSD"}
PH = "https://api.polyhaven.com"

UNITY_HINTS = {
    "nor_gl": {"textureType": "NormalMap"}, "nor_dx": {"textureType": "NormalMap", "note": "DirectX Y-; prefer nor_gl"},
    "Diffuse": {"sRGB": True}, "diff": {"sRGB": True},
    "Rough": {"sRGB": False}, "rough": {"sRGB": False}, "AO": {"sRGB": False}, "ao": {"sRGB": False},
    "Displacement": {"sRGB": False}, "disp": {"sRGB": False}, "arm": {"sRGB": False, "note": "R=AO G=Rough B=Metal"},
    "Metal": {"sRGB": False}, "metal": {"sRGB": False},
}


def http_json(url: str) -> dict:
    req = urllib.request.Request(url, headers=UA)
    with urllib.request.urlopen(req, timeout=60) as r:
        return json.loads(r.read().decode("utf-8"))


def http_size(url: str) -> Optional[int]:
    try:
        req = urllib.request.Request(url, headers=UA, method="HEAD")
        with urllib.request.urlopen(req, timeout=30) as r:
            v = r.headers.get("Content-Length")
            return int(v) if v else None
    except (urllib.error.URLError, ValueError):
        return None


def download(url: str, dest: Path, md5: Optional[str] = None) -> Tuple[str, int]:
    dest.parent.mkdir(parents=True, exist_ok=True)
    req = urllib.request.Request(url, headers=UA)
    s, m, n = hashlib.sha256(), hashlib.md5(), 0
    with urllib.request.urlopen(req, timeout=120) as r, open(str(dest), "wb") as f:
        for chunk in iter(lambda: r.read(1 << 20), b""):
            s.update(chunk)
            m.update(chunk)
            f.write(chunk)
            n += len(chunk)
    if md5 and m.hexdigest() != md5:
        dest.unlink()
        raise RuntimeError("md5 mismatch for %s" % url)
    return s.hexdigest(), n


def safe_name(s: str) -> str:
    return "".join(c if c.isalnum() or c in "-_." else "_" for c in s).strip("._") or "asset"


def check_license(lic: str, allow: List[str]):
    if lic not in ALLOWED and lic not in allow:
        sys.exit("Refusing license %r. Allowed: %s (override with --allow-license %s)" % (
            lic, ", ".join(sorted(ALLOWED)), lic))


def record(source: str, asset_id: str, folder: Path, meta: dict, files: List[dict]):
    meta = dict(meta)
    meta.update({"source": source, "id": asset_id, "retrieved": datetime.date.today().isoformat(),
                 "files": files, "promoted_to": None})
    (folder / "import.json").write_text(json.dumps(meta, indent=2) + "\n")
    ledger = RAW / "ledger.json"
    data = json.loads(ledger.read_text()) if ledger.exists() else {"assets": []}
    data["assets"] = [a for a in data["assets"] if not (a["source"] == source and a["id"] == asset_id)]
    data["assets"].append({k: meta.get(k) for k in ("source", "id", "name", "license", "authors", "source_page", "retrieved")})
    ledger.write_text(json.dumps(data, indent=2) + "\n")


def pick(d: dict, want: str) -> Optional[str]:
    """Pick a key like '1k' from a dict, falling back to the nearest lower resolution, then any."""
    if want in d:
        return want
    order = sorted((k for k in d if k[:-1].isdigit() and k.endswith("k")), key=lambda k: int(k[:-1]))
    lower = [k for k in order if int(k[:-1]) <= int(want[:-1])] if want[:-1].isdigit() else []
    return (lower or order or list(d))[-1] if (lower or order or d) else None


# ---------------------------------------------------------------- Poly Haven
def ph_search(a):
    t = {"textures": "textures", "hdris": "hdris", "models": "models"}[a.type]
    items = http_json("%s/assets?t=%s" % (PH, t))
    q = (a.query or "").lower()
    rows = []
    for aid, info in items.items():
        hay = " ".join([aid, info.get("name", "")] + info.get("tags", []) + info.get("categories", [])).lower()
        if q in hay:
            rows.append((aid, info.get("name", ""), ",".join(info.get("categories", [])[:3])))
    for r in sorted(rows)[:a.limit]:
        print("%-28s %-30s %s" % r)
    print("(%d matches, showing up to %d) license: CC0" % (len(rows), a.limit))


def ph_collect(files: dict, kind: int, res: str, fmt: Optional[str]) -> List[Tuple[str, dict]]:
    """Return [(relative_path, {url,md5,size})]. kind: 0 hdri, 1 texture, 2 model."""
    out = []  # type: List[Tuple[str, dict]]
    if kind == 0:
        r = pick(files["hdri"], res)
        f = fmt if fmt in files["hdri"][r] else ("hdr" if "hdr" in files["hdri"][r] else list(files["hdri"][r])[0])
        leaf = files["hdri"][r][f]
        out.append(("%s.%s" % (r, f), leaf))
    elif kind == 1:
        skip = {"blend", "gltf", "mtlx", "usd"}
        for mapname, by_res in files.items():
            if mapname in skip or mapname == "nor_dx":
                continue
            r = pick(by_res, res)
            fm = by_res[r]
            f = fmt if fmt in fm else ("jpg" if "jpg" in fm else list(fm)[0])
            out.append(("%s_%s.%s" % (mapname, r, f), fm[f]))
    else:
        key = fmt if fmt in ("fbx", "gltf", "blend", "usd") else "fbx"
        by_res = files[key]
        r = pick(by_res, res)
        inner = by_res[r]
        f = key if key in inner else list(inner)[0]
        leaf = inner[f]
        out.append(("%s" % os.path.basename(leaf["url"]), leaf))
        for rel, inc in (leaf.get("include") or {}).items():
            out.append((rel, inc))
    return out


def ph_get(a):
    info = http_json("%s/info/%s" % (PH, a.id))
    files = http_json("%s/files/%s" % (PH, a.id))
    kind = int(info.get("type", 1))
    plan = ph_collect(files, kind, a.res, a.format)
    total = 0
    for rel, leaf in plan:
        total += leaf.get("size") or 0
    print("Poly Haven %s '%s' (CC0): %d files, %.1f MB" % (["hdri", "texture", "model"][kind], a.id, len(plan), total / 1e6))
    for rel, leaf in plan:
        print("  %-40s %8.2f MB" % (rel, (leaf.get("size") or 0) / 1e6))
    if a.dry_run:
        return
    folder = RAW / "polyhaven" / safe_name(a.id)
    out = []
    for rel, leaf in plan:
        sha, n = download(leaf["url"], folder / rel, leaf.get("md5"))
        out.append({"path": rel, "sha256": sha, "bytes": n, "unity": UNITY_HINTS.get(rel.split("_")[0], {})})
    record("polyhaven", a.id, folder, {
        "name": info.get("name", a.id), "license": "CC0-1.0",
        "authors": list((info.get("authors") or {}).keys()),
        "source_page": "https://polyhaven.com/a/%s" % a.id,
        "kind": ["hdri", "texture", "model"][kind], "resolution": a.res,
        "unity_notes": {"model": "Import FBX with Scale Factor 1 (meters). Assign materials from the textures folder." if kind == 2 else None,
                        "hdri": "Import as Texture Shape: Cube (or use as Panoramic skybox)." if kind == 0 else None}}, out)
    print("Saved to %s" % folder.relative_to(ROOT))


# ---------------------------------------------------------------- Freesound
def fs_key() -> str:
    k = os.environ.get("FREESOUND_API_KEY")
    if not k:
        sys.exit("Set FREESOUND_API_KEY (free key: https://freesound.org/apiv2/apply). Poly Haven has no audio.")
    return k


def fs_search(a):
    qs = urllib.parse.urlencode({
        "query": a.query, "filter": 'license:"Creative Commons 0"', "page_size": a.limit,
        "fields": "id,name,username,duration,url", "token": fs_key()})
    for s in http_json("https://freesound.org/apiv2/search/text/?" + qs).get("results", []):
        print("%-10s %5.1fs  %-40s by %s" % (s["id"], s.get("duration", 0), s["name"][:40], s["username"]))


def fs_get(a):
    s = http_json("https://freesound.org/apiv2/sounds/%s/?%s" % (
        a.id, urllib.parse.urlencode({"token": fs_key(), "fields": "id,name,username,license,url,previews,duration"})))
    if "publicdomain/zero" not in s.get("license", ""):
        sys.exit("Sound %s is not CC0 (%s); refusing." % (a.id, s.get("license")))
    url = s["previews"]["preview-hq-ogg"]
    print("Freesound %s '%s' by %s (CC0), %.1fs, HQ OGG preview" % (a.id, s["name"], s["username"], s.get("duration", 0)))
    if a.dry_run:
        return
    folder = RAW / "freesound" / safe_name(str(a.id))
    sha, n = download(url, folder / (safe_name(s["name"]) + ".ogg"))
    record("freesound", str(a.id), folder, {
        "name": s["name"], "license": "CC0-1.0", "authors": [s["username"]], "source_page": s["url"],
        "kind": "audio", "unity_notes": {"audio": "Preview-quality OGG: fine for prototyping. Set Load Type per length; mono for 3D one-shots."}},
        [{"path": safe_name(s["name"]) + ".ogg", "sha256": sha, "bytes": n}])
    print("Saved to %s" % folder.relative_to(ROOT))


# ---------------------------------------------------------------- Generic URL
def url_get(a):
    check_license(a.license, a.allow_license)
    size = http_size(a.url)
    print("URL asset '%s' (%s) by %s: %s" % (a.name, a.license, a.author, ("%.1f MB" % (size / 1e6)) if size else "size unknown"))
    if a.dry_run:
        return
    folder = RAW / "url" / safe_name(a.name)
    fname = safe_name(os.path.basename(urllib.parse.urlparse(a.url).path) or "download")
    sha, n = download(a.url, folder / fname)
    files = [{"path": fname, "sha256": sha, "bytes": n}]
    if fname.lower().endswith(".zip"):
        with zipfile.ZipFile(str(folder / fname)) as zf:
            for info in zf.infolist():
                p = Path(info.filename)
                if p.is_absolute() or ".." in p.parts:
                    raise RuntimeError("Unsafe path in archive: %s" % info.filename)
            zf.extractall(str(folder / "extracted"))
        (folder / fname).unlink()
        files = [{"path": "extracted/" + str(p.relative_to(folder / "extracted"))} for p in sorted((folder / "extracted").rglob("*")) if p.is_file()]
    record("url", safe_name(a.name), folder, {
        "name": a.name, "license": a.license, "authors": [a.author], "source_page": a.source_page, "download_url": a.url,
        "kind": "pack"}, files)
    print("Saved to %s" % folder.relative_to(ROOT))


def ledger(_a):
    f = RAW / "ledger.json"
    if not f.exists():
        print("No downloads yet.")
        return
    for e in json.loads(f.read_text())["assets"]:
        print("%-10s %-28s %-9s %s  (%s)" % (e["source"], e["id"], e["license"], ",".join(e.get("authors") or []), e["source_page"]))


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    sub = ap.add_subparsers(dest="cmd", required=True)
    s = sub.add_parser("search")
    s.add_argument("source", choices=["polyhaven", "freesound"])
    s.add_argument("--type", default="textures", choices=["textures", "hdris", "models"])
    s.add_argument("--query", default="")
    s.add_argument("--limit", type=int, default=20)
    g = sub.add_parser("get")
    gs = g.add_subparsers(dest="source", required=True)
    p = gs.add_parser("polyhaven")
    p.add_argument("id")
    p.add_argument("--res", default="1k")
    p.add_argument("--format")
    p.add_argument("--dry-run", action="store_true")
    f = gs.add_parser("freesound")
    f.add_argument("id")
    f.add_argument("--dry-run", action="store_true")
    u = gs.add_parser("url")
    u.add_argument("url")
    u.add_argument("--name", required=True)
    u.add_argument("--license", required=True)
    u.add_argument("--author", required=True)
    u.add_argument("--source-page", required=True)
    u.add_argument("--allow-license", action="append", default=[])
    u.add_argument("--dry-run", action="store_true")
    sub.add_parser("ledger")
    a = ap.parse_args()
    try:
        if a.cmd == "search":
            (ph_search if a.source == "polyhaven" else fs_search)(a)
        elif a.cmd == "get":
            {"polyhaven": ph_get, "freesound": fs_get, "url": url_get}[a.source](a)
        else:
            ledger(a)
    except urllib.error.HTTPError as e:
        sys.exit("HTTP %s from %s" % (e.code, e.url))
    except urllib.error.URLError as e:
        sys.exit("Network error: %s" % e.reason)
    return 0


if __name__ == "__main__":
    sys.exit(main())
