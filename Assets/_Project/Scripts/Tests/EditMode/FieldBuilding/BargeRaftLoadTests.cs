using FragileCargo.Core.Level;
using NUnit.Framework;
using UnityEngine;

namespace FragileCargo.FieldBuilding.Tests
{
    /// <summary>D-raft-2: the 8 x 22 m raft keeps its deck level under an off-centre rig load while the current carries it (real PhysX, script-stepped).</summary>
    public sealed class BargeRaftLoadTests
    {
        private SimulationMode _mode;

        [SetUp] public void SetUp() { _mode = Physics.simulationMode; Physics.simulationMode = SimulationMode.Script; }
        [TearDown] public void TearDown() { Physics.simulationMode = _mode; }

        [TestCase(2500f, 8f)]
        [TestCase(4000f, 7f)]
        [TestCase(3500f, -8f)]
        public void RaftStaysLevelUnderOffCentreLoad(float loadKg, float offset)
        {
            var cfg = ScriptableObject.CreateInstance<BargeConfig>();
            cfg.Size = new Vector3(8f, 1.1f, 22f); cfg.Mass = 10000f; cfg.WaterLevel = -0.45f; cfg.RestDraft = 0.6f; cfg.PointsPerSide = 6; cfg.AngularDamping = 6f;
            cfg.RideEnabled = true; cfg.RideSpeed = 2f;
            var go = new GameObject("Raft");
            var rb = go.AddComponent<Rigidbody>();
            go.AddComponent<BoxCollider>().size = cfg.Size;
            var barge = go.AddComponent<Barge>();
            barge.AutoStep = false;
            go.transform.position = new Vector3(40f, -0.45f - 0.6f + 0.55f, AmazonHeight.RiverCenterAt(40f));
            barge.Configure(cfg);
            barge.Moored = false;
            var rig = GameObject.CreatePrimitive(PrimitiveType.Cube);
            rig.transform.localScale = new Vector3(2.4f, 1.2f, 6f);
            rig.transform.position = go.transform.position + new Vector3(0f, 0.55f + 0.8f, offset);
            var rrb = rig.AddComponent<Rigidbody>(); rrb.mass = loadKg;
            float maxTilt = 0f, minTop = 9f, maxTop = -9f;
            for (int i = 0; i < 50 * 40; i++)
            {
                barge.Step(0.02f);
                Physics.Simulate(0.02f);
                if (i > 50 * 6)
                {
                    maxTilt = Mathf.Max(maxTilt, Vector3.Angle(go.transform.up, Vector3.up));
                    float top = go.transform.position.y + 0.55f;
                    minTop = Mathf.Min(minTop, top); maxTop = Mathf.Max(maxTop, top);
                }
            }

            TestContext.WriteLine("load " + loadKg + " kg at z+" + offset + ": max tilt " + maxTilt.ToString("F2") + " deg, deck top y " + minTop.ToString("F2") + ".." + maxTop.ToString("F2") + ", x " + go.transform.position.x.ToString("F1") + ", rig y " + rig.transform.position.y.ToString("F2"));
            Assert.Less(maxTilt, 4f, "raft tilted");
            Assert.Greater(minTop, -0.45f, "deck awash"); Assert.Less(maxTop, 0.25f, "deck too high");
            Object.DestroyImmediate(go); Object.DestroyImmediate(rig); Object.DestroyImmediate(cfg);
        }
    }
}
