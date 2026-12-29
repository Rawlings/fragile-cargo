using UnityEngine;

namespace FragileCargo.Core
{
    /// <summary>
    /// Two physics layers (unnamed slots) for the one rule "the invisible crate cage holds cargo, never a walking player": the cage colliders sit on <see cref="Cage"/>, the
    /// player's CharacterController on <see cref="Player"/>, and the pair is switched off in the layer matrix. Everything else still collides with the cage (crate, packages, props).
    /// </summary>
    public static class RigLayers
    {
        public const int Cage = 30, Player = 31;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        public static void Ensure()
        {
#if UNITY_EDITOR
            // In edit mode (scene/player builders) this would be persisted into ProjectSettings/DynamicsManager.asset and show as a silent physics change in every commit; Play mode and players apply it at runtime.
            if (!Application.isPlaying) return;
#endif
            Physics.IgnoreLayerCollision(Cage, Player, true);
        }
    }
}
