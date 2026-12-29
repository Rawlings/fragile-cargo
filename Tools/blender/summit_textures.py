"""Lane SUMMIT (2026-12-16): generates the pyramid summit flagstone texture and the dust-bank card texture with numpy (Blender's bundled python; no extra deps).
Run: ~/Applications/Blender.app/Contents/MacOS/Blender -b -P Tools/blender/summit_textures.py
Writes Assets/_Project/Art/Desert/Pyramid_Summit.png (seamless, 1024 px = 20 m) and Assets/_Project/Art/Biomes/DustCloud.png (512 px, alpha cutout card), previews to $SHEETS or shots/SUMMIT."""
import os, sys
import numpy as np
import bpy

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
OUT = os.environ.get("SHEETS") or os.path.join(ROOT, "Logs", "evidence", "SUMMIT")


def save(path, arr):
    h, w, _ = arr.shape
    os.makedirs(os.path.dirname(path), exist_ok=True)
    img = bpy.data.images.new("t", w, h, alpha=True)
    img.pixels = np.clip(arr, 0, 1).astype(np.float32).ravel().tolist() if False else np.clip(arr, 0, 1).astype(np.float32).ravel()
    img.filepath_raw = path; img.file_format = "PNG"; img.save(); bpy.data.images.remove(img)


def vnoise(n, g, seed, wrap=True):
    """Value noise on an n x n grid, g lattice cells, periodic."""
    r = np.random.default_rng(seed); lat = r.random((g, g))
    y, x = np.mgrid[0:n, 0:n] / n * g
    x0 = np.floor(x).astype(int); y0 = np.floor(y).astype(int); tx = x - x0; ty = y - y0
    tx = tx * tx * (3 - 2 * tx); ty = ty * ty * (3 - 2 * ty)
    x0 %= g; y0 %= g; x1 = (x0 + 1) % g; y1 = (y0 + 1) % g
    return (lat[y0, x0] * (1 - tx) + lat[y0, x1] * tx) * (1 - ty) + (lat[y1, x0] * (1 - tx) + lat[y1, x1] * tx) * ty


def fbm(n, g, seed, octs=4):
    out = np.zeros((n, n)); a = 1.0; tot = 0.0
    for o in range(octs):
        out += a * vnoise(n, g * 2 ** o, seed + o * 17); tot += a; a *= 0.5
    return out / tot


def flagstones(n=1024, cells=24, seed=11):   # SUMMIT2: 24 cells per 20 m tile (~0.8 m flagstones; was 10 = 2 m hexes)
    """Periodic jittered voronoi: returns F1, F2-F1 (edge distance, in cell units) and a per-stone random id."""
    r = np.random.default_rng(seed)
    pts = (np.stack(np.meshgrid(np.arange(cells), np.arange(cells)), -1) + 0.2 + 0.6 * r.random((cells, cells, 2)))
    ids = r.random((cells, cells))
    y, x = np.mgrid[0:n, 0:n] / n * cells
    # slightly warp the lookup so edges are not straight
    x = x + 0.12 * (fbm(n, 6, seed + 1) - 0.5); y = y + 0.12 * (fbm(n, 6, seed + 2) - 0.5)
    cx = np.floor(x).astype(int); cy = np.floor(y).astype(int)
    d1 = np.full((n, n), 9.0); d2 = np.full((n, n), 9.0); sid = np.zeros((n, n))
    for dy in (-1, 0, 1):
        for dx in (-1, 0, 1):
            gx = cx + dx; gy = cy + dy; px = pts[gy % cells, gx % cells, 0] + (gx - gx % cells); py = pts[gy % cells, gx % cells, 1] + (gy - gy % cells)
            d = np.hypot(x - px, y - py); sw = d < d1
            d2 = np.where(sw, d1, np.minimum(d2, d)); sid = np.where(sw, ids[gy % cells, gx % cells], sid); d1 = np.where(sw, d, d1)
    return d1, d2 - d1, sid


