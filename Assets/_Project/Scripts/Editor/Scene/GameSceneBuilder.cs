using System.IO;
using FishNet.Component.Spawning;
using FragileCargo.Core.Level;
using FishNet.Managing;
using FishNet.Managing.Timing;
using FishNet.Object;
using FragileCargo.CargoSystem;
using FragileCargo.FieldBuilding;
using FragileCargo.Game;
using FragileCargo.Networking;
using FragileCargo.VehiclePhysics;
using FragileCargo.VehiclePhysics.Greybox;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// Generates the Phase 0 networking spike: networked car prefab (registered with FishNet) and the test-track scene
    /// with a NetworkManager, plus a headless player build for loopback host/client testing.
    /// Menu: Fragile Cargo/Phase 0/Build Net Spike.  Headless: -executeMethod FragileCargo.EditorTools.GameSceneBuilder.Run (scene) or .BuildPlayer.
    /// </summary>
    public static class GameSceneBuilder
    {
        private const string PrefabPath = "Assets/_Project/Prefabs/Vehicles/NetworkedGreyboxCar.prefab";
        private const string TrailerPrefabPath = "Assets/_Project/Prefabs/Vehicles/NetworkedGreyboxTrailer.prefab";
        private const string LogPrefabPath = "Assets/_Project/Prefabs/Cargo/NetworkedLog.prefab";
        private const string PropPrefabPath = "Assets/_Project/Prefabs/Cargo/NetworkedProp.prefab";
        private const string BoulderPrefabPath = "Assets/_Project/Prefabs/Cargo/NetworkedBoulder.prefab";
        private const string CratePrefabPath = "Assets/_Project/Prefabs/Cargo/NetworkedCrate.prefab";
        private const string PlankPrefabPath = "Assets/_Project/Prefabs/Cargo/NetworkedPlank.prefab";
        private const string BargePrefabPath = "Assets/_Project/Prefabs/Cargo/NetworkedBarge.prefab";
        private const string SupportPrefabPath = "Assets/_Project/Prefabs/Vehicles/NetworkedSupport.prefab";
        private static string ScenePath => _desert ? "Assets/_Project/Scenes/Game_Desert.unity" : "Assets/_Project/Scenes/Game_Amazon.unity";
        /// <summary>The level being built: every shared builder (gameplay, loot, map, spawn pose, delivery) reads this contract, never AmazonLayout/DesertLayout directly.</summary>
        private static FragileCargo.Core.Level.ILevel Level => _desert ? (FragileCargo.Core.Level.ILevel)FragileCargo.Core.Level.DesertLevel.Instance : FragileCargo.Core.Level.AmazonLevel.Instance;
        private static bool _desert; // true while RunDesert builds the level-2 scene (same rig, desert terrain and layout)

        /// <summary>Builds Game_Desert.unity: the same networked rig as the Amazon scene on the desert terrain (first playable, no props/loot/packages/barge). Headless: <c>-executeMethod FragileCargo.EditorTools.GameSceneBuilder.RunDesert</c>.</summary>
        public static void RunDesert()
        {
            _desert = true;
            try { Run(); }
            finally { _desert = false; }
        }
        private const string PlayerPath = "Builds/GameAmazon/FragileCargoNet.app";

        [MenuItem("Fragile Cargo/Phase 0/Build Net Spike")]
        public static void Run()
        {
            SandboxSceneBuilder.EnsureDirectories();
            VehicleConfig config = SandboxSceneBuilder.LoadOrCreateConfig();
            SandboxSceneBuilder.GreyboxMaterials m = SandboxSceneBuilder.EnsureMaterials();
            Material body = m.Body, wheel = m.Wheel, ground = m.Ground, obstacle = m.Obstacle;

            Directory.CreateDirectory("Assets/_Project/Prefabs/Cargo");
            Directory.CreateDirectory("Assets/_Project/ScriptableObjects/Cargo");
            HitchConfig hitch = LoadOrCreate<HitchConfig>("Assets/_Project/ScriptableObjects/Cargo/HitchConfig.asset", null);
            CrateConfig crate = LoadOrCreate<CrateConfig>("Assets/_Project/ScriptableObjects/Cargo/CrateConfig.asset", null);
            VehicleConfig trailerConfig = LoadOrCreate<VehicleConfig>("Assets/_Project/ScriptableObjects/Vehicles/VehicleConfig_Trailer.asset", t =>
            {
                t.Mass = 810f;
                t.WheelRadius = 0.42f;
                t.MaxDriveForce = 0f;
                t.BrakeForce = 0f;
                t.HandbrakeForce = 0f;
                t.DragCoefficient = 0.2f;
            });
            NetworkObject trailerPrefab = BuildTrailerPrefab(trailerConfig, hitch, body, wheel).GetComponent<NetworkObject>();
            NetworkObject cratePrefab = BuildCratePrefab(crate, obstacle).GetComponent<NetworkObject>();
            NetworkObject propPrefab = BuildPropPrefab(obstacle).GetComponent<NetworkObject>();
            NetworkObject boulderPrefab = _desert ? BuildBoulderPrefab().GetComponent<NetworkObject>() : null; // canyon rockfall boulders (host-spawned, predicted like props)
            // A bridge for one car: wide enough that both wheel tracks stay on it.
            PlankConfig plankConfig = LoadOrCreate<PlankConfig>("Assets/_Project/ScriptableObjects/Cargo/PlankConfig.asset", pc =>
            {
                pc.Width = 3.2f;
                pc.Thickness = 0.15f;
                pc.Length = 6.0f;       // PROVE2: spans up to 5.2 m (desert chasm 4.6 m, ledge 5.15 m); the Junker bridges anything under ~4.5 m on its wheels
                pc.LoadLimit = 20000f;  // a whole rig (about 17 kN) can stand on it
            });
            // Deck top = water level + 0.5 m when empty, so a water level of -0.45 puts a loaded deck within ~10 cm of the dock (y = 0).
            BargeConfig bargeConfig = LoadOrCreate<BargeConfig>("Assets/_Project/ScriptableObjects/Cargo/BargeConfig.asset", bc =>
            {
                bc.WaterLevel = -0.45f;
                bc.Flow = new Vector3(0f, 0f, -1.5f); // downstream = away from the dock (south)
            });
            NetworkObject bargePrefab = BuildBargePrefab(bargeConfig, obstacle).GetComponent<NetworkObject>();
            NetworkObject plankPrefab = BuildPlankPrefab(plankConfig, obstacle).GetComponent<NetworkObject>();
            RespawnConfig respawn = LoadOrCreate<RespawnConfig>("Assets/_Project/ScriptableObjects/Cargo/RespawnConfig.asset", null);
            GameObject prefab = BuildPrefab(config, body, wheel, trailerPrefab, cratePrefab, plankPrefab, plankConfig, respawn);
            RefreshFishNetPrefabs();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SandboxSceneBuilder.BuildLight();
            Transform amazon = new GameObject("Amazon").transform; // root for everything the Amazon level builders create
            if (!_desert) SandboxSceneBuilder.BuildTrack(ground, obstacle);

            if (!_desert) BuildHarbor(ground);
            GameObject spikeRamp = GameObject.Find("Track/Ramp"); // the Phase 0 spike's 14 m ramp sits at z=60, facing the old direction: a cliff for the new route
            if (spikeRamp != null) Object.DestroyImmediate(spikeRamp);
            // BuildRoute(...) retired: AmazonSettlements re-fits the hazards onto the real track.
            // Owner 2026-12-12: harbour clutter (barrels, crates, buoys, row boats, cones, parked trucks, cargo piles) removed; keep only the barge, quay and delivery pad.
            // BuildDockDressing(); BuildKenneyDressing(bargeConfig.WaterLevel);
            // BuildLandscape() retired: AmazonVegetation replaces the old scatter.
            if (_desert)
            {
                DesertTerrain.Build(amazon);
                DesertPyramid.Build(amazon);
                DesertPyramidDress.Build(amazon);
                // Owner 2026-12-15: NO railings on the pyramid, drive off the edge anywhere. (DesertPyramidBreakables.Build(amazon, DesertPyramidDress.NearProp) intentionally not called.)
                DesertScatter.Build(amazon);
                DesertRegionABuild.Build(amazon);   // lane REGION-A: arch, hoodoos, wreck, cinder rocks
                DesertOasis.Build(amazon);
                DesertCamps.Build(amazon);
                DesertChallenges.Build(amazon);
                DesertCanyon.Build(amazon);         // canyon kit + three team challenges (chasm jump, rockfall squeeze, crumbling ledge bridge); appends LooseBoulderPoints
                DesertWadiBuild.Build(amazon);      // lane WADI: blue stream, palm groves, ford / pond / broken-bridge crossings
                DesertSlapstick.Build(amazon);      // multiplayer slapstick kit: tarps, crank gap, plank flinger, millstone dare, big jump
                DesertPyramidBeats.Build(amazon);   // pyramid team beats (drums, drifts, barrels, squeezes); appends to LooseLogPoints/LooseBarrelPoints and the look shots
                DesertExtendBuild.Build(amazon);   // EXTEND lane: Sunken City + Salt Pan set pieces
                DesertRegionBBuild.Build(amazon);   // lane REGION-B: viaduct, rail cutting portal, petrified forest, hoodoos, sinkhole water (Control 10..14)
                DesertRegionCBuild.Build(amazon);   // lane REGION-C: finale landscape dressing (crater, salt pan, gorge, oasis amphitheatre)
                DesertRegionDBuild.Build(amazon);   // lane BADLANDS: yardangs, escarpment foot, dry riverbed dressing (Control 6..8)
                DesertBiomeBuild.Build(amazon);     // lane BIOMES: transition set pieces (rock fin cut, collapsed-arch gate, dust bank, rim crest)
                DesertRegionEBuild.Build(amazon);   // lane DUNESEA: Singing Dunes dressing (hero rock island, dead grove, dry-lake debris, entry-wall boulders)
                DesertRouteDressing.Build(amazon);  // DRESSING: clustered rocks, scrub, bone / kit sites and tyre tracks on the first 3 km after the pyramid
                DesertCamels.Build(amazon);         // lane CAMELS: roaming dromedary herds (visual only, stateless wander), kneeling camels at camps
                DesertRevealDress.Build(amazon);    // lane REVEAL4: slot-canyon wall cladding + canyon-vista rim/floor dressing
                DesertNatural.Apply(amazon);        // lane NATURAL2: age ruins, sand banks/caps, palm variety (visual only)
                DesertRevealDress.Wind(amazon);     // lane REVEAL4: vertex-shader wind on palm fronds, reeds, scrub, grass (before Combine)
                DesertSummitClear.Apply(amazon);    // owner 2026-12-18: nothing decorative or loose on the start plateau (zone: Core SummitClear)
                DesertScatter.Combine(amazon);      // BUILD2: merge collider-free scatter into per-cell chunk meshes (scene size / object count)
                DesertLods.Apply(amazon);           // Blender LOD1..3 on every individually placed own model (Unity LODGroup, CrossFade); scatter batches got theirs in Combine
            }
            else
            {
                BuildWater(SandboxSceneBuilder.Mat("Greybox_Water", new Color(0.12f, 0.35f, 0.6f)), bargeConfig.WaterLevel);

                AmazonTerrain.Build(amazon);
                AmazonWaterBridges.Build(amazon);
                AmazonSettlements.Build(amazon);
                AmazonRiverRide.Build(amazon);
                AmazonVegetation.Build(amazon);
                AmazonGroundPass.Apply();
                PropSnap.Apply(amazon);
                AmazonLods.Apply(amazon);   // Blender LOD1..3 (CrossFade) on individually placed heavy own props; FC_NO_AMAZON_LOD=1 skips
            }

            LevelLoot.Build(amazon, Level); // building materials, mounts and package-camp caches, same builder and rules for every level

            // Spawn point.
            // Four spawn points side by side so simultaneous players never overlap.
            var spawns = new Transform[4];
            float[] xs = { 0f, 8f, -8f, 16f };
            for (int i = 0; i < spawns.Length; i++)
            {
                spawns[i] = new GameObject("SpawnPoint" + i).transform;
                Vector3 sp = StartPoint(xs[i], 0f);
                spawns[i].position = new Vector3(sp.x, sp.y + 0.9f, sp.z);
                spawns[i].rotation = StartRotation(); // facing along the first stretch of the track
            }

            // Three loose props on the road ahead of the spawn points (criterion 5 counts them).
            var propRoot = new GameObject("LooseProps");
            var propPoints = new Transform[3];
            float[] px = { -9f, 9f, -9f }; // beside the road, not in it
            for (int i = 0; i < propPoints.Length; i++)
            {
                propPoints[i] = new GameObject("PropPoint" + i).transform;
                propPoints[i].SetParent(propRoot.transform, false);
                Vector3 pp = StartPoint(px[i] * 1.3f, 30f + i * 6f);
                if (_desert)
                {   // owner 2026-12-18: loose props never spawn on the start plateau; they lie beside the first stretch of road outside it
                    int ti = Mathf.Min(FragileCargo.Core.Level.SummitClear.FirstTrackIndexOutside(Level) + 6 + i * 3, Level.Track.Length - 2);
                    Vector2 tp = Level.Track[ti], td = (Level.Track[ti + 1] - Level.Track[ti]).normalized;
                    pp = new Vector3(tp.x + td.y * px[i], 0f, tp.y - td.x * px[i]); pp.y = Level.HeightAt(pp.x, pp.z);
                }
                propPoints[i].position = new Vector3(pp.x, pp.y + 0.5f, pp.z);
            }

            // Plank anchors: one pair across each spawn lane just ahead of the spawn points (raised 0.15 m so a flat-ground plank sits flush
            // with them). There is no real gap in the net spike yet; the pairs exist so placement, load reporting and break replication
            // can be exercised over the network. The plank-over-a-gap physics is covered by the EditMode PlankBridgeTests.
            var anchorRoot = new GameObject("PlankAnchors");
            foreach (float laneX in xs)
            {
                foreach (float ahead in new[] { 14f, 11f })
                {
                    var anchor = new GameObject("PlankAnchor");
                    anchor.transform.SetParent(anchorRoot.transform, false);
                    Vector3 ap = StartPoint(laneX, ahead);
                    anchor.transform.position = new Vector3(ap.x, ap.y + plankConfig.Thickness, ap.z);
                    anchor.AddComponent<PlankAnchorPoint>().LoadScale = FragileCargo.Core.Level.DesertChallengeKit.SoundPlankScale; // the rig (car + 1.4x trailer + crate) weighs ~25-29 kN, the 20 kN PlankConfig limit was authored for 17 kN
                }
            }

            // Delivery zone on the landing dock at the end of the river ride (RiverRide).
            var zoneGo = new GameObject("DeliveryZone");
            zoneGo.transform.position = Level.DeliveryZone;
            var zone = zoneGo.AddComponent<DeliveryZone>();
            zone.Size = new Vector3(Level.DeliveryPadSize, 4f, Level.DeliveryPadSize);

            // Camera.
            var cameraGo = new GameObject("Main Camera") { tag = "MainCamera" };
            cameraGo.AddComponent<Camera>().clearFlags = CameraClearFlags.Skybox;
            cameraGo.AddComponent<AudioListener>();
            var chase = cameraGo.AddComponent<ChaseCamera>();
            cameraGo.transform.position = new Vector3(0f, 4f, -30f);
            if (_desert)
            {
                // The Amazon pose (0,4,-30) is ~28 m INSIDE a desert dune (terrain there is ~32 m up): the title backdrop saw the terrain from underneath
                // (blue floor, an orange "slab" hanging in the sky). Sit behind the first spawn, above the ground, looking along the start heading.
                Quaternion heading = StartRotation();
                Vector3 look = spawns[0].position + Vector3.up * 1.5f;
                Vector3 pos = spawns[0].position - heading * Vector3.forward * 14f + Vector3.up * 5f;
                cameraGo.transform.position = pos;
                cameraGo.transform.rotation = Quaternion.LookRotation(look - pos, Vector3.up);
            }
            VisualSetup.Desert = _desert;
            VisualSetup.RetuneMaterials();
            VisualSetup.ApplyToScene(cameraGo.GetComponent<Camera>());
            VisualSetup.Desert = false;
            if (!_desert) AmazonVegetation.Atmosphere(cameraGo.GetComponent<Camera>());

            // Network root.
            var nmGo = new GameObject("NetworkManager");
            nmGo.AddComponent<SteamTransportSwitch>(); // no-op unless launched with -steam (runs before the NetworkManager)
            var nm = nmGo.AddComponent<NetworkManager>();
            var time = nmGo.AddComponent<TimeManager>();
            var timeSo = new SerializedObject(time);
            timeSo.FindProperty("_tickRate").intValue = 50;
            timeSo.FindProperty("_physicsMode").enumValueIndex = (int)PhysicsMode.TimeManager;
            timeSo.ApplyModifiedPropertiesWithoutUndo();

            var dpo = AssetDatabase.LoadAssetAtPath<FishNet.Managing.Object.DefaultPrefabObjects>("Assets/DefaultPrefabObjects.asset");
            SandboxSceneBuilder.SetRef(nm, "_spawnablePrefabs", dpo);

            if (!_desert) { var sn0 = Object.FindFirstObjectByType<FragileCargo.Networking.SlapstickNet>(FindObjectsInactive.Include); if (sn0 != null) SandboxSceneBuilder.SetRef(sn0, "_networkManager", nm); }
            if (_desert) { var pn = Object.FindFirstObjectByType<FragileCargo.Networking.ParapetNet>(FindObjectsInactive.Include); if (pn != null) SandboxSceneBuilder.SetRef(pn, "_networkManager", nm); var sn = Object.FindFirstObjectByType<FragileCargo.Networking.SlapstickNet>(FindObjectsInactive.Include); if (sn != null) SandboxSceneBuilder.SetRef(sn, "_networkManager", nm); }
            var conditions = nmGo.AddComponent<NetworkConditionSimulator>();
            SandboxSceneBuilder.SetRef(conditions, "_networkManager", nm);
            var session = nmGo.AddComponent<NetSession>();
            SandboxSceneBuilder.SetRef(session, "_networkManager", nm);
            SandboxSceneBuilder.SetRef(session, "_conditions", conditions);

            var spawner = nmGo.AddComponent<RoleSpawner>();
            spawner.SetPrefabs(prefab.GetComponent<NetworkObject>(), BuildSupportPrefab().GetComponent<NetworkObject>());
            spawner.Spawns = spawns;
            LevelPlayer.Build(nmGo.transform);
            LevelBuildKit.Build(nmGo.transform);
            LevelRagdoll.Build(nmGo.transform);
            LevelMapBake.Build(Level); // on-foot human player prefab + animator, registered for client spawning
            EditorUtility.SetDirty(spawner);

            var propSpawner = propRoot.AddComponent<PropSpawner>();
            SandboxSceneBuilder.SetRef(propSpawner, "_networkManager", nm);
            SandboxSceneBuilder.SetRef(propSpawner, "_propPrefab", propPrefab);
            var propSo = new SerializedObject(propSpawner);
            SerializedProperty pointsProp = propSo.FindProperty("_points");
            pointsProp.arraySize = propPoints.Length;
            for (int i = 0; i < propPoints.Length; i++) pointsProp.GetArrayElementAtIndex(i).objectReferenceValue = propPoints[i];
            propSo.ApplyModifiedPropertiesWithoutUndo();

            // Loose rigid logs for the Log Hop challenges (server-spawned at the points AmazonSettlements recorded).
            if (AmazonSettlements.LooseLogPoints.Count > 0)
            {
                NetworkObject logPrefab = BuildLogPrefab(SandboxSceneBuilder.Mat("Loose_Log", new Color(0.32f, 0.2f, 0.11f))).GetComponent<NetworkObject>();
                var logRoot = new GameObject("LooseLogs");
                var logSpawner = logRoot.AddComponent<PropSpawner>();
                SandboxSceneBuilder.SetRef(logSpawner, "_networkManager", nm);
                SandboxSceneBuilder.SetRef(logSpawner, "_propPrefab", logPrefab);
                var logSo = new SerializedObject(logSpawner);
                SerializedProperty logPts = logSo.FindProperty("_points");
                logPts.arraySize = AmazonSettlements.LooseLogPoints.Count;
                for (int i = 0; i < logPts.arraySize; i++) logPts.GetArrayElementAtIndex(i).objectReferenceValue = AmazonSettlements.LooseLogPoints[i];
                logSo.ApplyModifiedPropertiesWithoutUndo();
            }

            // Thin ford logs (desert wadi): 0.36 m, so the Junker's wheels cross a laid corduroy.
            if (_desert && DesertWadiBuild.FordLogPoints.Count > 0)
            {
                GameObject thinGo = BuildLogPrefab(SandboxSceneBuilder.Mat("Loose_Log", new Color(0.32f, 0.2f, 0.11f)), true);
                Debug.Log("MAINCHECK thinGo=" + (thinGo != null) + " no=" + (thinGo != null && thinGo.GetComponent<NetworkObject>() != null));
                NetworkObject thinPrefab = thinGo.GetComponent<NetworkObject>();
                var thinRoot = new GameObject("FordLogs");
                var thinSpawner = thinRoot.AddComponent<PropSpawner>();
                SandboxSceneBuilder.SetRef(thinSpawner, "_networkManager", nm);
                SandboxSceneBuilder.SetRef(thinSpawner, "_propPrefab", thinPrefab);
                var thinSo = new SerializedObject(thinSpawner);
                SerializedProperty thinPts = thinSo.FindProperty("_points");
                thinPts.arraySize = DesertWadiBuild.FordLogPoints.Count;
                for (int i = 0; i < thinPts.arraySize; i++) thinPts.GetArrayElementAtIndex(i).objectReferenceValue = DesertWadiBuild.FordLogPoints[i];
                thinSo.ApplyModifiedPropertiesWithoutUndo();
            }

            // Loose rigid barrels for the Barrel Slalom (server-spawned at the points AmazonSettlements recorded; same prop prefab as the scatter props).
            if (AmazonSettlements.LooseBarrelPoints.Count > 0)
            {
                var barrelRoot = new GameObject("LooseBarrels");
                var barrelSpawner = barrelRoot.AddComponent<PropSpawner>();
                SandboxSceneBuilder.SetRef(barrelSpawner, "_networkManager", nm);
                SandboxSceneBuilder.SetRef(barrelSpawner, "_propPrefab", propPrefab);
                var barrelSo = new SerializedObject(barrelSpawner);
                SerializedProperty barrelPts = barrelSo.FindProperty("_points");
                barrelPts.arraySize = AmazonSettlements.LooseBarrelPoints.Count;
                for (int i = 0; i < barrelPts.arraySize; i++) barrelPts.GetArrayElementAtIndex(i).objectReferenceValue = AmazonSettlements.LooseBarrelPoints[i];
                barrelSo.ApplyModifiedPropertiesWithoutUndo();
            }

            // Loose canyon boulders (rockfall squeeze): server-spawned heavy predicted props at the points DesertCanyon recorded.
            if (_desert && DesertCanyon.LooseBoulderPoints.Count > 0)
            {
                var boulderRoot = new GameObject("LooseBoulders");
                var boulderSpawner = boulderRoot.AddComponent<PropSpawner>();
                SandboxSceneBuilder.SetRef(boulderSpawner, "_networkManager", nm);
                SandboxSceneBuilder.SetRef(boulderSpawner, "_propPrefab", boulderPrefab);
                var boulderSo = new SerializedObject(boulderSpawner);
                SerializedProperty boulderPts = boulderSo.FindProperty("_points");
                boulderPts.arraySize = DesertCanyon.LooseBoulderPoints.Count;
                for (int i = 0; i < boulderPts.arraySize; i++) boulderPts.GetArrayElementAtIndex(i).objectReferenceValue = DesertCanyon.LooseBoulderPoints[i];
                boulderSo.ApplyModifiedPropertiesWithoutUndo();
            }

            BoardingRoute route;
            if (!_desert) // the barge and its boarding route are Amazon-only (the river ride); everything after is shared
            {
                // The barge, spawned by the server at its mooring (just off the dock edge at z = -52), and the route the auto-boarding bot follows.
                var bargeSpawnGo = new GameObject("BargeSpawn");
                var bargePoint = new GameObject("BargePoint").transform;
                bargePoint.SetParent(bargeSpawnGo.transform, false);
                bargePoint.position = new Vector3(FragileCargo.Core.Level.RiverRide.RaftMoorX, bargeConfig.WaterLevel - bargeConfig.RestDraft + bargeConfig.Size.y * 0.5f, FragileCargo.Core.Level.RiverRide.RaftMoorZ); // D-raft-2: off the bank, against the dock jetty
                var bargeSpawner = bargeSpawnGo.AddComponent<PropSpawner>();
                SandboxSceneBuilder.SetRef(bargeSpawner, "_networkManager", nm);
                SandboxSceneBuilder.SetRef(bargeSpawner, "_propPrefab", bargePrefab);
                var bargeSo = new SerializedObject(bargeSpawner);
                bargeSo.FindProperty("_points").arraySize = 1;
                bargeSo.FindProperty("_points").GetArrayElementAtIndex(0).objectReferenceValue = bargePoint;
                bargeSo.ApplyModifiedPropertiesWithoutUndo();

                route = new GameObject("BoardingRoute").AddComponent<BoardingRoute>();
                float deckZ = bargePoint.position.z;
                var wpl = new System.Collections.Generic.List<Vector3>
                {
                    new Vector3(0f, 0f, 150f),                                                                         // washboard, then line up for the chicane
                    new Vector3(1.75f, 0f, 140f), new Vector3(-1.75f, 0f, 118f), new Vector3(1.75f, 0f, 96f), new Vector3(-1.75f, 0f, 74f), // weave through the gaps
                    new Vector3(0f, 0f, 58f), new Vector3(0f, 0f, 30f),                                                // hump, then the straight to the harbour
                    new Vector3(0f, 0f, HarborDockZ + 4f),                                                             // line up for the raft jetty
                };
                // D-raft-3: the raft is the one crossing: onto the jetty, aboard (hold), then off onto the pier once docked
                wpl.Add(new Vector3(0f, 0f, HarborDockZ - 12f));
                wpl.Add(new Vector3(0f, 0f, FragileCargo.Core.Level.RiverRide.RaftMoorZ - 3f));
                wpl.Add(new Vector3(FragileCargo.Core.Level.RiverRide.DockX, 0f, FragileCargo.Core.Level.RiverRide.DockPoint.z - 6f));
                wpl.Add(new Vector3(FragileCargo.Core.Level.RiverRide.DockX, 0f, FragileCargo.Core.Level.RiverRide.PierNoseZ - 3f));
                wpl.Add(FragileCargo.Core.Level.AmazonLayout.DeliveryZone);
                var waypointPositions = wpl.ToArray();
                route.HoldSeconds = new float[waypointPositions.Length];
                route.CruiseSpeed = 9f;
                route.Waypoints = new Transform[waypointPositions.Length];
                for (int i = 0; i < waypointPositions.Length; i++)
                {
                    var wp = new GameObject("Waypoint" + i).transform;
                    wp.SetParent(route.transform, false);
                    wp.position = waypointPositions[i];
                    route.Waypoints[i] = wp;
                }

                EditorUtility.SetDirty(route);
            }
            else route = LevelGameplay.BuildTrackRoute(Level); // desert: the bot drives the track and holds at each camp (scripted drives, smoke runs)

            // ONE gameplay wiring for every level: PickupManager + physical packages at the camps, CheckpointTracker, PackageHud, bot route.
            LevelGameplay.Build(amazon, Level, route, zone);

            var director = new GameObject("RunDirector").AddComponent<RunDirector>();
            SandboxSceneBuilder.SetRef(director, "_networkManager", nm);
            SandboxSceneBuilder.SetRef(director, "_zone", zone);

            var smoke = nmGo.AddComponent<NetSmokeRun>();
            SandboxSceneBuilder.SetRef(smoke, "_session", session);

            var hud = nmGo.AddComponent<NetSessionHud>();
            SandboxSceneBuilder.SetRef(hud, "_session", session);
            SandboxSceneBuilder.SetRef(hud, "_conditions", conditions);
            nmGo.AddComponent<CargoHudBinder>();
            nmGo.AddComponent<PlankInput>();
            nmGo.AddComponent<RestartInput>();
            nmGo.AddComponent<ScreenshotRecorder>();
            nmGo.AddComponent<RunHudBinder>();
            nmGo.AddComponent<FragileCargo.UI.ResultsScreen>();
            nmGo.AddComponent<FragileCargo.UI.IntegrityBar>();
            cameraGo.AddComponent<SfxPlayer>(); // crate thump, delivery chime, loss tone (synthesised)
            cameraGo.AddComponent<EngineAudio>(); // the local car's engine note, synthesised at runtime
            var binder = nmGo.AddComponent<NetCameraBinder>();
            SandboxSceneBuilder.SetRef(binder, "_camera", chase);

            ColliderFill.Apply(); // art is visual-only: add cheap colliders to every solid prop the builders left bare
            RenderTrim.Apply(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene("Assets/_Project/Scenes/Sandbox_Vehicle.unity", true),
                new EditorBuildSettingsScene("Assets/_Project/Scenes/Game_Amazon.unity", File.Exists("Assets/_Project/Scenes/Game_Amazon.unity")),
                new EditorBuildSettingsScene("Assets/_Project/Scenes/Game_Desert.unity", File.Exists("Assets/_Project/Scenes/Game_Desert.unity")),
            };
            AssetDatabase.SaveAssets();
            Debug.Log("[FragileCargo] Phase 0 net spike built: " + ScenePath);
        }

        private static T LoadOrCreate<T>(string path, System.Action<T> init) where T : ScriptableObject
        {
            var existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (existing != null) return existing;
            var created = ScriptableObject.CreateInstance<T>();
            init?.Invoke(created);
            AssetDatabase.CreateAsset(created, path);
            return created;
        }

        private static void MakePredicted(GameObject go)
        {
            var nob = go.GetComponent<NetworkObject>() ?? go.AddComponent<NetworkObject>();
            var so = new SerializedObject(nob);
            so.FindProperty("_enablePrediction").boolValue = true;
            so.FindProperty("_predictionType").enumValueIndex = 1; // Rigidbody
            so.FindProperty("_graphicalObject").objectReferenceValue = go.transform.Find("Graphics");
            // A recovery moves the rig tens of metres: the visual must jump with it, not swing across the screen (it looked like the bus flipping around).
            so.FindProperty("_enableTeleport").boolValue = true;
            so.FindProperty("_teleportThreshold").floatValue = 4f; // per tick the bus moves 0.3 m flat out
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Copies wheel radius and ride height from the vehicle config/layout into the art component, so retuning the config moves the art with the physics.</summary>
        private static void FeedArt(Component art, VehicleConfig config, GreyboxLayout layout)
        {
            var so = new SerializedObject(art);
            so.FindProperty("_physicsWheelRadius").floatValue = config.WheelRadius;
            so.FindProperty("_groundY").floatValue = layout.MountHeight - config.SuspensionRestLength - config.WheelRadius;
            SerializedProperty track = so.FindProperty("_trackHalfWidth");
            if (track != null) track.floatValue = layout.TrackHalfWidth;
            SerializedProperty axle = so.FindProperty("_axleOffset");
            if (axle != null) axle.floatValue = layout.AxleOffset;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static GameObject BuildTrailerPrefab(VehicleConfig config, HitchConfig hitch, Material body, Material wheel)
        {
            RaycastVehicle trailer = GreyboxVehicleBuilder.Build(config, GreyboxVehicleBuilder.TrailerLayout, Vector3.zero, Quaternion.identity,
                body, wheel, "NetworkedGreyboxTrailer", separateGraphicsRoot: true);
            GameObject go = trailer.gameObject;
            trailer.AutoStep = false;
            trailer.InterpolateBody = false;
            var cargoModels = go.transform.Find("Graphics").gameObject.AddComponent<FragileCargo.Game.Art.OwnCargoModels>(); // Blender trailer + fragile crate + package (Art/Own/Vehicles, Art/Own/Cargo); added before the art so Awake registers first
            cargoModels.Assign(AssetDatabase.LoadAssetAtPath<GameObject>(FragileCargo.Game.Art.OwnCargoModels.TrailerPath), AssetDatabase.LoadAssetAtPath<GameObject>(FragileCargo.Game.Art.OwnCargoModels.CratePath), AssetDatabase.LoadAssetAtPath<GameObject>(FragileCargo.Game.Art.OwnCargoModels.PackagePath));
            var trailerArt = go.transform.Find("Graphics").gameObject.AddComponent<FragileCargo.Game.Art.TrailerBodyArt>(); // deck, rails, mudguards, drawbar, real wheels
            go.transform.Find("Graphics").gameObject.AddComponent<FragileCargo.Game.Art.TrailerCargoArt>(); // the strapped fragile crate on the deck (visual only)
            FeedArt(trailerArt, config, GreyboxVehicleBuilder.TrailerLayout);
            var nt = go.AddComponent<NetworkedTrailer>();
            SandboxSceneBuilder.SetRef(nt, "_hitch", hitch);
            MakePredicted(go);
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, TrailerPrefabPath);
            Object.DestroyImmediate(go);
            return prefab;
        }

        /// <summary>A heavy loose log: capsule along local Z, predicted like a prop. Primitive visuals only (no vendor GUIDs).</summary>
        private static GameObject BuildLogPrefab(Material material, bool thin = false)
        {
            float radius = thin ? FragileCargo.Core.Level.DesertChallengeKit.FordLogRadius : 0.42f, length = 6.4f;
            var go = new GameObject(thin ? "NetworkedLogThin" : "NetworkedLog");
            var rb = go.AddComponent<Rigidbody>();
            rb.mass = thin ? FragileCargo.Core.Level.DesertChallengeKit.FordLogMass : 320f;
            rb.angularDamping = 0.6f;
            var cap = go.AddComponent<CapsuleCollider>();
            cap.direction = 2; cap.radius = radius; cap.height = length;
            var graphics = new GameObject("Graphics").transform;
            graphics.SetParent(go.transform, false);
            float rs = radius / 0.42f;   // Own_Prop_Log_Physics is the 0.84 m log; the thin ford log is the same model slimmed in x/y
            if (!PlaceOwnGraphic(graphics, "Own_Prop_Log_Physics", new Vector3(rs, rs, length / 6.4f)))
                go.AddComponent<FragileCargo.Game.Art.PropArt>().Configure(FragileCargo.Game.Art.PropArt.PropKind.Log, new Vector3(radius * 2f, radius * 2f, length)); // fallback: code-built bark + ring ends
            go.AddComponent<NetworkedProp>();
            MakePredicted(go);
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, thin ? LogPrefabPath.Replace("NetworkedLog.prefab", "NetworkedLogThin.prefab") : LogPrefabPath);
            Object.DestroyImmediate(go);
            return prefab;
        }

        /// <summary>Puts the Blender model (Tools/blender/props_hazards.py) under a physics prop's Graphics child, scaled; visual only (colliders stripped by VendorProps). False when the model is missing (the caller falls back to PropArt).</summary>
        private static bool PlaceOwnGraphic(Transform graphics, string model, Vector3 scale) => PlaceOwnGraphic(graphics, VendorProps.Spawn(model), scale);

        private static bool PlaceOwnGraphic(Transform graphics, GameObject own, Vector3 scale)
        {
            if (own == null) return false;
            own.name = "Mesh";
            own.transform.SetParent(graphics, false);
            own.transform.localPosition = Vector3.zero; own.transform.localRotation = Quaternion.identity; own.transform.localScale = scale;
            return true;
        }

        private static GameObject BuildBoulderPrefab()
        {
            // A box collider (rounded boulder art) on purpose: a sphere would creep downhill on the road grade at spawn; low friction so a push over the slot bench still slides down the chute.
            const string matPath = "Assets/_Project/ScriptableObjects/Physics/PhysicsMat_Boulder.asset";
            var pm = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(matPath);
            if (pm == null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(matPath));
                pm = new PhysicsMaterial("Boulder") { dynamicFriction = 0.3f, staticFriction = 0.5f, bounciness = 0.05f, frictionCombine = PhysicsMaterialCombine.Minimum };
                AssetDatabase.CreateAsset(pm, matPath);
            }

            var go = new GameObject("NetworkedBoulder");
            var rb = go.AddComponent<Rigidbody>();
            rb.mass = 700f;   // PROVE2: 3 rows of 700 kg: a 7 m/s ram stalls, riders still clear the middle
            rb.angularDamping = 0.6f;
            var box = go.AddComponent<BoxCollider>(); box.size = new Vector3(1.4f, 1.4f, 1.4f); box.sharedMaterial = pm;
            var graphics = new GameObject("Graphics").transform;
            graphics.SetParent(go.transform, false);
            if (!PlaceOwnGraphic(graphics, "Own_Canyon_Boulder_Phys", Vector3.one))
                go.AddComponent<FragileCargo.Game.Art.PropArt>().Configure(FragileCargo.Game.Art.PropArt.PropKind.Boulder, new Vector3(1.75f, 1.75f, 1.75f));   // fallback
            go.AddComponent<NetworkedProp>();
            MakePredicted(go);
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, BoulderPrefabPath);
            Object.DestroyImmediate(go);
            return prefab;
        }

        private static GameObject BuildPropPrefab(Material material)
        {
            var go = new GameObject("NetworkedProp");
            var rb = go.AddComponent<Rigidbody>();
            rb.mass = 25f;
            go.AddComponent<BoxCollider>().size = new Vector3(0.6f, 0.6f, 0.6f);
            var graphics = new GameObject("Graphics").transform;
            graphics.SetParent(go.transform, false);
            if (PlaceOwnGraphic(graphics, "Own_Prop_Barrel_Phys", Vector3.one)) go.AddComponent<FragileCargo.Game.Art.PropPaintVariant>();   // per-instance paint colour (the model's paint material is white)
            else
                go.AddComponent<FragileCargo.Game.Art.PropArt>().Configure(FragileCargo.Game.Art.PropArt.PropKind.Barrel, new Vector3(0.56f, 0.6f, 0.56f)); // fallback lathe drum (collider stays the 0.6 m box)
            go.AddComponent<NetworkedProp>();
            MakePredicted(go);
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, PropPrefabPath);
            Object.DestroyImmediate(go);
            return prefab;
        }

        private static GameObject BuildCratePrefab(CrateConfig config, Material material)
        {
            var go = new GameObject("NetworkedCrate");
            go.AddComponent<Rigidbody>();
            // The cargo ledger (no collider, no art): the trailer starts empty and only loaded packages are cargo.
            var graphics = new GameObject("Graphics").transform;
            graphics.SetParent(go.transform, false);
            go.AddComponent<Crate>();
            var nc = go.AddComponent<NetworkedCrate>();
            SandboxSceneBuilder.SetRef(nc, "_config", config);
            MakePredicted(go);
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, CratePrefabPath);
            Object.DestroyImmediate(go);
            return prefab;
        }


        /// <summary>Unit direction (x,z) of the first stretch of the track, away from Base Camp.</summary>
        private static Vector3 StartForward()
        {
            Vector2 d = (Level.Track[12] - Level.Track[0]).normalized;
            return new Vector3(d.x, 0f, d.y);
        }

        private static Quaternion StartRotation() => Quaternion.LookRotation(StartForward(), Vector3.up);

        /// <summary>A point in Base Camp's frame: <paramref name="right"/> m to the right of the track direction, <paramref name="ahead"/> m ahead. y = terrain height there.</summary>
        private static Vector3 StartPoint(float right, float ahead)
        {
            Vector3 f = StartForward(), r = Vector3.Cross(Vector3.up, f);
            Vector3 p = Level.BaseCamp + r * right + f * ahead;
            p.y = Level.HeightAt(p.x, p.z);
            return p;
        }

        /// <summary>
        /// Greybox hazard route between the start and the harbour (plain boxes with colliders, no art): a washboard, a weaving chicane of concrete
        /// blocks and a hump to jump. Rough on purpose: it exists to find out whether driving the crate is tense, dress it after a human has driven it.
        /// </summary>
        private static void BuildRoute(Material ground, Material block)
        {
            var root = new GameObject("Route").transform;
            for (int i = 0; i < 12; i++) // washboard: low bars across the whole road
            {
                float z = 200f - i * 2.5f;
                Slab(root, "Washboard" + i, new Vector3(-6f, 0f, z - 0.25f), new Vector3(6f, 0.08f, z + 0.25f), ground);
            }

            float[] chicaneZ = { 140f, 118f, 96f, 74f }; // blocks alternate sides, so the driver has to weave
            for (int i = 0; i < chicaneZ.Length; i++)
            {
                bool left = i % 2 == 0;
                Slab(root, "Chicane" + i, new Vector3(left ? -6f : 2.5f, 0f, chicaneZ[i] - 1f), new Vector3(left ? -2.5f : 6f, 1.2f, chicaneZ[i] + 1f), block);
            }

            Wedge(root, "HumpUp", new Vector3(0f, 0.28f, 48f), new Vector3(12f, 0.4f, 7f), -6f, ground);
            Wedge(root, "HumpDown", new Vector3(0f, 0.28f, 41f), new Vector3(12f, 0.4f, 7f), 6f, ground);
        }

        /// <summary>A box tilted about X by <paramref name="pitchDegrees"/> (positive: the +z end rises when seen in play; verified by the car stopping at the old sign).</summary>
        private static void Wedge(Transform parent, string name, Vector3 centre, Vector3 size, float pitchDegrees, Material material)
        {
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = name;
            cube.transform.SetParent(parent, false);
            cube.transform.position = centre;
            cube.transform.rotation = Quaternion.Euler(pitchDegrees, 0f, 0f);
            cube.transform.localScale = size;
            if (material != null) cube.GetComponent<Renderer>().sharedMaterial = material;
        }

        /// <summary>North edge of the harbor basin (the dock's lip), world z.</summary>
        private const float HarborDockZ = -52f;

        /// <summary>Open water (m) between the docked barge and the far dock: the plank has to span it.</summary>
        private const float BridgeGap = 3f;

        /// <summary>Cuts a 20 x 40 m basin out of the greybox ground, with a floor 3 m down. Water is only a level (no mesh yet).</summary>
        private static void BuildHarbor(Material ground)
        {
            GameObject old = GameObject.Find("Track/Ground");
            Transform track = old != null ? old.transform.parent : null;
            if (old != null) Object.DestroyImmediate(old);

            const float half = 300f, basinHalfX = 10f, basinLength = 40f;
            float south = HarborDockZ - basinLength;
            Slab(track, "GroundNorth", new Vector3(-half, -1f, HarborDockZ), new Vector3(half, 0f, half), ground);
            Slab(track, "GroundSouth", new Vector3(-half, -1f, -half), new Vector3(half, 0f, south), ground);
            Slab(track, "GroundWest", new Vector3(-half, -1f, south), new Vector3(-basinHalfX, 0f, HarborDockZ), ground);
            Slab(track, "GroundEast", new Vector3(basinHalfX, -1f, south), new Vector3(half, 0f, HarborDockZ), ground);
            // Bumper in the water: the drifting barge's south end stops against it, leaving a 3 m gap to the far dock for a plank.
            foreach (string slab in new[] { "GroundNorth", "GroundSouth", "GroundWest", "GroundEast" })
            {
                Transform t = track != null ? track.Find(slab) : null;
                if (t != null) t.gameObject.AddComponent<FragileCargo.Game.Art.GroundDetail>(); // procedural grass, built at runtime
            }

            Slab(track, "BasinFloor", new Vector3(-basinHalfX, -4f, south), new Vector3(basinHalfX, -3f, HarborDockZ), ground);
        }

        /// <summary>Barrels, crates, sacks and ladders along the quays so the harbor reads as a harbor. Visual only; skipped without the vendor pack.</summary>
        /// <summary>Harbour dressing from the Kenney CC0 kits: container stacks, small boats and buoys by the basin, cones along the road, parked vehicles.</summary>
        private static void BuildKenneyDressing(float waterLevel)
        {
            if (!KenneyProps.Available) return;
            var root = new GameObject("KenneyDressing").transform;
            const string W = "Watercraft", C = "Cars";
            float far = HarborDockZ - 40f;

            // Container stacks well clear of the quay props (|x| >= 19), long side along Z, some stacked two high.
            var stacks = new (string name, float x, float z, float yaw, bool second)[]
            {
                ("cargo-container-a", 19.5f, -58f, 90f, true), ("cargo-container-b", 19.5f, -65f, 90f, false), ("cargo-container-c", 20.2f, -72f, 88f, true),
                ("cargo-container-b", -19.5f, -60f, 90f, false), ("cargo-container-a", -19.8f, -67f, 92f, true), ("cargo-container-c", -19.5f, -80f, 90f, false),
                ("cargo-container-a", 19.8f, -84f, 90f, false), ("cargo-container-b", -20f, -90f, 88f, true),
            };
            // Containers float in the widened river and break the jungle-river vibe: disabled (2026-12-12 map pass).
            foreach (var st in System.Array.Empty<(string name, float x, float z, float yaw, bool second)>())
            {
                GameObject bottom = KenneyProps.Place(W, st.name, root, new Vector3(st.x, 0f, st.z), st.yaw, 6.2f);
                if (bottom != null && st.second) KenneyProps.Place(W, st.name == "cargo-container-a" ? "cargo-container-c" : "cargo-container-a", root, new Vector3(st.x, KenneyProps.Height(bottom), st.z), st.yaw + 2f, 6.2f);
            }

            KenneyProps.Place(W, "cargo-pile-a", root, new Vector3(16.5f, 0f, -92f), 15f, 3.2f);
            KenneyProps.Place(W, "cargo-pile-b", root, new Vector3(-16.5f, 0f, -52f), -20f, 3.2f);

            // Moored small boats and buoys on the water at the basin edges (the barge keeps the middle).
            KenneyProps.Place(W, "boat-row-small", root, new Vector3(-7.9f, waterLevel - 0.15f, -63f), 90f, 4.4f);
            KenneyProps.Place(W, "boat-fishing-small", root, new Vector3(7.8f, waterLevel - 0.15f, -77f), 90f, 5.6f);
            KenneyProps.Place(W, "boat-tow-a", root, new Vector3(-7.7f, waterLevel - 0.15f, -85f), 90f, 5.4f);
            for (float z = -56f; z > far + 2f; z -= 9f)
            {
                KenneyProps.Place(W, z > -70f ? "buoy" : "buoy-flag", root, new Vector3(9.3f, waterLevel - 0.15f, z), 0f, 0.9f);
                KenneyProps.Place(W, z > -70f ? "buoy-flag" : "buoy", root, new Vector3(-9.3f, waterLevel - 0.15f, z - 4.5f), 0f, 0.9f);
            }

            // Cones marking the road edges on the approach, and a couple of parked vehicles beside the start.
            for (float z = -12f; z > HarborDockZ + 4f; z -= 8f)
            {
                KenneyProps.Place(C, "cone", root, new Vector3(6.6f, 0f, z), 0f, 0.6f);
                KenneyProps.Place(C, "cone", root, new Vector3(-6.6f, 0f, z - 4f), 0f, 0.6f);
            }

            KenneyProps.Place(C, "delivery", root, new Vector3(10.5f, 0f, -14f), -25f, 4.6f);
            KenneyProps.Place(C, "truck-flat", root, new Vector3(-11f, 0f, -34f), 15f, 6f);
        }

        private static void BuildDockDressing()
        {
            if (!VendorProps.Available) return;
            var root = new GameObject("QuayDressing").transform;
            float far = HarborDockZ - 40f;
            // (prop, x, z, yaw, lift for stacking). Kept clear of the road corridor (|x| < 10) and of the lane/spawn area.
            var placements = new (string name, float x, float z, float yaw, float y)[]
            {
                ("SM_Gen_Prop_Barrel_Metal_01", 11.6f, -57f, 0f, 0f), ("SM_Gen_Prop_Barrel_Metal_02", 12.8f, -58.2f, 40f, 0f), ("SM_Gen_Prop_Barrel_Wood_01", 11.8f, -59.4f, 10f, 0f),
                ("SM_Gen_Prop_Crate_01", -11.8f, -61f, 12f, 0f), ("SM_Gen_Prop_Crate_02", -11.6f, -62.4f, -8f, 0f), ("SM_Gen_Prop_Crate_03", -11.7f, -61.6f, 30f, 0.95f),
                ("SM_Gen_Prop_Sack_Stack_01", 12.2f, -68f, 20f, 0f), ("SM_Gen_Prop_Sack_03", 13.4f, -69.3f, 80f, 0f),
                ("SM_Gen_Prop_Barrel_Wood_02", -12.4f, -74f, 0f, 0f), ("SM_Gen_Prop_Barrel_Wood_03", -13.6f, -75f, 25f, 0f), ("SM_Gen_Prop_Barrel_Metal_03", -12.6f, -76.2f, 70f, 0f),
                ("SM_Gen_Prop_Crate_Preset_01", 12.5f, -82f, 90f, 0f),
                ("SM_Gen_Prop_Crate_01", -12f, -86f, 5f, 0f), ("SM_Gen_Prop_Crate_02", -13.1f, -87.2f, 28f, 0f),
                ("SM_Gen_Prop_Barrel_Metal_01", 12.4f, far - 5f, 0f, 0f), ("SM_Gen_Prop_Barrel_Metal_02", 13.5f, far - 6f, 30f, 0f),
                ("SM_Gen_Prop_Crate_Preset_01", -14f, far - 6f, 20f, 0f), ("SM_Gen_Prop_Sack_Stack_01", 14.5f, far - 10f, 0f, 0f),
                ("SM_Gen_Prop_Crate_01", 15f, -46f, 0f, 0f), ("SM_Gen_Prop_Crate_02", 16.3f, -47f, 20f, 0f), ("SM_Gen_Prop_Crate_03", 15.4f, -46.4f, 45f, 0.95f),
                ("SM_Gen_Prop_Barrel_Wood_01", -15f, -46f, 0f, 0f), ("SM_Gen_Prop_Barrel_Metal_01", -16.2f, -47.2f, 50f, 0f), ("SM_Gen_Bld_Ladder_01", -12.2f, -52.4f, 90f, -2.4f),
            };
            foreach (var p in placements)
            {
                VendorProps.PlaceOnGround(p.name, root, new Vector3(p.x, p.y, p.z), p.yaw);
            }

            // A timber kerb of stretched logs along both banks of the basin, so the quay edge reads as built rather than cut.
            const float basinHalfX = 10f, basinLength = 40f;
            float south = HarborDockZ - basinLength;
            for (float z = south + 2f; z < HarborDockZ - 1f; z += 4f)
            {
                string log = ((int)(z * 0.25f) & 1) == 0 ? "SM_Gen_Env_Log_01" : "SM_Gen_Env_Log_02";
                foreach (float side in new[] { -1f, 1f })
                {
                    VendorProps.SpawnStretched(log, root, new Vector3(side * (basinHalfX + 0.3f), 0.22f, z), new Vector3(0.55f, 0.55f, 3.9f));
                }
            }
        }

        /// <summary>
        /// Trees, rocks, bushes, grass and distant hills scattered (seeded, so the scene is identical every build) around the play area, so the
        /// level sits in a landscape instead of a grey void. Visual only; the play area and the dressed quays are kept clear. Skipped without the vendor pack.
        /// </summary>
        private static void BuildLandscape()
        {
            if (!VendorProps.Available) return;
            var root = new GameObject("Landscape").transform;
            var rng = new System.Random(7);
            float Range(float a, float b) => a + (float)rng.NextDouble() * (b - a);

            string[] trees = { "SM_Gen_Env_Tree_01", "SM_Gen_Env_Tree_02", "SM_Gen_Env_Tree_03", "SM_Gen_Env_Tree_Pine_01", "SM_Gen_Env_Tree_Pine_02", "SM_Gen_Env_Tree_Pine_03" };
            string[] rocks = { "SM_Gen_Env_Rock_01", "SM_Gen_Env_Rock_02", "SM_Gen_Env_Rock_03", "SM_Gen_Env_Rock_04", "SM_Gen_Env_Rock_05", "SM_Gen_Env_Rock_06", "SM_Gen_Env_Rock_07" };
            string[] low = { "SM_Gen_Env_Bush_Large_01", "SM_Gen_Env_Bush_Large_02", "SM_Gen_Env_Bush_Part_01", "SM_Gen_Env_Bush_Part_02", "SM_Gen_Env_Grass_Tall_01", "SM_Gen_Env_Grass_Tall_02", "SM_Gen_Env_Grass_01", "SM_Gen_Env_Grass_02", "SM_Gen_Env_Flowers_01", "SM_Gen_Env_Flowers_02" };

            // A scatter point outside the play corridor (|x| < clearX around the whole level, z from +20 to the far dock - 30).
            bool Scatter(float clearX, float maxX, float minZ, float maxZ, out Vector3 point)
            {
                for (int attempt = 0; attempt < 12; attempt++)
                {
                    float x = Range(clearX, maxX) * (rng.Next(2) == 0 ? -1f : 1f);
                    float z = Range(minZ, maxZ);
                    if (z > -140f && z < 30f && Mathf.Abs(x) < clearX + 2f) continue;
                    point = new Vector3(x, 0f, z);
                    return true;
                }

                point = default;
                return false;
            }

            for (int i = 0; i < 70 && Scatter(26f, 120f, -190f, 80f, out Vector3 p); i++) VendorProps.PlaceOnGround(trees[rng.Next(trees.Length)], root, p, Range(0f, 360f), Range(0.9f, 1.5f));
            for (int i = 0; i < 40 && Scatter(22f, 90f, -170f, 60f, out Vector3 p); i++) VendorProps.PlaceOnGround(rocks[rng.Next(rocks.Length)], root, p, Range(0f, 360f), Range(0.7f, 2.2f));
            for (int i = 0; i < 130 && Scatter(19f, 70f, -150f, 40f, out Vector3 p); i++) VendorProps.PlaceOnGround(low[rng.Next(low.Length)], root, p, Range(0f, 360f), Range(0.8f, 1.6f));

            // Hills on the horizon: big, low-contrast silhouettes in a ring well outside the play area.
            for (int i = 0; i < 12; i++)
            {
                float angle = i * 30f + Range(-8f, 8f);
                float radius = Range(220f, 280f);
                Vector3 centre = new Vector3(0f, 0f, -55f);
                Vector3 p = centre + Quaternion.Euler(0f, angle, 0f) * Vector3.forward * radius;
                VendorProps.PlaceSpanning("SM_Gen_Env_Hill_0" + (1 + rng.Next(5)), root, p, Range(0f, 360f), Range(130f, 200f));
            }

            VendorProps.MakeStatic(root.gameObject);
        }

        /// <summary>A visual-only water surface over the basin (no collider; the barge floats on springs, not on this).</summary>
        private static void BuildWater(Material material, float level)
        {
            const float basinHalfX = 10f, basinLength = 40f;
            var water = GameObject.CreatePrimitive(PrimitiveType.Cube);
            water.name = "Water";
            Object.DestroyImmediate(water.GetComponent<Collider>());
            water.transform.position = new Vector3(0f, level - 0.5f, HarborDockZ - basinLength * 0.5f);
            water.transform.localScale = new Vector3(basinHalfX * 2f, 1f, basinLength);
            water.GetComponent<Renderer>().sharedMaterial = material;
            water.AddComponent<FragileCargo.Game.WaterReflection>(); // a mirrored sheet over the cube's top face (the cube stays as the fallback)
        }

        private static void Slab(Transform parent, string name, Vector3 min, Vector3 max, Material material)
        {
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = name;
            if (parent != null) cube.transform.SetParent(parent, false);
            cube.transform.position = (min + max) * 0.5f;
            cube.transform.localScale = max - min;
            if (material != null) cube.GetComponent<Renderer>().sharedMaterial = material;
        }

        private static GameObject BuildBargePrefab(BargeConfig config, Material material)
        {
            var go = new GameObject("NetworkedBarge");
            go.AddComponent<Rigidbody>();
            go.AddComponent<BoxCollider>().size = config.Size;
            // D-raft-2: side rails and end posts (real colliders on the raft body) so the rig cannot slide off the long edges; the two ends stay open for the ramp and the pier.
            foreach (float side in new[] { -1f, 1f })
            {
                var rail = new GameObject("Rail").AddComponent<BoxCollider>();
                rail.transform.SetParent(go.transform, false);
                rail.transform.localPosition = new Vector3(side * (config.Size.x * 0.5f - 0.2f), config.Size.y * 0.5f + 0.35f, 0f);
                rail.size = new Vector3(0.4f, 0.7f, config.Size.z - 0.6f);
            }

            var graphics = new GameObject("Graphics").transform;
            graphics.SetParent(go.transform, false);
            GameObject mesh = GameObject.CreatePrimitive(PrimitiveType.Cube);
            mesh.name = "Mesh";
            Object.DestroyImmediate(mesh.GetComponent<Collider>());
            mesh.transform.SetParent(graphics, false);
            mesh.transform.localScale = config.Size;
            if (material != null) mesh.GetComponent<Renderer>().sharedMaterial = material;
            // Reused plank art: a boarded deck over the slab (the slab stays as the hull and the fallback without the vendor pack).
            if (VendorProps.Deck("SM_Gen_Prop_Plank_01", graphics, new Vector3(config.Size.x, 0.08f, config.Size.z), 0.45f, new Vector3(0f, config.Size.y * 0.5f + 0.01f, 0f)) > 0)
            {
                mesh.transform.localScale = new Vector3(config.Size.x * 0.98f, config.Size.y, config.Size.z * 0.98f);
                mesh.GetComponent<Renderer>().sharedMaterial = SandboxSceneBuilder.Mat("Greybox_BargeHull", new Color(0.16f, 0.11f, 0.07f)); // shows between the boards
            }
            GameObject raftModel = VendorProps.Spawn("Own_Raft"); // dress6: Blender log raft, deck top = hull top (BargeArt then skips the code-built hull)
            if (raftModel != null)
            {
                raftModel.name = "RaftModel";
                raftModel.transform.SetParent(graphics, false);
                raftModel.transform.localPosition = new Vector3(0f, config.Size.y * 0.5f, 0f);
            }
            graphics.gameObject.AddComponent<FragileCargo.Game.Art.BargeArt>(); // timber barge art (hides the slab at runtime; visual only)
            go.AddComponent<Barge>();
            var nb = go.AddComponent<NetworkedBarge>();
            SandboxSceneBuilder.SetRef(nb, "_config", config);
            MakePredicted(go);
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, BargePrefabPath);
            Object.DestroyImmediate(go);
            return prefab;
        }

        private const string RiderControllerPath = "Assets/_Project/Art/Animation/Rider/RiderAnimator.controller";

        /// <summary>Idle loop, with one-shot Point and Cheer (triggers) that return to idle. The clips are humanoid.</summary>
        private static RuntimeAnimatorController BuildRiderController()
        {
            var idle = AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/_Project/Art/Animation/Rider/Idle.anim");
            var point = AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/_Project/Art/Animation/Rider/Point.anim");
            var cheer = AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/_Project/Art/Animation/Rider/ThumbsUp.anim");
            if (idle == null) return null;
            var existing = AssetDatabase.LoadAssetAtPath<AnimatorController>(RiderControllerPath);
            if (existing != null && existing.parameters.Length >= 3) return existing;
            if (existing != null) AssetDatabase.DeleteAsset(RiderControllerPath); // an older controller without the Flinch trigger

            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(RiderControllerPath);
            controller.AddParameter("Point", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Cheer", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Flinch", AnimatorControllerParameterType.Trigger);
            var flinch = AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/_Project/Art/Animation/Rider/Facepalm.anim");
            AnimatorStateMachine machine = controller.layers[0].stateMachine;
            AnimatorState idleState = machine.AddState("Idle");
            idleState.motion = idle;
            machine.defaultState = idleState;
            foreach ((string trigger, AnimationClip clip) in new[] { ("Point", point), ("Cheer", cheer), ("Flinch", flinch) })
            {
                if (clip == null) continue;
                AnimatorState state = machine.AddState(trigger);
                state.motion = clip;
                AnimatorStateTransition into = machine.AddAnyStateTransition(state);
                into.AddCondition(AnimatorConditionMode.If, 0f, trigger);
                into.duration = 0.1f;
                into.canTransitionToSelf = false;
                AnimatorStateTransition back = state.AddTransition(idleState);
                back.hasExitTime = true;
                back.exitTime = 0.95f;
                back.duration = 0.15f;
            }

            return controller;
        }

        private static GameObject BuildSupportPrefab()
        {
            var go = new GameObject("NetworkedSupport");
            go.AddComponent<NetworkedSupport>();
            go.AddComponent<NetworkObject>(); // moved locally on every machine (it rides the car); nothing to predict or sync
            var graphics = new GameObject("Graphics").transform;
            graphics.SetParent(go.transform, false);
            // Reused Synty characters (feet at the origin); the capsule is the fallback without the vendor pack.
            string[] looks = { "SM_Gen_Chr_Jumpsuit_Male_01", "SM_Gen_Chr_Street_Male_01", "SM_Gen_Chr_Jumpsuit_Female_01", "SM_Gen_Chr_Peasent_Female_01" };
            var shown = new System.Collections.Generic.List<GameObject>();
            foreach (string look in looks)
            {
                GameObject character = VendorProps.SpawnStanding(look, graphics, 1.5f);
                if (character == null) continue;
                shown.Add(character);
                var animator = character.GetComponentInChildren<Animator>();
                RuntimeAnimatorController controller = BuildRiderController();
                if (animator != null && controller != null)
                {
                    animator.runtimeAnimatorController = controller;
                    animator.applyRootMotion = false;
                }
            }

            if (shown.Count == 0)
            {
                GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                body.name = "Capsule";
                Object.DestroyImmediate(body.GetComponent<Collider>());
                body.transform.SetParent(graphics, false);
                body.transform.localPosition = new Vector3(0f, 0.45f, 0f);
                body.transform.localScale = new Vector3(0.45f, 0.45f, 0.45f);
                body.GetComponent<Renderer>().sharedMaterial = SandboxSceneBuilder.Mat("Greybox_Support", new Color(0.2f, 0.75f, 0.9f));
            }
            else
            {
                var so = new SerializedObject(go.GetComponent<NetworkedSupport>());
                SerializedProperty list = so.FindProperty("_looks");
                list.arraySize = shown.Count;
                for (int i = 0; i < shown.Count; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = shown[i];
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, SupportPrefabPath);
            Object.DestroyImmediate(go);
            return prefab;
        }

        private static GameObject BuildPlankPrefab(PlankConfig config, Material material)
        {
            var go = new GameObject("NetworkedPlank");
            go.AddComponent<Rigidbody>();
            go.AddComponent<BoxCollider>();
            var graphics = new GameObject("Graphics").transform;
            graphics.SetParent(go.transform, false);
            GameObject deck = VendorProps.Spawn("Own_Prop_Plank_Deck");
            if (deck != null)
            {
                Bounds db = VendorProps.RendererBounds(deck);   // the model is built at the config size (3.8 x 0.15 x 6.0); correct any drift so the art matches the collider
                PlaceOwnGraphic(graphics, deck, new Vector3(config.Width / Mathf.Max(db.size.x, 1e-3f), config.Thickness / FragileCargo.FieldBuilding.Plank.ModelSlabThickness, config.Length / Mathf.Max(db.size.z, 1e-3f)));
            }
            else go.AddComponent<FragileCargo.Game.Art.PropArt>().Configure(FragileCargo.Game.Art.PropArt.PropKind.Plank, new Vector3(config.Width, config.Thickness, config.Length)); // fallback: grain, nails, weathering built at runtime
            go.AddComponent<Plank>();
            var np = go.AddComponent<NetworkedPlank>();
            SandboxSceneBuilder.SetRef(np, "_config", config);
            go.AddComponent<NetworkObject>(); // static until it breaks: no prediction
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, PlankPrefabPath);
            Object.DestroyImmediate(go);
            return prefab;
        }

        private static GameObject BuildPrefab(VehicleConfig config, Material body, Material wheel, NetworkObject trailerPrefab, NetworkObject cratePrefab, NetworkObject plankPrefab, PlankConfig plankConfig, RespawnConfig respawn)
        {
            RaycastVehicle car = GreyboxVehicleBuilder.Build(config, Vector3.zero, Quaternion.identity, body, wheel,
                "NetworkedGreyboxCar", separateGraphicsRoot: true);
            GameObject go = car.gameObject;
            car.AutoStep = false;      // FishNet's TimeManager steps physics; NetworkedVehicle steps the vehicle.
            car.InterpolateBody = false; // FishNet smooths the Graphics child instead.
            var carArt = go.transform.Find("Graphics").gameObject.AddComponent<FragileCargo.Game.Art.CarBodyArt>(); // lofted body + real wheels, built at runtime
            FeedArt(carArt, config, GreyboxVehicleBuilder.CarLayout);

            go.AddComponent<PlayerVehicleInput>(); // pulled by NetworkedVehicle on the owner
            var nv = go.AddComponent<NetworkedVehicle>();
            SandboxSceneBuilder.SetRef(nv, "_trailerPrefab", trailerPrefab);
            SandboxSceneBuilder.SetRef(nv, "_cratePrefab", cratePrefab);
            SandboxSceneBuilder.SetRef(nv, "_respawn", respawn);
            var placer = go.AddComponent<PlankPlacer>();
            SandboxSceneBuilder.SetRef(placer, "_plankPrefab", plankPrefab);
            SandboxSceneBuilder.SetRef(placer, "_config", plankConfig);
            LevelInventory.Build(go.transform);
            MakePredicted(go);

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, PrefabPath);
            Object.DestroyImmediate(go);
            return prefab;
        }

        private static void RefreshFishNetPrefabs()
        {
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            EditorApplication.ExecuteMenuItem("Tools/Fish-Networking/Utility/Refresh Default Prefabs");
            AssetDatabase.SaveAssets();
            var dpo = AssetDatabase.LoadAssetAtPath<FishNet.Managing.Object.DefaultPrefabObjects>("Assets/DefaultPrefabObjects.asset");
            var prefab = AssetDatabase.LoadAssetAtPath<NetworkObject>(PrefabPath);
            bool registered = false;
            for (int i = 0; dpo != null && i < dpo.GetObjectCount(); i++)
            {
                if (dpo.GetObject(true, i) == prefab) registered = true;
            }

            if (!registered) Debug.LogError("[FragileCargo] The networked car is not registered in DefaultPrefabObjects; clients could not spawn it.");
        }

        private const string DesertPlayerPath = "Builds/GameDesert/FragileCargoDesert.app";

        /// <summary>Development player of the desert scene (run <see cref="RunDesert"/> first so the scene file exists). Kept apart from the Amazon player.</summary>
        public static void BuildPlayerDesert()
        {
            _desert = true;
            try
            {
                if (!VisualSetup.AtmosphereMatchesLevel("desert")) { EditorApplication.Exit(1); return; }
                Directory.CreateDirectory(Path.GetDirectoryName(DesertPlayerPath));
                var options = new BuildPlayerOptions { scenes = new[] { ScenePath }, locationPathName = DesertPlayerPath, target = BuildTarget.StandaloneOSX, options = BuildOptions.Development };
                BuildReport report = BuildPipeline.BuildPlayer(options);
                Debug.Log("[FragileCargo] Desert player build: " + report.summary.result + " (" + report.summary.totalErrors + " errors) -> " + DesertPlayerPath);
                if (report.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
            }
            finally { _desert = false; }
        }

        private const string CampaignPlayerPath = "Builds/PhaseCampaign/FragileCargoCampaign.app";

        /// <summary>Development player holding BOTH level scenes (Amazonas first), so a campaign level change can be smoke-tested end to end (<c>net_smoke.py --levelchange</c>).</summary>
        public static void BuildPlayerCampaign()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(CampaignPlayerPath));
            var options = new BuildPlayerOptions { scenes = new[] { "Assets/_Project/Scenes/Game_Amazon.unity", "Assets/_Project/Scenes/Game_Desert.unity" }, locationPathName = CampaignPlayerPath, target = BuildTarget.StandaloneOSX, options = BuildOptions.Development };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            Debug.Log("[FragileCargo] Campaign player build: " + report.summary.result + " (" + report.summary.totalErrors + " errors) -> " + CampaignPlayerPath);
            if (report.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }

        /// <summary>Development Mono player for macOS, used by headless loopback host/client smoke runs.</summary>
        public static void BuildPlayer()
        {
            if (!VisualSetup.AtmosphereMatchesLevel("amazon")) { EditorApplication.Exit(1); return; }
            Directory.CreateDirectory(Path.GetDirectoryName(PlayerPath));
            var options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = PlayerPath,
                target = BuildTarget.StandaloneOSX,
                options = BuildOptions.Development,
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            Debug.Log("[FragileCargo] Player build: " + report.summary.result + " (" + report.summary.totalErrors + " errors) -> " + PlayerPath);
            if (report.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }
    }
}
