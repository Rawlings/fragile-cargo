using System.Text;
using FragileCargo.Core.Level;
using FragileCargo.VehiclePhysics;
using FragileCargo.VehiclePhysics.Greybox;
using NUnit.Framework;
using UnityEngine;

namespace FragileCargo.CargoSystem.Tests
{
    /// <summary>
    /// Owner removed the pyramid railings: any terrace edge is a way down. The real rig (car + trailer + crate) is driven off the summit edge on a slice of the REAL pyramid surface
    /// (PyramidLayout.Height sampled every 0.5 m, riser + landing bank included) and cascades down several terraces. While it does, the host's fall watch is mirrored with the real
    /// rules (RecoveryRules.IsSafeSpot / HasFallen / DesertLevel.NearestTrack + PyramidRecoveryRules): no Fell / OffTrack recovery may fire, the crate stays on the trailer.
    /// </summary>
    public class PyramidCascadeTests
    {
        private const float Dt = 0.02f;

        private SimulationMode _prev;
        private GameObject _world;
        private VehicleConfig _carCfg, _trailerCfg;
        private HitchConfig _hitchCfg;
        private CrateConfig _crateCfg;
        private RaycastVehicle _car, _trailer;
        private Crate _crate;

        [SetUp]
        public void SetUp()
        {
            _prev = Physics.simulationMode;
            Physics.simulationMode = SimulationMode.Script;
            _carCfg = ScriptableObject.CreateInstance<VehicleConfig>();
            _trailerCfg = ScriptableObject.CreateInstance<VehicleConfig>();
            _trailerCfg.ApplyTrailerPreset();
            _hitchCfg = ScriptableObject.CreateInstance<HitchConfig>();
            _crateCfg = ScriptableObject.CreateInstance<CrateConfig>();
        }

        [TearDown]
        public void TearDown()
        {
            if (_crate != null) Object.DestroyImmediate(_crate.gameObject);
            if (_trailer != null) Object.DestroyImmediate(_trailer.gameObject);
            if (_car != null) Object.DestroyImmediate(_car.gameObject);
            if (_world != null) Object.DestroyImmediate(_world);
            Object.DestroyImmediate(_carCfg); Object.DestroyImmediate(_trailerCfg);
            Object.DestroyImmediate(_hitchCfg); Object.DestroyImmediate(_crateCfg);
            Physics.simulationMode = _prev;
        }

        // Slice of the real pyramid along +x from the centre at th ~ 0 (the exit side): column boxes whose tops follow PyramidLayout.Height.
        private void BuildSlice(float z)
        {
            _world = new GameObject("PyramidRealSlice");
            const float col = 0.5f, depth = 1500f;
            float x0 = PyramidLayout.Center.x - 20f, x1 = PyramidLayout.Center.x + PyramidLayout.OuterR + 40f;
            for (float x = x0; x < x1; x += col)
            {
                float h = PyramidLayout.Height(x + col * 0.5f, z);
                var g = new GameObject("c"); g.transform.SetParent(_world.transform, false);
                g.transform.position = new Vector3(x + col * 0.5f, h - 1f, z);
                g.AddComponent<BoxCollider>().size = new Vector3(col, 2f, depth);
            }

            Physics.SyncTransforms();
        }

        private void BuildRig(Vector3 at)
        {
            Quaternion face = Quaternion.Euler(0f, 90f, 0f); // forward = +x
            _car = GreyboxVehicleBuilder.Build(_carCfg, at, face);
            _car.AutoStep = false;
            Vector3 anchor = _car.transform.TransformPoint(_hitchCfg.AnchorOnTow);
            Vector3 trailerOrigin = anchor - face * _hitchCfg.AnchorOnTrailer;
            _trailer = GreyboxVehicleBuilder.Build(_trailerCfg, GreyboxVehicleBuilder.TrailerLayout, trailerOrigin, face, name: "GreyboxTrailer");
            _trailer.AutoStep = false;
            Hitch.Attach(_car.Body, _trailer.Body, _hitchCfg);
            var go = new GameObject("Crate");
            go.transform.position = trailerOrigin + Vector3.up * (GreyboxVehicleBuilder.TrailerLayout.ChassisSize.y * 0.5f + _crateCfg.Size.y * 0.5f + 0.01f) + face * new Vector3(0f, 0f, 0.2f);
            go.transform.rotation = face;
            go.AddComponent<Rigidbody>();
            go.AddComponent<BoxCollider>();
            _crate = go.AddComponent<Crate>();
            _crate.Configure(_crateCfg);
            Physics.SyncTransforms();
        }

