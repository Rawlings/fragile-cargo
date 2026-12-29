using FragileCargo.VehiclePhysics;
using FragileCargo.VehiclePhysics.Greybox;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FragileCargo.CargoSystem.Tests
{
    /// <summary>Keyboard-style abuse of the shipped bus + trailer on real PhysX: it must stay on its wheels.</summary>
    public class HandlingStressTests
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
            Vector3 origin = _car.transform.TransformPoint(hitch.AnchorOnTow) - hitch.AnchorOnTrailer;
            _trailer = GreyboxVehicleBuilder.Build(Load<VehicleConfig>("Vehicles/VehicleConfig_Trailer.asset"), GreyboxVehicleBuilder.TrailerLayout, origin, Quaternion.identity, name: "PushTrailer");
            _trailer.AutoStep = false;
            Hitch.Attach(_car.Body, _trailer.Body, hitch);
            Physics.SyncTransforms();
            Drive(3f, 0f, _ => 0f);
        }

        private float _carUp, _trailerUp, _maxRoll, _maxAir;

        private void Drive(float seconds, float throttle, System.Func<float, float> steer, bool handbrake = false)
        {
            for (int i = 0; i < Mathf.RoundToInt(seconds / Dt); i++)
            {
                _car.SetInput(VehicleInput.FromDriveAxis(throttle, steer(i * Dt), _car.Telemetry.ForwardSpeed, handbrake));
                _trailer.SetInput(default);
                _car.Step(Dt);
                _trailer.Step(Dt);
                Physics.Simulate(Dt);
                _carUp = Mathf.Min(_carUp, _car.transform.up.y);
                _trailerUp = Mathf.Min(_trailerUp, _trailer.transform.up.y);
                _maxAir = Mathf.Max(_maxAir, _car.Body.position.y);
            }
        }

        private void Report(string name)
        {
            TestContext.WriteLine($"[HANDLING] {name} carUp={_carUp:F2} trailerUp={_trailerUp:F2} height={_maxAir:F2} speed={_car.Body.linearVelocity.magnitude:F1}");
            Assert.Greater(_carUp, 0.8f, name + ": bus tipped");
            Assert.Greater(_trailerUp, 0.7f, name + ": trailer tipped");
        }

        private void Fresh()
        {
            BuildRig();
            _car.Body.position += Vector3.zero;
            for (int i = 0; i < 100; i++) { _car.Step(Dt); _trailer.Step(Dt); Physics.Simulate(Dt); }
            _carUp = _trailerUp = 1f;
            _maxAir = 0f;
        }

        [Test] public void FullLockSlalomAtTopSpeed() { Fresh(); Drive(8f, 1f, _ => 0f); Drive(10f, 1f, s => Mathf.Repeat(s, 2f) < 1f ? 1f : -1f); Report("slalom"); }

        [Test] public void HandbrakeFlickAtTopSpeed() { Fresh(); Drive(8f, 1f, _ => 0f); Drive(1.5f, 0f, _ => 1f, true); Drive(3f, 1f, _ => -1f); Report("handbrake"); }

        [Test]
        public void OneSideBumpsAtSpeed()
        {
            foreach (float height in new[] { 0.2f, 0.35f, 0.5f })
            {
                Fresh();
                Drive(6f, 1f, _ => 0f);
                var bump = new GameObject("Bump");
                var box = bump.AddComponent<BoxCollider>();
                box.size = new Vector3(1.6f, height * 2f, 0.8f);
                bump.transform.position = new Vector3(_car.Body.position.x + 1.1f, 0f, _car.Body.position.z + 14f);
                Physics.SyncTransforms();
                Drive(4f, 1f, _ => 0f);
                Object.DestroyImmediate(bump);
                Report("bump " + height);
            }
        }
    }
}
