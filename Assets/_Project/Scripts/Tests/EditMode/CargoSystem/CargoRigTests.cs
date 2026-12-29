using FragileCargo.VehiclePhysics;
using FragileCargo.VehiclePhysics.Greybox;
using FragileCargo.VehiclePhysics.Soak;
using NUnit.Framework;
using UnityEngine;

namespace FragileCargo.CargoSystem.Tests
{
    public class CargoSloshTests
    {
        private const float Dt = 0.02f;

        [Test]
        public void ConstantAcceleration_SettlesAtTheSpringBalanceOppositeTheAcceleration()
        {
            var slosh = new CargoSlosh();
            for (int i = 0; i < 400; i++) slosh.Step(new Vector2(0f, 4f), Dt, 18f, 3.5f, 0.6f, 1f);
            // balance: k*x = -gain*a  ->  x = -0.6*4/18
            Assert.AreEqual(-0.6f * 4f / 18f, slosh.Offset.y, 1e-3f);
            Assert.AreEqual(0f, slosh.Offset.x, 1e-6f);
            Assert.Less(slosh.Velocity.magnitude, 1e-3f);
        }

        [Test]
        public void WhenAccelerationStopsTheLoadReturnsToTheMiddle()
        {
            var slosh = new CargoSlosh();
            for (int i = 0; i < 100; i++) slosh.Step(new Vector2(3f, -2f), Dt, 18f, 3.5f, 0.6f, 1f);
            Assert.Greater(slosh.Offset.magnitude, 0.02f);
            for (int i = 0; i < 600; i++) slosh.Step(Vector2.zero, Dt, 18f, 3.5f, 0.6f, 1f);
            Assert.Less(slosh.Offset.magnitude, 1e-3f);
        }

        [Test]
        public void OffsetIsClampedToTheCrateAndRigidWhenMaxIsZero()
        {
            var slosh = new CargoSlosh();
            for (int i = 0; i < 200; i++) slosh.Step(new Vector2(40f, 0f), Dt, 18f, 3.5f, 0.6f, 0.25f);
            Assert.LessOrEqual(slosh.Offset.magnitude, 0.25f + 1e-5f);

            var rigid = new CargoSlosh { Offset = Vector2.one, Velocity = Vector2.one };
            rigid.Step(new Vector2(5f, 5f), Dt, 18f, 3.5f, 0.6f, 0f);
            Assert.AreEqual(Vector2.zero, rigid.Offset);
            Assert.AreEqual(Vector2.zero, rigid.Velocity);
        }

        [Test]
        public void NaNAccelerationIsIgnoredAndStepsAreDeterministic()
        {
            var a = new CargoSlosh();
            var b = new CargoSlosh();
            a.Step(new Vector2(float.NaN, 1f), Dt, 18f, 3.5f, 0.6f, 1f);
            Assert.IsFalse(float.IsNaN(a.Offset.x) || float.IsNaN(a.Offset.y));
            for (int i = 0; i < 50; i++)
            {
                a.Step(new Vector2(1f, 2f), Dt, 18f, 3.5f, 0.6f, 1f);
                b.Step(new Vector2(1f, 2f), Dt, 18f, 3.5f, 0.6f, 1f);
            }

            // a took one extra (zero-acceleration) step first, so only check b against a fresh replay of itself
            var c = new CargoSlosh();
            for (int i = 0; i < 50; i++) c.Step(new Vector2(1f, 2f), Dt, 18f, 3.5f, 0.6f, 1f);
            Assert.AreEqual(b.Offset, c.Offset);
            Assert.AreEqual(b.Velocity, c.Velocity);
        }
    }

    public class CrateMathTests
    {
        [Test]
        public void Damage_IsZeroBelowThresholdAndLinearAbove()
        {
            Assert.AreEqual(0f, CrateMath.Damage(100f, 120f, 0.1f));
            Assert.AreEqual(0f, CrateMath.Damage(120f, 120f, 0.1f));
            Assert.AreEqual(8f, CrateMath.Damage(200f, 120f, 0.1f), 1e-5f);
            Assert.AreEqual(0f, CrateMath.Damage(float.NaN, 120f, 0.1f));
            Assert.AreEqual(0f, CrateMath.Damage(float.PositiveInfinity, 120f, 0.1f));
        }

