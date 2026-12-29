using System.Collections.Generic;
using FragileCargo.Core.Level;
using UnityEditor;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// Dresses the start pyramid (hero image): summit plateau with the colossus pair, golden-capped corner obelisks, braziers, banners and a rim wall; a temple gate over the road at the
    /// summit exit and one every two laps; obelisks/jackal heads at the four corners of many terraces. All pieces are DesertRuinKit models (solid, static). The 6 m landing strip below
    /// each drop stays clear except for the gate legs. Call <see cref="Build"/> BEFORE DesertPyramidBreakables.Build and pass <see cref="NearProp"/> as its skip filter.
    /// </summary>
    internal static class DesertPyramidDress
    {
        private static readonly List<Vector3> Placed = new List<Vector3>();

        /// <summary>True when a parapet block would collide with a corner obelisk / jackal head.</summary>
        internal static bool NearProp(Vector3 p)
        {
            for (int i = 0; i < Placed.Count; i++) if ((new Vector2(p.x, p.z) - new Vector2(Placed[i].x, Placed[i].z)).sqrMagnitude < 2.6f * 2.6f) return true;
            return false;
        }

        internal static GameObject Build(Transform parent)
        {
            Placed.Clear();
            var root = new GameObject("PyramidDressing");
            root.transform.SetParent(parent, false);

            // Owner 2026-12-18: the summit set piece (obelisk pair, braziers, tomb, disc, pots, drifts) is retired: the start plateau shows only the rig and the players (see SummitClear / DesertSummitClear).

            DesertPyramidPrecinct.Build(root);   // processional avenue down the exit road
            return root;
        }

        // ---------------------------------------------------------------------------------------------- SUMMIT SET PIECE
        // Frame: f = metres ahead along the exit direction (the way the rig drives off), s = metres to the left. The rig sits at the origin and drives +f; the strip |s| < 4, f in [-8, +16] stays empty.
        private static Vector2 _d0, _perp;
        private static Vector2 W(float f, float s) => PyramidLayout.Center + _d0 * f + _perp * s;
        private static float YawDir(Vector2 dir) => Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg;
        private static float YawFacing(float f, float s, Vector2 target) => YawToward(W(f, s), target);

        private static void BuildSummit(GameObject dressRoot)
        {
            _d0 = (PyramidLayout.Spiral[1] - PyramidLayout.Spiral[0]).normalized;
            _perp = new Vector2(-_d0.y, _d0.x); // the rig's real start heading (route tangent), not the 36 m chord (~70 deg off, put the tomb beside the on-foot spawn)
            var root = new GameObject("SummitSet"); root.transform.SetParent(dressRoot.transform, false);
            float y = PyramidLayout.SummitY;
            Vector2 mid = PyramidLayout.Center;

            // obelisk pair framing the exit (carved glyph faces on all four sides)
            Put(root, "SummitObelisk", W(8.5f, 7.4f), YawFacing(8.5f, 7.4f, mid), 1f, y);
            Put(root, "SummitObelisk2", W(8.5f, -7.4f), YawFacing(8.5f, -7.4f, mid) + 30f, 1f, y);

            // four live braziers flanking the start pad
            foreach (Vector2 fs in new[] { new Vector2(3.5f, 5.2f), new Vector2(3.5f, -5.2f), new Vector2(-5f, 5.2f), new Vector2(-5f, -5.2f) })
            {
                GameObject b = Put(root, "Brazier", W(fs.x, fs.y), YawFacing(fs.x, fs.y, mid), 1.1f, y, lit: true);
                if (b != null) AddFlame(b.transform, new Vector3(0f, 2.0f, 0f));
            }

            // tomb facade with a stair that runs down to a black door (decor: the door is a solid black recess, no tunnel)
            GameObject tomb = Put(root, "SummitTomb", W(0f, 12.6f), YawDir(-_perp), 1f, y);
            // broken sun disc on the right, facing back toward the pad; its fallen wedge lies in front of it
            Put(root, "SummitDisc", W(11.5f, 11.2f), YawDir((-_perp * 0.85f - _d0 * 0.5f).normalized), 1f, y);
            // broken column drums with deep relief, rubble and a drift on the left (the toppled-head idea was dropped: it did not reach quality)
            Put(root, "PillarBroken", W(5.5f, -12f), 15f, 1.15f, y);
            Put(root, "PillarBroken", W(8.6f, -13.2f), 140f, 0.9f, y);
            Put(root, "Rubble1", W(3.5f, -13.4f), 60f, 1.2f, y);
            Put(root, "Rubble", W(7f, -10.4f), 200f, 0.9f, y);
            Put(root, "SummitDrift", W(6f, -13.3f), 75f, 0.8f, y - 0.03f, solid: false);
            // carved procession friezes along the back rim
            // offering pots
            Put(root, "SummitPots", W(-5.2f, 9.3f), 20f, 1f, y);
            Put(root, "SummitPots2", W(4.5f, -6.6f), 110f, 1f, y);
            Put(root, "SummitPots2", W(11f, 5.3f), 200f, 1f, y);
            // wind drifts in the corners (low, off the drive strip)
            Put(root, "SummitDrift", W(-13f, 12.4f), YawDir(_d0) + 20f, 1f, y - 0.03f, solid: false);
            Put(root, "SummitDrift2", W(-13f, -12.6f), 40f, 1f, y - 0.03f, solid: false);
            Put(root, "SummitDrift", W(13.2f, -12.8f), 100f, 0.9f, y - 0.03f, solid: false);
            Put(root, "SummitDrift2", W(14f, 12.8f), 10f, 0.8f, y - 0.03f, solid: false);
            FixSummitMaterials(root);

            // sunrise accent: one cheap warm spot from low over the back-left rim, raking across the obelisks and the head (no shadows, range-limited)
            var rim = new GameObject("SummitSunriseRim").AddComponent<UnityEngine.Light>();
            Vector2 lp = W(-15f, -14f); rim.transform.SetParent(root.transform, false);
            rim.transform.position = new Vector3(lp.x, y + 5.5f, lp.y);
            rim.transform.rotation = Quaternion.LookRotation(new Vector3(_d0.x * 12f + _perp.x * 12f, -3.2f, _d0.y * 12f + _perp.y * 12f).normalized);
            rim.type = LightType.Spot; rim.spotAngle = 75f; rim.innerSpotAngle = 40f; rim.range = 48f; rim.intensity = 9f; rim.color = new Color(1f, 0.66f, 0.38f); rim.shadows = LightShadows.None;
        }

        /// <summary>The kit's Void (door black) and Drift (wind sand) roles have no palette entry: give them proper materials.</summary>
        private static void FixSummitMaterials(GameObject root)
        {
            Material black = FlatMat("Summit_Void", new Color(0.015f, 0.012f, 0.012f), 0f), sand = FlatMat("Summit_Drift", new Color(0.80f, 0.64f, 0.44f), 0.02f);
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
            {
                Material[] m = r.sharedMaterials; bool any = false;
                for (int i = 0; i < m.Length; i++)
                {
                    if (m[i] == null) continue;
                    if (m[i].name == "Void") { m[i] = black; any = true; } else if (m[i].name == "Drift") { m[i] = sand; any = true; }
                }

                if (any) r.sharedMaterials = m;
            }
        }

        private static Material FlatMat(string name, Color c, float smooth)
        {
            string path = "Assets/_Project/Art/Desert/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", 0f); m.SetFloat("_SpecularHighlights", 0f); m.SetFloat("_EnvironmentReflections", 0f);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material _flameMat, _emberMat;

        private static Material FxMat(string name, Texture2D tex)
        {
            string path = "Assets/_Project/Art/Desert/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")); AssetDatabase.CreateAsset(m, path); }
            m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 2f); m.SetFloat("_SrcBlend", 1f); m.SetFloat("_DstBlend", 1f); m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.EnableKeyword("_ALPHAPREMULTIPLY_ON"); m.renderQueue = 3000; m.SetOverrideTag("RenderType", "Transparent");
            m.SetTexture("_BaseMap", tex); m.SetColor("_BaseColor", Color.white);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Texture2D SoftBlob()
        {
            const string path = "Assets/_Project/Art/Desert/Summit_SoftBlob.png";
            if (!System.IO.File.Exists(path))
            {
                var t = new Texture2D(64, 64, TextureFormat.RGBA32, false);
                for (int j = 0; j < 64; j++) for (int i = 0; i < 64; i++)
                {
                    float d = Mathf.Clamp01(Vector2.Distance(new Vector2(i + 0.5f, j + 0.5f), new Vector2(32f, 32f)) / 32f), a = Mathf.Pow(1f - d, 2f) * (1f - d * 0.2f);
                    t.SetPixel(i, j, new Color(a, a, a, a));
                }

                System.IO.File.WriteAllBytes(path, t.EncodeToPNG()); Object.DestroyImmediate(t);
                AssetDatabase.ImportAsset(path);
                var imp = (TextureImporter)AssetImporter.GetAtPath(path); imp.alphaSource = TextureImporterAlphaSource.FromInput; imp.alphaIsTransparency = true; imp.mipmapEnabled = false; imp.wrapMode = TextureWrapMode.Clamp; imp.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>Stock URP particles, no scripts: a flame tongue (28 live particles max) and a few drifting embers per brazier; the particle systems are the pool.</summary>
        private static void AddFlame(Transform parent, Vector3 localPos)
        {
            Texture2D blob = SoftBlob();
            if (_flameMat == null) { _flameMat = FxMat("Summit_Flame", blob); _emberMat = FxMat("Summit_Ember", blob); }
            var go = new GameObject("Flame"); go.transform.SetParent(parent, false); go.transform.localPosition = localPos; go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            var ps = go.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.loop = true; main.playOnAwake = true; main.maxParticles = 28; main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.0f); main.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 1.1f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.45f, 0.8f); main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f); main.gravityModifier = -0.15f; main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = new Color(1f, 0.6f, 0.2f, 1f);
            var em = ps.emission; em.rateOverTime = 24f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 9f; sh.radius = 0.26f;
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.85f, 0.45f), 0f), new GradientColorKey(new Color(1f, 0.42f, 0.08f), 0.45f), new GradientColorKey(new Color(0.35f, 0.08f, 0.02f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.9f, 0.15f), new GradientAlphaKey(0.5f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.55f), new Keyframe(0.3f, 1f), new Keyframe(1f, 0.15f)));
            var rd = go.GetComponent<ParticleSystemRenderer>(); rd.renderMode = ParticleSystemRenderMode.Billboard; rd.sharedMaterial = _flameMat; rd.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; rd.receiveShadows = false;

            var eg = new GameObject("Embers"); eg.transform.SetParent(parent, false); eg.transform.localPosition = localPos + new Vector3(0f, 0.1f, 0f); eg.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            var es = eg.AddComponent<ParticleSystem>(); es.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var em2 = es.main; em2.loop = true; em2.playOnAwake = true; em2.maxParticles = 14; em2.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.6f); em2.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 2.6f);
            em2.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.09f); em2.gravityModifier = -0.05f; em2.simulationSpace = ParticleSystemSimulationSpace.World; em2.startColor = new Color(1f, 0.55f, 0.15f, 1f);
            var ee = es.emission; ee.rateOverTime = 5f;
            var esh = es.shape; esh.shapeType = ParticleSystemShapeType.Cone; esh.angle = 22f; esh.radius = 0.22f;
            var no = es.noise; no.enabled = true; no.strength = 0.7f; no.frequency = 0.6f;
            var ec = es.colorOverLifetime; ec.enabled = true;
            var eg2 = new Gradient(); eg2.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.7f, 0.3f), 0f), new GradientColorKey(new Color(1f, 0.3f, 0.05f), 1f) }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.6f), new GradientAlphaKey(0f, 1f) });
            ec.color = eg2;
            var er = eg.GetComponent<ParticleSystemRenderer>(); er.renderMode = ParticleSystemRenderMode.Billboard; er.sharedMaterial = _emberMat; er.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; er.receiveShadows = false;
            ps.Play(true); es.Play(true);
        }

        private static float YawToward(Vector2 from, Vector2 to) => Mathf.Atan2(to.x - from.x, to.y - from.y) * Mathf.Rad2Deg;

        internal static GameObject Put(GameObject root, string kit, Vector2 xz, float yawDeg, float scale, float y, bool lit = false, bool solid = true)
        {
            GameObject go = DesertRuinKit.Make(kit, solid, scale);
            if (go == null) return null;
            go.transform.SetParent(root.transform, false);
            go.transform.SetPositionAndRotation(new Vector3(xz.x, y, xz.y), Quaternion.Euler(0f, yawDeg, 0f));
            go.transform.localScale = Vector3.one * scale;
            foreach (Transform t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.isStatic = true;
            if (lit)
            {
                var l = new GameObject("BrazierLight").AddComponent<UnityEngine.Light>();
                l.transform.SetParent(go.transform, false); l.transform.localPosition = new Vector3(0f, 2.6f, 0f);
                l.type = LightType.Point; l.range = 11f; l.intensity = 1.9f; l.color = new Color(1f, 0.62f, 0.28f); l.shadows = LightShadows.None;
            }

            return go;
        }
    }
}
