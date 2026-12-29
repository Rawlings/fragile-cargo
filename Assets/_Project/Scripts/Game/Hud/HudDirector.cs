using FragileCargo.Core.Build;
using FragileCargo.Core.Events;
using FragileCargo.Core.UI;
using FragileCargo.Networking;
using UnityEngine;

namespace FragileCargo.Game
{
    /// <summary>
    /// Composition-root glue between GameInput and the UI: turns key presses into HUD events (Esc pause, Tab controls, menu navigation),
    /// carries out the pause menu's choices, offers the base context hints for the current control mode and announces mode changes.
    /// UI never reads keys; other modules offer their own rows through <see cref="ContextHints"/> / <see cref="InteractionPrompts"/>.
    /// Launch options for scripted screenshots: <c>-showcontrols [fromSeconds]</c> and <c>-showpause [fromSeconds]</c> hold that overlay open for 8 s.
    /// </summary>
    public sealed class HudDirector : MonoBehaviour
    {
        private const float ShowSeconds = 8f;

        private ControlMode _mode = ControlMode.Driving;
        private bool _drove;
        private bool _hasMode, _paused, _controlsShown, _finished;
        private float _showControlsAt = -1f, _showPauseAt = -1f, _gfxMenuAt = -1f;
        private bool _gfxMenuShown;
        private float _startedAt, _modeSince;
        private const float HintSeconds = 60f;

        // cached so the hint bar's reference comparison sees "unchanged" every frame
        private string _kInteract, _kDrive, _kHandbrake, _kCamera, _kControls, _kRestart, _kSprint, _kJump, _kMap, _kUnstick;
        private static readonly string VDrive = "Drive", VHandbrake = "Handbrake", VCamera = "Camera", VControls = "Controls", VMove = "Move", VSprint = "Sprint", VJump = "Jump", VAgain = "Play again", VMap = "Map", VUnstick = "Unstick (hold)";

        public ControlMode Mode => _mode;

