using System.Collections.Generic;
using FragileCargo.Core.Level;
using UnityEngine;

namespace FragileCargo.Game
{
    /// <summary>Builds the auto-boarding bot's waypoint list from <see cref="AmazonLayout.Track"/> (called by the scene builder; plain Transform work, no editor APIs).</summary>
    public static class AmazonBotRoute
    {
        private const float StraightSpacing = 32f;
        private const float BridgeSpacing = 10f;
        private const float BridgeZone = 30f;
        private const float BridgeApproach = 50f;   // line up on the deck axis this far out (full alignment inside 36 m)
        private const float BridgeCap = 4.5f;       // m/s inside the approach
        private const float WeaveCap = 4.5f;
        private const float CurveMinSpacing = 8f;
        private const float CurveDegrees = 8f;
        private const float PlankStopBefore = 8f;   // PlankPlacer aims 8 m ahead of the car: stop that far before the gap centre
        private const float PlankHoldSeconds = 8f;
        private const float CheckpointHoldSeconds = 3.5f;
        private const float BargeHoldSeconds = 85f;
        private const float BotCruiseSpeed = 9f;

        /// <summary>Base Camp -> P1 -> P2 -> P3 -> dock along AmazonLayout.Track (hold at each checkpoint so the pickup fires), then the old barge sequence kept as built.</summary>
        public static void Build(BoardingRoute route)
        {
            // The builder's route ends with: dock line-up, barge deck (hold), far dock line-up, delivery. Keep those last four exactly.
            Transform[] old = route.Waypoints;
            var tail = new List<Vector3>();
            if (old != null && old.Length >= 13)
                for (int i = 8; i < old.Length; i++) tail.Add(old[i].position); // board the raft, ride it, drive off to the delivery zone (D-raft-3)
            else
            {
                tail.Add(new Vector3(0f, 0f, AmazonLayout.HarborDockZ - 12f));
                tail.Add(new Vector3(0f, 0f, RiverRide.RaftMoorZ - 3f));
                tail.Add(new Vector3(RiverRide.DockX, 0f, RiverRide.DockPoint.z - 6f));
                tail.Add(new Vector3(RiverRide.DockX, 0f, RiverRide.PierNoseZ - 3f));
                tail.Add(AmazonLayout.DeliveryZone);
            }

            var points = new List<Vector3>();
            var holds = new List<float>();
            float length = FragileCargo.Game.Art.TrackPath.Length;

            // Arcs the route must hit: checkpoints (hold so the package loads) and, before the broken bridge, a stop where the support rider's plank can be laid.
            var required = new SortedDictionary<float, float>();
            for (int c = 0; c < AmazonLayout.Checkpoints.Length; c++)
                required[FragileCargo.Game.Art.TrackPath.ArcOf(AmazonLayout.Checkpoints[c].x, AmazonLayout.Checkpoints[c].z, out _)] = CheckpointHoldSeconds;

            var crossingArcs = new List<float>();
            foreach (AmazonLayout.CreekCrossing crossing in AmazonLayout.Crossings)
            {
                float xs = FragileCargo.Game.Art.TrackPath.ArcOf(crossing.Center.x, crossing.Center.y, out _);
                crossingArcs.Add(xs);
                if (!crossing.Broken) continue;
                required[Mathf.Max(0f, xs - PlankStopBefore)] = PlankHoldSeconds;
            }

            List<LateralGroup> groups = LateralLine();
            // A hold inside a lateral weave would park the rig on the weave line (in a rock): hold just before the weave starts instead.
            foreach (KeyValuePair<float, float> kv in new List<KeyValuePair<float, float>>(required))
                for (int g = 0; g < groups.Count; g++)
                    if (kv.Key > groups[g].From - 0.5f && kv.Key < groups[g].To)
                    {
                        required.Remove(kv.Key);
                        required[Mathf.Max(0f, groups[g].From - 0.4f)] = kv.Value;
                        break;
                    }

            var pending = new List<KeyValuePair<float, float>>(required);
            int pi = 0;
            float sArc = 0f;
            while (true)
            {
                bool isEnd = sArc >= length - 0.5f;
                float hold = 0f;
                Vector3 wp = AtLateral(sArc, Lateral(groups, sArc));
                // Bridges are straight decks laid on the chord of the (curving) track: line up on the deck axis through the crossing centre well before and after it.
                for (int c = 0; c < crossingArcs.Count; c++)
                {
                    float dc = sArc - crossingArcs[c];
                    float w = Mathf.Clamp01((BridgeApproach - Mathf.Abs(dc)) / 14f);
                    if (w <= 0f) continue;
                    AmazonLayout.CreekCrossing cr = AmazonLayout.Crossings[c];
                    Vector3 straight = new Vector3(cr.Center.x + cr.Dir.x * dc, 0f, cr.Center.y + cr.Dir.y * dc);
                    wp = Vector3.Lerp(wp, straight, w * w * (3f - 2f * w));
                }

                points.Add(wp);
                bool requiredHere = pi < pending.Count && Mathf.Abs(pending[pi].Key - sArc) < 0.5f;
                if (requiredHere) { hold = pending[pi].Value; pi++; }
                float cap = 0f;
                for (int c = 0; c < crossingArcs.Count; c++) if (Mathf.Abs(sArc - crossingArcs[c]) < 40f) cap = -BridgeCap;
                for (int g = 0; g < groups.Count; g++) if (sArc > groups[g].From - 8.05f && sArc < groups[g].To + 4f) cap = -WeaveCap;
                holds.Add(isEnd ? 0f : (hold > 0f ? hold : cap));
                if (isEnd) break;

                float step = StraightSpacing;
                bool zone = false;
                for (int c = 0; c < crossingArcs.Count; c++) if (Mathf.Abs(sArc - crossingArcs[c]) < BridgeApproach) zone = true;
                for (int g = 0; g < groups.Count; g++) if (sArc > groups[g].From - 8.05f && sArc < groups[g].To + 4f) zone = true;
                if (zone) step = BridgeSpacing * 0.6f;
                else
                {
                    Vector2 d0 = FragileCargo.Game.Art.TrackPath.Tangent(sArc), d1 = FragileCargo.Game.Art.TrackPath.Tangent(Mathf.Min(length, sArc + CurveMinSpacing));
                    if (Vector2.Angle(d0, d1) >= CurveDegrees * 0.5f) step = CurveMinSpacing;
                }

                float next = Mathf.Min(sArc + step, length);
                // Do not stride over the start of a dense zone (a weave or a bridge approach).
                for (int g = 0; g < groups.Count; g++) { float zs = groups[g].From - 8f; if (sArc < zs - 0.01f && next > zs) next = zs; }
                for (int c = 0; c < crossingArcs.Count; c++) { float zs = crossingArcs[c] - BridgeApproach; if (sArc < zs - 0.01f && next > zs) next = zs; }
                if (pi < pending.Count && pending[pi].Key < next - 0.01f) next = Mathf.Max(pending[pi].Key, sArc + 0.6f);
                sArc = next;
            }

            // The track ends at the dock line-up (z = HarborDockZ + 4), as the old route's waypoint did.
            for (int i = 0; i < tail.Count; i++)
            {
                points.Add(tail[i]);
                holds.Add(i == 1 ? BargeHoldSeconds : 0f); // aboard the raft: wait for the deck load to cast it off and the ride to dock
            }

            if (old != null) foreach (Transform t in old) if (t != null) Object.DestroyImmediate(t.gameObject);
            route.Waypoints = new Transform[points.Count];
            for (int i = 0; i < points.Count; i++)
            {
                var wp = new GameObject("Waypoint" + i).transform;
                wp.SetParent(route.transform, false);
                wp.position = points[i];
                route.Waypoints[i] = wp;
            }

            route.HoldSeconds = holds.ToArray();
            route.CruiseSpeed = BotCruiseSpeed;
        }

