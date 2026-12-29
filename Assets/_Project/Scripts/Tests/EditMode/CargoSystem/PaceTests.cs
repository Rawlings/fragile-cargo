using FragileCargo.Core;
using FragileCargo.VehiclePhysics;
using FragileCargo.VehiclePhysics.Greybox;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FragileCargo.CargoSystem.Tests
{
    /// <summary>Heavy-truck pace: cruise, grade, mud, tall steps and jump distance of the shipped car + trailer (PhysX, scripted). Numbers land in the test log as PACE lines.</summary>
    public class PaceTests
    {
        private const float Dt = 0.02f;
        private SimulationMode _previousMode;
        private GameObject _ground;
        private readonly System.Collections.Generic.List<GameObject> _props = new();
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
            Clear();
            Object.DestroyImmediate(_ground);
            Physics.simulationMode = _previousMode;
        }

        private void Clear()
        {
            foreach (GameObject g in _props) if (g != null) Object.DestroyImmediate(g);
            _props.Clear();
            if (_trailer != null) Object.DestroyImmediate(_trailer.gameObject);
            if (_car != null) Object.DestroyImmediate(_car.gameObject);
            _trailer = null; _car = null;
        }

        private void Build(Vector3 pos, Quaternion rot)
        {
            var carCfg = AssetDatabase.LoadAssetAtPath<VehicleConfig>("Assets/_Project/ScriptableObjects/Vehicles/VehicleConfig_Junker.asset");
            var trCfg = AssetDatabase.LoadAssetAtPath<VehicleConfig>("Assets/_Project/ScriptableObjects/Vehicles/VehicleConfig_Trailer.asset");
            var hitch = AssetDatabase.LoadAssetAtPath<HitchConfig>("Assets/_Project/ScriptableObjects/Cargo/HitchConfig.asset");
            _car = GreyboxVehicleBuilder.Build(carCfg, pos, rot);
            _car.AutoStep = false;
            Vector3 origin = _car.transform.TransformPoint(hitch.AnchorOnTow) - rot * hitch.AnchorOnTrailer * 0f - _car.transform.rotation * hitch.AnchorOnTrailer;
            _trailer = GreyboxVehicleBuilder.Build(trCfg, GreyboxVehicleBuilder.TrailerLayout, origin, rot, name: "T");
            _trailer.AutoStep = false;
            Hitch.Attach(_car.Body, _trailer.Body, hitch);
            Physics.SyncTransforms();
        }

        private GameObject Box(Vector3 size, Vector3 pos, Quaternion rot, SurfaceGripConfig mud = null)
        {
            GameObject o = GameObject.CreatePrimitive(PrimitiveType.Cube);
            o.transform.localScale = size; o.transform.SetPositionAndRotation(pos, rot);
            if (mud != null) o.AddComponent<SurfaceGripZone>().Config = mud;
            _props.Add(o);
            Physics.SyncTransforms();
            return o;
        }

        private void Settle()
        {
            for (int i = 0; i < 100; i++) { _car.SetInput(default); _car.Step(Dt); _trailer.SetInput(default); _trailer.Step(Dt); Physics.Simulate(Dt); }
        }

        private void Tick(float throttle)
        {
            _car.SetInput(new VehicleInput { Throttle = throttle }); _car.Step(Dt);
            _trailer.SetInput(default); _trailer.Step(Dt);
            Physics.Simulate(Dt);
        }

        private float Fwd(Vector3 dir) => Vector3.Dot(_car.Body.linearVelocity, dir);
        private static SurfaceGripConfig Asset(string n) => AssetDatabase.LoadAssetAtPath<SurfaceGripConfig>("Assets/_Project/ScriptableObjects/Physics/" + n + ".asset");

        [Test]
        public void FlatCruise()
        {
            Build(new Vector3(0, 1.1f, 0), Quaternion.identity);
            Settle();
            string s = "";
            for (int i = 0; i < 1500; i++)
            {
                Tick(1f);
                if (i == 100 || i == 250 || i == 500 || i == 1000 || i == 1499) s += (i * Dt).ToString("F0") + "s=" + Fwd(Vector3.forward).ToString("F1") + " ";
            }
            TestContext.WriteLine("PACE flat " + s);
            Assert.Less(Fwd(Vector3.forward), 15.5f, "cruise stays under 15.5 m/s"); Assert.Greater(Fwd(Vector3.forward), 10f);
        }

        [TestCase(8f), TestCase(12f), TestCase(16f)]
        public void Grade(float deg)
        {
            Quaternion r = Quaternion.Euler(-deg, 0, 0);
            Vector3 dir = r * Vector3.forward;
            Build(new Vector3(0, 1.1f, 0), Quaternion.identity);
            Box(new Vector3(30, 1, 400), new Vector3(0, -0.5f, 0) + dir * 195f + Vector3.forward * 0f, r);
            // start on the flat, 6 m before the slope foot
            Settle();
            string s = ""; float v = 0;
            for (int i = 0; i < 1500; i++)
            {
                Tick(1f);
                if (i % 250 == 249) { v = Fwd(_car.transform.forward); s += (i * Dt).ToString("F0") + "s=" + v.ToString("F1") + "@z" + _car.transform.position.z.ToString("F0") + " "; }
            }
            TestContext.WriteLine("PACE grade" + deg + " " + s);
        }

        /// <summary>Mud pit 1 (24 m, SurfaceGrip_Mud): a rush at 12 m/s must carry the rig across (design: passable by rushing, no build step).</summary>
        [Test]
        public void MudPitCrossedAt12()
        {
            Build(new Vector3(0, 1.1f, 0), Quaternion.identity);
            Settle();
            _car.Body.linearVelocity = Vector3.forward * 12f; _trailer.Body.linearVelocity = Vector3.forward * 12f;
            Box(new Vector3(30, 0.01f, 24), new Vector3(0, 0f, 52f), Quaternion.identity, Asset("SurfaceGrip_Mud"));
            for (int i = 0; i < 1500; i++) Tick(1f);
            float z = _car.transform.position.z;
            TestContext.WriteLine("PACE pit rush endZ=" + z.ToString("F1"));
            Assert.Greater(z, 70f, "the rushed rig must be through the 24 m pit (z 40..64) with the trailer behind it");
        }

        /// <summary>Mud bog (36 m, SurfaceGrip_Bog): entered at 3 m/s with no traction mats the rig must stay slow or stall (design: lay mats or hit it fast).</summary>
        [Test]
        public void MudBogSlowWithoutMats()
        {
            Build(new Vector3(0, 1.1f, 38f), Quaternion.identity);
            Settle();
            _car.Body.linearVelocity = Vector3.forward * 3f; _trailer.Body.linearVelocity = Vector3.forward * 3f;
            Box(new Vector3(30, 0.01f, 36), new Vector3(0, 0f, 58f), Quaternion.identity, Asset("SurfaceGrip_Bog"));
            float peak = 0f;
            for (int i = 0; i < 1500; i++) { Tick(1f); if (i > 50 && _car.transform.position.z < 76f) peak = Mathf.Max(peak, Fwd(Vector3.forward)); }
            TestContext.WriteLine("PACE bog from 3 m/s peak=" + peak.ToString("F2") + " endZ=" + _car.transform.position.z.ToString("F1"));
            Assert.Less(peak, 5f, "no mats: the bog must not let a 3 m/s entry speed up");
            Assert.Less(_car.transform.position.z, 76f, "no mats: a 3 m/s entry must stall inside the bog (z 40..76), not get through");
        }

        /// <summary>The bog can still be rushed: a 12 m/s hit carries the rig through (design: "or a fast hit").</summary>
        [Test]
        public void MudBogCrossedAt12()
        {
            Build(new Vector3(0, 1.1f, 0), Quaternion.identity);
            Settle();
            _car.Body.linearVelocity = Vector3.forward * 12f; _trailer.Body.linearVelocity = Vector3.forward * 12f;
            Box(new Vector3(30, 0.01f, 36), new Vector3(0, 0f, 58f), Quaternion.identity, Asset("SurfaceGrip_Bog"));
            for (int i = 0; i < 1500; i++) Tick(1f);
            TestContext.WriteLine("PACE bog rush endZ=" + _car.transform.position.z.ToString("F1"));
            Assert.Greater(_car.transform.position.z, 85f, "a 12 m/s rush must get through the 36 m bog");
        }

        [TestCase("SurfaceGrip_Mud"), TestCase("SurfaceGrip_Sink")]
        public void MudLong(string asset)
        {
            Build(new Vector3(0, 1.1f, 0), Quaternion.identity);
            Settle();
            _car.Body.linearVelocity = Vector3.forward * 12f; _trailer.Body.linearVelocity = Vector3.forward * 12f;
            Box(new Vector3(30, 0.01f, 400), new Vector3(0, 0f, 240f), Quaternion.identity, Asset(asset));
            string s = "";
            for (int i = 0; i < 1500; i++)
            {
                Tick(1f);
                if (i % 150 == 149) s += (i * Dt).ToString("F0") + "s=" + Fwd(Vector3.forward).ToString("F1") + " ";
            }
            TestContext.WriteLine("PACE " + asset + " (enters z=40 at 12 m/s) " + s);
        }

        [TestCase(0.3f, 3f), TestCase(0.5f, 3f), TestCase(0.6f, 3f), TestCase(0.8f, 3f), TestCase(0.5f, 12f), TestCase(0.7f, 12f), TestCase(1.0f, 12f)]
        public void Step(float h, float entry)
        {
            Build(new Vector3(0, 1.1f, 0), Quaternion.identity);
            Settle();
            Box(new Vector3(30, h, 30), new Vector3(0, h * 0.5f, 55f), Quaternion.identity);
            _car.Body.linearVelocity = Vector3.forward * entry; _trailer.Body.linearVelocity = Vector3.forward * entry;
            float maxY = 0;
            for (int i = 0; i < 750; i++) { Tick(1f); maxY = Mathf.Max(maxY, _car.transform.position.y); }
            float z = _car.transform.position.z;
            TestContext.WriteLine("PACE step h=" + h + " entry=" + entry + " endZ=" + z.ToString("F1") + " maxY=" + maxY.ToString("F2") + (z > 75 ? " CROSSED" : " BLOCKED"));
            if (h >= 0.5f) Assert.Less(z, 55f, "a " + h + " m step must stop the bus (needs a ramp/plank)");
        }

        // Kicker (wedge of angle a, 6 m long, at z=40..), then open ground 0.6 m lower is NOT built: gap is the airborne distance from the lip until a wheel lands again on flat ground at the lip's base level.
        [TestCase(10f, 15f), TestCase(20f, 15f), TestCase(25f, 15f), TestCase(20f, 22f), TestCase(30f, 25f)]
        public void Jump(float deg, float entry)
        {
            Build(new Vector3(0, 1.1f, 0), Quaternion.identity);
            Settle();
            float len = 8f, rad = deg * Mathf.Deg2Rad;
            float h = Mathf.Sin(rad) * len, run = Mathf.Cos(rad) * len;
            // wedge: rotated cube whose top surface rises; lip at z = 40 + run, y = h. Ground under it removed by sinking the main ground (use pit: box ground is huge, so land on it 0 level).
            Quaternion r = Quaternion.Euler(-deg, 0, 0);
            Vector3 centre = new Vector3(0, h * 0.5f, 40f + run * 0.5f) - r * Vector3.up * 0.5f;
            Box(new Vector3(30, 1, len), centre, r);
            Vector3 lip = new Vector3(0, h, 40f + run);
            _car.Body.linearVelocity = Vector3.forward * entry; _trailer.Body.linearVelocity = Vector3.forward * entry;
            bool launched = false; float landZ = -1, maxH = 0; float firstAirZ = -1;
            for (int i = 0; i < 400; i++)
            {
                Tick(1f);
                int g = _car.Telemetry.GroundedWheels;
                float frontZ = _car.transform.position.z + 2.68f;
                if (!launched && g == 0 && frontZ > lip.z - 1f) { launched = true; firstAirZ = frontZ; }
                if (launched) { maxH = Mathf.Max(maxH, _car.transform.position.y); }
                if (launched && g >= 2 && _car.transform.position.y < 1.6f && frontZ > lip.z + 1f) { landZ = frontZ; break; }
            }
            TestContext.WriteLine("PACE jump kicker=" + deg + "deg entry=" + entry + " lipZ=" + lip.z.ToString("F1") + " airStartFront=" + firstAirZ.ToString("F1") + " landFront=" + landZ.ToString("F1") + " airDist=" + (landZ - lip.z).ToString("F1") + " peakY=" + maxH.ToString("F2"));
        }
    }
}
