using FragileCargo.Core.Level;
using FragileCargo.VehiclePhysics;
using FragileCargo.VehiclePhysics.Greybox;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FragileCargo.CargoSystem.Tests
{
    /// <summary>Soft sand on the real bus (+ loaded trailer): severely slowed, never dead-stopped; firm ground untouched; boards and tyre chains help.</summary>
    public class SandDriveTests
    {
        private const float Dt = 0.02f;
        private SimulationMode _previousMode;
        private GameObject _ground;
        private RaycastVehicle _car, _trailer;

        [SetUp]
        public void SetUp()
        {
            _previousMode = Physics.simulationMode;
            Physics.simulationMode = SimulationMode.Script;
            _ground = new GameObject("TestGround");
            _ground.transform.position = new Vector3(0f, -0.5f, 0f);
            _ground.AddComponent<BoxCollider>().size = new Vector3(4000f, 1f, 4000f);
        }

        [TearDown]
        public void TearDown()
        {
            if (_trailer != null) Object.DestroyImmediate(_trailer.gameObject);
            if (_car != null) Object.DestroyImmediate(_car.gameObject);
            Object.DestroyImmediate(_ground);
            Physics.simulationMode = _previousMode;
        }

        private void Build(bool withTrailer, System.Func<float, float, float> soft, float boards = 0f, bool chains = false)
        {
            var carCfg = AssetDatabase.LoadAssetAtPath<VehicleConfig>("Assets/_Project/ScriptableObjects/Vehicles/VehicleConfig_Junker.asset");
            var trCfg = AssetDatabase.LoadAssetAtPath<VehicleConfig>("Assets/_Project/ScriptableObjects/Vehicles/VehicleConfig_Trailer.asset");
            var hitch = AssetDatabase.LoadAssetAtPath<HitchConfig>("Assets/_Project/ScriptableObjects/Cargo/HitchConfig.asset");
            _car = GreyboxVehicleBuilder.Build(carCfg, new Vector3(0f, 1.1f, 0f), Quaternion.identity);
            _car.AutoStep = false;
            Configure(_car, soft, boards, chains);
            if (!withTrailer) return;
            Vector3 origin = _car.transform.TransformPoint(hitch.AnchorOnTow) - hitch.AnchorOnTrailer;
            _trailer = GreyboxVehicleBuilder.Build(trCfg, GreyboxVehicleBuilder.TrailerLayout, origin, Quaternion.identity, name: "T");
            _trailer.AutoStep = false;
            _trailer.Body.mass += 450f; // the crate and its load
            Configure(_trailer, soft, boards, false);
            Hitch.Attach(_car.Body, _trailer.Body, hitch);
            Physics.SyncTransforms();
        }

        private static void Configure(RaycastVehicle v, System.Func<float, float, float> soft, float boards, bool chains)
        {
            v.SoftnessAt = soft;
            v.SoftnessOnAnyGround = true;
            v.SandBoardCover = boards;
            v.MudGripRelief = chains ? 0.85f : 0f;
            v.MudDragRelief = chains ? 0.35f : 0f;
        }

        /// <summary>Full throttle from rest for <paramref name="seconds"/>; returns (distance, final forward speed).</summary>
        private (float dist, float speed, float peak) Floor(float seconds)
        {
            Vector3 p0 = _car.transform.position;
            float peak = 0f;
            int n = Mathf.RoundToInt(seconds / Dt);
            for (int i = 0; i < n; i++)
            {
                _car.SetInput(new VehicleInput { Throttle = 1f }); _car.Step(Dt);
                if (_trailer != null) { _trailer.SetInput(default); _trailer.Step(Dt); }
                Physics.Simulate(Dt);
                peak = Mathf.Max(peak, _car.Telemetry.ForwardSpeed);
            }

            return (Vector3.Distance(p0, _car.transform.position), _car.Telemetry.ForwardSpeed, peak);
        }

        private static float Deep(float x, float z) => 1f;
        private static float Firm(float x, float z) => 0f;

        [TestCase(true)]
        [TestCase(false)]
        public void DeepSandSlowsButNeverStopsTheBus(bool withTrailer)
        {
            Build(withTrailer, Deep);
            var r = Floor(40f);
            TestContext.WriteLine("SAND deep trailer={0}: 40 s full throttle from rest: {1:F0} m, final {2:F2} m/s", withTrailer, r.dist, r.speed);
            Assert.Greater(r.dist, 25f, "must creep away from a standstill on deep sand (no soft-lock)");
            Assert.That(r.speed, Is.InRange(0.6f, 3.5f), "awfully slow (a crawl, owner 2026-12-14), but not a dead stop");
        }

        [Test]
        public void DeepSandWithTrailerIsWalkingPace()
        {
            Build(true, Deep);
            var r = Floor(40f);
            Assert.That(r.speed, Is.InRange(0.6f, 2.5f), "loaded rig on deep sand: a crawl, about 1-2 m/s");
        }

        [Test]
        public void FirmGroundIsUntouched()
        {
            Build(true, null);
            var none = Floor(12f);
            TearDown(); SetUp();
            Build(true, Firm);
            var firm = Floor(12f);
            TestContext.WriteLine("SAND firm: no field {0:F1} m / {1:F2} m/s, field=0 {2:F1} m / {3:F2} m/s", none.dist, none.speed, firm.dist, firm.speed);
            Assert.AreEqual(none.dist, firm.dist, none.dist * 0.01f);
            Assert.AreEqual(none.speed, firm.speed, 0.1f);
        }

        [Test]
        public void BoardsAndChainsImproveDeepSand()
        {
            Build(true, Deep);
            float bare = Floor(15f).dist;
            TearDown(); SetUp();
            Build(true, Deep, boards: 0.5f);
            float half = Floor(15f).dist;
            TearDown(); SetUp();
            Build(true, Deep, boards: 1f);
            float full = Floor(15f).dist;
            TearDown(); SetUp();
            Build(true, Deep, chains: true);
            float chained = Floor(15f).dist;
            TearDown(); SetUp();
            Build(true, null);
            float road = Floor(15f).dist;
            TestContext.WriteLine("SAND 15 s distance: bare {0:F0} m, half boards {1:F0}, full boards {2:F0}, chains {3:F0}, firm road {4:F0}", bare, half, full, chained, road);
            Assert.Greater(half, bare * 1.05f);
            Assert.Greater(chained, bare * 1.05f);
            Assert.AreEqual(road, full, road * 0.02f, "fully boarded sand drives like firm ground");
            Assert.Greater(road, bare * 1.5f, "deep sand severely slows the rig");
        }
    }
}
