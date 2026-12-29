using System.Collections.Generic;
using FragileCargo.Core.Build;
using FragileCargo.VehiclePhysics;
using FragileCargo.VehiclePhysics.Greybox;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FragileCargo.CargoSystem.Tests
{
    /// <summary>The build kit's Jump Ramp (real piece collider parts from BuildLayout) must carry the real bus + loaded trailer up onto a plateau as high as the ramp.</summary>
    public class RampClimbTests
    {
        private const float Dt = 0.02f;
        private SimulationMode _previousMode;
        private readonly List<GameObject> _made = new List<GameObject>();
        private RaycastVehicle _car, _trailer;

        [SetUp]
        public void SetUp()
        {
            _previousMode = Physics.simulationMode;
            Physics.simulationMode = SimulationMode.Script;
        }

        [TearDown]
        public void TearDown()
        {
            if (_trailer != null) Object.DestroyImmediate(_trailer.gameObject);
            if (_car != null) Object.DestroyImmediate(_car.gameObject);
            foreach (GameObject g in _made) if (g != null) Object.DestroyImmediate(g);
            _made.Clear();
            Physics.simulationMode = _previousMode;
        }

        [TestCase(1, true)]
        [TestCase(2, true)]
        [TestCase(1, false)]
        [TestCase(2, false)]
        public void BusClimbsTheJumpRamp(int variant, bool withTrailer)
        {
            var ground = new GameObject("G"); _made.Add(ground);
            ground.transform.position = new Vector3(0f, -0.5f, 0f);
            ground.AddComponent<BoxCollider>().size = new Vector3(4000f, 1f, 4000f);

            BuildConfig cfg = BuildConfig.CreateDefault();
            BuildPieceDef def = cfg.Get(BuildKind.Ramp);
            float length = BuildLayout.PieceLength(def, def.MaxSpan);
            float h = BuildLayout.Height(def, variant, length);
            float rampZ = 14f; // piece centre; low end at rampZ - length/2
            var parts = new List<BuildPart>();
            BuildLayout.Generate(def, length, variant, parts);
            var root = new GameObject("Ramp"); _made.Add(root);
            root.transform.position = new Vector3(0f, 0f, rampZ);
            foreach (BuildPart p in parts)
            {
                if (!p.Collide || p.Shape != BuildPart.ShapeKind.Box) continue;
                var go = new GameObject("c"); go.transform.SetParent(root.transform, false);
                go.transform.SetLocalPositionAndRotation(p.Center, p.Rotation);
                go.AddComponent<BoxCollider>().size = p.Size;
            }

            float plateauH = Mathf.Min(h, 2.4f);
            var plateau = new GameObject("P"); _made.Add(plateau);
            plateau.transform.position = new Vector3(0f, plateauH - 0.5f, rampZ + length * 0.5f + 20f);
            plateau.AddComponent<BoxCollider>().size = new Vector3(20f, 1f, 40f);
            // the ramp top meets the plateau only if equal height; otherwise the plateau starts at the ramp crest
            plateau.transform.position = new Vector3(0f, plateauH - 0.5f, rampZ + length * 0.5f + 20f - 0.2f);

            var carCfg = AssetDatabase.LoadAssetAtPath<VehicleConfig>("Assets/_Project/ScriptableObjects/Vehicles/VehicleConfig_Junker.asset");
            var trCfg = AssetDatabase.LoadAssetAtPath<VehicleConfig>("Assets/_Project/ScriptableObjects/Vehicles/VehicleConfig_Trailer.asset");
            var hitch = AssetDatabase.LoadAssetAtPath<HitchConfig>("Assets/_Project/ScriptableObjects/Cargo/HitchConfig.asset");
            _car = GreyboxVehicleBuilder.Build(carCfg, new Vector3(0f, 1.1f, 0f), Quaternion.identity);
            _car.AutoStep = false;
            if (withTrailer)
            {
                Vector3 origin = _car.transform.TransformPoint(hitch.AnchorOnTow) - hitch.AnchorOnTrailer;
                _trailer = GreyboxVehicleBuilder.Build(trCfg, GreyboxVehicleBuilder.TrailerLayout, origin, Quaternion.identity, name: "T");
                _trailer.AutoStep = false;
                _trailer.Body.mass += 450f;
                Hitch.Attach(_car.Body, _trailer.Body, hitch);
            }

            Physics.SyncTransforms();
            float topZ = rampZ + length * 0.5f, best = 0f, maxY = 0f;
            for (int i = 0; i < 25 / Dt; i++)
            {
                float v = _car.Telemetry.ForwardSpeed;
                _car.SetInput(new VehicleInput { Throttle = v < 4f ? 1f : 0.2f }); _car.Step(Dt);
                if (_trailer != null) { _trailer.SetInput(default); _trailer.Step(Dt); }
                Physics.Simulate(Dt);
                best = Mathf.Max(best, _car.transform.position.z);
                maxY = Mathf.Max(maxY, _car.transform.position.y);
                if (best > topZ + 3f) break;
            }

            TestContext.WriteLine("RAMP variant={0} trailer={1} h={2:F2} plateau={3:F2}: best z={4:F1} (crest {5:F1}) maxY={6:F2}", variant, withTrailer, h, plateauH, best, topZ, maxY);
            Assert.Greater(best, topZ + 2f, "bus must reach the top of the ramp");
        }
    }
}
