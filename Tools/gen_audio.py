#!/usr/bin/env python3
"""Offline-synthesised OWN audio (no third-party licence): impacts, UI blips, footsteps, jungle ambience bed, music loop.
Pure stdlib. Output: Assets/_Project/Resources/Audio/*.wav (Git-LFS). Deterministic (seeded). Usage: python3 Tools/gen_audio.py"""
import math, random, struct, wave
from pathlib import Path
SR = 22050
OUT = Path(__file__).resolve().parent.parent / "Assets/_Project/Resources/Audio"
R = random.Random(7)

def save(name, s):
    peak = max(1e-6, max(abs(x) for x in s)); g = 0.9 / peak
    with wave.open(str(OUT / (name + ".wav")), "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR)
        w.writeframes(b"".join(struct.pack("<h", int(max(-1, min(1, x * g)) * 32767)) for x in s))

def lp(s, a):
    y = 0.0; o = []
    for x in s: y += a * (x - y); o.append(y)
    return o

def noise(n): return [R.uniform(-1, 1) for _ in range(n)]
def env(n, att, dec): return [min(1, i / max(1, att * SR)) * math.exp(-i / SR / dec) for i in range(n)]
def tone(n, f, dec): return [math.sin(2 * math.pi * f * i / SR) * math.exp(-i / SR / dec) for i in range(n)]
def mix(*ls):
    n = max(len(l) for l in ls); return [sum(l[i] for l in ls if i < len(l)) for i in range(n)]
def scale(l, g): return [x * g for x in l]

def impact(freqs, dec, nz, bright, length):
    n = int(SR * length)
    body = mix(*[scale(tone(n, f, dec * (1 - 0.1 * k)), 1 / (k + 1)) for k, f in enumerate(freqs)])
    nn = [a * b for a, b in zip(lp(noise(n), bright), env(n, 0.001, dec * 0.4))]
    return mix(body, scale(nn, nz))

def build():
    OUT.mkdir(parents=True, exist_ok=True)
    imp = {"CrateHit": ([140, 310, 520], 0.12, 1.2, 0.5, 0.4), "TrailerClank": ([420, 910, 1480], 0.25, 0.5, 0.8, 0.7),
        "PlankCreak": ([95, 190], 0.5, 0.3, 0.15, 0.8), "SuspensionThump": ([60, 90], 0.14, 0.6, 0.12, 0.4),
        "Splash": ([200], 0.2, 2.0, 0.35, 0.8), "CrateRattle": ([260, 540, 800], 0.07, 1.0, 0.6, 0.35),
        "BuildPlace": ([180, 360, 700], 0.15, 1.0, 0.5, 0.45), "BuildRemove": ([120, 240], 0.3, 1.2, 0.3, 0.6),
        "RaftBump": ([110, 230], 0.2, 0.8, 0.25, 0.5), "Winch": ([330, 660, 990], 0.3, 0.4, 0.9, 0.6),
        "Checkpoint": ([523, 659, 784, 1046], 0.5, 0.0, 0.5, 1.0)}
    for k, (f, d, nz, b, L) in imp.items(): save("imp_" + k, impact(f, d, nz, b, L))
    blips = {"Click": (900, 0.03), "Confirm": (1200, 0.09), "Deny": (180, 0.12), "Pickup": (1500, 0.08), "Hover": (700, 0.025), "Tick": (1000, 0.02)}
    for k, (f, d) in blips.items():
        n = int(SR * d * 5); save("blip_" + k, mix(tone(n, f, d), scale(tone(n, f * 1.5, d), 0.4)))
    steps = {"Road": 0.55, "Gravel": 0.35, "Mud": 0.12, "Grass": 0.2, "Wood": 0.45, "Water": 0.3}
    for k, b in steps.items():
        n = int(SR * 0.25); nn = [a * e for a, e in zip(lp(noise(n), b), env(n, 0.002, 0.04))]
        save("step_" + k, mix(nn, scale(tone(n, 90 if k in ("Wood", "Road") else 70, 0.05), 0.8)))
    # Jungle bed, 12 s loop: wind + insect buzz + bird chirps, tail crossfaded into head.
    n = SR * 12
    wind = lp(lp(noise(n), 0.04), 0.2); wind = [w * (0.6 + 0.4 * math.sin(2 * math.pi * i / n * 2)) for i, w in enumerate(wind)]
    ins = [a * (0.5 + 0.5 * math.sin(2 * math.pi * 38 * i / SR)) * (0.5 + 0.5 * math.sin(2 * math.pi * 12 * i / n)) * 0.12 for i, a in enumerate(lp(noise(n), 0.7))]
    bird = [0.0] * n
    for _ in range(14):
        st = R.randint(0, n - SR); f0 = R.uniform(1800, 3600); ln = int(SR * R.uniform(0.08, 0.25)); sw = R.uniform(-600, 900)
        for j in range(ln):
            t = j / SR; bird[st + j] += math.sin(2 * math.pi * (f0 * t + sw * t * t * 2.5)) * math.sin(math.pi * j / ln) * 0.1
    bed = mix(scale(wind, 3.0), ins, bird); x = SR // 2
    for i in range(x): a = i / x; bed[i] = bed[i] * a + bed[n - x + i] * (1 - a)
    save("amb_jungle", bed[: n - x])
    # Music, 6 bars of 4 beats at 90 bpm (16 s): minor pad + plucks + soft kick; each voice decays within its bar.
    beat = 60 / 90; bl = int(SR * beat * 4); bars = [(110.0, [220, 261.6, 329.6]), (87.3, [174.6, 220, 261.6]), (130.8, [261.6, 329.6, 392]), (98.0, [196, 246.9, 293.7])]
    total = bl * 6; out = [0.0] * total
    def add(start, sig):
        for i, v in enumerate(sig):
            if start + i < total: out[start + i] += v
    for r in range(6):
        root, ch = bars[r % 4]; base = r * bl
        add(base, scale(tone(bl, root, 1.2), 0.5))
        for f in ch: add(base, scale([math.sin(2 * math.pi * f * i / SR) * min(1, i / (0.3 * SR)) * max(0, 1 - i / bl) for i in range(bl)], 0.12))
        for q in range(8): add(base + int(q * beat / 2 * SR), scale(tone(int(SR * 0.4), ch[q % 3] * 2, 0.12), 0.18))
        for q in range(4): add(base + int(q * beat * SR), scale(tone(int(SR * 0.25), 55, 0.07), 0.5))
    for i in range(SR // 100): out[-1 - i] *= i / (SR // 100)  # no step at the loop point
    save("music_loop", out)
    extra()

def seamless(s, x=SR // 2):
    n = len(s)
    for i in range(x): a = i / x; s[i] = s[i] * a + s[n - x + i] * (1 - a)
    return s[: n - x]

def extra():
    """Later additions, on their own seeded stream so the clips above stay byte-identical."""
    global R
    R = random.Random(21)
    def crack(out, at, amp, bright=0.7, dec=0.012):
        for j, v in enumerate(lp(noise(int(SR * dec * 5)), bright)):
            if at + j < len(out): out[at + j] += amp * v * math.exp(-j / SR / dec)
    def ring(out, at, f, amp, dec):
        for j in range(int(SR * dec * 5)):
            if at + j < len(out): out[at + j] += amp * math.sin(2 * math.pi * f * j / SR) * math.exp(-j / SR / dec) * min(1, j / 30)
    # Plank snap: one hard crack, a dull wood body, a few late splinters.
    s = [0.0] * int(SR * 0.7); crack(s, 0, 2.0, 0.9, 0.018); ring(s, 0, 170, 0.8, 0.09); ring(s, 0, 430, 0.5, 0.05)
    for _ in range(9): crack(s, R.randint(int(SR * 0.04), int(SR * 0.4)), R.uniform(0.15, 0.6), 0.8, 0.006)
    save("imp_PlankSnap", s)
    # Structure collapse: low rumble under a scatter of timber knocks.
    n = int(SR * 2.0); rum = lp(lp(noise(n), 0.03), 0.1)
    s = [v * 9 * min(1, i / (0.05 * SR)) * math.exp(-i / SR / 0.6) * min(1, (n - i) / (0.1 * SR)) for i, v in enumerate(rum)]
    for k in range(28):
        at = int(SR * 1.4 * R.random() ** 1.6); a = R.uniform(0.3, 1.0) * (1 - at / n)
        crack(s, at, a, 0.6); ring(s, at, R.uniform(90, 380), a * 0.7, 0.07)
    save("imp_Collapse", s)
    # Crate break: splintering burst, then the contents clinking.
    s = [0.0] * int(SR * 1.3); crack(s, 0, 2.0, 0.8, 0.04); ring(s, 0, 110, 1.0, 0.12); ring(s, 0, 290, 0.6, 0.08)
    for _ in range(14): crack(s, R.randint(0, int(SR * 0.35)), R.uniform(0.4, 1.0), 0.75, 0.008)
    for _ in range(10): ring(s, R.randint(int(SR * 0.15), int(SR * 0.8)), R.uniform(1900, 4200), R.uniform(0.1, 0.3), 0.05)
    save("imp_CrateBreak", s)
    # Crate creak: stick-slip pulses whose rate rises then falls, through two wood resonances.
    s = [0.0] * int(SR * 0.8); at = 0
    while at < int(SR * 0.6):
        a = math.sin(math.pi * at / (SR * 0.62)) + 0.15
        ring(s, at, 520 * R.uniform(0.95, 1.05), a * 0.5, 0.008); ring(s, at, 1150 * R.uniform(0.95, 1.05), a * 0.3, 0.005)
        at += int(SR / (35 + 75 * math.sin(math.pi * at / (SR * 0.6))) * R.uniform(0.85, 1.15))
    save("imp_CrateCreak", s)
    # Campfire loop: soft roar plus random pops.
    n = SR * 6; s = [v * 2.2 for v in lp(lp(noise(n), 0.05), 0.2)]
    for _ in range(90): crack(s, R.randint(0, n - 1), R.uniform(0.1, 1.0) ** 2, R.uniform(0.5, 0.95), R.uniform(0.001, 0.006))
    save("loop_campfire", seamless(s))
    # Rapids loop: wide churning water, two swells per loop.
    n = SR * 8; lo = lp(noise(n), 0.08); hi = lp(noise(n), 0.55)
    s = [lo[i] * 2.0 * (0.8 + 0.2 * math.sin(2 * math.pi * 11 * i / n)) + hi[i] * 0.45 * (0.7 + 0.3 * math.sin(2 * math.pi * 5 * i / n)) for i in range(n)]
    save("loop_rapids", seamless(s))

if __name__ == "__main__": build(); print("wrote", len(list(OUT.glob("*.wav"))), "clips to", OUT)
