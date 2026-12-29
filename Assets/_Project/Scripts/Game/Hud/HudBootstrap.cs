using FragileCargo.Networking;
using FragileCargo.UI;
using UnityEngine;

namespace FragileCargo.Game
{
    /// <summary>
    /// Makes sure the HUD exists in any scene that has a network session, without the scene builder having to know about it: creates one
    /// "GameHud" object with the director and every UI widget, and adds the older widgets (integrity bar, packages, results) only if missing.
    /// </summary>
    public static class HudBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if (Object.FindFirstObjectByType<NetSession>() == null || Object.FindFirstObjectByType<HudDirector>() != null) return;
            var level = FragileCargo.Core.Level.LevelContext.Current;
            FragileCargo.Core.UI.LevelText.MapSubtitle = "Base Camp to the " + level.DeliveryName.ToLowerInvariant();
            FragileCargo.Core.UI.LevelText.GoalName = level.DeliveryName;
            var go = new GameObject("GameHud");
            // A player who launched with no flags gets the title screen; -host/-join/-server (tools, tests, dedicated servers) skip it.
            NetSession session = Object.FindFirstObjectByType<NetSession>();
            if (session.Options.Mode == LaunchMode.None) go.AddComponent<TitleScreen>();
            go.AddComponent<MenuFlow>();
            go.AddComponent<HudDirector>();
            go.AddComponent<KeyHintBar>();
            go.AddComponent<WorldPrompts>();
            go.AddComponent<ControlsOverlay>();
            go.AddComponent<PauseMenu>();
            go.AddComponent<GraphicsMenu>();
            go.AddComponent<FpsCounter>();
            go.AddComponent<HudToasts>();
            go.AddComponent<StatusHud>();
            go.AddComponent<DamageFeedback>();
            go.AddComponent<UnstickRing>();            go.AddComponent<ScreenCurtain>();
            go.AddComponent<CheckpointToasts>();
            go.AddComponent<Minimap>();
            go.AddComponent<BigMap>();
            go.AddComponent<MapMarkerFeeder>();
            go.AddComponent<GapHint>();

            go.AddComponent<OnboardingHints>();
            if (Object.FindFirstObjectByType<IntegrityBar>() == null) go.AddComponent<IntegrityBar>();
            if (Object.FindFirstObjectByType<PackageHud>() == null) go.AddComponent<PackageHud>();
            if (Object.FindFirstObjectByType<ResultsScreen>() == null) go.AddComponent<ResultsScreen>();
            if (Object.FindFirstObjectByType<RunHudBinder>() == null) go.AddComponent<RunHudBinder>();
        }
    }
}
