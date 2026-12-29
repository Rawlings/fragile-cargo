using System.Collections.Generic;
using FragileCargo.CargoSystem;
using FragileCargo.Core;
using FragileCargo.Core.Slapstick;
using FragileCargo.VehiclePhysics;
using FragileCargo.VehiclePhysics.Greybox;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FragileCargo.FieldBuilding.Tests
{
    /// <summary>
    /// Real PhysX (script-stepped) checks of the slapstick kit: the bounce tarp, the plank flinger, the winch drawbridge with the real car, the millstone trap, and the big jump over a viaduct gap with the real
    /// car + trailer on the real Blender collision meshes. Each is well under 60 s. Road runs along +z.
    /// </summary>
    public class SlapstickDeviceTests
    {
        private const float Dt = 0.02f;
        private const string Own = "Assets/_Project/Art/Own/Desert/";
        private SimulationMode _prev;
        private readonly List<Object> _made = new List<Object>();
        private RaycastVehicle _car, _trailer;
        private SlapstickConfig _cfg;

        [SetUp]
        public void SetUp()
        {
            _prev = Physics.simulationMode; Physics.simulationMode = SimulationMode.Script;
            _cfg = ScriptableObject.CreateInstance<SlapstickConfig>(); _made.Add(_cfg);
            SlapstickWorld.Authoritative = true; SlapstickWorld.FillRiders = null; SlapstickWorld.LaunchRider = null;
        }

        [TearDown]
        public void TearDown()
        {
            foreach (Object o in _made) if (o != null) Object.DestroyImmediate(o);
            _made.Clear();
            if (_trailer != null) Object.DestroyImmediate(_trailer.gameObject);
            if (_car != null) Object.DestroyImmediate(_car.gameObject);
            SlapstickWorld.FillRiders = null; SlapstickWorld.LaunchRider = null;
            Physics.simulationMode = _prev;
        }

        private GameObject Box(string n, Vector3 centre, Vector3 size, Quaternion? rot = null, float mass = 0f, bool kinematic = false, Transform parent = null)
        {
            var g = new GameObject(n); if (parent == null) _made.Add(g); else g.transform.SetParent(parent, false);
            g.transform.SetPositionAndRotation(centre, rot ?? Quaternion.identity);
            g.AddComponent<BoxCollider>().size = size;
            if (mass > 0f || kinematic) { var rb = g.AddComponent<Rigidbody>(); rb.mass = Mathf.Max(mass, 1f); rb.isKinematic = kinematic; }
            return g;
        }

        private void Ground() { Box("Ground", new Vector3(0f, -0.5f, 100f), new Vector3(200f, 1f, 600f)); Physics.SyncTransforms(); }

        private void Run(float seconds, System.Action<int> each = null)
        {
            int n = Mathf.RoundToInt(seconds / Dt);
            for (int i = 0; i < n; i++) { each?.Invoke(i); Physics.Simulate(Dt); }
        }

        private T Device<T>(string name, Vector3 pos, Quaternion rot) where T : SlapstickDevice
        {
            var g = new GameObject(name); _made.Add(g); g.transform.SetPositionAndRotation(pos, rot);
            var d = g.AddComponent<T>(); d.Cfg = _cfg; return d;
        }

        // ---------------------------------------------------------------- tarp
        [Test]
        public void TarpFlingsAFallingBodyAboveItsDropHeight()
        {
            Ground();
            Box("Canvas", new Vector3(0f, 0.2f, 0f), new Vector3(5f, 0.4f, 5f));
            var tarp = Device<BounceTarp>("Tarp", Vector3.zero, Quaternion.identity); tarp.Setup(new Vector3(2.4f, 0.35f, 2.4f), 0.4f, null);
            GameObject crate = Box("Prop", new Vector3(0f, 2.4f, 0f), new Vector3(0.8f, 0.8f, 0.8f), mass: 40f);
            Physics.SyncTransforms();
            float top = 0f;
            Run(3f, _ => { tarp.Step(Dt); top = Mathf.Max(top, crate.transform.position.y); });
            Assert.GreaterOrEqual(tarp.Launches, 1);
            TestContext.WriteLine("tarp: dropped from 2.4 m, apex {0:F2} m", top);
            Assert.Greater(top, 4.0f, "the tarp must throw it higher than it fell");
            Assert.Less(top, 12f);
        }

        [Test]
        public void TarpTumblesRidersThroughTheHook()
        {
            Ground();
            Box("Canvas", new Vector3(0f, 0.2f, 0f), new Vector3(5f, 0.4f, 5f));
            var tarp = Device<BounceTarp>("Tarp", Vector3.zero, Quaternion.identity); tarp.Setup(new Vector3(2.4f, 0.35f, 2.4f), 0.4f, null);
            var rider = new GameObject("Rider"); _made.Add(rider); rider.transform.position = new Vector3(1f, 0.45f, 0f);
            Vector3 got = Vector3.zero;
            SlapstickWorld.FillRiders = l => l.Add(rider.transform);
            SlapstickWorld.LaunchRider = (t, v) => { got = v; return true; };
            Physics.SyncTransforms(); tarp.Step(Dt);
            Assert.Greater(got.y, 5f);
        }

        // ---------------------------------------------------------------- plank flinger
        [Test]
        public void FlingerThrowsTheCradleLoadWhenSomethingHeavyLandsOnTheStompEnd()
        {
            Ground();
            Vector3 pivot = new Vector3(0f, 0.9f, 0f);
            Box("Fulcrum", new Vector3(0f, 0.45f, 0f), new Vector3(2.4f, 0.9f, 1.8f));
            GameObject board = Box("Board", pivot, new Vector3(1.5f, 0.28f, 9f), mass: 1f, kinematic: true);
            board.transform.rotation = Quaternion.Euler(9f, 0f, 0f);
            var f = Device<PlankFlinger>("Flinger", pivot, Quaternion.identity); f.Setup(board.transform, board.GetComponent<Rigidbody>(), 9f);
            GameObject payload = Box("Payload", pivot + new Vector3(0f, -0.15f, 3.05f), new Vector3(0.5f, 0.9f, 0.5f), mass: 75f);
            payload.GetComponent<Rigidbody>().constraints = RigidbodyConstraints.FreezeRotation;
            GameObject slam = Box("Slam", pivot + new Vector3(0f, 3.2f, -3.2f), new Vector3(0.9f, 0.9f, 0.9f), mass: 220f);
            Physics.SyncTransforms();
            Vector3 start = payload.transform.position; float apex = start.y; float reach = 0f; float firedAt = -1f; int step = 0;
            Run(5f, _ => { f.Step(Dt); step++; if (firedAt < 0f && f.Flings > 0) { firedAt = step * Dt; start = payload.transform.position; apex = start.y; } apex = Mathf.Max(apex, payload.transform.position.y); reach = Mathf.Max(reach, payload.transform.position.z - start.z); });
            TestContext.WriteLine("flinger: fired at {0:F2} s, payload now {1}", firedAt, payload.transform.position);
            TestContext.WriteLine("flinger: launch {0:F1} m/s, apex +{1:F1} m, reach {2:F1} m", f.LastLaunchSpeed, apex - start.y, reach);
            Assert.AreEqual(1, f.Flings, "one slam, one fling");
            Assert.Greater(apex - start.y, 3.5f, "must clear a ~3.5 m wall");
            Assert.Greater(reach, 6f, "and carry forward");
        }

        [Test]
        public void FlingerIgnoresALightBumpAndARiderWalkingOn()
        {
            Ground();
            Vector3 pivot = new Vector3(0f, 0.9f, 0f);
            Box("Fulcrum", new Vector3(0f, 0.45f, 0f), new Vector3(2.4f, 0.9f, 1.8f));
            GameObject board = Box("Board", pivot, new Vector3(1.5f, 0.28f, 9f), mass: 1f, kinematic: true); board.transform.rotation = Quaternion.Euler(9f, 0f, 0f);
            var f = Device<PlankFlinger>("Flinger", pivot, Quaternion.identity); f.Setup(board.transform, board.GetComponent<Rigidbody>(), 9f);
            Box("Payload", pivot + new Vector3(0f, -0.15f, 3.05f), new Vector3(0.5f, 0.9f, 0.5f), mass: 75f);
            Box("Light", pivot + new Vector3(0f, 2f, -3.2f), new Vector3(0.4f, 0.4f, 0.4f), mass: 12f);
            Physics.SyncTransforms();
            Run(3f, _ => f.Step(Dt));
            Assert.AreEqual(0, f.Flings);
        }

        // ---------------------------------------------------------------- rig helpers
        private void Rig(Vector3 at)
        {
            var carCfg = AssetDatabase.LoadAssetAtPath<VehicleConfig>("Assets/_Project/ScriptableObjects/Vehicles/VehicleConfig_Junker.asset");
            var trCfg = AssetDatabase.LoadAssetAtPath<VehicleConfig>("Assets/_Project/ScriptableObjects/Vehicles/VehicleConfig_Trailer.asset");
            var hitch = AssetDatabase.LoadAssetAtPath<HitchConfig>("Assets/_Project/ScriptableObjects/Cargo/HitchConfig.asset");
            Quaternion face = Quaternion.identity;
            _car = GreyboxVehicleBuilder.Build(carCfg, at, face); _car.AutoStep = false;
            Vector3 origin = _car.transform.TransformPoint(hitch.AnchorOnTow) - face * hitch.AnchorOnTrailer;
            _trailer = GreyboxVehicleBuilder.Build(trCfg, GreyboxVehicleBuilder.TrailerLayout, origin, face, name: "T"); _trailer.AutoStep = false;
            _trailer.Body.mass += 450f;
            Hitch.Attach(_car.Body, _trailer.Body, hitch);
            Physics.SyncTransforms();
        }

        /// <summary>Drive straight along +z at roughly <paramref name="speed"/> m/s, steering back to x = 0.</summary>
        private void Drive(float speed)
        {
            Vector3 p = _car.transform.position;
            float steer = Mathf.Clamp(-(p.x * 0.25f) - _car.transform.forward.x * 1.5f, -1f, 1f);
            float v = _car.Telemetry.ForwardSpeed;
            _car.SetInput(new VehicleInput { Throttle = Mathf.Clamp((speed - v) * 0.6f, -0.2f, 1f), Steer = steer }); _car.Step(Dt);
            _trailer.SetInput(default); _trailer.Step(Dt);
        }

        // ---------------------------------------------------------------- drawbridge
        private Drawbridge BuildBridgeWorld(out GameObject deck)
        {
            Ground();
            float topY = 2.4f;
            Box("PierNear", new Vector3(0f, topY / 2f, -3.5f), new Vector3(6.4f, topY, 7f));
            Box("PierFar", new Vector3(0f, topY / 2f, 13f), new Vector3(6.4f, topY, 7f));
            float run = 18f, ang = Mathf.Atan2(topY, run) * Mathf.Rad2Deg;
            Box("Approach", new Vector3(0f, topY / 2f - 0.15f, -7f - run / 2f), new Vector3(6.4f, 0.4f, Mathf.Sqrt(run * run + topY * topY)), Quaternion.Euler(-ang, 0f, 0f));
            var br = Device<Drawbridge>("Bridge", new Vector3(0f, topY - 0.35f, -0.25f), Quaternion.identity);
            deck = Box("Deck", br.transform.position + new Vector3(0f, 0.175f, 5f), new Vector3(4.6f, 0.35f, 10f), mass: 1f, kinematic: true);
            // deck collider lives on a hinge parent: the deck rotates about the bridge origin
            var hinge = new GameObject("Hinge"); _made.Add(hinge); hinge.transform.SetPositionAndRotation(br.transform.position, Quaternion.identity);
            deck.transform.SetParent(hinge.transform, true);
            var hrb = hinge.AddComponent<Rigidbody>(); hrb.isKinematic = true;
            deck.GetComponent<Rigidbody>().isKinematic = true;
            br.Setup(hinge.transform, hrb, null, br.transform);
            Physics.SyncTransforms();
            return br;
        }

        [Test]
        public void RaisedDeckBlocksThenCrankedDeckCarriesTheRig()
        {
            Drawbridge br = BuildBridgeWorld(out GameObject deck);
            Rig(new Vector3(0f, 1.1f, -40f));
            float maxZ = -100f;
            // phase 1: nobody cranks; the raised deck stands across the pier: the rig must not get past it
            for (int i = 0; i < 25 / Dt; i++) { br.Step(Dt); Drive(6f); Physics.Simulate(Dt); maxZ = Mathf.Max(maxZ, _car.transform.position.z); }
            Assert.Less(maxZ, 3f, "raised drawbridge is a wall");
            // phase 2: a rider cranks until the deck is flat
            float t = 0f;
            while (!br.Passable && t < 30f) { br.CrankInput = true; br.Step(Dt); Drive(0f); Physics.Simulate(Dt); t += Dt; }
            br.CrankInput = false;
            TestContext.WriteLine("drawbridge: cranked flat after {0:F1} s", t);
            Assert.IsTrue(br.Passable); Assert.Less(t, 16f, "a rider can lower it in well under 16 s");
            float crossed = float.NaN;
            for (int i = 0; i < 40 / Dt; i++)
            {
                br.Step(Dt); Drive(7f); Physics.Simulate(Dt);
                if (_car.transform.position.z > 22f) { crossed = i * Dt; break; }
            }

            TestContext.WriteLine("drawbridge: rig crossed in {0:F1} s", crossed);
            Assert.IsFalse(float.IsNaN(crossed), "the rig crosses the lowered deck");
            Assert.Greater(Vector3.Dot(_car.transform.up, Vector3.up), 0.7f);
            Assert.Less((_car.transform.position - _trailer.transform.position).magnitude, 9f, "still hitched");
        }

        [Test]
        public void UnattendedDeckHaulsItselfBackUpAndTheLockedPawlSlipsOnTime()
        {
            Drawbridge br = BuildBridgeWorld(out _);
            while (br.Phase != SlapstickRules.WinchPhase.Locked) { br.CrankInput = true; br.Step(Dt); }
            br.CrankInput = false;
            float held = 0f;
            while (br.Phase == SlapstickRules.WinchPhase.Locked && held < 40f) { br.Step(Dt); held += Dt; }
            TestContext.WriteLine("drawbridge: pawl held {0:F1} s", held);
            Assert.AreEqual(_cfg.WinchLockSeconds, held, 0.5f);
            for (int i = 0; i < 150; i++) br.Step(Dt);
            Assert.AreEqual(0f, br.Progress, 1e-3f);
            Assert.AreEqual(SlapstickRules.WinchPhase.Raised, br.Phase);
        }

        // ---------------------------------------------------------------- millstone
        [Test]
        public void SteppingOnThePlateReleasesAStoneThatRollsAcrossTheRoadThenResets()
        {
            Ground();
            // road along +z at x in [-4,4]; the chute sits to the east (x=14..) and slopes down toward -x
            Quaternion slope = Quaternion.Euler(0f, 0f, 11f);   // +x end up
            var trap = Device<MillstoneTrap>("Trap", new Vector3(0f, 0f, 0f), Quaternion.identity);
            Box("PlateBox", new Vector3(0f, 0.09f, 0f), new Vector3(3f, 0.18f, 3f));
            GameObject chute = Box("ChuteFloor", new Vector3(10f, 2f, 30f), new Vector3(16f, 0.4f, 4f), slope);
            GameObject stoneGo = new GameObject("Stone"); _made.Add(stoneGo);
            stoneGo.transform.position = new Vector3(16f, 2f + 16f * Mathf.Tan(11f * Mathf.Deg2Rad) / 2f + 1.6f, 30f);
            stoneGo.AddComponent<SphereCollider>().radius = _cfg.StoneRadius;
            var rb = stoneGo.AddComponent<Rigidbody>(); rb.angularDamping = 0.05f; rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            GameObject gate = Box("Gate", new Vector3(18.4f, 3f, 30f), new Vector3(0.4f, 3f, 4f), kinematic: true);
            var plate = new GameObject("PlateVis").transform; plate.SetParent(trap.transform, false);
            trap.Setup(rb, gate.transform, plate, new Vector3(1.5f, 0.5f, 1.5f), Vector3.up * 3.5f);
            Physics.SyncTransforms();
            Run(2f, _ => trap.Step(Dt));
            Assert.AreEqual(MillstoneTrap.State.Armed, trap.Phase, "nothing on the plate: nothing happens");
            Vector3 home = rb.position;
            Box("Rider", new Vector3(0f, 0.9f, 0f), new Vector3(0.5f, 1.4f, 0.5f), mass: 75f);
            Physics.SyncTransforms();
            float minX = float.MaxValue; bool rolled = false, rearmed = false;
            Run(45f, _ => { trap.Step(Dt); if (trap.Phase == MillstoneTrap.State.Rolling) { rolled = true; minX = Mathf.Min(minX, rb.position.x); } if (trap.Phase == MillstoneTrap.State.Rearm) rearmed = true; });
            TestContext.WriteLine("millstone: rolls={0} min x={1:F1} home x={2:F1}", trap.Rolls, minX, home.x);
            Assert.IsTrue(rolled, "plate pressed -> stone released");
            Assert.Less(minX, 6f, "it travels down the chute toward the road");
            Assert.IsTrue(rearmed, "after the run the trap enters its rearm phase and the stone is craned home");
        }

        // ---------------------------------------------------------------- big jump
        private static GameObject Model(string file, out Bounds b)
        {
            var proto = AssetDatabase.LoadAssetAtPath<GameObject>(Own + file);
            Assert.IsNotNull(proto, file);
            var go = (GameObject)Object.Instantiate(proto);
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>()) mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
            b = new Bounds(); bool first = true;
            foreach (var r in go.GetComponentsInChildren<Renderer>()) { if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds); }
            return go;
        }

        /// <summary>Instantiates a ramp-like model so it climbs along +z: tries yaw 0 and 180 and keeps the one whose high end is at +z.</summary>
        private GameObject Climbing(string file, float zEnd, float yBottom)
        {
            GameObject go = Model(file, out Bounds b); _made.Add(go);
            go.transform.rotation = Quaternion.identity; Physics.SyncTransforms();
            float lo = float.MaxValue, hi = float.MinValue;
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
                foreach (Vector3 v in mf.sharedMesh.vertices) { Vector3 w = mf.transform.TransformPoint(v); if (w.z < b.center.z - b.extents.z * 0.6f) lo = Mathf.Max(lo == float.MaxValue ? -1e9f : lo, w.y); if (w.z > b.center.z + b.extents.z * 0.6f) hi = Mathf.Max(hi == float.MinValue ? -1e9f : hi, w.y); }
            if (hi < lo) go.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            Physics.SyncTransforms();
            Bounds nb = new Bounds(); bool first = true;
            foreach (var r in go.GetComponentsInChildren<Renderer>()) { if (first) { nb = r.bounds; first = false; } else nb.Encapsulate(r.bounds); }
            go.transform.position += new Vector3(-nb.center.x, yBottom - nb.min.y, zEnd - nb.max.z);
            Physics.SyncTransforms();
            return go;
        }

        private float JumpRun(float speed, float gap, out bool landed)
        {
            Ground();
            GameObject kick = Climbing("Own_Desert_Slap_Kicker_01.fbx", -20f, -1f);          // lip at z = -20, buried skirt
            // landing platform: the pier, its near edge at z = -20 + gap
            GameObject pier = Climbing("Own_Desert_Slap_Pier_01.fbx", -20f + gap + 7.1f, 0f);
            pier.transform.rotation = Quaternion.identity; Physics.SyncTransforms();
            Bounds pb = new Bounds(); bool f = true; foreach (var r in pier.GetComponentsInChildren<Renderer>()) { if (f) { pb = r.bounds; f = false; } else pb.Encapsulate(r.bounds); }
            pier.transform.position += new Vector3(-pb.center.x, -1.6f - pb.min.y, (-20f + gap + pb.extents.z) - pb.center.z); Physics.SyncTransforms();
            GameObject ramp = Climbing("Own_Desert_Slap_Ramp_01.fbx", -50f, -1f);   // approach from the toe, cannot be too long: start the rig on the flat before the kicker
            ramp.SetActive(false);
            Rig(new Vector3(0f, 1.1f, -70f));
            float maxY = 0f; landed = false; float endZ = 0f, lipSpeed = -1f;
            for (int i = 0; i < 25 / Dt; i++)
            {
                Drive(speed); Physics.Simulate(Dt);
                Vector3 p = _car.transform.position; if (i % 100 == 0 && p.z < -15f && p.z > -35f) TestContext.WriteLine("  z={0:F1} y={1:F2} v={2:F1}", p.z, p.y, _car.Telemetry.ForwardSpeed); if (lipSpeed < 0f && p.z > -20f) lipSpeed = _car.Telemetry.ForwardSpeed; maxY = Mathf.Max(maxY, p.y); endZ = p.z;
                if (p.z > -20f + gap + 3f && p.y > 1.0f && Vector3.Dot(_car.transform.up, Vector3.up) > 0.7f) { landed = true; break; }
                if (p.y < -0.5f) break;
            }

            TestContext.WriteLine("jump: speed {0} gap {1}: landed={2} apex y={3:F1} end z={4:F1} lip speed {5:F1}", speed, gap, landed, maxY, endZ, lipSpeed);
            return maxY;
        }

        [Test]
        public void BigJumpIsClearedAtSpeedByCarAndTrailer()
        {
            JumpRun(14f, 6f, out bool landed);
            Assert.IsTrue(landed, "rig + trailer clears the 6 m viaduct gap at 15 m/s and lands on the far deck");
            Assert.Less((_car.transform.position - _trailer.transform.position).magnitude, 9f, "still hitched");
        }

        [Test]
        public void BigJumpFallsShortWhenTooSlowTheFunnyFailure()
        {
            JumpRun(4f, 6f, out bool landed);
            Assert.IsFalse(landed, "crawling at the lip drops the rig into the gap (it drives out sideways)");
        }

        // ---------------------------------------------------------------- BIGJUMP2: the box-collider deck ramp + pit (Core BigJumpGeometry), the real Junker + trailer
        /// <summary>Builds the replacement Big Jump from boxes only: tilted deck (toe z = DeckToeS, lip z = 0, rising to KickerLipTop), the far deck at FarDeckNearS, an optional girder across the gap, and the pit (a 4.4 m deep slot with a floor).</summary>
        private void BuildDeckJump(bool girder, out float lipTop)
        {
            const float pitDepth = 4.4f;
            lipTop = FragileCargo.Core.Level.BigJumpGeometry.KickerLipTop;
            float toe = FragileCargo.Core.Level.BigJumpGeometry.DeckToeS, run = FragileCargo.Core.Level.BigJumpGeometry.DeckLength, rise = lipTop;
            float ang = Mathf.Atan2(rise, run), len = Mathf.Sqrt(run * run + rise * rise), th = 0.5f;
            // ground in two halves: road before the pit edge, the pit floor, road after the far deck
            float pitNear = FragileCargo.Core.Level.BigJumpGeometry.PitNearS, farNear = FragileCargo.Core.Level.BigJumpGeometry.FarDeckNearS, farLen = FragileCargo.Core.Level.BigJumpGeometry.FarDeckLength;
            Box("RoadNear", new Vector3(0f, -0.5f, pitNear - 100f), new Vector3(200f, 1f, 200f));
            Box("PitFloor", new Vector3(0f, -pitDepth - 0.5f, 0.5f * (pitNear + farNear)), new Vector3(200f, 1f, farNear - pitNear));
            Box("RoadFar", new Vector3(0f, -0.5f + FragileCargo.Core.Level.BigJumpGeometry.FarDeckTop, farNear + farLen + 100f), new Vector3(200f, 1f, 200f));
            Box("FarDeck", new Vector3(0f, FragileCargo.Core.Level.BigJumpGeometry.FarDeckTop - 4.7f, farNear + farLen * 0.5f), new Vector3(6.4f, 9.4f, farLen));
            // abutment (the stone block under the toe) and the deck slab
            Box("Abutment", new Vector3(0f, -(pitDepth + 1f) * 0.5f, pitNear + (toe - pitNear) * 0.5f), new Vector3(6f, pitDepth + 1f, pitNear - toe));
            float cz = toe + run * 0.5f, cy = rise * 0.5f - th * 0.5f * Mathf.Cos(ang);
            Box("KickerDeckCollider", new Vector3(0f, cy, cz + th * 0.5f * Mathf.Sin(ang)), new Vector3(FragileCargo.Core.Level.BigJumpGeometry.DeckWidth, th, len), Quaternion.Euler(-ang * Mathf.Rad2Deg, 0f, 0f));
            if (girder)
            {
                float gl = FragileCargo.Core.Level.BigJumpGeometry.GirderLengthFor(lipTop), gs = FragileCargo.Core.Level.BigJumpGeometry.GirderSlopeFor(lipTop), gmid = FragileCargo.Core.Level.BigJumpGeometry.GirderMidS, gtop = FragileCargo.Core.Level.BigJumpGeometry.GirderMidTopFor(lipTop);
                Box("Girder", new Vector3(0f, gtop - 0.175f, gmid), new Vector3(4.6f, 0.35f, gl), Quaternion.Euler(Mathf.Atan(gs) * Mathf.Rad2Deg, 0f, 0f), kinematic: true);
                FragileCargo.Core.GhostScenery.Register(GameObject.Find("Girder").GetComponent<Rigidbody>());   // what ViaductPlank.Setup does: without it the bus's StandBoard colliders catch the kinematic girder edge (the seg 100 soft-lock)
            }
            Physics.SyncTransforms();
        }

        private float DriveDeck(float speed, float seconds, out float minSpeedAfterToe, out float endZ)
        {
            minSpeedAfterToe = 99f; endZ = 0f; float maxY = 0f;
            for (int i = 0; i < seconds / Dt; i++)
            {
                Drive(speed); Physics.Simulate(Dt);
                Vector3 p = _car.transform.position; endZ = p.z; maxY = Mathf.Max(maxY, p.y);
                if (p.z > -8f && p.z < 8f && i * Dt > 8f) minSpeedAfterToe = Mathf.Min(minSpeedAfterToe, _car.Telemetry.ForwardSpeed);
                if (p.z > 14f || p.y < -3f) break;
            }

            return maxY;
        }

        [Test]
        public void BigJumpDeckWithGirderCarriesTheRigAtWalkPace()
        {
            BuildDeckJump(true, out _);
            Rig(new Vector3(0f, 1.1f, -40f));
            DriveDeck(3.5f, 25f, out float minV, out float endZ);
            TestContext.WriteLine("deck+girder at 3.5 m/s: end z={0:F1}, car y={1:F2}, min speed on the span {2:F2}", endZ, _car.transform.position.y, minV);
            Assert.Greater(endZ, 12f, "the rig drives across deck, girder and far deck at walk pace without stalling");
            Assert.Less((_car.transform.position - _trailer.transform.position).magnitude, 9f, "still hitched");
        }

        [Test]
        public void BigJumpDeckIsJumpedAtSpeedAndLandsOnTheFarDeck()
        {
            BuildDeckJump(false, out _);
            Rig(new Vector3(0f, 1.1f, -60f));
            DriveDeck(12f, 25f, out _, out float endZ);
            TestContext.WriteLine("deck jump at 12 m/s: end z={0:F1}, y={1:F2}", endZ, _car.transform.position.y);
            Assert.Greater(endZ, 12f, "the rig clears the gap and lands on the far deck");
            Assert.Greater(_car.transform.position.y, 0.9f, "it is on the far deck, not in the pit");
        }
    }
}
