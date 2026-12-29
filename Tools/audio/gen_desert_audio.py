#!/usr/bin/env python3
"""Procedural desert audio (lane AUDIO, own work, CC0). Pure stdlib, deterministic (fixed seeds): same bytes every run.
Writes 22.05 kHz mono 16-bit WAVs to Assets/_Project/Resources/Audio/Desert/ (+ Unity .meta when missing); provenance in Tools/audio/desert_manifest.json.
NOT human-verified: nobody has listened to these. Usage: python3 Tools/audio/gen_desert_audio.py [--out DIR] [--only NAME]"""
import argparse, hashlib, json, math, random, struct, wave
from pathlib import Path

RATE = 22050
ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "Assets/_Project/Resources/Audio/Desert"
TAU = 2 * math.pi


class SVF:
    """State-variable filter, per-sample cutoff. lp / bp outputs."""
    def __init__(self): self.lo = 0.0; self.bd = 0.0
    def run(self, x, fc, q=0.7):
        f = 2 * math.sin(math.pi * min(fc, RATE * 0.45) / RATE); d = 1.0 / q
        self.lo += f * self.bd; hi = x - self.lo - d * self.bd; self.bd += f * hi
        return self.lo, self.bd


def noise(rng, n): return [rng.uniform(-1, 1) for _ in range(n)]
def sm(t): t = 0.0 if t < 0 else 1.0 if t > 1 else t; return t * t * (3 - 2 * t)


def normalise(x, peak=0.8):
    m = max(max(x), -min(x)) or 1.0
    return [v * peak / m for v in x]


def make_loop(gen, n, xf):
    """gen(count) -> samples; crossfade the extra tail into the head so the wrap is continuous."""
    x = gen(n + xf)
    out = x[:n]
    for i in range(xf):
        a = (i + 0.5) / xf
        out[i] = x[i] * math.sin(a * math.pi / 2) + x[n + i] * math.cos(a * math.pi / 2)
    return out


def periodic(t, period, parts):
    """Sum of sines whose periods are period/k: exactly periodic over `period` seconds. parts = [(k, amp, phase)]."""
    return sum(a * math.sin(TAU * (k * t / period) + ph) for k, a, ph in parts)


def wind_loop(seed=11, secs=36):
    rng = random.Random(seed); n = secs * RATE
    parts = [(1, 0.5, 0.3), (2, 0.35, 1.7), (3, 0.25, 4.1), (5, 0.12, 2.2), (9, 0.06, 0.9)]
    def gen(count):
        a = noise(rng, count); lp = SVF(); wh = SVF(); out = []
        for i, v in enumerate(a):
            t = (i / RATE) % secs
            g = 0.5 + 0.5 * math.tanh(periodic(t, secs, parts) * 1.6)
            lo, _ = lp.run(v, 180 + 650 * g, 0.6)
            _, bp = wh.run(v, 900 + 500 * periodic(t, secs, [(4, 1.0, 0.0)]) + 300 * g, 4.0)
            out.append(lo * (0.45 + 0.9 * g) + bp * 0.10 * g)
        return out
    return normalise(make_loop(gen, n, 2 * RATE), 0.7)


def gust_warn(seed=21, secs=5.0):
    """Rising whoosh: band sweeps 250 -> 1400 Hz while the swell grows; ends loud and open (the blow loop takes over)."""
    rng = random.Random(seed); n = int(secs * RATE); a = noise(rng, n); bp = SVF(); out = []
    for i, v in enumerate(a):
        u = i / n; _, b = bp.run(v, 250 + 1150 * u * u, 1.2)
        out.append(b * (0.05 + 0.95 * u ** 2.2) * (1 - 0.15 * math.sin(TAU * 3.5 * u * secs)))
    return normalise(out, 0.8)


def gust_blow_loop(seed=22, secs=6):
    rng = random.Random(seed); n = secs * RATE
    def gen(count):
        a = noise(rng, count); bp = SVF(); lp = SVF(); out = []
        for i, v in enumerate(a):
            t = (i / RATE) % secs; fl = 1 + 0.25 * math.sin(TAU * 2 * t / secs * 3)
            _, b = bp.run(v, 700 * fl + 250 * math.sin(TAU * t / secs), 1.0); lo, _ = lp.run(v, 300, 0.7)
            out.append(b * 0.9 * fl + lo * 0.5)
        return out
    return normalise(make_loop(gen, n, RATE), 0.8)


