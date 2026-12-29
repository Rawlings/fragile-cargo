using FragileCargo.Core;
using FragileCargo.VehiclePhysics;
using FragileCargo.VehiclePhysics.Greybox;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FragileCargo.CargoSystem.Tests
{
    /// <summary>Shoving a parked, hitched bus on real PhysX with the shipped configs: 1 pusher shifts it, 2-3 get it going.</summary>
    public class PushSimulationTests
    {
        private const float Dt = 0.02f;
        private SimulationMode _previousMode;
        private GameObject _ground;
        private RaycastVehicle _car, _trailer;
        private SurfaceGripConfig _mud;
        private bool _sand;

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
            DestroyRig();
            Object.DestroyImmediate(_ground);
            Physics.simulationMode = _previousMode;
        }

        private void DestroyRig()
        {
            if (_trailer != null) Object.DestroyImmediate(_trailer.gameObject);
            if (_car != null) Object.DestroyImmediate(_car.gameObject);
        }

        private static T Load<T>(string path) where T : Object => AssetDatabase.LoadAssetAtPath<T>("Assets/_Project/ScriptableObjects/" + path);

        private void BuildRig()
        {
            DestroyRig();
            var hitch = Load<HitchConfig>("Cargo/HitchConfig.asset");
            _car = GreyboxVehicleBuilder.Build(Load<VehicleConfig>("Vehicles/VehicleConfig_Junker.asset"), new Vector3(0f, 1.1f, 0f), Quaternion.identity);
            _car.AutoStep = false;
            if (_sand) { _car.SoftnessOnAnyGround = true; _car.SoftnessAt = (x, z) => 0.95f; }
            Vector3 origin = _car.transform.TransformPoint(hitch.AnchorOnTow) - hitch.AnchorOnTrailer;
            _trailer = GreyboxVehicleBuilder.Build(Load<VehicleConfig>("Vehicles/VehicleConfig_Trailer.asset"), GreyboxVehicleBuilder.TrailerLayout, origin, Quaternion.identity, name: "PushTrailer");
            _trailer.AutoStep = false;
            if (_sand) { _trailer.SoftnessOnAnyGround = true; _trailer.SoftnessAt = (x, z) => 0.95f; }
            Hitch.Attach(_car.Body, _trailer.Body, hitch);
            Physics.SyncTransforms();
            Run(3f);
        }

        private void Run(float seconds, Vector3 rawForce = default)
        {
            for (int i = 0; i < Mathf.RoundToInt(seconds / Dt); i++)
            {
                // the driverless parking brake, as PlayerVehicleInput applies it
                float v = _car.Telemetry.ForwardSpeed;
                _car.SetInput(VehicleInput.FromDriveAxis(DriverlessBrake.Axis(v), 0f, v, DriverlessBrake.Park(v)));
                _trailer.SetInput(default);
                if (rawForce != default) _car.Body.AddForce(rawForce);
                _car.Step(Dt);
                _trailer.Step(Dt);
                Physics.Simulate(Dt);
            }
        }

        private static PushAssist Assist(int pushers, Vector3 dir)
        {
            PushConfig cfg = PushConfig.Active;
            return new PushAssist
            {
                Force = dir * Mathf.Min(cfg.MaxTotalForce, cfg.ForcePerPusher * pushers),
                Lift = cfg.LiftPerExtraPusher * (pushers - 1),
                TargetSpeed = PushRules.TargetSpeed(pushers, cfg.TargetSpeedOne, cfg.TargetSpeedTwo, cfg.TargetSpeedThree),
                SandRelief = PushRules.SandRelief(pushers, cfg.SandReliefPerPusher, cfg.MaxSandRelief),
                LateralGrip = cfg.LateralGripWhilePushed,
            };
        }

        // Driver floors it on deep sand (cp-7 drift softness 0.95) while `pushers` shove from behind (+z). Returns the speed after 4 s and the peak over 12 s; rig is hitched.
        private (float at4, float peak, float end) SandRun(int pushers)
        {
            DestroyRig();
            _sand = true;
            BuildRig();
            _sand = false;
            float peak = 0f, at4 = 0f, v = 0f;
            for (int i = 0; i < 600; i++)
            {
                _car.Push = pushers > 0 && v < 2f ? Assist(pushers, Vector3.forward) : default;   // the host only shoves a bus slower than MaxBusSpeed
                v = _car.Telemetry.ForwardSpeed;
                _car.SetInput(VehicleInput.FromDriveAxis(1f, 0f, v, false));
                _trailer.SetInput(default);
                _car.Step(Dt); _trailer.Step(Dt); Physics.Simulate(Dt);
                peak = Mathf.Max(peak, _car.Telemetry.ForwardSpeed);
                if (i == 199) at4 = _car.Telemetry.ForwardSpeed;
            }
            return (at4, peak, _car.Telemetry.ForwardSpeed);
        }

        private sealed class ImpulseProbe : MonoBehaviour
        {
            public float Peak;
            private void OnCollisionStay(Collision c) { Peak = Mathf.Max(Peak, c.impulse.magnitude); }
            private void OnCollisionEnter(Collision c) { Peak = Mathf.Max(Peak, c.impulse.magnitude); }
        }

        [Test]
        public void PusherInTheHitchGap_OnASandSlopeWithTheBusRollingBack_IsNotSqueezedLaunchedOrBuried()
        {
            // 5 deg slope rising along +z (bus faces uphill), deep sand, throttle released: the rig rolls back toward the trailer; a 80 kg pusher stands at the push spot behind the bus.
            _ground.transform.rotation = Quaternion.Euler(-5f, 0f, 0f);
            _sand = true;
            DestroyRig();
            BuildRig();
            _sand = false;
            Bounds b = default; bool first = true;
            foreach (Collider c in _car.GetComponentsInChildren<Collider>()) { if (first) { b = c.bounds; first = false; } else b.Encapsulate(c.bounds); }
            Vector3 spot = _car.transform.TransformPoint(new Vector3(0f, 0f, -(b.extents.z + 0.7f) )); spot.y = _car.transform.position.y;
            var go = new GameObject("PusherCapsule");
            go.transform.position = spot;
            var cap = go.AddComponent<CapsuleCollider>(); cap.height = 1.8f; cap.radius = 0.3f; cap.center = new Vector3(0f, 0.9f, 0f);
            var rb = go.AddComponent<Rigidbody>(); rb.mass = 80f; rb.constraints = RigidbodyConstraints.FreezeRotation;
            var probe = go.AddComponent<ImpulseProbe>();
            Vector3 start = go.transform.position; float peakSpeed = 0f;
            _car.Body.linearVelocity = -_car.transform.forward * 3f; // worst case: the bus surges back at 3 m/s while the trailer is braked and holds the gap shut
            _trailer.Body.linearVelocity = Vector3.zero;
            for (int i = 0; i < 400; i++)
            {
                float v = _car.Telemetry.ForwardSpeed;
                _car.SetInput(VehicleInput.FromDriveAxis(0f, 0f, v, false)); // throttle released, brakes off: it rolls back
                _trailer.SetInput(VehicleInput.FromDriveAxis(0f, 0f, _trailer.Telemetry.ForwardSpeed, true));
                _car.Step(Dt); _trailer.Step(Dt); Physics.Simulate(Dt);
                peakSpeed = Mathf.Max(peakSpeed, rb.linearVelocity.magnitude);
            }
            Vector3 trailerLocal = _trailer.transform.InverseTransformPoint(go.transform.position);
            bool insideTrailer = false;
            foreach (Collider c in _trailer.GetComponentsInChildren<Collider>()) if (c.bounds.Contains(go.transform.position + Vector3.up * 0.9f)) insideTrailer = true;
            TestContext.WriteLine($"[CRUSH] peakImpulse(callbacks, may not fire in EditMode)={probe.Peak:F1} Ns, momentum bound m*vmax={peakSpeed * 80f:F0} Ns peakSpeed={peakSpeed:F2} m/s moved={(go.transform.position - start).magnitude:F2} m insideTrailer={insideTrailer} y={go.transform.position.y - start.y:F2}");
            Object.DestroyImmediate(go);
            _ground.transform.rotation = Quaternion.identity;
            Assert.Less(peakSpeed, 4f, "not launched (flinger launches start at 12.5 m/s)");
            Assert.Less(Mathf.Max(probe.Peak, peakSpeed * 80f), 2000f, "not squeezed: impulse (callbacks, or the momentum the capsule gained: m * peak speed)");
            Assert.IsFalse(insideTrailer, "not under/inside the trailer");
        }

        [Test]
        public void DeepSand_BusCrawlsAlone_CrewShoveDigsItOut_AndStaysCapped()
        {
            var r0 = SandRun(0); var r2 = SandRun(2); var r3 = SandRun(3);
            TestContext.WriteLine($"[SANDPUSH] pushers=0 at4={r0.at4:F2} peak={r0.peak:F2} end={r0.end:F2}; pushers=2 at4={r2.at4:F2} peak={r2.peak:F2} end={r2.end:F2}; pushers=3 at4={r3.at4:F2} peak={r3.peak:F2} end={r3.end:F2} m/s");
            Assert.Less(r0.peak, 3f, "alone in deep sand the bus crawls (this is the bogged state)");
            Assert.Greater(r2.at4, r0.at4 + 0.5f, "two pushers get it moving clearly faster");
            Assert.Greater(r2.peak, 1.8f, "two pushers take it to the 2 m/s shove cap");
            Assert.Less(r3.peak, 14f, "bounded");
            Assert.LessOrEqual(PushRules.SandRelief(9, PushConfig.Active.SandReliefPerPusher, PushConfig.Active.MaxSandRelief), PushConfig.Active.MaxSandRelief + 1e-4f);
        }


        // Driver floors it in the Amazon mud wallow (SurfaceGrip_Sink on the whole ground) while `pushers` shove from behind; speed after 4 s, peak over 12 s, deepest MudSoftness seen.
        private (float at4, float peak, float soft) WallowRun(int pushers)
        {
            DestroyRig();
            var zone = _ground.AddComponent<SurfaceGripZone>();
            zone.Config = Load<SurfaceGripConfig>("Physics/SurfaceGrip_Sink.asset");
            BuildRig();
            float peak = 0f, at4 = 0f, v = 0f, soft = 0f;
            for (int i = 0; i < 600; i++)
            {
                _car.Push = pushers > 0 && v < 2f ? Assist(pushers, Vector3.forward) : default;
                v = _car.Telemetry.ForwardSpeed;
                _car.SetInput(VehicleInput.FromDriveAxis(1f, 0f, v, false));
                _trailer.SetInput(default);
                _car.Step(Dt); _trailer.Step(Dt); Physics.Simulate(Dt);
                peak = Mathf.Max(peak, _car.Telemetry.ForwardSpeed);
                soft = Mathf.Max(soft, _car.MudSoftness);
                if (i == 199) at4 = _car.Telemetry.ForwardSpeed;
            }

            Object.DestroyImmediate(zone);
            return (at4, peak, soft);
        }

        [Test]
        public void MudWallow_BogsTheBusAlone_ReportsABog_AndTheCrewShoveDigsItOut()
        {
            var r0 = WallowRun(0); var r2 = WallowRun(2); var r3 = WallowRun(3);
            TestContext.WriteLine($"[WALLOWPUSH] pushers=0 at4={r0.at4:F2} peak={r0.peak:F2} soft={r0.soft:F2}; pushers=2 at4={r2.at4:F2} peak={r2.peak:F2}; pushers=3 at4={r3.at4:F2} peak={r3.peak:F2}");
            Assert.GreaterOrEqual(r0.soft, 0.9f, "the wallow reads as a bog for the host's hint");
            Assert.Greater(r2.at4, r0.at4 + 0.3f, "two pushers get it moving clearly faster than the driver alone");
            Assert.Greater(r3.at4, r0.at4 + 0.3f);
            Assert.Less(r3.peak, 14f, "bounded");
        }

        // Average speed (m/s) of the bus along the shove over 3 s from rest.
        private float Speed(int pushers, Vector3 dir, bool oldWay, bool mud = false)
        {
            DestroyRig();
            if (mud) _ground.AddComponent<SurfaceGripZone>().Config = _mud;
            BuildRig();

            Vector3 from = _car.Body.position;
            if (oldWay) Run(3f, dir * Mathf.Min(15000f, 6000f * pushers));
            else { _car.Push = Assist(pushers, dir); Run(3f); }
            float speed = Vector3.Dot(_car.Body.position - from, dir) / 3f;
            if (mud) Object.DestroyImmediate(_ground.GetComponent<SurfaceGripZone>());
            return speed;
        }

        [Test]
        [Category("Critical")]
        public void OnePusherShiftsTheParkedBus_MoreGetItGoing_FromNoseTailAndSide()
        {
            _mud = Load<SurfaceGripConfig>("Physics/SurfaceGrip_Mud.asset");
            foreach (var (name, dir, mud) in new[] { ("nose", Vector3.back, false), ("tail", Vector3.forward, false), ("side", Vector3.right, false), ("mud", Vector3.forward, true) })
            {
                var after = new float[4];
                for (int n = 1; n <= 3; n++)
                {
                    float before = Speed(n, dir, true, mud);
                    after[n] = Speed(n, dir, false, mud);
                    TestContext.WriteLine($"[PUSHSPEED] {name} pushers={n} before={before:F2} after={after[n]:F2} m/s");
                }

                Assert.Greater(after[1], mud ? -0.01f : 0.15f, name + ": one pusher");
                Assert.Less(after[1], 0.8f, name + ": one pusher stays slow");
                Assert.Greater(after[2], 0.5f, name + ": two get it going");
                Assert.Greater(after[3], after[2], name + ": three beat two");
            }
        }

        // Metres the bus gets in 6 s when the shove has to take it up a kerb just ahead of the front wheels, or out of a ditch side (ramp).
        private float Climb(int pushers, bool kerb)
        {
            DestroyRig();
            BuildRig();
            var step = new GameObject("Obstacle");
            var box = step.AddComponent<BoxCollider>();
            if (kerb)
            {
                box.size = new Vector3(20f, 0.4f, 12f);
                step.transform.position = new Vector3(0f, 0.2f - 0.2f, 9.5f); // top 0.2 m above the road, face at z = 3.5
            }
            else
            {
                box.size = new Vector3(20f, 1f, 30f);
                var tilt = Quaternion.Euler(-9f, 0f, 0f);
                step.transform.SetPositionAndRotation(new Vector3(0f, 0f, 3.5f) + tilt * new Vector3(0f, -0.5f, 15f), tilt);
            }

            Physics.SyncTransforms();
            Vector3 from = _car.Body.position;
            _car.Push = Assist(pushers, Vector3.forward);
            Run(6f);
            Object.DestroyImmediate(step);
            return _car.Body.position.z - from.z;
        }

        [Test]
        public void ACrewGetsTheBusUpAKerbAndOutOfADitch()
        {
            foreach (bool kerb in new[] { true, false })
                for (int n = 1; n <= 3; n++)
                {
                    float metres = Climb(n, kerb);
                    TestContext.WriteLine($"[PUSHCLIMB] {(kerb ? "kerb0.2m" : "ramp9deg")} pushers={n} moved={metres:F2} m");
                    if (n == 3) Assert.Greater(metres, 3f, kerb ? "kerb" : "ramp");
                }
        }
    }
}
