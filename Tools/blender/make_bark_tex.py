"""Tileable rainforest bark albedo for the Br* trees (Assets/_Project/Art/Own/Trees/Tex_BrBark.png, 1024^2, sRGB bytes).
The old file was a cropped pachira scan ATLAS (green, vertical smears, not a tile): trunks read as flat brown poles. This builds a real tile with numpy:
vertical fissure network (domain-warped, anisotropic periodic noise), pale ridge plates, dark crack floors, scattered lichen discs and damp moss patches.
UV use: u = 2 * angle / 2pi (so the tile wraps twice around a trunk), v = length / 1.6 m.
~/Applications/Blender.app/Contents/MacOS/Blender -b -P Tools/blender/make_bark_tex.py"""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import common as C
import bpy, numpy as np

N = 1024
OUT = f"{C.root()}/Assets/_Project/Art/Own/Trees/Tex_BrBark.png"
rng = np.random.default_rng(7)


def noise(fu, fv, seed):
    """Periodic gaussian-filtered white noise (FFT), unit variance; fu/fv = cut frequencies in cycles per tile along u (x) and v (y)."""
    r = np.random.default_rng(seed); w = r.standard_normal((N, N))
    F = np.fft.fft2(w); ky = np.fft.fftfreq(N)[:, None] * N; kx = np.fft.fftfreq(N)[None, :] * N
    F *= np.exp(-((kx / fu) ** 2 + (ky / fv) ** 2)); o = np.real(np.fft.ifft2(F)); return (o - o.mean()) / (o.std() + 1e-9)


def warp(a, du, dv):
    """Periodic domain warp by integer-pixel offsets (bilinear-free, cheap)."""
    yy, xx = np.mgrid[0:N, 0:N]
    return a[(yy + dv.astype(int)) % N, (xx + du.astype(int)) % N]


def sstep(a, lo, hi):
    t = np.clip((a - lo) / (hi - lo), 0, 1); return t * t * (3 - 2 * t)


# fissure network: |noise| near zero = crack line; stretched along v so cracks run up the trunk, warped so they braid
base = noise(30, 2.4, 1)
wu = noise(5, 3, 2) * 5; wv = noise(5, 3, 3) * 18
b = warp(base, wu, wv)
b2 = warp(noise(44, 3.0, 13), wu, wv)
crack = np.clip((1 - sstep(np.abs(b), 0.06, 0.55)) + 0.6 * (1 - sstep(np.abs(b2), 0.04, 0.22)), 0, 1)            # 1 in the crack floor
plate = noise(30, 7, 4)                              # per-plate brightness
ridge = sstep(b, -0.2, 1.3)                          # ridge crowns catch light
fine = noise(200, 14, 5) * 0.6 + noise(300, 30, 6) * 0.4   # fibre grain

# albedo (sRGB): grey-brown, slightly warm ridges, near-black crack floors
lum = 0.22 + 0.09 * ridge + 0.04 * plate + 0.05 * fine
lum *= 1 - 0.75 * crack
col = np.stack([lum * 1.16, lum * 1.0, lum * 0.82], -1)
col += np.array([0.02, 0.02, 0.0])[None, None, :] * crack[..., None]

# lichen: pale grey-green blotches on ridge crowns (scattered discs of breakup noise), a little yellow-grey
lm = noise(14, 14, 8) + 0.6 * noise(40, 40, 9)
lich = sstep(lm, 1.05, 1.55) * (1 - crack) * (0.4 + 0.6 * ridge)
lcol = np.array([0.58, 0.62, 0.50])[None, None, :] * (0.85 + 0.15 * noise(90, 90, 10)[..., None])
col = col * (1 - 0.8 * lich[..., None]) + lcol * 0.8 * lich[..., None] * 0.62

# moss: damp green felt in low-frequency patches, favouring the crack sides and the lower half of every tile (gravity-ish)
mm = noise(7, 5, 11) + 0.5 * noise(25, 18, 12)
yy = np.linspace(0, 1, N)[:, None]
moss = sstep(mm + 0.25 * np.cos(yy * 2 * np.pi), 1.3, 2.1) * (0.55 + 0.45 * crack * 0 + 0.45 * (1 - ridge))
mcol = np.array([0.15, 0.25, 0.08])[None, None, :] * (0.7 + 0.5 * fine[..., None] * 0.5 + 0.3 * ridge[..., None])
col = col * (1 - 0.7 * moss[..., None]) + mcol * 0.7 * moss[..., None]

col = np.clip(col, 0, 1)
rgba = np.concatenate([col, np.ones((N, N, 1))], -1)[::-1]   # image row 0 = bottom in Blender
im = bpy.data.images.new("BrBark", N, N, alpha=False); im.colorspace_settings.name = 'Non-Color'
im.pixels = rgba.astype(np.float32).ravel().tolist()
if os.path.exists(OUT): os.chmod(OUT, 0o644)
im.filepath_raw = OUT; im.file_format = 'PNG'; im.save()
print("BARK mean", col.mean((0, 1)), "->", OUT)
