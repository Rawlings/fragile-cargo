using FragileCargo.Core.Build;
using FragileCargo.Core.Items;
using UnityEngine;
using UnityEngine.UI;

namespace FragileCargo.UI
{
    /// <summary>
    /// The build HUD while (and only while) building: a compact hotbar at the bottom (number, name, how many the car holds; the selected one lit) and a single
    /// line above it that shows only what needs saying: why the ghost is red, or the length being dialled in. Keys come from the contextual hint bar. Pure view of
    /// <see cref="BuildHud"/>; rebuilt only when <see cref="BuildHud.Version"/> changes. Installs itself.
    /// </summary>
    public sealed class BuildMenu : MonoBehaviour
    {
        private const int MaxSlots = 10;
        private const float SlotW = 108f, SlotH = 112f, Gap = 8f, BarY = 112f, InfoW = 520f, InfoH = 150f;

        private GameObject _root;
        private readonly Image[] _slotBack = new Image[MaxSlots], _slotIcon = new Image[MaxSlots];
        private readonly Text[] _slotName = new Text[MaxSlots], _slotCount = new Text[MaxSlots], _slotKey = new Text[MaxSlots];
        private RectTransform _bar, _takeFill, _takeBar;
        private Text _status, _takeLabel, _title, _blurb, _cost;
        private Image _statusBack;
        private readonly Image[] _slotRing = new Image[MaxSlots];
        private readonly System.Text.StringBuilder _sb = new System.Text.StringBuilder(96);
        private int _shown = -1;
        private float _shownProgress = -2f;

        public bool Visible => _root != null && _root.activeSelf;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if (FindFirstObjectByType<BuildMenu>() != null) return;
            new GameObject("BuildMenu").AddComponent<BuildMenu>();
        }

        private void Awake() => Build();

