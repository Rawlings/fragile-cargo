using System;
using System.IO;
using System.Text;
using FragileCargo.Core.Audio;
using FragileCargo.Game;
using NUnit.Framework;
using UnityEngine;

namespace FragileCargo.Game.Tests
{
    /// <summary>Offline audio check: every baked clip is finite, audible, un-clipped and ends quietly. Also logs which sound is wired to which event (Logs/audio-wiring.txt). Feel is NOT human-verified.</summary>
    public sealed class SynthClipTests
    {
        private static void Check(AudioClip c, string name)
        {
            Assert.IsNotNull(c, name);
            var d = new float[c.samples];
            Assert.IsTrue(c.GetData(d, 0), name + " GetData");
            float peak = 0f; double sq = 0;
            foreach (float v in d)
            {
                Assert.IsFalse(float.IsNaN(v) || float.IsInfinity(v), name + " NaN");
                peak = Mathf.Max(peak, Mathf.Abs(v)); sq += v * v;
            }
            float rms = (float)Math.Sqrt(sq / d.Length);
            TestContext.WriteLine($"{name}: peak {peak:F2} rms {rms:F3} len {c.length:F2}s");
            Assert.Greater(peak, 0.1f, name + " near silent");
            Assert.LessOrEqual(peak, 1f, name + " clips");
            Assert.Greater(rms, 0.005f, name + " rms too low");
            float tail = 0f; for (int i = d.Length - 8; i < d.Length; i++) tail = Mathf.Max(tail, Mathf.Abs(d[i]));
            Assert.Less(tail, 0.05f, name + " ends with a click");
        }

        [Test]
        public void AllImpactClipsAreAudibleAndClean()
        {
            foreach (ImpactKind k in Enum.GetValues(typeof(ImpactKind))) Check(SynthClips.Impact(k), "Impact_" + k);
        }

        [Test]
        public void AllBlipsAndFootstepsAreAudibleAndClean()
        {
            foreach (UiBlipKind k in Enum.GetValues(typeof(UiBlipKind))) Check(SynthClips.Blip(k), "Blip_" + k);
            foreach (SurfaceKind s in Enum.GetValues(typeof(SurfaceKind))) Check(SynthClips.Footstep(s), "Step_" + s);
        }

        [Test]
        public void AuditEverySound_NoClipNoSilenceNoDcAndBalanced()
        {
            string table = AudioAudit.Dump("Logs/audio-audit");
            TestContext.WriteLine(table);
            var byCat = new System.Collections.Generic.Dictionary<string, System.Collections.Generic.List<float>>();
            foreach (AudioAudit.Entry e in AudioAudit.Collect())
            {
                AudioStats st = AudioStats.Analyse(e.Data, e.Data.Length, e.Rate);
                Assert.IsTrue(st.Finite, e.Name + " NaN");
                Assert.LessOrEqual(st.Peak, 1f, e.Name + " clips");
                Assert.Greater(st.Rms, 0.003f, e.Name + " silent");
                Assert.Less(Mathf.Abs(st.Dc), 0.02f, e.Name + " DC offset");
                if (e.Category != "engine" && e.Category != "ambience" && e.Category != "tyres") Assert.Less(st.TailPeak, 0.05f, e.Name + " ends with a click");
                if (!byCat.TryGetValue(e.Category, out var l)) byCat[e.Category] = l = new System.Collections.Generic.List<float>();
                l.Add(st.RmsDb);
            }

            // Loudness balance: no category's mean RMS is more than 18 dB from the loudest category's mean.
            float hi = -99f, lo = 99f;
            foreach (var kv in byCat) { float m = 0f; foreach (float v in kv.Value) m += v; m /= kv.Value.Count; hi = Mathf.Max(hi, m); lo = Mathf.Min(lo, m); TestContext.WriteLine($"category {kv.Key}: mean {m:0.0} dB"); }
            Assert.Less(hi - lo, 18f, "category loudness spread");
        }

        [Test]
        public void WritesWiringLog()
        {
            var sb = new StringBuilder("Audio wiring (NOT human-verified)\n");
            sb.AppendLine("Engine loop <- EngineAudio: speed/throttle -> pitch+volume");
            sb.AppendLine("Tyre skid/roll/gravel crackle <- AudioRig.Update: lateral slip, speed, wheel-ray surface (ProceduralLayer.Tyres)");
            sb.AppendLine("SuspensionThump <- AudioRig: spring-load jump > 4000 N; CrateRattle also when > 9000 N");
            sb.AppendLine("CrateHit <- SfxPlayer: CargoIntegrity damage (scaled by AudioMath.ImpactGain)");
            sb.AppendLine("PlankCreak <- NetworkedPlank: placed (spawn, strength 5) and broke (strength 12), host+clients");
            sb.AppendLine("Splash <- WaterSplash: car enters river at > 3 m/s");
            sb.AppendLine("Footstep_<surface> <- NetworkedPlayer owner: grounded move, surface from ground collider name; rate-limited in AudioRig");
            sb.AppendLine("Pickup/Confirm blip <- PackageEvents.Carrying true/false");
            sb.AppendLine("Ambience bed (wind, river by distance, insects, birds) <- AudioRig; birds/insects follow a 10 min day loop");
            sb.AppendLine("BuildPlace/BuildRemove <- BuildBridge.PiecesChanged (piece count up/down); Checkpoint <- CheckpointEvents.Reached; RaftBump <- RiverEvents.RaftBumped");
            sb.AppendLine("UI Hover/Confirm/Tick <- HudEvents.MenuInput; Confirm <- Pause/Title/Results choices; Deny <- PackageEvents.DeliveryBlocked; Horn (H) local only");
            sb.AppendLine("Not done: Winch clip exists but no event to hook; horn not replicated to other players; canopy reverb zones, remote-car 3D engines");
            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/audio-wiring.txt", sb.ToString());
            Assert.Pass();
        }
    }
}
