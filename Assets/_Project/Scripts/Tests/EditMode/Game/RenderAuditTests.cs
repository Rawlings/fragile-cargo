using System.Collections.Generic;
using System.Text;
using FragileCargo.Core.Level;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FragileCargo.Game.Tests
{
    /// <summary>
    /// Lane RIMMESH render audit: no MeshRenderer within 30 m of the desert route may use a default / missing / error material, and no chunky piece (>= 5 m, not a thin strip) may use the flat-colour "Stone" material (the vertex-coloured prop style is deliberate, so other flat colours are not flagged); flat untextured
    /// colour. This is what produced the "big brown box on the road" (a flat-coloured Unity cube primitive). Reads the built Game_Desert scene; ignored when it has not been built.
    /// </summary>
    public class RenderAuditTests
    {
        private const string ScenePath = "Assets/_Project/Scenes/Game_Desert.unity";
        private const float RouteRange = 30f, BigSize = 5f, ThinSize = 0.6f;

        internal static List<string> Audit(out int scanned)
        {
            var bad = new List<string>(); scanned = 0;
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (!r.enabled || r.GetComponent<TerrainCollider>() != null) continue;
                Vector3 c = r.bounds.center;
                DesertLayout.NearestTrack(new Vector2(c.x, c.z), RouteRange + 0.5f * Mathf.Max(r.bounds.size.x, r.bounds.size.z), out float d, out _);
                if (d > RouteRange) continue;
                scanned++;
                Vector3 s = r.bounds.size; float mx = Mathf.Max(s.x, Mathf.Max(s.y, s.z)), mn = Mathf.Min(s.x, Mathf.Min(s.y, s.z));
                foreach (Material m in r.sharedMaterials)
                {
                    string why = null;
                    if (m == null || m.shader == null) why = "null material";
                    else
                    {
                        string sh = m.shader.name, n = m.name;
                        if (sh.StartsWith("Hidden/") || sh.Contains("InternalError") || sh == "Standard" || sh == "Sprites/Default") why = "default/error shader " + sh;
                        else if (n.StartsWith("Default-") || n == "Lit" || n == "Default") why = "default material " + n;
                        else if (IsFlatUntexturedRoute(m, n, sh, mx, mn)) why = "flat/untextured route material (" + n + ", " + sh + ")";
                        else if (n.StartsWith("Stone") && r.transform.parent != null && r.transform.parent.name == "DesertChallenges" && mx >= BigSize && mn >= ThinSize && m.renderQueue < 3000 && sh.StartsWith("Universal Render Pipeline/") && !sh.Contains("Unlit")
                                 && m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") == null) why = "big untextured flat colour (" + n + ")";
                    }
                    if (why != null) { bad.Add(why + " : " + Path(r.transform) + " size " + s.ToString("F0") + " " + d.ToString("F0") + " m from route"); break; }
                }
            }
            return bad;
        }

        /// <summary>BLDGATE: a chunky (>= 5 m) opaque lit route mesh whose material has no base/normal texture at all is a flat colour block (the old archgate facade). Rock roles, terrain splat and vertex-coloured props are excluded by name.</summary>
        private static bool IsFlatUntexturedRoute(Material m, string n, string sh, float mx, float mn)
        {
            if (mx < BigSize || mn < ThinSize || m.renderQueue >= 3000 || !sh.StartsWith("Universal Render Pipeline/") || sh.Contains("Unlit") || sh.Contains("Particles")) return false;
            if (n.StartsWith("Stone") || n.StartsWith("Terrain") || n.Contains("Vertex") || n.Contains("Water")) return false;
            if (!m.HasProperty("_BaseMap") || m.GetTexture("_BaseMap") != null) return false;
            return !(m.HasProperty("_BumpMap") && m.GetTexture("_BumpMap") != null);
        }

        private static string Path(Transform t) { var sb = new StringBuilder(t.name); for (var p = t.parent; p != null; p = p.parent) sb.Insert(0, p.name + "/"); return sb.ToString(); }

        [Test]
        public void NoDefaultOrUntexturedMaterialsNearTheDesertRoute()
        {
            if (!System.IO.File.Exists(ScenePath)) Assert.Ignore("Game_Desert.unity not built");
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var bad = Audit(out int scanned);
            TestContext.WriteLine("render audit: scanned " + scanned + ", flagged " + bad.Count);
            foreach (string b in bad) TestContext.WriteLine("  " + b);
            Assert.That(scanned, Is.GreaterThan(100), "audit scanned almost nothing: wrong scene?");
            Assert.That(bad, Is.Empty, "default / untextured materials within 30 m of the route:\n" + string.Join("\n", bad));
        }

        // ---- STRETCH: UV-to-world texel ratio on steep faces (vertical texture streaking) ----
        private const float SteepDeg = 50f;

        /// <summary>For every readable route mesh, the UV anisotropy (larger/smaller singular value of the UV-to-world Jacobian, area weighted) over triangles steeper than 50 deg. 1 = square texels; >4 reads as streaks.</summary>
        internal static List<string> StretchAudit(out int meshes, out int steepTris, out int unreadable, out float terrainSteepFrac, out float terrainMeanStretch)
        {
            var rows = new List<(float aniso, string line)>(); meshes = 0; steepTris = 0; unreadable = 0; terrainSteepFrac = 0f; terrainMeanStretch = 1f;
            float cosLim = Mathf.Cos(SteepDeg * Mathf.Deg2Rad);
            foreach (var mf in Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                var mr = mf.GetComponent<MeshRenderer>(); Mesh m = mf.sharedMesh;
                if (mr == null || !mr.enabled || m == null) continue;
                Vector3 c = mr.bounds.center;
                DesertLayout.NearestTrack(new Vector2(c.x, c.z), RouteRange + 0.5f * Mathf.Max(mr.bounds.size.x, mr.bounds.size.z), out float d, out _);
                if (d > RouteRange) continue;
                if (!m.isReadable) { unreadable++; continue; }
                var v = m.vertices; var uv = m.uv; var tri = m.triangles; if (uv.Length != v.Length) continue;
                var l2w = mf.transform.localToWorldMatrix;
                double sA = 0, sB = 0, sC = 0, wsum = 0; int n = 0;   // area-weighted accumulation of the UV metric tensor E,F,G
                for (int i = 0; i < tri.Length; i += 3)
                {
                    Vector3 a = l2w.MultiplyPoint3x4(v[tri[i]]), b = l2w.MultiplyPoint3x4(v[tri[i + 1]]), cc = l2w.MultiplyPoint3x4(v[tri[i + 2]]);
                    Vector3 nrm = Vector3.Cross(b - a, cc - a); float area = nrm.magnitude * 0.5f; if (area < 1e-5f) continue;
                    if (Mathf.Abs(nrm.normalized.y) > cosLim) continue;   // not steep
                    Vector2 u0 = uv[tri[i]], u1 = uv[tri[i + 1]], u2 = uv[tri[i + 2]];
                    Vector2 du1 = u1 - u0, du2 = u2 - u0; float det = du1.x * du2.y - du1.y * du2.x; if (Mathf.Abs(det) < 1e-12f) continue;
                    Vector3 e1 = b - a, e2 = cc - a;   // world derivatives of position wrt u and v
                    Vector3 pu = (e1 * du2.y - e2 * du1.y) / det, pv = (e2 * du1.x - e1 * du2.x) / det;
                    sA += Vector3.Dot(pu, pu) * area; sB += Vector3.Dot(pu, pv) * area; sC += Vector3.Dot(pv, pv) * area; wsum += area; n++;
                }
                if (n == 0) continue;
                meshes++; steepTris += n;
                double E = sA / wsum, F = sB / wsum, G = sC / wsum, tr = E + G, disc = System.Math.Sqrt(System.Math.Max(0, (E - G) * (E - G) + 4 * F * F));
                double l1 = 0.5 * (tr + disc), l2 = System.Math.Max(0.5 * (tr - disc), 1e-12);
                float aniso = (float)System.Math.Sqrt(l1 / l2);
                rows.Add((aniso, mf.name + " aniso " + aniso.ToString("F2") + " (" + n + " steep tris, " + System.Math.Sqrt(E).ToString("F1") + " x " + System.Math.Sqrt(G).ToString("F1") + " m/uv) " + Path(mf.transform)));
            }
            // terrain: UVs are the top-down world XZ, so a face at slope angle t has texel stretch 1/cos(t); the desert shader re-projects steep faces triplanar (_StrataOn)
            double sumStretch = 0; int tn = 0, steep = 0;
            foreach (var t in Terrain.activeTerrains)
            {
                var td = t.terrainData; if (td == null) continue;
                for (int zi = 0; zi < 256; zi++) for (int xi = 0; xi < 256; xi++)
                {
                    float ny = td.GetInterpolatedNormal(xi / 255f, zi / 255f).y; tn++;
                    if (ny < cosLim) { steep++; sumStretch += 1.0 / Mathf.Max(ny, 0.05f); }
                }
            }
            if (tn > 0) { terrainSteepFrac = steep / (float)tn; terrainMeanStretch = steep > 0 ? (float)(sumStretch / steep) : 1f; }
            rows.Sort((x, y) => y.aniso.CompareTo(x.aniso));
            var outp = new List<string>(); foreach (var r in rows) outp.Add(r.line);
            return outp;
        }

        [Test]
        public void SteepFacesDoNotStretchTheirTexturesBadly()
        {
            if (!System.IO.File.Exists(ScenePath)) Assert.Ignore("Game_Desert.unity not built");
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var rows = StretchAudit(out int meshes, out int tris, out int unreadable, out float tFrac, out float tStretch);
            TestContext.WriteLine("stretch audit: " + meshes + " route meshes with steep faces (" + tris + " tris, " + unreadable + " unreadable skipped); terrain steep fraction " + (tFrac * 100f).ToString("F1") + " % with mean top-down stretch x" + tStretch.ToString("F1") + " (shader re-projects triplanar)");
            for (int i = 0; i < Mathf.Min(15, rows.Count); i++) TestContext.WriteLine("  " + rows[i]);
            Assert.That(tStretch, Is.LessThan(12f), "terrain steep faces are stretched far beyond what the triplanar path can hide");
        }
    }
}
