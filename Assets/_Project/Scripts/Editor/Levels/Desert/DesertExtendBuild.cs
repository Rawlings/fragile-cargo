using FragileCargo.Core.Level;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// EXTEND lane (2026-12-15): set pieces of the two beats after the canyon. Sunken City = crater (terrain, DesertHeight.CityRim) with an obelisk avenue, a collapsed gate, rubble and the
    /// half-buried waving Colossus (Own_Desert_Colossus_01, Tools/blender/props_desert_ext.py) beside the plaza; the temple steps are a terrain ledge (DesertBeats.Ledge) that needs a ramp.
    /// Salt Pan = a field of wrecked caravan wagons (Own_Desert_Wagon_01) among bones, over two storm dust drifts (DesertBeats / SaltDriftStart). Seeded, ground-snapped via DesertPlace.
    /// </summary>
    internal static class DesertExtendBuild
    {
        private const int Seed = 20261216;
        private const float CityBlock = 100f, WreckBlock = 75f;

        private static Vector2 At(float arc, float side, out Vector2 dir)
        {
            var t = DesertLayout.Track; int i = 1;
            while (i < t.Length - 1 && DesertLayout.TrackArc[i] < arc) i++;
            dir = (t[Mathf.Min(i + 1, t.Length - 1)] - t[i - 1]).normalized;
            return t[i] + new Vector2(dir.y, -dir.x) * side;   // +side = right of travel
        }

        private static float ArcOf(int control)
        {
            DesertLayout.NearestTrack(new Vector2(DesertLayout.Control[control].x, DesertLayout.Control[control].z), 80f, out _, out int i);
            return DesertLayout.TrackArc[Mathf.Max(i, 0)];
        }

        /// <summary>True when p is inside a landmark area (the scatter keeps clear so props never clip the set pieces).</summary>
        internal static bool Blocks(Vector2 p)
        {
            Vector3 c = DesertLayout.Control[DesertLayout.CityIndex], w = DesertLayout.Control[DesertLayout.WreckIndex];
            return (p - new Vector2(c.x, c.z)).sqrMagnitude < CityBlock * CityBlock || (p - new Vector2(w.x, w.z)).sqrMagnitude < WreckBlock * WreckBlock;
        }

        public static void Build(Transform root)
        {
            var g = new GameObject("DesertExtend").transform; g.SetParent(root, false);
            var rng = new System.Random(Seed);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            int n = 0;

            // ---- Sunken City ----
            float plaza = ArcOf(DesertLayout.CityIndex);
            Vector2 viewStatue = At(plaza + 10f, DesertExtend.ColossusSide, out _), viewRoad = At(plaza + 10f, 0f, out _);
            Vector2 gp = At(ArcOf(22) - 35f, 0f, out Vector2 gd);
            if (DesertPlace.Put("Own_Desert_Gate_01", g, gp.x, gp.y, Mathf.Atan2(gd.x, gd.y) * Mathf.Rad2Deg, 1.9f, 9f, 0.05f, true) != null) n++;
            for (float s = plaza - DesertExtend.AvenueBefore; s < plaza + 40f; s += DesertExtend.AvenueStep)
            {
                int k = Mathf.RoundToInt((s - plaza) / DesertExtend.AvenueStep);
                float side = (k % 2 == 0 ? 1f : -1f) * R(13f, 16f);
                Vector2 p = At(s, side, out Vector2 d);
                if (DesertExtend.BlocksColossusView(p, viewRoad, viewStatue, true)) { side = -side; p = At(s, side, out d); }   // COLOSSUS: the camera line road -> statue stays clear (ext_colossus_face)
                bool fallen = rng.NextDouble() < 0.3;
                if (DesertPlace.Put("Own_Desert_Obelisk_01", g, p.x, p.y, R(0f, 360f), R(0.9f, 1.2f), 2.5f, fallen ? 0.2f : 0.6f, true, fallen ? R(55f, 80f) : R(-6f, 6f)) != null) n++;
                Vector2 q = At(s + 12f, -Mathf.Sign(side) * R(11f, 18f), out _);
                if (!DesertExtend.BlocksColossusView(q, viewRoad, viewStatue, true) && DesertPlace.Put(rng.NextDouble() < 0.5 ? "Own_Desert_Pillar_01" : "Own_Desert_RuinArch_01", g, q.x, q.y, R(0f, 360f), R(1.3f, 1.9f), 3f, 0.15f, true) != null) n++;
            }

            Vector2 cp = At(plaza + 10f, DesertExtend.ColossusSide, out Vector2 cd);
            Vector2 toRoad = At(plaza + 10f, 0f, out _);
            // the exported model faces +Z in Unity: YawToward alone faces the road (the earlier +180 turned its back on it; seen in ext_colossus_wide)
            GameObject colossus = DesertPlace.Put(DesertExtend.ColossusBody, g, cp.x, cp.y, DesertPlace.YawToward(cp, toRoad), 1.0f, DesertExtend.ColossusFootprint, DesertExtend.ColossusSink, true);
            if (colossus != null)
            {
                colossus.name = "Colossus"; n++;
                // COLOSSUS: head + sand drift are separate FBX pieces with the body's origin: children at identity assemble the statue (sand carries a collider, the head 32 m up does not need one)
                foreach (string piece in new[] { DesertExtend.ColossusHead, DesertExtend.ColossusSand })
                {
                    GameObject part = DesertPlace.Spawn(piece, colossus.transform);
                    if (part == null) continue;
                    part.transform.localPosition = Vector3.zero; part.transform.localRotation = Quaternion.identity; part.transform.localScale = Vector3.one; n++;
                    if (piece == DesertExtend.ColossusSand)
                        foreach (MeshFilter mf in part.GetComponentsInChildren<MeshFilter>()) if (mf.sharedMesh != null) mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
                }
            }
            // ruins ringing the plaza in CLUSTERS (courtyard remnants, boulder cairns, rows of fallen columns), with empty ground between them; none on the road-to-statue camera line
            for (int c = 0; c < 8; c++)
            {
                float cs = plaza + new[] { -105f, -70f, -35f, -12f, 25f, 55f, 85f, 110f }[c] + R(-6f, 6f);
                float cside = (c % 2 == 0 ? 1f : -1f) * R(34f, 78f);
                Vector2 cc = At(cs, cside, out Vector2 cdir);
                if ((cc - cp).magnitude < 44f || DesertExtend.BlocksColossusView(cc, toRoad, cp, true)) continue;
                int kind = c % 3, count = kind == 0 ? R(0f, 1f) < 0.5f ? 5 : 6 : kind == 1 ? 5 : 4;
                for (int i = 0; i < count; i++)
                {
                    Vector2 p;
                    if (kind == 2) p = cc + cdir * ((i - 1.5f) * 5.5f) + new Vector2(R(-1.2f, 1.2f), R(-1.2f, 1.2f));   // a row of fallen columns along the road direction
                    else { float ang = R(0f, 360f) * Mathf.Deg2Rad, rad = R(1.5f, 9f); p = cc + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * rad; }
                    string m = kind == 2 ? "Own_Desert_Pillar_01" : kind == 0 ? (i == 0 ? "Own_Desert_RuinArch_01" : i < 3 ? "Own_Desert_Pillar_01" : "Own_Desert_Boulder_0" + (1 + i % 6)) : "Own_Desert_Boulder_0" + (1 + (i + c) % 6);
                    bool tall = m.Contains("Pillar") || m.Contains("Arch");
                    if ((p - cp).magnitude < 40f || DesertExtend.BlocksColossusView(p, toRoad, cp, tall)) continue;
                    float yaw = kind == 2 ? Mathf.Atan2(cdir.x, cdir.y) * Mathf.Rad2Deg + 90f + R(-8f, 8f) : R(0f, 360f);
                    if (DesertPlace.Put(m, g, p.x, p.y, yaw, tall ? R(1.3f, 1.9f) : R(1.2f, 2.4f), 3f, 0.2f, true, kind == 2 ? R(70f, 84f) : 0f) != null) n++;
                }
            }

            // ---- Salt Pan: wrecked caravan field ----
            float wreck = ArcOf(DesertLayout.WreckIndex);
            for (int i = 0; i < DesertExtend.WreckCount; i++)
            {
                float s = wreck + R(-70f, 70f), side = (i % 2 == 0 ? 1f : -1f) * R(14f, 48f);
                Vector2 p = At(s, side, out Vector2 d);
                if (DesertPlace.Put("Own_Desert_Wagon_01", g, p.x, p.y, R(0f, 360f), R(1.1f, 1.5f), 5f, 0.1f, true) != null) n++;
                Vector2 b = p + new Vector2(R(-8f, 8f), R(-8f, 8f));
                string bone = i % 3 == 0 ? "Own_Desert_Ribs_01" : i % 3 == 1 ? "Own_Desert_Skull_01" : "Own_Desert_BonePile_01";
                if (DesertPlace.Put(bone, g, b.x, b.y, R(0f, 360f), R(1.6f, 2.6f), 1f, 0.02f) != null) n++;
            }

            for (int i = 0; i < 5; i++)   // toppled obelisks marking the pan like gravestones
            {
                Vector2 p = At(wreck + R(-130f, 130f), (rng.NextDouble() < 0.5 ? 1f : -1f) * R(30f, 90f), out _);
                if (DesertPlace.Put("Own_Desert_Obelisk_01", g, p.x, p.y, R(0f, 360f), R(0.9f, 1.3f), 2.5f, 0.2f, true, R(60f, 82f)) != null) n++;
            }

            int settled = 0; float dropped = 0f;   // GATEFIX: nothing hovers (tilted obelisks / boulder piles were placed by a 5-point footprint only)
            foreach (Transform c in g) { if (c.name == "Colossus") continue; float d = DesertPlace.Settle(c.gameObject); if (d > 0f) { settled++; dropped += d; } }
            Debug.Log("[DesertExtend] placed " + n + " set-piece instances; settled " + settled + " hovering ones by " + dropped.ToString("F1") + " m in total");
        }
    }
}
