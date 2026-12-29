using FragileCargo.Core.Slapstick;
using NUnit.Framework;
using UnityEngine;

namespace FragileCargo.FieldBuilding.Tests
{
    /// <summary>Lane FORCE: the road gate lifts while the plate is pressed, stays up for its hold time, and never drops on a rig that is still in the gateway.</summary>
    public class GateLatchTests
    {
        private const float Dt = 0.02f;
        private SimulationMode _prev;
        private readonly System.Collections.Generic.List<Object> _made = new System.Collections.Generic.List<Object>();

        [SetUp] public void SetUp() { _prev = Physics.simulationMode; Physics.simulationMode = SimulationMode.Script; SlapstickWorld.Authoritative = true; SlapstickWorld.FillRiders = null; }
        [TearDown] public void TearDown() { foreach (Object o in _made) if (o != null) Object.DestroyImmediate(o); _made.Clear(); Physics.simulationMode = _prev; }

        private GameObject Body(string name, Vector3 pos, Vector3 size, float mass)
        {
            var g = new GameObject(name); _made.Add(g); g.transform.position = pos;
            g.AddComponent<BoxCollider>().size = size;
            var rb = g.AddComponent<Rigidbody>(); rb.mass = mass; rb.useGravity = false; rb.constraints = RigidbodyConstraints.FreezeAll;
            return g;
        }

        private void Run(float seconds, GateLatch l) { for (float t = 0f; t < seconds; t += Dt) { l.Step(Dt); Physics.Simulate(Dt); } }

        [Test]
        public void PlateOpensTheGateAndTheRigInTheGatewayKeepsItOpen()
        {
            var cfg = ScriptableObject.CreateInstance<SlapstickConfig>(); _made.Add(cfg);
            var plate = new GameObject("Plate"); _made.Add(plate);
            var gate = new GameObject("Gate"); _made.Add(gate); gate.transform.position = new Vector3(0f, 0f, 12f);
            var latch = plate.AddComponent<GateLatch>(); latch.Cfg = cfg;
            latch.Setup(gate.transform, null, new Vector3(1.4f, 0.5f, 1.4f), Vector3.up * 5.4f, new Vector3(0f, 2f, 12f), new Vector3(7.5f, 3f, 3.5f), Quaternion.identity, 2f);
            Physics.SyncTransforms();
            Run(1f, latch);
            Assert.AreEqual(GateLatch.State.Closed, latch.Phase, "nothing on the plate: the gate stays shut");
            Assert.AreEqual(0f, gate.transform.position.y, 1e-3f);
            GameObject rider = Body("Rider", new Vector3(0f, 0.6f, 0f), new Vector3(0.5f, 1.2f, 0.5f), 75f); Physics.SyncTransforms();
            Run(3f, latch);
            Assert.AreEqual(GateLatch.State.Open, latch.Phase, "a 75 kg rider on the plate opens it");
            Assert.Greater(gate.transform.position.y, 5f, "the portcullis is lifted clear of the road");
            Object.DestroyImmediate(rider); GameObject rig = Body("Rig", new Vector3(0f, 1f, 12f), new Vector3(2.6f, 2f, 6f), 1800f); Physics.SyncTransforms();
            Run(8f, latch);   // far past the 2 s hold
            Assert.AreEqual(GateLatch.State.Open, latch.Phase, "the rig is still in the gateway: the gate may not drop on it");
            Object.DestroyImmediate(rig); Physics.SyncTransforms();
            Run(6f, latch);
            Assert.AreEqual(GateLatch.State.Closed, latch.Phase, "once the gateway is clear the gate closes");
            Assert.Less(gate.transform.position.y, 0.5f, "and is back down across the road");
        }

        private (GateLatch latch, GameObject gate) Latch(float hold)
        {
            var cfg = ScriptableObject.CreateInstance<SlapstickConfig>(); _made.Add(cfg);
            var plate = new GameObject("Plate"); _made.Add(plate); plate.transform.position = new Vector3(40f, 0f, 0f);
            var gate = new GameObject("Gate"); _made.Add(gate); gate.transform.position = new Vector3(0f, 0f, 12f);
            var latch = plate.AddComponent<GateLatch>(); latch.Cfg = cfg;
            latch.Setup(gate.transform, null, new Vector3(1.4f, 0.5f, 1.4f), Vector3.up * 5.4f, new Vector3(0f, 2f, 12f), new Vector3(7.5f, 3f, 3.5f), Quaternion.identity, hold);
            return (latch, gate);
        }

