#!/usr/bin/env python3
"""Engine-free checks of the generated desert audio: duration, peak, DC, loop seam, determinism, manifest. Run: python3 Tools/audio/test_gen_desert_audio.py"""
import array, json, math, sys, unittest, wave
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent))
import gen_desert_audio as g

DIR = g.OUT
EXPECT = {"desert_wind_loop": 36, "gust_warn": 5, "gust_blow_loop": 6, "slab_grind": 3, "slab_crumble": 1.8, "slab_rumble_loop": 6,
          "wheel_roll_loop": 4, "wheel_impact": 0.9, "dust_puff": 0.7, "sand_land": 0.45, "distant_hum_loop": 12}


def load(name):
    with wave.open(str(DIR / (name + ".wav"))) as w:
        assert w.getnchannels() == 1 and w.getsampwidth() == 2 and w.getframerate() == g.RATE
        return array.array("h", w.readframes(w.getnframes()))


class DesertAudio(unittest.TestCase):
    def test_every_sound_present_and_sane(self):
        for name, secs in EXPECT.items():
            d = load(name); self.assertAlmostEqual(len(d) / g.RATE, secs, delta=0.01, msg=name)
            peak = max(map(abs, d)) / 32768; self.assertTrue(0.3 < peak < 0.99, f"{name} peak {peak}")
            self.assertLess(abs(sum(d) / len(d)) / 32768, 0.02, name + " dc")
            self.assertGreater(math.sqrt(sum(v * v for v in d) / len(d)) / 32768, 0.01, name + " silent")

    def test_loops_have_no_seam_click(self):
        for name, (_, loop, _) in g.SOUNDS.items():
            if not loop: continue
            d = load(name); steps = sorted(abs(d[i] - d[i - 1]) for i in range(1, len(d)))
            self.assertLessEqual(abs(d[0] - d[-1]), steps[int(len(steps) * 0.999)], name + " seam")

    def test_deterministic(self):
        self.assertEqual(g.sand_land(), g.sand_land()); self.assertEqual(g.dust_puff(), g.dust_puff())

    def test_budget_and_manifest(self):
        total = sum(p.stat().st_size for p in DIR.glob("*.wav")); self.assertLess(total, 25 * 1024 * 1024)
        m = json.loads((Path(__file__).parent / "desert_manifest.json").read_text())
        self.assertFalse(m["human_verified"]); self.assertEqual(set(m["sounds"]), set(EXPECT))


if __name__ == "__main__": unittest.main()
