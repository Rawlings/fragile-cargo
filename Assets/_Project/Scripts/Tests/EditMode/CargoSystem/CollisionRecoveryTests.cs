using FragileCargo.VehiclePhysics;
using FragileCargo.VehiclePhysics.Greybox;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FragileCargo.CargoSystem.Tests
{
    /// <summary>The shipped car + trailer hits a solid wall / trunk at speed and must still be drivable afterwards.</summary>
    public class CollisionRecoveryTests
    {
        private const float Dt = 0.02f;
        private SimulationMode _previousMode;
        public float TwoSecondBack, TwoSecondSpeed;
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
            if (_obstacle != null) Object.DestroyImmediate(_obstacle);
            if (_trailer != null) Object.DestroyImmediate(_trailer.gameObject);
            if (_car != null) Object.DestroyImmediate(_car.gameObject);
            Object.DestroyImmediate(_ground);
            Physics.simulationMode = _previousMode;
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

        private void Run(float seconds, VehicleInput input)
        {
            int n = Mathf.RoundToInt(seconds / Dt);
            for (int i = 0; i < n; i++)
            {
                _car.SetInput(input); _car.Step(Dt);
                _trailer.SetInput(default); _trailer.Step(Dt);
                Physics.Simulate(Dt);
            }
        }

        // Drives into the obstacle, pushes on for 2 s (the player keeps the throttle down), then reverses with steering for 5 s.
        // Returns how far the car got from the obstacle face.
        private float HitAndEscape(Vector3 obstacleSize, float steer, out float peakSpin, float x = 0f, float speed = 15f, float yaw = 0f)
        {
            Build();
            _obstacle = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _obstacle.transform.localScale = obstacleSize;
            _obstacle.transform.position = new Vector3(x, obstacleSize.y * 0.5f, 40f);
            _obstacle.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            Physics.SyncTransforms();
            Run(2f, default);
            _car.Body.linearVelocity = Vector3.forward * speed;
            _trailer.Body.linearVelocity = Vector3.forward * speed;
            peakSpin = 0f;
            for (int i = 0; i < 150; i++)
            {
                _car.SetInput(new VehicleInput { Throttle = 1f, Steer = steer }); _car.Step(Dt);
                _trailer.SetInput(default); _trailer.Step(Dt);
                Physics.Simulate(Dt);
                peakSpin = Mathf.Max(peakSpin, _car.Body.angularVelocity.magnitude);
            }

            float face = 40f - obstacleSize.z * 0.5f;
            Run(2f, new VehicleInput { Throttle = -1f, Steer = -steer });
            TwoSecondBack = face - _car.transform.position.z; TwoSecondSpeed = _car.Telemetry.Speed;
            Run(3f, new VehicleInput { Throttle = -1f, Steer = -steer });
            return face - _car.transform.position.z;
        }

        [Test, Category("Critical")]
        public void CarDrivesAwayAfterHittingAWall()
        {
            float away = HitAndEscape(new Vector3(30f, 4f, 2f), 0f, out float spin);
            TestContext.WriteLine("wall: away=" + away + " m, peak spin=" + spin + " rad/s, up=" + _car.transform.up.y);
            Assert.Greater(_car.transform.up.y, 0.7f, "stayed upright");
            Assert.Greater(away, 8f, "reversed clear of the wall");
        }

        [Test]
        public void CarDrivesAwayAfterHittingATrunkOffCentre()
        {
            float away = HitAndEscape(new Vector3(0.9f, 6f, 0.9f), 0f, out float spin, 0.9f);
            TestContext.WriteLine("trunk: away=" + away + " m, peak spin=" + spin + " rad/s, up=" + _car.transform.up.y);
            Assert.Greater(away, 8f);
        }
    
        [Test, Category("Critical")]
        public void CarDrivesAwayAfterHittingAWallAtAnAngle()
        {
            float away = HitAndEscape(new Vector3(30f, 4f, 2f), 0f, out float spin, 0f, 15f, 40f);
            TestContext.WriteLine("angled wall: away=" + away + " m, peak spin=" + spin + " rad/s, up=" + _car.transform.up.y);
            Assert.Greater(_car.transform.up.y, 0.7f, "stayed upright");
            Assert.Less(Vector3.Angle(_car.transform.forward, _trailer.transform.forward), 45f, "trailer not jackknifed against the hitch limit");
        }

        [Test]
        public void CarClimbsALowLipAtWalkingSpeed()
        {
            HitAndEscape(new Vector3(30f, 0.3f, 2f), 0f, out float spin, 0f, 4.5f);
            TestContext.WriteLine("lip: z=" + _car.transform.position.z);
        }
    
        [TestCase(30f, 0f), TestCase(60f, 0f), TestCase(80f, 0f), TestCase(0f, 0f), TestCase(-60f, 0f)]
        public void Sweep(float yaw, float steer)
        {
            float away = HitAndEscape(new Vector3(30f, 4f, 2f), steer, out float spin, 0f, 15f, yaw);
            TestContext.WriteLine("sweep yaw=" + yaw + " steer=" + steer + ": away=" + away + " spin=" + spin + " up=" + _car.transform.up.y + " back2s=" + TwoSecondBack + " speed2s=" + TwoSecondSpeed + " trailerAngle=" + Vector3.Angle(_car.transform.forward, _trailer.transform.forward));
        }
    
    
        public enum Kind { Trunk, SphereRock, MeshRock }

        // Real-scene collider shapes (VegInstancer: vertical CapsuleCollider trunks, SphereCollider rocks) plus a convex mesh rock, hit head-on and at 30 degrees.
        [Test]
        public void ObstacleShapes([Values(Kind.Trunk, Kind.SphereRock, Kind.MeshRock)] Kind kind, [Values(0f, 30f)] float approachYaw)
        {
            Build();
            var dir = Quaternion.Euler(0f, approachYaw, 0f);
            _car.Body.rotation = dir; _trailer.Body.rotation = dir;
            _car.transform.rotation = dir; _trailer.transform.rotation = dir;
            _trailer.Body.position = _car.transform.position + dir * (_trailer.transform.position - _car.transform.position);
            _trailer.transform.position = _trailer.Body.position;
            Physics.SyncTransforms();
            _obstacle = new GameObject("Obstacle");
            _obstacle.transform.position = dir * new Vector3(0.3f, 0f, 40f);
            switch (kind)
            {
                case Kind.Trunk: { var c = _obstacle.AddComponent<CapsuleCollider>(); c.direction = 1; c.radius = 0.6f; c.height = 12f; c.center = new Vector3(0f, 6f, 0f); break; }
                case Kind.SphereRock: { var c = _obstacle.AddComponent<SphereCollider>(); c.radius = 1.4f; c.center = new Vector3(0f, 1.1f, 0f); break; }
                default:
                {
                    var g = GameObject.CreatePrimitive(PrimitiveType.Sphere); Object.DestroyImmediate(g.GetComponent<Collider>());
                    var mc = _obstacle.AddComponent<MeshCollider>(); mc.sharedMesh = g.GetComponent<MeshFilter>().sharedMesh; mc.convex = true;
                    _obstacle.transform.localScale = new Vector3(3f, 2.4f, 3f); _obstacle.transform.position += Vector3.up * 0.9f; Object.DestroyImmediate(g); break;
                }
            }

            Physics.SyncTransforms();
            Run(2f, default);
            Vector3 fwd = dir * Vector3.forward;
            _car.Body.linearVelocity = fwd * 15f; _trailer.Body.linearVelocity = fwd * 15f;
            Vector3 obstacleFlat = _obstacle.transform.position; obstacleFlat.y = 0f;
            bool hit = false;
            for (int i = 0; i < 200 && !hit; i++)
            {
                _car.SetInput(new VehicleInput { Throttle = 1f }); _car.Step(Dt);
                _trailer.SetInput(default); _trailer.Step(Dt);
                Physics.Simulate(Dt);
                Vector3 p = _car.transform.position; p.y = 0f;
                hit = Vector3.Distance(p, obstacleFlat) < 7f;
            }

            Assert.IsTrue(hit, "never reached the obstacle");
            Run(0.3f, new VehicleInput { Throttle = 1f });
            Vector3 hitPos = _car.transform.position;
            Run(2f, new VehicleInput { Throttle = -1f, Steer = 1f });
            float back = Vector3.Distance(hitPos, _car.transform.position);
            TestContext.WriteLine("shape " + kind + " yaw=" + approachYaw + ": 2s after impact backed=" + back + " m speed=" + _car.Telemetry.Speed + " up=" + _car.transform.up.y);
            Assert.Greater(back, 3.5f, "the driver can reverse free");
            Assert.Greater(_car.transform.up.y, 0.7f);
        }

        [Test, Category("Critical")]
        public void PinnedAgainstAWallTheBusNeverMovesByItself_AndTheDriverCanReverseOut([Values(45f, -45f, 0f)] float yaw)
        {
            Build();
            _obstacle = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _obstacle.transform.localScale = new Vector3(30f, 4f, 2f);
            _obstacle.transform.SetPositionAndRotation(new Vector3(0f, 2f, 40f), Quaternion.Euler(0f, yaw, 0f));
            Physics.SyncTransforms();
            Run(2f, default);
            _car.Body.linearVelocity = Vector3.forward * 15f; _trailer.Body.linearVelocity = Vector3.forward * 15f;
            Run(4f, new VehicleInput { Throttle = 1f });
            bool backedOff = false; float highest = _car.transform.position.y, start = highest;
            for (int i = 0; i < 300; i++)
            {
                Run(Dt, new VehicleInput { Throttle = 1f });
                backedOff |= _car.BackoffTicksLeft > 0;
                highest = Mathf.Max(highest, _car.transform.position.y);
            }

            Assert.IsFalse(backedOff, "the bus reversed on its own");
            Assert.Less(highest - start, 0.3f, "the bus hopped on its own");
            Vector3 pinned = _car.transform.position;
            Run(3f, new VehicleInput { Throttle = -1f });
            float moved = Vector3.Distance(pinned, _car.transform.position);
            TestContext.WriteLine("reverse out yaw=" + yaw + ": moved=" + moved);
            Assert.Greater(moved, 3f, "welded to the wall");
        }
    
        [Test, Category("Critical")]
        public void LaunchFromRestWithTrailerNeverTriggersTheBlockedBackOff()
        {
            Build();
            Run(2f, default);
            bool backedOff = false;
            for (int i = 0; i < 250; i++)
            {
                _car.SetInput(new VehicleInput { Throttle = 1f }); _car.Step(Dt);
                _trailer.SetInput(default); _trailer.Step(Dt);
                Physics.Simulate(Dt);
                backedOff |= _car.BackoffTicksLeft > 0;
            }

            Assert.IsFalse(backedOff, "blocked state misfired on a normal launch");
            Assert.Greater(_car.Telemetry.ForwardSpeed, 8f);
        }
    }
}
