using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using FragileCargo.Core.Events;
using FragileCargo.Core.UI;
using FragileCargo.Networking;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FragileCargo.Game
{
    /// <summary>
    /// Composition root for the menus: feeds keyboard/mouse/typing into the HudEvents the title and results screens listen to, frees the cursor and gates gameplay input
    /// while one is open, and carries out their picks (host, join, leave, quit, play again) through <see cref="NetSession"/>.
    /// </summary>
    public sealed class MenuFlow : MonoBehaviour
    {
        private const float ConnectTimeout = 10f;

        private NetSession _session;
        private bool _inLobby;
        private bool _waiting;
        private bool _hosting;
        private float _waitSince;
        private float _nextLobby;
        private string _target;
        private bool _wasOpen;
        private string _joinAddress;

        private ushort _hostPort = 7770;
        private Vector2 _lastPointer;

        private void Awake()
        {
            _session = FindFirstObjectByType<NetSession>();
            if (_session != null) _hostPort = _session.Options.Port; // -port overrides the default for the title's Host
            if (_session != null) FragileCargo.Core.BuildInfo.SteamMenu = _session.Options.Steam; // UNVERIFIED: Steam menu wording + lobby only with -steam
        }

        private void OnEnable()
        {
            HudEvents.TitleChosen.Subscribe(OnTitle);
            HudEvents.ResultsChosen.Subscribe(OnResults);
            if (_session != null) _session.ConnectionLost += OnConnectionLost;
            if (Keyboard.current != null) Keyboard.current.onTextInput += OnText;
        }

        private void OnDisable()
        {
            HudEvents.TitleChosen.Unsubscribe(OnTitle);
            HudEvents.ResultsChosen.Unsubscribe(OnResults);
            if (_session != null) _session.ConnectionLost -= OnConnectionLost;
            if (Keyboard.current != null) Keyboard.current.onTextInput -= OnText;
            MenuState.TitleOpen = false;
            GameInput.UiOpen = false; // this flow is the one that sets the gate every frame; when it dies (scene load / handoff) its gate must not outlive it
        }

        private void OnText(char c)
        {
            if (MenuState.TitleOpen) HudEvents.MenuText.Raise(c);
        }

        private void OnTitle(TitleRequest r)
        {
            switch (r.Action)
            {
                case TitleAction.Continue:
                case TitleAction.Host:
                    if (r.Action == TitleAction.Continue) FragileCargo.Core.Campaign.CampaignState.ContinueRequested = true;
                    _hosting = true;
                    _joinAddress = LocalAddress();
                    _session.SetPort(_hostPort);
                    _session.StartHost();
                    if (_session.Options.Steam) CreateSteamLobby();
                    Begin();
                    break;
                case TitleAction.Join:
                    _hosting = false;
                    _target = r.Address;
                    SplitPort(r.Address, out string host, out ushort port);
                    _session.SetPort(port);
                    _session.StartClient(host);
                    Begin();
                    break;
                case TitleAction.Leave:
                    _waiting = _inLobby = false;
                    _session.Stop();
                    break;
                case TitleAction.Start:
                    _inLobby = false;
                    break;
                case TitleAction.Quit:
                    Quit();
                    break;
            }
        }

        /// <summary>The host went away mid-session: back to the menu with a message instead of a frozen world.</summary>
        private void OnConnectionLost()
        {
            _waiting = _inLobby = false;
            HudEvents.TitleError.Raise("Connection to the host was lost");
        }

        /// <summary>UNVERIFIED (needs a Steam client): publish a friends-only lobby so friends can join from their Steam list; the connection itself is the FishyFacepunch transport.</summary>
        private async void CreateSteamLobby()
        {
            SteamLobbyService lobby = GetComponent<SteamLobbyService>();
            if (lobby == null) lobby = gameObject.AddComponent<SteamLobbyService>();
            bool ok = await lobby.CreateAsync();
            Debug.Log("[STEAM] lobby create " + (ok ? "ok" : "failed (Steam not running?)"));
        }

        private void Begin()
        {
            _waiting = true;
            _inLobby = false;
            _waitSince = Time.realtimeSinceStartup;
        }

        private void OnResults(ResultsChoice choice)
        {
            if (choice == ResultsChoice.PlayAgain) NetworkEvents.RestartRequester?.Invoke();
            else Quit();
        }

        private static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        /// <summary>"host" or "host:port"; a bare IPv6 literal (several colons) is taken whole.</summary>
        public static void SplitPort(string text, out string host, out ushort port)
        {
            host = text;
            port = 7770;
            int colon = text.LastIndexOf(':');
            if (colon > 0 && text.IndexOf(':') == colon && ushort.TryParse(text.Substring(colon + 1), out ushort p))
            {
                host = text.Substring(0, colon);
                port = p;
            }
        }

        /// <summary>The first LAN IPv4 address of this machine (what other players type to join), or "localhost".</summary>
        public static string LocalAddress()
        {
            try
            {
                foreach (NetworkInterface nic in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (nic.OperationalStatus != OperationalStatus.Up || nic.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    foreach (UnicastIPAddressInformation ip in nic.GetIPProperties().UnicastAddresses)
                    {
                        if (ip.Address.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(ip.Address)) return ip.Address.ToString();
                    }
                }
            }
            catch (System.Exception) { }

            return "localhost";
        }

        private void Update()
        {
            float now = Time.realtimeSinceStartup;
            if (_waiting)
            {
                if (_session.IsClientStarted)
                {
                    _waiting = false;
                    _inLobby = true;
                    _nextLobby = 0f;
                }
                else if (now - _waitSince > ConnectTimeout)
                {
                    _waiting = false;
                    _session.Stop();
                    HudEvents.TitleError.Raise("Could not connect to " + _target);
                }
            }

            if (_inLobby && now >= _nextLobby)
            {
                _nextLobby = now + 1f;
                HudEvents.Lobby.Raise(new LobbyInfo(_hosting, _joinAddress, Mathf.Max(1, _session.PlayerCount)));
            }

            bool open = MenuState.Any;
            if (!open && _wasOpen) GameInput.UiOpen = false;
            if (open != _wasOpen)
            {
                _wasOpen = open;
                if (!Application.isBatchMode)
                {
                    bool free = open || GameInput.Paused; // closing the Graphics screen under the pause menu keeps the cursor
                    Cursor.lockState = free ? CursorLockMode.None : CursorLockMode.Locked;
                    Cursor.visible = free;
                }
            }

            if (!open) return;
            GameInput.UiOpen = true;
            Mouse m = Mouse.current;
            if (m != null)
            {
                // only when the mouse moved or clicked: a cursor resting over a row must not snap the selection back after an arrow key moved it
                Vector2 pos = m.position.ReadValue();
                if (pos != _lastPointer || m.leftButton.wasPressedThisFrame) HudEvents.MenuPointerMoved.Raise(new MenuPointer(pos, m.leftButton.wasPressedThisFrame));
                _lastPointer = pos;
            }

            Keyboard k = Keyboard.current;
            if (k == null) return;
            if (MenuState.GraphicsOpen)
            {
                // the Graphics screen owns the keyboard (on top of the title or the pause menu)
                if (k.upArrowKey.wasPressedThisFrame || k.wKey.wasPressedThisFrame || GameInput.PadMenuPressed(MenuNav.Up)) HudEvents.MenuInput.Raise(MenuNav.Up);
                if (k.downArrowKey.wasPressedThisFrame || k.sKey.wasPressedThisFrame || k.tabKey.wasPressedThisFrame || GameInput.PadMenuPressed(MenuNav.Down)) HudEvents.MenuInput.Raise(MenuNav.Down);
                if (k.leftArrowKey.wasPressedThisFrame || k.aKey.wasPressedThisFrame || GameInput.PadMenuPressed(MenuNav.Left)) HudEvents.MenuInput.Raise(MenuNav.Left);
                if (k.rightArrowKey.wasPressedThisFrame || k.dKey.wasPressedThisFrame || GameInput.PadMenuPressed(MenuNav.Right)) HudEvents.MenuInput.Raise(MenuNav.Right);
                if (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame || GameInput.PadMenuPressed(MenuNav.Confirm)) HudEvents.MenuInput.Raise(MenuNav.Confirm);
                if (k.escapeKey.wasPressedThisFrame || GameInput.PadMenuPressed(MenuNav.Back)) HudEvents.MenuInput.Raise(MenuNav.Back);
                return;
            }

            if (MenuState.TitleOpen)
            {
                if (k.upArrowKey.wasPressedThisFrame || GameInput.PadMenuPressed(MenuNav.Up)) HudEvents.MenuInput.Raise(MenuNav.Up);
                if (k.downArrowKey.wasPressedThisFrame || k.tabKey.wasPressedThisFrame || GameInput.PadMenuPressed(MenuNav.Down)) HudEvents.MenuInput.Raise(MenuNav.Down);
                if (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame || GameInput.PadMenuPressed(MenuNav.Confirm)) HudEvents.MenuInput.Raise(MenuNav.Confirm);
                if (k.escapeKey.wasPressedThisFrame || GameInput.PadMenuPressed(MenuNav.Back)) HudEvents.MenuInput.Raise(MenuNav.Back);
                if (k.backspaceKey.wasPressedThisFrame) HudEvents.MenuText.Raise('\b');
            }
            else
            {
                if (GameInput.MenuPressed(MenuNav.Up)) HudEvents.MenuInput.Raise(MenuNav.Up);
                if (GameInput.MenuPressed(MenuNav.Down)) HudEvents.MenuInput.Raise(MenuNav.Down);
                if (GameInput.MenuPressed(MenuNav.Confirm)) HudEvents.MenuInput.Raise(MenuNav.Confirm);
            }
        }
    }
}
