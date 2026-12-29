using System.Collections.Generic;
using System.IO;
using FragileCargo.Core.Level;
using FragileCargo.Game.Art;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>Imports the Blender dromedary (Tools/blender/make_camel.py): Generic rig, clips Walk / Idle / Eat / KneelDown / KneelIdle / KneelUp, loop flags by name.</summary>
    public sealed class CamelImport : AssetPostprocessor
    {
        internal const string Fbx = "Assets/_Project/Art/Own/Camel/Camel.fbx";
        public override uint GetVersion() => 2;

        private void OnPreprocessModel()
        {
            if (assetPath != Fbx) return;
            var imp = (ModelImporter)assetImporter;
            imp.importAnimation = true;
            imp.animationType = ModelImporterAnimationType.Generic;
            imp.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            imp.optimizeGameObjects = false;
            imp.importBlendShapes = false; imp.importCameras = false; imp.importLights = false;
            imp.animationCompression = ModelImporterAnimationCompression.Optimal;
        }

        private void OnPostprocessAnimation(GameObject root, AnimationClip clip)
        {
            if (assetPath != Fbx || clip.name.StartsWith("__preview")) return;
            string n = clip.name; int bar = n.LastIndexOf('|'); if (bar >= 0) n = n.Substring(bar + 1);
            AnimationClipSettings st = AnimationUtility.GetAnimationClipSettings(clip);
            st.loopTime = n == "Walk" || n == "Idle" || n == "KneelIdle";
            st.loopBlend = st.loopTime;
            AnimationUtility.SetAnimationClipSettings(clip, st);
        }
    }

    /// <summary>
    /// Lane CAMELS: realistic dromedaries that wander the map as pure ambience (no colliders, no NetworkObjects). Herds near the Nomad Camp, the wadi stream, the oasis pool, dune crests, a caravan line
    /// at the railway halt and kneeling camels at the camps. All waypoints are validated HERE (slope, water, at least <see cref="TrackClear"/> m from the track, off the pyramid) and baked into
    /// <see cref="CamelRoamer"/>, which plays them back as a stateless function of UTC time so host and clients agree. Model + clips: Tools/blender/make_camel.py.
    /// </summary>
    public static class DesertCamels
    {
        private const string Dir = "Assets/_Project/Art/Own/Camel";
        private const float TrackClear = 30f;      // spec says >= 25 m; 30 gives margin for the camel's own length
        private const int Cap = 25;
        private static Terrain _terrain;
        private static int _count;
        private static readonly List<(string name, Vector3 at)> Herds = new List<(string, Vector3)>();
        private static Vector2 _pyrC;
        private static bool _hasPool; private static Vector3 _pool;

        private static float G(float x, float z) => _terrain != null ? _terrain.SampleHeight(new Vector3(x, 0f, z)) + _terrain.transform.position.y : DesertHeight.Height(x, z);
        private static float G(Vector2 p) => G(p.x, p.y);
        private static float Yaw(Vector2 d) => Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg;

        // ---------------------------------------------------------------- assets
        private static readonly string[] FurNames = { "Sand", "Tan", "Pale" };

        private static Texture2D Tex(string file, bool normal)
        {
            string path = Dir + "/Textures/" + file;
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp == null) return null;
            if (normal ? imp.textureType != TextureImporterType.NormalMap : (!imp.sRGBTexture || imp.textureType != TextureImporterType.Default))
            {
                imp.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default; imp.sRGBTexture = !normal;
                imp.alphaSource = TextureImporterAlphaSource.FromInput; imp.alphaIsTransparency = false; imp.maxTextureSize = 2048; imp.anisoLevel = 8; imp.mipmapEnabled = true;
                imp.wrapMode = TextureWrapMode.Clamp; imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>Body material per colour variant: baked albedo (alpha = smoothness) + baked sculpt/fur normal map (Tools/blender/make_camel.py).</summary>
        private static Material BodyMat(string variant)
        {
            string path = Dir + "/Materials/CamelBody_" + variant + ".mat";
            Directory.CreateDirectory(Dir + "/Materials");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "CamelBody_" + variant }; AssetDatabase.CreateAsset(m, path); }
            m.SetColor("_BaseColor", Color.white); m.SetTexture("_BaseMap", Tex("CamelBody_" + variant + ".png", false));
            m.SetTexture("_BumpMap", Tex("CamelNormal.png", true)); m.SetFloat("_BumpScale", 1f); m.EnableKeyword("_NORMALMAP");
            m.SetFloat("_Smoothness", 1f); m.SetFloat("_SmoothnessTextureChannel", 1f); m.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
            m.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material EyeMat()
        {
            string path = Dir + "/Materials/CamelEye.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "CamelEye" }; AssetDatabase.CreateAsset(m, path); }
            m.SetColor("_BaseColor", new Color(0.03f, 0.022f, 0.016f)); m.SetFloat("_Smoothness", 0.85f); m.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Dictionary<string, Material>[] _mats;
        private static Dictionary<string, Material>[] Mats()
        {
            if (_mats != null && _mats[0] != null && _mats[0]["Fur"] != null) return _mats;
            _mats = new Dictionary<string, Material>[3];
            Material eye = EyeMat();
            for (int i = 0; i < 3; i++) _mats[i] = new Dictionary<string, Material> { ["Fur"] = BodyMat(FurNames[i]), ["Eye"] = eye };
            AssetDatabase.SaveAssets();
            return _mats;
        }

        private static AnimatorController _controller;
        private static AnimatorController Controller()
        {
            if (_controller != null) return _controller;
            string path = Dir + "/Camel.controller";
            AssetDatabase.DeleteAsset(path);
            var clips = new Dictionary<string, AnimationClip>();
            foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(CamelImport.Fbx))
                if (o is AnimationClip c && !c.name.StartsWith("__preview")) { string n = c.name; int bar = n.LastIndexOf('|'); clips[bar >= 0 ? n.Substring(bar + 1) : n] = c; }
            var ctl = AnimatorController.CreateAnimatorControllerAtPath(path);
            ctl.AddParameter("Speed", AnimatorControllerParameterType.Float);
            ctl.AddParameter("Eat", AnimatorControllerParameterType.Trigger);
            ctl.AddParameter("Kneel", AnimatorControllerParameterType.Bool);
            AnimatorStateMachine sm = ctl.layers[0].stateMachine;
            AnimatorState Add(string n) { AnimatorState s = sm.AddState(n); if (clips.TryGetValue(n, out AnimationClip c)) s.motion = c; else Debug.LogWarning("[DesertCamels] missing clip " + n); s.writeDefaultValues = true; return s; }
            AnimatorState idle = Add("Idle"), walk = Add("Walk"), eat = Add("Eat"), kd = Add("KneelDown"), ki = Add("KneelIdle"), ku = Add("KneelUp");
            sm.defaultState = idle;
            AnimatorStateTransition T(AnimatorState a, AnimatorState b, float dur, bool exit = false, float exitTime = 0.9f)
            { var t = a.AddTransition(b); t.hasExitTime = exit; t.exitTime = exitTime; t.duration = dur; t.hasFixedDuration = true; return t; }
            T(idle, walk, 0.25f).AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");
            T(walk, idle, 0.25f).AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed");
            T(idle, eat, 0.35f).AddCondition(AnimatorConditionMode.If, 0f, "Eat");
            T(eat, idle, 0.4f, true, 0.93f);
            T(idle, kd, 0.2f).AddCondition(AnimatorConditionMode.If, 0f, "Kneel");
            T(kd, ki, 0.15f, true, 0.97f);
            T(ki, ku, 0.2f).AddCondition(AnimatorConditionMode.IfNot, 0f, "Kneel");
            T(ku, idle, 0.15f, true, 0.97f);
            EditorUtility.SetDirty(ctl);
            AssetDatabase.SaveAssets();
            _controller = ctl;
            return ctl;
        }

        // ---------------------------------------------------------------- spawn
        private static float _yawFix; private static bool _yawKnown;

        private static GameObject SpawnOne(Transform parent, string name, int variant, float scale)
        {
            var proto = AssetDatabase.LoadAssetAtPath<GameObject>(CamelImport.Fbx);
            if (proto == null) { Debug.LogWarning("[DesertCamels] missing " + CamelImport.Fbx); return null; }
            var root = new GameObject(name).transform; root.SetParent(parent, false);
            var model = (GameObject)PrefabUtility.InstantiatePrefab(proto, root);
            PrefabUtility.UnpackPrefabInstance(model, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            model.name = "Model"; model.transform.localScale = Vector3.one * scale;
            foreach (Collider c in model.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            Dictionary<string, Material> set = Mats()[variant % 3];
            foreach (Renderer r in model.GetComponentsInChildren<Renderer>(true))
            {
                Material[] ms = r.sharedMaterials;
                for (int i = 0; i < ms.Length; i++) if (ms[i] != null && set.TryGetValue(ms[i].name.Split('.')[0], out Material m)) ms[i] = m;
                r.sharedMaterials = ms;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off; r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
                if (r is SkinnedMeshRenderer sr) sr.updateWhenOffscreen = false;
            }
            SetupLods(model);
            Animator an = model.GetComponent<Animator>(); if (an == null) an = model.AddComponent<Animator>();
            an.runtimeAnimatorController = Controller(); an.applyRootMotion = false; an.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            if (!_yawKnown)
            {   // model forward vs +Z, measured from the rig itself (head bone relative to the pelvis at the bind pose)
                Transform head = FindBone(model.transform, "head"), pel = FindBone(model.transform, "pelvis");
                if (head != null && pel != null) { Vector3 f = head.position - pel.position; f.y = 0f; _yawFix = -Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg; _yawKnown = true; Debug.Log("[DesertCamels] model forward fix " + _yawFix.ToString("0.0")); }
            }
            return root.gameObject;
        }

        /// <summary>LOD0 (~16k tris) until the camel is ~60 m away, then LOD1 (~3k tris); both are skinned to the same rig.</summary>
        private static void SetupLods(GameObject model)
        {
            Renderer l0 = null, l1 = null;
            foreach (Renderer r in model.GetComponentsInChildren<Renderer>(true)) { if (r.name.EndsWith("LOD0")) l0 = r; else if (r.name.EndsWith("LOD1")) l1 = r; }
            if (l0 == null || l1 == null) return;
            LODGroup lg = model.GetComponentInChildren<LODGroup>(true);
            if (lg == null) lg = model.AddComponent<LODGroup>();
            lg.SetLODs(new[] { new LOD(0.036f, new[] { l0 }), new LOD(0.004f, new[] { l1 }) });
            lg.fadeMode = LODFadeMode.None; lg.RecalculateBounds();
        }

        private static Transform FindBone(Transform t, string n) { foreach (Transform c in t.GetComponentsInChildren<Transform>(true)) if (c.name == n) return c; return null; }

        // ---------------------------------------------------------------- placement rules
        private static float Slope(Vector2 p) { float h = G(p), dx = G(p.x + 3f, p.y) - h, dz = G(p.x, p.y + 3f) - h, dx2 = h - G(p.x - 3f, p.y), dz2 = h - G(p.x, p.y - 3f); return Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz), Mathf.Abs(dx2), Mathf.Abs(dz2)) / 3f; }

        private static bool Wet(Vector2 p)
        {
            float h = G(p);
            if (DesertWadi.WaterLevel(p.x, p.y, out float wy) && h < wy + 0.5f) return true;
            if (_hasPool && h < _pool.y + 0.4f && Vector2.Distance(p, new Vector2(_pool.x, _pool.z)) < 34f) return true;
            return false;
        }

        private static bool Valid(Vector2 p, float maxSlope = 0.28f)
        {
            if (DesertLayout.NearestTrack(p, TrackClear, out _, out _)) return false;
            if (p.x < DesertLayout.MinX + 120f || p.x > DesertLayout.MaxX - 120f || p.y < DesertLayout.MinZ + 120f || p.y > DesertLayout.MaxZ - 120f) return false;
            if (Vector2.Distance(p, _pyrC) < PyramidLayout.OuterR + 25f) return false;
            if (Wet(p)) return false;
            return Slope(p) <= maxSlope;
        }

        private static bool SegmentOk(Vector2 a, Vector2 b)
        {
            float d = Vector2.Distance(a, b); int n = Mathf.Max(2, Mathf.CeilToInt(d / 3f));
            for (int i = 1; i < n; i++) if (!Valid(Vector2.Lerp(a, b, i / (float)n), 0.36f)) return false;
            return true;
        }

        private static int Support(Vector2 c, float r)
        {
            int ok = 0; for (int i = 0; i < 16; i++) { float a = i * Mathf.PI * 2f / 16f; if (Valid(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r)) ok++; }
            return Valid(c) ? ok : 0;
        }

        // ---------------------------------------------------------------- spacing: no two camels closer than MinSep m at any sampled time (2 h at 2.5 s)
        private const float MinSep = 4.5f;
        private static readonly List<CamelRoamer> All = new List<CamelRoamer>();

        private static float MinDistance(CamelRoamer a, CamelRoamer b)
        {
            float best = float.MaxValue;
            for (double t = 0; t < 7200.0; t += 2.5)
            {
                a.Tick(t); b.Tick(t);
                Vector3 d = a.transform.position - b.transform.position; d.y = 0f;
                best = Mathf.Min(best, d.magnitude);
            }
            return best;
        }

        private static bool Spaced(CamelRoamer r)
        {
            foreach (CamelRoamer o in All) if (o != r && MinDistance(r, o) < MinSep) return false;
            return true;
        }

        private static Vector2[] Loop(System.Random rng, Vector2 home, float radius, int k, Vector2? avoidWater = null)
        {
            var pts = new List<Vector2>();
            for (int tries = 0; tries < 120 && pts.Count < k; tries++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f, r = radius * Mathf.Sqrt((float)rng.NextDouble());
                Vector2 p = home + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                if (!Valid(p)) continue;
                bool far = true; foreach (Vector2 q in pts) if (Vector2.Distance(p, q) < radius * 0.35f) far = false;
                if (far) pts.Add(p);
            }
            pts.Sort((x, y) => Mathf.Atan2(x.y - home.y, x.x - home.x).CompareTo(Mathf.Atan2(y.y - home.y, y.x - home.x)));   // angular order: a loop, no criss-cross
            for (int i = pts.Count - 1; i >= 0; i--)
            {   // drop corners whose straight leg crosses bad ground
                Vector2 a = pts[i], b = pts[(i + 1) % pts.Count];
                if (pts.Count > 2 && !SegmentOk(a, b)) pts.RemoveAt(i);
            }
            return pts.ToArray();
        }

        private static void Place(Transform parent, string herd, int n, Vector2 home, float radius, int seed, bool hasFace = false, Vector2 face = default, float grazeShare = 0.4f, float speedJitter = 0.1f)
        {
            var rng = new System.Random(seed);
            for (int i = 0; i < n && _count < Cap; i++)
            {
                float sa = i * Mathf.PI * 2f / n + (float)rng.NextDouble() * 0.3f;
                Vector2 sub = home + new Vector2(Mathf.Cos(sa), Mathf.Sin(sa)) * radius * 0.55f;
                // each camel owns a sector territory: neighbouring loops stay >= ~4.8 m apart, so herd members never merge
                float sep = n > 1 ? 2f * radius * 0.55f * Mathf.Sin(Mathf.PI / n) : radius;
                float loopR = n > 1 ? Mathf.Clamp((sep - 4.8f) * 0.5f, 2.5f, radius * 0.75f) : radius * 0.75f;
                Vector2[] wps = Loop(rng, sub, loopR, 5);
                if (wps.Length < 2) wps = Loop(rng, home, radius, 5);
                if (wps.Length < 2) { Debug.LogWarning("[DesertCamels] " + herd + " camel " + i + ": no valid loop"); continue; }
                var pauses = new float[wps.Length]; var graze = new bool[wps.Length];
                for (int w = 0; w < wps.Length; w++) { graze[w] = rng.NextDouble() < grazeShare; pauses[w] = 4f + (float)rng.NextDouble() * 7f; }
                float scale = 0.94f + (float)rng.NextDouble() * 0.14f;
                GameObject go = SpawnOne(parent, herd + "_" + i, rng.Next(3), scale);
                if (go == null) return;
                var cr = go.AddComponent<CamelRoamer>();
                cr.Configure(CamelRoamer.Mode.Roam, wps, pauses, graze, hasFace, face, (float)rng.NextDouble() * 600f, _yawFix, 0f, scale, go.GetComponentInChildren<Animator>());
                go.transform.position = new Vector3(wps[0].x, G(wps[0]), wps[0].y);
                bool ok = Spaced(cr);
                for (int tries = 0; !ok && tries < 14; tries++) { cr.Retime((float)rng.NextDouble() * 3000f); ok = Spaced(cr); }
                if (!ok) { Debug.LogWarning("[DesertCamels] " + herd + " camel " + i + ": cannot keep " + MinSep + " m spacing, dropped"); Object.DestroyImmediate(go); continue; }
                All.Add(cr); _count++;
            }
            Herds.Add((herd, new Vector3(home.x, G(home), home.y)));
        }

        private static void Single(Transform parent, string name, CamelRoamer.Mode mode, Vector2 p, float yaw, int seed)
        {
            if (_count >= Cap) return;
            var rng = new System.Random(seed);
            float scale = 0.96f + (float)rng.NextDouble() * 0.1f;
            GameObject go = SpawnOne(parent, name, rng.Next(3), scale);
            if (go == null) return;
            var cr = go.AddComponent<CamelRoamer>();
            cr.Configure(mode, null, null, null, false, default, (float)rng.NextDouble() * 100f, _yawFix, yaw, scale, go.GetComponentInChildren<Animator>());
            go.transform.rotation = Quaternion.Euler(0f, yaw + _yawFix, 0f);
            bool ok = false;
            for (int tries = 0; tries < 12 && !ok; tries++)
            {
                Vector2 q = tries == 0 ? p : p + new Vector2((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f) * (3f + tries * 2f);
                if (tries > 0 && !Valid(q, 0.55f)) continue;
                go.transform.position = new Vector3(q.x, G(q), q.y);
                ok = Spaced(cr);
            }
            if (!ok) { Debug.LogWarning("[DesertCamels] " + name + ": cannot keep " + MinSep + " m spacing, dropped"); Object.DestroyImmediate(go); return; }
            All.Add(cr); _count++;
        }

        private static Vector2 Best(Vector2 centre, float rMin, float rMax, int tries, float supportR, System.Func<Vector2, float> bias = null)
        {
            Vector2 best = centre; float bs = -1f;
            for (int i = 0; i < tries; i++)
            {
                float a = i * 2.39996f, r = Mathf.Lerp(rMin, rMax, ((i * 0.618f) % 1f));
                Vector2 p = centre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                float s = Support(p, supportR) + (bias != null ? bias(p) : 0f);
                if (s > bs) { bs = s; best = p; }
            }
            return best;
        }

        // ---------------------------------------------------------------- build
        public static void Build(Transform root)
        {
            _terrain = root.GetComponentInChildren<Terrain>();
            _count = 0; All.Clear(); _yawKnown = false; Herds.Clear(); _controller = null; _mats = null;
            _pyrC = new Vector2(DesertLayout.Control[0].x, DesertLayout.Control[0].z);
            var group = new GameObject("DesertCamels").transform; group.SetParent(root, false);
            _hasPool = false;
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) if (t.name.Contains("Pool")) { _pool = t.position; _hasPool = true; break; }
            if (!_hasPool)
            {   // same formula as DesertOasis.Init (pool centre = delivery + forward 50 + side 8, water 1.2 m under the ground)
                Vector2 dd = new Vector2(DesertLayout.Delivery.x, DesertLayout.Delivery.z), pd = DesertOasis.PlaceDir(), ps = new Vector2(-pd.y, pd.x), pcn = dd + pd * 50f + ps * 8f;
                _pool = new Vector3(pcn.x, DesertHeight.Height(pcn.x, pcn.y) - 1.2f, pcn.y); _hasPool = true;
            }
            AssetDatabase.ImportAsset(CamelImport.Fbx, ImportAssetOptions.ForceSynchronousImport);

            Vector3 ctl = DesertLayout.Control[DesertLayout.CheckpointIndex[0]];
            Vector2 nomad = DesertPlace.TrackDir(new Vector2(ctl.x, ctl.z), out Vector2 nOn); Vector2 nRight = new Vector2(nomad.y, -nomad.x);

            // 1) Nomad Camp herd: the best open ground 38..75 m off the road beside the camp
            Vector2 h1 = Best(nOn, 38f, 75f, 90, 14f, p => -Mathf.Abs(Vector2.Dot(p - nOn, nomad)) * 0.05f);
            Place(group, "NomadHerd", 4, h1, 22f, 101, false, default, 0.5f);

            // 2) Wadi: drinking at the stream, far enough from the road
            Vector2 wHome = default, wFace = default; bool wOk = false; int bestS = 0;
            for (int k = 0; k < DesertWadi.Count; k += 2)
            {
                Vector2 sp = DesertWadi.PointAt(k);
                if (!DesertLayout.NearestTrack(sp, 200f, out float dRoad, out int ri) || dRoad < 33f) continue;
                if (!DesertWadi.WaterLevel(sp.x, sp.y, out _)) continue;
                Vector2 away = (sp - DesertLayout.Track[ri]).normalized;
                for (int j = 0; j < 5; j++)
                {
                    Vector3 off3 = Quaternion.Euler(0f, 0f, (j - 2) * 25f) * new Vector3(away.x, away.y, 0f) * 9f; Vector2 c = sp + new Vector2(off3.x, off3.y);
                    int s2 = Support(c, 7f) + (int)Mathf.Min(dRoad, 60f) / 10;
                    if (s2 > bestS) { bestS = s2; wHome = c; wFace = sp; wOk = true; }
                }
            }
            if (wOk) Place(group, "WadiHerd", 3, wHome, 15f, 202, true, wFace, 0.85f);
            else Debug.LogWarning("[DesertCamels] no wadi spot found");

            // 3) Oasis: the bank of the pool away from the road
            if (_hasPool)
            {
                Vector2 pc = new Vector2(_pool.x, _pool.z);
                Vector2 best = default; int bs = 0;
                for (int i = 0; i < 48; i++)
                {
                    float a = i * Mathf.PI / 24f, r = 17f + (i % 3) * 4f; Vector2 c = pc + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                    int s = Support(c, 6f); if (s > bs) { bs = s; best = c; }
                }
                if (bs > 0) Place(group, "OasisHerd", 3, best, 15f, 303, true, pc, 0.8f);
                else Debug.LogWarning("[DesertCamels] no oasis spot found");
            }

            // 4) Dune crests: standing silhouettes above the road, 2 + 2 + 1
            int[] crestCtl = { 4, 5, 7 }; int[] crestN = { 2, 2, 1 };
            for (int c = 0; c < crestCtl.Length; c++)
            {
                Vector3 cc = DesertLayout.Control[crestCtl[c]]; Vector2 cOn; Vector2 cd = DesertPlace.TrackDir(new Vector2(cc.x, cc.z), out cOn);
                Vector2 bp = default; float bh = -1e9f;
                for (int i = 0; i < 160; i++)
                {
                    float along = Mathf.Lerp(-90f, 90f, (i * 0.618f) % 1f), lat = (i % 2 == 0 ? 1f : -1f) * Mathf.Lerp(38f, 85f, (i * 0.381f) % 1f);
                    Vector2 p = cOn + cd * along + new Vector2(cd.y, -cd.x) * lat;
                    if (!Valid(p, 0.5f)) continue;
                    float rise = G(p) - G(cOn);
                    if (rise > bh) { bh = rise; bp = p; }
                }
                if (bh > -1e8f)
                {
                    var rng = new System.Random(400 + c);
                    for (int k = 0; k < crestN[c]; k++)
                    {
                        Vector2 p = bp + new Vector2((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f) * 14f;
                        if (!Valid(p, 0.55f)) p = bp;
                        Vector2 toRoad = (cOn - p).normalized;
                        Single(group, "DuneCamel_" + c + "_" + k, CamelRoamer.Mode.Stand, p, Yaw(new Vector2(-toRoad.y, toRoad.x)) + (k * 35f), 410 + c * 10 + k);
                    }
                    Herds.Add(("Dunes" + c, new Vector3(bp.x, G(bp), bp.y)));
                }
            }

            // 5) Caravan near the Railway Halt: single file on a straight line parallel to the road, ping-pong with a pause at each end
            Vector3 hc = DesertLayout.Control[DesertLayout.CheckpointIndex[1]];
            Vector2 hd = DesertPlace.TrackDir(new Vector2(hc.x, hc.z), out Vector2 hOn); Vector2 hr = new Vector2(hd.y, -hd.x);
            bool placed = false;
            foreach (float side in new[] { 1f, -1f })
                foreach (float lat in new[] { 55f, 70f, 90f, 120f })
                    foreach (float shift in new[] { 0f, -40f, 40f, -80f, 80f })
                    {
                        if (placed) break;
                        Vector2 a = hOn + hr * (side * lat) + hd * (shift - 55f), b = hOn + hr * (side * lat) + hd * (shift + 55f);
                        if (!Valid(a) || !Valid(b) || !SegmentOk(a, b)) continue;
                        placed = true;
                        for (int i = 0; i < 5 && _count < Cap; i++)
                        {
                            GameObject go = SpawnOne(group, "Caravan_" + i, i % 3, 1f);
                            var cr = go.AddComponent<CamelRoamer>();
                            cr.Configure(CamelRoamer.Mode.Roam, new[] { a, b }, new[] { 14f, 14f }, new[] { false, false }, false, default, -i * 4.8f, _yawFix, 0f, 1f, go.GetComponentInChildren<Animator>());
                            go.transform.position = new Vector3(a.x, G(a), a.y); All.Add(cr); _count++;
                        }
                        Herds.Add(("Caravan", new Vector3((a.x + b.x) * 0.5f, G((a + b) * 0.5f), (a.y + b.y) * 0.5f)));
                    }
            if (!placed) Debug.LogWarning("[DesertCamels] no caravan line found");

            // 6) Kneeling camels at the camps: 2 + 2 + 1, on the far side from the props, >= TrackClear off the road
            for (int c = 0; c < DesertLayout.CheckpointIndex.Length; c++)
            {
                Vector3 cp = DesertLayout.Control[DesertLayout.CheckpointIndex[c]];
                Vector2 d = DesertPlace.TrackDir(new Vector2(cp.x, cp.z), out Vector2 on); Vector2 r = new Vector2(d.y, -d.x);
                int want = c == 2 ? 1 : 2, got = 0;
                foreach (float side in new[] { -1f, 1f })
                    for (float along = -8f; along <= 30f && got < want; along += 5f)
                    {
                        Vector2 p = on + d * along + r * (side * (TrackClear + 3f));
                        if (!Valid(p, 0.3f)) continue;
                        float yaw = Yaw(d) + (got == 0 ? 20f : 160f);
                        Single(group, "KneelCamel_" + c + "_" + got, CamelRoamer.Mode.Kneel, p, yaw, 500 + c * 10 + got); got++;
                        along += 6f;
                    }
                Herds.Add(("Kneel" + c, new Vector3(on.x, G(on), on.y)));
            }
            Debug.Log("[DesertCamels] " + _count + " camels in " + Herds.Count + " groups (cap " + Cap + ")");
        }

        // ---------------------------------------------------------------- shots (batch: -executeMethod FragileCargo.EditorTools.DesertCamels.Shoot -camelout DIR)
        private static string Arg(string key) { string[] a = System.Environment.GetCommandLineArgs(); int i = System.Array.IndexOf(a, key); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }

        public static void ShootAfterBuild() { SceneKit.RunDesertScene(); Shoot(); EditorApplication.Exit(0); }
        /// <summary>Rebuild the desert, then shoot one camel at 5 / 15 / 60 m (side and 3/4) plus the herd shots. -camelout DIR.</summary>
        public static void RangesAfterBuild() { SceneKit.RunDesertScene(); Ranges(); Shoot(); EditorApplication.Exit(0); }

        public static void Ranges()
        {
            string outDir = Arg("-camelout") ?? "Logs/camels"; Directory.CreateDirectory(outDir);
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/Game_Desert.unity");
            _terrain = Terrain.activeTerrain;
            var roamers = Object.FindObjectsByType<CamelRoamer>(FindObjectsSortMode.None);
            var clips = new Dictionary<string, AnimationClip>();
            foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(CamelImport.Fbx))
                if (o is AnimationClip c && !c.name.StartsWith("__preview")) { string n = c.name; int bar = n.LastIndexOf('|'); clips[bar >= 0 ? n.Substring(bar + 1) : n] = c; }
            CamelRoamer pick = null; double clock = 1000;
            for (clock = 1000; clock < 1600 && pick == null; clock += 7)
            {
                Pose(roamers, clips, clock);
                foreach (CamelRoamer r in roamers) if (r.name.StartsWith("NomadHerd") && r.Current == CamelRoamer.Phase.Walk) { pick = r; break; }
            }
            if (pick == null) { pick = roamers[0]; }
            Debug.Log("[CAMELS] range subject " + pick.name + " at clock " + clock + " in " + pick.Current);
            Vector3 c0 = pick.transform.position + Vector3.up * 1.2f;
            foreach (float d in new[] { 5f, 15f, 60f })
                for (int v = 0; v < 2; v++)
                {
                    Vector3 side = v == 0 ? pick.transform.right : (pick.transform.right + pick.transform.forward * 0.8f).normalized;
                    Vector3 cam = pick.transform.position + side * d; cam.y = Mathf.Max(G(cam.x, cam.z) + 1.6f, pick.transform.position.y + (d > 30f ? 3.5f : 1.6f));
                    ShootAt(outDir, "range_" + (int)d + "m_v" + v, cam, c0);
                }
            Debug.Log("[CAMELS] range shots done");
        }

        public static void ShootOnly() { Shoot(); EditorApplication.Exit(0); }

        public static void Shoot()
        {
            string outDir = Arg("-camelout") ?? "Logs/camels";
            Directory.CreateDirectory(outDir);
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/Game_Desert.unity");
            _terrain = Terrain.activeTerrain;
            var roamers = Object.FindObjectsByType<CamelRoamer>(FindObjectsSortMode.None);
            Debug.Log("[CAMELS] roamers in scene: " + roamers.Length);
            var clips = new Dictionary<string, AnimationClip>();
            foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(CamelImport.Fbx))
                if (o is AnimationClip c && !c.name.StartsWith("__preview")) { string n = c.name; int bar = n.LastIndexOf('|'); clips[bar >= 0 ? n.Substring(bar + 1) : n] = c; }
            double clock = double.Parse(Arg("-camelclock") ?? "1000");
            Pose(roamers, clips, clock);
            foreach (CamelRoamer r in roamers) Debug.Log("[CAMELS] " + r.name + " " + r.transform.position.ToString("0") + " " + r.Current);

            // one shot per group: from a spot 16 m off the group centre, looking at it
            var byGroup = new Dictionary<string, List<CamelRoamer>>();
            foreach (CamelRoamer r in roamers) { string g = r.name.Substring(0, r.name.LastIndexOf('_')); if (!byGroup.TryGetValue(g, out var l)) byGroup[g] = l = new List<CamelRoamer>(); l.Add(r); }
            foreach (var kv in byGroup)
            {
                Vector3 c = Vector3.zero; foreach (CamelRoamer r in kv.Value) c += r.transform.position; c /= kv.Value.Count;
                float spread = 0f; foreach (CamelRoamer r in kv.Value) spread = Mathf.Max(spread, Vector3.Distance(r.transform.position, c));
                float dist = Mathf.Clamp(12f + spread * 1.4f, 12f, 55f);
                Vector2 toRoad = Vector2.zero; if (DesertLayout.NearestTrack(new Vector2(c.x, c.z), 400f, out _, out int ti)) toRoad = (DesertLayout.Track[ti] - new Vector2(c.x, c.z)).normalized;
                for (int v = 0; v < 4; v++)
                {
                    Vector2 dir = Vector2.zero;
                    if (toRoad.sqrMagnitude < 0.1f) toRoad = Vector2.right;
                    dir = v == 0 ? toRoad : v == 1 ? new Vector2(-toRoad.y, toRoad.x) : v == 2 ? -toRoad : new Vector2(toRoad.y, -toRoad.x);
                    Vector3 cam = c + new Vector3(dir.x, 0f, dir.y) * dist; cam.y = Mathf.Max(G(cam.x, cam.z) + 3.2f, c.y + 3.2f);
                    ShootAt(outDir, "camels_" + kv.Key + "_v" + v, cam, c + Vector3.up * 1.3f);
                }
            }
            Debug.Log("[CAMELS] shots done");
        }

        /// <summary>Puts every camel at its place for <paramref name="clock"/> and samples the matching clip (edit mode has no Animator update).</summary>
        private static void Pose(CamelRoamer[] roamers, Dictionary<string, AnimationClip> clips, double clock)
        {
            foreach (CamelRoamer r in roamers)
            {
                r.Tick(clock);
                Animator an = r.GetComponentInChildren<Animator>();
                string clip = r.Current == CamelRoamer.Phase.Walk || r.Current == CamelRoamer.Phase.Turn ? "Walk" : r.Current == CamelRoamer.Phase.Eat ? "Eat" : r.Current == CamelRoamer.Phase.Kneel ? "KneelIdle" : "Idle";
                if (an != null && clips.TryGetValue(clip, out AnimationClip ac)) ac.SampleAnimation(an.gameObject, (float)((clock * 0.9 + r.GetInstanceID() % 7) % Mathf.Max(0.1f, ac.length)));
            }
        }

        private static void ShootAt(string dir, string name, Vector3 pos, Vector3 target)
        {
            var go = new GameObject("CamShotCam"); var cam = go.AddComponent<Camera>();
            cam.fieldOfView = 50f; cam.farClipPlane = 2500f; cam.clearFlags = CameraClearFlags.Skybox;
            go.transform.position = pos; go.transform.rotation = Quaternion.LookRotation(target - pos, Vector3.up);
            var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32); cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt; var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); tex.Apply(); RenderTexture.active = null;
            File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
            Object.DestroyImmediate(tex); cam.targetTexture = null; rt.Release(); Object.DestroyImmediate(rt); Object.DestroyImmediate(go);
        }
    }
}
