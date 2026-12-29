using FragileCargo.VehiclePhysics.Greybox;
using FragileCargo.VehiclePhysics.Soak;
using NUnit.Framework;
using UnityEngine;

namespace FragileCargo.VehiclePhysics.Tests
{
    /// <summary>
    /// Runs the real vehicle on the real PhysX scene, stepping manually (Physics.simulationMode = Script), so
    /// 100+ simulated seconds take well under a second of wall time and results are repeatable.
    /// </summary>
    public class VehicleSimulationTests
    {
        private const float Dt = 0.02f;

        private SimulationMode _previousMode;
        private VehicleConfig _config;
        private GameObject _ground;
        private RaycastVehicle _car;

        [SetUp]
        public void SetUp()
        {
            _previousMode = Physics.simulationMode;
            Physics.simulationMode = SimulationMode.Script;
            _config = ScriptableObject.CreateInstance<VehicleConfig>();

            _ground = new GameObject("TestGround");
            _ground.transform.position = new Vector3(0f, -0.5f, 0f);
            _ground.AddComponent<BoxCollider>().size = new Vector3(4000f, 1f, 4000f);
            Physics.SyncTransforms();

            _car = Spawn();
        }

        [TearDown]
        public void TearDown()
        {
            if (_car != null) Object.DestroyImmediate(_car.gameObject);
            Object.DestroyImmediate(_ground);
            Object.DestroyImmediate(_config);
            Physics.simulationMode = _previousMode;
        }

        private RaycastVehicle Spawn()
        {
            RaycastVehicle car = GreyboxVehicleBuilder.Build(_config, new Vector3(0f, 0.9f, 0f), Quaternion.identity);
            car.AutoStep = false;
            Physics.SyncTransforms();
            return car;
        }

        private void Run(float seconds, VehicleInput input)
        {
            int steps = Mathf.RoundToInt(seconds / Dt);
            for (int i = 0; i < steps; i++)
            {
                _car.SetInput(input);
                _car.Step(Dt);
                Physics.Simulate(Dt);
            }

            _car.Step(0.0001f); // refresh telemetry after the final physics step
        }

        [Test]
        public void ConfigAndRigAreValid()
        {
            Assert.AreEqual(4, _car.WheelCount);
            Assert.IsTrue(_config.Validate(_car.WheelCount, out string problem), problem);
        }

        [Test]
        public void SettlesOnAllFourWheelsAtTheExpectedRideHeight()
        {
            Run(4f, default);
            VehicleTelemetry t = _car.Telemetry;
            Assert.AreEqual(4, t.GroundedWheels);
            Assert.Less(t.Speed, 0.1f, "car should be at rest");
            Assert.Greater(t.UpDot, 0.99f);

            // GroundStick (RaycastVehicle, the per-contact downward force of GroundStick * m * g / n) adds to the spring load, so the
            // settled load is m * g * (1 + GroundStick): default 1500 kg, 36000 N/m, stick 0.35 -> compression 0.138 m, length 0.262 m.
            // (Before cef6b878 the front skid wedge sat below the real ground and propped the car up at 0.298 m by accident.)
            float expectedLength = _config.SuspensionRestLength - VehicleMath.StaticCompression(_config.Mass * (1f + _config.GroundStick), 4, _config.SpringStiffness);
            for (int i = 0; i < 4; i++)
            {
                Assert.AreEqual(expectedLength, _car.GetWheelState(i).SpringLength, 0.03f, "wheel " + i);
            }
        }

        [Test]
        public void FullThrottleAcceleratesStraightWithoutExceedingTopSpeed()
        {
            Run(6f, new VehicleInput { Throttle = 1f });
            VehicleTelemetry t = _car.Telemetry;
            Assert.Greater(t.ForwardSpeed, 8f, "should be moving briskly after 6 s");
            Assert.Less(Mathf.Abs(t.LateralSpeed), 0.5f, "should track straight");
            Assert.Less(Mathf.Abs(t.Position.x), 1.5f, "should not wander sideways");

            Run(30f, new VehicleInput { Throttle = 1f });
            Assert.LessOrEqual(_car.Telemetry.ForwardSpeed, _config.TopSpeed * 1.05f);
            Assert.Greater(_car.Telemetry.ForwardSpeed, _config.TopSpeed * 0.8f, "should approach top speed");
        }

