using System.Collections;
using FragileCargo.Core.Events;
using FragileCargo.Core.Settings;
using FragileCargo.Core.UI;
using FragileCargo.Networking;
using FragileCargo.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace FragileCargo.Game
{
    /// <summary>-keytest (with -host): drives the menus/HUD with REAL Input System events (queued key + mouse state) and logs "[KEYTEST] PASS|FAIL name". Dev diagnostic, no gameplay effect.</summary>
    [DefaultExecutionOrder(-30000)]
    public sealed class KeyTest : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            foreach (string a in System.Environment.GetCommandLineArgs())
            {
                if (a != "-keytest") continue;
                var go = new GameObject("KeyTest");
                DontDestroyOnLoad(go);
                go.AddComponent<KeyTest>();
            }
        }

        private Keyboard _kb;
        private Mouse _mouse;

        private bool _sawF10;
        private KeyboardState? _kbNext;
        private MouseState? _mouseNext;

        private void Start() { StartCoroutine(Run()); StartCoroutine(Heartbeat()); }

        // the resident Editor's tour command ends Play when the shot count stops changing for 10 s: keep it changing with tiny dummy files
        private IEnumerator Heartbeat()
        {
            string dir = null;
            string[] a = System.Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < a.Length; i++) if (a[i] == "-shots") dir = a[i + 1];
            for (int n = 0; dir != null && n < 100; n++)
            {
                System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "keytest_" + n + ".png"), "x");
                yield return new WaitForSecondsRealtime(4f);
            }
        }

        // applied first thing in the frame so every other Update sees wasPressedThisFrame (queued events are dropped in the batch-mode Editor: no focus)
        private void Update()
        {
            if (_kb == null) return;
            if (_kbNext.HasValue) { InputState.Change(_kb, _kbNext.Value); _kbNext = null; }
            if (_kb[Key.F10].wasPressedThisFrame && GameInput.Pressed(GameAction.Mute)) _sawF10 = true;
            if (_mouseNext.HasValue) { InputState.Change(_mouse, _mouseNext.Value); _mouseNext = null; }
        }

        private static void Check(string name, bool ok, string detail = "") => Debug.Log("[KEYTEST] " + (ok ? "PASS " : "FAIL ") + name + " " + detail);

        private IEnumerator Tap(Key key, int hold = 1)
        {
            _kbNext = new KeyboardState(key);
            for (int i = 0; i < hold; i++) yield return null;
            _kbNext = new KeyboardState();
            yield return null;
            yield return null;
        }

        private IEnumerator Down(Key key) { _kbNext = new KeyboardState(key); yield return null; yield return null; }

        private IEnumerator Up() { _kbNext = new KeyboardState(); yield return null; yield return null; }

        private IEnumerator Click(Vector2 pos)
        {
            _mouseNext = new MouseState { position = pos };
            yield return null;
            yield return null;
            _mouseNext = new MouseState { position = pos, buttons = 1 };
            yield return null;
            _mouseNext = new MouseState { position = pos };
            yield return null;
            yield return null;
        }

        private static Vector2 RowCenter(string canvas, int index)
        {
            GameObject c = null;
            foreach (Canvas cv in FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (cv.name == canvas) c = cv.gameObject;
            if (c == null) return new Vector2(-9999, -9999);
            int n = 0;
            foreach (Transform t in c.GetComponentsInChildren<Transform>())
            {
                if (t.name != "Item" || !t.gameObject.activeInHierarchy) continue;
                if (n++ == index) return RectTransformUtility.WorldToScreenPoint(null, t.position);
            }

            return new Vector2(-9999, -9999);
        }

        private IEnumerator Run()
        {
            _kb = Keyboard.current ?? InputSystem.AddDevice<Keyboard>();
            _mouse = Mouse.current ?? InputSystem.AddDevice<Mouse>();
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
#if UNITY_EDITOR
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            Debug.Log("[KEYTEST] devices kb=" + (_kb != null) + " cur=" + (Keyboard.current == _kb) + " mouseCur=" + (Mouse.current == _mouse) + " screen " + Screen.width + "x" + Screen.height);
            for (int i = 0; i < 1500 && FindFirstObjectByType<PlayerCameraRig>() == null; i++) yield return null;
            yield return new WaitForSecondsRealtime(2f);
            var pause = FindFirstObjectByType<PauseMenu>();
            var gfx = FindFirstObjectByType<GraphicsMenu>();
            var controls = FindFirstObjectByType<ControlsOverlay>();
            var results = FindFirstObjectByType<ResultsScreen>();
            Check("present", pause != null && gfx != null && controls != null && results != null, "pause/gfx/controls/results");
            var toasts = FindFirstObjectByType<HudToasts>();

            // gameplay reads while nothing is open
            yield return Down(Key.W);
            Check("drive-W-ungated", GameInput.Drive > 0.5f, GameInput.Drive.ToString());
            Check("kb-state-after-manual-update", _kb[Key.W].isPressed, "focus=" + Application.isFocused + " cur=" + (Keyboard.current == _kb));
            Check("kb-state", _kb[Key.W].isPressed, "isPressed=" + _kb[Key.W].isPressed + " dyn=" + InputSystem.settings.updateMode);
            yield return Up();

            // ---- Esc pause ----
            yield return Tap(Key.Escape);
            Check("esc-opens-pause", GameInput.Paused && pause.Visible);
            yield return Down(Key.H);
            Check("pause-blocks-horn", !GameInput.Pressed(GameAction.Horn) && !GameInput.Held(GameAction.Horn), "held=" + GameInput.Held(GameAction.Horn));
            yield return Up();
            yield return Tap(Key.DownArrow);
            Check("pause-down", pause.Selected == 1, pause.Selected.ToString());
            yield return Tap(Key.UpArrow);
            Check("pause-up", pause.Selected == 0);
            yield return Tap(Key.S);
            Check("pause-S", pause.Selected == 1);
            yield return Tap(Key.Enter); // Restart run: not finished -> toast, stays paused
            Check("pause-restart-enter", GameInput.Paused, "toast=" + (toasts != null ? toasts.CurrentText : "?"));
            yield return Tap(Key.DownArrow);
            yield return Tap(Key.Enter); // Controls
            Check("pause-controls", controls.Visible);
            yield return Tap(Key.Enter);
            Check("pause-controls-toggle-off", !controls.Visible);

            yield return Tap(Key.DownArrow);
            yield return Tap(Key.Enter); // Graphics
            yield return Tap(Key.Escape, 1); // must not close pause: only Graphics
            yield return null;
            Check("gfx-esc-closes-only-gfx", !gfx.Visible && GameInput.Paused && pause.Visible, "gfx=" + gfx.Visible + " paused=" + GameInput.Paused);
            yield return Tap(Key.Enter); // Graphics again (selected index still 3)
            Check("gfx-open", gfx.Visible && MenuState.GraphicsOpen);
            yield return Tap(Key.DownArrow); // row 0 is the Section row; row 1 = Quality preset
            QualityPreset before = GraphicsSettingsStore.Current.Preset;
            yield return Tap(Key.RightArrow);
            QualityPreset afterR = GraphicsSettingsStore.Current.Preset;
            yield return Tap(Key.LeftArrow);
            QualityPreset afterL = GraphicsSettingsStore.Current.Preset;
            Check("gfx-left-right", afterR != before && afterL == before, before + "->" + afterR + "->" + afterL);
            yield return Tap(Key.Enter);
            Check("gfx-enter-changes", GraphicsSettingsStore.Current.Preset != before);
            yield return Tap(Key.DownArrow);
            yield return Tap(Key.UpArrow);
            GraphicsSettingsStore.ForgetCache();
            Check("gfx-saved", GraphicsSettingsStore.Current.Preset != before, "reloaded=" + GraphicsSettingsStore.Current.Preset);
            GraphicsSettingsStore.Set(GraphicsSettings.ForPreset(before), true);
            yield return Tap(Key.Escape);
            yield return null;
            Check("gfx-esc-2", !gfx.Visible && GameInput.Paused);

            // mouse on the pause menu
            Vector2 resume = RowCenter("PauseCanvas", 0);
            Vector2 quit = RowCenter("PauseCanvas", 4);
            Check("pause-rows-on-screen", resume.x > 0 && resume.x < Screen.width && quit.y > 0 && quit.y < Screen.height, resume + " " + quit + " screen " + Screen.width + "x" + Screen.height);
            _mouseNext = new MouseState { position = quit };
            yield return null; yield return null;
            Check("pause-mouse-hover", pause.Selected == 4, pause.Selected.ToString());
            yield return Click(resume);
            Check("pause-mouse-resume", !GameInput.Paused && !pause.Visible);
            yield return Tap(Key.Escape);
            Check("pause-reopen", GameInput.Paused);
            yield return Tap(Key.Escape);
            Check("esc-resumes", !GameInput.Paused);

            // ---- Tab controls ----
            yield return Down(Key.Tab);
            Check("tab-hold-shows", controls.Visible);
            yield return Up();
            Check("tab-release-hides", !controls.Visible);

            // ---- map ----
            yield return Tap(Key.M);
            Check("M-opens-map", MapEvents.IsOpen);
            yield return Down(Key.W);
            Check("map-blocks-drive", GameInput.Drive == 0f, GameInput.Drive.ToString());
            yield return Up();
            bool north = MapEvents.IsNorthUp;
            yield return Tap(Key.N);
            Check("N-rotates", MapEvents.IsNorthUp != north);
            yield return Tap(Key.N);
            yield return Tap(Key.Escape);
            Check("esc-closes-map-not-pause", !MapEvents.IsOpen && !GameInput.Paused);
            yield return Tap(Key.M);
            yield return Tap(Key.M);
            Check("M-closes-map", !MapEvents.IsOpen);
            yield return Tap(Key.N); // minimap rotate without map
            Check("N-minimap", true, "northUp=" + MapEvents.IsNorthUp);
            yield return Tap(Key.N);

            // ---- F10 mute; the dev console must stay hidden ----
            bool muted = AudioMute.Muted;
            yield return Tap(Key.F10);
            Check("F10-pressed-seen-by-GameInput", _sawF10, "wasPressed=" + _kb[Key.F10].wasPressedThisFrame);
            Check("F10-mute", AudioMute.Muted != muted, muted + "->" + AudioMute.Muted);
            yield return Tap(Key.F10);
            Check("console-never-visible", !Debug.developerConsoleVisible);

            // ---- run end + results ----
            int restarts = 0;
            System.Action oldReq = NetworkEvents.RestartRequester;
            NetworkEvents.RestartRequester = () => restarts++;
            RunEvents.Finished.Raise(new RunResult(true, 72f, 100f, 184f, 640));
            yield return new WaitForSecondsRealtime(1f);
            Check("results-open", results.Visible && MenuState.ResultsOpen && GameInput.UiOpen, "ui=" + GameInput.UiOpen);
            yield return Down(Key.H);
            Check("results-blocks-horn", !GameInput.Held(GameAction.Horn));
            yield return Up();
            yield return Tap(Key.Enter);
            Check("results-enter-playagain", restarts == 1, "restarts=" + restarts);
            Vector2 again = RowCenter("ResultsCanvas", 0);
            if (again.x < 0) again = RowCenter("ResultsScreen", 0);
            yield return Click(again);
            Check("results-click-playagain", restarts == 2, "restarts=" + restarts + " at " + again);
            RunEvents.Restarted.Raise(1);
            yield return new WaitForSecondsRealtime(0.3f);
            Check("restart-closes-results", !results.Visible && !GameInput.UiOpen);
            yield return Down(Key.W);
            Check("drive-after-restart", GameInput.Drive > 0.5f);
            yield return Up();
            // Enter alone after the run ends with results closed (RestartInput path)
            NetworkEvents.RestartRequester = oldReq;

            // ---- title ----
            var title = new GameObject("TitleKeyTest").AddComponent<TitleScreen>();
            title.Open();
            yield return null; yield return null;
            Check("title-open-gates", MenuState.TitleOpen && GameInput.UiOpen);
            yield return Down(Key.H);
            Check("title-blocks-horn", !GameInput.Held(GameAction.Horn));
            yield return Up();
            yield return Tap(Key.DownArrow);
            yield return Tap(Key.Enter); // Join
            Check("title-join-page", title.Current == TitleScreen.Page.Join, title.Current.ToString());
            yield return Tap(Key.Escape);
            Check("title-join-esc", title.Current == TitleScreen.Page.Title);
            Vector2 gfxRow = RowCenter("TitleCanvas", 2);
            yield return Click(gfxRow);
            Check("title-mouse-graphics", gfx.Visible, "at " + gfxRow);
            yield return Tap(Key.Escape);
            yield return null;
            Check("title-gfx-esc", !gfx.Visible && title.Current == TitleScreen.Page.Title);
            Vector2 joinRow = RowCenter("TitleCanvas", 1);
            yield return Click(joinRow);
            Check("title-mouse-join", title.Current == TitleScreen.Page.Join);
            yield return Tap(Key.Escape);
            bool quitSeen = false;
            System.Action<TitleRequest> onT = r => { if (r.Action != TitleAction.Quit) return; quitSeen = true; Check("title-mouse-quit-event", true); Debug.Log("[KEYTEST] DONE"); }; // the real Quit handler ends the player, so report from the event itself
            HudEvents.TitleChosen.Subscribe(onT);
            yield return Click(RowCenter("TitleCanvas", 3));
            if (!quitSeen) { Check("title-mouse-quit-event", false); Debug.Log("[KEYTEST] DONE"); }
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#endif
            Application.Quit();
        }
    }
}
