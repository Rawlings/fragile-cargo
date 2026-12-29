using FragileCargo.Core.Slapstick;
using NUnit.Framework;
using UnityEngine;

namespace FragileCargo.FieldBuilding.Tests
{
    /// <summary>D-bigjump-1: the Big Jump girder section slides over the gap after a rig has waited in the approach, resets when the rig leaves, and never retracts under a heavy body.</summary>
    public class ViaductPlankTests
    {
        private const float Dt = 0.02f, Wait = 10f, Hold = 3f;
        private SimulationMode _prev;
        private readonly System.Collections.Generic.List<Object> _made = new System.Collections.Generic.List<Object>();

        [SetUp] public void SetUp() { _prev = Physics.simulationMode; Physics.simulationMode = SimulationMode.Script; SlapstickWorld.Authoritative = true; SlapstickWorld.FillRiders = null; SlapstickWorld.FallbackScale = 1f; }
        [TearDown] public void TearDown() { foreach (Object o in _made) if (o != null) Object.DestroyImmediate(o); _made.Clear(); SlapstickWorld.FallbackScale = 1f; Physics.simulationMode = _prev; }

        private GameObject Body(string name, Vector3 pos, Vector3 size, float mass)
        {
            var g = new GameObject(name); _made.Add(g); g.transform.position = pos;
            g.AddComponent<BoxCollider>().size = size;
            var rb = g.AddComponent<Rigidbody>(); rb.mass = mass; rb.useGravity = false; rb.constraints = RigidbodyConstraints.FreezeAll;
            return g;
        }

        private void Run(float seconds, ViaductPlank p) { for (float t = 0f; t < seconds; t += Dt) { p.Step(Dt); Physics.Simulate(Dt); } }

        private ViaductPlank Make(out Transform plank)
        {
            var cfg = ScriptableObject.CreateInstance<SlapstickConfig>(); _made.Add(cfg);
            var root = new GameObject("Viaduct"); _made.Add(root);
            var pl = new GameObject("Plank"); _made.Add(pl); pl.transform.position = new Vector3(-11f, 0f, 3f); plank = pl.transform;
            var v = root.AddComponent<ViaductPlank>(); v.Cfg = cfg;
            v.Setup(plank, null, -11f, Hold);
            v.SetupAuto(Wait, new Vector3(0f, 1.5f, -10f), new Vector3(4f, 3f, 6f));
            return v;
        }

        [Test]
        public void ARigWaitingInTheApproachSlidesTheSectionAcrossTheGap()
        {
            ViaductPlank v = Make(out Transform plank);
            GameObject barrel = Body("Barrel", new Vector3(0f, 1f, -10f), new Vector3(1f, 1f, 1f), 60f); Physics.SyncTransforms();
            Run(Wait + 4f, v);
            Assert.AreEqual(ViaductPlank.State.Parked, v.Phase, "a light barrel waiting does nothing");
            Object.DestroyImmediate(barrel);
            Body("Rig", new Vector3(0f, 1f, -10f), new Vector3(2.6f, 2f, 6f), 1800f); Physics.SyncTransforms();
            Run(Wait * 0.6f, v);
            Assert.AreEqual(ViaductPlank.State.Parked, v.Phase, "still counting down");
            Assert.Greater(v.WaitFraction, 0.3f, "countdown running");
            Assert.Less(plank.position.x, -9f, "the parked section only creeps as the cue");
            Run(Wait * 0.4f + 1f, v);
            Assert.AreEqual(ViaductPlank.State.Across, v.Phase, "the wait ran out");
            Assert.AreEqual(1, v.AutoOpens);
            // The hold timer (Hold s) expires while the rig still waits in the approach (not on the span), so the section retracts again;
            // judge the slide at its peak, not after a fixed time (MAINCHECK5: the old fixed 4 s read 0.38 mid-retract).
            float peak = 0f, peakX = plank.position.x;
            for (float t = 0f; t < 4f; t += Dt) { Run(Dt, v); if (v.Open > peak) { peak = v.Open; peakX = plank.position.x; } }
            Assert.Greater(peak, 0.99f, "the section slid fully in");
            Assert.AreEqual(0f, peakX, 0.05f, "the section slid in over the gap");
        }

        [Test]
        public void ARigThatLeavesTheApproachResetsTheCountdown()
        {
            ViaductPlank v = Make(out _);
            GameObject rig = Body("Rig", new Vector3(0f, 1f, -10f), new Vector3(2.6f, 2f, 6f), 1800f); Physics.SyncTransforms();
            Run(Wait * 0.5f, v);
            Assert.Greater(v.WaitFraction, 0.3f);
            rig.transform.position = new Vector3(0f, 1f, -80f); Physics.SyncTransforms();
            Run(Wait * 0.6f, v);
            Assert.Less(v.WaitFraction, 0.1f, "drained after leaving");
            Assert.AreEqual(ViaductPlank.State.Parked, v.Phase);
            Assert.AreEqual(0, v.AutoOpens);
        }

        [Test]
        public void TheSectionNeverRetractsWhileAHeavyBodyIsOnIt()
        {
            ViaductPlank v = Make(out Transform plank);
            GameObject rig = Body("Rig", new Vector3(0f, 1f, -10f), new Vector3(2.6f, 2f, 6f), 1800f); Physics.SyncTransforms();
            Run(Wait + 1f, v);
            Assert.AreEqual(ViaductPlank.State.Across, v.Phase);
            rig.transform.position = new Vector3(0f, 1f, 3f); Physics.SyncTransforms();   // the rig drives onto the span
            Run(Hold + 8f, v);   // far past the hold time
            Assert.AreEqual(ViaductPlank.State.Across, v.Phase, "a rig on the span: the section may not slide out from under it");
            Assert.AreEqual(0f, plank.position.x, 0.05f);
            Object.DestroyImmediate(rig); Physics.SyncTransforms();
            Run(Hold + 6f, v);
            Assert.AreEqual(ViaductPlank.State.Parked, v.Phase, "once the span is clear the section retracts");
            Assert.Less(plank.position.x, -10f, "and is parked beside the gap again");
        }
    }
}
