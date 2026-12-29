using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using FragileCargo.Core.Level;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// Fast look loop: one headless Editor run that (optionally) rebuilds the scene, checks that the ground is solid along the track,
    /// and renders free-camera poses to PNGs. No player build, no network, no real-time run. Driven by Tools/look.py.
    /// Args: -lookout DIR  -lookposes FILE  [-lookbuild]
    /// Pose file lines: name x y z yawDeg pitchDeg  (# comments allowed)
    /// </summary>
    [InitializeOnLoad]
    public static class LookShots
    {
        private static string _cmdFile, _doneFile;
        private static double _nextPoll;

        // Resident mode (-lookserver DIR): the Editor stays up; Tools/look.py writes DIR/cmd.txt ("build|shots|refresh poses out"), we answer by writing DIR/done.txt. No 11 s start-up per look.
        static LookShots()
        {
            string dir = Arg(Environment.GetCommandLineArgs(), "-lookserver");
            if (dir == null) return;
            _cmdFile = Path.Combine(dir, "cmd.txt"); _doneFile = Path.Combine(dir, "done.txt");
            EditorApplication.update += Poll;
            DevServer.Init(dir, _doneFile);
            Debug.Log("[LOOK] server ready");
        }

        private static void Poll()
        {
            DevServer.Tick();
            if (EditorApplication.timeSinceStartup < _nextPoll || EditorApplication.isCompiling || EditorApplication.isUpdating || DevServer.Busy) return;
            _nextPoll = EditorApplication.timeSinceStartup + 0.2;
            if (!File.Exists(_cmdFile)) return;
            string[] t = File.ReadAllText(_cmdFile).Trim().Split('|');
            File.Delete(_cmdFile);
            if (File.Exists(_doneFile)) File.Delete(_doneFile);
            try
            {
                string mode = t[0];
                if (DevServer.TryHandle(t)) return;
                if (mode == "refresh") { AssetDatabase.Refresh(); File.WriteAllText(_doneFile, "refreshed"); return; }
                if (mode == "quit") { File.WriteAllText(_doneFile, "bye"); EditorApplication.Exit(0); return; }
                string poses = t.Length > 1 ? t[1] : null, outDir = t.Length > 2 ? t[2] : "Logs/look";
                Directory.CreateDirectory(outDir);
                if (mode == "build") GameSceneBuilder.Run(); else EditorSceneManager.OpenScene(ScenePath);
                GroundCheck(AmazonLayout.Track);
                ShootAll(poses, outDir);
                File.WriteAllText(_doneFile, "ok");
            }
            catch (Exception e) { Debug.LogError("[LOOK] " + e); File.WriteAllText(_doneFile, "error " + e.Message); }
        }

        private const string ScenePath = "Assets/_Project/Scenes/Game_Amazon.unity";

        /// <summary>ROCKREAL: poses whose camera starts inside a solid used to be only a log line. Now every pose except these two grandfathered ones is a HARD failure: the still is skipped, the marker file is written and a batch run exits 1 (set LOOK_FAIL_INSIDE=0 to downgrade while debugging).</summary>
        private static readonly HashSet<string> LegacyInside = new HashSet<string> { "chasm_side", "des_canyon2" };
        private static int _insideFailures; private static readonly List<string> _insideNames = new List<string>();

        public static void Run()
        {
            _insideFailures = 0; _insideNames.Clear();
            RunInner();
            if (_insideFailures > 0)
            {
                Debug.LogError("[LOOK] FAILED: " + _insideFailures + " pose(s) start inside geometry: " + string.Join(", ", _insideNames));
                if (Application.isBatchMode) EditorApplication.Exit(1);
            }
        }

        private static void RunInner()
        {
            string[] args = Environment.GetCommandLineArgs();
            string outDir = Arg(args, "-lookout") ?? "Logs/look";
            string poses = Arg(args, "-lookposes");
            Directory.CreateDirectory(outDir);

            if (Array.IndexOf(args, "-regiondoff") >= 0) DesertRegionD.Enabled = false;
            bool desert = Array.IndexOf(args, "-lookdesert") >= 0;
            if (desert)
            {
                if (Array.IndexOf(args, "-lookbuild") >= 0) GameSceneBuilder.RunDesert();
                else EditorSceneManager.OpenScene("Assets/_Project/Scenes/Game_Desert.unity");
                if (Array.IndexOf(args, "-lookforce") >= 0) { ShootForce(outDir); if (Array.IndexOf(args, "-lookonly") >= 0) ShootDesertPoses(poses, outDir); Debug.Log("[LOOK] done"); return; }
                if (Array.IndexOf(args, "-lookcanyon") >= 0) { ShootCanyon(outDir); Debug.Log("[LOOK] done"); return; }
                if (Array.IndexOf(args, "-lookglare") >= 0) { ShootGlare(outDir, args); Debug.Log("[LOOK] done"); return; }
                if (Array.IndexOf(args, "-lookpyramid") >= 0) { ShootPyramid(outDir); Debug.Log("[LOOK] done"); return; }
                if (Array.IndexOf(args, "-lookbiomes") >= 0) { BiomeShots.Run(outDir); Debug.Log("[LOOK] done"); return; }   // lane BIOMES
                if (Array.IndexOf(args, "-lookreveal4") >= 0) { Reveal3Shots.Run(outDir, "r4_"); Debug.Log("[LOOK] done"); return; }
                if (Array.IndexOf(args, "-lookreveal3") >= 0) { Reveal3Shots.Run(outDir); Debug.Log("[LOOK] done"); return; }
                if (Array.IndexOf(args, "-lookslab") >= 0) { SlabHunt(); Debug.Log("[LOOK] done"); return; }
                if (Array.IndexOf(args, "-lookground3") >= 0) { ShootGround3(outDir); Debug.Log("[LOOK] done"); return; }
                if (Array.IndexOf(args, "-lookroadflow") >= 0) { ShootRoadflow(outDir); Debug.Log("[LOOK] done"); return; }
                if (Array.IndexOf(args, "-lookregionb") >= 0) { DesertRegionBLook.Run(outDir); Debug.Log("[LOOK] done"); return; }
                if (Array.IndexOf(args, "-lookregiona") >= 0) { ShootRegionA(outDir); Debug.Log("[LOOK] done"); return; }
                if (Array.IndexOf(args, "-lookedge") >= 0) { ShootEdges(outDir); Debug.Log("[LOOK] done"); return; }
                if (Array.IndexOf(args, "-lookvegin") >= 0) { VeginProbe.Shoot(outDir); Debug.Log("[LOOK] done"); return; }
                if (Array.IndexOf(args, "-lookonly") >= 0) { ShootDesertPoses(poses, outDir); Debug.Log("[LOOK] done"); return; }
                if (Array.IndexOf(args, "-lookregiond") >= 0) { DesertRegionDShots.Run(outDir, Shoot); Debug.Log("[LOOK] done"); return; }
                if (Array.IndexOf(args, "-lookregione") >= 0) { DesertRegionELook.Run(outDir, Shoot); Debug.Log("[LOOK] done"); return; }   // lane DUNESEA
                if (Array.IndexOf(args, "-lookhoodoo") >= 0) { DesertHoodooShots.Run(outDir, Shoot); Debug.Log("[LOOK] done"); return; }   // lane HOODOO
                if (Array.IndexOf(args, "-lookregionc") >= 0) { DesertRegionCShots.Run(outDir, Shoot); Debug.Log("[LOOK] done"); return; }
                GroundCheck(DesertLayout.Track);
                ShootDesert(outDir);
                Debug.Log("[LOOK] done");
                return;
            }

            if (Array.IndexOf(args, "-lookbuild") >= 0) GameSceneBuilder.Run();
            else EditorSceneManager.OpenScene(ScenePath);

            GroundCheck(AmazonLayout.Track);

            ShootAll(poses, outDir);
            Debug.Log("[LOOK] done");
        }

        /// <summary>Lane ROADFLOW: driver-height road-eye frames every ~150 m of the route from the pyramid exit to Control 13.</summary>
        private static void ShootRoadflow(string outDir)
        {
            DesertLayout.NearestTrack(new Vector2(DesertLayout.Control[1].x, DesertLayout.Control[1].z), 80f, out _, out int k0);
            DesertLayout.NearestTrack(new Vector2(DesertLayout.Control[13].x, DesertLayout.Control[13].z), 80f, out _, out int k1);
            int n = 0;
            for (float a = DesertLayout.TrackArc[k0] - 60f; a < DesertLayout.TrackArc[k1]; a += 150f, n++)
            {
                int i = k0; while (i < k1 && DesertLayout.TrackArc[i] < a) i++;
                Vector2 d = (DesertLayout.Track[Mathf.Min(i + 4, DesertLayout.Track.Length - 1)] - DesertLayout.Track[Mathf.Max(i - 1, 0)]).normalized;
                Vector2 q = DesertLayout.Track[i] - d * 9f;
                Shoot(outDir, "rf_" + n.ToString("00") + "_a" + Mathf.RoundToInt(a), q.x, DesertLayout.TrackElev[i] + 2.6f, q.y, Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg, 3f);
            }
            Vector2 mid = DesertLayout.Track[(k0 + k1) / 2];
            Shoot(outDir, "rf_zz_aerial_a", DesertLayout.Control[1].x - 100f, 260f, DesertLayout.Control[1].z - 250f, 20f, 28f);
            Shoot(outDir, "rf_zz_aerial_c_hairpin", DesertLayout.Control[5].x - 40f, 190f, DesertLayout.Control[5].z + 170f, 175f, 30f);
            Shoot(outDir, "rf_zz_aerial_b", mid.x - 250f, 300f, mid.y + 250f, 135f, 28f);
        }

        /// <summary>Diagnostic: list big renderers that are transparent or have no collider-free solid look (translucent slabs).</summary>
        private static void SlabHunt()
        {
            var cgo = new GameObject("ProbeCam"); var pc = cgo.AddComponent<Camera>(); pc.fieldOfView = 60f; pc.aspect = 16f / 9f;
            cgo.transform.SetPositionAndRotation(new Vector3(DesertLayout.Control[1].x - 100f, 260f, DesertLayout.Control[1].z - 250f), Quaternion.Euler(28f, 20f, 0f));
            Terrain ter = Terrain.activeTerrain; var td = ter.terrainData; Debug.Log("[SLAB] Control1 " + DesertLayout.Control[1] + " layers=" + td.terrainLayers.Length + " alphaTex=" + td.alphamapTextureCount);
            foreach (Vector2 px in new[] { new Vector2(800, 370), new Vector2(700, 300), new Vector2(900, 420), new Vector2(300, 300), new Vector2(1100, 500) })
            {
                Ray ray = pc.ScreenPointToRay(new Vector3(px.x / 1280f * pc.pixelWidth, (720f - px.y) / 720f * pc.pixelHeight, 0f)); Vector3 q = ray.origin; float tdist = 0f;
                for (; tdist < 3000f; tdist += 1f) { q = ray.origin + ray.direction * tdist; if (q.y < ter.SampleHeight(q) + ter.transform.position.y) break; }
                int ax = Mathf.Clamp((int)((q.x - ter.transform.position.x) / td.size.x * td.alphamapWidth), 0, td.alphamapWidth - 1), az = Mathf.Clamp((int)((q.z - ter.transform.position.z) / td.size.z * td.alphamapHeight), 0, td.alphamapHeight - 1);
                float[,,] w = td.GetAlphamaps(ax, az, 1, 1); string ws = ""; for (int i = 0; i < w.GetLength(2); i++) ws += w[0, 0, i].ToString("F2") + " ";
                Debug.Log("[SLAB] px " + px + " hit " + q.ToString("F0") + " dist " + tdist + " weights " + ws + " h=" + DesertHeight.Height(q.x, q.z).ToString("F1"));
            }
            foreach (var t in UnityEngine.Object.FindObjectsByType<Terrain>(FindObjectsInactive.Include, FindObjectsSortMode.None)) Debug.Log("[SLAB] TERRAIN " + t.name + " pos=" + t.transform.position + " size=" + t.terrainData.size + " mat=" + (t.materialTemplate != null ? t.materialTemplate.name : "null") + " drawInstanced=" + t.drawInstanced);
            foreach (var t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (t.parent == null || (t.parent.parent == null)) Debug.Log("[SLAB] ROOT " + (t.parent != null ? t.parent.name + "/" : "") + t.name + " children=" + t.childCount);
            foreach (var v in UnityEngine.Object.FindObjectsByType<UnityEngine.Rendering.Volume>(FindObjectsInactive.Include, FindObjectsSortMode.None)) Debug.Log("[SLAB] VOLUME " + v.name + " global=" + v.isGlobal);
            foreach (var r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Bounds b = r.bounds; bool near = b.center.x > -1000f && b.center.x < -300f && b.center.z > 200f && b.center.z < 1200f; if (!(Mathf.Max(b.size.x, b.size.z) >= 60f || (near && Mathf.Max(b.size.x, b.size.z) >= 25f))) continue;
                var m = r.sharedMaterial; string info = m != null ? m.shader.name + " q" + m.renderQueue : "nomat";
                string path = r.name; for (Transform t = r.transform.parent; t != null; t = t.parent) path = t.name + "/" + path;
                Debug.Log("[SLAB] " + path + " | " + r.GetType().Name + " | " + info + " | c=" + b.center.ToString("F0") + " s=" + b.size.ToString("F0") + " act=" + r.gameObject.activeInHierarchy);
            }
        }

        /// <summary>Lane GROUND3 stills: salt pan, west pan wall, the dune kicker, the pyramid/aerial, canyon arch.</summary>
        private static void ShootGround3(string outDir)
        {
            Vector2 B = DesertRegionC.PanCentre;
            float Yaw(Vector3 a, Vector3 b) => Mathf.Atan2(b.x - a.x, b.z - a.z) * Mathf.Rad2Deg;
            void Look(string n, Vector3 a, Vector3 b) { float d = Mathf.Max(1f, Mathf.Sqrt((b.x - a.x) * (b.x - a.x) + (b.z - a.z) * (b.z - a.z))); Shoot(outDir, n, a.x, a.y, a.z, Yaw(a, b), Mathf.Atan2(a.y - b.y, d) * Mathf.Rad2Deg); }
            Look("g3_pan_a", new Vector3(B.x + 70f, DesertHeight.Height(B.x + 70f, B.y - 90f) + 20f, B.y - 90f), new Vector3(B.x - 20f, 2.4f, B.y + 10f));
            Look("g3_pan_b", new Vector3(B.x + 120f, DesertHeight.Height(B.x + 120f, B.y + 60f) + 6f, B.y + 60f), new Vector3(B.x - 60f, 2.4f, B.y - 20f));
            Look("g3_pan_c", new Vector3(B.x - 20f, 3.8f, B.y - 30f), new Vector3(B.x - 150f, 3f, B.y - 60f));
            Look("g3_pan_lake", new Vector3(-1225f + 70f, 6f, -1120f + 40f), new Vector3(-1225f, 2.2f, -1120f));
            Look("g3_westwall", new Vector3(-1330f, DesertHeight.Height(-1330f, -1050f) + 25f, -1050f), new Vector3(-1420f, 14f, -1100f));
            Look("g3_westwall_far", new Vector3(-1250f, 40f, -1000f), new Vector3(-1420f, 14f, -1100f));
            GameObject k = GameObject.Find("Own_Desert_Kicker_Metal_A");
            if (k != null)
            {
                Vector3 kp = k.transform.position; DesertLayout.NearestTrack(new Vector2(kp.x, kp.z), 40f, out _, out int ti); ti = Mathf.Clamp(ti, 0, DesertLayout.Track.Length - 5);
                Vector2 d = (DesertLayout.Track[ti + 3] - DesertLayout.Track[ti]).normalized; Vector3 dir = new Vector3(d.x, 0f, d.y);
                Look("g3_kicker_front", kp - dir * 20f + Vector3.up * 3f, kp + Vector3.up * 1.5f);
                Look("g3_kicker_side", kp + new Vector3(d.y, 0f, -d.x) * 13f + Vector3.up * 4.5f, kp + Vector3.up * 1.5f);
                Look("g3_kicker_back", kp + dir * 22f + Vector3.up * 4f, kp + Vector3.up * 1.5f);
            }
            Vector2 c1 = new Vector2(DesertLayout.Control[1].x, DesertLayout.Control[1].z);
            Shoot(outDir, "g3_aerial_a", DesertLayout.Control[1].x - 100f, 260f, DesertLayout.Control[1].z - 250f, 20f, 28f);
            foreach (var ch in DesertChallenges.Shots)
                if (ch.name == "canyon_road_a" || ch.name.StartsWith("canyon_arch") || ch.name == "ch_kicker1") Shoot(outDir, "g3_" + ch.name, ch.pos.x, ch.pos.y, ch.pos.z, ch.yaw, ch.name == "ch_kicker1" ? 10f : 6f);
        }

        /// <summary>Slapstick FORCE stills (lane FORCE): the force_* / slap_* shots DesertSlapstick recorded; driver-height shots look level, the rest slightly down.</summary>
        private static void ShootForce(string outDir)
        {
            foreach (var ch in DesertChallenges.Shots)
            {
                if (!(ch.name.StartsWith("force_") || ch.name.StartsWith("slap_") || ch.name.StartsWith("slap3_") || ch.name.StartsWith("avenue_") || ch.name.StartsWith("gust_"))) continue;
                Shoot(outDir, ch.name, ch.pos.x, ch.pos.y, ch.pos.z, ch.yaw, ch.name.EndsWith("_driver") ? 4f : 14f);
            }
        }

        /// <summary>Canyon stills (lane CANYON): the shots DesertCanyon.Build recorded (name prefixes canyon_, chasm_, rockfall_, drop_, ledge_); needs a fresh scene build so the list is filled.</summary>
        private static void ShootCanyon(string outDir)
        {
            foreach (var ch in DesertChallenges.Shots)
            {
                if (!(ch.name.StartsWith("canyon_") || ch.name.StartsWith("chasm_") || ch.name.StartsWith("rockfall_") || ch.name.StartsWith("drop_") || ch.name.StartsWith("ledge_"))) continue;
                float pitch = ch.name.Contains("overview") || ch.name.Contains("aerial") ? 30f : ch.name.Contains("far_view") || ch.name.Contains("bench_down") ? 16f : ch.name.Contains("pit") || ch.name.Contains("below") ? 5f : 9f;
                Shoot(outDir, ch.name, ch.pos.x, ch.pos.y, ch.pos.z, ch.yaw, pitch);
            }
        }

        /// <summary>Stills of the start pyramid: summit start, two mid-spiral views, the base looking up, a wide shot, and a drop edge.</summary>
        private static void ShootPyramid(string outDir)
        {
            Vector2 c = PyramidLayout.Center;
            // stand-in rig at the real start (car + trailer + crate art) so the opening shot reads as the game does
            Vector2 d0 = (PyramidLayout.Spiral[6] - PyramidLayout.Spiral[0]).normalized;
            float yaw0 = Mathf.Atan2(d0.x, d0.y) * Mathf.Rad2Deg;
            var rig = new GameObject("LookRig"); rig.transform.position = new Vector3(c.x, PyramidLayout.SummitY + 0.1f, c.y);
            var car = new GameObject("LookCar"); car.transform.SetParent(rig.transform, false); car.transform.localRotation = Quaternion.Euler(0f, yaw0, 0f);
            car.AddComponent<FragileCargo.Game.Art.CarBodyArt>().Build();
            var tr = new GameObject("LookTrailer"); tr.transform.SetParent(rig.transform, false); tr.transform.localRotation = car.transform.localRotation; tr.transform.localPosition = -car.transform.forward * 5.2f;
            tr.AddComponent<FragileCargo.Game.Art.TrailerBodyArt>().Build();
            var crate = GameObject.CreatePrimitive(PrimitiveType.Cube); crate.transform.SetParent(tr.transform, false); crate.transform.localPosition = new Vector3(0f, 1.6f, 0f); crate.transform.localScale = new Vector3(1.5f, 1.3f, 1.7f);
            UnityEngine.Object.DestroyImmediate(crate.GetComponent<Collider>());
            crate.AddComponent<FragileCargo.Game.Art.CrateArt>().Build();   // the real strapped-plywood crate art (the plain cube hid under it)
            Vector3 rigPos = rig.transform.position; Vector3 fwd = new Vector3(d0.x, 0f, d0.y);
            // opening shot: behind and above the rig, looking out over the exit so the tiers fall away below
            Vector3 cam = rigPos - fwd * 13f + Vector3.up * 5.2f;
            Shoot(outDir, "pyr_start_rear", cam.x, cam.y, cam.z, yaw0, 13f);   // the old behind-the-rig view: the crate fills the centre (not what the player sees)
            // what the player sees first: PlayerCameraRig.IntroKey 0 = just ahead of the bus nose, low, looking down the road
            Vector3 right0 = new Vector3(d0.y, 0f, -d0.x);
            Vector3 nose = rigPos + fwd * 5.2f + right0 * 1.8f + Vector3.up * 1.9f;
            Shoot(outDir, "pyr_start", nose.x, nose.y, nose.z, yaw0, 3f);
            Shoot(outDir, "pyr_summit", c.x - 14f, PyramidLayout.SummitY + 4f, c.y + 6f, 80f, 6f);
            Shoot(outDir, "pyr_summit_edge", c.x + 22f, PyramidLayout.SummitY + 6f, c.y - 8f, 200f, 12f);
            Shoot(outDir, "pyr_driver", rigPos.x + fwd.x * 0.2f, PyramidLayout.SummitY + 1.9f, rigPos.z + fwd.z * 0.2f, yaw0, 2f);   // SUMMITPAYOFF: driver-seat start view
            Shoot(outDir, "pyr_summit_back", c.x + fwd.x * 12f, PyramidLayout.SummitY + 3.5f, c.y + d0.y * 12f, yaw0 + 180f, 5f);   // from the exit lip back over the plaza
            // SUMMITFX: a short frame sequence of the nearest brazier fire (embers stepped between frames; the flame shader scrolls on editor time)
            Transform fireT = null; float best = 1e9f;
            foreach (Transform t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None)) { if (t.name != "Fire") continue; float dd = (t.position - rigPos).sqrMagnitude; if (dd < best) { best = dd; fireT = t; } }
            if (fireT != null)
            {
                Vector3 toRig = rigPos - fireT.position; toRig.y = 0f; toRig.Normalize();
                Vector3 camF = fireT.position + toRig * 3.2f + Vector3.up * 0.5f; Vector3 look = fireT.position + Vector3.up * 0.7f - camF;
                float fy = Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg, fp = -Mathf.Asin(look.normalized.y) * Mathf.Rad2Deg;
                for (int fi = 0; fi < 4; fi++)
                {
                    foreach (var ps in fireT.GetComponentsInChildren<ParticleSystem>()) ps.Simulate(fi == 0 ? 2.5f : 0.45f, true, fi == 0);
                    Shoot(outDir, "pyr_fire_" + fi, camF.x, camF.y, camF.z, fy, fp);
                }
            }

            int n = PyramidLayout.Spiral.Length;
            foreach (var (name, frac) in new[] { ("pyr_spiral_a", 0.2f), ("pyr_spiral_b", 0.5f), ("pyr_spiral_c", 0.8f) })
            {
                int i = Mathf.Clamp(Mathf.RoundToInt(n * frac), 3, n - 4);
                Vector2 p = PyramidLayout.Spiral[i], d = (PyramidLayout.Spiral[i + 3] - PyramidLayout.Spiral[i]).normalized;
                float yaw = Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg;
                Vector2 b = p - d * 12f;
                Shoot(outDir, name, b.x, PyramidLayout.SpiralY[i] + 3.2f, b.y, yaw, 8f);
            }

            Shoot(outDir, "pyr_base_up", c.x + 40f, PyramidLayout.GroundY + 4f, c.y - 290f, 0f, -14f);
            Shoot(outDir, "pyr_wide", c.x - 420f, PyramidLayout.SummitY + 40f, c.y - 420f, 45f, 8f);
            Shoot(outDir, "pyr_aerial", c.x, PyramidLayout.SummitY + 260f, c.y - 120f, 0f, 62f);
            int ei = DesertLayout.SpiralCount; Vector2 e = DesertLayout.Track[ei], ed = (DesertLayout.Track[ei + 6] - e).normalized;   // ceremonial avenue: from the ground exit looking along the track
            Shoot(outDir, "pyr_avenue", e.x - ed.x * 8f, DesertHeight.Height(e.x, e.y) + 4f, e.y - ed.y * 8f, Mathf.Atan2(ed.x, ed.y) * Mathf.Rad2Deg, 3f);
            {   // driving away down the avenue: driver height at the exit, chase view behind it, and a high oblique over the first 250 m
                float yawE = Mathf.Atan2(ed.x, ed.y) * Mathf.Rad2Deg; float gE = DesertHeight.Height(e.x, e.y);
                Shoot(outDir, "pyr_exit_driver", e.x, gE + 2.6f, e.y, yawE, 1f);
                Shoot(outDir, "pyr_exit_chase", e.x - ed.x * 14f, gE + 5.5f, e.y - ed.y * 14f, yawE, 9f);
                Shoot(outDir, "pyr_exit_obl", e.x - ed.x * 40f + ed.y * 60f, gE + 45f, e.y - ed.y * 40f - ed.x * 60f, yawE - 55f, 20f);
            }
            // hero pieces close up (lane HERO): each from both sides of its facing, 0.5-0.6 of the piece height away
            foreach (var (tag, node, dist, up) in new[] { ("pyr_hero_sphinx", "Ruin_Sphinx", 17f, 3.2f), ("pyr_hero_gate", "Ruin_Gate", 30f, 5f), ("pyr_hero_obelisk", "Ruin_Obelisk", 22f, 6f), ("pyr_hero_colossus", "Ruin_Colossus", 16f, 5f), ("pyr_hero_rubble", "Ruin_Rubble", 9f, 1.8f) })
            {
                GameObject target = GameObject.Find(node); if (target == null) continue;
                Vector3 tp = target.transform.position; Renderer rr = target.GetComponentInChildren<Renderer>(); if (rr != null) tp = rr.bounds.center;
                for (int side = 0; side < 2; side++)
                {
                    Vector3 dir = (side == 0 ? target.transform.forward : (target.transform.forward + target.transform.right).normalized); dir.y = 0f;
                    Vector3 cp = tp + dir.normalized * dist + Vector3.up * up;
                    Shoot(outDir, tag + side, cp.x, cp.y, cp.z, Mathf.Atan2(-dir.x, -dir.z) * Mathf.Rad2Deg, Mathf.Atan2(cp.y - tp.y, dist) * Mathf.Rad2Deg);
                }
            }

            // driver-height views of the sphinx at 10 m and 60 m, from the front (lane SPHINX)
            GameObject sph = GameObject.Find("Ruin_Sphinx");
            if (sph != null)
            {
                Vector3 sp = sph.transform.position; Renderer sr = sph.GetComponentInChildren<Renderer>(); Vector3 look = sr != null ? sr.bounds.center : sp;
                Vector3 fd = sph.transform.forward; fd.y = 0f; fd.Normalize();
                foreach (var (dd, ang) in new[] { (10f, 22f), (60f, 22f), (60f, -28f), (60f, 6f) })
                {
                    Vector3 cp = sp + Quaternion.Euler(0f, ang, 0f) * fd * dd; cp.y = DesertHeight.Height(cp.x, cp.z) + 2.6f;
                    Shoot(outDir, "pyr_sphinx_drv" + (int)dd + (ang < 0f ? "b" : ang < 10f ? "c" : ""), cp.x, cp.y, cp.z, Mathf.Atan2(sp.x - cp.x, sp.z - cp.z) * Mathf.Rad2Deg, Mathf.Atan2(cp.y - look.y, dd) * Mathf.Rad2Deg);
                }
            }

            UnityEngine.Object.DestroyImmediate(rig);
        }

        /// <summary>Lane EDGE: the railing-less terrace edges. From inside the terrace looking out over the drop, and from the terrace below looking up at the edge, on the summit lap and two mid laps.</summary>
        private static void ShootEdges(string outDir)
        {
            foreach (var (tag, lap, th) in new[] { ("summit", 0, 1.2f), ("mid3", 3, 2.6f), ("mid7", 7, 4.4f) })
            {
                float s = lap + th / PyramidLayout.TwoPi;
                Vector2 edge = PyramidLayout.PointAt(PyramidLayout.RTop + PyramidLayout.Step * (s + 1f), th);
                Vector2 inner = PyramidLayout.PointAt(PyramidLayout.RTop + PyramidLayout.Step * (s + 1f) - 6f, th);
                Vector2 below = PyramidLayout.PointAt(PyramidLayout.RTop + PyramidLayout.Step * (s + 1f) + 8f, th);
                Vector2 outDir2 = (edge - inner).normalized;
                float yaw = Mathf.Atan2(outDir2.x, outDir2.y) * Mathf.Rad2Deg;
                float yIn = PyramidLayout.Height(inner.x, inner.y), yBelow = PyramidLayout.Height(below.x, below.y);
                Shoot(outDir, "edge_" + tag + "_out", inner.x, yIn + 3f, inner.y, yaw, 14f);                       // driver-ish view toward the edge
                Shoot(outDir, "edge_" + tag + "_drop", edge.x - outDir2.x * 3f, yIn + 2.2f, edge.y - outDir2.y * 3f, yaw, 32f);   // standing at the lip looking down
                Shoot(outDir, "edge_" + tag + "_up", below.x, yBelow + 2.5f, below.y, yaw + 180f, -12f);          // from the terrace below looking up at the lip and riser
                Shoot(outDir, "edge_" + tag + "_side", edge.x + outDir2.y * 22f, yIn + 4f, edge.y - outDir2.x * 22f, yaw + 90f, 6f);    // along the edge
            }
        }

        /// <summary>Fixed desert shot list computed from DesertLayout/DesertHeight: spawn, first 100 m, a mid-route dune stretch, the delivery pad, and two aerials.</summary>
        private static void ShootDesert(string outDir)
        {
            Vector3 At(int track, float up) { Vector2 t = DesertLayout.Track[track]; return new Vector3(t.x, (track < DesertLayout.SpiralCount ? DesertLayout.TrackElev[track] : DesertHeight.Height(t.x, t.y)) + up, t.y); }   // MATFIX: spiral samples sit ON the pyramid (DesertHeight there is the flat ground UNDER it: a camera at that height is inside the solid pyramid and sees only back-face-culled slivers)
            float Yaw(int track) { Vector2 d = DesertLayout.Track[Mathf.Min(track + 3, DesertLayout.Track.Length - 1)] - DesertLayout.Track[track]; return Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg; }
            void Behind(string name, int track, float back, float up, float pitch)
            {
                float yaw = Yaw(track);
                Vector3 p = At(track, up) - Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * back;
                Shoot(outDir, name, p.x, p.y, p.z, yaw, pitch);
            }

            int sc = DesertLayout.SpiralCount;   // Track[0..sc) is the pyramid spiral: DesertHeight there is the flattened ground UNDER the pyramid, so ground-level poses must start after it
            Behind("des_spawn", 0, 12f, 3.2f, 8f);
            Behind("des_100m", sc + 17, 12f, 3.2f, 8f);
            Behind("des_dunes", sc + 90, 20f, 12f, 14f);   // raised so the dune field fills the frame (was a flat 4 m eye-height view)
            Behind("des_canyon", sc + 440, 14f, 4f, 10f);
            Behind("des_delivery", DesertLayout.Track.Length - 12, 14f, 4f, 12f);
            Vector3 mid = At(DesertLayout.Track.Length / 2, 260f);
            Shoot(outDir, "des_aerial_mid", mid.x, mid.y, mid.z, Yaw(DesertLayout.Track.Length / 2), 55f);
            Debug.Log("[LOOK] beatarcs wall=" + DesertLayout.WallArc + " ledge=" + DesertLayout.LedgeArc + " drift0=" + DesertLayout.DriftStart[0] + "-" + DesertLayout.DriftEnd[0] + " len=" + DesertLayout.TrackLength);
            int ArcIdx(float arc) { int i = 0; while (i < DesertLayout.TrackArc.Length - 1 && DesertLayout.TrackArc[i] < arc) i++; return i; }
            Behind("road_eye_a", sc + 40, 8f, 2.3f, 3f);
            Behind("road_eye_b", sc + 300, 8f, 2.3f, 3f);
            Behind("beat_drift1", ArcIdx(DesertLayout.DriftStart[0] - 25f), 16f, 5f, 9f);
            Behind("beat_drift1_in", ArcIdx((DesertLayout.DriftStart[0] + DesertLayout.DriftEnd[0]) * 0.5f), 16f, 5f, 9f);
            Behind("beat_wall", ArcIdx(DesertLayout.WallArc - DesertBeats.WallRun - 70f), 18f, 6f, 6f);
            Behind("beat_wall_face", ArcIdx(DesertLayout.WallArc - DesertBeats.WallRun - 10f), 18f, 6f, 8f);
            Behind("beat_ledge", ArcIdx(DesertLayout.LedgeArc - 40f), 16f, 5f, 10f);
            Behind("des_dunes2", sc + 150, 14f, 4f, 10f);
            Behind("des_canyon2", sc + 520, 14f, 4f, 10f);
            Vector3 hi = At(200, 420f);
            Shoot(outDir, "des_aerial_dunes", hi.x, hi.y, hi.z, Yaw(200), 40f);
            int NearTrack(Vector3 c) { DesertLayout.NearestTrack(new Vector2(c.x, c.z), 60f, out _, out int ix); return Mathf.Max(ix, 0); }
            int wadi = NearTrack(DesertLayout.Control[9]), can = NearTrack(DesertLayout.Control[16]);
            Behind("des_wadi", wadi - 25, 14f, 4f, 10f);
            Behind("des_wadi_near", wadi - 9, 10f, 3.5f, 12f);
            Vector3 sw = At(wadi, 14f); Shoot(outDir, "des_wadi_side", sw.x + 22f, sw.y + 2f, sw.z + 22f, 225f, 14f);
            Vector3 aw = At(wadi, 60f); Shoot(outDir, "des_aerial_wadi", aw.x - 110f, aw.y + 15f, aw.z - 110f, 45f, 24f);
            Behind("des_canyon_walls", can, 14f, 4f, 6f);
            Vector3 ac = At(can, 150f); Shoot(outDir, "des_aerial_canyon", ac.x, ac.y, ac.z, Yaw(can), 35f);
            Vector3 ar = At(NearTrack(DesertLayout.Control[8]), 40f); Shoot(outDir, "des_dune_crests", ar.x, ar.y, ar.z, Yaw(NearTrack(DesertLayout.Control[8])), 22f);
            Vector3 a0 = At(0, 160f);
            Shoot(outDir, "des_aerial_start", a0.x, a0.y, a0.z, Yaw(0), 35f);
            ShootOasisAndCamps(outDir);
            ShootExtend(outDir);
        }

        /// <summary>EXTEND lane stills: Sunken City (gate, avenue, colossus, temple steps, aerial) and Salt Pan (entrance, drift, wreck field, aerial).</summary>
        private static Transform FindInScene(string n) { foreach (var t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (t.name == n) return t; return null; }

        private static void ShootExtend(string outDir)
        {
            int ArcIdx(float arc) { int i = 0; while (i < DesertLayout.TrackArc.Length - 1 && DesertLayout.TrackArc[i] < arc) i++; return i; }
            int Ctl(int c) { DesertLayout.NearestTrack(new Vector2(DesertLayout.Control[c].x, DesertLayout.Control[c].z), 60f, out _, out int ix); return Mathf.Max(ix, 0); }
            float Yaw(int t) { Vector2 d = DesertLayout.Track[Mathf.Min(t + 3, DesertLayout.Track.Length - 1)] - DesertLayout.Track[t]; return Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg; }
            void Behind(string name, int t, float back, float up, float pitch)
            {
                Vector2 p = DesertLayout.Track[t]; float yaw = Yaw(t);
                Vector3 q = new Vector3(p.x, DesertHeight.Height(p.x, p.y) + up, p.y) - Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * back;
                Shoot(outDir, name, q.x, q.y, q.z, yaw, pitch);
            }
            void Aerial(string name, int t, float up, float pitch, float yawOff)
            {
                Vector2 p = DesertLayout.Track[t];
                Shoot(outDir, name, p.x, DesertHeight.Height(p.x, p.y) + up, p.y, Yaw(t) + yawOff, pitch);
            }
            Behind("ext_canyon_exit", Ctl(20), 14f, 5f, 8f);
            Behind("ext_city_gate", ArcIdx(DesertLayout.TempleLedgeArc - 150f), 16f, 5f, 8f);
            Behind("gatefix_seat", ArcIdx(DesertLayout.TempleLedgeArc - 145f - 32f), 0f, 2.3f, 2f);   // GATEFIX: the driver's eye line approaching the gate on the centre line
            Behind("ext_city_avenue", Ctl(23) - 60, 14f, 4.5f, 7f);
            Behind("ext_city_temple_steps", ArcIdx(DesertLayout.TempleLedgeArc - 30f), 14f, 4f, 8f);
            Behind("ext_colossus_road", Ctl(23), 12f, 4f, -4f);
            Aerial("ext_colossus_aerial", Ctl(23), 130f, 38f, 0f);
            Aerial("ext_city_aerial_high", Ctl(23), 320f, 50f, 40f);
            Behind("ext_salt_entry", Ctl(26) - 25, 14f, 4.5f, 6f);
            Behind("ext_salt_drift_in", ArcIdx(DesertLayout.SaltDriftStart[0] + 60f), 16f, 5f, 9f);
            Behind("ext_wreck_field", Ctl(DesertLayout.WreckIndex) - 22, 12f, 4f, 6f);
            Aerial("ext_wreck_aerial", Ctl(DesertLayout.WreckIndex), 110f, 40f, 0f);
            GameObject extRoot = GameObject.Find("DesertExtend");   // collider + float/sink audit of every new set piece
            if (extRoot != null)
            {
                int noCol = 0, floating = 0, sunk = 0, total = 0;
                foreach (Transform t in extRoot.transform)
                {
                    total++;
                    var rs = t.GetComponentsInChildren<Renderer>(); if (rs.Length == 0) continue;
                    Bounds b = rs[0].bounds; foreach (Renderer r in rs) b.Encapsulate(r.bounds);
                    float gMin = Mathf.Min(DesertHeight.Height(b.min.x, b.min.z), DesertHeight.Height(b.max.x, b.max.z), DesertHeight.Height(b.center.x, b.center.z));
                    float gap = b.min.y - gMin; bool solid = b.size.y > 1.5f && t.GetComponentsInChildren<Collider>().Length == 0;
                    if (solid) noCol++; if (gap > 0.6f && Mathf.Abs(t.eulerAngles.x) < 1f) floating++; if (b.max.y < gMin + 0.3f) sunk++;
                    if (solid || gap > 0.6f) Debug.Log("[LOOK] extaudit " + t.name + " size=" + b.size + " gap=" + gap + " solidNoCollider=" + solid);
                }
                Debug.Log("[LOOK] extaudit total=" + total + " noCollider(h>1.5m)=" + noCol + " floating(>0.6m)=" + floating + " fullySunk=" + sunk);
            }
            GameObject colossus = GameObject.Find("Colossus");   // the half-buried statue stands ~60 m off the road: frame it directly from the road side
            if (colossus != null)
            {
                Bounds cb = new Bounds(colossus.transform.position, Vector3.zero);
                foreach (Renderer r in colossus.GetComponentsInChildren<Renderer>()) cb.Encapsulate(r.bounds);
                Debug.Log("[LOOK] colossus pos=" + colossus.transform.position + " bounds=" + cb.size + " minY=" + cb.min.y + " ground=" + DesertHeight.Height(cb.center.x, cb.center.z) + " yaw=" + colossus.transform.eulerAngles.y + " colliders=" + colossus.GetComponentsInChildren<Collider>().Length);
                DesertLayout.NearestTrack(new Vector2(cb.center.x, cb.center.z), 300f, out _, out int rti); Vector2 road = DesertLayout.Track[rti];
                Vector3 toC = new Vector3(cb.center.x - road.x, 0f, cb.center.z - road.y); Vector3 dir = toC.normalized;
                Vector3 camP = new Vector3(road.x, DesertHeight.Height(road.x, road.y) + 4f, road.y) - dir * 20f * 0f;
                Vector3 look = cb.center - camP; float yawC = Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg;
                Shoot(outDir, "ext_colossus_face", camP.x, camP.y, camP.z, yawC, 6f);
                Vector3 cam2 = cb.center + dir * 70f + Vector3.up * 25f; cam2.y = Mathf.Max(cam2.y, DesertHeight.Height(cam2.x, cam2.z) + 12f);
                Vector3 l2 = cb.center - cam2; Shoot(outDir, "ext_colossus_wide", cam2.x, cam2.y, cam2.z, Mathf.Atan2(l2.x, l2.z) * Mathf.Rad2Deg, 14f);
            }
            Transform cwS0 = FindInScene("CwSlab0"), cwS1 = FindInScene("CwSlab1"), cwG1 = FindInScene("CwGauge1"), cwB1 = FindInScene("CwBallast1");   // INTEG1: causeway stills
            if (cwS0 != null)
            {
                Vector3 fwd = cwS0.forward; fwd.y = 0f; fwd.Normalize(); float yawS = Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg;
                Vector3 a = cwS0.position - fwd * 30f; a.y = DesertHeight.Height(a.x, a.z) + 4.5f; Shoot(outDir, "ext_causeway_approach", a.x, a.y, a.z, yawS, 8f);
                Vector3 d = cwS0.position - fwd * 10f; d.y = cwS0.position.y + 3.5f; Shoot(outDir, "ext_causeway_deck", d.x, d.y, d.z, yawS, 7f);
                Vector3 hi = cwS1.position + Vector3.up * 70f - fwd * 30f; Shoot(outDir, "ext_causeway_aerial", hi.x, hi.y, hi.z, yawS, 48f);
            }
            var cwDev = UnityEngine.Object.FindFirstObjectByType<FragileCargo.FieldBuilding.CrumblingCauseway>();
            if (cwDev != null && cwS0 != null)
            {
                Vector3 fwd = cwS0.forward; fwd.y = 0f; fwd.Normalize(); float yawS = Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg;
                Vector3 q = cwS0.position - fwd * 20f; q.y = cwS0.position.y + 1.6f;
                cwDev.ForceState(1f, 0f); Shoot(outDir, "ext_causeway_sagged", q.x, q.y, q.z, yawS, 2f);
                cwDev.ForceState(0f, 1f); Shoot(outDir, "ext_causeway_levelled", q.x, q.y, q.z, yawS, 2f);
                cwDev.ForceState(1f, 0f);
            }
            if (cwS1 != null)
            {
                Vector3 fwd = cwS1.forward; fwd.y = 0f; fwd.Normalize(); Vector3 rt = Vector3.Cross(Vector3.up, fwd);
                Vector3 q = cwS1.position + rt * 11f + Vector3.up * 3f; Vector3 l = cwS1.position - q; Shoot(outDir, "ext_causeway_slab_close", q.x, q.y, q.z, Mathf.Atan2(l.x, l.z) * Mathf.Rad2Deg, 12f);
            }
            if (cwG1 != null)
            {
                Vector3 q = cwG1.position - cwG1.forward * 6f + Vector3.up * 2.2f; Vector3 l = cwG1.position + Vector3.up * 2f - q; Shoot(outDir, "ext_causeway_gauge", q.x, q.y, q.z, Mathf.Atan2(l.x, l.z) * Mathf.Rad2Deg, 4f);
                Vector3 q15 = cwG1.position - cwG1.forward * 15f + Vector3.up * 2.4f; Vector3 l15 = cwG1.position + Vector3.up * 2f - q15; Shoot(outDir, "ext_causeway_gauge_15m", q15.x, q15.y, q15.z, Mathf.Atan2(l15.x, l15.z) * Mathf.Rad2Deg, 2f);
            }
            Behind("ext_oasis_approach", Ctl(DesertLayout.DeliveryIndex) - 60, 14f, 4f, 8f);
        }

        /// <summary>Workstream B stills: the oasis from the road, from the pad and from above, and each camp from the road and from the side.</summary>
        private static void ShootOasisAndCamps(string outDir)
        {
            Vector2 d = new Vector2(DesertLayout.Delivery.x, DesertLayout.Delivery.z);
            int n = DesertLayout.Track.Length;
            Vector2 dir = (DesertLayout.Track[n - 1] - DesertLayout.Track[n - 9]).normalized;
            float yaw = Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg;
            Vector2 a = d - dir * 60f; Shoot(outDir, "oasis_approach", a.x, DesertHeight.Height(a.x, a.y) + 3.5f, a.y, yaw, 6f);
            Vector2 b = d - dir * 30f; Shoot(outDir, "oasis_gate", b.x, DesertHeight.Height(b.x, b.y) + 3f, b.y, yaw, 4f);
            Vector2 c = d + dir * 4f; Shoot(outDir, "oasis_pad_pool", c.x, DesertHeight.Height(c.x, c.y) + 3f, c.y, yaw, 10f);
            Vector2 e = d - dir * 25f; Shoot(outDir, "oasis_aerial", e.x, DesertHeight.Height(d.x, d.y) + 70f, e.y, yaw, 42f);
            Vector2 f = d + dir * 85f; Shoot(outDir, "oasis_back", f.x, DesertHeight.Height(f.x, f.y) + 6f, f.y, yaw + 180f, 8f);
            foreach (var ch in DesertChallenges.Shots) Shoot(outDir, ch.name, ch.pos.x, ch.pos.y, ch.pos.z, ch.yaw, 12f);
            for (int k = 0; k < DesertLayout.CheckpointIndex.Length; k++)
            {
                Vector3 cp = DesertLayout.Control[DesertLayout.CheckpointIndex[k]];
                DesertLayout.NearestTrack(new Vector2(cp.x, cp.z), 40f, out _, out int i);
                Vector2 t0 = DesertLayout.Track[Mathf.Max(i - 3, 0)], t1 = DesertLayout.Track[Mathf.Min(i + 3, n - 1)];
                Vector2 cd = (t1 - t0).normalized; float cy = Mathf.Atan2(cd.x, cd.y) * Mathf.Rad2Deg; Vector2 cc = new Vector2(cp.x, cp.z);
                Vector2 p1 = cc - cd * 45f; Shoot(outDir, "camp" + k + "_approach", p1.x, DesertHeight.Height(p1.x, p1.y) + 3.5f, p1.y, cy, 6f);
                Vector2 p2 = cc - cd * 22f; Shoot(outDir, "camp" + k + "_near", p2.x, DesertHeight.Height(p2.x, p2.y) + 3f, p2.y, cy, 7f);
                Vector2 p3 = cc + new Vector2(cd.y, -cd.x) * -45f - cd * 10f; Shoot(outDir, "camp" + k + "_side", p3.x, DesertHeight.Height(p3.x, p3.y) + 5f, p3.y, cy + 90f, 8f);
            }
        }

        /// <summary>Desert pose file lines: "name tIDX back up pitch [yawOff]" (behind track point IDX) or "name x y z yaw pitch" (absolute).</summary>
        private static void ShootDesertPoses(string poses, string outDir)
        {
            if (string.IsNullOrEmpty(poses) || !File.Exists(poses)) return;
            foreach (string raw in File.ReadAllLines(poses))
            {
                string line = raw.Trim(); if (line.Length == 0 || line[0] == '#') continue;
                string[] t = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                if (t.Length >= 5 && t[1][0] == 't')
                {
                    int i = Mathf.Clamp(int.Parse(t[1].TrimStart('t', '+')) + (t[1].StartsWith("t+") ? DesertLayout.SpiralCount : 0), 0, DesertLayout.Track.Length - 4);
                    Vector2 d = DesertLayout.Track[i + 3] - DesertLayout.Track[i]; float yaw = Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg + (t.Length > 5 ? F(t[5]) : 0f);
                    Vector2 p0 = DesertLayout.Track[i]; float back = F(t[2]);
                    Vector3 q = new Vector3(p0.x, (i < DesertLayout.SpiralCount ? DesertLayout.TrackElev[i] : DesertHeight.Height(p0.x, p0.y)) + F(t[3]), p0.y) - Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * back;
                    Debug.Log("[LOOK] pose " + t[0] + " at " + q + " yaw " + yaw);
                    Shoot(outDir, t[0], q.x, q.y, q.z, yaw, F(t[4]));
                }
                else if (t.Length >= 6) Shoot(outDir, t[0], F(t[1]), F(t[2]), F(t[3]), F(t[4]), F(t[5]));
            }
        }

        private static void ShootAll(string poses, string outDir)
        {
            if (string.IsNullOrEmpty(poses) || !File.Exists(poses)) return;
            foreach (string raw in File.ReadAllLines(poses))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line[0] == '#') continue;
                string[] t = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                if (t.Length < 6) continue;
                Shoot(outDir, t[0], F(t[1]), F(t[2]), F(t[3]), F(t[4]), F(t[5]));
            }
        }

        /// <summary>Ray-casts down every ~12 m along the track: a missing collider (the terrain-physics bug) shows up here in seconds.</summary>
        private static void GroundCheck(Vector2[] track)
        {
            Physics.SyncTransforms();
            int missing = 0, total = 0;
            float worstY = 0f;
            for (int i = 0; i + 1 < track.Length; i++)
            {
                float len = Vector2.Distance(track[i], track[i + 1]);
                int steps = Mathf.Max(1, Mathf.CeilToInt(len / 12f));
                for (int s = 0; s < steps; s++)
                {
                    Vector2 p = Vector2.Lerp(track[i], track[i + 1], s / (float)steps);
                    total++;
                    if (!Physics.Raycast(new Vector3(p.x, 200f, p.y), Vector3.down, out RaycastHit hit, 300f)) { missing++; Debug.Log("[LOOK] NO GROUND at x=" + p.x + " z=" + p.y); }
                    else if (Mathf.Abs(hit.point.y) > Mathf.Abs(worstY)) worstY = hit.point.y;
                }
            }
            int huge = 0;
            foreach (Collider c in UnityEngine.Object.FindObjectsByType<Collider>(FindObjectsSortMode.None))
            {
                if (c is TerrainCollider) continue;
                Vector3 sz = c.bounds.size;
                if (Mathf.Max(sz.x, Mathf.Max(sz.y, sz.z)) > 60f && c.gameObject.name != "BargeBuffer") { huge++; Debug.Log("[LOOK] HUGE COLLIDER " + c.gameObject.name + " size " + sz); }
            }
            Debug.Log("[LOOK] hugeColliders=" + huge);
            Debug.Log("[LOOK] groundcheck " + (missing == 0 ? "OK" : "FAILED") + ": " + (total - missing) + "/" + total + " track samples have ground, worst |y|=" + worstY.ToString("0.00", CultureInfo.InvariantCulture));
        }

        private static float _fovOverride;

        /// <summary>Lane GLARE: cockpit view from the bus DriverEye (args -glareoff x,y,z  -glarefov F) in desert sun, plus oasis pond stills.</summary>
        private static void ShootGlare(string outDir, string[] args)
        {
            string offS = Arg(args, "-glareoff") ?? "0.12,0.04,-0.22"; string fovS = Arg(args, "-glarefov") ?? "82";
            string[] o = offS.Split(','); var off = new Vector3(float.Parse(o[0], CultureInfo.InvariantCulture), float.Parse(o[1], CultureInfo.InvariantCulture), float.Parse(o[2], CultureInfo.InvariantCulture));
            Vector3 at = DesertLayout.Control[1]; Vector3 d = DesertLayout.Control[2] - DesertLayout.Control[1]; Vector2 dir = new Vector2(d.x, d.z).normalized;
            float yaw = Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg;
            var car = new GameObject("LookCar"); car.transform.position = new Vector3(at.x, DesertHeight.Height(at.x, at.z) + 0.1f, at.z); car.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            var art = car.AddComponent<FragileCargo.Game.Art.CarBodyArt>(); art.Build();
            Vector3 eye = art.DriverEye.position + car.transform.rotation * off;
            _fovOverride = float.Parse(fovS, CultureInfo.InvariantCulture);
            Shoot(outDir, "cockpit", eye.x, eye.y, eye.z, yaw, 5f);
            Shoot(outDir, "cockpit_left", eye.x, eye.y, eye.z, yaw - 35f, 5f);
            _fovOverride = 0f;
            Vector2 pc = DesertOasis.PondCenter; float wy = DesertOasis.PondWaterY; Vector2 dd = DesertOasis.PlaceDir();
            Shoot(outDir, "pond_a", pc.x - dd.x * 34f, wy + 5.5f, pc.y - dd.y * 34f, Mathf.Atan2(dd.x, dd.y) * Mathf.Rad2Deg, 11f);
            Shoot(outDir, "pond_b", pc.x + dd.y * 30f, wy + 3.2f, pc.y - dd.x * 30f, Mathf.Atan2(-dd.y, dd.x) * Mathf.Rad2Deg, 9f);
            Shoot(outDir, "pond_c_close", pc.x - dd.x * 17f, wy + 1.8f, pc.y - dd.y * 17f, Mathf.Atan2(dd.x, dd.y) * Mathf.Rad2Deg, 7f);
        }

        /// <summary>Lane REGION-A: driver-height road-eye shots at fixed route arcs (looking along travel) plus a few aerials.</summary>
        private static void ShootRegionA(string outDir)
        {
            void Eye(string name, float arc, float back, float yawOff = 0f, float up = 3.2f, float pitch = 2f)
            {
                var f = CanyonSetPieces.At(arc - back); float yaw = Mathf.Atan2(f.D.x, f.D.y) * Mathf.Rad2Deg + yawOff;
                Shoot(outDir, name, f.P.x, DesertHeight.Height(f.P.x, f.P.y) + up, f.P.y, yaw, pitch);
            }
            void Air(string name, float arc, float lat, float high, float pitch)
            {
                var f = CanyonSetPieces.At(arc); Vector2 p = f.P + f.R * lat; Vector2 d = f.P - p;
                Shoot(outDir, name, p.x, DesertHeight.Height(p.x, p.y) + high, p.y, Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg, pitch);
            }
            float s0 = DesertRegionA.SaltA + 60f;
            Eye("ra_01_salt", s0 + 120f, 0f); Eye("ra_02_salt_mid", s0 + 200f, 0f, 25f); Eye("ra_03_volcanic", DesertRegionA.VolcA + 20f, 0f, -35f);
            Eye("ra_03b_volcanic_ahead", DesertRegionA.VolcB - 20f, 0f); Eye("ra_04_sandwalls", DesertRegionA.WallA + 50f, 0f);
            Eye("ra_05_sandwalls_end", DesertRegionA.WallB - 10f, 0f); Eye("ra_06_crest_approach", DesertRegionA.CrestA + 30f, 0f, 0f, 3.2f, 1f);
            Eye("ra_07_crest_view", (DesertRegionA.CrestA + DesertRegionA.CrestB) * 0.5f, 0f, 55f, 3.2f, 6f);
            Eye("ra_08_fins", DesertRegionA.FinA + 5f, 0f); Eye("ra_09_fins_in", DesertRegionA.FinA + 55f, 0f);
            Eye("ra_10_arch_far", DesertRegionA.ArchS - 70f, 0f); Eye("ra_11_arch_near", DesertRegionA.ArchS - 28f, 0f);
            Eye("ra_12_hoodoos", DesertRegionA.HoodooA + 20f, 0f, 30f); Eye("ra_13_hoodoos2", DesertRegionA.HoodooA + 45f, 0f, -30f);
            Air("ra_a1_salt", s0 + 80f, 230f, 90f, 22f); Air("ra_a2_cone", DesertRegionA.VolcA + 80f, 320f, 130f, 18f);
            Air("ra_a3_crest", (DesertRegionA.CrestA + DesertRegionA.CrestB) * 0.5f, 260f, 80f, 14f); Air("ra_a4_fins_arch", DesertRegionA.FinB + 20f, 220f, 90f, 20f);
        }

        private static bool _warmedUp;
        internal static void Shoot(string dir, string name, float x, float y, float z, float yaw, float pitch)
        {
            string hzOnly = Environment.GetEnvironmentVariable("HZ_ONLY"); if (hzOnly != null && Array.IndexOf(hzOnly.Split(','), name) < 0) return;
            FragileCargo.Game.WaterDepthRequest.Acquire(); // balanced by the Release below
            try { File.AppendAllText("Logs/poses_stretch.txt", name + " " + x.ToString("F2") + " " + y.ToString("F2") + " " + z.ToString("F2") + " " + yaw.ToString("F2") + " " + pitch.ToString("F2") + "\n"); } catch { }
            var go = new GameObject("LookCam");
            var cam = go.AddComponent<Camera>();
            FragileCargo.Game.WaterDepthRequest.Ensure(cam);
            cam.fieldOfView = _fovOverride > 0f ? _fovOverride : 60f;
            cam.farClipPlane = Environment.GetEnvironmentVariable("HZ_FAR") != null ? float.Parse(Environment.GetEnvironmentVariable("HZ_FAR")) : 1500f;
            cam.clearFlags = CameraClearFlags.Skybox;
            go.transform.SetPositionAndRotation(new Vector3(x, y, z), Quaternion.Euler(pitch, yaw, 0f));
            if (CameraInsideSolid(new Vector3(x, y, z), out string insideWhat))   // MAINCHECK5: a camera that starts inside a solid renders a flat wall and hides real defects
            {
                Debug.LogError("[LOOK] INSIDE-GEOMETRY pose " + name + " camera at " + new Vector3(x, y, z) + " is inside " + insideWhat + "; the still is not evidence");
                File.WriteAllText(Path.Combine(dir, name + ".INSIDE.txt"), insideWhat);
                if (Environment.GetEnvironmentVariable("LOOK_FAIL_INSIDE") != "0" && !LegacyInside.Contains(name))
                {
                    _insideFailures++; _insideNames.Add(name);
                    UnityEngine.Object.DestroyImmediate(go); FragileCargo.Game.WaterDepthRequest.Release(); return;
                }
            }
            if (Environment.GetEnvironmentVariable("LOOK_DIAG") == "1")   // what is within 14 m of the camera, and the first thing the view ray hits
            {
                Vector3 cp = new Vector3(x, y, z);
                if (Physics.Raycast(cp, Quaternion.Euler(pitch, yaw, 0f) * Vector3.forward, out RaycastHit rh, 200f, ~0, QueryTriggerInteraction.Ignore)) Debug.Log("[LOOK] diag ray " + name + " hits " + rh.collider.name + " (" + (rh.collider.transform.parent ? rh.collider.transform.parent.name : "-") + ") at " + rh.distance.ToString("F1") + " m pos=" + cp);
                foreach (var r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                {
                    if (r.bounds.SqrDistance(cp) > 14f * 14f) continue;
                    Debug.Log("[LOOK] diag near " + name + ": " + r.gameObject.name + " parent=" + (r.transform.parent ? r.transform.parent.name : "-") + " mat=" + (r.sharedMaterial ? r.sharedMaterial.name : "null") + " bounds=" + r.bounds.size + " centre=" + r.bounds.center + " colliders=" + r.GetComponentsInChildren<Collider>().Length + " contains=" + r.bounds.Contains(cp));
                }
            }
            var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            foreach (var w in UnityEngine.Object.FindObjectsByType<FragileCargo.Game.WaterReflection>(FindObjectsSortMode.None)) w.Prepare();
            foreach (var w in UnityEngine.Object.FindObjectsByType<FragileCargo.Game.Art.RiverWater>(FindObjectsSortMode.None)) w.Prepare();
            FragileCargo.Game.WaterReflection.RenderMirrorsFor(cam);
            // Poses named *splash*: a car-speed splash burst 14 m ahead of the camera on the water, so the wake and spray can be judged without driving.
            GameObject splash = null;
            if (name.Contains("splash"))
            {
                Vector3 fwd = go.transform.forward;
                fwd.y = 0f;
                fwd.Normalize();
                Vector3 at = new Vector3(x, FragileCargo.Core.Level.AmazonLayout.WaterY, z) + fwd * 14f;
                splash = FragileCargo.Game.WaterSplash.DebugBurst(at, Quaternion.Euler(0f, 60f, 0f) * fwd, 12f);
            }

            if (name.Contains("ident"))
            {
                var sh = UnityEditor.AssetDatabase.LoadAssetAtPath<Shader>("Assets/_Project/Art/Terrain/Shaders/PBR/TerrainPBR.shader"); Debug.Log("[LOOK] fillzones=" + UnityEngine.Object.FindObjectsByType<FragileCargo.Game.Art.CampFillZone>(FindObjectsSortMode.None).Length + " cnt=" + Shader.GetGlobalFloat("_FcFillCount")); Debug.Log("[LOOK] shadermsg sh=" + sh + " supported=" + (sh != null && sh.isSupported));
                if (sh != null) foreach (var m in UnityEditor.ShaderUtil.GetShaderMessages(sh)) Debug.Log("[LOOK] shadermsg " + m.severity + " " + m.file + ":" + m.line + " " + m.message + " | " + m.messageDetails);
                Vector3 c0 = go.transform.position + go.transform.forward * 30f;
                foreach (var r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                {
                    if (r.bounds.SqrDistance(c0) > 20f * 20f || r.bounds.size.magnitude < 12f) continue;
                    Debug.Log("[LOOK] ident " + r.GetType().Name + " " + r.gameObject.name + " parent=" + (r.transform.parent ? r.transform.parent.name : "-") + " mat=" + (r.sharedMaterial ? r.sharedMaterial.name + "/" + r.sharedMaterial.shader.name : "null") + " size=" + r.bounds.size);
                }
            }
            var hzOff = new System.Collections.Generic.List<Renderer>();   // HORIZON bisect: HZ_HIDE=substr,substr disables matching renderers/terrains for this shot
            string hzHide = Environment.GetEnvironmentVariable("HZ_HIDE");
            if (hzHide != null) foreach (var r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None)) foreach (string k in hzHide.Split(',')) if (r.enabled && r.gameObject.name.Contains(k)) { r.enabled = false; hzOff.Add(r); break; }
            Renderer hid = null;
            if (name.Contains("hidecliff")) { var g = GameObject.Find("CliffWalls"); if (g) { hid = g.GetComponent<Renderer>(); hid.enabled = false; } }
            // MAGENTA: the very first render of an Editor session draws the far desert water error-pink (1360 px in pyr_start; the same pose is clean on the second render). It is a first-frame
            // GPU-resource artefact (not a missing shader: no unsupported/null shader in the scene, every variant exists, sync compile does not change it), so throw one frame away.
            if (!_warmedUp) { _warmedUp = true; cam.Render(); }
            cam.Render();
            if (hid != null) hid.enabled = true;
            foreach (var r in hzOff) r.enabled = true;
            if (splash != null) UnityEngine.Object.DestroyImmediate(splash);
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
            RenderTexture.active = null;
            UnityEngine.Object.DestroyImmediate(tex);
            UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(go);
            FragileCargo.Game.WaterDepthRequest.Release();
            Debug.Log("[LOOK] shot " + name);
        }

        /// <summary>True when a point sits inside a non-trigger collider (0.25 m sphere) or inside a large solid renderer's bounds.</summary>
        internal static bool CameraInsideSolid(Vector3 p, out string what)
        {
            Physics.SyncTransforms();
            what = null;
            var hits = Physics.OverlapSphere(p, 0.25f, ~0, QueryTriggerInteraction.Ignore);
            if (hits.Length > 0) { what = hits[0].name + (hits[0].transform.parent ? " (under " + hits[0].transform.parent.name + ")" : ""); return true; }
            // Terrain: a camera below the heightfield is also inside geometry.
            foreach (var t in Terrain.activeTerrains)
            {
                float h = t.SampleHeight(p) + t.transform.position.y;
                if (p.y < h - 0.05f && t.terrainData != null) { what = "Terrain " + t.name + " (height " + h.ToString("F1") + ")"; return true; }
            }
            return false;
        }

        private static float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);

        private static string Arg(string[] args, string key)
        {
            for (int i = 0; i + 1 < args.Length; i++) if (args[i] == key) return args[i + 1];
            return null;
        }
    }
}
