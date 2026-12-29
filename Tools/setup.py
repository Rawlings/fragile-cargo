#!/usr/bin/env python3
"""One-command project setup after a fresh clone. Standard library only, Python 3.8+.

  python3 Tools/setup.py          install everything, then print a status report
  python3 Tools/setup.py --check  report only; change nothing
  python3 Tools/setup.py --pin    (maintainers) fill in missing sha256 values in thirdparty.lock.json

What it does:
  1. Verifies git, git-lfs, Python and the pinned Unity editor, and tells you what is missing.
  2. Downloads pinned third-party code (Facepunch.Steamworks, FishyFacepunch) into Assets/ThirdParty/,
     verifying SHA-256, and generates the FishyFacepunch assembly definition.
  3. Registers the UnityYAMLMerge git merge driver (local repo config only).
It never installs software outside this repository.
"""
import argparse
import hashlib
import json
import shutil
import subprocess
import sys
import tempfile
import urllib.request
import zipfile
from pathlib import Path

import unity_common as uc

LOCK = Path(__file__).resolve().parent / "thirdparty.lock.json"
THIRD = uc.PROJECT_ROOT / "Assets" / "ThirdParty"
UA = {"User-Agent": "fragile-cargo-setup/1.0"}


def sh(cmd):
    try:
        return subprocess.run(cmd, stdout=subprocess.PIPE, stderr=subprocess.STDOUT,
                              universal_newlines=True, timeout=30).stdout.strip()
    except (OSError, subprocess.SubprocessError):
        return None


def download(url, dest):
    req = urllib.request.Request(url, headers=UA)
    h = hashlib.sha256()
    with urllib.request.urlopen(req, timeout=120) as r, open(str(dest), "wb") as f:
        for chunk in iter(lambda: r.read(1 << 20), b""):
            h.update(chunk)
            f.write(chunk)
    return h.hexdigest()


def safe_members(zf):
    for info in zf.infolist():
        p = Path(info.filename)
        if p.is_absolute() or ".." in p.parts:
            raise RuntimeError("Unsafe path in archive: %s" % info.filename)
        yield info


def extract_subtree(zf, prefix, dest, include=None):
    """Extract members under `prefix` into `dest`, dropping the prefix. include(relpath)->bool filters."""
    n = 0
    for info in safe_members(zf):
        if info.is_dir() or not info.filename.startswith(prefix):
            continue
        rel = info.filename[len(prefix):]
        if include and not include(rel):
            continue
        out = dest / rel
        out.parent.mkdir(parents=True, exist_ok=True)
        with zf.open(info) as src, open(str(out), "wb") as dst:
            shutil.copyfileobj(src, dst)
        n += 1
    return n


def fetch(entry, tmp):
    z = tmp / (entry["version"] + ".zip")
    digest = download(entry["url"], z)
    return z, digest


def install_facepunch(entry, tmp):
    z, digest = fetch(entry, tmp)
    if entry["sha256"] and digest != entry["sha256"]:
        raise RuntimeError("Facepunch.Steamworks checksum mismatch: got %s expected %s" % (digest, entry["sha256"]))
    dest = THIRD / "Facepunch.Steamworks"
    shutil.rmtree(str(dest), ignore_errors=True)
    wanted = ("Facepunch.Steamworks.Posix.dll", "Facepunch.Steamworks.Win64.dll",
              "redistributable_bin/osx/", "redistributable_bin/win64/steam_api64.dll")

    def include(rel):
        base = rel.replace("\\", "/")
        if base.endswith(".pdb") or base.endswith(".pdb.meta") or base.endswith(".lib") or base.endswith(".lib.meta"):
            return False
        return any(base.startswith(w) for w in wanted)

    with zipfile.ZipFile(str(z)) as zf:
        n = extract_subtree(zf, "Release/Unity/", dest, include)
    if n == 0:
        raise RuntimeError("Facepunch archive layout changed: nothing matched Release/Unity/")
    return digest


def install_fishy(entry, tmp):
    z, digest = fetch(entry, tmp)
    if entry["sha256"] and digest != entry["sha256"]:
        raise RuntimeError("FishyFacepunch checksum mismatch: got %s expected %s" % (digest, entry["sha256"]))
    dest = THIRD / "FishyFacepunch"
    shutil.rmtree(str(dest), ignore_errors=True)
    with zipfile.ZipFile(str(z)) as zf:
        top = zf.namelist()[0].split("/")[0]
        n = extract_subtree(zf, "%s/FishNet/Plugins/FishyFacepunch/" % top, dest)
    if n == 0:
        raise RuntimeError("FishyFacepunch archive layout changed")
    (dest / "FishyFacepunch.asmdef").write_text(json.dumps({
        "name": "FishyFacepunch",
        "rootNamespace": "FishNet.Transporting.FishyFacepunchPlugin",
        "references": ["FishNet.Runtime"],
        "includePlatforms": [], "excludePlatforms": [],
        "allowUnsafeCode": False, "overrideReferences": False, "precompiledReferences": [],
        "autoReferenced": False, "defineConstraints": [], "versionDefines": [], "noEngineReferences": False,
    }, indent=2) + "\n")
    return digest


