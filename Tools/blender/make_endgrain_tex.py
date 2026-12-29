"""End-grain texture for sawn / snapped driftwood trunks: Assets/_Project/Art/Own/Hazard/Textures/EndGrain_D.png (512 px, RGB).
Planar UVs from props_logjam.trunk map the cut face centre to (0.5, 0.5); normalised radius 0.87 = the trunk's bark line, 1.0 = the corner of the cap's bounding disc.
Layers: warped growth rings (irregular spacing, early/late wood), off-centre pith, radial drying checks, silt-stained weathered grey outer wood, dark bark rim with fissures.
Run: ~/Applications/Blender.app/Contents/MacOS/Blender -b -P Tools/blender/make_endgrain_tex.py   (Blender ships numpy; no other deps)"""
import os, sys, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
import common as C

N = 512
rng = np.random.default_rng(7)


def vnoise(shape_n, freq, seed):
    """Smooth tileless value noise in [0,1] on an N x N grid."""
    r = np.random.default_rng(seed); g = r.random((freq + 2, freq + 2))
    xs = np.linspace(0, freq, shape_n, endpoint=False); i = xs.astype(int); f = xs - i; f = f * f * (3 - 2 * f)
    a = g[np.ix_(i, i)]; b = g[np.ix_(i, i + 1)]; c = g[np.ix_(i + 1, i)]; d = g[np.ix_(i + 1, i + 1)]
    fx = f[:, None]; fy = f[None, :]
    return (a * (1 - fx) * (1 - fy) + c * fx * (1 - fy) + b * (1 - fx) * fy + d * fx * fy)


def fbm(freq, seed, oct=4):
    out = np.zeros((N, N)); amp = 1.0; tot = 0.0
    for o in range(oct):
        out += amp * vnoise(N, freq * 2 ** o, seed + o); tot += amp; amp *= 0.5
    return out / tot


y, x = np.mgrid[0:N, 0:N] / (N - 1.0)
px, py = (x - 0.5) * 2 / 1.0, (y - 0.5) * 2 / 1.0          # -1..1, 1.0 = disc corner
px += 0.05; py -= 0.04                                       # pith off-centre
ang = np.arctan2(py, px)
rad = np.sqrt(px * px + py * py) / 1.0
warp = (fbm(3, 11) - 0.5) * 0.10 + (fbm(9, 17) - 0.5) * 0.03
r = rad * (1 + 0.10 * np.cos(ang - 0.7) * 0.5) + warp       # squashed (compression wood), warped
bark_r = 0.87

# growth rings: period shrinks toward the bark (slow late growth); hard late-wood line each ring
ring_phase = (r / bark_r) * 16.0 + (fbm(5, 23) - 0.5) * 1.6
fr = ring_phase - np.floor(ring_phase)
late = np.clip((fr - 0.62) / 0.38, 0, 1) ** 1.6              # dark late wood
edge = np.exp(-((fr - 0.97) / 0.035) ** 2)                   # thin dark line at the ring boundary
tone = 0.0 + 0.55 * late + 0.6 * edge
heart = np.clip(1.0 - r / (bark_r * 0.62), 0, 1)             # heartwood darker, redder
sap = np.array([0.55, 0.45, 0.34]); core = np.array([0.40, 0.28, 0.19]); dark = np.array([0.22, 0.15, 0.10])
col = sap[None, None, :] * (1 - heart[..., None]) + core[None, None, :] * heart[..., None]
col = col * (1 - tone[..., None] * 0.55) + dark[None, None, :] * (tone[..., None] * 0.55)
grain = (fbm(40, 31, 3) - 0.5)                               # fine fibre mottling
col *= (1 + grain[..., None] * 0.28)

# radial drying checks from the pith: narrow dark cracks that widen outward
crack_dir = np.zeros((N, N))
for k in range(7):
    a0 = rng.uniform(0, 2 * np.pi); wid = rng.uniform(0.006, 0.016); reach = rng.uniform(0.45, 0.86)
    d = np.abs(((ang - a0 + np.pi + (fbm(7, 60 + k) - 0.5) * 0.35) % (2 * np.pi)) - np.pi)
    crack_dir = np.maximum(crack_dir, np.exp(-(d / (wid * (0.3 + rad))) ** 2) * (rad > 0.06) * (rad < reach))
col = col * (1 - crack_dir[..., None] * 0.8)
pith = np.exp(-(rad / 0.035) ** 2)
col = col * (1 - pith[..., None] * 0.5)

# silt-stained, weathered outer wood: grey-brown band just inside the bark
weather = np.clip((r - bark_r * 0.80) / (bark_r * 0.20), 0, 1)
grey = np.array([0.40, 0.36, 0.31])
wb = np.clip(weather * 0.8 + (fbm(4, 70) - 0.5) * 0.4, 0, 0.85)
col = col * (1 - wb[..., None]) + grey[None, None, :] * wb[..., None]

# bark rim with fissures (radial streaks), everything past the bark line
bark = np.clip((r - bark_r) / 0.012, 0, 1)
fiss = fbm(24, 41, 3) * 0.6 + (0.5 + 0.5 * np.sin(ang * 53 + fbm(6, 43) * 6)) * 0.4
bark_col = np.array([0.20, 0.145, 0.10])[None, None, :] * (0.55 + 0.9 * fiss[..., None])
col = col * (1 - bark[..., None]) + bark_col * bark[..., None]
col *= (1 + (fbm(3, 53) - 0.5) * 0.25)[..., None]            # silt / wet staining, low frequency
col = np.clip(col, 0, 1) ** 1.0

img = bpy.data.images.new("EndGrain", N, N, alpha=False)
px4 = np.ones((N, N, 4)); px4[..., :3] = col
img.pixels.foreach_set(px4.ravel().astype(np.float32)); img.file_format = 'PNG'
out = f"{C.root()}/Assets/_Project/Art/Own/Hazard/Textures"; os.makedirs(out, exist_ok=True)
p = f"{out}/EndGrain_D.png"
if os.path.exists(p): os.chmod(p, 0o644)
img.filepath_raw = p; img.save()
print("WROTE", p)
