using UnityEngine;

namespace FragileCargo.Core.Build
{
    /// <summary>What the build menu shows. The Game layer (BuildInput) fills it, the UI layer (BuildMenu) draws it; neither knows the other. Bump <see cref="Version"/> after changing anything.</summary>
    public static class BuildHud
    {
        public const int MaxCost = 6, MaxPieces = 10;

        public struct CostLine
        {
            public string Item;
            public int Need, Have;
        }

        public static bool Active;
        public static int Selected;
        public static int PieceCount;
        public static readonly string[] PieceNames = new string[MaxPieces];
        /// <summary>Catalog key of the item each piece is made of (for its icon); null = none.</summary>
        public static readonly string[] PieceItemKeys = new string[MaxPieces];
        public static readonly bool[] Affordable = new bool[MaxPieces];
        /// <summary>How many of each hotbar piece's item the vehicle stash holds.</summary>
        public static readonly int[] Counts = new int[MaxPieces];
        public static string Title, Blurb, Variant;
        public static int CostCount;
        public static readonly CostLine[] Cost = new CostLine[MaxCost];
        public static bool Valid;
        public static string Status;
        /// <summary>"Too far from the car: the materials stay in it" and similar; null when materials are in reach.</summary>
        public static string MaterialNote;
        /// <summary>Caption under the cost list: the counts are the shared vehicle stash, usable from anywhere.</summary>
        public const string StashHint = "Counts: vehicle stash";
        /// <summary>Hold-E progress (0..1) of taking a piece apart; -1 when not deconstructing.</summary>
        public static float DeconstructProgress = -1f;
        public static string DeconstructTarget;
        /// <summary>Keycap labels for the hint footer (filled from GameInput so they follow rebinding).</summary>
        public static string KeyPlace = "LMB", KeyRotate = "Z X", KeyPiece = "Wheel", KeyVariant = "V", KeyExit = "B", KeyTake = "E";
        public static int Version;

        public static void Touch() => Version++;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            Active = false;
            Selected = 0;
            PieceCount = 0;
            CostCount = 0;
            DeconstructProgress = -1f;
            Version = 0;
            Title = Blurb = Variant = Status = MaterialNote = DeconstructTarget = null;
            Valid = false;
            KeyPlace = "LMB"; KeyRotate = "Z X"; KeyPiece = "Wheel"; KeyVariant = "V"; KeyExit = "B"; KeyTake = "E";
            System.Array.Clear(PieceNames, 0, PieceNames.Length);
            System.Array.Clear(Affordable, 0, Affordable.Length);
            System.Array.Clear(Counts, 0, Counts.Length);
            System.Array.Clear(Cost, 0, Cost.Length);
        }
    }
}