def register_merge_driver():
    ed = uc.find_editor()
    if not ed:
        return "skipped (Unity editor not found)"
    # UnityYAMLMerge ships inside the editor install
    candidates = [ed.parent.parent / "Resources" / "UnityYAMLMerge",          # macOS: Unity.app/Contents/Resources
                  ed.parent / "Data" / "Tools" / "UnityYAMLMerge.exe",       # Windows: Editor/Data/Tools
                  ed.parent / "Data" / "Tools" / "UnityYAMLMerge"]           # Linux
    tool = next((c for c in candidates if c.exists()), None)
    if not tool:
        return "skipped (UnityYAMLMerge not found next to the editor)"
    sh(["git", "-C", str(uc.PROJECT_ROOT), "config", "merge.unityyamlmerge.name", "Unity SmartMerge"])
    sh(["git", "-C", str(uc.PROJECT_ROOT), "config", "merge.unityyamlmerge.driver",
        "'%s' merge -p %%O %%B %%A %%A" % tool])
    return "registered (%s)" % tool


def report():
    rows = []
    ok = True
    gv = sh(["git", "--version"])
    rows.append(("git", gv or "MISSING"))
    lfs = sh(["git", "lfs", "version"])
    if not lfs or "git-lfs" not in lfs:
        rows.append(("git-lfs", "MISSING -> install (macOS: `brew install git-lfs`, or https://git-lfs.com) then `git lfs install`. "
                                "Until then binary art/audio must NOT be committed."))
    else:
        rows.append(("git-lfs", lfs.splitlines()[0]))
        hooks = sh(["git", "-C", str(uc.PROJECT_ROOT), "config", "--get", "filter.lfs.clean"])
        if not hooks:
            rows.append(("git-lfs hooks", "run `git lfs install` once"))
    rows.append(("python", sys.version.split()[0]))
    try:
        ver = uc.project_version()
        ed = uc.find_editor(ver)
        rows.append(("unity %s" % ver, str(ed) if ed else "MISSING -> install via Unity Hub (or set UNITY_EDITOR)"))
        ok = ok and ed is not None
    except Exception as e:  # noqa: BLE001
        rows.append(("unity", "ERROR %s" % e))
        ok = False
    rows.append(("Assets/ThirdParty", "present" if THIRD.exists() else "MISSING -> run without --check"))
    ok = ok and THIRD.exists()
    for k, v in rows:
        print("  %-18s %s" % (k, v))
    return ok


def install_kenney(entry, tmp):
    """CC0 Kenney kit (visual props only): copies the listed FBX models, the colormap atlas and the licence into Assets/_Project/Art/Kenney/<pack>/ (gitignored)."""
    z, digest = fetch(entry, tmp)
    if entry["sha256"] and digest != entry["sha256"]:
        raise RuntimeError("Kenney %s checksum mismatch: got %s expected %s" % (entry["pack"], digest, entry["sha256"]))
    dest = uc.PROJECT_ROOT / "Assets" / "_Project" / "Art" / "Kenney" / entry["pack"]
    shutil.rmtree(str(dest), ignore_errors=True)
    wanted = set(m + ".fbx" for m in entry["models"]) | {"Textures/colormap.png"}
    with zipfile.ZipFile(str(z)) as zf:
        n = extract_subtree(zf, "Models/FBX format/", dest, lambda rel: rel in wanted)
        n += extract_subtree(zf, "", dest, lambda rel: rel == "License.txt")
    if n < len(wanted):
        raise RuntimeError("Kenney %s archive layout changed: only %d of %d files found" % (entry["pack"], n, len(wanted) + 1))
    return digest


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--check", action="store_true")
    ap.add_argument("--pin", action="store_true")
    args = ap.parse_args()

    lock = json.loads(LOCK.read_text())
    if args.check:
        print("Environment:")
        return 0 if report() else 1

    with tempfile.TemporaryDirectory() as t:
        tmp = Path(t)
        for key, installer in (("facepunch_steamworks", install_facepunch), ("fishyfacepunch", install_fishy),
                               ("kenney_car_kit", install_kenney), ("kenney_watercraft_kit", install_kenney)):
            entry = lock[key]
            if not args.pin and not entry["sha256"]:
                print("ERROR: %s has no pinned sha256. Run `python3 Tools/setup.py --pin` (maintainers) and commit the lock." % key)
                return 1
            print("Installing %s %s ..." % (key, entry["version"]))
            digest = installer(entry, tmp)
            if args.pin and not entry["sha256"]:
                entry["sha256"] = digest
                print("  pinned sha256 %s" % digest)
    if args.pin:
        LOCK.write_text(json.dumps(lock, indent=2) + "\n")
    print("Merge driver: %s" % register_merge_driver())
    print("\nEnvironment:")
    ok = report()
    print("\nNext: python3 Tools/unity_compile_check.py   then   python3 Tools/unity_test.py")
    return 0 if ok else 1


if __name__ == "__main__":
    sys.exit(main())
