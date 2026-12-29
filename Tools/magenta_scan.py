#!/usr/bin/env python3
"""Flag the Unity 'missing shader' pink in screenshots: python3 Tools/magenta_scan.py FILE_OR_DIR... [--limit N]
Counts pixels near (255,0,255) (R and B both >= 80 above G, R~B, G <= 130: fog-tinted error pink still passes; sand, sky and red crate paint do not) per PNG (macOS sips -> BMP, pure python, no PIL).
Exit 1 when any still has more than LIMIT (default 200) such pixels. Sky/haze/sunset never get that saturated; Unity's error shader always does.
Typical use: python3 Tools/magenta_scan.py Logs/tour Logs/look   (a few seconds per 20 stills)."""
import shutil, struct, subprocess, sys, tempfile
from pathlib import Path

LIMIT = 200


def count(png, tmp):
    bmp = Path(tmp) / "s.bmp"
    subprocess.run(["sips", "-s", "format", "bmp", str(png), "--out", str(bmp)], check=True, capture_output=True)
    d = bmp.read_bytes()
    off, w, h, bpp = struct.unpack_from("<I", d, 10)[0], *struct.unpack_from("<ii", d, 18), struct.unpack_from("<H", d, 28)[0] // 8
    stride, h = (w * bpp + 3) & ~3, abs(h)
    n = 0
    for y in range(h):
        row = d[off + y * stride: off + y * stride + w * bpp]
        b, g, r = row[0::bpp], row[1::bpp], row[2::bpp]   # BMP is BGR(A)
        for rr, gg, bb in zip(r, g, b):
            if rr - gg >= 80 and bb - gg >= 80 and abs(rr - bb) <= 45 and gg <= 130:
                n += 1
    return n


def scan(paths, limit=LIMIT):
    """Returns [(file, count)] for every still over the limit (empty when clean or sips is missing)."""
    if not shutil.which("sips"):
        return []
    files = [f for p in map(Path, paths) if p.exists() for f in (sorted(p.glob("*.png")) if p.is_dir() else [p])]
    bad = []
    with tempfile.TemporaryDirectory() as tmp:
        for f in files:
            n = count(f, tmp)
            print(f"magenta_scan: {f.name} {n}")
            if n > limit:
                bad.append((f, n))
    return bad


if __name__ == "__main__":
    args = [a for a in sys.argv[1:] if not a.startswith("--")]
    lim = int(sys.argv[sys.argv.index("--limit") + 1]) if "--limit" in sys.argv else LIMIT
    args = [a for a in args if a != str(lim)]
    bad = scan(args or ["Logs/tour"], lim)
    for f, n in bad:
        print(f"MAGENTA: {f} has {n} error-pink pixels (> {lim})")
    sys.exit(1 if bad else 0)
