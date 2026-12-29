using UnityEngine;

namespace FragileCargo.Networking
{
    /// <summary>Harness view of the packages and the trailer deck by package index, FishNet-free so the Game layer can call it (host only).</summary>
    public static class PackageProbe
    {
        private static NetworkedPackage Get(int index)
        {
            for (int i = 0; i < NetworkedPackage.All.Count; i++)
                if (NetworkedPackage.All[i] != null && NetworkedPackage.All[i].Index == index) return NetworkedPackage.All[i];
            return null;
        }

        public static bool Ready => NetworkedPackage.All.Count > 0 && NetworkedTrailer.All.Count > 0;

        public static Vector3 Position(int index) { NetworkedPackage p = Get(index); return p != null ? p.transform.position : Vector3.zero; }

        public static bool Carried(int index) { NetworkedPackage p = Get(index); return p != null && p.IsCarried; }

        public static bool OnDeck(int index) => PickupManager.Instance != null && PickupManager.Instance.IsOnDeck(index);

        /// <summary>Index of the camp's loose package nearest to <paramref name="from"/> (never the starter); -1 when none.</summary>
        public static int Nearest(int camp, Vector3 from)
        {
            int best = -1;
            float bestSq = float.MaxValue;
            for (int i = 0; i < NetworkedPackage.All.Count; i++)
            {
                NetworkedPackage p = NetworkedPackage.All[i];
                if (p == null || p.Camp != camp || p.Index == FragileCargo.Core.Level.PilePlacement.StarterPackage || p.IsCarried || OnDeck(p.Index)) continue;
                float sq = (p.transform.position - from).sqrMagnitude;
                if (sq < bestSq) { bestSq = sq; best = p.Index; }
            }

            return best;
        }

        public static Vector3 DeckPosition() => NetworkedTrailer.All[0].LoadDeck.position;
    }
}
