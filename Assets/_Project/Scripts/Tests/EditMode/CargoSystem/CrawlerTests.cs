using FragileCargo.Core;
using FragileCargo.VehiclePhysics;
using FragileCargo.VehiclePhysics.Greybox;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FragileCargo.CargoSystem.Tests
{
    /// <summary>Off-road crawler feel: the shipped car + trailer at full throttle over lips, a plank and a mud strip must cross and keep most of its speed.</summary>
    public class CrawlerTests
    {
        private const float Dt = 0.02f, ObstacleZ = 40f;
        private SimulationMode _previousMode;
        private GameObject _ground, _obstacle;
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
            TearDownRig();
            Object.DestroyImmediate(_ground);
            Physics.simulationMode = _previousMode;
        }

        private void TearDownRig()
        {
            if (_obstacle != null) Object.DestroyImmediate(_obstacle);
            if (_trailer != null) Object.DestroyImmediate(_trailer.gameObject);
            if (_car != null) Object.DestroyImmediate(_car.gameObject);
            _obstacle = null; _trailer = null; _car = null;
        }

        private void Build()
        {
            var carCfg = AssetDatabase.LoadAssetAtPath<VehicleConfig>("Assets/_Project/ScriptableObjects/Vehicles/VehicleConfig_Junker.asset");
            var trCfg = AssetDatabase.LoadAssetAtPath<VehicleConfig>("Assets/_Project/ScriptableObjects/Vehicles/VehicleConfig_Trailer.asset");
            var hitch = AssetDatabase.LoadAssetAtPath<HitchConfig>("Assets/_Project/ScriptableObjects/Cargo/HitchConfig.asset");
            _car = GreyboxVehicleBuilder.Build(carCfg, new Vector3(0f, 1.1f, 0f), Quaternion.identity);
            _car.AutoStep = false;
            Vector3 origin = _car.transform.TransformPoint(hitch.AnchorOnTow) - hitch.AnchorOnTrailer;
            _trailer = GreyboxVehicleBuilder.Build(trCfg, GreyboxVehicleBuilder.TrailerLayout, origin, Quaternion.identity, name: "T");
            _trailer.AutoStep = false;
            Hitch.Attach(_car.Body, _trailer.Body, hitch);
            Physics.SyncTransforms();
        }

        // Drives at full throttle through a box obstacle (height h, length len, centred at ObstacleZ). Returns min forward speed from the moment the nose reaches it
        // until the car has cleared it, and the final z.
        private void Cross(float entry, float h, float len, SurfaceGripConfig mud, out float minSpeed, out float endZ, out float exitSpeed)
        {
            TearDownRig();
            Build();
            _obstacle = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _obstacle.transform.localScale = new Vector3(30f, h, len);
            _obstacle.transform.position = new Vector3(0f, h * 0.5f, ObstacleZ);
            if (mud != null) _obstacle.AddComponent<SurfaceGripZone>().Config = mud;
            Physics.SyncTransforms();
            for (int i = 0; i < 100; i++) { _car.SetInput(default); _car.Step(Dt); _trailer.SetInput(default); _trailer.Step(Dt); Physics.Simulate(Dt); }
            _car.Body.linearVelocity = Vector3.forward * entry;
            _trailer.Body.linearVelocity = Vector3.forward * entry;
            minSpeed = entry; exitSpeed = entry;
            var trace = new System.Text.StringBuilder();
            float start = ObstacleZ - len * 0.5f - 3f, end = ObstacleZ + len * 0.5f + 8f;
            for (int i = 0; i < 1500; i++)
            {
                _car.SetInput(new VehicleInput { Throttle = 1f }); _car.Step(Dt);
                _trailer.SetInput(default); _trailer.Step(Dt);
                Physics.Simulate(Dt);
                float z = _car.transform.position.z;
                float v = Vector3.Dot(_car.Body.linearVelocity, Vector3.forward);
                if (i % 10 == 0) trace.Append(z.ToString("F1")).Append(':').Append(v.ToString("F1")).Append(' ');
                if (z > start && z < end) minSpeed = Mathf.Min(minSpeed, v);
                if (z >= end) { exitSpeed = v; break; }
            }

            endZ = _car.transform.position.z;
            TestContext.WriteLine("TRACE h=" + h + " " + trace);
        }

        private string Row(string name, float entry, float h, float len, SurfaceGripConfig mud, out float min)
        {
            Cross(entry, h, len, mud, out min, out float z, out float exit);
            string s = name + " entry=" + entry + " min=" + min.ToString("F2") + " (" + (min / entry * 100f).ToString("F0") + "%) exit=" + exit.ToString("F2") + " endZ=" + z.ToString("F1");
            TestContext.WriteLine("CRAWL " + s);
            bool crossed = z >= ObstacleZ + len * 0.5f + 8f;
            Assert.IsTrue(crossed, "did not cross: " + s);
            return s;
        }

        private static SurfaceGripConfig Mud(float grip, float roll)
        {
            var c = ScriptableObject.CreateInstance<SurfaceGripConfig>();
            c.GripMultiplier = grip; c.ExtraRollingResistance = roll;
            return c;
        }

        [TestCase(0.2f, 12f), TestCase(0.3f, 12f), TestCase(0.2f, 4f), TestCase(0.3f, 4f), TestCase(0.3f, 1.5f)]  // >= 0.5 m steps must stop the car (PaceTests.Step)
        public void Lip(float h, float entry)
        {
            Row("lip" + h, entry, h, 30f, null, out float min);
            if (h < 0.35f) Assert.Greater(min, entry * 0.4f, "lost too much speed on the lip");
        }

        [Test]
        public void PlankOnGround()
        {
            Cross(12f, 0.08f, 0.35f, null, out float min, out float z, out _);
            TestContext.WriteLine("CRAWL plank min=" + min.ToString("F2") + " endZ=" + z.ToString("F1"));
            Assert.Greater(z, ObstacleZ + 8f);
            Assert.Greater(min, 12f * 0.4f);
        }

        [TestCase(0.7f, 0.18f), TestCase(0.4f, 0.3f), TestCase(1f, 0f), TestCase(1f, 0.18f), TestCase(0.7f, 0f)]
        public void MudStrip(float grip, float roll)
        {
            var mud = Mud(grip, roll);
            Cross(12f, 0.01f, 20f, mud, out float min, out float z, out _);
            TestContext.WriteLine("CRAWL mud grip=" + grip + " roll=" + roll + " min=" + min.ToString("F2") + " endZ=" + z.ToString("F1"));
            Assert.Greater(z, ObstacleZ + 18f, "stuck in mud");
            Assert.Greater(min, 12f * 0.4f);
        }

        [Test]
        public void MudStripFromSlowStart()
        {
            var mud = Mud(0.7f, 0.18f);
            Cross(5f, 0.01f, 20f, mud, out float min, out float z, out _);
            TestContext.WriteLine("CRAWL mud-slow min=" + min.ToString("F2") + " endZ=" + z.ToString("F1"));
            Assert.Greater(z, ObstacleZ + 18f);
        }
    }
}