        [Test]
        public void BrakingStopsTheCarAndItStaysStopped()
        {
            Run(5f, new VehicleInput { Throttle = 1f });
            Assert.Greater(_car.Telemetry.ForwardSpeed, 5f);

            Run(6f, new VehicleInput { Brake = 1f });
            Assert.Less(_car.Telemetry.Speed, 0.2f, "should have stopped within 6 s of braking");

            Run(1.5f, new VehicleInput { Brake = 1f });
            Assert.Less(Mathf.Abs(_car.Telemetry.ForwardSpeed), 0.2f, "no reverse creep or brake chatter");
        }

        [Test]
        public void ReverseWorksAndIsLimited()
        {
            Run(10f, new VehicleInput { Throttle = -1f });
            Assert.Less(_car.Telemetry.ForwardSpeed, -2f);
            Assert.GreaterOrEqual(_car.Telemetry.ForwardSpeed, -_config.ReverseTopSpeed * 1.1f);
        }

        [Test]
        public void SteeringTurnsTheCarWithoutFlippingIt()
        {
            Run(5f, new VehicleInput { Throttle = 0.5f });
            float yawBefore = _car.transform.eulerAngles.y;
            Run(3f, new VehicleInput { Throttle = 0.5f, Steer = 1f });
            float turned = Mathf.Abs(Mathf.DeltaAngle(yawBefore, _car.transform.eulerAngles.y));
            Assert.Greater(turned, 15f, "yaw change in 3 s of full lock");
            Assert.Greater(_car.Telemetry.UpDot, 0.9f, "body roll stays moderate");
            Assert.AreEqual(4, _car.Telemetry.GroundedWheels);
        }

        [Test]
        public void MaliciousInputCannotProduceNaN()
        {
            Run(2f, new VehicleInput { Throttle = float.NaN, Steer = float.PositiveInfinity, Brake = float.NegativeInfinity });
            Assert.IsTrue(_car.Telemetry.IsFinite);
        }

        [Test, Category("Critical")]
        public void ScriptedSoak_StaysWithinPhase0StabilityLimits()
        {
            SoakReport report = RunSoak(120f);
            TestContext.WriteLine("SOAK: " + report);
            Assert.IsEmpty(report.Evaluate(SoakThresholds.Default), report.ToString());
            Assert.Greater(report.Distance, 200f, "bot should actually have driven");
        }

        [Test]
        public void DrivingOffARamp_LandsOnItsWheelsWithoutBottomingOutOrFlipping()
        {
            var ramp = new GameObject("TestRamp");
            ramp.transform.SetPositionAndRotation(new Vector3(0f, 0f, 30f), Quaternion.Euler(-12f, 0f, 0f));
            ramp.AddComponent<BoxCollider>().size = new Vector3(6f, 0.5f, 10f);
            Physics.SyncTransforms();
            try
            {
                float airborne = 0f, minUp = 1f, maxSpeed = 0f;
                for (int i = 0; i < Mathf.RoundToInt(14f / Dt); i++)
                {
                    _car.SetInput(new VehicleInput { Throttle = 1f });
                    _car.Step(Dt);
                    Physics.Simulate(Dt);
                    VehicleTelemetry t = _car.Telemetry;
                    Assert.IsTrue(t.IsFinite, "non-finite state at step " + i);
                    if (t.GroundedWheels == 0) airborne += Dt;
                    minUp = Mathf.Min(minUp, t.UpDot);
                    maxSpeed = Mathf.Max(maxSpeed, t.Speed);
                }

                TestContext.WriteLine(string.Format("RAMP: airborne={0:F2}s minUp={1:F2} maxSpeed={2:F1}", airborne, minUp, maxSpeed));
                Assert.Greater(airborne, 0.2f, "the ramp should actually launch the car");
                Assert.Greater(minUp, 0.5f, "must not tumble");
                Assert.Less(maxSpeed, 40f);
                Assert.AreEqual(4, _car.Telemetry.GroundedWheels, "back on all four wheels");
            }
            finally
            {
                Object.DestroyImmediate(ramp);
            }
        }

        private SoakReport RunSoak(float seconds)
        {
            var driver = new ScriptedDriver();
            var report = new SoakReport();
            int steps = Mathf.RoundToInt(seconds / Dt);
            for (int i = 0; i < steps; i++)
            {
                _car.SetInput(driver.Sample(i * Dt, _car.Telemetry.ForwardSpeed));
                _car.Step(Dt);
                Physics.Simulate(Dt);
                report.Record(_car.Telemetry, Dt);
            }

            return report;
        }
    }
}