        [Test]
        public void ARiderOnFootInTheGatewayHoldsTheGateOpenPastItsTimer()
        {
            var (latch, gate) = Latch(1f);
            var rider = new GameObject("Rider"); _made.Add(rider); rider.transform.position = new Vector3(0f, 0f, 12f);   // a CharacterController has no Rigidbody: only FillRiders sees it
            SlapstickWorld.FillRiders = l => l.Add(rider.transform);
            Body("Plate presser", new Vector3(40f, 0.6f, 0f), new Vector3(0.5f, 1.2f, 0.5f), 75f); Physics.SyncTransforms();
            Run(2f, latch);
            Assert.AreEqual(GateLatch.State.Open, latch.Phase);
            Object.DestroyImmediate(GameObject.Find("Plate presser")); Physics.SyncTransforms();
            Run(10f, latch);
            Assert.AreEqual(GateLatch.State.Open, latch.Phase, "a rider standing in the gateway is never shut in");
            Assert.Greater(gate.transform.position.y, 5f);
            rider.transform.position = new Vector3(0f, 0f, 30f);
            Run(6f, latch);
            Assert.AreEqual(GateLatch.State.Closed, latch.Phase, "the gate still closes behind a team that has walked on");
            Assert.Less(gate.transform.position.y, 0.5f);
        }

        [Test]
        public void ALightPropInTheGatewayHoldsItButABarrelOfDustDoesNot()
        {
            var (latch, gate) = Latch(1f);
            GameObject crate = Body("Crate", new Vector3(0f, 1f, 12f), new Vector3(1f, 1f, 1f), 40f); Physics.SyncTransforms();
            latch.Step(Dt);   // tick once, then force open via the plate
            Body("Presser", new Vector3(40f, 0.6f, 0f), new Vector3(0.5f, 1.2f, 0.5f), 75f); Physics.SyncTransforms();
            Run(2f, latch);
            Object.DestroyImmediate(GameObject.Find("Presser")); Physics.SyncTransforms();
            Run(8f, latch);
            Assert.AreEqual(GateLatch.State.Open, latch.Phase, "a 40 kg crate would be crushed: gate stays up");
            Object.DestroyImmediate(crate); GameObject dust = Body("Dust", new Vector3(0f, 1f, 12f), new Vector3(0.2f, 0.2f, 0.2f), 2f); Physics.SyncTransforms();
            Run(6f, latch);
            Assert.AreEqual(GateLatch.State.Closed, latch.Phase, "a 2 kg scrap does not jam the gate open");
        }

        [Test]
        public void AClosingGateStopsAndRisesAgainWhenARiderWalksUnderIt()
        {
            var (latch, gate) = Latch(1f);
            Body("Presser", new Vector3(40f, 0.6f, 0f), new Vector3(0.5f, 1.2f, 0.5f), 75f); Physics.SyncTransforms();
            Run(2f, latch);
            Object.DestroyImmediate(GameObject.Find("Presser")); Physics.SyncTransforms();
            Run(2.5f, latch);   // hold (1 s) + clear delay (1.5 s) spent, gate has begun to come down
            Assert.AreEqual(GateLatch.State.Closed, latch.Phase);
            float h = gate.transform.position.y;
            Assert.Less(h, 5.3f, "closing");
            Assert.Greater(h, 1f, "not shut yet");
            var rider = new GameObject("Rider"); _made.Add(rider); rider.transform.position = new Vector3(0f, 0f, 12f);
            SlapstickWorld.FillRiders = l => l.Add(rider.transform);
            Run(1f, latch);
            Assert.AreEqual(GateLatch.State.Open, latch.Phase, "it stops closing onto the rider");
            Assert.Greater(gate.transform.position.y, h - 0.6f, "and never got lower than a hand's breadth below where it was");
            Run(3f, latch);
            Assert.Greater(gate.transform.position.y, 5f, "back up at full height");
        }

        [Test]
        public void AFullyShutGateDoesNotOpenForSomeoneJustStandingAtIt()
        {
            var (latch, gate) = Latch(1f);
            var rider = new GameObject("Rider"); _made.Add(rider); rider.transform.position = new Vector3(0f, 0f, 10f);
            SlapstickWorld.FillRiders = l => l.Add(rider.transform);
            Run(5f, latch);
            Assert.AreEqual(GateLatch.State.Closed, latch.Phase, "the challenge stays: a shut gate needs the plate or the solo fallback");
            Assert.AreEqual(0f, gate.transform.position.y, 1e-3f);
        }