        [Test]
        public void HitchConfig_DefaultsAreValid()
        {
            var cfg = ScriptableObject.CreateInstance<HitchConfig>();
            Assert.IsTrue(cfg.Validate(out string problem), problem);
            Object.DestroyImmediate(cfg);
        }
    }

    /// <summary>Car + hitched trailer + loose crate on the real PhysX scene, stepped manually.</summary>
    public class CargoRigTests
    {
        private const float Dt = 0.02f;

        private SimulationMode _previousMode;
        private GameObject _ground;
        private VehicleConfig _carConfig, _trailerConfig;
        private HitchConfig _hitchConfig;
        private CrateConfig _crateConfig;
        private RaycastVehicle _car, _trailer;
        private Crate _crate;
        private ConfigurableJoint _joint;
        private bool _withCrate = true;
        private bool _withHitch = true;

        [SetUp]
        public void SetUp()
        {
            _previousMode = Physics.simulationMode;
            Physics.simulationMode = SimulationMode.Script;
            _carConfig = ScriptableObject.CreateInstance<VehicleConfig>();
            _trailerConfig = ScriptableObject.CreateInstance<VehicleConfig>();
            _trailerConfig.ApplyTrailerPreset();
            _hitchConfig = ScriptableObject.CreateInstance<HitchConfig>();
            _crateConfig = ScriptableObject.CreateInstance<CrateConfig>();

            _ground = new GameObject("TestGround");
            _ground.transform.position = new Vector3(0f, -0.5f, 0f);
            _ground.AddComponent<BoxCollider>().size = new Vector3(4000f, 1f, 4000f);
            Physics.SyncTransforms();
        }

        [TearDown]
        public void TearDown()
        {
            DestroyRig();
            Object.DestroyImmediate(_ground);
            Object.DestroyImmediate(_carConfig);
            Object.DestroyImmediate(_trailerConfig);
            Object.DestroyImmediate(_hitchConfig);
            Object.DestroyImmediate(_crateConfig);
            Physics.simulationMode = _previousMode;
        }

        private void DestroyRig()
        {
            if (_crate != null) Object.DestroyImmediate(_crate.gameObject);
            if (_trailer != null) Object.DestroyImmediate(_trailer.gameObject);
            if (_car != null) Object.DestroyImmediate(_car.gameObject);
            _crate = null;
            _trailer = null;
            _car = null;
        }

        private void BuildRig()
        {
            _car = GreyboxVehicleBuilder.Build(_carConfig, new Vector3(0f, 1.1f, 0f), Quaternion.identity);
            _car.AutoStep = false;

            // Place the trailer so the two hitch anchors coincide in the world.
            Vector3 anchorWorld = _car.transform.TransformPoint(_hitchConfig.AnchorOnTow);
            Vector3 trailerOrigin = anchorWorld - _hitchConfig.AnchorOnTrailer;
            _trailer = GreyboxVehicleBuilder.Build(_trailerConfig, GreyboxVehicleBuilder.TrailerLayout, trailerOrigin, Quaternion.identity, name: "GreyboxTrailer");
            _trailer.AutoStep = false;
            if (_withHitch) _joint = Hitch.Attach(_car.Body, _trailer.Body, _hitchConfig);
            if (!_withCrate) { Physics.SyncTransforms(); return; }

            // Crate sits on the deck, slightly toward the front axle.
            var go = new GameObject("Crate");
            go.transform.position = trailerOrigin + new Vector3(0f, GreyboxVehicleBuilder.TrailerLayout.ChassisSize.y * 0.5f + _crateConfig.Size.y * 0.5f + 0.01f, 0.2f);
            go.AddComponent<Rigidbody>();
            go.AddComponent<BoxCollider>();
            _crate = go.AddComponent<Crate>();
            _crate.Configure(_crateConfig);
            Physics.SyncTransforms();
        }

        private float HitchGap()
        {
            Vector3 a = _car.transform.TransformPoint(_hitchConfig.AnchorOnTow);
            Vector3 b = _trailer.transform.TransformPoint(_hitchConfig.AnchorOnTrailer);
            return Vector3.Distance(a, b);
        }