        [TestCase(8f), TestCase(11f), TestCase(15f)]
        public void RigCascadesDownSeveralTerracesWithoutAFellRecovery(float speed) => Cascade(speed, requireCrate: false);

        /// <summary>The loose crate used to be thrown off the open tail after the second or third chained landing; the trailer now has an invisible crate cage (GreyboxVehicleBuilder.AddDeckRails).</summary>
        [TestCase(8f), TestCase(15f)]
        public void RigCascadeKeepsTheCrateOnTheTrailer(float speed) => Cascade(speed, requireCrate: true);

        private void Cascade(float speed, bool requireCrate)
        {
            float z = PyramidLayout.Center.y - 0.5f;
            BuildSlice(z);
            BuildRig(new Vector3(PyramidLayout.Center.x - 4f, PyramidLayout.SummitY + 1.1f, z));
            for (int i = 0; i < 75; i++) { _crate.StepLoad(Dt); _car.SetInput(default); _car.Step(Dt); _trailer.SetInput(default); _trailer.Step(Dt); Physics.Simulate(Dt); }

            var level = DesertLevel.Instance;
            var tuning = PyramidCrashTuning.Default;
            var gate = new PyramidLandingGate();
            float safeY = float.NaN; int safeIndex = -1; float watch = 0f;
            float safeYOld = float.NaN;               // the pre-fix baseline (IsSafeSpot only), to show what the descent rule saves us from
            float maxCrateDist = 0f; bool fell = false, offTrack = false, oldWouldFall = false, hitchBroke = false, crateLost = false;
            bool air = false; float airStartY = 0f, maxVy = 0f; int landings = 0; float worstLoss = 0f, totalLoss = 0f; float minY = 1e9f;
            var log = new StringBuilder();
            int steps = Mathf.RoundToInt(40f / Dt);
            for (int i = 0; i < steps; i++)
            {
                float t = i * Dt;
                float throttle = _car.Telemetry.ForwardSpeed < speed ? 1f : 0.1f;
                _crate.StepLoad(Dt); _car.SetInput(new VehicleInput { Throttle = throttle }); _car.Step(Dt); _trailer.SetInput(default); _trailer.Step(Dt);
                Physics.Simulate(Dt);
                Vector3 p = _car.Body.position;
                VehicleTelemetry tel = _car.Telemetry;
                minY = Mathf.Min(minY, p.y);

                // landing tracker (host rule PyramidLandingGate; drop height = distance fallen since the wheels left the surface)
                bool grounded = tel.GroundedWheels >= 2;
                if (!grounded && !air) { air = true; airStartY = p.y; maxVy = 0f; }
                if (air) maxVy = Mathf.Max(maxVy, -_car.Body.linearVelocity.y);
                if (air && grounded)
                {
                    air = false;
                    float loss = gate.Land(t, airStartY - p.y, maxVy, Mathf.Abs(Vector3.Dot(_car.Body.linearVelocity, _car.transform.right)), tuning);
                    if (loss > 0f) { landings++; totalLoss += loss; worstLoss = Mathf.Max(worstLoss, loss); log.AppendLine(string.Format("  t={0:F1} landing drop={1:F1} vy={2:F1} loss={3:F1}%", t, airStartY - p.y, maxVy, loss)); }
                }

                // host fall watch, mirrored (NetworkedVehicle.ServerWatch)
                if (_safeIndexValid(safeIndex)) safeY = PyramidRecoveryRules.SafeY(p, safeY);
                watch += Dt;
                if (watch >= 0.25f)
                {
                    watch = 0f;
                    if (RecoveryRules.IsSafeSpot(level, p, tel.UpDot, tel.GroundedWheels, out int idx)) { safeIndex = idx; safeY = p.y; safeYOld = p.y; }
                    if (RecoveryRules.HasFallen(p, -15f, safeIndex >= 0 ? safeY : float.NaN, level.HeightAt(p.x, p.z))) fell = true;
                    if (!float.IsNaN(safeYOld) && p.y < safeYOld - RecoveryTuning.FallBelowSafe) oldWouldFall = true;
                    if (!level.InWaterZone(p) && !PyramidRecoveryRules.InDescent(p) && !level.NearestTrack(new Vector2(p.x, p.z), p.y, RecoveryTuning.OffTrackMetres, out _, out _)) offTrack = true;
                }

                Vector3 a = _car.transform.TransformPoint(_hitchCfg.AnchorOnTow), b = _trailer.transform.TransformPoint(_hitchCfg.AnchorOnTrailer);
                if (Vector3.Distance(a, b) > 2.5f) hitchBroke = true;
                float cd = Vector3.Distance(_crate.transform.position, _trailer.transform.position);
                maxCrateDist = Mathf.Max(maxCrateDist, cd);
                if (cd > 3.2f && !crateLost) { crateLost = true; log.AppendLine(string.Format("  CRATE OFF t={0:F2} dist={1:F1} rigY={2:F1} crateY={3:F1} trailerUp={4:F2} crateLocal={5}", t, cd, p.y, _crate.transform.position.y, Vector3.Dot(_trailer.transform.up, Vector3.up), _trailer.transform.InverseTransformPoint(_crate.transform.position).ToString("F1"))); }
                if (p.x > PyramidLayout.Center.x + PyramidLayout.OuterR || Mathf.Abs(p.z - z) > 60f) break;   // reached the ground / drifted off the slice (a real terrace is a ring: it cannot be left sideways)   // reached the ground beyond the footprint
            }

            Vector3 end = _car.Body.position;
            float finalCrateDist = Vector3.Distance(_crate.transform.position, _trailer.transform.position);
            float terraces = (PyramidLayout.SummitY - minY) / PyramidLayout.TierH;
            System.IO.File.AppendAllText("Logs/cascade.txt", string.Format("speed {0}: descended {1:F1} m landings={2} crateLost={3} crateMax={4:F1} crateEnd={5:F1}\n{6}\n", speed, PyramidLayout.SummitY - minY, landings, crateLost, maxCrateDist, finalCrateDist, log));
            TestContext.WriteLine(string.Format("speed {0}: descended {1:F1} m ({2:F1} tiers) landings={3} worst={4:F1}% total={5:F1}% fell={6} offTrack={7} oldRuleWouldFall={8} hitchBroke={9} crateLost={10} crateMax={13:F1} crateEnd={14:F1} end={11}\n{12}",
                speed, PyramidLayout.SummitY - minY, terraces, landings, worstLoss, totalLoss, fell, offTrack, oldWouldFall, hitchBroke, crateLost, end, log, maxCrateDist, finalCrateDist));
            Assert.GreaterOrEqual(PyramidLayout.SummitY - minY, 3f * PyramidLayout.TierH, "the rig must cascade at least three terraces");
            Assert.IsFalse(fell, "a fall inside the pyramid footprint must never be a Fell recovery");
            Assert.IsFalse(offTrack, "nor an OffTrack recovery");
            Assert.IsFalse(hitchBroke, "hitch holds");
            if (requireCrate)
            {
                Assert.IsFalse(crateLost, "crate stays on the trailer (never more than 12 m from it, even bouncing)");
                Assert.Less(finalCrateDist, 4f, "crate ends up on the trailer");
            }
            Assert.LessOrEqual(worstLoss, 15.01f, "loss per landing <= 15 %");
        }

        private static bool _safeIndexValid(int i) => i >= 0;
    }
}
