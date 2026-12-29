using System.Collections.Generic;
using FragileCargo.Core;
using FragileCargo.Core.Level;
using FragileCargo.VehiclePhysics;
using FragileCargo.VehiclePhysics.Greybox;
using NUnit.Framework;
using UnityEngine;

namespace FragileCargo.CargoSystem.Tests
{
    /// <summary>
    /// "No stuck spot": every pyramid beat rebuilt as a straight 13 m terrace slice from the same numbers the scene builder uses (PyramidBeats constants), with the real car + hitched trailer
    /// driven through by a pure-pursuit bot that follows the clear line. Real PhysX, script-stepped. Pass: the rig reaches 12 m past the beat within the time limit (never stuck, never flipped).
    /// Lateral t of the road is world z; the road runs along +x; the inner riser wall is at z = -6.5.
    /// </summary>
    public class PyramidBeatsDriveTests
    {
        private const float Dt = 0.02f;
        private SimulationMode _prev;
        private readonly List<Object> _made = new List<Object>();
        private RaycastVehicle _car, _trailer;

        [SetUp] public void SetUp() { _prev = Physics.simulationMode; Physics.simulationMode = SimulationMode.Script; }

        [TearDown]
        public void TearDown()
        {
            foreach (Object o in _made) if (o != null) Object.DestroyImmediate(o);
            _made.Clear();
            if (_trailer != null) Object.DestroyImmediate(_trailer.gameObject);
            if (_car != null) Object.DestroyImmediate(_car.gameObject);
            Physics.simulationMode = _prev;
        }

        private GameObject Box(string n, Vector3 centre, Vector3 size, float yaw = 0f, bool body = false, float mass = 0f)
        {
            var g = new GameObject(n); _made.Add(g);
            g.transform.SetPositionAndRotation(centre, Quaternion.Euler(0f, yaw, 0f));
            g.AddComponent<BoxCollider>().size = size;
            if (body) g.AddComponent<Rigidbody>().mass = mass;
            return g;
        }

        private void World()
        {
            Box("Ground", new Vector3(100f, -0.5f, 0f), new Vector3(400f, 1f, 13f));                // terrace z in [-6.5, 6.5]
            Box("Riser", new Vector3(100f, 2.5f, -7f), new Vector3(400f, 5f, 1f));                  // inner riser wall
            Box("Parapet", new Vector3(100f, 0.75f, 4.6f), new Vector3(400f, 1.5f, 1.2f));          // outer parapet (static: the conservative case, real blocks burst)
            Physics.SyncTransforms();
        }

        private void Rig()
        {
            var carCfg = UnityEditor.AssetDatabase.LoadAssetAtPath<VehicleConfig>("Assets/_Project/ScriptableObjects/Vehicles/VehicleConfig_Junker.asset");
            var trCfg = UnityEditor.AssetDatabase.LoadAssetAtPath<VehicleConfig>("Assets/_Project/ScriptableObjects/Vehicles/VehicleConfig_Trailer.asset");
            var hitch = UnityEditor.AssetDatabase.LoadAssetAtPath<HitchConfig>("Assets/_Project/ScriptableObjects/Cargo/HitchConfig.asset");
            Quaternion face = Quaternion.Euler(0f, 90f, 0f);
            _car = GreyboxVehicleBuilder.Build(carCfg, new Vector3(-30f, 1.1f, 1.55f), face);
            _car.AutoStep = false;
            Vector3 origin = _car.transform.TransformPoint(hitch.AnchorOnTow) - face * hitch.AnchorOnTrailer;
            _trailer = GreyboxVehicleBuilder.Build(trCfg, GreyboxVehicleBuilder.TrailerLayout, origin, face, name: "T");
            _trailer.AutoStep = false;
            _trailer.Body.mass += 450f;
            Hitch.Attach(_car.Body, _trailer.Body, hitch);
            Physics.SyncTransforms();
        }

        private void Drift(float x0, float x1)
        {
            var g = Box("Drift", new Vector3((x0 + x1) * 0.5f, 0.1f, -0.3f), new Vector3(x1 - x0, 0.2f, 7.4f));   // the real mound is a rippled 0.1-0.3 m shell with tapered edges; a 0.2 m step is the harsh case
            var cfg = ScriptableObject.CreateInstance<SurfaceGripConfig>(); _made.Add(cfg);
            cfg.GripMultiplier = PyramidBeats.DriftGrip; cfg.ExtraRollingResistance = PyramidBeats.DriftRolling;
            g.AddComponent<SurfaceGripZone>().Config = cfg;
        }

        private void Drums(float x)
        {
            for (int i = 0; i < 3; i++)
            {
                float t = i % 2 == 0 ? PyramidBeats.DrumLatInner : PyramidBeats.DrumLatOuter;
                var g = new GameObject("Drum" + i); _made.Add(g);
                g.transform.SetPositionAndRotation(new Vector3(x + (i - 1) * PyramidBeats.DrumSpacing, 0.5f, t), Quaternion.Euler(0f, 90f + (i % 2 == 0 ? 14f : -14f), 0f));
                var rb = g.AddComponent<Rigidbody>(); rb.mass = 320f; rb.angularDamping = 0.6f;
                var cap = g.AddComponent<CapsuleCollider>(); cap.direction = 2; cap.radius = 0.42f; cap.height = 6.4f;
            }
        }