        private bool CrateOnTrailer()
        {
            if (_crate == null) return true;
            Vector3 local = _trailer.transform.InverseTransformPoint(_crate.transform.position);
            return Mathf.Abs(local.x) < 1.2f && Mathf.Abs(local.z) < 1.8f && local.y > 0f && local.y < 1.2f;
        }

        private struct Result
        {
            public float MaxHitchGap, MaxSpeed, MinTrailerUp, MaxTrailerRollDeg;
            public int CrateOffTrailerSteps, DamageTicks;
            public float MaxSloshOffset;
            public bool Finite;
            public Vector3 CratePos, TrailerPos;
        }

        private Result Drive(float seconds, bool scripted, VehicleInput constant = default)
        {
            var driver = new ScriptedDriver();
            var r = new Result { MinTrailerUp = 1f, Finite = true };
            int steps = Mathf.RoundToInt(seconds / Dt);
            for (int i = 0; i < steps; i++)
            {
                float t = i * Dt;
                VehicleInput input = scripted ? driver.Sample(t, _car.Telemetry.ForwardSpeed) : constant;
                if (_crate != null) _crate.StepLoad(Dt);
                _car.SetInput(input);
                _car.Step(Dt);
                _trailer.SetInput(default);
                _trailer.Step(Dt);
                Physics.Simulate(Dt);

                r.MaxHitchGap = Mathf.Max(r.MaxHitchGap, HitchGap());
                r.MaxSpeed = Mathf.Max(r.MaxSpeed, _car.Body.linearVelocity.magnitude);
                r.MinTrailerUp = Mathf.Min(r.MinTrailerUp, Vector3.Dot(_trailer.transform.up, Vector3.up));
                r.MaxTrailerRollDeg = Mathf.Max(r.MaxTrailerRollDeg, Mathf.Acos(Mathf.Clamp(Vector3.Dot(_trailer.transform.up, Vector3.up), -1f, 1f)) * Mathf.Rad2Deg);
                if (!CrateOnTrailer()) r.CrateOffTrailerSteps++;
                if (_crate != null) r.MaxSloshOffset = Mathf.Max(r.MaxSloshOffset, _crate.Slosh.Offset.magnitude);
                Vector3 c = _crate != null ? _crate.transform.position : Vector3.zero, tp = _trailer.transform.position;
                if (float.IsNaN(c.x + c.y + c.z + tp.x + tp.y + tp.z)) r.Finite = false;
            }

            r.DamageTicks = _crate != null ? _crate.DamageTicks : 0;
            r.CratePos = _crate != null ? _crate.transform.position : Vector3.zero;
            r.TrailerPos = _trailer.transform.position;
            return r;
        }

        private static void TeleportBody(RaycastVehicle vehicle, Vector3 position, Quaternion rotation)
        {
            Rigidbody body = vehicle.Body;
            body.position = position;
            body.rotation = rotation;
            body.transform.SetPositionAndRotation(position, rotation); // the wheel mounts hang off the transform (NetworkedTrailer does the same)
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            vehicle.ResetHiddenState();
        }