def slab_grind(seed=31, secs=3.0):
    """Stone on stone: low band noise gated by irregular stick-slip pulses, pitch sagging."""
    rng = random.Random(seed); n = int(secs * RATE); a = noise(rng, n); bp = SVF(); out = []; ph = 0.0; env = 0.0
    for i, v in enumerate(a):
        u = i / n; ph += (14 + 10 * math.sin(TAU * 0.9 * u * secs)) / RATE
        stick = (ph % 1.0) ** 0.5
        _, b = bp.run(v, 220 - 90 * u + 60 * stick, 2.5)
        env = 0.5 * sm(u * 8) * (1 - sm((u - 0.8) / 0.2))
        out.append(b * (0.4 + 0.9 * stick) * env * 2)
    return normalise(out, 0.75)


def slab_crumble(seed=32, secs=1.8):
    """Falling grit: dense decaying grain clicks through a mid band + a low thump at the front."""
    rng = random.Random(seed); n = int(secs * RATE); out = [0.0] * n
    for _ in range(420):
        t0 = int(rng.random() ** 1.8 * n * 0.9); amp = rng.uniform(0.15, 1) * (1 - t0 / n) ** 1.3; f = rng.uniform(250, 1800); L = int(rng.uniform(0.004, 0.02) * RATE)
        for k in range(min(L, n - t0)): out[t0 + k] += amp * math.sin(TAU * f * k / RATE) * (1 - k / L) ** 2
    for i in range(int(0.35 * RATE)): out[i] += 1.6 * math.sin(TAU * (70 - 25 * i / RATE) * i / RATE) * math.exp(-i / (0.09 * RATE))
    return normalise(out, 0.85)


def slab_rumble_loop(seed=33, secs=6):
    rng = random.Random(seed); n = secs * RATE
    def gen(count):
        a = noise(rng, count); lp = SVF(); out = []
        for i, v in enumerate(a):
            t = (i / RATE) % secs; lo, _ = lp.run(v, 110 + 30 * math.sin(TAU * t / secs), 0.8)
            out.append(lo * 1.4 + 0.35 * math.sin(TAU * 36 * t) * (0.6 + 0.4 * math.sin(TAU * 2 * t / secs)))
        return out
    return normalise(make_loop(gen, n, RATE), 0.8)


