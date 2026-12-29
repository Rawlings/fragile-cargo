namespace FragileCargo.Core
{
    /// <summary>
    /// Version stamp shown on the title screen. <c>Tools/make_playtest.py</c> rewrites the two stamp lines (git short hash + date) just before a player
    /// build and restores the "dev" defaults afterwards, so the committed file never carries a stale hash.
    /// </summary>
    public static class BuildInfo
    {
        // STAMP-BEGIN
        public const string Hash = "dev";
        public const string Date = "";
        // STAMP-END

        /// <summary>Opt-in (launch option -steam): show "via Steam" menu wording and create a Steam lobby on host. UNVERIFIED without a Steam client; default off.</summary>
        public static bool SteamMenu;

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { SteamMenu = false; }

        public static string Label => Date.Length == 0 ? Hash : Hash + " " + Date;
    }
}