        [Test]
        public void TeleportingTheWholeRigAcrossTheMapDoesNotLaunchTheCrate()
        {
            BuildRig();
            Drive(25f, true); // somewhere far from the start, moving
            Drive(12f, false, new VehicleInput { Brake = 1f }); // then parked long enough for everything to fall asleep, like a delivered rig
            _car.Body.Sleep(); _trailer.Body.Sleep(); _crate.Body.Sleep(); // a delivered rig that has been still for seconds
            TestContext.WriteLine("asleep before teleport: car={0} trailer={1} crate={2}", _car.Body.IsSleeping(), _trailer.Body.IsSleeping(), _crate.Body.IsSleeping());
            float travelled = _car.Body.position.magnitude;
            Assert.Greater(travelled, 40f, "the rig must have gone a long way for this to mean anything");

            // What the host does for a recovery or a restart: everything back to the start pose, stopped.
            Vector3 position = new Vector3(0f, 1.1f, 0f);
            Quaternion rotation = Quaternion.identity;
            TeleportBody(_car, position, rotation);
            Vector3 trailerPosition = position + rotation * (_hitchConfig.AnchorOnTow - _hitchConfig.AnchorOnTrailer);
            TeleportBody(_trailer, trailerPosition, rotation);
            _crate.Body.position = trailerPosition + new Vector3(0f, GreyboxVehicleBuilder.TrailerLayout.ChassisSize.y * 0.5f + _crateConfig.Size.y * 0.5f + 0.01f, 0.2f);
            _crate.Body.rotation = rotation;
            _crate.Body.linearVelocity = Vector3.zero;
            _crate.Body.angularVelocity = Vector3.zero;
            _crate.RestoreLoad(default, Vector3.zero);
            Physics.SyncTransforms();

            float startCrateY = _crate.Body.position.y, maxCrateY = startCrateY, maxCrateSpeed = 0f, maxTrailerY = _trailer.Body.position.y;
            for (int i = 0; i < 150; i++)
            {
                _crate.StepLoad(Dt);
                _car.SetInput(default);
                _car.Step(Dt);
                _trailer.SetInput(default);
                _trailer.Step(Dt);
                Physics.Simulate(Dt);
                maxCrateY = Mathf.Max(maxCrateY, _crate.Body.position.y);
                maxTrailerY = Mathf.Max(maxTrailerY, _trailer.Body.position.y);
                maxCrateSpeed = Mathf.Max(maxCrateSpeed, _crate.Body.linearVelocity.magnitude);
            }

            TestContext.WriteLine("teleport after {0:F0} m: crateY {1:F2}->{2:F2} maxCrateSpeed={3:F1} maxTrailerY={4:F2}", travelled, startCrateY, maxCrateY, maxCrateSpeed, maxTrailerY);
            Assert.Less(maxCrateY - startCrateY, 0.6f, "the crate must not be flung upward by a teleport");
            Assert.Less(maxCrateSpeed, 4f);
        }

        [Test]
        public void RigSettlesWithTrailerOnAllWheelsAndCrateAtRest()
        {
            BuildRig();
            Assert.IsTrue(_trailerConfig.Validate(_trailer.WheelCount, out string problem), problem);
            Result r = Drive(5f, false);
            _trailer.Step(0.0001f);

            Assert.AreEqual(4, _trailer.Telemetry.GroundedWheels);
            Assert.Less(r.MaxHitchGap, 0.05f, "hitch must hold at rest");
            Assert.AreEqual(0, r.CrateOffTrailerSteps);
            Assert.AreEqual(0, r.DamageTicks, "resting contact must not damage the crate");
            Assert.AreEqual(_crateConfig.MaxIntegrity, _crate.Integrity);
            Assert.Greater(r.MinTrailerUp, 0.99f);
        }

        [Test]
        public void TrailerFollowsTheCarStraightAndHitchHolds()
        {
            BuildRig();
            Result r = Drive(10f, false, new VehicleInput { Throttle = 1f });
            Assert.IsTrue(r.Finite);
            Assert.Greater(_car.Body.linearVelocity.magnitude, 10f, "car should be moving");
            Assert.Greater(_trailer.Body.linearVelocity.magnitude, 8f, "trailer should be pulled along");
            Assert.Less(r.MaxHitchGap, 0.1f);
            Assert.AreEqual(0, r.CrateOffTrailerSteps, "crate should ride the trailer in a straight launch");
            Assert.Less(Mathf.Abs(_trailer.transform.position.x), 1.5f, "straight line stays straight");
        }

        [Test]
        public void CrateDamageEventsFollowApplyImpact()
        {
            BuildRig();
            int events = 0;
            float lastIntegrity = 0f;
            _crate.Damaged.Subscribe(d => { events++; lastIntegrity = d.IntegrityAfter; });

            Assert.AreEqual(0f, _crate.ApplyImpact(100f), "below threshold");
            Assert.AreEqual(0, events);
            float dealt = _crate.ApplyImpact(620f); // (620-120)*0.08 = 40
            Assert.AreEqual(40f, dealt, 1e-3f);
            Assert.AreEqual(1, events);
            Assert.AreEqual(60f, _crate.Integrity, 1e-3f);
            Assert.AreEqual(_crate.Integrity, lastIntegrity, 1e-4f);

            _crate.DamageEnabled = false;
            Assert.AreEqual(0f, _crate.ApplyImpact(5000f), "clients mirroring the host must not self-damage");
            _crate.DamageEnabled = true;
            _crate.ApplyImpact(5000f);
            Assert.IsTrue(_crate.IsBroken);
            Assert.AreEqual(0f, _crate.Integrity, "integrity never goes negative");
            Assert.AreEqual(0f, _crate.ApplyImpact(5000f), "broken crate takes no more damage");
            Assert.AreEqual(2, events);
        }