def wheel_roll_loop(seed=41, secs=4):
    """Heavy stone rolling: gritty low noise plus one thud per revolution (5 revolutions in the loop, so it is periodic)."""
    rng = random.Random(seed); n = secs * RATE; revs = 5
    def gen(count):
        a = noise(rng, count); lp = SVF(); bp = SVF(); out = []
        for i, v in enumerate(a):
            t = (i / RATE) % secs; r = (t * revs / secs) % 1.0
            thud = math.exp(-r * 22) * math.sin(TAU * 52 * r * secs / revs)
            lo, _ = lp.run(v, 160, 0.7); _, b = bp.run(v, 520, 1.5)
            out.append(lo * 1.1 + b * 0.35 * (0.6 + 0.4 * math.exp(-r * 6)) + thud * 1.1)
        return out
    return normalise(make_loop(gen, n, RATE // 2), 0.8)


def wheel_impact(seed=42, secs=0.9):
    rng = random.Random(seed); n = int(secs * RATE); lp = SVF(); out = []; ph = 0.0
    for i in range(n):
        t = i / RATE; ph += (95 * math.exp(-t * 6) + 30) / RATE
        lo, _ = lp.run(rng.uniform(-1, 1), 900 * math.exp(-t * 7) + 120, 0.7)
        out.append(math.sin(TAU * ph) * math.exp(-t * 5.5) * 1.3 + lo * math.exp(-t * 9) * 0.9)
    return normalise(out, 0.9)


def dust_puff(seed=51, secs=0.7):
    rng = random.Random(seed); n = int(secs * RATE); bp = SVF(); out = []
    for i in range(n):
        u = i / n; _, b = bp.run(rng.uniform(-1, 1), 500 + 900 * math.sin(math.pi * u) , 0.8)
        out.append(b * math.sin(math.pi * u ** 0.6) ** 2 * (1 - u))
    return normalise(out, 0.5)


def sand_land(seed=52, secs=0.45):
    rng = random.Random(seed); n = int(secs * RATE); lp = SVF(); out = []
    for i in range(n):
        t = i / RATE; lo, _ = lp.run(rng.uniform(-1, 1), 420 * math.exp(-t * 10) + 90, 0.7)
        out.append(math.sin(TAU * (60 - 20 * t * 2) * t) * math.exp(-t * 14) * 1.2 + lo * math.exp(-t * 12))
    return normalise(out, 0.8)


def distant_hum_loop(secs=12):
    """Far-off drone: 55 + 82.5 Hz + faint 110 (all whole cycles in 12 s) with a slow swell. No noise, so the seam is exact."""
    out = []
    for i in range(secs * RATE):
        t = i / RATE; sw = 0.65 + 0.35 * math.sin(TAU * t / secs)
        out.append(sw * (math.sin(TAU * 55 * t) + 0.6 * math.sin(TAU * 82.5 * t + 1.0) + 0.2 * math.sin(TAU * 110 * t + 2.0) + 0.15 * math.sin(TAU * 54.75 * t)))
    return normalise(out, 0.5)


# name -> (generator, is_loop, role). Only the first (fixed-length) loop is crossfaded; hum is whole-cycle exact.
SOUNDS = {
    "desert_wind_loop": (wind_loop, True, "bed: filtered noise with slow periodic gust swell, 36 s"),
    "gust_warn": (gust_warn, False, "rising whoosh while the SaltGust curtain marches in"),
    "gust_blow_loop": (gust_blow_loop, True, "the gust itself, volume follows strength"),
    "slab_grind": (slab_grind, False, "stone on stone while a causeway slab shifts"),
    "slab_crumble": (slab_crumble, False, "grit and a thump when a slab drops"),
    "slab_rumble_loop": (slab_rumble_loop, True, "low rumble while a slab is moving"),
    "wheel_roll_loop": (wheel_roll_loop, True, "runaway stone wheel rolling, one thud per revolution"),
    "wheel_impact": (wheel_impact, False, "wheel hits the channel wall / crumbles"),
    "dust_puff": (dust_puff, False, "soft whoosh of dust"),
    "sand_land": (sand_land, False, "soft thump of a landing on sand"),
    "distant_hum_loop": (distant_hum_loop, True, "distant drone for the pyramid region"),
}


def write_wav(path, x):
    d = struct.pack("<%dh" % len(x), *[max(-32767, min(32767, int(round(v * 32767)))) for v in x])
    with wave.open(str(path), "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(RATE); w.writeframes(d)
    return d


META = """fileFormatVersion: 2
guid: {guid}
AudioImporter:
  externalObjects: {{}}
  serializedVersion: 8
  defaultSettings:
    serializedVersion: 2
    loadType: {load}
    sampleRateSetting: 0
    sampleRateOverride: 44100
    compressionFormat: 1
    quality: 1
    conversionMode: 0
    preloadAudioData: 0
  platformSettingOverrides: {{}}
  forceToMono: 0
  normalize: 1
  loadInBackground: 0
  ambisonic: 0
  3D: 1
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""


def main():
    ap = argparse.ArgumentParser(); ap.add_argument("--out", default=str(OUT)); ap.add_argument("--only"); a = ap.parse_args()
    out = Path(a.out); out.mkdir(parents=True, exist_ok=True); manifest = {"generator": "Tools/audio/gen_desert_audio.py", "license": "CC0 / own work, procedurally synthesised, no third-party samples", "human_verified": False, "rate": RATE, "sounds": {}}
    for name, (fn, loop, role) in SOUNDS.items():
        if a.only and a.only != name: continue
        x = fn(); d = write_wav(out / (name + ".wav"), x)
        meta = out / (name + ".wav.meta")
        if not meta.exists(): meta.write_text(META.format(guid=hashlib.md5(("fc-desert-audio/" + name).encode()).hexdigest(), load=1 if len(x) > 8 * RATE else 0))
        manifest["sounds"][name] = {"seconds": round(len(x) / RATE, 3), "loop": loop, "role": role, "sha256": hashlib.sha256(d).hexdigest()}
        print(f"{name:20s} {len(x) / RATE:6.2f}s {len(d) / 1024:7.0f} KB")
    if not a.only: (ROOT / "Tools/audio/desert_manifest.json").write_text(json.dumps(manifest, indent=2) + "\n")


if __name__ == "__main__": main()