        private void Awake()
        {
            CacheLabels();
            FillSheet();
            string[] args = System.Environment.GetCommandLineArgs();
            _startedAt = Time.realtimeSinceStartup;
            // GameInput's gates are statics that survive the title -> level scene load: a stale flag (an Esc during the load, the host handoff) froze walking, driving and the camera. A fresh level starts ungated.
            if (Time.timeScale == 0f) Time.timeScale = 1f;
            GameInput.SetPaused(false);
            GameInput.UiOpen = false;
            MapEvents.SetOpen(false);
            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i].ToLowerInvariant();
                if (a == "-showcontrols") _showControlsAt = ReadSeconds(args, i, 14f);
                else if (a == "-showpause") _showPauseAt = ReadSeconds(args, i, 26f);
                else if (a == "-gfxmenu") _gfxMenuAt = ReadSeconds(args, i, 8f);
            }
        }

        private static float ReadSeconds(string[] args, int i, float fallback) =>
            i + 1 < args.Length && float.TryParse(args[i + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v) ? v : fallback;

        private void OnEnable()
        {
            HudEvents.Mode.Subscribe(OnMode);
            HudEvents.PauseChosen.Subscribe(OnChoice);
            RunEvents.Finished.Subscribe(OnFinished);
            RunEvents.Restarted.Subscribe(OnRestarted);
        }

        private void OnDisable()
        {
            HudEvents.Mode.Unsubscribe(OnMode);
            HudEvents.PauseChosen.Unsubscribe(OnChoice);
            RunEvents.Finished.Unsubscribe(OnFinished);
            RunEvents.Restarted.Unsubscribe(OnRestarted);
        }

        private void CacheLabels()
        {
            _kInteract = GameInput.Label(GameAction.Interact);
            _kDrive = GameInput.MoveKeys;
            _kHandbrake = GameInput.Label(GameAction.Handbrake);
            _kCamera = GameInput.Label(GameAction.CycleCamera);
            _kControls = GameInput.Label(GameAction.ShowControls);
            _kRestart = GameInput.Label(GameAction.Restart);
            _kSprint = GameInput.Label(GameAction.Sprint);
            _kJump = GameInput.Label(GameAction.Jump);
            _kUnstick = GameInput.Label(GameAction.ResetVehicle);
            _kMap = GameInput.Label(GameAction.Map);
            FragileCargo.UI.ResultsScreen.RestartKey = _kRestart;
        }

        /// <summary>The Tab / pause "Controls" list, built from the live bindings so a rebind shows up here too.</summary>
        private void FillSheet()
        {
            var rows = new System.Collections.Generic.List<ControlsSheet.Entry>
            {
                new ControlsSheet.Entry { Section = "Driving", Keys = GameInput.MoveKeys, Action = "Throttle, brake, steer" },
                new ControlsSheet.Entry { Section = "Driving", Keys = GameInput.Label(GameAction.Handbrake), Action = "Handbrake" },
                new ControlsSheet.Entry { Section = "Driving", Keys = GameInput.Label(GameAction.Interact), Action = "Get out of the car" },
                new ControlsSheet.Entry { Section = "Driving", Keys = GameInput.Label(GameAction.ResetVehicle) + " (tap)", Action = "Right the car where it stands" },
                new ControlsSheet.Entry { Section = "Driving", Keys = GameInput.Label(GameAction.ResetVehicle) + " (hold)", Action = "Unstick: back to last checkpoint" },
                new ControlsSheet.Entry { Section = "On foot", Keys = GameInput.MoveKeys, Action = "Move" },
                new ControlsSheet.Entry { Section = "On foot", Keys = GameInput.Label(GameAction.Sprint), Action = "Sprint" },
                new ControlsSheet.Entry { Section = "On foot", Keys = GameInput.Label(GameAction.Jump), Action = "Jump" },
                new ControlsSheet.Entry { Section = "On foot", Keys = GameInput.Label(GameAction.Interact), Action = "Enter car, pick up" },
                new ControlsSheet.Entry { Section = "On foot", Keys = GameInput.Label(GameAction.ResetVehicle) + " (hold)", Action = "Unstick: teleport into the car" },
                new ControlsSheet.Entry { Section = "On foot", Keys = GameInput.Label(GameAction.BuildToggle), Action = "Build: bridges, ramps (planks and logs from the stash)" },
                new ControlsSheet.Entry { Section = "Everywhere", Keys = GameInput.Label(GameAction.CycleCamera), Action = "Cycle camera" },
                new ControlsSheet.Entry { Section = "Everywhere", Keys = GameInput.Label(GameAction.ShowControls), Action = "Hold: this list" },
                new ControlsSheet.Entry { Section = "Everywhere", Keys = GameInput.Label(GameAction.Map), Action = "Large map (Esc closes)" },
                new ControlsSheet.Entry { Section = "Everywhere", Keys = GameInput.Label(GameAction.MapRotate), Action = "Minimap: rotate / north up" },
                new ControlsSheet.Entry { Section = "Everywhere", Keys = GameInput.Label(GameAction.Pause), Action = "Pause menu" },
                new ControlsSheet.Entry { Section = "Everywhere", Keys = GameInput.Label(GameAction.Mute), Action = "Mute sound" },
                new ControlsSheet.Entry { Section = "Everywhere", Keys = GameInput.Label(GameAction.Restart), Action = "Play again (run over)" },
            };
            if (GameInput.DevToolsEnabled)
                rows.Add(new ControlsSheet.Entry { Section = "Everywhere", Keys = GameInput.Label(GameAction.ToggleBot), Action = "Autopilot (dev build)" });
            ControlsSheet.Entries = rows.ToArray();
        }

        private void OnMode(ControlMode mode)
        {
            bool first = !_hasMode;
            if (_hasMode && mode == _mode) return;
            _hasMode = true;
            _mode = mode;
            _modeSince = Time.realtimeSinceStartup;
            string text;
            switch (mode)
            {
                case ControlMode.Driving: text = null; _drove = true; break;
                case ControlMode.Rider: text = null; break;
                default: text = !_drove ? "Walk to the bus and press  " + _kInteract + "  to get in" : null; break;
            }

            // The very first thing a player reads is the one goal (then the controls for whatever they are doing).
            if (first) { _goalUntil = Time.realtimeSinceStartup + 5f; _afterGoal = text; HudEvents.Toast.Raise(new HudToast(GoalText, ToastTone.Info)); }
            else if (text != null && Time.realtimeSinceStartup >= _goalUntil) HudEvents.Toast.Raise(new HudToast(text, ToastTone.Info));
        }

        private void OnFinished(RunResult result) => _finished = true;

        private float _goalUntil;
        private string _afterGoal; // the controls line for the mode the player started in, shown once the goal line has faded
        private static string GoalText => FragileCargo.Core.Level.LevelContext.Current.GoalText;

        private void OnRestarted(int run)
        {
            _finished = false;
            _goalUntil = Time.realtimeSinceStartup + 5f;
            HudEvents.Toast.Raise(new HudToast(GoalText, ToastTone.Info));
        }

        private void OnChoice(PauseChoice choice)
        {
            switch (choice)
            {
                case PauseChoice.Graphics: break; // GraphicsMenu opens itself
                case PauseChoice.Resume: SetPaused(false); break;
                case PauseChoice.Restart:
                    if (_finished && NetworkEvents.RestartRequester != null)
                    {
                        NetworkEvents.RestartRequester();
                        SetPaused(false);
                    }
                    else HudEvents.Toast.Raise(new HudToast("The host restarts a run once it has ended", ToastTone.Warn));
                    break;
                case PauseChoice.Save:
                case PauseChoice.Load:
                {
                    CampaignSession campaign = CampaignSession.Instance;
                    string message = "No session";
                    bool ok = campaign != null && (choice == PauseChoice.Save ? campaign.SaveGame(out message) : campaign.LoadGame(out message));
                    HudEvents.Toast.Raise(new HudToast(message, ok ? ToastTone.Info : ToastTone.Warn));
                    if (ok && choice == PauseChoice.Load) SetPaused(false);
                    break;
                }
                case PauseChoice.Quit:
#if UNITY_EDITOR
                    UnityEditor.EditorApplication.isPlaying = false;
#else
                    Application.Quit();
#endif
                    break;
            }
        }

        private Vector2 _lastPointer;

        private void SetPaused(bool paused)
        {
            if (_paused == paused) return;
            _paused = paused;
            HudEvents.Paused.Raise(paused);
        }

        private float _nextGateLog;

        private void Update()
        {
            float since = Time.realtimeSinceStartup - _startedAt;
            if (!_paused && since > 6f && Time.realtimeSinceStartup >= _nextGateLog && (GameInput.Paused || GameInput.UiOpen || MapEvents.IsOpen || Time.timeScale == 0f))
            {
                _nextGateLog = Time.realtimeSinceStartup + 5f; // diagnosis: input is gated although no menu of ours is open
                Debug.Log("[INPUT] gated while the HUD is not paused: paused=" + GameInput.Paused + " ui=" + GameInput.UiOpen + " map=" + MapEvents.IsOpen + " timeScale=" + Time.timeScale);
            }
            if (_afterGoal != null && Time.realtimeSinceStartup >= _goalUntil)
            {
                // the first controls line was held back behind the goal; show it only if the player is still in that mode and has not driven yet
                if (!_drove && _afterGoal != null) HudEvents.Toast.Raise(new HudToast(_afterGoal, ToastTone.Info));
                _afterGoal = null;
            }

            // scripted screenshots
            if (_showControlsAt >= 0f)
            {
                bool on = since >= _showControlsAt && since < _showControlsAt + ShowSeconds;
                if (on != _controlsShown) { _controlsShown = on; HudEvents.ControlsHeld.Raise(on); }
            }
            else
            {
                bool held = GameInput.ControlsHeld;
                if (held != _controlsShown) { _controlsShown = held; HudEvents.ControlsHeld.Raise(held); }
            }

            if (_gfxMenuAt >= 0f && !_gfxMenuShown && since >= _gfxMenuAt)
            {
                _gfxMenuShown = true; // -gfxmenu [fromSeconds]: open the Graphics screen over the pause menu and leave it (stills)
                SetPaused(true);
                HudEvents.PauseChosen.Raise(PauseChoice.Graphics);
            }

            if (_showPauseAt >= 0f) SetPaused(since >= _showPauseAt && since < _showPauseAt + ShowSeconds);
            else if ((GameInput.Pressed(GameAction.Pause) || GameInput.PadStartPressed || (_paused && GameInput.PadMenuPressed(MenuNav.Back))) && !MenuState.TitleOpen && !MenuState.GraphicsOpen) // Esc inside the Graphics screen goes back (MenuFlow)
            {
                if (MapEvents.IsOpen) MapEvents.SetOpen(false); // Esc closes the large map first
                else SetPaused(!_paused);
            }

            if (_paused)
            {
                if (MenuState.GraphicsOpen) return; // MenuFlow feeds the Graphics screen
                UnityEngine.InputSystem.Mouse pm = UnityEngine.InputSystem.Mouse.current;
                if (pm != null)
                {
                    Vector2 pos = pm.position.ReadValue();
                    if (pos != _lastPointer || pm.leftButton.wasPressedThisFrame) HudEvents.MenuPointerMoved.Raise(new MenuPointer(pos, pm.leftButton.wasPressedThisFrame));
                    _lastPointer = pos;
                }
                if (GameInput.MenuPressed(MenuNav.Up)) HudEvents.MenuInput.Raise(MenuNav.Up);
                if (GameInput.MenuPressed(MenuNav.Down)) HudEvents.MenuInput.Raise(MenuNav.Down);
                if (GameInput.MenuPressed(MenuNav.Confirm)) HudEvents.MenuInput.Raise(MenuNav.Confirm);
                return;
            }

            if (!_hasMode) return;
            if (_finished)
            {
                ContextHints.Offer(_kRestart, VAgain);
                return;
            }

            if (MenuState.Any || MapEvents.IsOpen || BuildHud.Active) return; // title / results / map / build mode own the bottom bar (build offers its own rows)
            if (!_controlsShown && Time.realtimeSinceStartup - _modeSince > HintSeconds) return; // taught already; only contextual offers (E enter car ...) remain
            // The true state wins over the last mode event: seated in the car means driving hints, whatever the camera shows.
            ControlMode shown = _mode;
            if (PlayerBridge.PlayerMode && _mode != ControlMode.Rider) shown = PlayerBridge.LocalDriving ? ControlMode.Driving : ControlMode.OnFoot;
            // No persistent key hints while driving or walking: the controls live in the pause menu / Tab sheet; only contextual single prompts (E enter, build, restart) appear.
            _ = shown;
        }
    }
}
