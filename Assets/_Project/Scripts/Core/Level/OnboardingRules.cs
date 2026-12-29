namespace FragileCargo.Core.Level
{
    /// <summary>Engine-free decisions behind the first-minute hints (Game.OnboardingHints).</summary>
    public static class OnboardingRules
    {
        /// <summary>The 'put the package beside you on the trailer' step ends once the player sits in the bus, any package is on the trailer,
        /// the step ran past <paramref name="timeout"/> seconds, or the rig is more than <paramref name="radius"/> m from its spawn (events are not replayed to late subscribers).</summary>
        public static bool StarterStepOver(bool seated, bool packageLoaded, float secondsSinceSpawn, float timeout, float distanceFromSpawn, float radius)
            => seated || packageLoaded || secondsSinceSpawn > timeout || distanceFromSpawn > radius;
    }
}
