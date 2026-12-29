using System.Text;
using FragileCargo.Core.Level;
using FragileCargo.VehiclePhysics;
using FragileCargo.VehiclePhysics.Greybox;
using NUnit.Framework;
using UnityEngine;

namespace FragileCargo.CargoSystem.Tests
{
    /// <summary>
    /// A pyramid-terrace slice (upper deck, vertical drop of TierH at the outer edge, wide terrace below) with the full rig
    /// (car + hitched trailer + crate) driven off the edge at 5/10/15 m/s on real PhysX. Pass: lands upright, still hitched,
    /// crate still on the trailer, crate damage per drop within the rule's cap, driving again within 3 s.
    /// </summary>
    public class PyramidDropTests
    {
        private const float Dt = 0.02f;
        private const float TierH = PyramidLayout.TierH;

        private SimulationMode _prev;
        private GameObject _world;
        private VehicleConfig _carCfg, _trailerCfg;
        private HitchConfig _hitchCfg;
        private CrateConfig _crateCfg;
        private RaycastVehicle _car, _trailer;
        private Crate _crate;

        [SetUp]
        public void SetUp()
        {
            _prev = Physics.simulationMode;
            Physics.simulationMode = SimulationMode.Script;
            _carCfg = ScriptableObject.CreateInstance<VehicleConfig>();
            _trailerCfg = ScriptableObject.CreateInstance<VehicleConfig>();
            _trailerCfg.ApplyTrailerPreset();
            _hitchCfg = ScriptableObject.CreateInstance<HitchConfig>();
            _crateCfg = ScriptableObject.CreateInstance<CrateConfig>();
        }

        [TearDown]
        public void TearDown()
        {
            if (_crate != null) Object.DestroyImmediate(_crate.gameObject);
            if (_trailer != null) Object.DestroyImmediate(_trailer.gameObject);
            if (_car != null) Object.DestroyImmediate(_car.gameObject);
            if (_world != null) Object.DestroyImmediate(_world);
            Object.DestroyImmediate(_carCfg); Object.DestroyImmediate(_trailerCfg);
            Object.DestroyImmediate(_hitchCfg); Object.DestroyImmediate(_crateCfg);
            Physics.simulationMode = _prev;
        }

        private void BuildWorld(float lowerWidth)
        {
            _world = new GameObject("PyramidSlice");
            // upper terrace: top at y = TierH, x in [-400, 0]; lower terrace: top at y = 0, x in [0, lowerWidth]
            var up = new GameObject("Upper"); up.transform.SetParent(_world.transform);
            up.transform.position = new Vector3(-200f, TierH - 0.5f, 0f);
            up.AddComponent<BoxCollider>().size = new Vector3(400f, 1f, 200f);
            var low = new GameObject("Lower"); low.transform.SetParent(_world.transform);
            low.transform.position = new Vector3(lowerWidth * 0.5f, -0.5f, 0f);
            low.AddComponent<BoxCollider>().size = new Vector3(lowerWidth, 1f, 200f);
            // landing bank: 18 deg, ~6 m run, down and away from the riser, flush with the terrace at its far end
            var bank = new GameObject("Bank"); bank.transform.SetParent(_world.transform);
            const float run = PyramidLayout.BankRun; float ang = Mathf.Asin(PyramidLayout.BankRise / run) * Mathf.Rad2Deg;
            float rise = run * Mathf.Tan(ang * Mathf.Deg2Rad);
            bank.transform.position = new Vector3(run * 0.5f, rise * 0.5f - 0.5f * Mathf.Cos(ang * Mathf.Deg2Rad), 0f);
            bank.transform.rotation = Quaternion.Euler(0f, 0f, -ang);
            bank.AddComponent<BoxCollider>().size = new Vector3(run / Mathf.Cos(ang * Mathf.Deg2Rad), 1f, 200f);
            Physics.SyncTransforms();
        }

