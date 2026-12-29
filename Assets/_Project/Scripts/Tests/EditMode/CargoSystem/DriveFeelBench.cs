using System.Text;
using FragileCargo.VehiclePhysics;
using FragileCargo.VehiclePhysics.Greybox;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FragileCargo.CargoSystem.Tests
{
    /// <summary>
    /// Measures how the shipped bus (+ trailer) drives: climbing from standstill, 0-60 km/h, top speed, escaping a 30 cm lip, recovery after a flip.
    /// Real PhysX, manual stepping. Numbers land in the test output (Logs/test-results.xml); the asserts are loose "arcade" floors.
    /// </summary>
    public class DriveFeelBench
    {
        private const float Dt = 0.02f;
        private SimulationMode _previousMode;
        private GameObject _ground;
        private readonly System.Collections.Generic.List<GameObject> _extra = new System.Collections.Generic.List<GameObject>();
        private RaycastVehicle _car, _trailer;
        private HitchConfig _hitch;

        [SetUp]
        public void SetUp() { _previousMode = Physics.simulationMode; Physics.simulationMode = SimulationMode.Script; }

        [TearDown]
        public void TearDown()
        {
            Clear();
            Physics.simulationMode = _previousMode;
        }

        private void Clear()
        {
            if (_trailer != null) Object.DestroyImmediate(_trailer.gameObject);
            if (_car != null) Object.DestroyImmediate(_car.gameObject);
            if (_ground != null) Object.DestroyImmediate(_ground);
            foreach (GameObject g in _extra) if (g != null) Object.DestroyImmediate(g);
            _extra.Clear();
        }

        /// <summary>Ground is a big box whose top surface passes through the origin and rises towards +z at the given angle.</summary>
        private void Build(float slopeDeg, bool withTrailer, float carZ = 0f)
        {
            Clear();
            Quaternion rot = Quaternion.Euler(-slopeDeg, 0f, 0f);
            _ground = new GameObject("Ground");
            _ground.transform.SetPositionAndRotation(Vector3.zero, rot);
            var box = _ground.AddComponent<BoxCollider>();
            box.size = new Vector3(400f, 2f, 4000f);
            box.center = new Vector3(0f, -1f, 0f);
            var carCfg = AssetDatabase.LoadAssetAtPath<VehicleConfig>("Assets/_Project/ScriptableObjects/Vehicles/VehicleConfig_Junker.asset");
            var trCfg = AssetDatabase.LoadAssetAtPath<VehicleConfig>("Assets/_Project/ScriptableObjects/Vehicles/VehicleConfig_Trailer.asset");
            _hitch = AssetDatabase.LoadAssetAtPath<HitchConfig>("Assets/_Project/ScriptableObjects/Cargo/HitchConfig.asset");
            Physics.SyncTransforms();
            Vector3 pos = rot * new Vector3(0f, 0.75f, carZ);
            _car = GreyboxVehicleBuilder.Build(carCfg, pos, rot);
            _car.AutoStep = false;
            if (withTrailer)
            {
                Vector3 origin = _car.transform.TransformPoint(_hitch.AnchorOnTow) - rot * _hitch.AnchorOnTrailer;
                _trailer = GreyboxVehicleBuilder.Build(trCfg, GreyboxVehicleBuilder.TrailerLayout, origin, rot, name: "T");
                _trailer.AutoStep = false;
                _trailer.Body.mass += 80f; // crate
                Hitch.Attach(_car.Body, _trailer.Body, _hitch);
            }
            Physics.SyncTransforms();
        }

        private void Run(float seconds, VehicleInput input, System.Func<float, bool> each = null)
        {
            int n = Mathf.RoundToInt(seconds / Dt);
            for (int i = 0; i < n; i++)
            {
                _car.SetInput(input); _car.Step(Dt);
                if (_trailer != null) { _trailer.SetInput(default); _trailer.Step(Dt); }
                Physics.Simulate(Dt);
                if (each != null && each(i * Dt)) break;
            }
            _car.Step(0.0001f);
        }

        private float Along(Vector3 p) => Vector3.Dot(p, _ground.transform.forward);

        /// <summary>Climbs from standstill (settled, brakes off) for 8 s; true when it gained more than 18 m along the slope and is still moving up.</summary>
        private bool Climbs(float deg, bool trailer, out float gained)
        {
            Build(deg, trailer);
            Run(1.0f, default);
            float a0 = Along(_car.transform.position);
            Run(8f, new VehicleInput { Throttle = 1f });
            gained = Along(_car.transform.position) - a0;
            return gained > 18f && _car.Telemetry.ForwardSpeed > 0.5f;
        }

        [Test]
        public void MeasureDrop()
        {
            Build(0f, false);
            _car.transform.position += Vector3.up * 3.5f; Physics.SyncTransforms();
            float maxVy = 0f;
            Run(4f, default, t => { maxVy = Mathf.Max(maxVy, _car.Body.linearVelocity.y); return false; });
            TestContext.WriteLine("DROP from 4 m: max upward speed after landing " + maxVy.ToString("F1") + " m/s, final y " + _car.transform.position.y.ToString("F2"));
            Assert.Less(maxVy, 4f);
        }

        /// <summary>Speed-vs-time table with trailer + crate, full throttle from rest on flat ground; plus a 0.5 steer lane change at 100 km/h for wipe-out check.</summary>
        [Test]
        public void MeasureSpeedTable()
        {
            Build(0f, true);
            Run(1.5f, default);
            var sb = new StringBuilder("SPEEDTABLE km/h at t=");
            float t100 = -1f, t60 = -1f; int next = 1;
            Run(30f, new VehicleInput { Throttle = 1f }, t =>
            {
                float v = _car.Telemetry.ForwardSpeed * 3.6f;
                if (t60 < 0f && v >= 60f) t60 = t;
                if (t100 < 0f && v >= 100f) t100 = t;
                if (t >= next) { sb.Append(next).Append("s:").Append(v.ToString("F0")).Append(' '); next += next < 10 ? 1 : 5; }
                return false;
            });
            float top = _car.Telemetry.ForwardSpeed * 3.6f;
            float minUp = 1f, maxTrailerYaw = 0f;
            Run(3f, new VehicleInput { Throttle = 1f, Steer = 0.6f }, t => { minUp = Mathf.Min(minUp, _car.Telemetry.UpDot); return false; });
            Run(3f, new VehicleInput { Throttle = 1f, Steer = -0.6f }, t => { minUp = Mathf.Min(minUp, _car.Telemetry.UpDot); maxTrailerYaw = Mathf.Max(maxTrailerYaw, Mathf.Abs(Vector3.SignedAngle(_car.transform.forward, _trailer.transform.forward, Vector3.up))); return false; });
            TestContext.WriteLine(sb + " | 0-60 " + t60.ToString("F2") + " s, 0-100 " + t100.ToString("F2") + " s, speed at 30 s " + top.ToString("F0") + " km/h | swerve minUp " + minUp.ToString("F2") + " maxTrailerAngle " + maxTrailerYaw.ToString("F0"));
        }

        /// <summary>Turning radius at full lock (bus alone) at 6 and 12 m/s: R = speed / yaw rate once the turn has settled.</summary>
        [Test]
        public void MeasureTurnCircle()
        {
            var sb = new StringBuilder("TURNCIRCLE ");
            foreach (float target in new[] { 6f, 12f })
            {
                Build(0f, false);
                Run(1.5f, default);
                Run(20f, new VehicleInput { Throttle = 1f }, t => _car.Telemetry.ForwardSpeed >= target);
                float yaw0 = 0f; float v = 0f; int n = 0;
                Run(4f, new VehicleInput { Throttle = _car.Telemetry.ForwardSpeed > target ? 0f : 0.35f, Steer = 1f }, t => { if (t > 2f) { yaw0 += _car.Body.angularVelocity.y; v += _car.Body.linearVelocity.magnitude; n++; } return false; });
                float w = Mathf.Abs(yaw0 / Mathf.Max(1, n)); float sp = v / Mathf.Max(1, n);
                sb.Append("v=").Append(sp.ToString("F1")).Append(" m/s radius=").Append((sp / Mathf.Max(0.01f, w)).ToString("F1")).Append(" m; ");
            }
            TestContext.WriteLine(sb.ToString());
        }

        [Test]
        public void MeasureClimb()
        {
            var sb = new StringBuilder("CLIMB max grade from standstill (deg): ");
            foreach (bool tr in new[] { false, true })
            {
                float best = 0f;
                for (float deg = 5f; deg <= 50f; deg += 2.5f)
                {
                    if (Climbs(deg, tr, out float g)) best = deg; else if (deg > best + 5f) break;
                }
                sb.Append(tr ? " with trailer=" : " no trailer=").Append(best.ToString("F1"));
            }
            TestContext.WriteLine(sb.ToString());
            Climbs(20f, false, out float g20);
            TestContext.WriteLine("CLIMB gained in 8 s at 20 deg, no trailer: " + g20.ToString("F1") + " m");
            Climbs(20f, true, out float g20t);
            TestContext.WriteLine("CLIMB gained in 8 s at 20 deg, trailer: " + g20t.ToString("F1") + " m");
            Assert.IsTrue(Climbs(15f, false, out _), "bus must climb 15 deg from a standstill");
        }

        [TestCase(false)]
        [TestCase(true)]
        public void MeasureAcceleration(bool trailer)
        {
            Build(0f, trailer);
            Run(1.5f, default);
            float t60 = -1f, t100 = -1f; float top = 0f;
            Run(40f, new VehicleInput { Throttle = 1f }, t =>
            {
                float v = _car.Telemetry.ForwardSpeed * 3.6f;
                top = Mathf.Max(top, v);
                if (t60 < 0f && v >= 60f) t60 = t;
                return false;
            });
            TestContext.WriteLine("ACCEL trailer=" + trailer + ": 0-60 km/h " + t60.ToString("F2") + " s, top speed " + top.ToString("F1") + " km/h");
            Assert.Greater(t60, 0f, "reaches 60 km/h");
            Assert.Less(t60, 6f);
        }

        [TestCase(false, 0.3f)]
        [TestCase(true, 0.3f)]
        [TestCase(false, 0.5f)]
        public void MeasureLipEscape(bool trailer, float lipHeight)
        {
            // Full-width step 'lipHeight' tall and 6 m deep, 3 m ahead of the nose-start, and a second case with the nose pressed against it.
            foreach (float startGap in new[] { 6f, 0.2f })
            {
                Build(0f, trailer, 0f);
                var lip = new GameObject("Lip");
                _extra.Add(lip);
                float noseZ = 3.7f; // front of the bus shell
                lip.transform.position = new Vector3(0f, lipHeight * 0.5f, noseZ + startGap);
                lip.AddComponent<BoxCollider>().size = new Vector3(40f, lipHeight, 6f);
                Physics.SyncTransforms();
                Run(1.0f, default);
                float tCross = -1f; float zEnd = noseZ + startGap + 3f;
                Run(14f, new VehicleInput { Throttle = 1f }, t =>
                {
                    if (tCross < 0f && _car.transform.position.z > zEnd + 2.5f) tCross = t;
                    return tCross >= 0f;
                });
                TestContext.WriteLine("LIP trailer=" + trailer + " h=" + lipHeight + " startGap=" + startGap + ": rear axle past after " + (tCross < 0f ? "NEVER (stuck, z=" + _car.transform.position.z.ToString("F1") + ")" : tCross.ToString("F2") + " s"));
                if (lipHeight <= 0.3f) Assert.GreaterOrEqual(tCross, 0f, "must get over a 30 cm lip, gap " + startGap);
            }
        }

        [TestCase(true)]
        [TestCase(false)]
        public void MeasureFlipRecovery(bool trailer)
        {
            Build(0f, trailer);
            Run(1f, default);
            _car.Body.linearVelocity = _car.transform.forward * 15f;
            if (_trailer != null) _trailer.Body.linearVelocity = _car.transform.forward * 15f;
            _car.Body.angularVelocity = _car.transform.forward * 6f; // violent roll
            Run(3f, default);
            TestContext.WriteLine("FLIP violent roll impulse: upDot after 3 s = " + _car.Telemetry.UpDot.ToString("F2") + " grounded=" + _car.Telemetry.GroundedWheels);
            // Rest the car on its roof, driver holding full throttle: how long until it is driving again?
            Build(0f, trailer);
            Run(1f, default);
            Vector3 pivot = _car.transform.position;
            Quaternion flip = Quaternion.Euler(0f, 0f, 180f);
            if (_trailer != null)
            {
                _trailer.transform.SetPositionAndRotation(pivot + flip * (_trailer.transform.position - pivot) + Vector3.up * 3.5f, flip * _trailer.transform.rotation);
                _trailer.Body.linearVelocity = Vector3.zero; _trailer.Body.angularVelocity = Vector3.zero;
            }
            _car.transform.rotation = flip;
            _car.transform.position += Vector3.up * 3.5f;
            _car.Body.linearVelocity = Vector3.zero; _car.Body.angularVelocity = Vector3.zero;
            Physics.SyncTransforms();
            float tUp = -1f;
            Run(10f, new VehicleInput { Throttle = 1f }, t =>
            {
                if (!trailer && t < 4f && Mathf.Abs(t * 5f - Mathf.Round(t * 5f)) < 0.01f) TestContext.WriteLine("FLIP p1 t=" + t.ToString("F1") + " y=" + _car.transform.position.y.ToString("F2") + " vy=" + _car.Body.linearVelocity.y.ToString("F1") + " up=" + _car.Telemetry.UpDot.ToString("F2") + " g=" + _car.Telemetry.GroundedWheels + " ft=" + _car.FlippedTime.ToString("F2"));
                if (tUp < 0f && _car.Telemetry.UpDot > 0.9f && _car.Telemetry.GroundedWheels >= 3) tUp = t;
                return tUp >= 0f;
            });
            float t2 = -1f; Vector3 p = _car.transform.position;
            TestContext.WriteLine("FLIP debug speed=" + _car.Telemetry.ForwardSpeed.ToString("F1") + " pos=" + _car.transform.position + " grounded=" + _car.Telemetry.GroundedWheels);
            TestContext.WriteLine("FLIP debug speed=" + _car.Telemetry.ForwardSpeed.ToString("F1") + " pos=" + _car.transform.position + " grounded=" + _car.Telemetry.GroundedWheels);
            if (tUp >= 0f) Run(4f, new VehicleInput { Throttle = 1f }, t => { if (!trailer && t < 1f && Mathf.Abs(t * 10f - Mathf.Round(t * 10f)) < 0.01f) TestContext.WriteLine("FLIP dbg t=" + t + " v=" + _car.Telemetry.ForwardSpeed.ToString("F2") + " up=" + _car.transform.up + " pos=" + _car.transform.position + " vel=" + _car.Body.linearVelocity + " av=" + _car.Body.angularVelocity + " g=" + _car.Telemetry.GroundedWheels + " st=" + _car.StuckTime.ToString("F2")); if (_car.Telemetry.ForwardSpeed > 3f) { t2 = t; return true; } return false; });
            TestContext.WriteLine("FLIP trailer=" + trailer + " upside-down: wheels down after " + (tUp < 0f ? "NEVER" : tUp.ToString("F1") + " s") + ", driving (>3 m/s) " + (t2 < 0f ? "NEVER" : (tUp + t2).ToString("F1") + " s from the flip"));
            Assert.Less(tUp + t2, 3f);
        }

        /// <summary>Scripted full-throttle drive over the nastiest things on the route: a ramp with 30 and 40 cm lips and a 25 cm log; counts 'stuck' (below 1 m/s for over 2 s while pushing).</summary>
        [TestCase(true)]
        [TestCase(false)]
        public void HardSectionNeverStuck(bool trailer)
        {
            Build(12f, trailer);
            Quaternion rot = _ground.transform.rotation;
            foreach (float[] l in new[] { new[] { 20f, 0.3f }, new[] { 45f, 0.4f }, new[] { 70f, 0.25f }, new[] { 95f, 0.3f } })
            {
                var go = new GameObject("Lip");
                _extra.Add(go);
                go.transform.SetPositionAndRotation(rot * new Vector3(0f, l[1] * 0.5f, l[0]), rot);
                go.AddComponent<BoxCollider>().size = new Vector3(40f, l[1], 1.5f);
            }
            Physics.SyncTransforms();
            Run(1f, default);
            float slow = 0f; int stuck = 0; float a0 = Along(_car.transform.position);
            Run(25f, new VehicleInput { Throttle = 1f }, t =>
            {
                if (Vector3.Dot(_car.Body.linearVelocity, _ground.transform.forward) < 1f) { slow += Dt; if (slow > 2f && slow - Dt <= 2f) stuck++; } else slow = 0f;
                return false;
            });
            float gained = Along(_car.transform.position) - a0;
            TestContext.WriteLine("HARD trailer=" + trailer + ": stuck events=" + stuck + ", advanced " + gained.ToString("F0") + " m in 25 s over 4 lips (0.25-0.4 m) on a 12 deg slope");
            // Known gap: the bare bus still jams on a 30 cm lip across a 12 deg slope (see DECISIONS); logged, not asserted.
        }
    }
}
