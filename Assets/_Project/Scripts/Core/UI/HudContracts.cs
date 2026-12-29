using System.Collections.Generic;
using FragileCargo.Core.Events;
using UnityEngine;

namespace FragileCargo.Core.UI
{
    /// <summary>What the local player is doing right now; decides which keys the hint bar teaches. Raise <see cref="HudEvents.Mode"/> when it changes.</summary>
    public enum ControlMode { OnFoot, Driving, Rider }

    public enum ToastTone { Info, Good, Warn }

    public readonly struct HudToast
    {
        public readonly string Text;
        public readonly ToastTone Tone;

        public HudToast(string text, ToastTone tone = ToastTone.Info)
        {
            Text = text;
            Tone = tone;
        }
    }

    /// <summary>Pause-menu navigation, fed by the composition root from GameInput (UI never reads keys).</summary>
    public enum MenuNav { Up, Down, Confirm, Back, Left, Right }

    /// <summary>What the pause menu asked for; the composition root carries it out.</summary>
    public enum PauseChoice { Resume, Restart, Controls, Graphics, Quit, Save, Load }

    /// <summary>FishNet-free HUD channels shared by UI (listens) and anything that wants to speak to the player (raises).</summary>
    public static class HudEvents
    {
        [global::UnityEngine.RuntimeInitializeOnLoadMethod(global::UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Mode.Clear();
            Toast.Clear();
            SpeedKmh.Clear();
            RunSeconds.Clear();
            ControlsHeld.Clear();
            Paused.Clear();
            MenuInput.Clear();
            PauseChosen.Clear();
            TitleChosen.Clear();
            ResultsChosen.Clear();
            MenuPointerMoved.Clear();
            MenuText.Clear();
            Lobby.Clear();
            TitleError.Clear();
            LevelLoading.Clear();
        }

        /// <summary>The local player's control mode changed (drives the hint bar and the mode toast).</summary>
        public static readonly EventChannel<ControlMode> Mode = new EventChannel<ControlMode>();

        /// <summary>One line of feedback ("Package 1/3 loaded", "Driving: W A S D").</summary>
        public static readonly EventChannel<HudToast> Toast = new EventChannel<HudToast>();

        /// <summary>Local vehicle speed, whole km/h; raised only when the rounded value changes.</summary>
        public static readonly EventChannel<int> SpeedKmh = new EventChannel<int>();

        /// <summary>Run clock, whole seconds since the run began (this machine's view); raised once per second.</summary>
        public static readonly EventChannel<int> RunSeconds = new EventChannel<int>();

        /// <summary>The controls overlay is wanted (Tab held) or not.</summary>
        public static readonly EventChannel<bool> ControlsHeld = new EventChannel<bool>();

        public static readonly EventChannel<bool> Paused = new EventChannel<bool>();
        public static readonly EventChannel<MenuNav> MenuInput = new EventChannel<MenuNav>();
        public static readonly EventChannel<PauseChoice> PauseChosen = new EventChannel<PauseChoice>();

        /// <summary>Title/lobby screen picks (Host, Join with an address, Start, Leave, Quit); the composition root carries them out.</summary>
        public static readonly EventChannel<TitleRequest> TitleChosen = new EventChannel<TitleRequest>();

        /// <summary>Results-screen picks (play again, quit).</summary>
        public static readonly EventChannel<ResultsChoice> ResultsChosen = new EventChannel<ResultsChoice>();

        /// <summary>Mouse position (screen px) and whether the left button went down this frame; raised each frame while a menu is open.</summary>
        public static readonly EventChannel<MenuPointer> MenuPointerMoved = new EventChannel<MenuPointer>();

        /// <summary>Typed character while a text field is focused (8 = backspace).</summary>
        public static readonly EventChannel<char> MenuText = new EventChannel<char>();

        /// <summary>Session facts for the lobby panel, raised about once a second while it is shown.</summary>
        public static readonly EventChannel<LobbyInfo> Lobby = new EventChannel<LobbyInfo>();

        /// <summary>A session-start problem to show on the join screen ("Could not connect").</summary>
        public static readonly EventChannel<string> TitleError = new EventChannel<string>();

        /// <summary>true = a level change started (fade to black, "loading"); false = the new level is settled (fade back in).</summary>
        public static readonly EventChannel<bool> LevelLoading = new EventChannel<bool>();
    }

    public enum TitleAction { Host, Join, Start, Leave, Quit, Continue }

    public readonly struct TitleRequest
    {
        public readonly TitleAction Action;
        public readonly string Address;

        public TitleRequest(TitleAction action, string address = null)
        {
            Action = action;
            Address = address;
        }
    }

    public enum ResultsChoice { PlayAgain, Quit }

