namespace FragileCargo.Networking
{
    /// <summary>
    /// Test-only switches for the package gameplay, read once from the environment variable <c>FC_PACKAGE_TEST</c> (comma list) or the command line.
    /// Real gameplay never needs them. <c>autoload</c> / <c>-autoload</c>: the host puts a camp's packages on the trailer when a car idles at the camp
    /// (lets the scripted bot drive complete the level). <c>autocarry</c> / <c>-autocarry</c>: an on-foot player that is not the scripted driver teleports to
    /// a pile, picks a package up with the real interact path, teleports to the trailer and loads it (proves pick up / carry / load).
    /// </summary>
    [global::FragileCargo.Core.AllowStatic("Command-line/env test switches read once; constant for the process.")]
    public static class NetworkedPackageTestHooks
    {
        public static readonly bool AutoLoad;
        public static readonly bool AutoCarry;
        /// <summary><c>-looptest</c>: after the first real pick up + load, the host loads the rest, warps the rig to the goal and the run ends (stills of the whole loop in under a minute). Implies autocarry.</summary>
        public static readonly bool LoopTest;
        /// <summary><c>-recovertest</c>: the host loads packages, warps the rig and logs the deck count before/after.</summary>
        public static readonly bool RecoverTest;
        /// <summary><c>-pkgshots</c>: the host loads 6 packages onto the deck 8 s after the start (no warp), for the empty-then-loaded trailer stills.</summary>
        public static readonly bool PkgShots;
        /// <summary>Set by the loop test once the scripted carrying is over.</summary>
        public static bool LoopHandOver;

        static NetworkedPackageTestHooks()
        {
            string env = (System.Environment.GetEnvironmentVariable("FC_PACKAGE_TEST") ?? string.Empty).ToLowerInvariant();
            string[] args = System.Environment.GetCommandLineArgs();
            AutoLoad = env.Contains("autoload") || System.Array.Exists(args, a => a.ToLowerInvariant() == "-autoload");
            LoopTest = env.Contains("looptest") || System.Array.Exists(args, a => a.ToLowerInvariant() == "-looptest");
            RecoverTest = env.Contains("recovertest") || System.Array.Exists(args, a => a.ToLowerInvariant() == "-recovertest");
            PkgShots = System.Array.Exists(args, a => a.ToLowerInvariant() == "-pkgshots");
            AutoCarry = LoopTest || env.Contains("autocarry") || System.Array.Exists(args, a => a.ToLowerInvariant() == "-autocarry");
        }
    }
}
