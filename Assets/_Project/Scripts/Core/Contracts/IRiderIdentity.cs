namespace FragileCargo.Core
{
    /// <summary>Implemented by a player object that wears a rider look; lets art (which cannot see networking types) pick a per-player outfit.</summary>
    public interface IRiderIdentity
    {
        /// <summary>Stable per-player index (the rider seat); art maps it to a clothing colour.</summary>
        int RiderIndex { get; }
    }
}
