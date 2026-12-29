using UnityEngine;

namespace FragileCargo.Networking
{
    /// <summary>The one rule for cheat/debug paths (debug RPCs, checkpoint warps, devIgnoreRange): editor or Development player only, never a release build.</summary>
    public static class DebugGate
    {
        public static bool Allowed(bool isEditor, bool isDebugBuild) => isEditor || isDebugBuild;

        public static bool Open => Allowed(Application.isEditor, Debug.isDebugBuild);
    }
}
