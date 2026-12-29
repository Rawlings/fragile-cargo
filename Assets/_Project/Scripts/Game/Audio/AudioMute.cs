using UnityEngine;

namespace FragileCargo.Game
{
    /// <summary>
    /// Global mute for all game audio (engine loop + effects). Muted by default while the level is being built; press M in play to toggle.
    /// Works by silencing the AudioListener, so it needs no scene changes.
    /// </summary>
    public static class AudioMute
    {
        [global::UnityEngine.RuntimeInitializeOnLoadMethod(global::UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Muted = !HasSoundOverride();
        }

        /// <summary>The game ships MUTED. Only an explicit -sound launch flag, or F10 in play, turns audio on.</summary>
        private static bool HasSoundOverride() => System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-sound") >= 0;

        public static bool Muted { get; private set; } = true;
        private static GameObject _poller;
        private static int _lastPoll = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void ApplyAtStart() => Apply();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void InstallPoller()
        {
            // HideAndDontSave survives leaving Play Mode, so with domain reload disabled a second session must reuse the first poller (kept in _poller, deliberately not reset).
            if (_poller == null)
            {
                _poller = new GameObject("AudioMute") { hideFlags = HideFlags.HideAndDontSave };
                Object.DontDestroyOnLoad(_poller);
                _poller.AddComponent<Poller>();
            }

            Apply();
        }

        private sealed class Poller : MonoBehaviour
        {
            private void Update()
            {
                PollToggle();
                Enforce();
            }

            private void LateUpdate() => Enforce();

            // Belt and braces: silence the listener AND pause it, every frame, so nothing (new sources, other code) can leak sound while muted.
            private static void Enforce()
            {
                if (!Muted) { if (AudioListener.pause) AudioListener.pause = false; return; }
                if (AudioListener.volume != 0f) AudioListener.volume = 0f;
                if (!AudioListener.pause) AudioListener.pause = true;
            }
        }

        static AudioMute() { FragileCargo.Core.Audio.AudioVolumes.Changed += Apply; }

        public static void Apply()
        {
            AudioListener.volume = Muted ? 0f : FragileCargo.Core.Audio.AudioConfig.Active.Master * FragileCargo.Core.Audio.AudioVolumes.Master;
            AudioListener.pause = Muted;
        }

        /// <summary>Call once per frame from any always-present audio component: M toggles.</summary>
        public static void PollToggle()
        {
            if (_lastPoll == Time.frameCount) return; // the poller AND EngineAudio both call this: once per frame, or one F10 press toggles twice (= no mute)
            _lastPoll = Time.frameCount;
            // Raw key, not GameInput.Pressed: that returns false while paused or a UI is open, which is when people reach for mute.
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null && kb.f10Key.wasPressedThisFrame)
            {
                Muted = !Muted;
                Apply();
            }
        }
    }
}
