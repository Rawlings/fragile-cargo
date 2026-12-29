using FragileCargo.Core.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FragileCargo.Game
{
    /// <summary>The named game actions (one keymap, see Docs/design/CONTROLS.md). Gameplay code asks for these, never for raw keys. Append only.</summary>
    public enum GameAction { Interact, PlacePlank, CycleCamera, ShowControls, Pause, Restart, Mute, Horn, Jump, Sprint, Handbrake, ResetVehicle, ToggleBot, Inventory, Flop, Map, MapRotate, BuildToggle, BuildRotateLeft, BuildRotateRight, BuildVariant, BuildNextPiece, BuildPrevPiece, DebugWarp, BuildPitchUp, BuildPitchDown, BuildUndo, Winch, BuildTurnLeft, BuildTurnRight }

    /// <summary>
    /// Single input facade: the ONLY place that maps physical keys to game actions (rebind in <see cref="Bindings"/>, or later from an Input System asset).
    /// Poll from Update only. While the pause menu is open every gameplay read returns "nothing pressed" (<see cref="Paused"/>), so a paused player does not
    /// keep steering; <see cref="MenuPressed"/> and <see cref="GameAction.Pause"/> keep working.
    /// </summary>
    public static class GameInput
    {
        /// <summary>The key behind each action; the hint UI prints labels from this same table, so a rebind changes the HUD too.</summary>
        private static readonly Key[] Bindings = BuildBindings();

        /// <summary>True while the pause menu is open (set by the HUD director through <see cref="HudEvents.Paused"/>).</summary>
        public static bool Paused { get; private set; }

        /// <summary>True while a modal panel (the inventory) owns the mouse: gameplay reads return "nothing pressed" like <see cref="Paused"/>, except the panel's own key.</summary>
        public static bool UiOpen { get; set; }

        private static bool Gated => Paused || UiOpen || MapEvents.IsOpen; // the large map is modal: no driving, walking or look while open (M / Esc still work via Pressed)

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            Paused = false;
            UiOpen = false;
        }

        // After Core's SubsystemRegistration reset has cleared every HudEvents channel (Enter Play Mode without a domain reload keeps statics).
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        private static void Subscribe()
        {
            HudEvents.Paused.Unsubscribe(OnPaused);
            HudEvents.Paused.Subscribe(OnPaused);
        }

        private static void OnPaused(bool paused) => Paused = paused;

        /// <summary>Test / tooling hook for the pause state when the HUD director is not running.</summary>
        public static void SetPaused(bool paused) => Paused = paused;

        private static Key[] BuildBindings()
        {
            var keys = new Key[System.Enum.GetValues(typeof(GameAction)).Length];
            keys[(int)GameAction.Interact] = Key.E;
            keys[(int)GameAction.PlacePlank] = Key.R;
            keys[(int)GameAction.CycleCamera] = Key.C;
            keys[(int)GameAction.ShowControls] = Key.Tab;
            keys[(int)GameAction.Pause] = Key.Escape;
            keys[(int)GameAction.Restart] = Key.Enter;
            keys[(int)GameAction.Mute] = Key.F10; // M opens the big map
            keys[(int)GameAction.Horn] = Key.H;
            keys[(int)GameAction.Jump] = Key.Space;
            keys[(int)GameAction.Sprint] = Key.LeftShift;
            keys[(int)GameAction.Handbrake] = Key.Space;
            keys[(int)GameAction.ResetVehicle] = Key.Backspace;
            keys[(int)GameAction.ToggleBot] = Key.F9; // dev builds only (was B; B is build mode now)
            keys[(int)GameAction.BuildToggle] = Key.B;
            keys[(int)GameAction.BuildRotateLeft] = Key.Z;
            keys[(int)GameAction.BuildRotateRight] = Key.X;
            keys[(int)GameAction.BuildVariant] = Key.V;
            keys[(int)GameAction.BuildNextPiece] = Key.RightBracket;
            keys[(int)GameAction.BuildPrevPiece] = Key.LeftBracket;
            keys[(int)GameAction.BuildPitchUp] = Key.R; // build mode only (carried piece tilt); R no longer places planks
            keys[(int)GameAction.BuildPitchDown] = Key.F;
            keys[(int)GameAction.BuildTurnLeft] = Key.Q; // build mode: yaw the piece (left hand; tap = one step, hold repeats)
            keys[(int)GameAction.BuildTurnRight] = Key.E;
            keys[(int)GameAction.BuildUndo] = Key.U; // build mode: take back the last piece (Ctrl+Z too)
            keys[(int)GameAction.Inventory] = Key.I;
            keys[(int)GameAction.Flop] = Key.G;
            keys[(int)GameAction.DebugWarp] = Key.F8; // dev only: next checkpoint, Shift = previous
            keys[(int)GameAction.Map] = Key.M;
            keys[(int)GameAction.MapRotate] = Key.N;
            keys[(int)GameAction.Winch] = Key.T; // hold near a tree/post with the winch fitted: reels the bus in
            return keys;
        }

        /// <summary>Rebind an action (settings screen / tests).</summary>
        public static void Rebind(GameAction action, Key key) => Bindings[(int)action] = key;

        public static Key KeyOf(GameAction action) => Bindings[(int)action];

        // ---- continuous axes ---------------------------------------------------------------------------------------------

        /// <summary>WASD as a vector: x = steer/strafe (A -1, D +1), y = throttle/forward (S -1, W +1). Zero while paused.</summary>
        public static Vector2 Move
        {
            get
            {
                Keyboard k = Keyboard.current;
                if (k == null || Gated) return Vector2.zero;
                return new Vector2((k.dKey.isPressed ? 1f : 0f) - (k.aKey.isPressed ? 1f : 0f), (k.wKey.isPressed ? 1f : 0f) - (k.sKey.isPressed ? 1f : 0f));
            }
        }

        /// <summary>Driving throttle (-1 reverse .. +1 forward): W/S, Up/Down arrows, gamepad triggers. Zero while paused.</summary>
        public static float Drive
        {
            get
            {
                if (Gated) return 0f;
                float v = 0f;
                Keyboard k = Keyboard.current;
                if (k != null) v += (k.wKey.isPressed || k.upArrowKey.isPressed ? 1f : 0f) - (k.sKey.isPressed || k.downArrowKey.isPressed ? 1f : 0f);
                Gamepad pad = Gamepad.current;
                if (pad != null) v += pad.rightTrigger.ReadValue() - pad.leftTrigger.ReadValue();
                return Mathf.Clamp(v, -1f, 1f);
            }
        }

        /// <summary>Driving steer (-1 left .. +1 right): A/D, Left/Right arrows, gamepad left stick. Zero while paused.</summary>
        public static float Steer
        {
            get
            {
                if (Gated) return 0f;
                float v = 0f;
                Keyboard k = Keyboard.current;
                if (k != null) v += (k.dKey.isPressed || k.rightArrowKey.isPressed ? 1f : 0f) - (k.aKey.isPressed || k.leftArrowKey.isPressed ? 1f : 0f);
                Gamepad pad = Gamepad.current;
                if (pad != null) v += pad.leftStick.x.ReadValue();
                return Mathf.Clamp(v, -1f, 1f);
            }
        }

        /// <summary>Handbrake held: Space or gamepad south button. False while paused.</summary>
        public static bool HandbrakeHeld
        {
            get
            {
                if (Gated) return false;
                Gamepad pad = Gamepad.current;
                return Held(GameAction.Handbrake) || (pad != null && pad.buttonSouth.isPressed);
            }
        }

        /// <summary>Mouse delta (pixels this frame), for cockpit / third-person look. Zero while paused.</summary>
        public static Vector2 Look => Mouse.current != null && !Gated && !(BuildRotateCapture && FreeRotateHeld) ? Mouse.current.delta.ReadValue() * FragileCargo.Core.Settings.ControlSettings.MouseSensitivity : Vector2.zero;

        /// <summary>Build mode sets this: while a free-rotate modifier is held the mouse turns the piece and the camera stays put.</summary>
        public static bool BuildRotateCapture;

        /// <summary>Hold to rotate a carried piece by moving the mouse: middle mouse button or Alt (Option). Build mode only.</summary>
        public static bool FreeRotateHeld => !Gated && ((Mouse.current != null && Mouse.current.middleButton.isPressed) || AltHeld);

        /// <summary>Raw mouse delta (pixels), ignoring the free-rotate capture; what build mode turns the piece with.</summary>
        public static Vector2 RawLook => Mouse.current != null && !Gated ? Mouse.current.delta.ReadValue() : Vector2.zero;

        /// <summary>Mouse wheel this frame: +1 up, -1 down, 0 none (build menu: cycle pieces). Zero while gated.</summary>
        public static int ScrollStep
        {
            get
            {
                if (Gated || Mouse.current == null) return 0;
                float y = Mouse.current.scroll.ReadValue().y;
                return y > 0.5f ? 1 : y < -0.5f ? -1 : 0;
            }
        }

        /// <summary>Mouse wheel this frame in notches (fractional for smooth wheels), positive = away from the user. Zero while gated.</summary>
        public static float ScrollNotches
        {
            get
            {
                if (Gated || Mouse.current == null) return 0f;
                float y = Mouse.current.scroll.ReadValue().y;
                if (Mathf.Abs(y) > 20f) y /= 120f;
                return Mathf.Clamp(y, -3f, 3f);
            }
        }

        /// <summary>Left mouse button pressed this frame (build mode: place). False while gated.</summary>
        public static bool PrimaryPressed => !Gated && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;

        /// <summary>Right mouse button pressed this frame (build mode: pick up the piece under the crosshair). False while gated.</summary>
        public static bool SecondaryPressed => !Gated && Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame;

        /// <summary>Ctrl / Alt held (build mode modifiers: lift the piece / place without snapping). False while gated.</summary>
        public static bool CtrlHeld => !Gated && Keyboard.current != null && (Keyboard.current.leftCtrlKey.isPressed || Keyboard.current.rightCtrlKey.isPressed);

        public static bool AltHeld => !Gated && Keyboard.current != null && (Keyboard.current.leftAltKey.isPressed || Keyboard.current.rightAltKey.isPressed);

        /// <summary>Ctrl+Z pressed this frame (undo in build mode, where Z alone turns the piece).</summary>
        public static bool CtrlZPressed => !Gated && Keyboard.current != null && CtrlHeld && Keyboard.current.zKey.wasPressedThisFrame;

        /// <summary>Digit key 1..9 pressed this frame (build mode: pick a piece); 0 when none.</summary>
        public static int DigitPressed()
        {
            Keyboard k = Keyboard.current;
            if (k == null || Gated) return 0;
            for (int i = 0; i < 9; i++) if (k[Key.Digit1 + i].wasPressedThisFrame) return i + 1;
            if (k[Key.Digit0].wasPressedThisFrame) return 10; // 0 = tenth hotbar slot (Tow Line)
            return 0;
        }

        // ---- buttons -----------------------------------------------------------------------------------------------------

        public static bool Pressed(GameAction a)
        {
            Keyboard k = Keyboard.current;
            if (k == null || (Paused && a != GameAction.Pause) || (UiOpen && a != GameAction.Pause && a != GameAction.Inventory)) return false;
            if (a == GameAction.ToggleBot && !DevToolsEnabled) return false;
            if (a == GameAction.Restart && k.numpadEnterKey.wasPressedThisFrame) return true;
            return k[Bindings[(int)a]].wasPressedThisFrame;
        }

        public static bool Held(GameAction a)
        {
            Keyboard k = Keyboard.current;
            if (k == null || Gated) return false;
            return k[Bindings[(int)a]].isPressed;
        }

        /// <summary>Tab is held (the HUD director feeds this to the controls overlay). Works while paused (the pause menu has its own Controls item).</summary>
        public static bool ControlsHeld => Keyboard.current != null && Keyboard.current[Bindings[(int)GameAction.ShowControls]].isPressed;

        /// <summary>Menu navigation, independent of the pause gate: W/Up, S/Down, Enter/Space/E confirm.</summary>
        public static bool MenuPressed(MenuNav nav) => PadMenuPressed(nav) || KeyMenuPressed(nav);

        /// <summary>Gamepad menu navigation: d-pad or left stick, A (south) confirms, B (east) goes back, Start pauses.</summary>
        public static bool PadMenuPressed(MenuNav nav)
        {
            Gamepad pad = Gamepad.current;
            if (pad == null) return false;
            switch (nav)
            {
                case MenuNav.Up: return pad.dpad.up.wasPressedThisFrame || pad.leftStick.up.wasPressedThisFrame;
                case MenuNav.Down: return pad.dpad.down.wasPressedThisFrame || pad.leftStick.down.wasPressedThisFrame;
                case MenuNav.Left: return pad.dpad.left.wasPressedThisFrame || pad.leftStick.left.wasPressedThisFrame;
                case MenuNav.Right: return pad.dpad.right.wasPressedThisFrame || pad.leftStick.right.wasPressedThisFrame;
                case MenuNav.Confirm: return pad.buttonSouth.wasPressedThisFrame;
                case MenuNav.Back: return pad.buttonEast.wasPressedThisFrame;
                default: return false;
            }
        }

        /// <summary>Gamepad Start pressed this frame (opens / closes the pause menu).</summary>
        public static bool PadStartPressed => Gamepad.current != null && Gamepad.current.startButton.wasPressedThisFrame;

        private static bool KeyMenuPressed(MenuNav nav)
        {
            Keyboard k = Keyboard.current;
            if (k == null) return false;
            switch (nav)
            {
                case MenuNav.Up: return k.wKey.wasPressedThisFrame || k.upArrowKey.wasPressedThisFrame;
                case MenuNav.Down: return k.sKey.wasPressedThisFrame || k.downArrowKey.wasPressedThisFrame;
                case MenuNav.Left: return k.aKey.wasPressedThisFrame || k.leftArrowKey.wasPressedThisFrame;
                case MenuNav.Right: return k.dKey.wasPressedThisFrame || k.rightArrowKey.wasPressedThisFrame;
                case MenuNav.Confirm: return k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame || k.eKey.wasPressedThisFrame;
                default: return false;
            }
        }

        // ---- debug keys (Editor only; documented in Docs/design/CONTROLS.md) -----------------------------

        public static bool DevToolsEnabled =>
#if UNITY_EDITOR
            true;   // debug readouts exist in the Editor only; player builds never show dev overlays or the dev console
#else
            false;
#endif

        /// <summary>A debug-only key press (F1-F6 network presets, H/J/K host/join/server on the debug scene, F12 disconnect). False in release builds.</summary>
        public static bool DebugPressed(Key key)
        {
            Keyboard k = Keyboard.current;
            return k != null && DevToolsEnabled && k[key].wasPressedThisFrame;
        }

        // ---- labels --------------------------------------------------------------------------------------------------------

        /// <summary>Short key label for on-screen hints ("E", "R", "Tab", "Space"...), from the active binding.</summary>
        public static string Label(GameAction a) => Label(Bindings[(int)a]);

        public static string Label(Key key)
        {
            switch (key)
            {
                case Key.Space: return "Space";
                case Key.Escape: return "Esc";
                case Key.Enter: return "Enter";
                case Key.Tab: return "Tab";
                case Key.LeftShift: return "Shift";
                case Key.RightShift: return "Shift";
                case Key.Backspace: return "Bksp";
                case Key.UpArrow: return "Up";
                case Key.DownArrow: return "Down";
                case Key.LeftArrow: return "Left";
                case Key.RightArrow: return "Right";
                default: return key.ToString();
            }
        }

        /// <summary>The four move keys as one hint ("W A S D").</summary>
        public const string MoveKeys = "W A S D";
    }
}
