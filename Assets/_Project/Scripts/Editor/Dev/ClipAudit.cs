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
    /// Deterministic placement audit (run: python3 Tools/clip_audit.py, or Unity -batchmode -executeMethod FragileCargo.EditorTools.ClipAudit.Run).
    /// For every placed renderer group under the world roots it measures sink / float against the terrain (heightmap sample at the footprint
    /// centre and corners), flags objects inside the drivable track corridor and pairs of props that overlap in plan. Output: Logs/clipaudit.txt
    /// (summary + offenders with positions) and Logs/clipaudit.csv. It reads the already built scene (Game_Amazon); it never writes it.
    /// </summary>
    public static class ClipAudit
    {
        private const string ScenePath = "Assets/_Project/Scenes/Game_Amazon.unity";
        private static string F(float v) => v.ToString("0.00", CultureInfo.InvariantCulture);

        private sealed class Item
        {
            public string Cat, Name, Path;
            public Bounds B;
            public float Sink, Float, CorridorDist, BodyMinY = float.MaxValue;   // BodyMinY: lowest point of the structure itself, ignoring ground-anchored parts (Footing piers, pegs, guy anchors)
            public bool Solid;
        }

        public static void Run()
        {
            EditorSceneManager.OpenScene(ScenePath);
            Physics.SyncTransforms();
            Terrain terrain = Terrain.activeTerrain;
            var sb = new StringBuilder();
            if (terrain == null) { File.WriteAllText("Logs/clipaudit.txt", "NO TERRAIN"); Exit(1); return; }
            float ty = terrain.transform.position.y;
            float tx0 = terrain.transform.position.x, tz0 = terrain.transform.position.z;
            Vector3 tsize = terrain.terrainData.size;

            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-dump") >= 0)
            {
                var d = new StringBuilder();
                foreach (GameObject r in EditorSceneManager.GetActiveScene().GetRootGameObjects()) Dump(r.transform, 0, d);
                Directory.CreateDirectory("Logs"); File.WriteAllText("Logs/clipdump.txt", d.ToString()); Exit(0); return;
            }
            var items = new List<Item>();
            var csvOff = new StringBuilder();
            var rootCounts = new Dictionary<string, int>();
            foreach (GameObject root in EditorSceneManager.GetActiveScene().GetRootGameObjects())
            {
                if (root.GetComponent<Terrain>() != null) continue;
                CollectGroups(root.transform, root.name, items, rootCounts);
            }

            var cats = new SortedDictionary<string, int[]>();   // cat -> total, sunk, floating, corridor
            var off = new List<Item>();
            foreach (Item it in items)
            {
                Bounds b = it.B;
                float sx = Mathf.Min(b.extents.x, 3f) * 0.7f, sz = Mathf.Min(b.extents.z, 3f) * 0.7f;
                float hc = H(terrain, ty, b.center.x, b.center.z), hmin = float.MaxValue, hmax = float.MinValue;
                for (int i = 0; i < 9; i++)
                {
                    float h = H(terrain, ty, b.center.x + (i % 3 - 1) * sx, b.center.z + (i / 3 - 1) * sz);
                    hmin = Mathf.Min(hmin, h); hmax = Mathf.Max(hmax, h);
                }
                float bottom = b.min.y;
                it.Sink = hc - it.BodyMinY;                    // >0: bottom below terrain at the centre
                it.Float = bottom - hmin;                 // >0: lowest footprint point still above the lowest ground = hovering over the whole footprint
                it.CorridorDist = TrackPath.DistanceTo(b.center.x, b.center.z);
                if (!cats.TryGetValue(it.Cat, out int[] c)) cats[it.Cat] = c = new int[4];
                c[0]++;
                bool tall = b.size.y > 1.2f;
                bool sunk = it.Sink > (tall ? 1.0f : 0.35f) + Mathf.Min(0.6f, (hmax - hmin) * 0.5f);   // allow embed + slope
                bool fl = it.Float > 0.35f && !IsAerial(it);
                bool cor = it.Solid && it.CorridorDist < 2.6f + Mathf.Max(b.extents.x, b.extents.z) * 0.5f && !IsTrackFurniture(it);
                if (sunk) c[1]++; if (fl) c[2]++; if (cor) c[3]++;
                if (sunk || fl || cor) { off.Add(it); it.Name += (sunk ? " SUNK" : "") + (fl ? " FLOAT" : "") + (cor ? " CORRIDOR" : ""); }
            }

            // overlap pairs between solid props in plan (spatial hash)
            int pairs = 0; var pairLines = new List<string>();
            var grid = new Dictionary<long, List<int>>();
            for (int i = 0; i < items.Count; i++)
            {
                if (!items[i].Solid || items[i].B.size.y < 0.6f) continue;
                Bounds b = items[i].B;
                for (int gx = Mathf.FloorToInt(b.min.x / 8f); gx <= Mathf.FloorToInt(b.max.x / 8f); gx++)
                    for (int gz = Mathf.FloorToInt(b.min.z / 8f); gz <= Mathf.FloorToInt(b.max.z / 8f); gz++)
                    {
                        long k = ((long)gx << 32) ^ (uint)gz;
                        if (!grid.TryGetValue(k, out var l)) grid[k] = l = new List<int>();
                        l.Add(i);
                    }
            }
            var seen = new HashSet<long>();
            foreach (var kv in grid)
                for (int a = 0; a < kv.Value.Count; a++)
                    for (int c2 = a + 1; c2 < kv.Value.Count; c2++)
                    {
                        int i = kv.Value[a], j = kv.Value[c2];
                        long key = ((long)Mathf.Min(i, j) << 32) | (uint)Mathf.Max(i, j);
                        if (!seen.Add(key)) continue;
                        Item p = items[i], q = items[j];
                        if (p.Path.StartsWith(q.Path) || q.Path.StartsWith(p.Path)) continue;
                        if (!SameKind(p, q)) continue;
                        float ox = Mathf.Min(p.B.max.x, q.B.max.x) - Mathf.Max(p.B.min.x, q.B.min.x);
                        float oz = Mathf.Min(p.B.max.z, q.B.max.z) - Mathf.Max(p.B.min.z, q.B.min.z);
                        float oy = Mathf.Min(p.B.max.y, q.B.max.y) - Mathf.Max(p.B.min.y, q.B.min.y);
                        if (ox > 0.5f && oz > 0.5f && oy > 0.5f && ox * oz > 0.35f * Mathf.Min(p.B.size.x * p.B.size.z, q.B.size.x * q.B.size.z))
                        { pairs++; if (pairLines.Count < 60) pairLines.Add("OVERLAP " + p.Cat + "/" + q.Cat + " " + p.Name + " <> " + q.Name + " at " + P(p.B.center)); }
                    }

            sb.AppendLine("CLIPAUDIT groups " + items.Count + " terrain " + P(new Vector3(tx0, ty, tz0)) + " size " + tsize);
            int tS = 0, tF = 0, tC = 0;
            foreach (var kv in cats)
            {
                sb.AppendLine("  " + kv.Key.PadRight(18) + " n " + kv.Value[0].ToString().PadLeft(5) + " sunk " + kv.Value[1].ToString().PadLeft(4) + " float " + kv.Value[2].ToString().PadLeft(4) + " inCorridor " + kv.Value[3].ToString().PadLeft(4));
                tS += kv.Value[1]; tF += kv.Value[2]; tC += kv.Value[3];
            }
            sb.AppendLine("TOTAL sunk " + tS + " float " + tF + " corridor " + tC + " overlapPairs " + pairs);
            off.Sort((a, b) => Mathf.Max(b.Sink, b.Float).CompareTo(Mathf.Max(a.Sink, a.Float)));
            sb.AppendLine("--- worst offenders (sink/float m, corridor dist) ---");
            for (int i = 0; i < Mathf.Min(off.Count, 120); i++)
            {
                Item it = off[i];
                sb.AppendLine(it.Cat + " | " + it.Name + " | " + it.Path + " | at " + P(it.B.center) + " size " + P(it.B.size) + " sink " + F(it.Sink) + " float " + F(it.Float) + " corr " + F(it.CorridorDist));
            }
            foreach (string l in pairLines) sb.AppendLine(l);
            sb.AppendLine();
            VegAudit(terrain, ty, sb, csvOff);
            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/clipaudit.txt", sb.ToString());
            var csv = new StringBuilder("cat,name,x,y,z,sx,sy,sz,sink,float,corr\n"); csv.Append(csvOff);
            foreach (Item it in off) csv.AppendLine(it.Cat + "," + it.Name + "," + F(it.B.center.x) + "," + F(it.B.center.y) + "," + F(it.B.center.z) + "," + F(it.B.size.x) + "," + F(it.B.size.y) + "," + F(it.B.size.z) + "," + F(it.Sink) + "," + F(it.Float) + "," + F(it.CorridorDist));
            File.WriteAllText("Logs/clipaudit.csv", csv.ToString());
            Debug.Log("[CLIPAUDIT] TOTAL sunk " + tS + " float " + tF + " corridor " + tC + " overlapPairs " + pairs);
            Exit(0);
        }

        private static bool SameKind(Item a, Item b) => a.Cat != "Bridge" && b.Cat != "Bridge" && a.Cat != "Camp" && b.Cat != "Camp" && a.Cat != "Settlement" && b.Cat != "Settlement";
        private static bool IsAerial(Item it) => it.Cat == "Bridge" || it.Cat == "Canopy" || it.Cat == "Water" || it.Cat == "Cliff" || it.Cat == "Debris" || it.Name.IndexOf("Hang", StringComparison.OrdinalIgnoreCase) >= 0 || it.Name.IndexOf("Vine", StringComparison.OrdinalIgnoreCase) >= 0 || it.Name.IndexOf("Platform", StringComparison.OrdinalIgnoreCase) >= 0;
        private static bool IsTrackFurniture(Item it) => it.Cat == "Bridge" || it.Cat == "Track" || it.Cat == "Challenge" || it.Cat == "Water" || it.Cat == "Cliff" || it.Cat == "Pickup";

        private static float H(Terrain t, float ty, float x, float z) => t.SampleHeight(new Vector3(x, 0f, z)) + ty;
        private static string P(Vector3 v) => "(" + F(v.x) + "," + F(v.y) + "," + F(v.z) + ")";

        private static string Classify(string path, string name)
        {
            string n = name.ToLowerInvariant();
            if (path.Contains("/Challenges/")) return "Challenge";
            if (n.StartsWith("barrel") || n.StartsWith("crate") || n.StartsWith("sack") || n.StartsWith("rope") || n.Contains("packagepile")) return "Prop";
            if (n.StartsWith("tent") || n.Contains("hut") || n.Contains("shed") || n.Contains("tower") || n.Contains("mast") || n.Contains("derrick")) return "Building";
            if (n.StartsWith("boat") || n.StartsWith("truck")) return "Vehicle";
            if (n.Contains("log") || n.Contains("plank") && n.Contains("stack") || n.Contains("fishrack") || n.Contains("firepit") || n.Contains("decor")) return "Camp";
            if (n.StartsWith("pole") || n.StartsWith("gatepost") || n.StartsWith("deliverypost")) return "Sign";
            string s = (path + "/" + name).ToLowerInvariant();
            if (s.Contains("bridge") || s.Contains("plank")) return "Bridge";
            if (s.Contains("water") || s.Contains("river") || s.Contains("raft") || s.Contains("barge")) return "Water";
            if (s.Contains("cliff") || s.Contains("canyon") || s.Contains("gorge")) return "Cliff";
            if (s.Contains("settlement") || s.Contains("village") || s.Contains("hut") || s.Contains("harbour") || s.Contains("harbor")) return "Settlement";
            if (s.Contains("camp") || s.Contains("tent") || s.Contains("sawmill") || s.Contains("derrick")) return "Camp";
            if (s.Contains("canopy") || s.Contains("liana") || s.Contains("vine")) return "Canopy";
            if (s.Contains("pickup") || s.Contains("loot") || s.Contains("worlditem") || s.Contains("package")) return "Pickup";
            if (s.Contains("track") || s.Contains("ribbon") || s.Contains("road")) return "Track";
            if (s.Contains("challenge") || s.Contains("obstacle") || s.Contains("mud") || s.Contains("ramp")) return "Challenge";
            if (s.Contains("debris") || s.Contains("log") || s.Contains("rock") || s.Contains("boulder") || s.Contains("stone")) return "Rock/Log";
            if (s.Contains("tree") || s.Contains("palm") || s.Contains("trunk")) return "Tree";
            if (s.Contains("fern") || s.Contains("leaf") || s.Contains("reed") || s.Contains("bush") || s.Contains("grass") || s.Contains("veg") || s.Contains("plant")) return "Plant";
            return "Other";
        }

        private static readonly HashSet<string> Folders = new HashSet<string>
        {
            "Amazon", "Settlements", "BaseCamp", "Village", "Sawmill", "RiverCamp", "DecorCamps", "Challenges", "RiverDock", "RoadSigns", "WaterBridges", "Track",
            "HazardWarning_Near", "HazardWarning_Far", "Loot", "Vegetation",
        };
        private static readonly HashSet<string> Skip = new HashSet<string> { "Track" };   // legacy Phase-0 greybox pillars/basin at the origin (buried, invisible)

        /// <summary>A unit is one placed object: the first node below the "folder" nodes above that owns renderers (a tent, hut, barrel, sign pole, challenge).</summary>
        private static void CollectGroups(Transform t, string rootName, List<Item> items, Dictionary<string, int> counts)
        {
            if (t.GetComponentInChildren<Renderer>() == null || Skip.Contains(t.name)) return;
            if (Folders.Contains(t.name) || t.name.StartsWith("Bridge_") || t.name.StartsWith("GorgeDress"))
            {
                foreach (Transform c in t) CollectGroups(c, rootName, items, counts);
                return;
            }
            if (t.name.StartsWith("SignBack") || t.name.StartsWith("SignRed") || t.name == "TrackRibbon" || t.name.StartsWith("Pad") || t.name == "BridgeArt" || t.name == "Vines" || t.name == "Foam") return;
            Bounds b = default; bool init = false, solid = false; float bodyMin = float.MaxValue;
            foreach (Renderer r in t.GetComponentsInChildren<Renderer>())
            {
                if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer || !r.enabled) continue;
                if (r.bounds.size.sqrMagnitude < 1e-6f || (r.bounds.center - t.position).sqrMagnitude > 90f * 90f) continue;   // unbaked bounds sit at the origin
                if (!init) { b = r.bounds; init = true; } else b.Encapsulate(r.bounds);
                if (!IsGroundAnchored(r.transform, t)) bodyMin = Mathf.Min(bodyMin, r.bounds.min.y);
            }
            if (!init) return;
            foreach (Collider c in t.GetComponentsInChildren<Collider>()) if (!c.isTrigger) { solid = true; break; }
            string path = Path(t);
            items.Add(new Item { Name = t.name, Path = path, Cat = Classify(path, t.name), B = b, Solid = solid, BodyMinY = bodyMin < float.MaxValue ? bodyMin : b.min.y });
        }

        /// <summary>Parts that are meant to reach the real ground whatever the slope: stone footing piers, tent pegs and guy ropes to them.</summary>
        private static bool IsGroundAnchored(Transform r, Transform unit)
        {
            for (Transform q = r; q != null && q != unit.parent; q = q.parent) if (q.name == "Footing" || q.name == "Peg" || q.name == "Guy") return true;
            return false;
        }

        private static string Path(Transform t)
        {
            string p = t.name;
            for (Transform q = t.parent; q != null; q = q.parent) p = q.name + "/" + p;
            return p;
        }


        // ------------------------------------------------------------ vegetation instances (VegInstancer data, not scene objects)
        private sealed class V { public string Sp; public Vector3 P; public float Scale, R, Hgt; public bool Solid; }

        private static void VegAudit(Terrain terrain, float ty, StringBuilder sb, StringBuilder csv)
        {
            VegInstancer inst = UnityEngine.Object.FindFirstObjectByType<VegInstancer>();
            if (inst == null || inst.Chunks == null) { sb.AppendLine("VEG: no instancer"); return; }
            var list = new List<V>(); var firstProto = new Dictionary<string, int>();
            for (int pi = 0; pi < inst.Protos.Length; pi++) { string sp = inst.Protos[pi].Name.Split(':')[0]; if (!firstProto.ContainsKey(sp)) firstProto[sp] = pi; }
            foreach (VegInstancer.Chunk ch in inst.Chunks)
                foreach (VegInstancer.Batch bt in ch.Batches)
                {
                    VegInstancer.Proto pr = inst.Protos[bt.Proto]; string sp = pr.Name.Split(':')[0];
                    if (firstProto[sp] != bt.Proto) continue;
                    Bounds mb = pr.Mesh.bounds; Vector3 ext = mb.extents; Vector3 ls = pr.Local.lossyScale; float fit = Mathf.Max(ls.x, ls.y, ls.z);
                    int n = bt.Packed.Length / VegInstancer.InstanceBytes;
                    for (int i = 0; i < n; i++)
                    {
                        int o = i * VegInstancer.InstanceBytes;
                        var v = new V { Sp = sp.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9'), P = new Vector3(BitConverter.ToSingle(bt.Packed, o), BitConverter.ToSingle(bt.Packed, o + 4), BitConverter.ToSingle(bt.Packed, o + 8)), Scale = BitConverter.ToSingle(bt.Packed, o + 16) };
                        string k = v.Sp;
                        bool tree = k.StartsWith("Tree") || k.StartsWith("Giant") || k.StartsWith("HeroPachira");
                        v.R = tree ? (k.StartsWith("Giant") ? 1.0f : 0.5f) * v.Scale : k.StartsWith("Palm") ? 0.2f * v.Scale : k.StartsWith("Rock") ? Mathf.Max(ext.x, ext.z) * fit * 0.8f * v.Scale : 0.25f * v.Scale;
                        v.Hgt = k.StartsWith("Rock") ? mb.size.y * fit * v.Scale : tree ? 8f : 1f;
                        v.Solid = tree || k.StartsWith("Rock") || k.StartsWith("Palm") || k.StartsWith("Stump") || k.StartsWith("Log");
                        if (k.StartsWith("Ceil")) continue;
                        list.Add(v);
                    }
                }
            var errs = new List<float>();
            var cat = new SortedDictionary<string, int[]>();   // species -> n, float, buried, corridor
            var worst = new List<(float s, string line)>();
            int track = 0, overlaps = 0; var grid = new Dictionary<long, List<int>>();
            for (int a = 0; a < list.Count; a++)
            {
                V v = list[a];
                bool rock = v.Sp.StartsWith("Rock"), tree = v.Sp.StartsWith("Tree") || v.Sp.StartsWith("Giant") || v.Sp.StartsWith("Hero") || v.Sp.StartsWith("Palm");
                float hc = H(terrain, ty, v.P.x, v.P.z), hmin = hc, hmax = hc;
                float rr = Mathf.Min(rock ? v.R * 0.6f : v.R, 2.5f);   // same footprint ring the placement uses
                for (int q = 0; q < 8; q++)
                {
                    float ang = q * Mathf.PI * 0.25f;
                    float h = H(terrain, ty, v.P.x + Mathf.Cos(ang) * rr, v.P.z + Mathf.Sin(ang) * rr);
                    hmin = Mathf.Min(hmin, h); hmax = Mathf.Max(hmax, h);
                }
                float gap = v.P.y - hmin, buried = hc - v.P.y;
                bool fl = gap > (tree || rock ? 0.25f : 0.12f);
                bool bu = rock ? buried > 0.7f * v.Hgt || v.P.y < hmin - 0.6f * v.Hgt : (v.P.y < hmin - (tree ? 0.45f : 0.25f) || buried > (tree ? 1.3f : 0.9f));
                float dT = TrackPath.DistanceTo(v.P.x, v.P.z);
                bool cor = dT < 5.0f && !v.Sp.StartsWith("Grass");
                errs.Add(v.P.y - hc);
                if (!cat.TryGetValue(v.Sp, out int[] c)) cat[v.Sp] = c = new int[5];
                c[0]++; if (fl) c[1]++; if (bu) c[2]++; if (cor) { c[3]++; track++; }
                if (fl || bu || cor)
                {
                    float sev = Mathf.Max(gap, buried, cor ? 5f - dT : 0f);
                    string line = "VEG " + v.Sp + (fl ? " FLOAT" : "") + (bu ? " BURIED" : "") + (cor ? " CORRIDOR" : "") + " at " + P(v.P) + " scale " + F(v.Scale) + " r " + F(v.R) + " gap " + F(gap) + " buried " + F(buried) + " dTrack " + F(dT);
                    worst.Add((sev, line));
                    csv.AppendLine("VEG," + v.Sp + (fl ? " FLOAT" : "") + (bu ? " BURIED" : "") + (cor ? " CORRIDOR" : "") + "," + F(v.P.x) + "," + F(v.P.y) + "," + F(v.P.z) + "," + F(v.R) + ",0,0," + F(buried) + "," + F(gap) + "," + F(dT));
                }
                if (v.Solid && v.R > 0.3f)
                {
                    int gx = Mathf.FloorToInt(v.P.x / 6f), gz = Mathf.FloorToInt(v.P.z / 6f);
                    long key = ((long)gx << 32) ^ (uint)gz;
                    if (!grid.TryGetValue(key, out var l)) grid[key] = l = new List<int>();
                    l.Add(a);
                }
            }
            // solid-solid plan overlap (trunk/rock centres closer than 70 % of the radii sum)
            var seen = new HashSet<long>(); int ov = 0; var ovLines = new List<string>();
            foreach (var kv in grid)
            {
                long kx = kv.Key >> 32, kz = (int)(kv.Key & 0xffffffff);
                for (int dx = -1; dx <= 1; dx++)
                    for (int dz = -1; dz <= 1; dz++)
                    {
                        long k2 = ((kx + dx) << 32) ^ (uint)(int)(kz + dz);
                        if (!grid.TryGetValue(k2, out var other)) continue;
                        foreach (int i in kv.Value) foreach (int j in other)
                        {
                            if (j <= i) continue;
                            long pk = ((long)i << 32) | (uint)j; if (!seen.Add(pk)) continue;
                            V p = list[i], q = list[j];
                            float d = Vector2.Distance(new Vector2(p.P.x, p.P.z), new Vector2(q.P.x, q.P.z));
                            if (d < 0.7f * (p.R + q.R) && Mathf.Abs(p.P.y - q.P.y) < 3f) { ov++; if (ovLines.Count < 40) ovLines.Add("VEG OVERLAP " + p.Sp + " <> " + q.Sp + " at " + P(p.P) + " d " + F(d) + " rsum " + F(p.R + q.R)); }
                        }
                    }
            }
            int tf = 0, tb = 0;
            sb.AppendLine("VEGETATION instances " + list.Count + " (species: n / float / buried / inCorridor)");
            foreach (var kv in cat) { sb.AppendLine("  " + kv.Key.PadRight(14) + kv.Value[0].ToString().PadLeft(6) + kv.Value[1].ToString().PadLeft(6) + kv.Value[2].ToString().PadLeft(6) + kv.Value[3].ToString().PadLeft(6)); tf += kv.Value[1]; tb += kv.Value[2]; }
            errs.Sort(); sb.AppendLine("VEG y-heightmap(centre) p5 " + F(errs[errs.Count / 20]) + " p50 " + F(errs[errs.Count / 2]) + " p95 " + F(errs[errs.Count * 19 / 20]));
            sb.AppendLine("VEG TOTAL float " + tf + " buried " + tb + " corridor " + track + " solidOverlaps " + ov);
            worst.Sort((x, y) => y.s.CompareTo(x.s));
            for (int i = 0; i < Mathf.Min(60, worst.Count); i++) sb.AppendLine(worst[i].line);
            foreach (string l in ovLines) sb.AppendLine(l);
            Debug.Log("[CLIPAUDIT] VEG float " + tf + " buried " + tb + " corridor " + track + " overlaps " + ov);
        }

        private static void Dump(Transform t, int depth, StringBuilder d)
        {
            int rc = t.GetComponentsInChildren<Renderer>().Length;
            if (depth > 3) return;
            var mf = t.GetComponent<MeshFilter>();
            d.AppendLine(new string(' ', depth * 2) + t.name + " [" + t.childCount + " ch, " + rc + " rend" + (mf != null && mf.sharedMesh != null ? ", " + mf.sharedMesh.vertexCount + "v" : "") + "] " + t.position.ToString("F0"));
            if (t.childCount > 40 && depth >= 1) { int n = 0; foreach (Transform c in t) { if (n++ < 3) Dump(c, depth + 1, d); } return; }
            foreach (Transform c in t) Dump(c, depth + 1, d);
        }

        private static void Exit(int code) { if (Application.isBatchMode) EditorApplication.Exit(code); }
    }
}
