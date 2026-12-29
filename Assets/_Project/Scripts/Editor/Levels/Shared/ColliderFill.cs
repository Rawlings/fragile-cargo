using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// Completes collision on solid scenery. Art is visual-only by convention, so after the level builders run, this pass walks every MeshRenderer, decides whether it is
    /// a solid thing (bigger than ~0.4 m in two dimensions, not foliage / decal / water / ground detail / dynamic body) and, when no collider exists on it or a parent,
    /// adds a cheap one fitted to the mesh bounds: BoxCollider by default, a convex MeshCollider for rocks / cliffs / logs. Rails get a frictionless material.
    /// Called at the end of GameSceneBuilder.Run (so regenerating the scene keeps them); also runnable on the saved scene: ColliderFill.RunAudit.
    /// </summary>
    public static class ColliderFill
    {
        public const string ScenePath = "Assets/_Project/Scenes/Game_Amazon.unity";
        private const string RailMatPath = "Assets/_Project/ScriptableObjects/Physics/RailSlick.physicMaterial";
        private const float MinDim = 0.4f;

        private static readonly string[] Skip =
        {
            "leaf", "leaves", "canopy", "frond", "foliage", "grass", "fern", "plant", "bush", "shrub", "vine", "decal", "water", "river", "foam", "splash", "ripple", "sky", "fog", "shaft",
            "ray", "flare", "smoke", "fire", "flame", "glow", "shadow", "cloud", "mist", "pebble", "ground", "terrain", "track", "road", "mud", "puddle", "mark", "cloth", "flag", "banner",
            "rope", "wire", "cable", "hammock", "tarp", "canvas", "net", "light", "lantern", "bulb", "particle", "firefly", "butterfly", "bird", "text", "label", "icon", "marker", "pad", "zone", "beacon",
            "blade", "waterfall", "fall", "dust", "rain", "arrow", "ring", "outline", "hint", "ghost", "preview", "mirror", "reflection", "tyretrack", "pitfloor", "jumpdeck", "scatter", "moss", "flower", "reed", "lily", "sail",
        };

        /// <summary>Desert props whose names hit a Skip key ("pad" in PadRock) or no category (Cinder, Skull, Ribs): solid rock to a walking player and a car, so they get a convex collider (collision_audit NOCOL).</summary>
        private static readonly string[] SolidDesertProps = { "padrock", "cinder", "rimledge" };

        private static readonly (string cat, string[] keys)[] Cats =
        {
            ("bridge-rail", new[] { "rail", "handrail", "balustrade", "parapet", "kerb" }),
            ("bridge-post", new[] { "post", "pylon", "pier", "piling", "support", "truss", "beam", "gantry" }),
            ("bridge-deck", new[] { "deck", "plank", "bridge", "span", "boardwalk", "walkway", "ramp", "stair", "step" }),
            ("building", new[] { "hut", "house", "cabin", "shed", "wall", "roof", "door", "building", "tower", "shack", "stilt", "floor", "porch", "church", "warehouse", "tent", "lodge" }),
            ("fence", new[] { "fence", "gate", "barrier", "bollard", "palisade", "stake" }),
            ("harbour", new[] { "boat", "dock", "quay", "jetty", "pier", "harbour", "harbor", "canoe", "raft", "hull", "crane", "mooring", "buoy", "barge", "ship" }),
            ("crate-barrel", new[] { "crate", "barrel", "box", "sack", "pallet", "cask", "drum", "chest", "bucket", "bin", "jerry", "cart", "wheelbarrow", "stack" }),
            ("sign-lamp", new[] { "sign", "lamp", "lamppost", "signpost", "pole", "totem", "mast", "flagpole" }),
            ("camp-prop", new[] { "camp", "table", "bench", "chair", "stool", "cot", "bed", "stove", "cooker", "campfire", "firepit", "shelf", "rack", "tool", "generator", "radio", "kit" }),
            ("log-pile", new[] { "log", "timber", "firewood", "lumber", "stump", "branch", "driftwood" }),
            ("rock-cliff", new[] { "rock", "cliff", "boulder", "stone", "ridge", "crag", "outcrop", "slab", "mountain", "wall_rock", "scree", "padrock", "cinder", "ledge" }),
            ("tree-trunk", new[] { "trunk", "tree" }),
        };

        public struct Item { public Renderer r; public string cat; public string path; public Vector3 size; }

        public static PhysicsMaterial RailMaterial()
        {
            var m = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(RailMatPath);
            if (m != null) return m;
            Directory.CreateDirectory(Path.GetDirectoryName(RailMatPath));
            m = new PhysicsMaterial("RailSlick") { dynamicFriction = 0f, staticFriction = 0f, bounciness = 0f, frictionCombine = PhysicsMaterialCombine.Minimum, bounceCombine = PhysicsMaterialCombine.Minimum };
            AssetDatabase.CreateAsset(m, RailMatPath);
            return m;
        }

        private static string FullPath(Transform t)
        {
            var sb = new StringBuilder(t.name);
            for (; t.parent != null; ) { t = t.parent; sb.Insert(0, t.name + "/"); }
            return sb.ToString();
        }

        private static bool Has(string lower, string[] keys)
        {
            foreach (string k in keys) if (lower.Contains(k)) return true;
            return false;
        }

        /// <summary>All solid-looking renderers in the open scene that lack a (non-trigger) collider on themselves or any parent.</summary>
        public static List<Item> FindMissing(bool includeCovered = false, List<Item> covered = null)
        {
            var list = new List<Item>();
            Physics.SyncTransforms();
            foreach (MeshRenderer r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (!r.enabled || r.gameObject.layer == 4 || r.gameObject.layer == 5) continue;
                var mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                if (r.GetComponentInParent<Rigidbody>() != null) continue; // dynamic bodies (cars, props, planks) own their colliders
                if (r.GetComponentInParent<Canvas>() != null || r.GetComponentInParent<Camera>() != null) continue;
                Vector3 s = Vector3.Scale(mf.sharedMesh.bounds.size, Abs(r.transform.lossyScale));
                int big = (s.x > MinDim ? 1 : 0) + (s.y > MinDim ? 1 : 0) + (s.z > MinDim ? 1 : 0);
                if (big < 2) continue;
                if (Mathf.Max(s.x, Mathf.Max(s.y, s.z)) > 20f || mf.sharedMesh.vertexCount > 4000) continue; // baked combined meshes (bridge art, terrain dressing) have hollow volumes: explicit colliders only
                if (r.name.StartsWith("Combined_") || r.name.StartsWith("ApronCombined_")) continue; // scattered pieces merged for draw calls: one box over them is an invisible wall (base camp gate, harbour quay)
                if (r.name.ToLowerInvariant().Contains("bridgeart") || r.name == "Board" && r.transform.parent != null && r.transform.parent.name.StartsWith("Bridge")) continue;
                string path = FullPath(r.transform), lower = path.ToLowerInvariant();
                string cat = null;
                // classify on the own + parent names (nearest first) so a "Hut/Wall" is a building even when the leaf is generic
                string near = (r.name + "/" + (r.transform.parent != null ? r.transform.parent.name : "")).ToLowerInvariant();
                if (!Has(r.name.ToLowerInvariant(), SolidDesertProps) && Has(r.name.ToLowerInvariant(), Skip) || Has(r.name.ToLowerInvariant(), new[] { "creek", "shore", "reeds", "rut", "whoop", "washboard", "foul", "sunk", "cliffwalls", "apron", "bank_" })) continue;
                foreach (var c in Cats) if (Has(near, c.keys)) { cat = c.cat; break; }
                if (cat == null) { foreach (var c in Cats) if (Has(lower, c.keys)) { cat = c.cat; break; } }
                if (cat == null) cat = "other";
                var it = new Item { r = r, cat = cat, path = path, size = s };
                if (IsCovered(r.bounds)) { covered?.Add(it); continue; }
                list.Add(it);
            }
            return list;
        }

        private static readonly Collider[] Hits = new Collider[64];

        /// <summary>True when a solid static collider already encloses the renderer bounds (within 0.3 m): a deck box under a rail does not count.</summary>
        private static bool IsCovered(Bounds rb)
        {
            Vector3 half = Vector3.Max(rb.extents - Vector3.one * 0.05f, Vector3.one * 0.02f);
            int n = Physics.OverlapBoxNonAlloc(rb.center, half, Hits, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                Collider c = Hits[i];
                if (c is TerrainCollider || (c.attachedRigidbody != null && !c.attachedRigidbody.isKinematic)) continue;
                Bounds cb = c.bounds; cb.Expand(0.3f);
                if (cb.Contains(rb.min) && cb.Contains(rb.max)) return true;
            }
            return false;
        }

        private static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

        public static int Fix(List<Item> items, StringBuilder log = null)
        {
            int added = 0;
            PhysicsMaterial rail = null;
            items.Sort((x, y) => (y.size.x * y.size.y * y.size.z).CompareTo(x.size.x * x.size.y * x.size.z));
            Physics.SyncTransforms();
            foreach (Item it in items)
            {
                if (it.r != null && IsCovered(it.r.bounds)) continue; // a bigger sibling (hut body, drum) already encloses this
                if (it.r == null || it.cat == "tree-trunk" || it.cat == "other") continue; // trunks come from VegInstancer capsules; unknowns are reviewed, not guessed
                GameObject go = it.r.gameObject;
                Mesh mesh = go.GetComponent<MeshFilter>().sharedMesh;
                Collider col;
                if ((it.cat == "rock-cliff" || it.cat == "log-pile") && mesh.isReadable)
                {
                    var mc = go.AddComponent<MeshCollider>(); mc.sharedMesh = mesh; mc.convex = true; col = mc;
                }
                else
                {
                    var bc = go.AddComponent<BoxCollider>(); bc.center = mesh.bounds.center; bc.size = mesh.bounds.size; col = bc;
                }
                if (it.cat == "bridge-rail" || it.cat == "fence" || it.cat == "bridge-post") col.sharedMaterial = rail != null ? rail : (rail = RailMaterial());
                added++; Physics.SyncTransforms();
                log?.AppendLine("ADD " + it.cat + " " + col.GetType().Name + " " + it.path);
            }
            return added;
        }

        /// <summary>Builder hook: call right before SaveScene.</summary>
        public static int Apply()
        {
            var sb = new StringBuilder();
            int n = Fix(FindMissing(), sb);
            Debug.Log("[COLLIDERFILL] added " + n + " colliders");
            return n;
        }

        public static void CountAll(out int total, out int box, out int mesh, out int other)
        {
            total = box = mesh = other = 0;
            foreach (Collider c in Object.FindObjectsByType<Collider>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (c is TerrainCollider) continue;
                total++; if (c is BoxCollider) box++; else if (c is MeshCollider) mesh++; else other++;
            }
        }

        /// <summary>-executeMethod ColliderFill.RunAudit [-fill]: counts missing by category into Logs/collider_missing.txt (and optionally fixes + saves the scene).</summary>
        public static void RunAudit()
        {
            EditorSceneManager.OpenScene(ScenePath);
            bool fill = System.Environment.GetCommandLineArgs().Length > 0 && System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-fill") >= 0;
            var sb = new StringBuilder();
            CountAll(out int t0, out int b0, out int m0, out int o0);
            var covered = new List<Item>();
            var missing = FindMissing(false, covered);
            Report(sb, fill ? "BEFORE" : "STATE", missing, covered, t0, b0, m0, o0);
            if (fill)
            {
                int added = Fix(missing, sb);
                Physics.SyncTransforms();
                var cov2 = new List<Item>(); var miss2 = FindMissing(false, cov2);
                CountAll(out int t1, out int b1, out int m1, out int o1);
                Report(sb, "AFTER (added " + added + ")", miss2, cov2, t1, b1, m1, o1);
                EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
                EditorSceneManager.SaveOpenScenes();
            }
            RailProof(sb);
            DriveProof(sb);
            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/collider_missing.txt", sb.ToString());
            Debug.Log("[COLLIDERFILL] done");
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        /// <summary>PhysX proof: from the deck centre line of every bridge, sweep a 0.5 m sphere sideways at several stations along the bridge; each side must hit a rail.</summary>
        private static void RailProof(StringBuilder sb)
        {
            Physics.SyncTransforms();
            foreach (var go in Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (!go.name.StartsWith("Bridge_")) continue;
                int ok = 0, tot = 0; var miss = new StringBuilder();
                foreach (float z in new[] { -13f, -9f, -5f, 5f, 9f, 13f, 0f })
                foreach (float side in new[] { -1f, 1f })
                {
                    Vector3 o = go.TransformPoint(new Vector3(0f, 1.1f, z));
                    // skip stations over the gap (nothing below) and past the ends
                    if (!Physics.Raycast(o, Vector3.down, 3f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    tot++;
                    bool hit = Physics.SphereCast(o, 0.25f, go.right * side, out RaycastHit h, 6f, ~0, QueryTriggerInteraction.Ignore) && h.collider.name.Contains("Rail");
                    if (hit) ok++; else miss.Append(" z" + z + (side < 0 ? "L" : "R"));
                }
                sb.AppendLine("RAILPROOF " + go.name + ": " + ok + "/" + tot + " stations blocked by a rail" + (miss.Length > 0 ? " (open:" + miss + ")" : ""));
            }
        }

        /// <summary>PhysX drive proof: a 1.8 x 1.3 x 4.6 m, 1800 kg box (worst-case friction 0.6) runs along every bridge stub at 8 m/s, once straight (must advance, not stall) and once drifting 3 m/s sideways into each rail (must be held on the deck).</summary>
        private static void DriveProof(StringBuilder sb)
        {
            var mode = Physics.simulationMode; Physics.simulationMode = SimulationMode.Script;
            var fric = new PhysicsMaterial("t") { dynamicFriction = 0.6f, staticFriction = 0.6f, frictionCombine = PhysicsMaterialCombine.Average };
            foreach (var br in Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (!br.name.StartsWith("Bridge_")) continue;
                bool broken = br.name.EndsWith("Broken");
                foreach (float lat in new[] { 0f, -3f, 3f })
                foreach (float zs in new[] { -1f, 1f })
                {
                    // start 4 m from the outer end of the bridge on its deck, heading to the centre (or the gap edge)
                    Vector3 probe = br.TransformPoint(new Vector3(0f, 3f, zs * 40f));
                    float half = 10f, topY = 0f; // find the deck extents by raycasting along the axis
                    for (float z = 40f; z > 0f; z -= 0.5f) if (Physics.Raycast(br.TransformPoint(new Vector3(0f, 6f, zs * z)), Vector3.down, out RaycastHit hh, 12f, ~0, QueryTriggerInteraction.Ignore) && hh.collider.name.StartsWith("Deck")) { topY = br.InverseTransformPoint(hh.point).y; half = z; break; }
                    var go = new GameObject("proofbox"); go.transform.SetParent(br, false);
                    go.transform.localPosition = new Vector3(0f, topY + 0.65f, zs * (half - 4f));
                    go.transform.localRotation = Quaternion.Euler(0f, zs > 0 ? 180f : 0f, 0f);
                    var bc = go.AddComponent<BoxCollider>(); bc.size = new Vector3(1.8f, 1.2f, 4.6f); bc.sharedMaterial = fric;
                    var rb = go.AddComponent<Rigidbody>(); rb.mass = 1800f; rb.interpolation = RigidbodyInterpolation.None;
                    Physics.SyncTransforms();
                    if (br.name == "Bridge_C2" && lat < 0 && zs < 0) foreach (Collider oc in Physics.OverlapBox(go.transform.position, new Vector3(0.9f, 0.6f, 2.3f), go.transform.rotation, ~0, QueryTriggerInteraction.Ignore)) if (oc != bc) sb.AppendLine("  overlap " + FullPath(oc.transform) + " " + oc.bounds.center + " " + oc.bounds.size);
                    Vector3 fwd = br.forward * -zs; Vector3 vel = fwd * 8f + br.right * lat;
                    float startZ = br.InverseTransformPoint(go.transform.position).z;
                    float maxX = 0f, minY = 99f; /* only scored inside the railed zone: 6 m in from the open lead-in end */ float travelled = 0f;
                    for (int i = 0; i < 150; i++)
                    {
                        rb.linearVelocity = new Vector3(vel.x, rb.linearVelocity.y, vel.z); // keep the push on: worst case, engine + steering held into the rail
                        Physics.Simulate(0.02f);
                        Vector3 lp = br.InverseTransformPoint(go.transform.position);
                        if (Mathf.Abs(lp.z) < half - 6f) { maxX = Mathf.Max(maxX, Mathf.Abs(lp.x)); minY = Mathf.Min(minY, lp.y); } if (br.name == "Bridge_C2" && lat < 0 && zs < 0 && i % 6 == 0 && i < 80) sb.AppendLine("  trace z " + F(lp.z) + " x " + F(lp.x) + " y " + F(lp.y) + " half " + F(half)); travelled = Mathf.Max(travelled, Mathf.Abs(lp.z - startZ));
                    }
                    sb.AppendLine("DRIVEPROOF " + br.name + " side " + zs + " lateral " + lat + ": maxX " + F(maxX) + " (deck half " + F(RouteClearanceHalf()) + ") minY " + F(minY) + " travelled " + F(travelled) + " m of " + F(half - (broken ? 3f : 0f)) + (minY < -1f ? " FELL" : " held"));
                    Object.DestroyImmediate(go);
                }
            }
            Physics.simulationMode = mode;
        }

        private static string F(float v) => v.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
        private static float RouteClearanceHalf() => FragileCargo.Core.RouteClearance.DeckWidth * 0.5f;

        private static void Report(StringBuilder sb, string title, List<Item> missing, List<Item> covered, int t, int b, int m, int o)
        {
            sb.AppendLine("== " + title + ": colliders total " + t + " (box " + b + ", mesh " + m + ", other " + o + "); renderers solid-without-collider " + missing.Count + ", with collider " + covered.Count);
            var cnt = new SortedDictionary<string, int>();
            foreach (Item i in missing) { cnt.TryGetValue(i.cat, out int v); cnt[i.cat] = v + 1; }
            foreach (var kv in cnt) sb.AppendLine("   missing " + kv.Key + ": " + kv.Value);
            var grp = new SortedDictionary<string, int>();
            foreach (Item i in missing) { string k = i.cat + " | " + i.r.name; grp.TryGetValue(k, out int v); grp[k] = v + 1; }
            foreach (var kv in grp) sb.AppendLine("      " + kv.Key + " x" + kv.Value);
        }
    }
}
