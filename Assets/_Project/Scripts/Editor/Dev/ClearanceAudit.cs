using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using FragileCargo.Core;
using FragileCargo.Core.Level;
using FragileCargo.Game.Art;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// Route clearance audit (python3 Tools/clip_audit.py --clearance, or -executeMethod FragileCargo.EditorTools.ClearanceAudit.Run). Reads the built scene and, for every
    /// structure piece along the route (posts, poles, walls, rails, beams, gantries, portals, signs, tower frames, deck and apron boxes), measures in track space (lateral x
    /// along-track s x height above the road) the CLEAR WIDTH (inner edges of the nearest solid piece on each side, per structure + 8 m bin) and the CLEAR HEIGHT (underside of
    /// anything overhead inside the lane) and compares them with <see cref="RouteClearance"/> (the bus + roof box + beacon envelope plus margins). Writes Logs/clearance.txt.
    /// </summary>
    public static class ClearanceAudit
    {
        private const string ScenePath = "Assets/_Project/Scenes/Game_Amazon.unity";
        private const float Reach = 16f, Bin = 8f;
        private static readonly string[] Words = { "Post", "Pole", "Wall", "Rail", "Beam", "Gantry", "Portal", "Tarp", "Gate", "Arch", "Tower", "Lintel", "Roof", "Awning", "Pier", "Sign", "Board" };
        private static readonly string[] Skip = { "Veg", "Canopy", "Leaf", "Flag", "Stand", "Hazard", "Warning", "Dangling", "Shed", "Hut", "Cabin", "BackTarp", "Under" };
        private static string F(float v) => v.ToString("0.00", CultureInfo.InvariantCulture);

        private struct Piece { public string Name, Group; public float S, L0, L1, Y0, Y1; }

        public static void Run()
        {
            EditorSceneManager.OpenScene(ScenePath);
            Physics.SyncTransforms();
            float scale = BusArtConfig.Active.BusScale, needW = RouteClearance.MinClearWidth, needH = RouteClearance.MinClearHeight, halfEnv = RouteClearance.EnvelopeWidth * 0.5f;
            var pieces = new List<Piece>();
            var decks = new List<Piece>();
            foreach (GameObject root in EditorSceneManager.GetActiveScene().GetRootGameObjects())
                foreach (Transform t in root.GetComponentsInChildren<Transform>(false))
                {
                    string n = t.name;
                    bool deck = n.StartsWith("Deck", StringComparison.Ordinal) || n.StartsWith("Apron", StringComparison.Ordinal);
                    if (!deck && !Match(n)) continue;
                    if (deck && n.Contains("Under")) continue;
                    if (!Corners(t, out Vector3[] c)) continue;
                    Vector3 mid = Vector3.zero; foreach (Vector3 v in c) mid += v / 8f;
                    float s = TrackPath.ArcOf(mid.x, mid.z, out float dist);
                    if (dist > Reach + 8f) continue;
                    Vector2 tp = TrackPath.At(s), tg = TrackPath.Tangent(s), right = new Vector2(tg.y, -tg.x);
                    if (!AmazonLayout.NearestTrack(tp, 3f, out _, out int idx)) continue;
                    float road = AmazonLayout.TrackElev[idx];
                    for (Transform a = t; a != null; a = a.parent) if (a.name.StartsWith("Bridge_", StringComparison.Ordinal)) { road = a.position.y; break; }   // a bridge deck is level: measure from the deck
                    float l0 = 1e9f, l1 = -1e9f, y0 = 1e9f, y1 = -1e9f;
                    foreach (Vector3 v in c)
                    {
                        float l = Vector2.Dot(new Vector2(v.x, v.z) - tp, right);
                        l0 = Mathf.Min(l0, l); l1 = Mathf.Max(l1, l);
                        y0 = Mathf.Min(y0, v.y - road); y1 = Mathf.Max(y1, v.y - road);
                    }

                    var p = new Piece { Name = n, Group = Top(t), S = s, L0 = l0, L1 = l1, Y0 = y0, Y1 = y1 };
                    if (deck) decks.Add(p); else pieces.Add(p);
                }

            var rows = new List<string>();
            int fail = 0, total = 0;
            void Row(float s, string kind, string who, float have, float need)
            {
                total++; bool ok = have + 0.001f >= need; if (!ok) fail++;
                rows.Add($"{s,7:0}  {kind,-8} {who,-44} have {F(have),6}  need {F(need),6}  {(ok ? "ok" : "FAIL")}");
            }

            // overhead: anything whose underside is above the head-room floor (0.9 m) but inside the vehicle's height + margin, within the lane
            var oh = new Dictionary<string, Piece>();
            foreach (Piece p in pieces)
            {
                if (p.Y0 < 0.9f || p.Y0 > needH + 3f) continue;
                if (p.L1 < -halfEnv + 0.4f || p.L0 > halfEnv - 0.4f) continue;
                string key = p.Group + "@" + Mathf.RoundToInt(p.S / Bin);
                if (!oh.TryGetValue(key, out Piece q) || p.Y0 < q.Y0) oh[key] = p;
            }
            foreach (KeyValuePair<string, Piece> kv in oh) Row(kv.Value.S, "height", kv.Value.Group + "/" + kv.Value.Name, kv.Value.Y0, needH);

            // side solids: pieces that stand in the road (low); per 8 m bin the nearest inner edge on each side (any structure), so a rock wall on one side and a rail on the other pair up
            var left = new Dictionary<int, float>(); var rightE = new Dictionary<int, float>(); var sOf = new Dictionary<int, float>(); var lName = new Dictionary<int, string>(); var rName = new Dictionary<int, string>();
            foreach (Piece p in pieces)
            {
                if (p.Y0 > 1.0f || p.Y1 < 0.5f) continue;
                if (p.L0 > needW || p.L1 < -needW) continue;
                int key = Mathf.RoundToInt(p.S / Bin);
                sOf[key] = p.S;
                if (p.L1 <= 0.5f) { float d = -p.L1; if (!left.TryGetValue(key, out float a) || d < a) { left[key] = d; lName[key] = p.Name; } }
                else if (p.L0 >= -0.5f) { float d = p.L0; if (!rightE.TryGetValue(key, out float b) || d < b) { rightE[key] = d; rName[key] = p.Name; } }
            }
            foreach (int key in sOf.Keys)
            {
                bool hl = left.TryGetValue(key, out float lw), hr = rightE.TryGetValue(key, out float rw);
                if (!hl && !hr) continue;
                if (hl && hr) Row(sOf[key], "width", lName[key] + " | " + rName[key], lw + rw, needW);
                else Row(sOf[key], "oneside", hl ? lName[key] + " L" : rName[key] + " R", (hl ? lw : rw) - halfEnv, RouteClearance.SideMargin);   // lone solid: margin left beside a centred bus
            }

            // decks and aprons: their own width
            var seen = new HashSet<string>();
            foreach (Piece p in decks)
            {
                if (p.L0 > 0.5f || p.L1 < -0.5f) continue;
                string key = p.Group + "/" + p.Name;
                if (!seen.Add(key)) continue;
                Row(p.S, p.Name.StartsWith("Apron", StringComparison.Ordinal) ? "apron" : "deck", key, Mathf.Min(-p.L0, p.L1) * 2f, needW + (p.Group.StartsWith("Bridge_", StringComparison.Ordinal) && p.Name.StartsWith("Deck", StringComparison.Ordinal) ? RouteClearance.RailThickness * 2f : 0f));
            }

            // baked bridge art (one mesh per bridge: rail posts, suspension towers, braces): measure its vertices in the bridge's local frame (x across, y up from the deck)
            foreach (MeshFilter mf in UnityEngine.Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None))
            {
                if (mf.name != "BridgeArt" || mf.sharedMesh == null || mf.transform.parent == null) continue;
                Transform br = mf.transform.parent;
                float minX = 1e9f, minY = 1e9f; bool over = false; Vector3 worst = default;
                foreach (Vector3 v in mf.sharedMesh.vertices)
                {
                    Vector3 l = br.InverseTransformPoint(mf.transform.TransformPoint(v));
                    if (l.y > 0.6f && l.y < 3f && Mathf.Abs(l.x) > 1f)   // above 0.6 m: low torn-board debris is driven over, posts and ropes are not
                     { if (Mathf.Abs(l.x) < minX) { minX = Mathf.Abs(l.x); worst = l; } }                // hand-rail posts / hangers
                    if (l.y > 0.9f && Mathf.Abs(l.x) < halfEnv - 0.4f) { minY = Mathf.Min(minY, l.y); over = true; }          // anything over the lane
                }
                float sb2 = TrackPath.ArcOf(br.position.x, br.position.z, out _);
                if (minX < 1e8f) Row(sb2, "rails", br.name + "/BridgeArt posts z" + F(worst.z) + " y" + F(worst.y), minX * 2f, needW);
                if (over) Row(sb2, "height", br.name + "/BridgeArt overhead", minY, needH); else rows.Add($"{sb2,7:0}  height   {br.name + "/BridgeArt overhead",-44} none in lane  ok");
            }

            rows.Sort((a, b) => float.Parse(a.Substring(0, 7), CultureInfo.InvariantCulture).CompareTo(float.Parse(b.Substring(0, 7), CultureInfo.InvariantCulture)));
            var sb = new StringBuilder();
            sb.AppendLine($"CLEARANCE AUDIT  BusScale {F(scale)}  envelope {F(RouteClearance.EnvelopeWidth)} wide x {F(RouteClearance.EnvelopeHeight)} high (roof box / beacon)  need clear width {F(needW)}  clear height {F(needH)}");
            sb.AppendLine($"rows {total}  FAIL {fail}");
            sb.AppendLine("     s  kind     structure                                    measured / required");
            foreach (string r in rows) sb.AppendLine(r);
            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/clearance.txt", sb.ToString());
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        private static bool Match(string n)
        {
            foreach (string s in Skip) if (n.Contains(s)) return false;
            foreach (string w in Words) if (n.Contains(w)) return true;
            return false;
        }

        private static string Top(Transform t)
        {
            // the structure = the first ancestor under the scene's group roots whose name is not a generic container; fall back to the object's own name
            Transform cur = t.parent; string best = t.name;
            for (int i = 0; i < 4 && cur != null; i++, cur = cur.parent)
            {
                string n = cur.name;
                if (n.StartsWith("Bridge_", StringComparison.Ordinal) || n.Contains("Camp") || n.Contains("Dock") || n.Contains("Village") || n.Contains("Mine")) return n;
            }
            return best.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9');
        }

        /// <summary>World-space 8 corners of the object's own mesh (or box collider) bounds; false if it has neither.</summary>
        private static bool Corners(Transform t, out Vector3[] c)
        {
            c = new Vector3[8];
            Bounds b;
            var bc = t.GetComponent<BoxCollider>();
            var mr = t.GetComponent<MeshRenderer>();
            if (bc != null) b = new Bounds(bc.center, bc.size);
            else if (mr != null && !(mr is null)) { b = mr.localBounds; }
            else return false;
            for (int i = 0; i < 8; i++)
                c[i] = t.TransformPoint(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)));
            return true;
        }
    }
}
