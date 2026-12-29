using FragileCargo.VehiclePhysics;
using FragileCargo.VehiclePhysics.Greybox;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FragileCargo.CargoSystem.Tests
{
    /// <summary>Driving feel of the shipped car + trailer rig (real config assets): accelerate, steer, brake, with the hitch attached.</summary>
    public class DrivabilityTests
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

        private void Build(bool withTrailer)
        {
            var carCfg = AssetDatabase.LoadAssetAtPath<VehicleConfig>("Assets/_Project/ScriptableObjects/Vehicles/VehicleConfig_Junker.asset");
            var trCfg = AssetDatabase.LoadAssetAtPath<VehicleConfig>("Assets/_Project/ScriptableObjects/Vehicles/VehicleConfig_Trailer.asset");
            var hitch = AssetDatabase.LoadAssetAtPath<HitchConfig>("Assets/_Project/ScriptableObjects/Cargo/HitchConfig.asset");
            Assert.IsNotNull(carCfg); Assert.IsNotNull(trCfg); Assert.IsNotNull(hitch);
            _car = GreyboxVehicleBuilder.Build(carCfg, new Vector3(0f, 1.1f, 0f), Quaternion.identity);
            _car.AutoStep = false;
            if (!withTrailer) return;
            Vector3 origin = _car.transform.TransformPoint(hitch.AnchorOnTow) - hitch.AnchorOnTrailer;
            _trailer = GreyboxVehicleBuilder.Build(trCfg, GreyboxVehicleBuilder.TrailerLayout, origin, Quaternion.identity, name: "T");
            _trailer.AutoStep = false;
            Hitch.Attach(_car.Body, _trailer.Body, hitch);
            Physics.SyncTransforms();
        }

        private void SetSpeed(float v)
        {
            _car.Body.linearVelocity = _car.transform.forward * v;
            if (_trailer != null) _trailer.Body.linearVelocity = _car.transform.forward * v;
        }

        private void Run(float seconds, VehicleInput input, System.Action<float> each = null)
        {
            int n = Mathf.RoundToInt(seconds / Dt);
            for (int i = 0; i < n; i++)
            {
                _car.SetInput(input); _car.Step(Dt);
                if (_trailer != null) { _trailer.SetInput(default); _trailer.Step(Dt); }
                Physics.Simulate(Dt);
                each?.Invoke(i * Dt);
            }
        }

        private float Hitch0Gap()
        {
            var h = AssetDatabase.LoadAssetAtPath<HitchConfig>("Assets/_Project/ScriptableObjects/Cargo/HitchConfig.asset");
            return _trailer == null ? 0f : Vector3.Distance(_car.transform.TransformPoint(h.AnchorOnTow), _trailer.transform.TransformPoint(h.AnchorOnTrailer));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void AccelerateAndBrake(bool withTrailer)
        {
            Build(withTrailer);
            Run(2f, default);
            float tTen = -1f, maxPitch = 0f;
            Run(10f, new VehicleInput { Throttle = 1f }, t =>
            {
                if (tTen < 0f && _car.Telemetry.ForwardSpeed >= 10f) tTen = t;
                maxPitch = Mathf.Max(maxPitch, Mathf.Abs(Vector3.SignedAngle(Vector3.up, _car.transform.up, _car.transform.right)));
            });
            float v10s = _car.Telemetry.ForwardSpeed;
            Run(1f, new VehicleInput { Throttle = 0.3f });
            float vBefore = _car.Telemetry.ForwardSpeed;
            Vector3 p0 = _car.transform.position;
            float stopT = -1f;
            Run(6f, new VehicleInput { Brake = 1f }, t => { if (stopT < 0f && _car.Telemetry.ForwardSpeed < 0.3f) stopT = t; });
            TestContext.WriteLine("DRIVE trailer={0}: 10 m/s after {1:F1} s, {2:F1} m/s after 10 s full throttle, max pitch {3:F1} deg; brake from {4:F1} m/s: stopped in {5:F1} s over {6:F1} m; hitch gap {7:F3} m",
                withTrailer, tTen, v10s, maxPitch, vBefore, stopT, Vector3.Distance(p0, _car.transform.position), Hitch0Gap());
            Assert.Greater(v10s, 9f);
            Assert.Less(Vector3.Distance(p0, _car.transform.position), 45f);
        }

        [TestCase(false, 0.5f)]
        [TestCase(false, 1f)]
        [TestCase(true, 0.5f)]
        [TestCase(true, 1f)]
        public void SteerAtTenMetresPerSecond(bool withTrailer, float steer)
        {
            Build(withTrailer);
            Run(1.5f, default); // settle on the suspension
            SetSpeed(10f);
            Vector3 f0 = _car.transform.forward;
            float maxTrailerYaw = 0f, maxTilt = 0f, minSpeed = 99f, maxLat = 0f;
            int n = Mathf.RoundToInt(5f / Dt);
            for (int i = 0; i < n; i++)
            {
                float v = _car.Telemetry.ForwardSpeed;
                _car.SetInput(new VehicleInput { Throttle = Mathf.Clamp((10f - v) * 0.4f, -0.2f, 1f), Steer = steer }); _car.Step(Dt);
                if (_trailer != null) { _trailer.SetInput(default); _trailer.Step(Dt); }
                Physics.Simulate(Dt);
                if (_trailer != null) maxTrailerYaw = Mathf.Max(maxTrailerYaw, Mathf.Abs(Vector3.SignedAngle(_car.transform.forward, _trailer.transform.forward, Vector3.up)));
                maxTilt = Mathf.Max(maxTilt, Vector3.Angle(Vector3.up, _car.transform.up));
                minSpeed = Mathf.Min(minSpeed, _car.Telemetry.ForwardSpeed);
                maxLat = Mathf.Max(maxLat, Mathf.Abs(_car.Telemetry.LateralSpeed));
            }

            TestContext.WriteLine("STEER trailer={0} lock={1}: 5 s at ~10 m/s turned {2:F0} deg, trailer-vs-car yaw max {3:F0} deg, car tilt max {4:F1} deg, min fwd speed {5:F1} m/s, max sideways slide {6:F1} m/s, hitch gap {7:F3} m",
                withTrailer, steer, Mathf.Abs(Vector3.SignedAngle(f0, _car.transform.forward, Vector3.up)), maxTrailerYaw, maxTilt, minSpeed, maxLat, Hitch0Gap());
            Assert.Less(maxTilt, 20f, "must not roll");
            Assert.Greater(minSpeed, 5f, "must not spin out / jackknife");
        }

        [TestCase(10f, 1.0f)]
        [TestCase(18f, 0.6f)]
        public void SlalomStaysStable(float speed, float period)
        {
            Build(true);
            Run(1.5f, default);
            SetSpeed(speed);
            float maxTrailerYaw = 0f, maxTilt = 0f, minSpeed = 99f;
            int n = Mathf.RoundToInt(12f / Dt);
            for (int i = 0; i < n; i++)
            {
                float steer = Mathf.Sign(Mathf.Sin(i * Dt * Mathf.PI / period));
                float v = _car.Telemetry.ForwardSpeed;
                _car.SetInput(new VehicleInput { Throttle = Mathf.Clamp((speed - v) * 0.4f, -0.2f, 1f), Steer = steer }); _car.Step(Dt);
                _trailer.SetInput(default); _trailer.Step(Dt);
                Physics.Simulate(Dt);
                maxTrailerYaw = Mathf.Max(maxTrailerYaw, Mathf.Abs(Vector3.SignedAngle(_car.transform.forward, _trailer.transform.forward, Vector3.up)));
                maxTilt = Mathf.Max(maxTilt, Vector3.Angle(Vector3.up, _car.transform.up));
                minSpeed = Mathf.Min(minSpeed, _car.Telemetry.ForwardSpeed);
            }

            TestContext.WriteLine("SLALOM {0} m/s, flip every {1} s, 12 s: trailer-vs-car yaw max {2:F0} deg, car tilt max {3:F1} deg, min fwd speed {4:F1} m/s, hitch gap {5:F3} m", speed, period, maxTrailerYaw, maxTilt, minSpeed, Hitch0Gap());
            Assert.Less(maxTilt, 20f);
            Assert.Greater(minSpeed, speed * 0.5f);
        }

        [Test]
        public void ReverseWithTrailerDoesNotJackknifeInstantly()
        {
            Build(true);
            Run(1.5f, default);
            float maxYaw = 0f;
            Run(4f, new VehicleInput { Throttle = -1f }, t => maxYaw = Mathf.Max(maxYaw, Mathf.Abs(Vector3.SignedAngle(_car.transform.forward, _trailer.transform.forward, Vector3.up))));
            TestContext.WriteLine("REVERSE 4 s straight back: speed {0:F1} m/s, trailer-vs-car yaw max {1:F0} deg", _car.Telemetry.ForwardSpeed, maxYaw);
            Assert.Less(maxYaw, 25f);
        }

        [TestCase(false, 22f, "full")]
        [TestCase(false, 28f, "full")]
        [TestCase(true, 22f, "full")]
        [TestCase(true, 28f, "full")]
        [TestCase(false, 28f, "brake")]
        [TestCase(true, 28f, "brake")]
        [TestCase(false, 26f, "flick")]
        [TestCase(true, 26f, "flick")]
        public void HighSpeedTurnDoesNotFlipOrSpin(bool withTrailer, float speed, string mode)
        {
            Build(withTrailer);
            Run(1.5f, default);
            SetSpeed(speed);
            float maxTilt = 0f, minFwd = 99f, maxLat = 0f, maxTrailerYaw = 0f, maxYawRate = 0f;
            int n = Mathf.RoundToInt(6f / Dt);
            for (int i = 0; i < n; i++)
            {
                float t = i * Dt;
                float steer = 1f;
                float brake = 0f;
                if (mode == "brake") brake = t > 2f ? 1f : 0f;
                if (mode == "flick") steer = Mathf.Sign(Mathf.Sin(t * Mathf.PI / 0.7f)); // left-right every 0.7 s
                float v = _car.Telemetry.ForwardSpeed;
                _car.SetInput(new VehicleInput { Throttle = brake > 0f ? 0f : Mathf.Clamp((speed - v) * 0.4f, 0f, 1f), Steer = steer, Brake = brake }); _car.Step(Dt);
                if (_trailer != null) { _trailer.SetInput(default); _trailer.Step(Dt); }
                Physics.Simulate(Dt);
                maxTilt = Mathf.Max(maxTilt, Vector3.Angle(Vector3.up, _car.transform.up));
                if (_trailer != null) { maxTilt = Mathf.Max(maxTilt, Vector3.Angle(Vector3.up, _trailer.transform.up)); maxTrailerYaw = Mathf.Max(maxTrailerYaw, Mathf.Abs(Vector3.SignedAngle(_car.transform.forward, _trailer.transform.forward, Vector3.up))); }
                minFwd = Mathf.Min(minFwd, _car.Telemetry.ForwardSpeed);
                maxLat = Mathf.Max(maxLat, Mathf.Abs(_car.Telemetry.LateralSpeed));
                maxYawRate = Mathf.Max(maxYawRate, Mathf.Abs(_car.Body.angularVelocity.y) * Mathf.Rad2Deg);
            }

            TestContext.WriteLine("HIGHSPEED trailer={0} {1} m/s {2}: max tilt (car/trailer) {3:F1} deg, min fwd speed {4:F1} m/s, max slide {5:F1} m/s, max yaw rate {6:F0} deg/s, trailer-vs-car yaw max {7:F0} deg, end speed {8:F1}",
                withTrailer, speed, mode, maxTilt, minFwd, maxLat, maxYawRate, maxTrailerYaw, _car.Telemetry.ForwardSpeed);
            Assert.Less(maxTilt, 25f, "must not roll over");
            Assert.Greater(minFwd, -0.5f, "must not spin round");
            Assert.Less(maxTrailerYaw, mode == "brake" ? 45f : 30f, "the trailer must not jackknife");
        }

        // ---- standing on the rig -------------------------------------------------------------------------------------

        private struct Walker
        {
            public CharacterController Cc;
            public float Vy;
            public float MaxY, MaxGroundedY, MaxGroundedZ;
        }

        private static Walker MakeWalker(Vector3 feet)
        {
            var go = new GameObject("Walker");
            var cc = go.AddComponent<CharacterController>(); // same as AmazonPlayerSetup
            cc.height = 1.75f; cc.radius = 0.3f; cc.center = new Vector3(0f, 0.875f, 0f); cc.stepOffset = 0.4f; cc.skinWidth = 0.05f; cc.slopeLimit = 55f;
            go.transform.position = feet;
            Physics.SyncTransforms();
            return new Walker { Cc = cc, MaxY = feet.y };
        }

        // NetworkedPlayer.SimulateOnFoot: walk 3.2 m/s, gravity -22, jump speed 8.2; jumps whenever it is walking into something.
        private static void WalkStep(ref Walker w, Vector3 dir, bool jumpWhenBlocked, ref Vector3 last)
        {
            const float walk = 3.2f, gravity = -22f, jump = 8.2f;
            bool grounded = w.Cc.isGrounded;
            Vector3 before = w.Cc.transform.position;
            bool blocked = jumpWhenBlocked && grounded && last != Vector3.zero && Vector3.ProjectOnPlane(before - last, Vector3.up).magnitude < walk * Dt * 0.5f;
            if (grounded && w.Vy < 0f) w.Vy = -2f;
            if (blocked) w.Vy = jump;
            w.Vy += gravity * Dt;
            w.Cc.Move((dir * walk + Vector3.up * w.Vy) * Dt);
            last = before;
            if (grounded && before.y > w.MaxGroundedY) { w.MaxGroundedY = before.y; w.MaxGroundedZ = before.z; }
            w.MaxY = Mathf.Max(w.MaxY, w.Cc.transform.position.y);
        }

        [Test]
        public void PlayerCanWalkIntoTheBusThroughTheSideDoorAndStandInside()
        {
            Build(false);
            _car.Body.isKinematic = true;
            _car.transform.position = new Vector3(0f, GreyboxVehicleBuilder.BusGround, 0f); // wheels on the ground
            Run(0.2f, default); // let the colliders register
            Physics.SyncTransforms();
            float k = FragileCargo.Core.BusArtConfig.Active.BusScale;
            Walker w = MakeWalker(new Vector3(3.0f, 0.05f, -0.05f * k));
            Vector3 last = Vector3.zero;
            for (int i = 0; i < 300; i++) WalkStep(ref w, Vector3.left, false, ref last); // plain walking, no jumping: through the opening at 1.2 m wide
            Vector3 p = w.Cc.transform.position;
            TestContext.WriteLine("WALKIN: walked in through the right-hand sliding door without jumping: ended at x={0:F2} y={1:F2} z={2:F2} (floor top is 0.72 m above the ground, door opening z -0.6..0.55)", p.x, p.y, p.z);
            bool grounded = w.Cc.isGrounded;
            Object.DestroyImmediate(w.Cc.gameObject);
            Assert.Less(p.x, 0.6f * k, "must be inside the cabin");
            Assert.AreEqual(0.72f * k, p.y, 0.1f, "must stand on the cabin floor");
            Assert.IsTrue(grounded);
        }

        [Test]
        public void PlayerCannotWalkThroughTheLeftWall()
        {
            Build(false);
            _car.Body.isKinematic = true;
            _car.transform.position = new Vector3(0f, GreyboxVehicleBuilder.BusGround, 0f);
            Run(0.2f, default);
            Physics.SyncTransforms();
            float k = FragileCargo.Core.BusArtConfig.Active.BusScale;
            Walker w = MakeWalker(new Vector3(-0.5f * k, 0.8f * k, -1.2f * k)); // inside, on the floor, rear aisle
            Vector3 last = Vector3.zero;
            for (int i = 0; i < 200; i++) WalkStep(ref w, Vector3.left, false, ref last);
            float x = w.Cc.transform.position.x;
            Object.DestroyImmediate(w.Cc.gameObject);
            Assert.Greater(x, -1.1f * k, "the left wall must hold");
        }

        /// <summary>
        /// Design (docs/design/LEVEL_AMAZON.md "Gameplay loop v2"): packages are loaded from the ground with E near the trailer; riders sit in the bus. The deck (0.9 m above the ground) is CARGO space,
        /// not a walkway, so a player jogging and jumping into the tail must be stopped by the planks and the tail rails (StandDeckTail, StandPlayerRailTail), not climb or clip through
        /// (replaces PlayerCanJumpOntoTheTrailerDeckAndWalkAlongIt, which failed before the collision rework and asked for the opposite).
        /// </summary>
        [Test]
        public void PlayerRunningAndJumpingIntoTheTrailerTailIsStoppedAtTheBoards()
        {
            Build(true);
            _car.Body.isKinematic = true; _trailer.Body.isKinematic = true;
            Run(0.2f, default);
            Physics.SyncTransforms();
            float tz = _trailer.transform.position.z;
            Walker w = MakeWalker(new Vector3(0f, 0.05f, tz - 4.0f));
            Vector3 last = Vector3.zero;
            for (int i = 0; i < 100; i++) WalkStep(ref w, Vector3.forward, true, ref last);
            Vector3 p = w.Cc.transform.position;
            TestContext.WriteLine("TAIL trailer: ran + jumped at the tail from behind: ended at trailer-relative z={0:F2}, feet {1:F2} m above ground (deck 0.90), highest {2:F2}", p.z - tz, p.y, w.MaxY);
            Object.DestroyImmediate(w.Cc.gameObject);
            // The run ends mid-jump (y is the jump apex, not a stance): what counts is that the player never got past the drawn tail boards (overhang reaches -3.4).
            Assert.Less(p.z - tz, -3.3f, "must be stopped behind the drawn tail boards (tail overhang reaches about -3.4)");
        }
    }
}
