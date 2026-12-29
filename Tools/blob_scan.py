#!/usr/bin/env python3
"""Hue-outlier scan for stills: python3 Tools/blob_scan.py FILE_OR_DIR... [--min N] [--list]
magenta_scan only catches pure Unity error pink; a tinted blend (a mirror/water plane with a wrong tint, a mesh with a stray material) slips through. This flags connected clusters
(8-neighbour, 2 px grid) of saturated violet/magenta (hue 270..330) or cyan (170..200) pixels, saturation > 0.5 and luma > 90, outside the HUD (top 70 px strip, minimap box top-right,
bottom hint bar). A cluster over --min pixels (default 300) fails. Natural water in the oasis/wadi is blue (hue 200..250) and does not match; teal-green foliage (hue < 170) neither.
Exit 1 when any still has a flagged cluster. Pure python (sips -> BMP), ~1 s per still."""
import colorsys, shutil, subprocess, sys, tempfile, struct
from pathlib import Path

MIN = 300
RANGES = ((270.0, 330.0), (170.0, 200.0))


def load(png, tmp):
    bmp = Path(tmp) / "b.bmp"
    subprocess.run(["sips", "-s", "format", "bmp", str(png), "--out", str(bmp)], check=True, capture_output=True)
    d = bmp.read_bytes()
    off, w, h, bpp = struct.unpack_from("<I", d, 10)[0], *struct.unpack_from("<ii", d, 18), struct.unpack_from("<H", d, 28)[0] // 8
    stride, flip = (w * bpp + 3) & ~3, h > 0
    h = abs(h)
    return d, off, w, h, bpp, stride, flip


def in_hud(x, y, w, h):
    s = w / 960.0
    if y < 70 * s and 390 * s < x < 570 * s: return True          # cargo bar
    if x > 810 * s and y < 150 * s: return True                    # minimap
    if y > 480 * s and 330 * s < x < 630 * s: return True          # hint pill
    return False


def clusters(png, tmp, step=2):
    d, off, w, h, bpp, stride, flip = load(png, tmp)
    mask = {}
    for y in range(0, h, step):
        row = d[off + (h - 1 - y if flip else y) * stride:][:w * bpp]
        for x in range(0, w, step):
            b, g, r = row[x * bpp], row[x * bpp + 1], row[x * bpp + 2]
            mx, mn = max(r, g, b), min(r, g, b)
            if mx < 90 or mx == 0 or (mx - mn) / mx <= 0.5: continue
            if in_hud(x, y, w, h): continue
            hue = colorsys.rgb_to_hsv(r / 255.0, g / 255.0, b / 255.0)[0] * 360.0
            luma = 0.2126 * r + 0.7152 * g + 0.0722 * b
            if luma > 90 and any(lo <= hue <= hi for lo, hi in RANGES): mask[(x // step, y // step)] = hue
    seen, out = set(), []
    for k in mask:
        if k in seen: continue
        stack, cells = [k], []
        seen.add(k)
        while stack:
            c = stack.pop(); cells.append(c)
            for dx in (-1, 0, 1):
                for dy in (-1, 0, 1):
                    n = (c[0] + dx, c[1] + dy)
                    if n in mask and n not in seen: seen.add(n); stack.append(n)
        xs, ys = [c[0] * step for c in cells], [c[1] * step for c in cells]
        out.append((len(cells) * step * step, (min(xs), min(ys), max(xs), max(ys)), sum(mask[c] for c in cells) / len(cells)))
    return sorted(out, reverse=True)


def scan(paths, minpx=MIN, verbose=False):
    """Returns [(file, pixels, bbox, hue)] for every cluster over minpx (empty when clean or sips is missing)."""
    if not shutil.which("sips"): return []
    files = [f for p in map(Path, paths) if p.exists() for f in (sorted(p.glob("*.png")) if p.is_dir() else [p])]
    bad = []
    with tempfile.TemporaryDirectory() as tmp:
        for f in files:
            cl = clusters(f, tmp)
            big = [c for c in cl if c[0] > minpx]
            print(f"blob_scan: {f.name} clusters={len(cl)} flagged={len(big)}" + (f" top={cl[0]}" if verbose and cl else ""))
            bad += [(f,) + c for c in big]
    return bad


if __name__ == "__main__":
    args = sys.argv[1:]
    minpx = int(args[args.index("--min") + 1]) if "--min" in args else MIN
    paths = [a for i, a in enumerate(args) if not a.startswith("--") and not (i and args[i - 1] == "--min")]
    bad = scan(paths or ["Logs/tour"], minpx, "--list" in args)
    for f, n, bb, hue in bad: print(f"BLOB: {f} {n} px hue~{hue:.0f} bbox={bb}")
    sys.exit(1 if bad else 0)
