using FragileCargo.Core.UI;
using UnityEngine;
using UnityEngine.UI;

namespace FragileCargo.UI
{
    /// <summary>
    /// Title -> Host / Join -> lobby flow (uGUI, level-agnostic: it only knows the game's name). Keyboard (arrows, Enter, Esc, typing) and mouse.
    /// Input arrives through <see cref="HudEvents"/> from the composition root; choices leave on <see cref="HudEvents.TitleChosen"/>.
    /// </summary>
    public sealed class TitleScreen : MonoBehaviour
    {
        public const string DefaultAddress = "localhost";
        public enum Page { Title, Join, Connecting, Lobby, Closed }

        private GameObject _root;
        private Text _heading;
        private Text _sub;
        private Text _error;
        private Text _footer;
        private Image _dim;
        /// <summary>Sizes in 1080p canvas units: the canvas scales by 0.67 at 720p, so nothing here is below 26 (17 px at 720p).</summary>
        private const int SubSize = 32, NoteSize = 26, RowText = 34, RowHint = 26, AddressSize = 52;
        private MenuList _list;
        private string _address = DefaultAddress;
        private bool _caret = true;
        private float _nextBlink;
        private LobbyInfo _lobby;
        private bool _hasSave;

        public Page Current { get; private set; } = Page.Closed;
        public int SelectedRow => _list != null ? _list.Selected : -1;
        public string Address => _address;
        public string HeadingText => _heading != null ? _heading.text : "";

        private void Awake() => Build();

        // The title is the entry point of a flag-less launch (HudBootstrap only adds this component then).
        private void Start()
        {
            if (Current == Page.Closed) Open();
        }

        private void OnEnable()
        {
            HudEvents.MenuInput.Subscribe(OnNav);
            HudEvents.MenuPointerMoved.Subscribe(OnPointer);
            HudEvents.MenuText.Subscribe(OnChar);
            HudEvents.Lobby.Subscribe(OnLobby);
            HudEvents.TitleError.Subscribe(OnError);
        }

        private void OnDisable()
        {
            HudEvents.MenuInput.Unsubscribe(OnNav);
            HudEvents.MenuPointerMoved.Unsubscribe(OnPointer);
            HudEvents.MenuText.Unsubscribe(OnChar);
            HudEvents.Lobby.Unsubscribe(OnLobby);
            HudEvents.TitleError.Unsubscribe(OnError);
            MenuState.TitleOpen = false;
        }

