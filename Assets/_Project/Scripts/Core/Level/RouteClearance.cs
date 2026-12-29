using UnityEngine;

namespace FragileCargo.Core
{
    /// <summary>
    /// One named block of numbers that every structure on the route (bridge decks and rails, suspension towers, gantry, camp gates, mine tunnel, portal)
    /// derives its clear width / clear height from, so a bigger bus never again meets posts it cannot pass.
    /// The envelope is the larger of (a) the CURRENT bus (authored art dimensions x <see cref="BusArtConfig.BusScale"/>, running boards, roof rack + roof box,
    /// beacon) and (b) a worst-case floor (<see cref="WorstWidth"/> x <see cref="WorstHeight"/> / <see cref="WorstHeightBeacon"/>), plus the trailer width.
    /// Pure maths, engine-free (tested in Tools/fast.py).
    /// </summary>
    public static class RouteClearance
    {
        // Authored (scale 1) minibus art dimensions, see GreyboxVehicleBuilder.AddBusShell and VehicleMountVisuals (RackRail, roof box, beacon anchor).
        public const float ArtHalfWidthWithBoards = 1.40f, ArtRoofTop = 2.84f, ArtRoofBoxTop = 4.05f, ArtBeaconTop = 3.30f;
        /// <summary>Worst-case bus envelope floor (owner brief): width 2.6 m, height 3.4 m with roof box, 3.9 m with the beacon.</summary>
        public const float WorstWidth = 2.6f, WorstHeight = 3.4f, WorstHeightBeacon = 3.9f;
        /// <summary>Trailer deck width (2.2 x TrailerScale 1.4).</summary>
        public const float TrailerWidth = 3.1f;
        /// <summary>Clear space each side of the envelope (rail to rail / post to post) and over the roof.</summary>
        public const float SideMargin = 1.2f, OverheadMargin = 0.6f;
        /// <summary>Hand rails and bridge posts: tall enough to read against the bus.</summary>
        public const float RailHeight = 2.0f;
        /// <summary>Rail / post thickness used by the bridge colliders.</summary>
        public const float RailThickness = 0.2f;
        /// <summary>Extra deck width so leaning hand-rail posts (lean +-0.09 m, radius ~0.1 m) still leave the full clear width.</summary>
        public const float PostLeanAllowance = 0.4f;

        private static float Scale => BusArtConfig.Active.BusScale;

        public static float EnvelopeWidth => EnvelopeWidthAt(Scale);
        public static float EnvelopeHeight => EnvelopeHeightAt(Scale);
        public static float MinClearWidth => EnvelopeWidth + 2f * SideMargin;
        public static float MinClearHeight => EnvelopeHeight + OverheadMargin;
        /// <summary>Deck width so the rail-to-rail gap (deck minus both rails) is at least <see cref="MinClearWidth"/>; rounded up to 0.5 m.</summary>
        public static float DeckWidth => DeckWidthAt(Scale);
        public static float DeckWidthAt(float busScale) => Mathf.Ceil((MinClearWidthAt(busScale) + RailThickness * 2f + PostLeanAllowance) * 2f) * 0.5f;

        public static float EnvelopeWidthAt(float busScale) => Mathf.Max(Mathf.Max(WorstWidth, 2f * ArtHalfWidthWithBoards * busScale), TrailerWidth);
        public static float EnvelopeHeightAt(float busScale) => Mathf.Max(WorstHeightBeacon, Mathf.Max(ArtRoofBoxTop, ArtBeaconTop) * busScale);
        public static float MinClearWidthAt(float busScale) => EnvelopeWidthAt(busScale) + 2f * SideMargin;
        public static float MinClearHeightAt(float busScale) => EnvelopeHeightAt(busScale) + OverheadMargin;
        public static bool WidthOk(float clearWidth) => clearWidth + 0.001f >= MinClearWidth;
        public static bool HeightOk(float clearHeight) => clearHeight + 0.001f >= MinClearHeight;
    }
}
