using System;
using System.Collections.Generic;
using UnityEngine;

namespace FragileCargo.Core.Level
{
    /// <summary>A stretch of the track (arc length, metres) that must be driven through: a challenge set piece or a bridge crossing with its approach and exit.</summary>
    public readonly struct ChallengeZone
    {
        public readonly string Name;
        public readonly float Start;
        public readonly float End;
        public readonly bool Bridge;

        public ChallengeZone(string name, float start, float end, bool bridge)
        {
            Name = name;
            Start = start;
            End = end;
            Bridge = bridge;
        }

        public float Mid => (Start + End) * 0.5f;
    }

    /// <summary>
    /// Single source for where the challenges and bridges are along the track. <c>Editor/Amazon/AmazonChallenges.cs</c> builds the set pieces from
    /// <see cref="Challenges"/>; recovery and checkpoint progress read <see cref="All"/> so a car that jumped a challenge is put back BEFORE it, not beyond.
    /// </summary>
    [global::FragileCargo.Core.AllowStatic("Deterministic table built lazily from constants.")]
    public static class ChallengeZones
    {
        /// <summary>Bridge zone: this much track before / after the deck.</summary>
        public const float BridgeMargin = 25f;

        /// <summary>One set piece: start arc and length (m).</summary>
        public readonly struct Piece
        {
            public readonly string Name;
            public readonly float S;
            public readonly float Length;

            public Piece(string name, float s, float length)
            {
                Name = name;
                S = s;
                Length = length;
            }
        }

        public static readonly Piece[] Challenges =
        {
            new Piece("Timber barricade", 300f, 56f),
            new Piece("Mud pit 1", 480f, 26f),
            new Piece("Culvert gap", 640f, 56f),
            new Piece("Cliff edge 1", 790f, 76f),
            new Piece("Winch hill", 1020f, 70f),
            new Piece("Narrow ledge", 1210f, 42f),
            new Piece("Rickety planks", 1480f, 38f),
            new Piece("Slick bend", 1640f, 26f),
            new Piece("Tow pull-out", 1700f, 44f),
            new Piece("Steep switchback", 1925f, 64f),
            new Piece("Sidehill", 2080f, 62f),
            new Piece("Whoops", 2170f, 54f),
            new Piece("Mine tunnel", 2380f, 62f),
            new Piece("Mud bog", 2560f, 54f),
            new Piece("Zip drop", 2636f, 58f),
            new Piece("Two-hop ford", 2730f, 70f),
            new Piece("Cliff edge 3", 2910f, 62f),
            new Piece("Flooded ford", 3090f, 38f),
            new Piece("Log slalom", 3470f, 86f),
        };

        private static ChallengeZone[] _all;
        private static ILevel _allLevel;

        /// <summary>Every zone of the current level (bridges + the challenges), ordered by start arc. Cached per level.</summary>
        public static ChallengeZone[] All => For(LevelContext.Current);

        /// <summary>Zones of <paramref name="level"/>: one bridge zone per crossing, plus the hand-placed set pieces on the Amazon route.</summary>
        public static ChallengeZone[] For(ILevel level)
        {
            if (_all == null || !ReferenceEquals(_allLevel, level))
            {
                _all = Build(level);
                _allLevel = level;
            }

            return _all;
        }

        /// <summary>The piece with this name (used by the level generator).</summary>
        public static Piece Get(string name)
        {
            for (int i = 0; i < Challenges.Length; i++) if (Challenges[i].Name == name) return Challenges[i];
            throw new ArgumentException("unknown challenge " + name);
        }

        /// <summary>Set pieces that stand solid above the road (wall, ramps, decks, mound): the track height inside them is inside geometry. The others are road-level.</summary>
        public static bool IsRaised(string name) => name == "Timber barricade" || name == "Culvert gap" || name == "Winch hill" || name == "Rickety planks"
            || name == "Zip drop" || name == "Two-hop ford";

        /// <summary>Length of the bridge deck of crossing <paramref name="i"/> (m); the same formula the bridge builder uses.</summary>
        public static float DeckLength(int i) => DeckLength(LevelContext.Current, i);

        public static float DeckLength(ILevel level, int i) => Mathf.Max(i == 0 ? 32f : 20f, level.Crossings[i].LipHalf * 2f + 6f);

        private static ChallengeZone[] Build(ILevel level)
        {
            var list = new List<ChallengeZone>();
            string[] bridgeNames = { "gorge", "creek", "broken bridge" };
            TrackCrossing[] crossings = level.Crossings;
            for (int i = 0; i < crossings.Length; i++)
            {
                TrackCrossing c = crossings[i];
                if (!level.NearestTrack(c.Center, 40f, out _, out int idx)) continue;
                float half = DeckLength(level, i) * 0.5f + BridgeMargin;
                float arc = level.TrackArc[idx];
                list.Add(new ChallengeZone(i < bridgeNames.Length ? bridgeNames[i] : "bridge", Mathf.Max(0f, arc - half), arc + half, true));
            }

            if (ReferenceEquals(level, AmazonLevel.Instance))
                for (int i = 0; i < Challenges.Length; i++) list.Add(new ChallengeZone(Challenges[i].Name, Challenges[i].S, Challenges[i].S + Challenges[i].Length, false));
            list.Sort((p, q) => p.Start.CompareTo(q.Start));
            return list.ToArray();
        }
    }
}