        private static List<LateralGroup> _lateralCache;

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _lateralCache = null;
        }

        /// <summary>World ground-plane point at <paramref name="arc"/> on the bot's weave line (the chicane / detour / slalom lane); for the route-segment harness.</summary>
        public static Vector3 BotLinePoint(float arc)
        {
            if (_lateralCache == null) _lateralCache = LateralLine();
            return AtLateral(arc, Lateral(_lateralCache, arc));
        }

        private struct LateralGroup
        {
            public float From, To;
            public float[] S, Lat;
        }

        private static Vector3 AtLateral(float arc, float lat)
        {
            Vector2 p = FragileCargo.Game.Art.TrackPath.At(arc), t = FragileCargo.Game.Art.TrackPath.Tangent(arc);
            Vector2 r = new Vector2(t.y, -t.x);
            p += r * lat;
            return new Vector3(p.x, 0f, p.y);
        }

        private static float Lateral(List<LateralGroup> groups, float s)
        {
            for (int g = 0; g < groups.Count; g++)
            {
                LateralGroup grp = groups[g];
                if (s <= grp.From || s >= grp.To) continue;
                for (int k = 0; k + 1 < grp.S.Length; k++)
                {
                    if (s > grp.S[k + 1]) continue;
                    float t = Mathf.Clamp01((s - grp.S[k]) / Mathf.Max(0.01f, grp.S[k + 1] - grp.S[k]));
                    return Mathf.Lerp(grp.Lat[k], grp.Lat[k + 1], t * t * (3f - 2f * t));
                }
            }

            return 0f;
        }