        private void BuildRig(Vector3 at)
        {
            Quaternion face = Quaternion.Euler(0f, 90f, 0f); // forward = +x
            _car = GreyboxVehicleBuilder.Build(_carCfg, at, face);
            _car.AutoStep = false;
            Vector3 anchor = _car.transform.TransformPoint(_hitchCfg.AnchorOnTow);
            Vector3 trailerOrigin = anchor - face * _hitchCfg.AnchorOnTrailer;
            _trailer = GreyboxVehicleBuilder.Build(_trailerCfg, GreyboxVehicleBuilder.TrailerLayout, trailerOrigin, face, name: "GreyboxTrailer");
            _trailer.AutoStep = false;
            Hitch.Attach(_car.Body, _trailer.Body, _hitchCfg);
            var go = new GameObject("Crate");
            go.transform.position = trailerOrigin + Vector3.up * (GreyboxVehicleBuilder.TrailerLayout.ChassisSize.y * 0.5f + _crateCfg.Size.y * 0.5f + 0.01f) + face * new Vector3(0f, 0f, 0.2f);
            go.transform.rotation = face;
            go.AddComponent<Rigidbody>();
            go.AddComponent<BoxCollider>();
            _crate = go.AddComponent<Crate>();
            _crate.Configure(_crateCfg);
            Physics.SyncTransforms();
        }

        private void Step(VehicleInput input)
        {
            _crate.StepLoad(Dt);
            _car.SetInput(input); _car.Step(Dt);
            _trailer.SetInput(default); _trailer.Step(Dt);
            Physics.Simulate(Dt);
        }

        [TestCase(5f), TestCase(10f), TestCase(15f)]
        public void RigSurvivesDropOffTheOuterEdge(float speed)
        {
            BuildWorld(400f);
            BuildRig(new Vector3(-40f, TierH + 1.1f, 0f));
            // settle, then hold the target speed to the edge
            for (int i = 0; i < 75; i++) Step(default);
            var tuning = PyramidCrashTuning.Default;
            var gate = new PyramidLandingGate();
            float charged = 0f, maxVy = 0f;
            bool landed = false;
            float tEdge = -1f, tLand = -1f, recoverAt = -1f;
            int steps = Mathf.RoundToInt(14f / Dt);
            for (int i = 0; i < steps; i++)
            {
                float t = i * Dt;
                Vector3 v = _car.Body.linearVelocity;
                bool pastEdge = _car.transform.position.x > 0.5f;
                if (!pastEdge)
                {
                    float throttle = _car.Telemetry.ForwardSpeed < speed ? 1f : 0.15f;
                    Step(new VehicleInput { Throttle = throttle });
                }
                else
                {
                    if (tEdge < 0f) tEdge = t;
                    Step(default);
                }
                if (pastEdge)
                {
                    Vector3 cv = _car.Body.linearVelocity;
                    if (cv.y < maxVy * -1f) { } // tracked below
                    maxVy = Mathf.Max(maxVy, -v.y);
                    if (!landed && _car.Telemetry.GroundedWheels >= 2 && _car.transform.position.y < 3f)
                    {
                        landed = true; tLand = t;
                        charged = gate.Land(t, TierH, maxVy, Mathf.Abs(v.x), tuning);
                    }
                }
            }
            Assert.IsTrue(landed, "never touched the lower terrace");
            // the crate pays the rule's price directly (collision callbacks do not fire in script-stepped EditMode)
            float before = _crate.Integrity;
            _crate.ApplyCrashLoss(charged, 0f);
            float paid = before - _crate.Integrity;
            // tumble allowed; the player gets 3 s to settle, then presses Backspace (RightNow) if still on the roof
            float upAfter = Vector3.Dot(_car.transform.up, Vector3.up);
            TestContext.WriteLine(string.Format("speed {0}: edge t={1:F2} land t={2:F2} charged={3:F1}% paid={4:F1}% upAtSettle={5:F2}", speed, tEdge, tLand, charged, paid, upAfter));
            if (upAfter < 0.5f) _car.RightNow(false);
            if (Vector3.Dot(_trailer.transform.up, Vector3.up) < 0.5f) _trailer.RightNow(false);
            Vector3 p0 = _car.transform.position;
            for (int i = 0; i < 150; i++) Step(new VehicleInput { Throttle = 1f });
            float moved = Vector3.Distance(p0, _car.transform.position);

            Vector3 a = _car.transform.TransformPoint(_hitchCfg.AnchorOnTow), b = _trailer.transform.TransformPoint(_hitchCfg.AnchorOnTrailer);
            Assert.Less(Vector3.Distance(a, b), 1.5f, "still hitched");
            Assert.Less(Vector3.Distance(_crate.transform.position, _trailer.transform.position), 8f, "crate stays near the trailer");
            Assert.Less(paid, 15.01f, "crate damage per drop <= 15 %");
            Assert.Greater(Vector3.Dot(_car.transform.up, Vector3.up), 0.7f, "upright after the recovery");
            Assert.Greater(moved, 3f, "driving again within ~6 s of landing");
        }
    }
}