        /// <summary>The bounce tarp as a static 5 m slab on the inner shoulder (the conservative case: the launch device is tested in SlapstickDeviceTests); the 4.4 m outer lane must stay clear.</summary>
        private void Bounce(float x) => Box("Tarp", new Vector3(x, 0.2f, PyramidBeats.BounceLat), new Vector3(PyramidBeats.BounceSize, 0.4f, PyramidBeats.BounceSize));

        private void Squeeze(float x)
        {
            float sp = PyramidBeats.SqueezeSpacing;
            float[] t0 = { PyramidBeats.SqueezeWallInner, PyramidBeats.SqueezeStubInner, PyramidBeats.SqueezeWallInner }, t1 = { PyramidBeats.SqueezeWallGapEdge, PyramidBeats.SqueezeStubOuter, PyramidBeats.SqueezeWallGapEdge };
            float[] h = { 3.3f, 1.8f, 3.3f };
            for (int i = 0; i < 3; i++) Box("Wall" + i, new Vector3(x + (i - 1) * sp, h[i] * 0.5f, (t0[i] + t1[i]) * 0.5f), new Vector3(1f, h[i], t1[i] - t0[i]));
        }

        private static List<Vector2> Path(PyramidBeatType type, float x)
        {
            float sp = PyramidBeats.SqueezeSpacing;
            var w = new List<Vector2> { new Vector2(-30f, 1.55f), new Vector2(x - 25f, 1.55f) };
            switch (type)
            {
                case PyramidBeatType.Squeeze:
                    w.Add(new Vector2(x - sp - 2f, 1.55f)); w.Add(new Vector2(x - sp + 2f, 1.55f)); w.Add(new Vector2(x - 4f, -2.0f)); w.Add(new Vector2(x + 3f, -2.0f));
                    w.Add(new Vector2(x + sp - 5f, 1.55f)); w.Add(new Vector2(x + sp + 3f, 1.55f)); break;
                case PyramidBeatType.Drums:
                    w.Add(new Vector2(x - 8f, 1.7f)); w.Add(new Vector2(x - 4.6f, 1.2f)); w.Add(new Vector2(x, -2.8f)); w.Add(new Vector2(x + 4.6f, 1.2f)); w.Add(new Vector2(x + 8f, 1.7f)); break;
                default: w.Add(new Vector2(x, 0f)); break;
            }

            w.Add(new Vector2(x + 40f, 1.55f));
            return w;
        }

        [TestCase(PyramidBeatType.Drums, 60f), TestCase(PyramidBeatType.Drift, 80f), TestCase(PyramidBeatType.Bounce, 60f), TestCase(PyramidBeatType.Squeeze, 60f), TestCase(PyramidBeatType.Gauntlet, 90f)]
        public void RigDrivesThroughTheBeatWithoutGettingStuck(PyramidBeatType type, float limitSeconds)
        {
            World();
            const float X = 40f;   // the beat centre
            switch (type)
            {
                case PyramidBeatType.Drums: Drums(X); break;
                case PyramidBeatType.Drift: Drift(X - 14f, X + 14f); break;
                case PyramidBeatType.Bounce: Bounce(X); break;
                case PyramidBeatType.Squeeze: Squeeze(X); break;
                case PyramidBeatType.Gauntlet: Drift(X - 20f, X); Drums(X + 10f); Bounce(X + 24f); break;
            }

            Rig();
            List<Vector2> path = Path(type, X);
            int wp = 1; float best = -100f, stuckSince = 0f; float maxX = -100f;
            int steps = Mathf.RoundToInt(limitSeconds / Dt);
            float endX = type == PyramidBeatType.Gauntlet ? X + 45f : X + 25f;
            for (int i = 0; i < steps; i++)
            {
                Vector3 p = _car.transform.position;
                while (wp < path.Count - 1 && (new Vector2(p.x, p.z) - path[wp]).sqrMagnitude < 4f * 4f) wp++;
                Vector3 local = _car.transform.InverseTransformPoint(new Vector3(path[wp].x, p.y, path[wp].y));
                float steer = Mathf.Clamp(local.x / Mathf.Max(local.magnitude, 1f) * 2.5f, -1f, 1f);
                float v = _car.Telemetry.ForwardSpeed;
                _car.SetInput(new VehicleInput { Throttle = Mathf.Clamp((5f - v) * 0.6f, -0.2f, 1f), Steer = steer }); _car.Step(Dt);
                _trailer.SetInput(default); _trailer.Step(Dt);
                Physics.Simulate(Dt);
                maxX = Mathf.Max(maxX, p.x);
                if (p.x > best + 0.5f) { best = p.x; stuckSince = i * Dt; }
                Assert.Less(i * Dt - stuckSince, 12f, type + ": no progress for 12 s at x=" + p.x);
                Assert.Greater(Vector3.Dot(_car.transform.up, Vector3.up), 0.3f, type + ": car flipped at x=" + p.x);
                if (p.x > endX) { TestContext.WriteLine("{0}: through at t={1:F1}s", type, i * Dt); return; }
            }

            Assert.Fail(type + ": did not get through in " + limitSeconds + " s (reached x=" + maxX + ")");
        }
    }
}
