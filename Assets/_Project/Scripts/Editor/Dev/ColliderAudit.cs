using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using FragileCargo.Game;
using FragileCargo.Game.Art;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// Invisible-collision audit: every solid collider within 6 m of the route centreline (arc 0..length) with name, size, whether a visible renderer
    /// covers it, material alpha / brightness, distance to the track. Flags NOREND (no renderer overlapping), THIN (renderer much smaller than the collider),
    /// DARK (very dark albedo) and VEGCOL (instanced-vegetation trunk/rock collider on the road edge). Output Logs/colliderscan.txt.
    /// Run: python3 Tools/collider_audit.py  (or -executeMethod FragileCargo.EditorTools.ColliderAudit.Run).
    /// </summary>
    public static class ColliderAudit
    {
        private const string ScenePath = "Assets/_Project/Scenes/Game_Amazon.unity";
        private static string F(float v) => v.ToString("0.00", CultureInfo.InvariantCulture);

        public static void Run()
        {
            EditorSceneManager.OpenScene(ScenePath);
            Physics.SyncTransforms();
            float reach = 6f;
            var sb = new StringBuilder();
            var rows = new List<string>();
            int n = 0, flagged = 0;
            foreach (Collider c in UnityEngine.Object.FindObjectsByType<Collider>(FindObjectsSortMode.None))
            {
                if (c is TerrainCollider || c.isTrigger || !c.enabled || !c.gameObject.activeInHierarchy) continue;
                if (c.attachedRigidbody != null && !c.attachedRigidbody.isKinematic) continue;
                Bounds b = c.bounds;
                float dist = Dist(b);
                if (dist > reach) continue;
                n++;
                string flags = Visibility(c, b, out float cover, out float bright, out string mat);
                Terrain tr = Terrain.activeTerrain;
                float gnd = tr != null ? tr.SampleHeight(b.center) + tr.transform.position.y : 0f;
                float proud = b.max.y - gnd;   // how far the collider top stands above the terrain at its centre; <0.12 = buried / only a sliver shows
                if (proud < 0.12f && b.size.y < 1.5f && c.GetType() != typeof(MeshCollider)) flags = (flags + " BURIED").Trim();
                if (flags.Length > 0) flagged++;
                rows.Add(string.Format("{0}|{1}|{2}|at ({3},{4},{5})|size ({6},{7},{8})|dist {9}|arc {10}|cover {11}|bright {12}|{13}|{14}|proud {15}", flags.Length > 0 ? "FLAG " + flags : "ok", c.name, Path(c.transform), F(b.center.x), F(b.center.y), F(b.center.z), F(b.size.x), F(b.size.y), F(b.size.z), F(dist), F(TrackPath.ArcOf(b.center.x, b.center.z, out float _d)), F(cover), F(bright), c.GetType().Name, mat, F(proud)));
            }

            foreach (VegInstancer v in UnityEngine.Object.FindObjectsByType<VegInstancer>(FindObjectsSortMode.None))
            {
                byte[] d = v.ColliderData;
                if (d == null) continue;
                for (int i = 0; i + VegInstancer.ColliderBytes <= d.Length; i += VegInstancer.ColliderBytes)
                {
                    float x = BitConverter.ToSingle(d, i), y = BitConverter.ToSingle(d, i + 4), z = BitConverter.ToSingle(d, i + 8), r = BitConverter.ToSingle(d, i + 12), h = BitConverter.ToSingle(d, i + 16);
                    float dist = TrackPath.DistanceTo(x, z) - r;
                    if (dist > reach) continue;
                    n++; flagged++;
                    rows.Add(string.Format("FLAG VEGCOL|{0}|{1}|at ({2},{3},{4})|r {5} h {6}|dist {7}|arc {8}", h > 0.01f ? "trunk" : "rock", v.name, F(x), F(y), F(z), F(r), F(h), F(dist), F(TrackPath.ArcOf(x, z, out float _e))));
                }
            }

            n += MissingColliders(rows, 25f, out int missing); flagged += missing;
            rows.Sort(StringComparer.Ordinal);
            sb.AppendLine("COLLIDERSCAN solid colliders within " + reach + " m of the route: " + n + ", flagged " + flagged);
            foreach (string r in rows) sb.AppendLine(r);
            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/colliderscan.txt", sb.ToString());
            Debug.Log("[COLLIDERSCAN] n " + n + " flagged " + flagged);
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        /// <summary>Static route walk: every 1.5 m along the track, three lateral lanes. FALL = no solid ground under the lane; STEP = ground rises/drops > 0.45 m between samples (on foot would stick/fall); BLOCK = a solid non-terrain thing in the way of a standing capsule. Output Logs/routewalk.txt.</summary>
        public static void RunWalk()
        {
            EditorSceneManager.OpenScene(ScenePath);
            Physics.SyncTransforms();
            var rows = new List<string>();
            float len = TrackPath.Length;
            float[] lanes = { -1.3f, 0f, 1.3f };
            var prevY = new float[3];
            bool[] had = new bool[3];
            for (float s = 0f; s < len; s += 1.5f)
            {
                Vector2 p = TrackPath.At(s), tg = TrackPath.Tangent(s);
                Vector2 nrm = new Vector2(-tg.y, tg.x);
                for (int l = 0; l < 3; l++)
                {
                    Vector2 q = p + nrm * lanes[l];
                    Terrain tr = Terrain.activeTerrain;
                    float top = (tr != null ? tr.SampleHeight(new Vector3(q.x, 0f, q.y)) + tr.transform.position.y : 0f) + 6f;
                    var origin = new Vector3(q.x, top, q.y);
                    bool hit = Physics.Raycast(origin, Vector3.down, out RaycastHit h, 60f, ~0, QueryTriggerInteraction.Ignore);
                    string at = string.Format("arc {0} lane {1} at ({2},{3})", F(s), F(lanes[l]), F(q.x), F(q.y));
                    if (!hit) { rows.Add("FALL|" + at + "|no ground"); had[l] = false; continue; }
                    if (h.collider.name.ToLowerInvariant().Contains("water")) rows.Add("FALL|" + at + "|water collider " + h.collider.name);
                    if (had[l] && Mathf.Abs(h.point.y - prevY[l]) > 0.45f) rows.Add((h.point.y > prevY[l] ? "STEP|" : "DROP|") + at + "|dy " + F(h.point.y - prevY[l]) + "|" + h.collider.name + "|" + Path(h.collider.transform));
                    prevY[l] = h.point.y; had[l] = true;
                    if (l == 1)
                    {
                        Vector3 foot = h.point + Vector3.up * 0.5f, head = h.point + Vector3.up * 1.5f;
                        if (Physics.CapsuleCast(foot, head, 0.3f, new Vector3(tg.x, 0f, tg.y), out RaycastHit b, 1.2f, ~0, QueryTriggerInteraction.Ignore) && !(b.collider is TerrainCollider) && b.collider.attachedRigidbody == null)
                            rows.Add("BLOCK|" + at + "|" + b.collider.name + "|" + Path(b.collider.transform) + "|dist " + F(b.distance));
                    }
                }
            }

            var sb = new StringBuilder();
            sb.AppendLine("ROUTEWALK samples every 1.5 m over " + F(len) + " m, issues " + rows.Count);
            foreach (string r in rows) sb.AppendLine(r);
            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/routewalk.txt", sb.ToString());
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        private static readonly string[] SoftNames = { "leaf", "leaves", "grass", "water", "foam", "sign", "rope", "decal", "shadow", "sky", "cloud", "vine", "flag", "cloth", "banner", "lantern", "light", "glow", "fern", "plant", "bush", "foliage", "smoke", "fire", "flame", "splash", "ripple", "puddle", "sprite", "label", "beam", "marker", "arrow", "ground", "terrain", "road", "track", "path", "graphics", "wheel", "player", "rider", "bird", "fish", "butterfly" };

        /// <summary>The reverse check: visible solid-looking props within <paramref name="reach"/> of the route with no physics collider on them, their family, or touching them. Rows start with "FLAG NOCOL".</summary>
        internal static int MissingColliders(List<string> rows, float reach, out int missing)
        {
            missing = 0; int seen = 0;
            var hits = new Collider[8];
            foreach (Renderer r in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy || r.gameObject.isStatic == false && r.GetComponentInParent<Rigidbody>() != null) continue;
                Bounds b = r.bounds;
                float biggest = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
                if (biggest < 0.7f || b.size.y < 0.25f && Mathf.Max(b.size.x, b.size.z) > 3f) continue;   // too small to feel / flat ground-like sheets
                if (FloatAudit.RouteDist(b.center.x, b.center.z) - Mathf.Min(b.extents.x, b.extents.z) > reach) continue;
                string lower = (r.name + "/" + (r.transform.parent != null ? r.transform.parent.name : "")).ToLowerInvariant();
                bool soft = false;
                foreach (string w in SoftNames) if (lower.Contains(w)) { soft = true; break; }
                if (soft) continue;
                seen++;
                Transform root = r.transform;
                for (int i = 0; i < 3 && root.parent != null; i++) root = root.parent;
                bool has = false;
                foreach (Collider c in root.GetComponentsInChildren<Collider>()) if (c.enabled && !c.isTrigger && !(c is TerrainCollider)) { has = true; break; }
                if (!has)
                {
                    int k = Physics.OverlapBoxNonAlloc(b.center, b.extents * 0.8f, hits, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
                    for (int i = 0; i < k && !has; i++) if (!(hits[i] is TerrainCollider) && hits[i].bounds.size.x * hits[i].bounds.size.y * hits[i].bounds.size.z <= 4f * Mathf.Max(0.05f, b.size.x * b.size.y * b.size.z)) has = true;
                }

                if (has) continue;
                missing++;
                rows.Add(string.Format("FLAG NOCOL|{0}|{1}|at ({2},{3},{4})|size ({5},{6},{7})|dist {8}", r.name, Path(r.transform), F(b.center.x), F(b.center.y), F(b.center.z), F(b.size.x), F(b.size.y), F(b.size.z), F(TrackPath.DistanceTo(b.center.x, b.center.z))));
            }

            return seen;
        }

        private static float Dist(Bounds b)
        {
            float best = TrackPath.DistanceTo(b.center.x, b.center.z);
            float rad = Mathf.Min(b.extents.x, b.extents.z);
            return Mathf.Max(0f, best - rad);
        }

        private static string Path(Transform t)
        {
            string p = t.name;
            for (int i = 0; i < 4 && t.parent != null; i++) { t = t.parent; p = t.name + "/" + p; }
            return p;
        }

        private static string Visibility(Collider c, Bounds b, out float cover, out float bright, out string matName)
        {
            cover = 0f; bright = 1f; matName = "-";
            Transform root = c.transform;
            for (int i = 0; i < 2 && root.parent != null; i++) root = root.parent;
            Bounds rb = default; bool any = false; float minBright = 1f; float alpha = 1f;
            Bounds grown = b; grown.Expand(0.4f);
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>())
            {
                if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                if (r.bounds.size.sqrMagnitude < 1e-6f || !r.bounds.Intersects(grown)) continue;
                if (!any) { rb = r.bounds; any = true; } else rb.Encapsulate(r.bounds);
                Material m = r.sharedMaterial;
                if (m != null)
                {
                    matName = m.name;
                    Color col = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : m.HasProperty("_Color") ? m.GetColor("_Color") : Color.white;
                    alpha = Mathf.Min(alpha, col.a);
                    minBright = Mathf.Min(minBright, col.grayscale);
                }
            }

            string f = "";
            if (!any) return "NOREND";
            bright = minBright;
            float cv = b.size.x * b.size.y * b.size.z;
            float rv = Mathf.Max(1e-4f, rb.size.x * rb.size.y * rb.size.z);
            cover = Mathf.Clamp01(rv / Mathf.Max(1e-4f, cv));
            if (cv > 1.5f * rv && cv > 0.5f) f += "THIN ";
            if (minBright < 0.12f) f += "DARK ";
            if (alpha < 0.3f) f += "TRANSPARENT ";
            return f.Trim();
        }
    }
}
