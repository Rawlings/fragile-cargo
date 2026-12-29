"""DESERTVIS: bakes the cactus skin albedo (one rib period per tile: crest at u=0/1, pleat floor at u=0.5, areole + spine clusters down the crest, waxy bloom, dust).
UVs come from props_cacti.ribbed_tube (u = rib index, v = one rib width of travel). Output Assets/_Project/Art/Own/Desert/Textures/Cactus_D.png (tileable, 512 px).
Run: ~/Applications/Blender.app/Contents/MacOS/Blender -b -P Tools/blender/make_cactus_tex.py"""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import common as C
import numpy as np, bpy

N = 512
rng = np.random.default_rng(7)


def tnoise(sx, sy, seed):
    """Tileable noise via spectral filtering: sx/sy = feature size in px along u/v (anisotropic: tall streaks)."""
    r = np.random.default_rng(seed).standard_normal((N, N))
    F = np.fft.fft2(r); fx = np.fft.fftfreq(N)[None, :]; fy = np.fft.fftfreq(N)[:, None]
    g = np.exp(-((fx * sx) ** 2 + (fy * sy) ** 2) * 2.0 * np.pi ** 2)
    o = np.real(np.fft.ifft2(F * g)); o -= o.mean(); return o / (o.std() + 1e-6)


u = (np.arange(N) / N)[None, :].repeat(N, 0); v = (np.arange(N) / N)[:, None].repeat(N, 1)
crest = 0.5 + 0.5 * np.cos(2 * np.pi * u)                      # 1 at u=0/1, 0 at the pleat floor
streak = tnoise(10, 90, 1); mott = tnoise(40, 40, 2); grain = tnoise(2.5, 2.5, 3); wax = tnoise(140, 25, 4)
base_valley = np.array([0.31, 0.37, 0.29]) * 0.80; base_crest = np.array([0.55, 0.60, 0.45])   # sage-olive, greyed: a dusty desert green, not a saturated teal
col = base_valley[None, None, :] * (1 - crest[..., None]) ** 1.0 + base_crest[None, None, :] * crest[..., None] ** 0.8
col *= (1.0 + 0.13 * streak[..., None] + 0.06 * mott[..., None] + 0.035 * grain[..., None])
col[..., 0] *= 1.0 + 0.05 * mott; col[..., 2] *= 1.0 - 0.05 * mott         # slight warm / cool patches (olive vs blue-sage)
# waxy bloom: pale blue-grey film on the crests, patchy
film = np.clip(0.5 + 0.5 * wax, 0, 1) * crest ** 1.2 * 0.34
col = col * (1 - film[..., None]) + np.array([0.60, 0.66, 0.58])[None, None, :] * film[..., None]
# dust: warm tan, heavier on the crests (windward)
dust = np.clip(0.35 + 0.5 * tnoise(30, 60, 5), 0, 1) * (0.22 + 0.30 * crest)
col = col * (1 - dust[..., None]) + np.array([0.74, 0.62, 0.45])[None, None, :] * dust[..., None]
# areoles down the crest (3 per tile), each a pale felt pad with a dark centre and a radiating spine tuft
yy, xx = np.mgrid[0:N, 0:N] / N
for k in range(3):
    for cx in (0.0, 1.0):
        cy = (k + 0.5) / 3 + (0.02 if k == 1 else 0.0)
        for (ox, oy) in ((0, 0), (0, 1), (0, -1)):
            dx = xx - (cx + ox); dy = yy - (cy + oy); d = np.sqrt((dx * 1.0) ** 2 + (dy * 0.5) ** 2)
            pad = np.exp(-(d / 0.032) ** 2); core = np.exp(-(d / 0.011) ** 2)
            col = col * (1 - 0.8 * pad[..., None]) + np.array([0.78, 0.72, 0.55])[None, None, :] * 0.8 * pad[..., None]
            col = col * (1 - 0.7 * core[..., None]) + np.array([0.20, 0.15, 0.10])[None, None, :] * 0.7 * core[..., None]
            ang = np.arctan2(dy, dx); rad = np.sqrt(dx * dx + dy * dy)
            rays = (np.cos(ang * 9) > 0.93) * (rad < 0.05) * (rad > 0.008)
            col = np.where(rays[..., None], col * 0.35 + np.array([0.86, 0.80, 0.64])[None, None, :] * 0.65, col)
col = np.clip(col, 0, 1)
import zlib, struct
def write_png(path, a):
    a8 = (np.clip(a, 0, 1) * 255 + 0.5).astype(np.uint8); raw = b"".join(b"\x00" + a8[y].tobytes() for y in range(a8.shape[0]))
    def ch(t, d): c = struct.pack(">I", len(d)) + t + d; return c + struct.pack(">I", zlib.crc32(t + d) & 0xffffffff)
    open(path, "wb").write(b"\x89PNG\r\n\x1a\n" + ch(b"IHDR", struct.pack(">IIBBBBB", a8.shape[1], a8.shape[0], 8, 2, 0, 0, 0)) + ch(b"IDAT", zlib.compress(raw, 9)) + ch(b"IEND", b""))
out = f"{C.root()}/Assets/_Project/Art/Own/Desert/Textures"; os.makedirs(out, exist_ok=True)
write_png(f"{out}/Cactus_D.png", col)   # sRGB display values written directly (bypasses Blender's colour management)
print("WROTE", out)
