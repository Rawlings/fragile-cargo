using System.Collections.Generic;
using FragileCargo.Core.Level;
using FragileCargo.Core.Mounts;
using FragileCargo.Game.Art;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>Amazon's part of the loot placement: the team-challenge stacks, the per-challenge supplies, the zip crate, the river no-go zone and the seven mounts at hand-tuned arcs. Everything shared lives in Levels/Shared/LevelLoot.cs.</summary>
    public static partial class LevelLoot
    {
        private struct Challenge { public string Name; public float S, Length; public bool Bridging; }

        // Mirrors AmazonSettlements.BuildChallenges (Editor/Amazon/AmazonChallenges.cs). Bridging = a gap, ledge, slope or soft ground where planks/logs/rope help.
        private static readonly Challenge[] Challenges =
        {
            new Challenge { Name = "Timber barricade", S = 300f, Length = 56f, Bridging = true },
            new Challenge { Name = "Mud pit 1", S = 480f, Length = 26f, Bridging = true }, new Challenge { Name = "Culvert gap", S = 640f, Length = 56f, Bridging = true },
            new Challenge { Name = "Cliff edge 1", S = 790f, Length = 76f, Bridging = true }, new Challenge { Name = "Winch hill", S = 1020f, Length = 56f, Bridging = true },
            new Challenge { Name = "Narrow ledge", S = 1210f, Length = 42f, Bridging = true }, new Challenge { Name = "Rickety planks", S = 1480f, Length = 38f, Bridging = true },
            new Challenge { Name = "Slick bend", S = 1640f, Length = 26f, Bridging = true }, new Challenge { Name = "Tow pull-out", S = 1700f, Length = 44f, Bridging = true }, new Challenge { Name = "Steep switchback", S = 1925f, Length = 64f, Bridging = true },
            new Challenge { Name = "Sidehill", S = 2080f, Length = 62f, Bridging = true }, new Challenge { Name = "Whoops", S = 2170f, Length = 54f, Bridging = true },
            new Challenge { Name = "Mine tunnel", S = 2380f, Length = 62f, Bridging = true }, new Challenge { Name = "Mud bog", S = 2560f, Length = 54f, Bridging = true },
            new Challenge { Name = "Zip drop", S = 2636f, Length = 58f, Bridging = true }, new Challenge { Name = "Two-hop ford", S = 2730f, Length = 70f, Bridging = true }, new Challenge { Name = "Cliff edge 3", S = 2910f, Length = 62f, Bridging = true },
            new Challenge { Name = "Flooded ford", S = 3090f, Length = 38f, Bridging = true },
        };

        /// <summary>Optional reward: the bonus crate on the zip platform deck (placed at its exact spot, no random search).</summary>
        private static void AddZipCrate(float zoneS)
        {
            Frame f = At(zoneS + RouteBeats.PlatformFwd);
            Vector2 q = f.P + f.R * (RouteBeats.ZipSide * RouteBeats.MoundLat);
            var pos = new Vector3(q.x, _level.HeightAt(q.x, q.y) + RouteBeats.DeckHeight + 0.35f, q.y);
            _specs.Add(new LootSpec { Position = pos, Yaw = 0f, Item = (byte)LootCatalog.Crate, Count = 4, Kind = LootKind.Bonus, S = zoneS + RouteBeats.PlatformFwd });
        }

        private static bool IsTeamBeat(string n) => n == "Timber barricade" || n == "Culvert gap" || n == "Winch hill" || n == "Two-hop ford";

        /// <summary>One big supply stack before a team challenge (and a second on the far side of the gaps so the team relays across): few, large piles, side by side.</summary>
        private static void TeamStacks(Challenge ch, float sd)
        {
            float s = ch.S - 14f, lat = 7.4f * sd;
            bool winch = ch.Name == "Winch hill", barricade = ch.Name == "Timber barricade";
            TryAdd(s, lat, barricade ? LootCatalog.Log : LootCatalog.LongPlank, barricade ? 36 : winch ? 8 : 18, LootKind.Supply, 1f, 3f);
            TryAdd(s - 3f, lat, barricade ? LootCatalog.Plank : LootCatalog.Log, winch ? 6 : 24, LootKind.Supply, 1f, 3f);
            TryAdd(s - 6f, lat, winch ? LootCatalog.Rope : LootCatalog.Plank, winch ? 14 : 24, LootKind.Supply, 1f, 3f);
            if (ch.Name == "Culvert gap" || ch.Name == "Two-hop ford")
            {
                float e = ch.S + ch.Length + 6f;
                TryAdd(e, -7.4f * sd, LootCatalog.LongPlank, 12, LootKind.Supply, 1f, 3f);
                TryAdd(e + 3f, -7.4f * sd, LootCatalog.Log, 14, LootKind.Supply, 1f, 3f);
            }
        }

        private static float SideOf(float s, int salt) => ((Mathf.FloorToInt(s / 37f) + salt) & 1) == 0 ? 1f : -1f;

        private static void PlaceAmazon()
        {
            _reject = (q, h) => { float rsz = q.y - AmazonHeight.RiverCenterAt(q.x); return Mathf.Abs(rsz) < AmazonHeight.RiverHalfAt(q.x, rsz) + 3f; };
            // ---- challenges: building supplies just before (beyond the warning sign), at the start, and just after
                        foreach (Challenge ch in Challenges)
            {
                float sd = SideOf(ch.S, 1);
                if (IsTeamBeat(ch.Name)) TeamStacks(ch, sd);
                if (ch.Bridging)
                {
                    if (ch.Name == "Mud bog")
                    {   // no clean detour: traction mats (planks + tyres) are stacked at both verges before the pit
                        TryAdd(ch.S - 10f, 7.4f * sd, LootCatalog.Plank, Count(LootCatalog.Plank, 2.4f), LootKind.Supply);
                        TryAdd(ch.S - 14f, -7.4f * sd, LootCatalog.Tyre, Count(LootCatalog.Tyre, 1.6f), LootKind.Supply);
                        TryAdd(ch.S - 22f, -7.2f * sd, LootCatalog.Plank, Count(LootCatalog.Plank, 1.8f), LootKind.Supply);
                    }
                    else if (ch.Name.StartsWith("Mud pit"))
                    {   // reward for taking the detour lane (the detour runs on +lat for pit 1, -lat for pit 2)
                        float dl = ch.Name.EndsWith("1") ? 8.2f : -8.2f;
                        TryAdd(ch.S + ch.Length * 0.5f, dl, LootCatalog.Crate, _rng.Next(2, 5), LootKind.Bonus, 5f);
                        TryAdd(ch.S + ch.Length * 0.25f, dl, LootCatalog.ToolKit, Count(LootCatalog.ToolKit, 1f), LootKind.Bonus, 4f);
                    }
                    if (ch.Name == RouteBeats.TowName)
                        TryAdd(ch.S + 6f, 6.4f * sd, LootCatalog.Rope, RouteBeats.TowRopeCount + 1, LootKind.Supply, 2f);
                    else if (ch.Name == RouteBeats.ZipName)
                    {
                        TryAdd(ch.S + 4f, -6.4f * sd, LootCatalog.Rope, RouteBeats.ZipRopeCount + 2, LootKind.Supply, 2f);
                        AddZipCrate(ch.S);
                    }

                }
            }

            // owner 2026-12-13: no scattered caches / loose planks / gap fill. Materials live in a few big stacks at camps and at each team challenge.
            for (float s = 200f; s < _level.TrackLength - 60f; s += R(380f, 520f))
                TryAdd(s, R(8.5f, 11.5f) * (_rng.Next(2) == 0 ? -1f : 1f), LootCatalog.Crate, _rng.Next(2, 5), LootKind.Bonus, 10f);

            PlaceMounts();
            _reject = null;
        }

        /// <summary>
        /// The seven car mounts (<see cref="MountId"/>): one pickup each, spread along the route in the order they pay off. Two sit roadside in plain sight, two are tucked
        /// 17-24 m off the track (a short detour for the curious). They never respawn once fitted; a fresh run strips them and puts them back.
        /// </summary>
        private static void PlaceMounts()
        {
            float chainsS = 420f;                                                     // before the first mud pit (S 480)
            float lampS = Mathf.Max(200f, TrackPath.ArcOf(AmazonLayout.Crossings[0].Center.x, AmazonLayout.Crossings[0].Center.y, out _) - 95f); // before the gorge
            float roofS = 940f;
            float mudKitS = 2330f;                                                    // before the bog (S 2560)
            PlaceMount(MountId.TyreChains, chainsS, new[] { 7.4f, -7.4f, 9.5f });
            PlaceMount(MountId.RoofBox, roofS, new[] { -7.6f, 7.6f, 10f });
            PlaceMount(MountId.LampBar, lampS, new[] { 19f, -19f, 14f, -14f, 10f });
            PlaceMount(MountId.MudKit, mudKitS, new[] { -21f, 21f, 16f, -16f, 11f });
            PlaceMount(MountId.Winch, 975f, new[] { 7.6f, -7.6f, 10f });                           // just before the winch hill (S 1020)
            PlaceMount(MountId.Beacon, 1990f, new[] { 27f, -27f, 31f, -31f, 23f, -23f });          // hidden: 23-31 m off the track in the jungle
            PlaceMount(MountId.BullBar, 2960f, new[] { -7.8f, 7.8f, 10f });                         // before the flooded ford: the snorkel pays off
        }

    }
}