        private static LateralGroup Group(params float[] sl)
        {
            int n = sl.Length / 2;
            var g = new LateralGroup { S = new float[n], Lat = new float[n] };
            for (int i = 0; i < n; i++) { g.S[i] = sl[i * 2]; g.Lat[i] = sl[i * 2 + 1]; }
            g.From = g.S[0]; g.To = g.S[n - 1];
            return g;
        }

        /// <summary>The bot's lateral line (m, + = right of travel) through each challenge, mirrored from the geometry in AmazonChallenges (log chicanes, mud detours, rockfall lanes, switchback barriers, slalom).</summary>
        private static List<LateralGroup> LateralLine()
        {
            var list = new List<LateralGroup>();
            // Fallen-log chicanes: log i at s0+6+i*spacing spans the centre from the side=+1 (even) / -1 (odd) edge; the opening is on the other side.
            ChicaneGroup(list, 300f, 5, 17f, 6f, 1f, 8f);  // short lead-in: the camp hold sits at the start of the weave; 7 m straight-through gap, ~1 m weave
            // Fallen logs 2 (2730) is the LOOSE-log jam: no fixed logs, shove through on the centreline (no lane).
            // Mud pits: drive the detour lane beside the divider (mudSide -1 -> detour on the right).
            list.Add(Group(480f - 36f, 0f, 480f - 12f, 6.7f, 480f + 24f + 6f, 6.7f, 480f + 24f + 26f, 0f));
            // Culvert gap (640): the washed-out ditch is built STRAIGHT along the track tangent at arc 646 (Frame at one point), so a bot following the curving track runs into its cheek rails: follow the straight axis.
            StraightGroup(list, 646f, 646f, 683f, 14f);
            // Slick bend (1640): bot skates straight through (grip x0.5)
            // Rockfall: the clear line 3.8 * sin(d / len * 2 pi * k + seed).
            // Bowling alley (1020) and Mine tunnel (2380): plough straight down the centre.
            // Switchback barriers at s0+8+i*22 (even: opening left).
            ChicaneGroup(list, 1925f, 3, 22f, 8f, 1f, 14f);
            // Slalom: 4 gates at s0+10+i*18, 6 barrels each, >= 7 m straight-through gap.
            ChicaneGroup(list, 3470f, 4, 18f, 10f, 1.5f, 14f);
            return list;
        }

        /// <summary>The bot's line along a structure built STRAIGHT from the track point/tangent at <paramref name="anchor"/>: lateral offset of that straight axis from the (curving) track, between arcs from..to, eased in/out over <paramref name="ramp"/>.</summary>
        private static void StraightGroup(List<LateralGroup> list, float anchor, float from, float to, float ramp)
        {
            Vector2 p0 = FragileCargo.Game.Art.TrackPath.At(anchor), t0 = FragileCargo.Game.Art.TrackPath.Tangent(anchor);
            var sl = new List<float> { from - ramp, 0f };
            for (float s = from; s < to + 0.01f; s += 4f)
            {
                Vector2 q = p0 + t0 * (s - anchor), pt = FragileCargo.Game.Art.TrackPath.At(s), tt = FragileCargo.Game.Art.TrackPath.Tangent(s);
                sl.Add(s); sl.Add(Vector2.Dot(q - pt, new Vector2(tt.y, -tt.x)));
            }

            sl.Add(to + ramp); sl.Add(0f);
            list.Add(Group(sl.ToArray()));
        }

        private static void ChicaneGroup(List<LateralGroup> list, float s0, int n, float spacing, float first, float amp, float ramp)
        {
            var sl = new List<float> { s0 + first - ramp, 0f };
            for (int i = 0; i < n; i++)
            {
                float side = i % 2 == 0 ? 1f : -1f;
                sl.Add(s0 + first + i * spacing);
                sl.Add(-side * amp);
            }

            sl.Add(s0 + first + (n - 1) * spacing + 12f);
            sl.Add(0f);
            list.Add(Group(sl.ToArray()));
        }

        private static void RockfallGroup(List<LateralGroup> list, float s0, float len, int seed, float k)
        {
            var sl = new List<float> { s0 - 14f, 0f };
            for (float d = 0f; d <= len; d += 4f)
            {
                sl.Add(s0 + d);
                sl.Add(3.8f * Mathf.Sin(d / len * Mathf.PI * 2f * k + seed));
            }

            sl.Add(s0 + len + 10f);
            sl.Add(0f);
            list.Add(Group(sl.ToArray()));
        }
    }
}
