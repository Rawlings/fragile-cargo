namespace FragileCargo.Core.Level
{
    /// <summary>
    /// Shared numbers of the Plank Flinger gate (site frame: s along the route, lateral to the right of the road centre). The builder and the pure tests read the same constants so the flung rider
    /// really lands on the wall-top plate: before 2026-12-18 the board stood 17 m from the plate, past the flinger's 13 m/s maximum reach.
    /// </summary>
    public static class SlapGateGeometry
    {
        public const float FlingerLat = 12.5f;
        /// <summary>Board centre; the cradle (rider) end is <see cref="CradleOffset"/> further along the route, the stomp end that far behind.</summary>
        public const float FlingerBoardS = -14.5f, CradleOffset = 3f;
        public const float CradleS = FlingerBoardS + CradleOffset;
        /// <summary>Wall-top plate: centre s and half size (the plate is a square).</summary>
        public const float PlateS = -2.7f, PlateHalf = 2.2f;
        /// <summary>Height of the wall top above the flinger's ground, and of a flung rider's pelvis above its feet.</summary>
        public const float WallTop = 4.2f, PelvisHeight = 1.0f;
    }
}