        [Test]
        public void ARigWaitingInFrontOfTheGateOpensItWithoutAnyPlate()
        {
            var cfg = ScriptableObject.CreateInstance<SlapstickConfig>(); _made.Add(cfg);
            var plate = new GameObject("Plate"); _made.Add(plate); plate.transform.position = new Vector3(40f, 0f, 0f);
            var gate = new GameObject("Gate"); _made.Add(gate); gate.transform.position = new Vector3(0f, 0f, 12f);
            var latch = plate.AddComponent<GateLatch>(); latch.Cfg = cfg;
            latch.Setup(gate.transform, null, new Vector3(1.4f, 0.5f, 1.4f), Vector3.up * 5.4f, new Vector3(0f, 2f, 12f), new Vector3(7.5f, 3f, 3.5f), Quaternion.identity, 8f);
            latch.SetupAuto(10f, new Vector3(0f, 1.5f, 3f), new Vector3(9f, 3f, 8f), Quaternion.identity);
            GameObject barrel = Body("Barrel", new Vector3(0f, 1f, 3f), new Vector3(1f, 1f, 1f), 60f); Physics.SyncTransforms();
            Run(14f, latch);
            Assert.AreEqual(GateLatch.State.Closed, latch.Phase, "a light barrel waiting does nothing");
            Object.DestroyImmediate(barrel);
            GameObject rig = Body("Rig", new Vector3(0f, 1f, 3f), new Vector3(2.6f, 2f, 6f), 1800f); Physics.SyncTransforms();
            Run(6f, latch);
            Assert.AreEqual(GateLatch.State.Closed, latch.Phase);
            Assert.Greater(latch.WaitFraction, 0.3f, "countdown running");
            Assert.IsTrue(latch.PromptActive, "a pill over the gate shows the countdown to a waiting solo driver");
            Assert.AreEqual("Gate opening", latch.PromptVerb);
            Assert.AreEqual("4 s", latch.PromptTarget, "6 s of 10 waited -> 4 s left");
            Assert.Greater(gate.transform.position.y, 0.1f, "the gate creeps up as the cue");
            Assert.Less(gate.transform.position.y, 1.5f, "but is not open yet");
            Run(7f, latch);
            Assert.AreEqual(GateLatch.State.Open, latch.Phase, "10 s of waiting lifts the gate");
            Assert.AreEqual(1, latch.AutoOpens);
            Assert.IsFalse(latch.PromptActive, "no pill once it is open");
            Run(2f, latch);
            Assert.Greater(gate.transform.position.y, 5f);
        }

        [Test]
        public void ADriverWhoLeavesTheWaitingBoxResetsTheCountdown()
        {
            var cfg = ScriptableObject.CreateInstance<SlapstickConfig>(); _made.Add(cfg);
            var plate = new GameObject("Plate"); _made.Add(plate); plate.transform.position = new Vector3(40f, 0f, 0f);
            var gate = new GameObject("Gate"); _made.Add(gate); gate.transform.position = new Vector3(0f, 0f, 12f);
            var latch = plate.AddComponent<GateLatch>(); latch.Cfg = cfg;
            latch.Setup(gate.transform, null, new Vector3(1.4f, 0.5f, 1.4f), Vector3.up * 5.4f, new Vector3(0f, 2f, 12f), new Vector3(7.5f, 3f, 3.5f), Quaternion.identity, 2f);
            latch.SetupAuto(10f, new Vector3(0f, 1.5f, 3f), new Vector3(9f, 3f, 8f), Quaternion.identity);
            GameObject rig = Body("Rig", new Vector3(0f, 1f, 3f), new Vector3(2.6f, 2f, 6f), 1800f); Physics.SyncTransforms();
            Run(5f, latch);
            rig.transform.position = new Vector3(0f, 1f, -60f); Physics.SyncTransforms();
            Run(4f, latch);
            Assert.Less(latch.WaitFraction, 0.1f, "drained after leaving");
            Assert.AreEqual(GateLatch.State.Closed, latch.Phase);
        }

        [Test]
        public void ADrawbridgeLowersItselfForAWaitingRigAndLocksDown()
        {
            var cfg = ScriptableObject.CreateInstance<SlapstickConfig>(); _made.Add(cfg);
            cfg.WinchAutoSeconds = 8f;
            var root = new GameObject("Bridge"); _made.Add(root);
            var bridge = root.AddComponent<Drawbridge>(); bridge.Cfg = cfg;
            bridge.Setup(null, null, null, null);
            bridge.SetupAuto(cfg.WinchAutoSeconds, new Vector3(0f, 1.5f, -16f), new Vector3(8f, 3f, 10f));
            GameObject rig = Body("Rig", new Vector3(0f, 1f, -16f), new Vector3(2.6f, 2f, 6f), 1800f); Physics.SyncTransforms();
            for (float t = 0f; t < 7f; t += Dt) { bridge.Step(Dt); Physics.Simulate(Dt); }
            Assert.AreEqual(0f, bridge.Progress, 1e-3f, "still raised before the countdown ends");
            for (float t = 0f; t < 12f; t += Dt) { bridge.Step(Dt); Physics.Simulate(Dt); }
            Assert.IsTrue(bridge.Passable, "nobody cranked, and the deck came down by itself");
            Assert.AreEqual(1, bridge.AutoLowers);
            Assert.AreEqual(SlapstickRules.WinchPhase.Locked, bridge.Phase);
        }
    }
}
