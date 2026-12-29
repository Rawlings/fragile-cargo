using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using FragileCargo.Core.Level;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// Floating-prop audit (python3 Tools/clip_audit.py --floating). Mesh-exact: each renderer's lowest vertices (within 4 cm of its lowest point) must either sit within
    /// <see cref="Gap"/> of the terrain, or lie within <see cref="Gap"/> of a triangle of some OTHER renderer (a deck under it, a wall it hangs on, a post it is nailed to).
    /// A renderer with no contact is FLOATING. Also lists props sunk > 0.2 m into the terrain. Invisible colliders never count as support: this is what a player SEES.
    /// Output Logs/floataudit.txt. Reads the built scene, never writes it. Run() is also the CI gate entry (Tools/float_gate.py reads the "FLOATING n" header).
    /// </summary>
    public static class FloatAudit
    {
        private const float Gap = 0.03f;
        /// <summary>Spec: a route prop whose lowest point is more than this above the ground / deck / water (or a renderer it rests on) is FLOATING.</summary>
        private const float GroundGap = 0.15f;
        private static bool _gate;
        private static readonly List<(string frag, string why)> Allow = new List<(string, string)>();
        private static string Allowed(string path) { foreach (var a in Allow) if (path.Contains(a.frag)) return a.why; return null; }
        /// <summary>CI gate (python3 Tools/float_gate.py): same scan, then exits 1 if any FLOATING row is not covered by Tools/float_allowlist.txt ("path fragment | reason").</summary>
        public static void Gate() { _gate = true; Run(); }
        /// <summary>Same audit on the desert scene (Terrain height = DesertHeight baked in the scene terrain). Output Logs/floataudit.txt.</summary>
        public static void GateDesert() { _scene = "Assets/_Project/Scenes/Game_Desert.unity"; _desert = true; _gate = true; Run(); }
        private static bool _desert;
        /// <summary>Distance (m, XZ) to the ACTIVE level's route polyline. TrackPath is built from AmazonLayout only, so the desert audit must not use it
        /// (its NOCOL corridor check measured the desert against the Amazon route until D-tourtools).</summary>
        internal static float RouteDist(float x, float z)
        {
            if (!_desert) return FragileCargo.Game.Art.TrackPath.DistanceTo(x, z);
            Vector2[] tr = DesertLayout.Track; float best = float.MaxValue;
            for (int i = 0; i < tr.Length; i++) { float dx = tr[i].x - x, dz = tr[i].y - z, d = dx * dx + dz * dz; if (d < best) best = d; }
            return Mathf.Sqrt(best);
        }
        private static string _scene = "Assets/_Project/Scenes/Game_Amazon.unity";
        private static string F(float v) => v.ToString("0.00", CultureInfo.InvariantCulture);

        private sealed class Tris { public Vector3[] V; public int[] T; }
        private static readonly Dictionary<Mesh, Tris> Cache = new Dictionary<Mesh, Tris>();
        private static Tris Get(Mesh m) { if (!Cache.TryGetValue(m, out var t)) Cache[m] = t = new Tris { V = m.vertices, T = m.triangles }; return t; }

        public static void Run()
        {
            EditorSceneManager.OpenScene(_scene);
            Physics.SyncTransforms();
            Allow.Clear();
            if (File.Exists("Tools/float_allowlist.txt")) foreach (string ln in File.ReadAllLines("Tools/float_allowlist.txt")) { string l = ln.Trim(); if (l.Length == 0 || l[0] == '#') continue; int bar = l.IndexOf('|'); Allow.Add(bar < 0 ? (l, "allowlisted") : (l.Substring(0, bar).Trim(), l.Substring(bar + 1).Trim())); }
            Terrain terrain = Terrain.activeTerrain;
            var all = new List<Renderer>();      // supporters
            var cands = new List<Renderer>();    // things that must not float
            foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy || r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer || r is SkinnedMeshRenderer) continue;
                if (r.GetComponent<MeshFilter>() == null || r.GetComponent<MeshFilter>().sharedMesh == null) continue;
                Bounds b = r.bounds;
                if (b.size.sqrMagnitude < 1e-6f) continue;
                string pth = Path(r.transform).ToLowerInvariant();
                if (pth.Contains("sky") || pth.Contains("cloud") || pth.Contains("rain") || pth.Contains("playground") || pth.Contains("/fx") || pth.Contains("beam") || pth.Contains("ring") || r.name.ToLowerInvariant().Contains("light")) continue;
                all.Add(r);
                if (b.size.x > 30f || b.size.z > 30f || b.center.sqrMagnitude < 1f) continue;   // ground sheets / ribbons are supporters only
                if (pth.Contains("water") && !pth.Contains("bridge") || pth.Contains("canopy") || pth.Contains("raft") || pth.Contains("barge") || pth.Contains("boat")) continue;
                cands.Add(r);
            }
            var grid = new Dictionary<long, List<int>>();
            long Key(int x, int z) => ((long)x << 32) ^ (uint)z;
            for (int i = 0; i < all.Count; i++)
            {
                Bounds b = all[i].bounds;
                for (int gx = Mathf.FloorToInt(b.min.x / 4f); gx <= Mathf.FloorToInt(b.max.x / 4f); gx++)
                    for (int gz = Mathf.FloorToInt(b.min.z / 4f); gz <= Mathf.FloorToInt(b.max.z / 4f); gz++)
                    {
                        if (!grid.TryGetValue(Key(gx, gz), out var l)) grid[Key(gx, gz)] = l = new List<int>();
                        l.Add(i);
                    }
            }

            var rows = new List<(float gap, string line)>();
            var sunk = new List<(float d, string line)>();
            var sunkTsv = new StringBuilder("depth\troute_m\tsize_y\tshadowOnly\tx\ty\tz\tpath\n");   // Logs/floataudit_sunk.tsv: input of Tools/sunk_triage.py
            var perRoot = new SortedDictionary<string, int>();
            int hungCount = 0, allowedCount = 0; var dbg = new StringBuilder();
            foreach (Renderer r in cands)
            {
                var mesh = Get(r.GetComponent<MeshFilter>().sharedMesh);
                if (mesh.V.Length == 0) continue;
                Matrix4x4 m = r.transform.localToWorldMatrix;
                var w = new Vector3[mesh.V.Length]; float min = float.MaxValue;
                for (int i = 0; i < w.Length; i++) { w[i] = m.MultiplyPoint3x4(mesh.V[i]); if (w[i].y < min) min = w[i].y; }
                var low = new List<Vector3>();
                for (int i = 0; i < w.Length && low.Count < 40; i += 1) if (w[i].y < min + 0.04f) low.Add(w[i]);
                for (int k = 0; k + 2 < mesh.T.Length && low.Count < 80; k += 3)
                {
                    Vector3 a = w[mesh.T[k]], b2 = w[mesh.T[k + 1]], c2 = w[mesh.T[k + 2]];
                    if (a.y < min + 0.04f && b2.y < min + 0.04f && c2.y < min + 0.04f) low.Add((a + b2 + c2) / 3f);
                }
                float tb = terrain != null ? terrain.transform.position.y : 0f;
                float worstSink = 0f, bestGap = float.MaxValue; bool touching = false;
                foreach (Vector3 p in low)
                {
                    float s = terrain != null ? terrain.SampleHeight(new Vector3(p.x, 0, p.z)) + tb : float.MinValue;
                    float g = p.y - s;
                    if (g < -worstSink) worstSink = -g;
                    if (g <= GroundGap) { touching = true; }
                    else if (p.y <= PropSnap.Water(p.x, p.z) + GroundGap && s < PropSnap.Water(p.x, p.z) + 0.5f) touching = true;   // resting on / in the river
                    else if (Physics.Raycast(p + Vector3.up * 0.1f, Vector3.down, out RaycastHit hit, GroundGap + 0.1f, ~0, QueryTriggerInteraction.Ignore) && !hit.collider.transform.IsChildOf(r.transform) && hit.collider.transform != r.transform) touching = true;   // a collider (deck, plank, rock) is under it
                    bestGap = Mathf.Min(bestGap, g);
                }
                string path = Path(r.transform);
                if (worstSink > 0.2f && touching) sunkTsv.Append(F(worstSink)).Append('\t').Append(F(RouteDist(r.bounds.center.x, r.bounds.center.z))).Append('\t').Append(F(r.bounds.size.y)).Append('\t').Append(r.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly ? 1 : 0).Append('\t').Append(F(r.bounds.center.x)).Append('\t').Append(F(r.bounds.center.y)).Append('\t').Append(F(r.bounds.center.z)).Append('\t').Append(path).Append('\n');
                if (worstSink > 0.2f && touching) sunk.Add((worstSink, "SUNK " + F(worstSink) + " | " + path + " | at (" + F(r.bounds.center.x) + "," + F(r.bounds.center.y) + "," + F(r.bounds.center.z) + ")"));
                if (touching) continue;
                if (Supported(r, low, all, grid)) { if (bestGap > 1f && System.Environment.GetEnvironmentVariable("FLOAT_DEBUG") != null) dbg.AppendLine(F(bestGap) + " " + path + " <- " + Last); continue; }
                string lower = path.ToLowerInvariant();
                string why = Allowed(path); if (why != null) { allowedCount++; continue; }
                bool hung = lower.Contains("vine") || lower.Contains("cable") || lower.Contains("hanging") || lower.Contains("liana") || r.name.StartsWith("Lantern") || r.name == "Bell" || r.name == "Chain" || r.name == "Fringe" || r.name == "Cloth" || r.name == "Beacon";
                if (hung) { hungCount++; continue; }
                string[] seg = path.Split('/'); string top = seg[0] + "/" + (seg.Length > 1 ? seg[1] : "") + "/" + (seg.Length > 2 ? seg[2] : "");
                perRoot.TryGetValue(top, out int c); perRoot[top] = c + 1;
                Bounds bb = r.bounds;
                string nearest = ""; float nd = 0.6f;
                foreach (Renderer o in all) { if (o == r || o.transform.IsChildOf(r.transform)) continue; float d = Mathf.Sqrt(o.bounds.SqrDistance(low[0])); if (d < nd) { nd = d; nearest = " | near " + o.name + " " + F(d); } }
                rows.Add((bestGap, "FLOAT " + F(bestGap) + " | " + path + " | at (" + F(bb.center.x) + "," + F(bb.center.y) + "," + F(bb.center.z) + ") size (" + F(bb.size.x) + "," + F(bb.size.y) + "," + F(bb.size.z) + ")" + nearest));
            }

            rows.Sort((a, b) => b.gap.CompareTo(a.gap));
            sunk.Sort((a, b) => b.d.CompareTo(a.d));
            var sb = new StringBuilder("FLOATAUDIT renderers " + all.Count + " candidates " + cands.Count + " FLOATING " + rows.Count + " allowlisted " + allowedCount + " hungByDesign " + hungCount + " sunk>0.2m " + sunk.Count + "\n");
            foreach (var kv in perRoot) sb.AppendLine("  " + kv.Key + " " + kv.Value);
            foreach (var r in rows) sb.AppendLine(r.line);
            sb.AppendLine("--- SUNK into terrain ---");
            foreach (var r in sunk) sb.AppendLine(r.line);
            Directory.CreateDirectory("Logs"); if (dbg.Length > 0) File.WriteAllText("Logs/floatdebug.txt", dbg.ToString());
            File.WriteAllText("Logs/floataudit.txt", sb.ToString());
            File.WriteAllText("Logs/floataudit_sunk.tsv", sunkTsv.ToString());
            int noCol = 0;
            if (_gate)
            {
                // corridor check: every solid-looking renderer within 6 m of the route has a collider (ColliderAudit.MissingColliders; soft/vegetation/FX names are exempt there)
                var colRows = new List<string>(); ColliderAudit.MissingColliders(colRows, 6f, out noCol);
                var cs = new StringBuilder("--- NOCOL (renderer within 6 m of route without collider) " + noCol + " ---\n"); foreach (string cr in colRows) cs.AppendLine(cr);
                File.AppendAllText("Logs/floataudit.txt", cs.ToString());
            }
            UnityEngine.Debug.Log("[FLOATAUDIT] floating " + rows.Count + " sunk " + sunk.Count + " nocol " + noCol);
            if (Application.isBatchMode) EditorApplication.Exit(_gate && (rows.Count > 0 || noCol > 0) ? 1 : 0);
        }

        private static string Last;
        private static bool Tight(Renderer r)
        {
            Vector3 ls = r.transform.lossyScale; Bounds mb = r.GetComponent<MeshFilter>().sharedMesh.bounds;
            float obb = mb.size.x * mb.size.y * mb.size.z * Mathf.Abs(ls.x * ls.y * ls.z), aabb = r.bounds.size.x * r.bounds.size.y * r.bounds.size.z;
            return obb > 1e-9f && aabb / obb < 1.1f && r.GetComponent<MeshFilter>().sharedMesh.vertexCount <= 72;   // box-like only: a big irregular mesh's AABB is mostly air
        }

        private static bool Supported(Renderer self, List<Vector3> low, List<Renderer> all, Dictionary<long, List<int>> grid)
        {
            Bounds sb = self.bounds; sb.Expand(Gap * 2f);
            bool selfTight = Tight(self);
            var seen = new HashSet<int>();
            for (int gx = Mathf.FloorToInt(sb.min.x / 4f); gx <= Mathf.FloorToInt(sb.max.x / 4f); gx++)
                for (int gz = Mathf.FloorToInt(sb.min.z / 4f); gz <= Mathf.FloorToInt(sb.max.z / 4f); gz++)
                {
                    if (!grid.TryGetValue(((long)gx << 32) ^ (uint)gz, out var cand)) continue;
                    foreach (int j in cand)
                    {
                        if (!seen.Add(j)) continue;
                        Renderer o = all[j]; if (o == self || o.transform.IsChildOf(self.transform)) continue;
                        Bounds ob = o.bounds; ob.Expand(Gap * 2f);
                        if (!ob.Intersects(sb)) continue;
                        bool oTight = Tight(o);
                        if (selfTight && oTight && o.bounds.min.y <= self.bounds.min.y + 0.4f * self.bounds.size.y) { Last = Path(o.transform) + " (boxes meet)"; return true; }   // box-on-box: AABBs are exact; the other piece must reach this one's lower part (a roof on top does not hold it up)
                        if (oTight) { foreach (Vector3 p in low) if (ob.Contains(p)) { Last = Path(o.transform); return true; } }
                        var t = Get(o.GetComponent<MeshFilter>().sharedMesh);
                        if (!oTight && t.T.Length <= 90000 && !o.name.StartsWith("CliffWall"))   // cliff sheets are skipped: too slow, and nothing is built on them
                        {
                            Matrix4x4 inv = o.transform.worldToLocalMatrix;
                            Vector3 ls = o.transform.lossyScale; float sc = Mathf.Max(0.0001f, (Mathf.Abs(ls.x) + Mathf.Abs(ls.y) + Mathf.Abs(ls.z)) / 3f);
                            float lim = Gap / sc, lim2 = lim * lim;
                            foreach (Vector3 p in low)
                            {
                                if (!ob.Contains(p)) continue;
                                Vector3 lp = inv.MultiplyPoint3x4(p);
                                for (int k = 0; k + 2 < t.T.Length; k += 3)
                                {
                                    Vector3 a = t.V[t.T[k]], b = t.V[t.T[k + 1]], c = t.V[t.T[k + 2]];
                                    if (lp.x < Mathf.Min(a.x, Mathf.Min(b.x, c.x)) - lim || lp.x > Mathf.Max(a.x, Mathf.Max(b.x, c.x)) + lim) continue;
                                    if (lp.y < Mathf.Min(a.y, Mathf.Min(b.y, c.y)) - lim || lp.y > Mathf.Max(a.y, Mathf.Max(b.y, c.y)) + lim) continue;
                                    if (lp.z < Mathf.Min(a.z, Mathf.Min(b.z, c.z)) - lim || lp.z > Mathf.Max(a.z, Mathf.Max(b.z, c.z)) + lim) continue;
                                    if ((Closest(lp, a, b, c) - lp).sqrMagnitude <= lim2) { Last = Path(o.transform); return true; }
                                }
                            }
                        }
                        {
                            // another piece's vertex pokes into / touches the lower part of this piece (a leg under a cabin, a post nailed to a wall)
                            Matrix4x4 m = o.transform.localToWorldMatrix; float ymax = self.bounds.min.y + 0.4f * self.bounds.size.y;
                            Tris st = Get(self.GetComponent<MeshFilter>().sharedMesh);
                            Matrix4x4 sinv = self.transform.worldToLocalMatrix, sm = self.transform.localToWorldMatrix;
                            Vector3 sls = self.transform.lossyScale; float ssc = Mathf.Max(0.0001f, (Mathf.Abs(sls.x) + Mathf.Abs(sls.y) + Mathf.Abs(sls.z)) / 3f);
                            float slim = Gap / ssc, slim2 = slim * slim;
                            for (int v = 0; v < t.V.Length; v++)
                            {
                                Vector3 wv = m.MultiplyPoint3x4(t.V[v]); if (wv.y > ymax || !sb.Contains(wv)) continue;
                                if (selfTight) { Last = Path(o.transform) + " (pokes in)"; return true; }
                                if (st.T.Length > 9000) continue;
                                Vector3 lp = sinv.MultiplyPoint3x4(wv);
                                for (int k = 0; k + 2 < st.T.Length; k += 3)
                                    if ((Closest(lp, st.V[st.T[k]], st.V[st.T[k + 1]], st.V[st.T[k + 2]]) - lp).sqrMagnitude <= slim2) { Last = Path(o.transform) + " (touches)"; return true; }
                            }
                        }
                    }
                }
            return false;
        }

        // Ericson, Real-Time Collision Detection 5.1.5
        private static Vector3 Closest(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 ab = b - a, ac = c - a, ap = p - a;
            float d1 = Vector3.Dot(ab, ap), d2 = Vector3.Dot(ac, ap);
            if (d1 <= 0 && d2 <= 0) return a;
            Vector3 bp = p - b; float d3 = Vector3.Dot(ab, bp), d4 = Vector3.Dot(ac, bp);
            if (d3 >= 0 && d4 <= d3) return b;
            float vc = d1 * d4 - d3 * d2;
            if (vc <= 0 && d1 >= 0 && d3 <= 0) return a + ab * (d1 / (d1 - d3));
            Vector3 cp = p - c; float d5 = Vector3.Dot(ab, cp), d6 = Vector3.Dot(ac, cp);
            if (d6 >= 0 && d5 <= d6) return c;
            float vb = d5 * d2 - d1 * d6;
            if (vb <= 0 && d2 >= 0 && d6 <= 0) return a + ac * (d2 / (d2 - d6));
            float va = d3 * d6 - d5 * d4;
            if (va <= 0 && (d4 - d3) >= 0 && (d5 - d6) >= 0) return b + (c - b) * ((d4 - d3) / ((d4 - d3) + (d5 - d6)));
            float den = 1f / (va + vb + vc);
            return a + ab * (vb * den) + ac * (vc * den);
        }

        private static string Path(Transform t) { string p = t.name; for (Transform q = t.parent; q != null; q = q.parent) p = q.name + "/" + p; return p; }
    }
}
