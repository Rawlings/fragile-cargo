using FragileCargo.Core.Build;
using FragileCargo.VehiclePhysics.Greybox;
using NUnit.Framework;
using UnityEngine;

namespace FragileCargo.VehiclePhysics.Tests
{
    /// <summary>Owner rule: a put-down piece is anchored (kinematic) from its first frame. A plank laid across a gap with nothing underneath must hold a full-throttle car, and not move a millimetre (real PhysX, manual stepping).</summary>
    public class FreePlankDriveTests
    {
        private const float Dt = 0.02f;
        private SimulationMode _prev;
        private VehicleConfig _config;
        private GameObject _near, _far;

        [SetUp]
        public void SetUp()
        {
            _prev = Physics.simulationMode;
            Physics.simulationMode = SimulationMode.Script;
            _config = ScriptableObject.CreateInstance<VehicleConfig>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_near);
            Object.DestroyImmediate(_far);
            Object.DestroyImmediate(_config);
            Physics.simulationMode = _prev;
        }

        private static GameObject Slab(string name, float z0, float z1)
        {
            var g = new GameObject(name);
            g.transform.position = new Vector3(0f, -0.5f, (z0 + z1) * 0.5f);
            g.AddComponent<BoxCollider>().size = new Vector3(400f, 1f, Mathf.Abs(z1 - z0));
            return g;
        }

        [Test]
        public void AnchoredPlankAcrossAGapHoldsTheCar()
        {
            foreach (FreePieceDef f in FreePieceDef.Defaults())
            {
                if (f.Shape != FreeShape.Board) continue;
                float length = f.Length, gap = Mathf.Min(length - 2.2f, 5f);
                _near = Slab("near", -300f, -gap * 0.5f);
                _far = Slab("far", gap * 0.5f, 300f);
                var plank = new GameObject("Piece");
                plank.transform.position = new Vector3(0f, f.Thickness * 0.5f, 0f);
                var rb = plank.AddComponent<Rigidbody>();
                var root = new GameObject("Colliders").transform;
                root.SetParent(plank.transform, false);
                var holder = new GameObject("c");
                holder.transform.SetParent(root, false);
                FreeBodyKit.BuildCollider(root, holder, f, length);
                FreeBodyKit.ApplyBody(rb, f, length);
                rb.isKinematic = true; // what NetworkedBuildPiece does from its first frame
                Physics.SyncTransforms();
                Vector3 p0 = rb.position;
                RaycastVehicle car = GreyboxVehicleBuilder.Build(_config, new Vector3(0f, 0.9f, -14f), Quaternion.identity);
                car.AutoStep = false;
                Physics.SyncTransforms();
                float maxDisp = 0f, minY = 99f;
                for (int i = 0; i < 700; i++)
                {
                    car.SetInput(new VehicleInput { Throttle = 1f });
                    car.Step(Dt);
                    Physics.Simulate(Dt);
                    maxDisp = Mathf.Max(maxDisp, (rb.position - p0).magnitude);
                    minY = Mathf.Min(minY, car.Telemetry.Position.y);
                }

                car.Step(0.0001f);
                float carZ = car.Telemetry.Position.z;
                bool crossed = carZ > gap * 0.5f + 3f && minY > -0.5f;
                TestContext.WriteLine("[GAPCROSS] " + f.Kind + " length=" + length.ToString("F1") + " gap=" + gap.ToString("F1") + " disp_cm=" + (maxDisp * 100f).ToString("F2") + " carZ=" + carZ.ToString("F1") + " minY=" + minY.ToString("F2") + " crossed=" + crossed);
                Assert.IsTrue(crossed, f.Kind + ": car did not cross the gap");
                Assert.AreEqual(0f, maxDisp, 1e-4f, f.Kind + " moved");
                Object.DestroyImmediate(car.gameObject);
                Object.DestroyImmediate(plank);
                Object.DestroyImmediate(_near);
                Object.DestroyImmediate(_far);
            }
        }
    }
}