        [Test]
        public void MirrorStateRaisesOneEventPerMissedDamageTick()
        {
            BuildRig();
            _crate.DamageEnabled = false; // a client mirror
            int events = 0;
            float damageSum = 0f;
            _crate.Damaged.Subscribe(d => { events++; damageSum += d.Damage; });

            _crate.MirrorState(100f, 0);
            Assert.AreEqual(0, events, "no change, no events");
            _crate.MirrorState(60f, 2); // two ticks arrived merged into one reconcile
            Assert.AreEqual(2, events);
            Assert.AreEqual(40f, damageSum, 1e-3f);
            Assert.AreEqual(60f, _crate.Integrity, 1e-3f);
            _crate.MirrorState(60f, 2);
            Assert.AreEqual(2, events, "repeating the same state must not duplicate events");
            Assert.AreEqual(2, _crate.DamageTicks);
        }

        [Test]
        public void IntegrityResetAnnouncesSilentChanges_HandoffAndContinue()
        {
            BuildRig();
            _crate.DamageEnabled = false;
            var seen = new System.Collections.Generic.List<float>();
            _crate.IntegrityReset += seen.Add;
            _crate.MirrorState(0f, 0); // the old zero-default first snapshot: must be announced (HUD read 0%), never swallowed
            Assert.AreEqual(1, seen.Count);
            _crate.MirrorState(_crate.Config.MaxIntegrity, 0); // the host's real full-health state afterwards
            Assert.AreEqual(2, seen.Count);
            Assert.AreEqual(_crate.Config.MaxIntegrity, seen[1], 1e-4f);
            _crate.SetIntegrity(63.5f); // Continue: restored integrity reaches the HUD
            Assert.AreEqual(63.5f, seen[2], 1e-4f);
            _crate.MirrorState(63.5f, 0);
            Assert.AreEqual(3, seen.Count, "no change, no announcement");
        }

        [Test]
        public void ImmunityBlocksImpactsUntilItEnds()
        {
            BuildRig();
            _crate.GrantImmunity(5f);
            Assert.AreEqual(0f, _crate.ApplyImpact(5000f), "immune crates take no impact damage");
            Assert.AreEqual(_crate.Config.MaxIntegrity, _crate.Integrity, 1e-4f);
            _crate.GrantImmunity(0f);
            Assert.Greater(_crate.ApplyImpact(5000f), 0f, "immunity can be cleared");
        }
    }

    public class CrateFlatDamageTests
    {
        [Test]
        public void FlatDamageCostsIntegrityAsOneDamageTick()
        {
            var config = ScriptableObject.CreateInstance<CrateConfig>();
            var go = new GameObject("Crate");
            go.AddComponent<Rigidbody>();
            go.AddComponent<BoxCollider>();
            var crate = go.AddComponent<Crate>();
            crate.Configure(config);
            try
            {
                int events = 0;
                crate.Damaged.Subscribe(_ => events++);
                Assert.AreEqual(15f, crate.ApplyFlatDamage(15f));
                Assert.AreEqual(config.MaxIntegrity - 15f, crate.Integrity, 1e-4f);
                Assert.AreEqual(1, crate.DamageTicks);
                Assert.AreEqual(1, events);
                Assert.AreEqual(0f, crate.ApplyFlatDamage(0f));
                Assert.AreEqual(0f, crate.ApplyFlatDamage(float.NaN));
                Assert.AreEqual(config.MaxIntegrity - 15f, crate.ApplyFlatDamage(1000f), 1e-3f, "cannot take more than what is left");
                Assert.IsTrue(crate.IsBroken);
                Assert.AreEqual(0f, crate.ApplyFlatDamage(5f), "a broken crate takes no more");
                crate.DamageEnabled = false;
            }
            finally
            {
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(config);
            }
        }
    }
}
