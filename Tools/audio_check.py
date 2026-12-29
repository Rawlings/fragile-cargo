#!/usr/bin/env python3
"""Health of the shipped clips: seconds, peak, RMS, DC and, for loops, the seam (wrap-around sample step against the 99.9th percentile of
ordinary steps). Exit 1 on silence, clipping, a DC offset, or a loop that would click. Stdlib only."""
import array, math, sys, wave
from pathlib import Path
bad = []
for p in sorted((Path(__file__).resolve().parent.parent / "Assets/_Project/Resources/Audio").glob("*.wav")):
    with wave.open(str(p)) as w:
        rate = w.getframerate(); d = array.array("h", w.readframes(w.getnframes()))
    peak = max(map(abs, d)) / 32768; rms = math.sqrt(sum(v * v for v in d) / len(d)) / 32768; dc = sum(d) / len(d) / 32768
    loop = p.stem.startswith(("loop_", "amb_", "music_"))
    seam = ""
    fail = peak < 0.1 or peak > 0.999 or rms < 0.005 or abs(dc) > 0.02
    if loop:
        steps = sorted(abs(d[i] - d[i - 1]) for i in range(1, len(d)))
        jump, limit = abs(d[0] - d[-1]), steps[int(len(steps) * 0.999)]
        seam = f" seam {jump / 32768:.4f} (p99.9 step {limit / 32768:.4f})"
        fail |= jump > limit
    print(f"{p.stem:22s} {len(d) / rate:6.2f}s peak {peak:.2f} rms {20 * math.log10(max(rms, 1e-6)):6.1f} dB dc {dc:+.4f}{seam}{'  FAIL' if fail else ''}")
    if fail: bad.append(p.stem)
print("audio_check:", "FAIL " + ", ".join(bad) if bad else "OK"); sys.exit(1 if bad else 0)
