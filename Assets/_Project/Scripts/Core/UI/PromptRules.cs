namespace FragileCargo.Core.UI
{
    /// <summary>Pure visibility rules for contextual key prompts (no state, engine-free, unit-tested).</summary>
    public static class PromptRules
    {
        /// <summary>Metres from the storage (the bus) within which the Storage hint is offered.</summary>
        public const float StorageRange = 4.5f;

        /// <summary>The Storage hint shows only on foot, standing on the ground (not seated, not on the raft), next to the storage, with no panel open.</summary>
        public static bool StorageHint(ControlMode mode, bool seated, float distanceToStorage, bool panelOpen)
        {
            if (panelOpen || seated || mode != ControlMode.OnFoot) return false;
            return distanceToStorage >= 0f && distanceToStorage <= StorageRange;
        }

        /// <summary>Speed (m/s) above which a seated driver is driving, not leaving: the Stand up hint stays hidden.</summary>
        public const float StandHintMaxSpeed = 1.5f;

        /// <summary>The Stand up hint shows only for a seated driver who has (nearly) stopped, with no panel open.</summary>
        public static bool StandUpHint(bool driving, float speed, bool panelOpen)
        {
            return driving && !panelOpen && speed <= StandHintMaxSpeed;
        }

        /// <summary>Alpha of a hint card: fully in or fully out, never a half-faded resting state.</summary>
        public static float CardAlpha(float secondsSinceChange, bool shown)
        {
            if (!shown) return 0f;
            float t = secondsSinceChange / 0.25f;
            return t < 0f ? 0f : t > 1f ? 1f : t;
        }
    }
}
