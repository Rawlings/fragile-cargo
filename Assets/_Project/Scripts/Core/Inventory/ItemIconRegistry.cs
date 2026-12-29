using System.Collections.Generic;
using UnityEngine;

namespace FragileCargo.Core.Items
{
    /// <summary>
    /// Where a renderer (Game) publishes finished item icons (sprites rendered from the real 3D item models) for the UI to pick up.
    /// UI looks an id up here first and falls back to its own procedural icon when there is none. Set/Get are cheap dictionary hits.
    /// </summary>
    [global::FragileCargo.Core.AllowStatic("Cache of rendered icon sprites, cleared on subsystem registration.")]
    public static class ItemIconRegistry
    {
        private static readonly Dictionary<ItemId, Sprite> Sprites = new Dictionary<ItemId, Sprite>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Sprites.Clear();

        /// <summary>Raised-by-count: bumps whenever an icon is published so UIs can refresh.</summary>
        public static int Version { get; private set; }

        public static void Set(ItemId id, Sprite sprite) { Sprites[id] = sprite; Version++; }

        public static bool TryGet(ItemId id, out Sprite sprite) => Sprites.TryGetValue(id, out sprite) && sprite != null;
    }
}
