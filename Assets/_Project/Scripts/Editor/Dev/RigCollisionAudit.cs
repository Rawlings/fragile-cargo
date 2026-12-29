using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// Rig collision-fidelity audit (python3 Tools/rig_audit.py): instantiates the REAL bus / trailer / crate prefabs with their art built (the way the scene does),
    /// lists every collider's world bounds against the visual's, and sweeps a CharacterController-sized capsule (radius 0.3, height 1.75, the player prefab values) at the
    /// rig from the four sides at three heights. A lateral position where the capsule passes into the VISIBLE mesh by more than <see cref="PassDepth"/> (or through
    /// it) is a gap. Output Logs/rigcollision.txt (+ rigcollision.json header). Optional wireframe stills with RunShots (needs graphics: not -nographics).
    /// Editor-only, reads prefabs, writes only Logs/.
    /// </summary>
    public static class RigCollisionAudit
    {
        public const float Radius = 0.3f, Height = 1.75f, Step = 0.1f, PassDepth = 0.2f, Start = 8f, CapsuleWidth = 0.6f;
        private const int ProxyLayer = 29;
        /// <summary>What the player's capsule sees: everything except the visual proxies and the crate cage (its own layer, ignored by the player layer).</summary>
        private static readonly int PlayerMask = ~((1 << ProxyLayer) | (1 << FragileCargo.Core.RigLayers.Cage));
        private static readonly float[] BottomsGround = { 0.05f, 0.9f };
        private static string F(float v) => v.ToString("0.00", CultureInfo.InvariantCulture);
        private static string V(Vector3 v) => "(" + F(v.x) + "," + F(v.y) + "," + F(v.z) + ")";

        public struct SideResult { public string Side; public string Height; public int Samples, Pass, Inside, Wall; public float MaxGapRun, MaxDepth; public int WideRuns; }

        public sealed class RigResult
        {
            public string Name; public readonly List<SideResult> Sides = new List<SideResult>(); public readonly List<string> Colliders = new List<string>(); public readonly List<string> Notes = new List<string>();
            public int TotalGapSamples; public int WideGapRuns; public int NoColliderUnderVisual; public int DeckWideRuns; public int ColliderAboveVisual; public float PlayerTopAboveVisual;
        }

        [MenuItem("Fragile Cargo/Dev/Rig Collision Audit")]
        public static void Run()
        {
            var sb = new StringBuilder();
            var results = new List<RigResult>();
            foreach (var (label, path) in Rigs())
            {
                RigResult r = AuditPrefab(label, path);
                if (r != null) results.Add(r);
            }

            int gaps = 0, wide = 0;
            foreach (RigResult r in results) { gaps += r.TotalGapSamples; wide += r.WideGapRuns; }
            sb.AppendLine("RIGCOLLISION gapSamples " + gaps + " wideRuns(>" + F(CapsuleWidth) + "m) " + wide);
            foreach (RigResult r in results)
            {
                sb.AppendLine();
                sb.AppendLine("== " + r.Name + " gapSamples " + r.TotalGapSamples + " wideRuns " + r.WideGapRuns + " (deck-height wideRuns, informational: " + r.DeckWideRuns + ")");
                foreach (string n in r.Notes) sb.AppendLine("  note: " + n);
                foreach (SideResult s in r.Sides)
                    sb.AppendLine(string.Format("  side {0,-5} {1,-8} samples {2,3} pass {3,3} inside {4,3} wall {5,3} maxGapRun {6}m maxDepth {7}m wideRuns {8}", s.Side, s.Height, s.Samples, s.Pass, s.Inside, s.Wall, F(s.MaxGapRun), F(s.MaxDepth), s.WideRuns));
                sb.AppendLine("  colliders:");
                foreach (string c in r.Colliders) sb.AppendLine("    " + c);
            }

            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/rigcollision.txt", sb.ToString());
            UnityEngine.Debug.Log(sb.ToString());
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        private static IEnumerable<(string, string)> Rigs()
        {
            yield return ("Trailer", "Assets/_Project/Prefabs/Vehicles/NetworkedGreyboxTrailer.prefab");
            yield return ("Bus", "Assets/_Project/Prefabs/Vehicles/NetworkedGreyboxCar.prefab");
        }

        /// <summary>Instantiates the prefab in a fresh scene and builds its art (Awake does not run in edit mode).</summary>
        internal static GameObject Spawn(string path)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null) return null;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            foreach (var m in go.GetComponentsInChildren<FragileCargo.Game.Art.OwnCargoModels>(true)) m.Register();
            foreach (var a in go.GetComponentsInChildren<FragileCargo.Game.Art.TrailerBodyArt>(true)) a.Build();
            foreach (var a in go.GetComponentsInChildren<FragileCargo.Game.Art.CarBodyArt>(true)) a.Build();
            foreach (var a in go.GetComponentsInChildren<FragileCargo.Game.Art.CrateArt>(true)) a.Build();
            Physics.SyncTransforms();
            return go;
        }

        public static RigResult AuditPrefab(string label, string path)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            GameObject rig = Spawn(path);
            if (rig == null) return null;
            var res = new RigResult { Name = label };

            // Real colliders (everything physical on the rig, enabled or not: the vehicle toggles Stand* off only while it computes mass).
            Bounds real = default; bool haveReal = false;
            foreach (Collider c in rig.GetComponentsInChildren<Collider>(true))
            {
                Bounds b = c.bounds;
                res.Colliders.Add(string.Format("{0,-18} {1} centre {2} size {3} {4}", c.name, c.GetType().Name.Replace("Collider", ""), V(b.center), V(b.size), c.enabled ? "" : "DISABLED") + (c.isTrigger ? " TRIGGER" : ""));
                if (!c.enabled || c.isTrigger || c.gameObject.layer == FragileCargo.Core.RigLayers.Cage) continue;   // the cage is cargo-only (the player ignores its layer)
                if (!haveReal) { real = b; haveReal = true; } else real.Encapsulate(b);
            }

            // Visual proxies: one MeshCollider per visible mesh, on a private layer, so rays measure the model that is DRAWN.
            var proxyRoot = new GameObject("VisualProxy");
            Bounds vis = default; bool haveVis = false;
            foreach (MeshRenderer mr in rig.GetComponentsInChildren<MeshRenderer>(false))
            {
                if (!mr.enabled || !mr.gameObject.activeInHierarchy) continue;
                MeshFilter mf = mr.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null || mf.sharedMesh.vertexCount < 3) continue;
                string n = mr.name.ToLowerInvariant();
                if (n.Contains("shadow") || n.Contains("glass") || n.Contains("light") || n.Contains("lamp")) continue;
                var p = new GameObject("P_" + mr.name) { layer = ProxyLayer };
                p.transform.SetParent(proxyRoot.transform, false);
                p.transform.SetPositionAndRotation(mr.transform.position, mr.transform.rotation);
                p.transform.localScale = mr.transform.lossyScale;
                var mc = p.AddComponent<MeshCollider>(); mc.sharedMesh = mf.sharedMesh;
                if (!haveVis) { vis = mr.bounds; haveVis = true; } else vis.Encapsulate(mr.bounds);
            }

            Physics.SyncTransforms();
            foreach (MeshRenderer mr in rig.GetComponentsInChildren<MeshRenderer>(false))
                foreach (Material m in mr.sharedMaterials)
                    if (m != null && (m.name.Contains("tail lamp") || m.name.Contains("indicator"))) UnityEngine.Debug.Log("[RIGLAMP] " + label + " " + mr.name + " mat " + m.name + " bounds centre " + V(mr.bounds.center) + " parentChain " + mr.transform.parent.name);
            foreach (float zz in new[] { -3.3f, -2.9f, 2.5f, 2.9f, 3.3f, -3.45f, 3.45f })
                UnityEngine.Debug.Log("[RIGZ] " + label + " z " + zz + " x0 down-ray hit y " + (Physics.Raycast(new Vector3(0f, 6f, zz), Vector3.down, out RaycastHit hz, 12f, 1 << ProxyLayer) ? F(hz.point.y) : "none") + "; x0.9 " + (Physics.Raycast(new Vector3(0.9f, 6f, zz), Vector3.down, out RaycastHit hz2, 12f, 1 << ProxyLayer) ? F(hz2.point.y) : "none"));
            if (label == "Bus" || label == "Trailer")
                foreach (int dz in new[] { 1, -1 })
                    for (float y = groundY0(rig) - 0.5f; y <= groundY0(rig) + 1.6f; y += 0.25f)
                    {
                        var line = new System.Text.StringBuilder();
                        for (float x = -1.6f; x <= 1.61f; x += 0.4f)
                        {
                            Vector3 o = new Vector3(x, y, dz * 7f);
                            bool hv = Physics.Raycast(o, Vector3.back * dz, out RaycastHit a, 14f, 1 << ProxyLayer), hr = Physics.Raycast(o, Vector3.back * dz, out RaycastHit b, 14f, ~(1 << ProxyLayer));
                            line.Append(" " + (hv ? F(a.point.z) : " -- ") + "/" + (hr ? F(b.point.z) : " -- "));
                        }
                        UnityEngine.Debug.Log("[RIGPROF] " + label + (dz > 0 ? " front" : " rear ") + " y " + F(y) + line);
                    }
            float groundY = GroundY(rig);
            res.Notes.Add("ground y " + F(groundY) + "; visual bounds " + (haveVis ? V(vis.min) + ".." + V(vis.max) : "NONE") + "; collider bounds " + (haveReal ? V(real.min) + ".." + V(real.max) : "NONE"));
            if (haveVis && haveReal)
            {
                res.PlayerTopAboveVisual = real.max.y - vis.max.y;
                res.Notes.Add("visual - collider overhang (m) front/rear/left/right/top: " + F(vis.max.z - real.max.z) + "/" + F(real.min.z - vis.min.z) + "/" + F(real.min.x - vis.min.x) + "/" + F(vis.max.x - real.max.x) + "/" + F(vis.max.y - real.max.y));
                DeckNote(res, rig);
            }

            if (haveVis)
            {
                float deckY = DeckTop(vis, rig);
                var bottoms = new List<(string, float)>();
                foreach (float b in BottomsGround) bottoms.Add((b <= 0.1f ? "ground" : "knee", groundY + b));
                if (label == "Trailer") bottoms.Add(("deck", deckY + 0.05f));
                Vector3 centre = vis.center;
                (string, Vector3)[] sides = { ("front", Vector3.back), ("rear", Vector3.forward), ("left", Vector3.right), ("right", Vector3.left) };
                foreach (var (sname, dir) in sides)
                    foreach (var (hname, bottom) in bottoms)
                        res.Sides.Add(Sweep(sname, hname, dir, bottom, vis, centre));
                foreach (SideResult s in res.Sides) { if (s.Height == "deck") { res.DeckWideRuns += s.WideRuns; continue; } res.TotalGapSamples += s.Pass + s.Inside; res.WideGapRuns += s.WideRuns; }   // deck-standing sweeps are reported only: the deck is not reachable on foot (cage)
            }

            Object.DestroyImmediate(proxyRoot);
            Object.DestroyImmediate(rig);
            return res;
        }

        private static float GroundY(GameObject rig)
        {
            Transform art = rig.transform.Find("Graphics/TrailerArt") ?? rig.transform.Find("Graphics/CarArt") ?? rig.transform.Find("CarArt");
            if (art != null) return art.position.y;
            return rig.GetComponentInChildren<Collider>() != null ? rig.GetComponentInChildren<Collider>().bounds.min.y : 0f;
        }

        /// <summary>Highest visual surface in the middle of the deck (downward ray on the proxy layer), skipping the cargo.</summary>
        private static float DeckTop(Bounds vis, GameObject rig)
        {
            var o = new Vector3(vis.center.x, vis.max.y + 1f, vis.center.z - 0.8f);
            if (Physics.Raycast(o, Vector3.down, out RaycastHit h, 10f, 1 << ProxyLayer)) return h.point.y;
            return vis.min.y + 1.2f;
        }

        private static void DeckNote(RigResult res, GameObject rig)
        {
            // Walkable surface check: a downward capsule-free ray grid over the visual footprint; compare visual top vs collider top.
            Bounds b = default; bool have = false;
            foreach (Collider c in rig.GetComponentsInChildren<Collider>(true)) { if (!c.enabled) continue; if (!have) { b = c.bounds; have = true; } else b.Encapsulate(c.bounds); }
            if (!have) return;
            int n = 0, high = 0, low = 0, none = 0, cageHigh = 0, over15 = 0; var byName = new Dictionary<string, int>(); float worst = 0f;
            for (float x = b.min.x + 0.1f; x < b.max.x; x += 0.2f)
                for (float z = b.min.z - 1.5f; z < b.max.z + 1.5f; z += 0.2f)
                {
                    var o = new Vector3(x, b.max.y + 3f, z);
                    bool v = Physics.Raycast(o, Vector3.down, out RaycastHit hv, 20f, 1 << ProxyLayer);
                    bool r = Physics.Raycast(o, Vector3.down, out RaycastHit hr, 20f, PlayerMask);
                    bool rc = Physics.Raycast(o, Vector3.down, out RaycastHit hc, 20f, ~(1 << ProxyLayer));
                    if (v && rc && hc.point.y - hv.point.y > 0.12f && hv.point.y >= GroundYOf(rig) + 0.5f && hc.collider.gameObject.layer == FragileCargo.Core.RigLayers.Cage) cageHigh++;
                    if (!v) continue;
                    if (hv.point.y < GroundYOf(rig) + 0.5f) continue;   // wheels/ground-level bits are not deck
                    n++;
                    if (!r) { none++; continue; }
                    float d = hr.point.y - hv.point.y;
                    if (d > 0.12f) { high++; byName.TryGetValue(hr.collider.name, out int cn); byName[hr.collider.name] = cn + 1; if (d > 0.15f) over15++; } else if (d < -0.12f) low++;
                    if (Mathf.Abs(d) > Mathf.Abs(worst)) worst = d;
                }
            res.NoColliderUnderVisual = none; res.ColliderAboveVisual = over15;
            res.Notes.Add("player-visible colliders more than 0.15 m above the drawn surface: " + over15 + " cells; by collider: " + string.Join(", ", System.Linq.Enumerable.Select(byName, kv => kv.Key + " " + kv.Value)));
            res.Notes.Add(string.Format("top-down grid over visible surfaces above 0.5 m: {0} cells; collider ABOVE visual by >0.12 m: {1}; BELOW visual by >0.12 m (stand in the mesh): {2}; no collider under visual: {3}; worst dy {4}; (cells above only because of the named crate cage, a cargo-only layer the player ignores: {5})", n, high, low, none, F(worst), cageHigh));
        }

        private static float groundY0(GameObject rig) => GroundY(rig);
        private static float GroundYOf(GameObject rig) => GroundY(rig);

        private static SideResult Sweep(string side, string hname, Vector3 dir, float bottom, Bounds vis, Vector3 centre)
        {
            bool alongZ = Mathf.Abs(dir.z) > 0.5f;
            float lo = alongZ ? vis.min.x : vis.min.z, hi = alongZ ? vis.max.x : vis.max.z;
            var res = new SideResult { Side = side, Height = hname };
            int run = 0; var wide = 0;
            for (float u = lo + 0.02f; u <= hi; u += Step)
            {
                Vector3 lat = alongZ ? new Vector3(u, 0f, 0f) : new Vector3(0f, 0f, u);
                Vector3 axisPos = new Vector3(centre.x, 0f, centre.z); axisPos -= dir * Start;
                Vector3 startPos = lat + (alongZ ? new Vector3(0f, 0f, axisPos.z) : new Vector3(axisPos.x, 0f, 0f));
                // visual: earliest hit of rays at several heights along the capsule's centre line
                float tv = float.MaxValue;
                for (float y = bottom + 0.1f; y <= bottom + Height - 0.05f; y += 0.15f)
                {
                    var o = new Vector3(startPos.x, y, startPos.z);
                    if (Physics.Raycast(o, dir, out RaycastHit hv, Start * 2.5f, 1 << ProxyLayer) && hv.distance < tv) tv = hv.distance;
                }

                if (tv == float.MaxValue) continue;   // nothing visible in this column
                res.Samples++;
                Vector3 p0 = new Vector3(startPos.x, bottom + Radius, startPos.z), p1 = new Vector3(startPos.x, bottom + Height - Radius, startPos.z);
                float tr = Physics.CapsuleCast(p0, p1, Radius, dir, out RaycastHit hr, Start * 2.5f, PlayerMask, QueryTriggerInteraction.Ignore) ? hr.distance : float.MaxValue;
                if (System.Environment.GetEnvironmentVariable("RIGAUDIT_VERBOSE") == "1" && Mathf.Abs(u - (lo + hi) * 0.5f) < 0.06f) UnityEngine.Debug.Log("[RIGV] " + side + " " + hname + " u " + F(u) + " tv " + F(tv) + " tr " + (tr == float.MaxValue ? "none" : F(tr)) + " visualHitAxis " + F(Start - tv) + " capsuleCentreStopAxis " + (tr == float.MaxValue ? "none" : F(Start - tr)));
                float visStop = tv - Radius;                 // where the capsule centre would stop if the drawn mesh were solid
                float depth = tr == float.MaxValue ? Start * 2.5f : tr - visStop;
                bool pass = tr == float.MaxValue, inside = !pass && depth > PassDepth, wall = !pass && depth < -0.35f;
                if (pass) res.Pass++; else if (inside) res.Inside++; else if (wall) res.Wall++;
                if (depth > res.MaxDepth) res.MaxDepth = Mathf.Min(depth, 9.9f);
                if (pass || inside) run++;
                else
                {
                    if (run * Step > res.MaxGapRun) res.MaxGapRun = run * Step;
                    if (run * Step > CapsuleWidth) wide++;
                    run = 0;
                }
            }

            if (run * Step > res.MaxGapRun) res.MaxGapRun = run * Step;
            if (run * Step > CapsuleWidth) wide++;
            res.WideRuns = wide;
            return res;
        }

        // ---- wireframe stills -------------------------------------------------------------------------------------------------------------------------------------

        /// <summary>Six-angle stills of each rig with every box collider drawn as a coloured frame (needs graphics: run without -nographics, hidden). Logs/rigshots/*.png.</summary>
        public static void RunShots()
        {
            Directory.CreateDirectory("Logs/rigshots");
            foreach (var (label, path) in Rigs())
            {
                EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
                GameObject rig = Spawn(path);
                if (rig == null) continue;
                var wire = new GameObject("Wire");
                var mat = new Material(Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default"));
                Bounds all = default; bool have = false;
                foreach (Collider c in rig.GetComponentsInChildren<Collider>(true))
                {
                    if (c.isTrigger) continue;
                    Color col = c.name.StartsWith("StandCage") ? new Color(1f, 0.2f, 0.9f) : c.name.StartsWith("Stand") ? new Color(0.1f, 0.9f, 1f) : new Color(1f, 0.9f, 0.1f);
                    if (c is BoxCollider bc) DrawBox(wire.transform, bc, col, mat);
                    UnityEngine.Debug.Log("[RIGSHOT] " + label + " " + c.name + " bounds " + V(c.bounds.min) + ".." + V(c.bounds.max) + " rigRot " + rig.transform.rotation.eulerAngles + " pos " + V(rig.transform.position) + " scale " + V(rig.transform.lossyScale));
                    if (!have) { all = c.bounds; have = true; } else all.Encapsulate(c.bounds);
                }

                Bounds vb = default; bool hv = false;
                foreach (MeshRenderer mr in rig.GetComponentsInChildren<MeshRenderer>(false)) { if (!mr.enabled) continue; if (!hv) { vb = mr.bounds; hv = true; } else vb.Encapsulate(mr.bounds); }
                if (hv) { var vgo = new GameObject("VisBounds", typeof(BoxCollider)); vgo.transform.position = vb.center; var vbc = vgo.GetComponent<BoxCollider>(); vbc.size = vb.size; DrawBox(wire.transform, vbc, Color.white, mat); UnityEngine.Debug.Log("[RIGSHOT] " + label + " VISUAL bounds " + V(vb.min) + ".." + V(vb.max)); Object.DestroyImmediate(vgo); }
                var camGo = GameObject.Find("Main Camera") ?? new GameObject("Cam", typeof(Camera));
                Camera cam = camGo.GetComponent<Camera>(); cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.55f, 0.6f, 0.65f); cam.fieldOfView = 40f;
                var light = Object.FindFirstObjectByType<Light>(); if (light != null) light.intensity = 1.2f;
                float dist = Mathf.Max(all.size.x, all.size.z) * 1.9f + 2f;
                Vector3 c0 = all.center;
                (string, Vector3)[] views = { ("front34", new Vector3(1, 0.5f, 1)), ("rear34", new Vector3(-1, 0.5f, -1)), ("left", new Vector3(-1, 0.25f, 0)), ("right", new Vector3(1, 0.25f, 0)), ("top", new Vector3(0.001f, 1, 0.001f)), ("rearlow", new Vector3(0, 0.3f, -1)) };
                foreach (var (vn, d) in views)
                {
                    bool ortho = vn == "left" || vn == "right" || vn == "top" || vn == "rearlow";
                    cam.orthographic = ortho; cam.orthographicSize = Mathf.Max(all.size.z * 0.5f, 3f) + 0.5f; cam.nearClipPlane = 0.1f; cam.farClipPlane = 200f;
                    cam.transform.position = c0 + d.normalized * dist; cam.transform.LookAt(c0);
                    UnityEngine.Debug.Log("[RIGPROJ] " + label + " " + vn + " ortho " + cam.orthographic + " z-3.43 -> " + cam.WorldToScreenPoint(new Vector3(0, 0.2f, -3.43f)) + " z2.28 -> " + cam.WorldToScreenPoint(new Vector3(0, 0.2f, 2.28f)) + " camPos " + V(cam.transform.position) + " size " + cam.orthographicSize + " aspect " + cam.aspect);
                    var rt = new RenderTexture(1280, 800, 24); cam.targetTexture = rt; cam.Render();
                    RenderTexture.active = rt; var tex = new Texture2D(1280, 800, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 1280, 800), 0, 0); tex.Apply();
                    File.WriteAllBytes("Logs/rigshots/" + label + "_" + vn + ".png", tex.EncodeToPNG());
                    RenderTexture.active = null; cam.targetTexture = null; Object.DestroyImmediate(rt); Object.DestroyImmediate(tex);
                }
            }

            // Hitched rig, no wireframe: which way does the drawn trailer face?
            EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            GameObject bus = Spawn("Assets/_Project/Prefabs/Vehicles/NetworkedGreyboxCar.prefab"), tr = Spawn("Assets/_Project/Prefabs/Vehicles/NetworkedGreyboxTrailer.prefab");
            if (bus != null && tr != null)
            {
                tr.transform.position = new Vector3(0f, 0.44f, -6.968f);
                Camera cam = Camera.main; cam.orthographic = false; cam.fieldOfView = 40f; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.55f, 0.6f, 0.65f);
                (string, Vector3)[] views = { ("hitched_rear34", new Vector3(-9f, 5f, -16f)), ("hitched_side", new Vector3(-16f, 3f, -3.5f)) };
                foreach (var (vn, pos) in views)
                {
                    cam.transform.position = pos; cam.transform.LookAt(new Vector3(0f, 0.8f, -3.5f));
                    var rt = new RenderTexture(1280, 800, 24); cam.targetTexture = rt; cam.Render();
                    RenderTexture.active = rt; var tex = new Texture2D(1280, 800, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 1280, 800), 0, 0); tex.Apply();
                    File.WriteAllBytes("Logs/rigshots/" + vn + ".png", tex.EncodeToPNG());
                    RenderTexture.active = null; cam.targetTexture = null; Object.DestroyImmediate(rt); Object.DestroyImmediate(tex);
                }
            }

            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        private static void DrawBox(Transform parent, BoxCollider bc, Color col, Material shared)
        {
            var mat = new Material(shared) { color = col };
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);
            Transform t = bc.transform; Vector3 c = bc.center, h = bc.size * 0.5f; const float w = 0.025f;
            for (int ax = 0; ax < 3; ax++)
                for (int a = -1; a <= 1; a += 2)
                    for (int b = -1; b <= 1; b += 2)
                    {
                        Vector3 p = Vector3.zero, s = Vector3.one * w; int a1 = (ax + 1) % 3, a2 = (ax + 2) % 3;
                        p[a1] = a * h[a1]; p[a2] = b * h[a2]; s[ax] = bc.size[ax];
                        var e = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.DestroyImmediate(e.GetComponent<Collider>());
                        e.transform.SetParent(parent, false);
                        e.transform.position = t.TransformPoint(c + p); e.transform.rotation = t.rotation; e.transform.localScale = Vector3.Scale(s, t.lossyScale);
                        e.GetComponent<Renderer>().sharedMaterial = mat;
                    }
        }
    }
}
