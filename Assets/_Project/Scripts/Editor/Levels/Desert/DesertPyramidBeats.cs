using System.Collections.Generic;
using FragileCargo.Core;
using FragileCargo.Core.Level;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// Places the pyramid's team beats (data: <see cref="PyramidBeats"/>): drum rubble (loose logs), sand drifts (a thin rippled mesh with a SurfaceGripZone), spilled barrel fields (loose barrels),
    /// ruined-wall chicanes (static WallBlocks with a 3.8 m gap) and the finale gauntlet. Loose pieces ride the existing PropSpawner lists (<c>AmazonSettlements.LooseLogPoints / LooseBarrelPoints</c>),
    /// so they are host-spawned NetworkedProps that riders can push. Every beat leaves a clear drivable line; nothing is placed under the temple gates. Call after DesertChallenges.Build.
    /// </summary>
    internal static class DesertPyramidBeats
    {
        private const string GripPath = "Assets/_Project/ScriptableObjects/Physics/SurfaceGrip_PyramidDrift.asset";
        private const string Dir = "Assets/_Project/Art/Desert";
        private static Transform _root, _logs;

        // lateral t is metres outward from the road centre (road half 3.5, parapet beyond, riser foot at -6.5)
        private static Vector3 Pt(int lap, float f, float t) => PyramidBeats.Point(lap, f, t);

        /// <summary>Look runs only (<c>-beatproxies</c>): the loose props are spawned at runtime, so draw the SAME art the runtime prefab builds (PropArt log / barrel), resting on the surface, never saved into the scene.</summary>
        private static void Proxy(Transform at, FragileCargo.Game.Art.PropArt.PropKind kind, Vector3 size, float rest)
        {
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-beatproxies") < 0) return;
            var g = new GameObject("BeatProxy") { hideFlags = HideFlags.HideAndDontSave };
            g.transform.SetPositionAndRotation(at.position + Vector3.down * (0.7f - rest), at.rotation);
            var gfx = new GameObject("Graphics") { hideFlags = HideFlags.HideAndDontSave }; gfx.transform.SetParent(g.transform, false);
            var art = g.AddComponent<FragileCargo.Game.Art.PropArt>(); art.Configure(kind, size);
            typeof(FragileCargo.Game.Art.PropArt).GetMethod("Awake", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(art, null);
            foreach (Transform t in g.GetComponentsInChildren<Transform>(true)) t.gameObject.hideFlags = HideFlags.HideAndDontSave;
        }

        private static float FracAlong(int lap, float f, float metres) => PyramidBeats.FracAlong(lap, f, metres);

        private static Vector3 Tangent(int lap, float f)
        {
            Vector3 a = Pt(lap, f - 0.002f, 0f), b = Pt(lap, f + 0.002f, 0f);
            Vector3 d = b - a; d.y = 0f; return d.normalized;
        }

        public static void Build(Transform parent)
        {
            _root = new GameObject("PyramidBeats").transform; _root.SetParent(parent, false);
            _logs = new GameObject("BeatLogs").transform; _logs.SetParent(_root, false);
            var rng = new System.Random(20261217);
            for (int k = 0; k < PyramidLayout.Laps; k++)
            {
                PyramidBeat b = PyramidBeats.For(k);
                switch (b.Type)
                {
                    case PyramidBeatType.Drums: Drums(k, b.Fraction, rng); Shot("beat_drums_lap" + k, k, b.Fraction); break;
                    case PyramidBeatType.Drift: Drift(k, b.Fraction, b.Length, 0f); Shot("beat_drift_lap" + k, k, b.Fraction); break;
                    case PyramidBeatType.Bounce: Tarp(k, b.Fraction); Shot("beat_bounce_lap" + k, k, b.Fraction); break;
                    case PyramidBeatType.Squeeze: Squeeze(k, b.Fraction); Shot("beat_squeeze_lap" + k, k, b.Fraction); break;
                    case PyramidBeatType.Gauntlet:
                        Drift(k, FracAlong(k, b.Fraction, -b.Length * 0.25f), b.Length * 0.5f, 0f);
                        Drums(k, FracAlong(k, b.Fraction, b.Length * 0.25f), rng);
                        Tarp(k, FracAlong(k, b.Fraction, b.Length * 0.45f));
                        Shot("beat_gauntlet_lap" + k, k, b.Fraction); break;
                }
            }

            Debug.Log("[PyramidBeats] placed " + PyramidBeats.Count + " lap beats, " + _logs.childCount + " logs, " + " bounce tarps via DesertSlapstick");
        }

        private static void Shot(string name, int lap, float f)
        {
            Vector3 p = Pt(lap, FracAlong(lap, f, -16f), 0f) + Vector3.up * 3.4f;
            Vector3 t = Tangent(lap, FracAlong(lap, f, -16f));
            DesertChallenges.Shots.Add((name, p, Mathf.Atan2(t.x, t.z) * Mathf.Rad2Deg));
        }

        // ---- loose logs: three drums crossed over the road in a weave, each leaves at least 4.6 m of road on one side
        private static void Drums(int lap, float f, System.Random rng)
        {
            var pos = new Vector3[3]; var yo = new float[3];
            PyramidBeats.DrumPoints(lap, f, pos, yo);
            for (int i = 0; i < 3; i++)
            {
                Vector3 tan = Tangent(lap, FracAlong(lap, f, (i - 1) * PyramidBeats.DrumSpacing));
                float yaw = Mathf.Atan2(tan.x, tan.z) * Mathf.Rad2Deg + 90f + yo[i];
                var g = new GameObject("DrumLog" + lap + "_" + i).transform;
                g.SetParent(_logs, false);
                g.SetPositionAndRotation(pos[i] + Vector3.up * 0.7f, Quaternion.Euler(0f, yaw, 0f));
                AmazonSettlements.LooseLogPoints.Add(g);
                Proxy(g, FragileCargo.Game.Art.PropArt.PropKind.Log, new Vector3(0.84f, 0.84f, 6.4f), 0.42f);
            }
        }

        // ---- trampoline tarp on the inner shoulder: riders bounce, the bus can hop it; the 4.4 m outer lane stays clear
        private static void Tarp(int lap, float f)
        {
            Vector3 c = PyramidBeats.BouncePoint(lap, f);
            Vector3 tan = Tangent(lap, f);
            float y = float.MaxValue;
            for (int sx = -1; sx <= 1; sx++) for (int sz = -1; sz <= 1; sz++) y = Mathf.Min(y, Pt(lap, FracAlong(lap, f, sz * 2.5f), PyramidBeats.BounceLat + sx * 2.5f).y);
            DesertSlapstick.Tarp(_root, new Vector3(c.x, y - 0.02f, c.z), Mathf.Atan2(tan.x, tan.z) * Mathf.Rad2Deg, "PyramidTarp" + lap);
        }

        // ---- ruined wall chicane: tall walls on the inner side with a 3.9 m gap outward, a low stub on the outer side that sends the line back inward, then another tall wall
        private static void Squeeze(int lap, float f)
        {
            float sp = PyramidBeats.SqueezeSpacing; float[] along = { -sp, 0f, sp };
            float a0 = PyramidBeats.SqueezeWallInner, a1 = PyramidBeats.SqueezeWallGapEdge, b0 = PyramidBeats.SqueezeStubInner, b1 = PyramidBeats.SqueezeStubOuter;
            float[] t0 = { a0, b0, a0 }, t1 = { a1, b1, a1 };
            for (int i = 0; i < 3; i++)
            {
                float fi = FracAlong(lap, f, along[i]);
                float tc = 0.5f * (t0[i] + t1[i]), width = t1[i] - t0[i];
                GameObject w = DesertRuinKit.Make("WallBlock", true);
                if (w == null) return;
                w.name = "SqueezeWall" + lap + "_" + i;
                w.transform.SetParent(_root, false);
                Vector3 tan = Tangent(lap, fi);
                float yaw = Mathf.Atan2(tan.x, tan.z) * Mathf.Rad2Deg;   // model +X (the 6 m length) across the road
                Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
                float scale = width / 6f;
                float y = float.MaxValue;
                for (int sx = -1; sx <= 1; sx++)
                    for (int sz = -1; sz <= 1; sz++)
                        y = Mathf.Min(y, Pt(lap, FracAlong(lap, fi, sz * 0.5f), tc + sx * width * 0.5f).y);
                Vector3 c = Pt(lap, fi, tc); c.y = y - 0.05f;
                w.transform.SetPositionAndRotation(c, rot);
                w.transform.localScale = new Vector3(scale, Mathf.Max(scale, 0.6f), Mathf.Max(scale, 0.75f));
                foreach (Transform tr in w.GetComponentsInChildren<Transform>(true)) tr.gameObject.isStatic = true;
                float top = c.y + 3.2f * w.transform.localScale.y;
                // hazard-orange cap strip along the wall top and a post at the gap-side end, so the gap reads from far away
                float gapT = i == 1 ? t0[i] : t1[i];
                Solid("HazardStrip", new Vector3(c.x, top + 0.09f, c.z), rot, new Vector3(width, 0.18f, 1.1f));
                Vector3 pp = Pt(lap, fi, gapT);
                float pb = Mathf.Min(y, pp.y); for (int q = 0; q < 4; q++) pb = Mathf.Min(pb, PyramidLayout.Height(pp.x + ((q & 1) == 0 ? -0.4f : 0.4f), pp.z + ((q & 2) == 0 ? -0.4f : 0.4f))); pb -= 0.03f; // lowest real surface under the post footprint (a lap seam can drop 5.5 m beside it) // sits on the surface under ITS OWN lap point (not the wall footprint minimum), buried 0.3 m
                Solid("HazardPost", new Vector3(pp.x, pb + (top - pb) * 0.5f, pp.z), rot, new Vector3(0.4f, top - pb, 0.4f));
            }
        }

        private static void Solid(string n, Vector3 centre, Quaternion rot, Vector3 size)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.name = n; g.transform.SetParent(_root, false);
            g.transform.SetPositionAndRotation(centre, rot); g.transform.localScale = size;
            g.GetComponent<Renderer>().sharedMaterial = DesertPlace.RoleMat("Stripe");
            g.isStatic = true;
        }

        // ---- sand drift: a thin rippled shell over the road (grip + drag via SurfaceGripZone), tapering into the surface at every edge
        private static void Drift(int lap, float f, float length, float unused)
        {
            const int Cols = 14; const float T0 = -4.0f, T1 = 3.4f;   // stays off the glyph riser wall (foot at -6.5)
            float total = length + 2f * 9f;   // long soft tails
            int rows = Mathf.CeilToInt(total / 1.5f);
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            for (int i = 0; i <= rows; i++)
            {
                float a = -total * 0.5f + total * i / rows;
                float alongW = Mathf.Clamp01((total * 0.5f - Mathf.Abs(a)) / 9f);
                float fi = FracAlong(lap, f, a);
                for (int j = 0; j <= Cols; j++)
                {
                    float t = Mathf.Lerp(T0, T1, j / (float)Cols);
                    float acrossW = Mathf.Clamp01(Mathf.Min(t - T0, T1 - t) / 2.6f);
                    Vector3 p = Pt(lap, fi, t);
                    float wave = 0.5f + 0.5f * Mathf.Sin(a * 0.55f + Mathf.Sin(t * 0.7f) * 1.4f);
                    float h = (0.10f + 0.20f * wave) * Mathf.SmoothStep(0f, 1f, alongW) * Mathf.SmoothStep(0f, 1f, acrossW);
                    p.y += h + 0.01f;
                    v.Add(p); uv.Add(new Vector2(t / 6f, a / 6f));
                }
            }

            for (int i = 0; i < rows; i++)
                for (int j = 0; j < Cols; j++)
                {
                    int a0 = i * (Cols + 1) + j, a1 = a0 + 1, b0 = a0 + Cols + 1, b1 = b0 + 1;
                    Vector3 n = Vector3.Cross(v[b0] - v[a0], v[a1] - v[a0]);
                    if (n.y >= 0f) { tri.Add(a0); tri.Add(b0); tri.Add(a1); tri.Add(a1); tri.Add(b0); tri.Add(b1); }
                    else { tri.Add(a0); tri.Add(a1); tri.Add(b0); tri.Add(a1); tri.Add(b1); tri.Add(b0); }
                }

            var mesh = new Mesh { name = "PyramidDrift" + lap, indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(tri, 0);
            mesh.RecalculateNormals(); mesh.RecalculateTangents(); mesh.RecalculateBounds();
            System.IO.Directory.CreateDirectory(Dir);
            string path = Dir + "/PyramidDrift_" + lap + "_" + Mathf.RoundToInt(f * 1000f) + ".asset";
            AssetDatabase.DeleteAsset(path); AssetDatabase.CreateAsset(mesh, path);

            var go = new GameObject("SandDrift" + lap);
            go.transform.SetParent(_root, false);
            go.isStatic = true;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = DriftMaterial();
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            go.AddComponent<SurfaceGripZone>().Config = GripConfig();
        }

        /// <summary>Test pose: the hero crate close up (Logs/look/crate_*.png). -executeMethod FragileCargo.EditorTools.DesertPyramidBeats.RunCrateLook</summary>
        public static void RunCrateLook()
        {
            UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene);
            var sun = new GameObject("Sun").AddComponent<Light>(); sun.type = LightType.Directional; sun.intensity = 1.4f; sun.transform.rotation = Quaternion.Euler(42f, -35f, 0f);
            RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = new Color(0.6f, 0.58f, 0.55f);
            var ground = GameObject.CreatePrimitive(PrimitiveType.Cube); ground.transform.position = new Vector3(0f, -0.5f, 0f); ground.transform.localScale = new Vector3(40f, 1f, 40f);
            ground.GetComponent<Renderer>().sharedMaterial = DesertPlace.RoleMat("MudBrick");
            var crate = new GameObject("Crate"); crate.transform.position = new Vector3(0f, 0.7f, 0f);
            crate.AddComponent<FragileCargo.Game.Art.CrateArt>().Build();
            Look("crate_a", new Vector3(3.2f, 2.4f, -4.2f), new Vector3(0f, 0.8f, 0f));
            Look("crate_b", new Vector3(-3.4f, 1.6f, 3.0f), new Vector3(0f, 0.8f, 0f));
            // chase-cam: car + trailer + crate, camera behind and above
            Object.DestroyImmediate(crate);
            var car = new GameObject("Car"); car.AddComponent<FragileCargo.Game.Art.CarBodyArt>().Build();
            var tr = new GameObject("Trailer"); tr.transform.position = new Vector3(0f, 0f, -5.2f); tr.AddComponent<FragileCargo.Game.Art.TrailerBodyArt>().Build();
            var c2 = new GameObject("Crate2"); c2.transform.position = new Vector3(0f, 1.55f, -5.2f); c2.AddComponent<FragileCargo.Game.Art.CrateArt>().Build();
            Look("crate_chase", new Vector3(0f, 4.2f, -13.5f), new Vector3(0f, 1.3f, -4f));
        }

        private static void Look(string n, Vector3 pos, Vector3 at)
        {
            var cam = new GameObject("cam").AddComponent<Camera>(); cam.fieldOfView = 45f; cam.transform.position = pos; cam.transform.LookAt(at);
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.55f, 0.7f, 0.85f);
            var rt = new RenderTexture(1280, 720, 24); cam.targetTexture = rt; cam.Render();
            RenderTexture.active = rt; var t = new Texture2D(1280, 720); t.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); t.Apply(); RenderTexture.active = null;
            System.IO.Directory.CreateDirectory("Logs/look"); System.IO.File.WriteAllBytes("Logs/look/" + n + ".png", t.EncodeToPNG());
            Object.DestroyImmediate(cam.gameObject);
        }

        private static SurfaceGripConfig GripConfig()
        {
            var c = AssetDatabase.LoadAssetAtPath<SurfaceGripConfig>(GripPath);
            if (c == null) { c = ScriptableObject.CreateInstance<SurfaceGripConfig>(); AssetDatabase.CreateAsset(c, GripPath); }
            c.GripMultiplier = PyramidBeats.DriftGrip; c.ExtraRollingResistance = PyramidBeats.DriftRolling;
            EditorUtility.SetDirty(c);
            return c;
        }

        private static Material DriftMaterial()
        {
            string path = Dir + "/Pyramid_Drift.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            string tex = "Assets/_Project/Art/Terrain/Textures/Desert_SandBase";
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(tex + "_D.jpg"));
            m.SetColor("_BaseColor", new Color(0.86f, 0.74f, 0.6f));   // PYRFIX: was 1.18/1.06/0.92, a bright slab with hard edges on the paving; now a dusty patch near the terrace tone
            var n = AssetDatabase.LoadAssetAtPath<Texture2D>(tex + "_N.jpg");
            if (n != null) { m.SetTexture("_BumpMap", n); m.EnableKeyword("_NORMALMAP"); m.SetFloat("_BumpScale", 0.6f); }
            m.SetFloat("_Smoothness", 0.05f);
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}
