using System.Collections.Generic;
using System.Text;
using FragileCargo.Core.Level;
using FragileCargo.Game.Art;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FragileCargo.Game.Tests
{
    /// <summary>
    /// HORIZON2 horizon probe: from a route pose every 200 m of track (2.8 m eye height) eight horizontal rays are cast against every renderer in the built desert scene. Whatever a ray meets must not be an
    /// untextured / default / error material or a big flat untextured plane (the "grey slab on the horizon" and "flat backdrop card" bug class); the distant-range ring must exist. Fails with the offender's name.
    /// Reads Assets/_Project/Scenes/Game_Desert.unity; ignored when it has not been built.
    /// </summary>
    public class HorizonProbeTests
    {
        private const string ScenePath = "Assets/_Project/Scenes/Game_Desert.unity";
        private const float Spacing = 200f, EyeHeight = 2.8f, FlatPlane = 120f;

        internal static string Offence(Renderer r)
        {
            Vector3 s = r.bounds.size; float wide = Mathf.Max(s.x, s.z);
            foreach (Material m in r.sharedMaterials)
            {
                if (m == null || m.shader == null) return "null material";
                string sh = m.shader.name, n = m.name;
                if (sh == "FragileCargo/HorizonRing") continue;   // the ring is deliberately flat colour: Atmosphere.shader strata-tints and hazes it
                if (sh.StartsWith("Hidden/") || sh.Contains("InternalError") || sh == "Standard" || sh == "Sprites/Default" || sh == "Unlit/Color") return "default/error shader " + sh;
                if (n.StartsWith("Default-") || n == "Default" || n == "Lit") return "default material " + n;
                bool textured = (m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") != null) || (m.HasProperty("_MainTex") && m.GetTexture("_MainTex") != null) || (m.HasProperty("_BumpMap") && m.GetTexture("_BumpMap") != null);
                bool water = n.Contains("Water") || sh.Contains("Water");
                if (wide > FlatPlane && s.y < 0.02f * wide && !textured && !water && !n.Contains("Terrain") && !sh.Contains("Terrain")) return "big flat untextured plane (" + n + ", " + sh + ", " + wide.ToString("F0") + " m wide)";
            }
            return null;
        }

        private static string Path(Transform t) { var sb = new StringBuilder(t.name); for (var p = t.parent; p != null; p = p.parent) sb.Insert(0, p.name + "/"); return sb.ToString(); }

        [Test]
        public void NoGreyOrDefaultPlaneOnTheHorizonFromAnyRoutePose()
        {
            if (!System.IO.File.Exists(ScenePath)) Assert.Ignore("Game_Desert.unity not built");
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Assert.That(Object.FindFirstObjectByType<HorizonRing>(), Is.Not.Null, "the distant-range ring (HorizonRing) is missing from the desert scene");

            var rends = new List<Renderer>();
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (r.enabled && !(r is ParticleSystemRenderer) && r.GetComponent<TerrainCollider>() == null && r.GetComponent<MeshFilter>() != null) rends.Add(r);
            Assert.That(rends.Count, Is.GreaterThan(100), "probe scanned almost nothing: wrong scene?");

            var bad = new SortedSet<string>(); int poses = 0, rays = 0;
            Vector2[] tr = DesertLayout.Track; float acc = Spacing;
            for (int i = 1; i < tr.Length; i++)
            {
                acc += Vector2.Distance(tr[i], tr[i - 1]);
                if (acc < Spacing) continue;
                acc = 0f; poses++;
                var o = new Vector3(tr[i].x, DesertHeight.Height(tr[i].x, tr[i].y) + EyeHeight, tr[i].y);
                for (int k = 0; k < 8; k++)
                {
                    float a = k * Mathf.PI / 4f; var ray = new Ray(o, new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a))); rays++;
                    foreach (var r in rends)
                    {
                        if (!r.bounds.IntersectRay(ray, out float t) || t > 1400f) continue;
                        string why = Offence(r);
                        if (why != null) bad.Add(why + " : " + Path(r.transform) + " (pose " + o.ToString("F0") + ", dir " + k * 45 + ")");
                    }
                }
            }
            TestContext.WriteLine("horizon probe: " + poses + " poses, " + rays + " rays, " + rends.Count + " renderers, offences " + bad.Count);
            foreach (string b in bad) TestContext.WriteLine("  " + b);
            Assert.That(poses, Is.GreaterThan(10));
            Assert.That(bad, Is.Empty, "grey / default / untextured plane on the horizon:\n" + string.Join("\n", bad));
        }
    }
}