def summit(n=2048):
    d1, edge, sid = flagstones(n)
    f1 = fbm(n, 8, 3); f2 = fbm(n, 32, 5); f3 = fbm(n, 4, 9)
    stone_a = np.array([0.60, 0.47, 0.33]); stone_b = np.array([0.52, 0.38, 0.27]); stone_c = np.array([0.66, 0.53, 0.38])
    t = sid[..., None]
    base = np.where(t < 0.5, stone_a + (stone_b - stone_a) * (t / 0.5), stone_c + (stone_a - stone_c) * ((t - 0.5) / 0.5)) * (0.9 + 0.2 * f2[..., None]) * (0.86 + 0.28 * ((sid * 7.31) % 1.0)[..., None])   # SUMMIT2: per-stone tone variety
    base *= (0.88 + 0.24 * f1[..., None])                                  # broad weathering
    streak = fbm(n, 3, 21, 2)[..., None]; base *= (0.94 + 0.12 * streak)    # per-region tone
    # worn/chipped stone edges: bevel brightening just inside the joint, joint dark
    joint = np.clip(1 - edge / 0.035, 0, 1) ** 1.2
    bevel = np.clip(1 - edge / 0.14, 0, 1) * (1 - joint)
    base *= (1 + 0.10 * bevel[..., None])
    dirt = np.array([0.26, 0.19, 0.13]); base = base * (1 - 0.9 * joint[..., None]) + dirt * 0.9 * joint[..., None]
    # dirt pooling in hollows along joints + soft stains
    pool = np.clip(1 - edge / 0.30, 0, 1) * np.clip((f2 - 0.35) * 2.5, 0, 1)
    base = base * (1 - 0.35 * pool[..., None]) + dirt * 0.35 * pool[..., None]
    stain = np.clip((f3 - 0.55) * 3, 0, 1)[..., None]; base *= (1 - 0.18 * stain)
    # cracks: thin dark noise lines inside some stones
    cr = np.abs(fbm(n, 12, 31, 3) - 0.5); crack = np.clip(1 - cr / 0.012, 0, 1) * (sid > 0.55)
    base *= (1 - 0.18 * crack[..., None])
    # sand drift: lee-side wavy patches that fill joints, colour matched to the terrace sand, not cream
    sand = np.array([0.66, 0.54, 0.38]) * (0.95 + 0.1 * fbm(n, 64, 41, 2)[..., None])
    m = fbm(n, 3, 51, 4) * 0.7 + fbm(n, 12, 53, 2) * 0.3
    drift = np.clip((m - 0.47) / 0.16, 0, 1) ** 1.5
    ripple = 0.5 + 0.5 * np.sin((np.mgrid[0:n, 0:n][1] / n * 2 * np.pi * 14) + fbm(n, 6, 61) * 9)
    sand = sand * (0.96 + 0.06 * ripple[..., None])
    base = base * (1 - 0.88 * drift[..., None]) + sand * 0.88 * drift[..., None]
    out = np.concatenate([base, np.ones((n, n, 1))], -1)
    return np.flipud(out)   # bpy images are bottom-up


def dust(n=512):
    r = np.random.default_rng(7)
    y, x = np.mgrid[0:n, 0:n] / n; yy = 1 - y     # yy: 0 bottom -> 1 top (image row 0 = top)
    a = np.zeros((n, n)); lum = np.zeros((n, n))
    for _ in range(70):   # overlapping puffs, denser low, centred away from the borders
        cx = r.uniform(0.2, 0.8); cy = r.uniform(0.15, 0.7) ** 1.15; rad = r.uniform(0.07, 0.20)
        d = np.hypot((x - cx) * 1.0, (yy - cy) * 1.25) / rad
        puff = np.clip(1 - d, 0, 1) ** 1.3; a = np.maximum(a, puff * r.uniform(0.7, 1.15)); lum += puff * r.uniform(-0.2, 0.3)
    n1 = fbm(n, 6, 71); n2 = fbm(n, 20, 73)
    a = a * (0.55 + 0.9 * n1) - 0.12 * n2                          # internal breakup: holes + thin bits
    border = np.minimum(np.minimum(x, 1 - x) / 0.22, 1) * np.clip((1 - yy) * 1 / 0.01, 0, 1) * 0 + np.minimum(np.minimum(x, 1 - x) / 0.22, 1)
    top = np.clip((1 - yy) / 0.30, 0, 1)                           # fade out toward the top
    bot = np.clip(yy / 0.08, 0, 1) * 0 + 1
    a = a * border ** 1.5 * top ** 1.2
    a = np.clip(a * 1.1, 0, 1); a = a ** 0.9
    shade = 0.80 + 0.20 * np.clip(yy * 1.4, 0, 1) + 0.12 * np.clip(lum, -0.5, 0.5) + 0.12 * (n2 - 0.5)   # lighter tops, darker underside, mottled
    sh = np.clip(shade, 0, 1)[..., None] * np.ones(3)
    return np.concatenate([sh, a[..., None]], -1)[::-1].copy() if False else np.flipud(np.concatenate([sh, a[..., None]], -1))


def preview_summit(tex, path, n=1024):
    img = np.flipud(tex)[..., :3]; big = np.tile(img, (2, 2, 1))
    # crude lighting-free preview, 2x2 tiles = 40 m
    save(path, np.flipud(np.concatenate([big, np.ones(big.shape[:2] + (1,))], -1)))


def preview_dust(tex, path):
    n = tex.shape[0]; bg = np.zeros((n, n * 3, 4)); y = np.linspace(1, 0, n)[:, None]
    bg[..., :3] = np.array([0.45, 0.36, 0.28]) * 0.6 + np.array([0.3, 0.4, 0.6]) * (np.flipud(y))[..., None] * 0.5; bg[..., 3] = 1
    t = np.flipud(tex)
    for k in range(3):
        a = t[..., 3:4]
        if k == 1: a = (a > 0.5).astype(float)                 # what the cutout shader actually keeps
        a = a * (0.4 if k == 0 else 1.0)
        col = np.array([0.80, 0.64, 0.46]) * t[..., :3] * 1.1
        bg[:, k * n:(k + 1) * n, :3] = bg[:, k * n:(k + 1) * n, :3] * (1 - a) + col * a
    save(path, np.flipud(bg))


if __name__ == "__main__":
    s = summit(); save(f"{ROOT}/Assets/_Project/Art/Desert/Pyramid_Summit.png", s); preview_summit(s, f"{OUT}/summit_texture_2x2.png")
    d = dust(); save(f"{ROOT}/Assets/_Project/Art/Biomes/DustCloud.png", d); preview_dust(d, f"{OUT}/dust_card_preview.png")
    print("done")
