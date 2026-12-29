using System.Collections.Generic;
using System.IO;
using System.Text;
using FragileCargo.Core.Level;
using FragileCargo.Game.Art;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// -executeMethod FragileCargo.EditorTools.RouteColliderAudit.Run: every static solid collider of the built scene that intrudes on the route, found by
    /// sweeping a box along the track centreline (0.6 - 3.6 m above the road). LANE = within 3 m of the centreline, NEAR = within 6 m. Writes Logs/routecolliders.txt.
    /// </summary>
    public static class RouteColliderAudit
    {
        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/Game_Amazon.unity");
            Physics.SyncTransforms();
            var first = new SortedDictionary<string, string>();
            var seen = new Dictionary<Collider, (float a, float b, bool lane)>();
            var hits = new Collider[64];
            for (float s = 0f; s < TrackPath.Length; s += 1f)
            {
                Vector2 p = TrackPath.At(s), t = TrackPath.Tangent(s);
                if (!AmazonLayout.NearestTrack(p, 3f, out _, out int idx)) continue;
                float road = AmazonLayout.TrackElev[idx];
                Quaternion rot = Quaternion.LookRotation(new Vector3(t.x, 0f, t.y));
                foreach (float half in new[] { 3f, 6f })
                {
                    int n = Physics.OverlapBoxNonAlloc(new Vector3(p.x, road + 2.1f, p.y), new Vector3(half, 1.5f, 0.6f), hits, rot, ~0, QueryTriggerInteraction.Ignore);
                    for (int i = 0; i < n; i++)
                    {
                        Collider c = hits[i];
                        if (c is TerrainCollider || c.attachedRigidbody != null) continue;
                        if (!seen.TryGetValue(c, out var v)) v = (s, s, false);
                        seen[c] = (v.a, s, v.lane || half < 4f);
                    }
                }
            }
            var profile = new StringBuilder();
            foreach (GameObject root in EditorSceneManager.GetActiveScene().GetRootGameObjects())
                foreach (BoxCollider box in root.GetComponentsInChildren<BoxCollider>())
                {
                    if (box.name != "Apron") continue;
                    profile.AppendLine(box.transform.parent.name + " apron len " + box.size.z.ToString("F1"));
                    for (float z = -0.5f; z <= 0.501f; z += 0.125f)
                    {
                        Vector3 top = box.transform.TransformPoint(new Vector3(0f, box.size.y * 0.5f, z * box.size.z));
                        float ground = Terrain.activeTerrain.SampleHeight(top) + Terrain.activeTerrain.transform.position.y;
                        profile.AppendLine($"  z {z:0.00} apronTop {top.y:0.00} ground {ground:0.00} diff {top.y - ground:0.00}");
                    }
                }
            File.WriteAllText("Logs/apronprofile.txt", profile.ToString());
            var rows = new List<(float, string)>();
            foreach (var kv in seen)
            {
                Transform tr = kv.Key.transform; string path = tr.name;
                for (int i = 0; i < 3 && tr.parent != null; i++) { tr = tr.parent; path = tr.name + "/" + path; }
                Bounds b = kv.Key.bounds;
                rows.Add((kv.Value.a, $"{kv.Value.a,6:0}-{kv.Value.b,-6:0} {(kv.Value.lane ? "LANE" : "near")} {path} at={b.center} size={b.size}"));
            }
            rows.Sort((x, y) => x.Item1.CompareTo(y.Item1));
            var sb = new StringBuilder("length " + TrackPath.Length + " colliders " + rows.Count + "\n");
            foreach (var r in rows) sb.AppendLine(r.Item2);
            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/routecolliders.txt", sb.ToString());
        }
    }
}
