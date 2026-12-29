namespace FragileCargo.Core.UI
{
    /// <summary>Level-specific wording shown by shared UI. Neutral defaults; the composition root fills these from the active level's data.</summary>
    public static class LevelText
    {
        [global::UnityEngine.RuntimeInitializeOnLoadMethod(global::UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            MapSubtitle = "";
            GoalName = "Goal";
        }

        public static string MapSubtitle = "";
        public static string GoalName = "Goal";
    }
}
