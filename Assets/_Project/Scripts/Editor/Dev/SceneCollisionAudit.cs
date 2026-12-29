using System.Collections.Generic;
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
    /// Collision-fidelity audit of a BUILT scene (python3 Tools/collision_audit.py): for every solid-looking renderer near the route, does the collider the player and the rig
    /// actually meet match what is drawn? Flags: NOCOL (no collider on or touching it), SMALL (the colliders touching it cover under <see cref="MinCoverage"/> of its bounds volume),
    /// THROUGH (an on-foot capsule, 0.3 x 1.75, entering from 4 sides at 2 heights passes into the drawn mesh by more than <see cref="PassDepth"/> in at least half of the rays),
    /// WALL (collider stops the capsule more than 0.5 m short of the drawn surface: invisible wall). Reads the scene, writes Logs/scenecollision_*.txt. Extends FloatAudit / ColliderAudit.MissingColliders,
    /// which only ask "is there ANY collider within three parents".
    /// </summary>
    public static class SceneCollisionAudit
    {
        public const float MinCoverage = 0.4f, PassDepth = 0.25f, Radius = 0.3f, Height = 1.75f;
        private const int ProxyLayer = 30;
        private static string F(float v) => v.ToString("0.0", CultureInfo.InvariantCulture);
        private static readonly string[] Soft = { "leaf", "leaves", "grass", "water", "foam", "sign", "rope", "decal", "shadow", "sky", "cloud", "vine", "flag", "cloth", "banner", "lantern", "light", "glow", "fern", "plant", "bush", "foliage", "smoke", "fire", "flame", "splash", "ripple", "puddle", "sprite", "label", "beam", "marker", "arrow", "ground", "terrain", "road", "track", "path", "graphics", "wheel", "player", "rider", "bird", "fish", "butterfly", "tarp", "canvas", "palm", "_lod", "spire", "dust", "haze", "mist", "tent", "awning", "net" };

        public static void RunDesert() => Run("Assets/_Project/Scenes/Game_Desert.unity", "desert", DesertLayout.Track, DesertLayout.TrackArc, 1e9f, 22f);
        public static void RunAmazon() => Run("Assets/_Project/Scenes/Game_Amazon.unity", "amazon", AmazonLayout.Track, null, 1e9f, 22f);

        private static float DistToRoute(Vector2[] track, float[] arc, float x, float z, out float arcAt)
        {
            float best = float.MaxValue; arcAt = 0f; float run = 0f;
            for (int i = 0; i < track.Length; i++)
            {
                if (arc == null && i > 0) run += Vector2.Distance(track[i - 1], track[i]);
                float dx = track[i].x - x, dz = track[i].y - z, d = dx * dx + dz * dz;
                if (d < best) { best = d; arcAt = arc != null ? arc[i] : run; }
            }

            return Mathf.Sqrt(best);
        }

        private static void Run(string scene, string tag, Vector2[] track, float[] arc, float arcMax, float reach)
        {
            EditorSceneManager.OpenScene(scene);
            Physics.SyncTransforms();
            var rows = new List<(float score, string line)>();
            var cands = new List<(MeshRenderer r, float dist, float arcAt)>();
            int seen = 0, total = 0, small0 = 0, softN = 0, far = 0;
            foreach (MeshRenderer r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                total++;
                if (!r.enabled || !r.gameObject.activeInHierarchy || r.GetComponentInParent<Rigidbody>() != null) continue;
                MeshFilter mf = r.GetComponent<MeshFilter>(); if (mf == null || mf.sharedMesh == null) continue;
                Bounds b = r.bounds;
                float biggest = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
                if (biggest < 0.8f || b.size.x * b.size.y * b.size.z < 0.12f || b.size.y < 0.25f && Mathf.Max(b.size.x, b.size.z) > 3f || biggest > 120f) { small0++; continue; }
                if (r.name.StartsWith("LOD") && r.name.Length <= 5 || r.GetComponentInParent<LODGroup>() != null && r.name.StartsWith("LOD")) continue;   // LOD children duplicate the parent
                string lower = (r.name + "/" + (r.transform.parent != null ? r.transform.parent.name : "")).ToLowerInvariant();
                bool soft = false; foreach (string w in Soft) if (lower.Contains(w)) { soft = true; break; }
                if (soft) { softN++; continue; }
                float d = DistToRoute(track, arc, b.center.x, b.center.z, out float a) - Mathf.Min(b.extents.x, b.extents.z);
                if (d > reach || a > arcMax) { far++; continue; }
                if (mf.sharedMesh.vertexCount > 60000) continue;
                cands.Add((r, d, a)); seen++;
            }

            // proxies for the drawn meshes (private layer), one per candidate
            var proxyRoot = new GameObject("Proxies");
            var proxyOf = new Dictionary<MeshRenderer, Collider>();
            foreach (var c in cands)
            {
                var p = new GameObject("P") { layer = ProxyLayer }; p.transform.SetParent(proxyRoot.transform, false);
                p.transform.SetPositionAndRotation(c.r.transform.position, c.r.transform.rotation); p.transform.localScale = c.r.transform.lossyScale;
                var mc = p.AddComponent<MeshCollider>(); mc.sharedMesh = c.r.GetComponent<MeshFilter>().sharedMesh; proxyOf[c.r] = mc;
            }

            Physics.SyncTransforms();
            int real = ~(1 << ProxyLayer);
            var hits = new Collider[24]; var rch = new RaycastHit[24];
            int nocol = 0, small = 0, through = 0, wall = 0;
            foreach (var c in cands)
            {
                MeshRenderer r = c.r; Bounds b = r.bounds;
                // colliders touching the drawn bounds
                float vol = Mathf.Max(0.001f, b.size.x * b.size.y * b.size.z), covered = 0f; int nc = 0; string cname = "-";
                Bounds u = default; bool have = false;
                int k = Physics.OverlapBoxNonAlloc(b.center, b.extents + Vector3.one * 0.3f, hits, Quaternion.identity, real, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < k; i++)
                {
                    Collider col = hits[i]; if (col is TerrainCollider || col.attachedRigidbody != null && !col.attachedRigidbody.isKinematic) continue;
                    if (col.bounds.size.y > 40f || col.bounds.size.x > 60f && col.bounds.size.z > 60f) continue;
                    nc++; cname = col.name; if (!have) { u = col.bounds; have = true; } else u.Encapsulate(col.bounds);
                }

                if (have)
                {
                    Vector3 mn = Vector3.Max(u.min, b.min), mx = Vector3.Min(u.max, b.max);
                    covered = Mathf.Max(0f, mx.x - mn.x) * Mathf.Max(0f, mx.y - mn.y) * Mathf.Max(0f, mx.z - mn.z) / vol;
                }

                string flags = "";
                if (nc == 0) { flags += " NOCOL"; nocol++; }
                else if (covered < MinCoverage && b.size.y > 0.6f) { flags += " SMALL"; small++; }

                // capsule sweeps from four sides at two heights toward the drawn centre
                int pass = 0, tot = 0, wallN = 0; float worst = 0f;
                Vector3[] dirs = { Vector3.forward, Vector3.back, Vector3.left, Vector3.right };
                float baseY = b.min.y;
                foreach (Vector3 dir in dirs)
                    foreach (float h in new[] { 0.35f, 1.1f })
                    {
                        float y = baseY + h; if (y > b.max.y - 0.05f) continue;
                        float reachD = (Mathf.Abs(dir.x) > 0.5f ? b.extents.x : b.extents.z) + 3f;
                        Vector3 o = new Vector3(b.center.x, y, b.center.z) - dir * reachD;
                        if (!Physics.Raycast(o, dir, out RaycastHit vh, reachD * 2f, 1 << ProxyLayer, QueryTriggerInteraction.Ignore) || vh.collider != proxyOf[r]) continue;
                        tot++;
                        Vector3 p0 = new Vector3(o.x, y - 0.2f + Radius, o.z), p1 = new Vector3(o.x, y - 0.2f + Height - Radius, o.z);
                        int n = Physics.CapsuleCastNonAlloc(p0, p1, Radius, dir, rch, reachD * 2f, real, QueryTriggerInteraction.Ignore);
                        float tr = float.MaxValue;
                        for (int i = 0; i < n; i++) { if (rch[i].collider is TerrainCollider) continue; if (rch[i].distance < tr) tr = rch[i].distance; }
                        float depth = tr == float.MaxValue ? 9f : tr - (vh.distance - Radius);
                        if (depth > PassDepth) { pass++; if (depth > worst) worst = depth; } else if (depth < -0.5f) wallN++;
                    }

                if (tot >= 2 && pass * 2 >= tot && !flags.Contains("NOCOL")) { flags += " THROUGH"; through++; }
                if (tot >= 2 && wallN * 2 >= tot) { flags += " WALL"; wall++; }
                if (flags.Length == 0) continue;
                float score = (flags.Contains("NOCOL") ? 10f : 0f) + (flags.Contains("THROUGH") ? 6f : 0f) + (flags.Contains("SMALL") ? 3f : 0f) + (flags.Contains("WALL") ? 1f : 0f) + Mathf.Log10(1f + vol) * 2f - c.dist * 0.05f;
                rows.Add((score, string.Format("{0}|{1}|{2}|at ({3},{4},{5})|size ({6},{7},{8})|cover {9}|colliders {10} ({11})|rays {12}/{13} worst {14}m|arc {15}|dist {16}", flags.Trim(), r.name, Path(r.transform), F(b.center.x), F(b.center.y), F(b.center.z), F(b.size.x), F(b.size.y), F(b.size.z), covered.ToString("0.00", CultureInfo.InvariantCulture), nc, cname, pass, tot, F(worst), F(c.arcAt), F(c.dist))));
            }

            rows.Sort((x, y) => y.score.CompareTo(x.score));
            var sb = new StringBuilder();
            sb.AppendLine("SCENECOLLISION " + tag + " renderers " + total + " (sizeFiltered " + small0 + ", soft " + softN + ", farFromRoute " + far + ") candidates " + seen + " NOCOL " + nocol + " SMALL " + small + " THROUGH " + through + " WALL " + wall + " (arc <= " + F(arcMax) + ", within " + F(reach) + " m of the route)");
            foreach (var r in rows) sb.AppendLine(r.line);
            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/scenecollision_" + tag + ".txt", sb.ToString());
            Debug.Log("[SCENECOLLISION] " + sb.ToString().Split('\n')[0]);
            Object.DestroyImmediate(proxyRoot);
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        private static string Path(Transform t)
        {
            string p = t.name;
            for (int i = 0; i < 4 && t.parent != null; i++) { t = t.parent; p = t.name + "/" + p; }
            return p;
        }
    }
}
