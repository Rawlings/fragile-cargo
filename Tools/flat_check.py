#!/usr/bin/env python3
"""Fail on large flat pale areas in screenshots (opaque-particle squares, missing textures): python3 Tools/flat_check.py FILE_OR_DIR...
Each PNG is shrunk to 320 px wide (macOS sips), cut into 8x8 blocks; a block counts when it is bright and almost one colour. Exit 1 when such
blocks cover more than LIMIT of a frame. Sky, fog and water keep enough gradient/noise to stay under it. Skips quietly where sips is missing."""
import shutil, struct, subprocess, sys, tempfile
from pathlib import Path

BLOCK, SPREAD, BRIGHT, LIMIT = 8, 3, 190, 0.05


def flat_fraction(png, tmp):
    bmp = Path(tmp) / "s.bmp"
    subprocess.run(["sips", "--resampleWidth", "320", "-s", "format", "bmp", str(png), "--out", str(bmp)], check=True, capture_output=True)
    d = bmp.read_bytes()
    off, w, h, bpp = struct.unpack_from("<I", d, 10)[0], *struct.unpack_from("<ii", d, 18), struct.unpack_from("<H", d, 28)[0] // 8
    stride, h = (w * bpp + 3) & ~3, abs(h)
    hit = total = 0
    for by in range(0, h - BLOCK + 1, BLOCK):
        for bx in range(0, w - BLOCK + 1, BLOCK):
            rows = [d[off + y * stride + bx * bpp: off + y * stride + (bx + BLOCK) * bpp] for y in range(by, by + BLOCK)]
            ch = [b"".join(r[c::bpp] for r in rows) for c in range(3)]
            total += 1
            if all(max(c) - min(c) <= SPREAD for c in ch) and sum(min(c) for c in ch) >= 3 * BRIGHT:
                hit += 1
    return hit / max(1, total)


def check(paths):
    if not shutil.which("sips"):
        return []
    files = [f for p in map(Path, paths) for f in (sorted(p.glob("*.png")) if p.is_dir() else [p])]
    bad = []
    with tempfile.TemporaryDirectory() as tmp:
        for f in files:
            frac = flat_fraction(f, tmp)
            if frac > LIMIT:
                bad.append((f, frac))
    return bad


if __name__ == "__main__":
    bad = check(sys.argv[1:])
    for f, frac in bad:
        print("flat_check: FAIL %s: %.0f%% of the frame is a flat pale area" % (f, frac * 100))
    sys.exit(1 if bad else 0)