    public readonly struct MenuPointer
    {
        public readonly Vector2 Position;
        public readonly bool Pressed;

        public MenuPointer(Vector2 position, bool pressed)
        {
            Position = position;
            Pressed = pressed;
        }
    }

    public readonly struct LobbyInfo
    {
        public readonly bool IsHost;
        public readonly string JoinAddress;
        public readonly int Players;

        public LobbyInfo(bool isHost, string joinAddress, int players)
        {
            IsHost = isHost;
            JoinAddress = joinAddress;
            Players = players;
        }
    }

    /// <summary>Which full-screen menus are open (set by the UI widgets, read by the composition root to free the cursor and gate gameplay input).</summary>
    public static class MenuState
    {
        [global::UnityEngine.RuntimeInitializeOnLoadMethod(global::UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            TitleOpen = default;
            ResultsOpen = default;
            GraphicsOpen = default;
            ResultsQuitSelected = default;
        }

        public static bool TitleOpen;
        public static bool ResultsOpen;
        /// <summary>The Graphics settings screen is open on top of the title or pause menu; it owns navigation while true.</summary>
        public static bool GraphicsOpen;
        public static bool ResultsQuitSelected;
        public static bool Any => TitleOpen || ResultsOpen || GraphicsOpen;
    }

    /// <summary>
    /// Something the player can interact with, shown as a floating keycap prompt ("[E] Enter car") over it while <see cref="PromptActive"/>.
    /// Implement on a MonoBehaviour in any module and call <see cref="InteractionPrompts.Register"/> in OnEnable / Unregister in OnDisable.
    /// <see cref="PromptKey"/> is the key label from GameInput (e.g. GameInput.Label(GameAction.Interact)); several caps separated by spaces are allowed.
    /// Return cached strings (the UI compares references and allocates only when they change).
    /// </summary>
    public interface IInteractionPrompt
    {
        /// <summary>True while the action is available to the local player (near enough, right mode). Polled once a frame.</summary>
        bool PromptActive { get; }

        Vector3 PromptPosition { get; }
        string PromptKey { get; }
        string PromptVerb { get; }

        /// <summary>Muted second part ("Station wagon"); may be null.</summary>
        string PromptTarget { get; }
    }

    public static class InteractionPrompts
    {
        [global::UnityEngine.RuntimeInitializeOnLoadMethod(global::UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Items.Clear();
        }

        private static readonly List<IInteractionPrompt> Items = new List<IInteractionPrompt>();

        public static int Count => Items.Count;

        public static IInteractionPrompt At(int index) => Items[index];

        public static void Register(IInteractionPrompt prompt)
        {
            if (prompt != null && !Items.Contains(prompt)) Items.Add(prompt);
        }

        public static void Unregister(IInteractionPrompt prompt) => Items.Remove(prompt);
    }

    /// <summary>
    /// "What matters right now" for the bottom hint bar. Producers call <see cref="Offer"/> from Update each frame while the key applies
    /// (cached strings; allocation-free); the bar draws in LateUpdate. Keys: space-separated caps ("W A S D", "Space", "Tab").
    /// </summary>
    public static class ContextHints
    {
        [global::UnityEngine.RuntimeInitializeOnLoadMethod(global::UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _count = default;
            _frame = -1;
        }

        public const int MaxRows = 8;

        private static readonly PromptRow[] Rows = new PromptRow[MaxRows];
        private static int _count;
        private static int _frame = -1;

        public static void Offer(string keys, string verb) => Offer(keys, verb, PromptPriority.Ambient, PromptGroup.None);

        /// <summary>Offers a prompt row. Rows of one <paramref name="group"/> belong together; the bar shows only the winning group (see <see cref="PromptArbiter"/>).</summary>
        public static void Offer(string keys, string verb, int priority, int group)
        {
            if (FragileCargo.Core.Campaign.CampaignState.Transitioning) return; // a level is loading: the old level's tutorial line must not show
            if (_frame != Time.frameCount)
            {
                _frame = Time.frameCount;
                _count = 0;
            }

            if (_count < MaxRows) Rows[_count++] = new PromptRow { Keys = keys, Verb = verb, Priority = priority, Group = group };
        }

        public static int Count => _frame == Time.frameCount ? _count : 0;

        public static PromptRow At(int index) => Rows[index];

        public static PromptRow[] Buffer => Rows;
    }

    /// <summary>The full controls list (Tab overlay and pause "Controls"). The composition root fills it from GameInput so labels follow the bindings.</summary>
    public static class ControlsSheet
    {
        [global::UnityEngine.RuntimeInitializeOnLoadMethod(global::UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Entries = new Entry[0];
        }

        public struct Entry
        {
            public string Section;
            public string Keys;
            public string Action;
        }

        public static Entry[] Entries = new Entry[0];
    }
}
