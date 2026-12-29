using FragileCargo.Core.Level;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// The processional avenue that leaves the start pyramid (owner: "put all those things at the road when driving away from the pyramid, not on top of it"):
    /// from the ground exit along <see cref="DesertLayout.Track"/> come temple gates straddling the road (the first flanked by the colossus pair), sphinx pairs, obelisk rows,
    /// braziers and banners on both sides, and at the exit a framing precinct wall with bastion pylons. Every piece sits >= 12 m off the road edge (lane >= 14 m, gates 15 m inside),
    /// is dropped when any other stretch of track is nearby, and is seated on DesertHeight like the old dressing.
    /// </summary>
    internal static class DesertPyramidPrecinct
    {
        private const float AvenueLen = 420f, GateScale = 1.5f, SphinxSide = 17f, ObeliskSide = 15f, FireSide = 14f, WallSide = 30f;
        private static float AvenueEndArc => DesertBiomes.Edge(0) - 75f;   // the fin cut's spur starts 62 m before its edge
        private static readonly float[] GateAt = { 34f, 140f, 250f, 360f };

        private static GameObject _root;
        private static int _count;
        private static System.Random _rng = new System.Random(77031);   // natural pass: seeded jitter so the avenue is weathered, uneven and repeatable

        private static float J(float amp) => ((float)_rng.NextDouble() * 2f - 1f) * amp;

        /// <summary>Ages a placed piece: leans it a few degrees, buries its foot in drifted sand.</summary>
        private static void Age(GameObject go, float tilt, float sink)
        {
            if (go == null) return;
            Vector3 e = go.transform.eulerAngles;
            go.transform.rotation = Quaternion.Euler(J(tilt), e.y, J(tilt));
            go.transform.position += Vector3.down * Mathf.Abs(J(sink));
        }

        internal static void Build(GameObject dressRoot)
        {
            _root = new GameObject("PyramidAvenue"); _root.transform.SetParent(dressRoot.transform, false); _count = 0;
            int idx = DesertLayout.SpiralCount, n = DesertLayout.Track.Length;

            // arc-length samples along the track from the exit
            float s = 0f, nextPair = 52f; int pairNo = 0, gateNo = 0; _rng = new System.Random(77031); Vector2 last = DesertLayout.Track[idx];
            for (int i = idx + 1; i < n && s < AvenueLen; i++)
            {
                if (DesertLayout.TrackArc[i] > AvenueEndArc) break;   // BIOMES3: nothing of the avenue stands in or beyond the fin cut (gates/sphinxes were visible straight down the cleft)
                Vector2 pt = DesertLayout.Track[i];
                s += Vector2.Distance(pt, last); last = pt;
                Vector2 tan = (DesertLayout.Track[Mathf.Min(i + 2, n - 1)] - DesertLayout.Track[Mathf.Max(i - 2, idx)]).normalized, side = new Vector2(-tan.y, tan.x);

                if (gateNo < GateAt.Length && s >= GateAt[gateNo])
                {
                    // D-solo/passability: a gate whose pier would stand on another stretch of track (the last pyramid lap runs beside the exit) is dropped. Seg 63->64 (arc 6454)
                    // hit a gate pier in the lap-10 terrace lane at road height with the crate at 70 %.
                    if (!GateClearOfOtherRoad(i, pt, side)) { Debug.Log("[PyramidAvenue] gate " + gateNo + " dropped at track index " + i + ": another road lane within its piers"); gateNo++; nextPair = s + 24f; continue; }
                    PlaceGate(pt, tan, side);
                    if (gateNo == 0) { Place("Colossus", pt, side, 26f, 1.0f, true); Place("Colossus", pt, side, -26f, 1.0f, true); }
                    gateNo++; nextPair = s + 24f + J(8f); continue;
                }

                if (s < nextPair) continue;
                // keep 12 m clear around each gate
                bool nearGate = false; foreach (float g in GateAt) if (Mathf.Abs(s - g) < 14f) nearGate = true;
                if (nearGate) continue;
                for (int sg = -1; sg <= 1; sg += 2)
                {
                    if (_rng.NextDouble() < 0.28) continue;   // missing pieces: no mirrored pairs
                    int kind = _rng.NextDouble() < 0.3 ? _rng.Next(4) : pairNo % 4;
                    Vector2 jp = pt + tan * J(7f);            // each side drifts along the road independently
                    switch (kind)
                    {
                        case 0: Place("Sphinx", jp, side, sg * (SphinxSide + J(4f)), 1.3f + J(0.12f), true, tilt: 2f, sink: 0.7f); break;
                        case 1: Place("Brazier", jp, side, sg * (FireSide + J(3f)), 1.1f, true, lit: true, tilt: 1f); Place("Banner", jp + tan * 7f, side, sg * (FireSide + 2f + J(4f)), 2f, true, tilt: 5f, sink: 0.4f); break;
                        case 2: Place(_rng.NextDouble() < 0.3 ? "ObeliskSmall" : "Obelisk", jp, side, sg * (ObeliskSide + J(4f)), 1.1f + J(0.15f), false, tilt: 6f, sink: 1.2f); Place("ObeliskSmall", jp + tan * J(10f), side, sg * (ObeliskSide + 3f + J(5f)), 1.0f, false, tilt: 9f, sink: 0.8f); break;
                        default: Place("Banner", jp, side, sg * (FireSide + J(3f)), 2f, true, tilt: 5f, sink: 0.4f); Place("Brazier", jp + tan * 6f, side, sg * (FireSide + 1f + J(3f)), 1.1f, true, lit: _rng.NextDouble() < 0.6, tilt: 1f); break;
                    }
                }

                pairNo++; nextPair = s + 22f + J(12f);
            }

            BuildWallAndPylons(idx, n);
            Debug.Log("[PyramidAvenue] " + gateNo + " gates, " + _count + " pieces along " + AvenueLen + " m of road");
        }

        /// <summary>Precinct wall segments either side of the exit (arc 70-170 m beyond the first gate would block views, so 40-150) and bastion pylons framing it.</summary>
        private static void BuildWallAndPylons(int idx, int n)
        {
            float s = 0f, acc = 99f; Vector2 last = DesertLayout.Track[idx];
            for (int i = idx + 1; i < n && s < 170f; i++)
            {
                if (DesertLayout.TrackArc[i] > AvenueEndArc) break;
                Vector2 pt = DesertLayout.Track[i];
                float d = Vector2.Distance(pt, last); s += d; acc += d; last = pt;
                Vector2 tan = (DesertLayout.Track[Mathf.Min(i + 2, n - 1)] - DesertLayout.Track[Mathf.Max(i - 2, idx)]).normalized, side = new Vector2(-tan.y, tan.x);
                if (s > 60f && s < 66f) for (int sg = -1; sg <= 1; sg += 2) Place("Bastion", pt, side, sg * (WallSide + 8f), 1.4f, false);
                if (s < 40f || s > 150f || acc < 11.5f) continue;
                acc = 0f;
                for (int sg = -1; sg <= 1; sg += 2)
                {
                    if (_rng.NextDouble() < 0.22) continue;   // gaps where blocks have gone
                    Vector2 pos = pt + side * sg * (WallSide + J(2.5f)) + tan * J(1.5f);
                    if (!Clear(pos, WallSide - 8f)) continue;
                    float y = Mathf.Min(DesertHeight.Height(pos.x, pos.y), DesertHeight.Height(pos.x + tan.x * 5f, pos.y + tan.y * 5f), DesertHeight.Height(pos.x - tan.x * 5f, pos.y - tan.y * 5f)) - 0.9f;
                    Age(DesertPyramidDress.Put(_root, "WallBlock", pos, Mathf.Atan2(tan.x, tan.y) * Mathf.Rad2Deg + 90f + J(10f), 2f * (0.8f + 0.3f * (float)_rng.NextDouble()), y - Mathf.Abs(J(0.6f))), 4f, 0.8f); _count++;
                }
            }
        }

        private static bool GateClearOfOtherRoad(int idx, Vector2 pt, Vector2 side)
        {
            float arc = DesertLayout.TrackArc[idx];
            for (float l = -20f; l <= 20f; l += 2f)
            {
                if (Mathf.Abs(l) < 6f) continue;   // the avenue's own road runs through the gate
                if (!DesertLayout.NearestTrack(pt + side * l, 7f, out float d, out int ti)) continue;
                if (Mathf.Abs(DesertLayout.TrackArc[ti] - arc) > 60f) return false;
            }

            return true;
        }

        private static void PlaceGate(Vector2 pt, Vector2 tan, Vector2 side)
        {
            float gy = Mathf.Min(DesertHeight.Height(pt.x + side.x * 13f, pt.y + side.y * 13f), DesertHeight.Height(pt.x - side.x * 13f, pt.y - side.y * 13f)) - 0.6f;
            Age(DesertPyramidDress.Put(_root, "Gate", pt, Mathf.Atan2(tan.x, tan.y) * Mathf.Rad2Deg + J(3f), GateScale, gy - 0.3f), 0.8f, 0.4f); _count++;
        }

        /// <summary>True when no track sample (any stretch) is closer than <paramref name="minDist"/> to the point.</summary>
        private static bool Clear(Vector2 p, float minDist) => !DesertLayout.NearestTrack(p, minDist, out float d, out _) || d >= minDist;

        private static void Place(string kit, Vector2 pt, Vector2 side, float lateral, float scale, bool faceRoad, bool lit = false, float tilt = 0f, float sink = 0f)
        {
            Vector2 pos = pt + side * lateral;
            if (!Clear(pos, Mathf.Abs(lateral) - 3.5f)) return;
            float y = Mathf.Min(DesertHeight.Height(pos.x, pos.y), DesertHeight.Height(pos.x + 3f, pos.y), DesertHeight.Height(pos.x - 3f, pos.y), DesertHeight.Height(pos.x, pos.y + 3f), DesertHeight.Height(pos.x, pos.y - 3f)) - 0.4f;
            Vector2 toRoad = -side * Mathf.Sign(lateral);
            float yaw = faceRoad ? Mathf.Atan2(toRoad.x, toRoad.y) * Mathf.Rad2Deg + J(25f) : (float)_rng.NextDouble() * 360f;
            GameObject g = DesertPyramidDress.Put(_root, kit, pos, yaw, scale, y, lit);
            if (g != null) { _count++; Age(g, tilt, sink); }
        }
    }
}