        public void Build()
        {
            if (_root != null) return;
            Canvas canvas = HudKit.MakeCanvas("TitleCanvas", transform, 40);
            _root = canvas.gameObject;
            _dim = HudKit.Fill(canvas.transform, "Dim", new Color(0.03f, 0.04f, 0.06f, 0.55f), null);
            RectTransform card = HudKit.Card(canvas.transform, "Card", new Vector2(860f, 830f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Color(0.07f, 0.08f, 0.11f, 1f));
            RectTransform logo = HudKit.Rect(card, "Logo", new Vector2(104f, 104f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, 4f));
            Image logoShadow = HudKit.Fill(logo, "LogoShadow", new Color(0f, 0f, 0f, 0.5f), HudKit.SoftShadow);
            logoShadow.rectTransform.offsetMin = new Vector2(-30f, -40f); logoShadow.rectTransform.offsetMax = new Vector2(30f, 24f);
            Image logoPlate = HudKit.Fill(logo, "LogoPlate", new Color(0.07f, 0.08f, 0.11f, 1f), HudKit.Round);
            logoPlate.rectTransform.offsetMin = new Vector2(-8f, -8f); logoPlate.rectTransform.offsetMax = new Vector2(8f, 8f);
            HudKit.Fill(logoPlate.rectTransform, "LogoRim", new Color(HudKit.Accent.r, HudKit.Accent.g, HudKit.Accent.b, 0.55f), HudKit.Ring);
            Image logoImg = HudKit.Fill(logo, "LogoCrate", Color.white, null);
            logoImg.sprite = HudKit.CrateIcon; logoImg.type = Image.Type.Simple; logoImg.preserveAspect = true;
            _heading = HudKit.LabelAt(card, 54, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -62f), new Vector2(800f, 74f), HudKit.Cream, true);
            HudKit.AccentRule(card, -134f, 96f);
            _sub = HudKit.LabelAt(card, SubSize, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -146f), new Vector2(800f, 180f), HudKit.Cream, false);
            _error = HudKit.LabelAt(card, NoteSize, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -310f), new Vector2(800f, 36f), HudKit.Warn, false);
            _list = new MenuList(card, 5, 700f, 350f, 82f, RowText, RowHint);
            _footer = HudKit.LabelAt(card, NoteSize, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 30f), new Vector2(800f, 36f), HudKit.Muted, false);
            _root.SetActive(false);
        }

        public void Open() => Show(Page.Title);

        public void Close()
        {
            Current = Page.Closed;
            MenuState.TitleOpen = false;
            if (_root != null) _root.SetActive(false);
        }

        /// <summary>Test/still hook: jump to the join page with this text in the field.</summary>
        public void ShowJoinForTest(string address)
        {
            _address = address;
            Show(Page.Join);
        }

        private void Show(Page page)
        {
            Build();
            Current = page;
            MenuState.TitleOpen = true;
            _root.SetActive(true);
            _error.text = "";
            _dim.color = new Color(0.03f, 0.04f, 0.06f, page == Page.Title ? 0.55f : 0.85f); // lobby/join text must read, the title keeps the jungle
            switch (page)
            {
                case Page.Title:
                    _heading.text = "FRAGILE <color=#" + HudKit.AccentHex + ">CARGO</color>";
                    _sub.text = "Co-op delivery for 1 to 4 players";
                    _hasSave = Core.Campaign.CampaignSavePath.Exists();
                    string host = Core.BuildInfo.SteamMenu ? "Host via Steam" : "Host game", join = Core.BuildInfo.SteamMenu ? "Join via Steam" : "Join game";
                    if (_hasSave) _list.Set("Continue", host, join, "Settings", "Quit"); else _list.Set(host, join, "Settings", "Quit");
                    int o = _hasSave ? 1 : 0;
                    if (_hasSave) _list.SetHint(0, "host your saved campaign");
                    _list.SetHint(o, "start a new session");
                    _list.SetHint(o + 1, "by address");
                    _list.SetHint(o + 2, "quality, resolution");
                    _footer.text = "v" + Core.BuildInfo.Label; Debug.Log("[Title] version stamp " + _footer.text); // version stamp (logged so Tools/make_playtest.py can refuse a vdev player)
                    break;
                case Page.Join:
                    _heading.text = "Join game";
                    _sub.text = "Type the host's IP address or name.\nAdd :port if it is not 7770.";
                    _list.Set(new[] { true, false, false }, FieldText(), "Connect", "Back");
                    _footer.text = "Type to edit      Enter  connect      Esc  back";
                    break;
                case Page.Connecting:
                    _heading.text = "Connecting";
                    _sub.text = "Please wait";
                    _list.Set("Cancel");
                    _footer.text = "Esc  cancel";
                    break;
                case Page.Lobby:
                    _heading.text = "Lobby";
                    _footer.text = string.Empty;
                    ApplyLobby();
                    break;
            }
        }

        private void ApplyLobby()
        {
            if (_lobby.IsHost)
            {
                _sub.text = "Others join with this address:\n<size=" + AddressSize + "><color=#" + HudKit.AccentHex + ">" + _lobby.JoinAddress + "</color></size>\nPlayers: " + _lobby.Players;
                _list.Set("Start", "Leave");
            }
            else
            {
                _sub.text = "Connected to the host\nPlayers: " + _lobby.Players;
                _list.Set("Start", "Leave");
            }
        }

        private void OnLobby(LobbyInfo info)
        {
            _lobby = info;
            if (Current == Page.Connecting) Show(Page.Lobby);
            else if (Current == Page.Lobby) { int keep = _list.Selected; ApplyLobby(); _list.Select(keep); }
        }

        private void OnError(string message)
        {
            Show(Page.Join);
            _error.text = message;
        }

        private string FieldText() => _address + (_caret ? "|" : " ");

        private void Update()
        {
            if (Current != Page.Join || Time.unscaledTime < _nextBlink) return;
            _nextBlink = Time.unscaledTime + 0.5f;
            _caret = !_caret;
            _list.SetText(0, FieldText());
        }

        private void OnChar(char c)
        {
            if (Current != Page.Join || _list.Selected != 0) return;
            if (c == '\b') { if (_address.Length > 0) _address = _address.Substring(0, _address.Length - 1); }
            else if (c >= ' ' && c < 127 && _address.Length < 64) _address += c;
            _list.SetText(0, FieldText());
        }

        private void OnNav(MenuNav nav)
        {
            if (Current == Page.Closed || MenuState.GraphicsOpen) return;
            switch (nav)
            {
                case MenuNav.Up: _list.Move(-1); break;
                case MenuNav.Down: _list.Move(1); break;
                case MenuNav.Confirm: Activate(_list.Selected); break;
                case MenuNav.Back: GoBack(); break;
            }
        }

        private void OnPointer(MenuPointer p)
        {
            if (Current == Page.Closed || MenuState.GraphicsOpen) return;
            int hit = _list.HitTest(p.Position);
            if (hit < 0) return;
            _list.Select(hit);
            if (p.Pressed && !(Current == Page.Join && hit == 0)) Activate(hit);
        }

        private void GoBack()
        {
            switch (Current)
            {
                case Page.Join: Show(Page.Title); break;
                case Page.Connecting:
                case Page.Lobby: HudEvents.TitleChosen.Raise(new TitleRequest(TitleAction.Leave)); Show(Page.Title); break;
            }
        }

        private void Activate(int row)
        {
            switch (Current)
            {
                case Page.Title:
                    if (_hasSave) { if (row == 0) { HudEvents.TitleChosen.Raise(new TitleRequest(TitleAction.Continue)); Show(Page.Connecting); return; } row--; }
                    if (row == 0) { HudEvents.TitleChosen.Raise(new TitleRequest(TitleAction.Host)); Show(Page.Connecting); }
                    else if (row == 1) Show(Page.Join);
                    else if (row == 2) Core.Settings.GraphicsSettingsStore.MenuRequested.Raise(true);
                    else HudEvents.TitleChosen.Raise(new TitleRequest(TitleAction.Quit));
                    break;
                case Page.Join:
                    if (row == 2) Show(Page.Title);
                    else
                    {
                        string target = _address.Trim().Length == 0 ? DefaultAddress : _address.Trim();
                        Show(Page.Connecting);
                        HudEvents.TitleChosen.Raise(new TitleRequest(TitleAction.Join, target));
                    }

                    break;
                case Page.Connecting: GoBack(); break;
                case Page.Lobby:
                    if (row == 0) { HudEvents.TitleChosen.Raise(new TitleRequest(TitleAction.Start)); Close(); }
                    else GoBack();
                    break;
            }
        }
    }
}