        private void Build()
        {
            Canvas canvas = HudKit.MakeCanvas("BuildMenuCanvas", transform, 12);
            _root = canvas.gameObject;
            var group = _root.AddComponent<CanvasGroup>();
            group.interactable = false;
            group.blocksRaycasts = false;
            float width = MaxSlots * (SlotW + Gap) + Gap;
            _bar = HudKit.Card(_root.transform, "Hotbar", new Vector2(width, SlotH + 2f * Gap), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, BarY));
            var mid = new Vector2(0f, 0.5f);
            for (int i = 0; i < MaxSlots; i++)
            {
                RectTransform slot = HudKit.Rect(_bar, "Slot", new Vector2(SlotW, SlotH), mid, new Vector2(0.5f, 0.5f), new Vector2(Gap + i * (SlotW + Gap) + SlotW * 0.5f, 0f)); // centre pivot: the chosen card grows
                HudKit.Fill(slot, "Plate", new Color(1f, 1f, 1f, 0.06f), HudKit.RoundSmall);
                _slotBack[i] = HudKit.Fill(slot, "Back", new Color(HudKit.Accent.r, HudKit.Accent.g, HudKit.Accent.b, 0.45f), HudKit.RoundSmall);
                _slotRing[i] = HudKit.Fill(slot, "Ring", HudKit.Cream, HudKit.Ring);
                RectTransform iconRect = HudKit.Rect(slot, "Icon", new Vector2(72f, 72f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -10f));
                _slotIcon[i] = iconRect.gameObject.AddComponent<Image>();
                _slotIcon[i].preserveAspect = true; _slotIcon[i].raycastTarget = false;
                _slotKey[i] = HudKit.LabelAt(slot, HudKit.Caption, TextAnchor.UpperLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(8f, -5f), new Vector2(24f, 20f), HudKit.Muted, true);
                _slotName[i] = HudKit.LabelAt(slot, HudKit.Body, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 6f), new Vector2(SlotW - 8f, 24f), HudKit.Cream, true);
                _slotName[i].resizeTextForBestFit = true; _slotName[i].resizeTextMinSize = 11; _slotName[i].resizeTextMaxSize = HudKit.Body;
                _slotCount[i] = HudKit.LabelAt(slot, HudKit.Body, TextAnchor.UpperRight, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-8f, -5f), new Vector2(60f, 22f), HudKit.Cream, true);
            }

            // what the chosen piece is, what it takes, and whether it can go where you are pointing
            float infoY = BarY + SlotH + 2f * Gap + 16f;
            var bottom = new Vector2(0.5f, 0f);
            RectTransform info = HudKit.Card(_root.transform, "Info", new Vector2(InfoW, InfoH), bottom, bottom, new Vector2(0f, infoY));
            var top = new Vector2(0.5f, 1f);
            _title = HudKit.LabelAt(info, HudKit.Heading, TextAnchor.MiddleCenter, top, top, new Vector2(0f, -8f), new Vector2(InfoW - 24f, 32f), HudKit.Cream, true);
            _blurb = HudKit.LabelAt(info, HudKit.Caption, TextAnchor.MiddleCenter, top, top, new Vector2(0f, -42f), new Vector2(InfoW - 30f, 38f), HudKit.Muted);
            _blurb.horizontalOverflow = HorizontalWrapMode.Wrap;
            _cost = HudKit.LabelAt(info, HudKit.Body, TextAnchor.MiddleCenter, top, top, new Vector2(0f, -82f), new Vector2(InfoW - 24f, 24f), HudKit.Cream, true);
            _cost.supportRichText = true;
            RectTransform pill = HudKit.Rect(info, "Status", new Vector2(InfoW - 28f, 32f), bottom, bottom, new Vector2(0f, 10f));
            _statusBack = HudKit.Fill(pill, "Back", HudKit.Good, HudKit.RoundSmall);
            _status = HudKit.Label(pill, HudKit.Body, TextAnchor.MiddleCenter, HudKit.KeycapInk, true, false);
            float above = infoY + InfoH + 10f;
            _takeLabel = HudKit.LabelAt(_root.transform, HudKit.Small, TextAnchor.MiddleCenter, bottom, bottom, new Vector2(0f, above + 16f), new Vector2(500f, 18f), HudKit.Cream);
            _takeBar = HudKit.Bar(_root.transform, "TakeBar", new Vector2(300f, 10f), bottom, bottom, new Vector2(0f, above), HudKit.Warn, out _takeFill, out _);
            _root.SetActive(false);
        }

        private void Update()
        {
            if (BuildHud.Active != _root.activeSelf) _root.SetActive(BuildHud.Active);
            if (!BuildHud.Active) return;
            if (BuildHud.Version != _shown)
            {
                _shown = BuildHud.Version;
                Refresh();
            }

            float p = BuildHud.DeconstructProgress;
            if (!Mathf.Approximately(p, _shownProgress))
            {
                _shownProgress = p;
                _takeBar.gameObject.SetActive(p >= 0f);
                _takeLabel.gameObject.SetActive(p >= 0f);
                if (p >= 0f)
                {
                    _takeLabel.text = "Picking up " + BuildHud.DeconstructTarget;
                    HudKit.SetBar(_takeFill, p);
                }
            }
        }

        /// <summary>Build items are named like the catalog's display names ("Long Plank", "Vine Rope"); match ignoring case.</summary>
        private static ItemDef ItemByName(string name)
        {
            if (name == null) return null;
            ItemDef byKey = ItemCatalog.Get(name);
            if (byKey != null) return byKey;
            var items = ItemCatalog.Items;
            for (int i = 0; i < items.Count; i++) if (string.Equals(items[i].Name, name, System.StringComparison.OrdinalIgnoreCase)) return items[i];
            return null;
        }

        private readonly System.Collections.Generic.Dictionary<Texture2D, Sprite> _ownIcons = new System.Collections.Generic.Dictionary<Texture2D, Sprite>();

        private Sprite OwnIcon(Texture2D tex)
        {
            if (!_ownIcons.TryGetValue(tex, out Sprite s)) _ownIcons[tex] = s = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f));
            return s;
        }

        private void Refresh()
        {
            int shown = Mathf.Min(BuildHud.PieceCount, MaxSlots);
            var rect = _bar.sizeDelta;
            rect.x = shown * (SlotW + Gap) + Gap;
            _bar.sizeDelta = rect;
            for (int i = 0; i < MaxSlots; i++)
            {
                bool used = i < shown;
                _slotBack[i].transform.parent.gameObject.SetActive(used);
                if (!used) continue;
                bool selected = i == BuildHud.Selected;
                _slotBack[i].enabled = selected;
                _slotRing[i].enabled = selected;
                _slotBack[i].transform.parent.localScale = Vector3.one * (selected ? 1.1f : 1f);
                bool ok = BuildHud.Affordable[i];
                _slotKey[i].text = i == 9 ? "0" : (i + 1).ToString();
                _slotName[i].text = BuildHud.PieceNames[i];
                ItemDef itemDef = ItemByName(BuildHud.PieceItemKeys[i]);
                Texture2D own = Resources.Load<Texture2D>("UI/Items/Build_" + BuildHud.PieceNames[i].Replace(" ", "")); // pieces that share a material get their own picture
                Sprite icon = own != null ? OwnIcon(own) : itemDef != null ? InventoryIcons.Get(itemDef.Id) : null;
                _slotIcon[i].sprite = icon;
                _slotIcon[i].enabled = icon != null;
                _slotIcon[i].color = ok ? Color.white : new Color(1f, 1f, 1f, 0.45f);
                _slotName[i].color = ok ? (selected ? HudKit.Cream : HudKit.Muted) : new Color(HudKit.Warn.r, HudKit.Warn.g, HudKit.Warn.b, selected ? 1f : 0.8f);
                _slotCount[i].text = BuildHud.Counts[i] >= 99 ? "" : "x" + BuildHud.Counts[i]; // plenty: no number to read
                _slotCount[i].color = ok ? HudKit.Muted : HudKit.Warn;
            }

            _title.text = BuildHud.Title ?? string.Empty;
            _blurb.text = BuildHud.Blurb ?? string.Empty;
            _sb.Length = 0;
            for (int c = 0; c < BuildHud.CostCount; c++)
            {
                BuildHud.CostLine line = BuildHud.Cost[c];
                ItemDef def = ItemByName(line.Item);
                if (c > 0) _sb.Append("     ");
                _sb.Append("<color=").Append(line.Have >= line.Need ? "#F4EEDC" : "#FF6B5A").Append('>').Append(line.Need).Append(" x ").Append(def != null ? def.Name : line.Item)
                   .Append("</color> <color=#8C96A8>(").Append(line.Have).Append(" on board)</color>");
            }

            _cost.text = _sb.ToString();
            bool good = BuildHud.MaterialNote == null && BuildHud.Valid;
            string why = BuildHud.MaterialNote ?? BuildHud.Status;
            _status.text = good ? (string.IsNullOrEmpty(why) ? "Click to place" : "Click to place  ·  " + why) : why ?? "Can't place here";
            _statusBack.color = good ? HudKit.Good : HudKit.Warn;
            _shownProgress = -2f;
        }
    }
}
