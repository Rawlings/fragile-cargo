using System.Text;
using FragileCargo.Core.Items;
using UnityEngine;
using UnityEngine.UI;

namespace FragileCargo.UI
{
    /// <summary>
    /// The supplies card (I): the building materials the bus is carrying, icon and count, nothing else. Building takes them straight from here, so there is
    /// nothing to click, move or drop. Opened by <see cref="InventoryHub.PanelRequested"/>.
    /// </summary>
    public sealed class InventoryPanel : MonoBehaviour
    {
        private const float Cell = 132f, CellH = 146f, Gap = 10f, Pad = 26f, Head = 92f;
        private const int Cols = 5, MaxCells = 20;

        private sealed class Tile
        {
            public RectTransform Rect;
            public Image Icon;
            public Text Name, Count;
        }

        private Canvas _canvas;
        private RectTransform _card;
        private Text _empty;
        private readonly Tile[] _tiles = new Tile[MaxCells];
        private bool _open, _dirty = true;
        private readonly StringBuilder _sb = new StringBuilder(8);

        public bool IsOpen => _open;

        private void Awake() => Build();

        private void OnEnable()
        {
            InventoryHub.PanelRequested.Subscribe(OnPanel);
            InventoryHub.Vehicle.Changed += MarkDirty;
        }

        private void OnDisable()
        {
            InventoryHub.PanelRequested.Unsubscribe(OnPanel);
            InventoryHub.Vehicle.Changed -= MarkDirty;
        }

        private void MarkDirty() => _dirty = true;

        private void OnPanel(bool open)
        {
            _open = open;
            _card.parent.gameObject.SetActive(open);
            _dirty = true;
        }

        private static readonly Color CardFill = new Color(0.06f, 0.07f, 0.09f, 1f);
        private static readonly Color TileFill = new Color(0.16f, 0.19f, 0.25f, 1f);

        private void Build()
        {
            if (_card != null) return;
            _canvas = HudKit.MakeCanvas("InventoryCanvas", transform, 20);
            RectTransform root = _canvas.GetComponent<RectTransform>();
            Image dim = HudKit.Fill(root, "Dim", new Color(0f, 0f, 0f, 0.45f), null);
            dim.raycastTarget = false;
            _card = HudKit.Card(dim.rectTransform, "Panel", new Vector2(Cols * (Cell + Gap) - Gap + 2f * Pad, 300f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, CardFill);
            var tl = new Vector2(0f, 1f);
            HudKit.LabelAt(_card, HudKit.Heading + 6, TextAnchor.MiddleLeft, tl, tl, new Vector2(Pad, -18f), new Vector2(420f, 40f), HudKit.Cream, true).text = "Supplies";
            HudKit.LabelAt(_card, HudKit.Body, TextAnchor.MiddleLeft, tl, tl, new Vector2(Pad, -56f), new Vector2(620f, 26f), HudKit.Muted).text = "On board the bus. Press B to build with them.";
            _empty = HudKit.LabelAt(_card, HudKit.Body, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -30f), new Vector2(500f, 60f), HudKit.Muted);
            _empty.text = "No building materials.\nPick some up with E.";

            for (int i = 0; i < MaxCells; i++)
            {
                var t = new Tile();
                t.Rect = HudKit.Rect(_card, "Tile" + i, new Vector2(Cell, CellH), tl, tl, new Vector2(Pad + i % Cols * (Cell + Gap), -(Head + i / Cols * (CellH + Gap))));
                HudKit.Fill(t.Rect, "Back", TileFill, HudKit.RoundSmall);
                RectTransform icon = HudKit.Rect(t.Rect, "Icon", new Vector2(92f, 92f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -8f));
                t.Icon = icon.gameObject.AddComponent<Image>();
                t.Icon.preserveAspect = true;
                t.Icon.raycastTarget = false;
                t.Count = HudKit.LabelAt(t.Rect, HudKit.Heading, TextAnchor.MiddleRight, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-10f, -6f), new Vector2(80f, 30f), HudKit.Cream, true);
                t.Name = HudKit.LabelAt(t.Rect, HudKit.Body, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 10f), new Vector2(Cell - 8f, 26f), HudKit.Cream, true);
                _tiles[i] = t;
            }

            dim.gameObject.SetActive(false);
        }

        private void Update()
        {
            if (!_open) return;
            InventoryHub.PointerLeftDown = InventoryHub.PointerRightDown = false; // nothing to click
            if (_dirty) Refresh();
        }

        private void Refresh()
        {
            _dirty = false;
            Inventory inv = InventoryHub.Vehicle;
            int shown = 0;
            var items = ItemCatalog.Items;
            for (int i = 0; i < items.Count && shown < MaxCells; i++)
            {
                ItemDef def = items[i];
                if (def.Category != ItemCategory.Material) continue;
                int count = inv.Count(def.Id);
                if (count <= 0) continue;
                Tile t = _tiles[shown++];
                t.Rect.gameObject.SetActive(true);
                t.Icon.sprite = InventoryIcons.Get(def.Id);
                t.Name.text = def.Name;
                _sb.Length = 0;
                t.Count.text = _sb.Append(count).ToString();
            }

            for (int i = shown; i < MaxCells; i++) _tiles[i].Rect.gameObject.SetActive(false);
            _empty.gameObject.SetActive(shown == 0);
            int rows = Mathf.Max(1, (shown + Cols - 1) / Cols);
            _card.sizeDelta = new Vector2(_card.sizeDelta.x, Head + rows * (CellH + Gap) - Gap + Pad);
        }
    }
}
