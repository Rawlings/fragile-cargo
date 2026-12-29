using FragileCargo.Core.Campaign;
using FragileCargo.Core.Events;
using FragileCargo.Core.UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace FragileCargo.UI
{
    /// <summary>
    /// The campaign ending: a calm "Delivered" card after the last level (per-level cargo condition and time, totals, one dry remark), then Play again
    /// (host only) / Back to title. Self-booting and persistent (it outlives the scene swap of a level change). No timer, no fail state, no flags: it only
    /// reacts to <see cref="CampaignEvents.Completed"/> and answers with <see cref="CampaignEvents.EndChosen"/>. Input reuses the results-menu routing
    /// (<see cref="MenuState.ResultsOpen"/>, <see cref="HudEvents.MenuInput"/>, <see cref="HudEvents.MenuPointerMoved"/>).
    /// </summary>
    public sealed class EndScreen : MonoBehaviour
    {
        private static EndScreen _instance;
        private GameObject _root;
        private RectTransform _card;
        private CanvasGroup _group;
        private Text _title, _sub, _remark;
        private Transform _rows;
        private MenuList _list;
        private bool _host;
        private float _shownAt = -1f;

        public static bool Visible => _instance != null && _instance._root != null && _instance._root.activeSelf;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Boot()
        {
            _instance = null;
            var go = new GameObject("EndScreen");
            DontDestroyOnLoad(go);
            go.AddComponent<EndScreen>();
        }

        private void Awake() { _instance = this; Build(); }

        private void OnEnable()
        {
            CampaignEvents.Completed.Subscribe(OnCompleted);
            HudEvents.LevelLoading.Subscribe(OnLoading);
            HudEvents.MenuInput.Subscribe(OnNav);
            HudEvents.MenuPointerMoved.Subscribe(OnPointer);
            SceneManager.sceneLoaded += OnScene;
        }

        private void OnDisable()
        {
            CampaignEvents.Completed.Unsubscribe(OnCompleted);
            HudEvents.LevelLoading.Unsubscribe(OnLoading);
            HudEvents.MenuInput.Unsubscribe(OnNav);
            HudEvents.MenuPointerMoved.Unsubscribe(OnPointer);
            SceneManager.sceneLoaded -= OnScene;
            Hide();
        }

        private void OnScene(Scene s, LoadSceneMode m) => Hide();

        private void OnLoading(bool loading) { if (loading) Hide(); }

        private void Hide()
        {
            if (_root != null) _root.SetActive(false);
            if (_instance == this) MenuState.ResultsOpen = false;
            _shownAt = -1f;
        }

        private void Update()
        {
            if (_shownAt < 0f || _card == null) return;
            float t = Mathf.Clamp01((Time.unscaledTime - _shownAt) / 0.9f); // a slow, quiet fade: this is the payoff
            _group.alpha = t * t * (3f - 2f * t);
            if (t >= 1f) _shownAt = -1f;
        }

        private void Build()
        {
            if (_root != null) return;
            Canvas canvas = HudKit.MakeCanvas("EndCanvas", transform, 30);
            _root = canvas.gameObject;
            HudKit.Fill(canvas.transform, "Dim", new Color(0.02f, 0.025f, 0.03f, 0.72f), null);
            _card = HudKit.Card(canvas.transform, "Card", new Vector2(720f, 760f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, HudKit.PanelDeep);
            _group = _card.gameObject.AddComponent<CanvasGroup>();
            _title = HudKit.LabelAt(_card, HudKit.Title + 14, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -34f), new Vector2(620f, 80f), HudKit.Good, true);
            _sub = HudKit.LabelAt(_card, 26, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -116f), new Vector2(620f, 40f), HudKit.Muted, false);
            HudKit.AccentRule(_card, -164f, 96f);
            _rows = HudKit.Rect(_card, "Rows", new Vector2(600f, 330f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -182f));
            _remark = HudKit.LabelAt(_card, 24, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -536f), new Vector2(620f, 36f), HudKit.Faint, false);
            _list = new MenuList(_card, 2, 540f, 590f);
            _root.SetActive(false);
        }

        private void OnCompleted(CampaignSummary summary)
        {
            Build();
            _host = summary.IsHost;
            _title.text = EndingText.Headline(summary.Stats);
            _sub.text = EndingText.Subline(summary.Stats);
            _remark.text = EndingText.Remark(summary.Stats);
            FillRows(summary.Stats);
            if (_host) _list.Set("Play again", "Back to title");
            else _list.Set("Back to title"); // clients cannot start a new campaign; the host chooses
            _list.Select(0);
            _group.alpha = 0f;
            _shownAt = Time.unscaledTime;
            _root.SetActive(true);
            MenuState.ResultsOpen = true;
            MenuState.ResultsQuitSelected = false;
            Debug.Log("[CAMPAIGN] end screen: " + _sub.text + " | " + string.Join(" | ", System.Array.ConvertAll(EndingText.TotalRows(summary.Stats).ToArray(), r => r[0] + " " + r[1])));
        }

        private void FillRows(CampaignStats stats)
        {
            for (int i = _rows.childCount - 1; i >= 0; i--) Destroy(_rows.GetChild(i).gameObject);
            var all = EndingText.LevelRows(stats);
            int levelRows = all.Count;
            all.AddRange(EndingText.TotalRows(stats));
            float y = 0f;
            for (int i = 0; i < all.Count; i++)
            {
                if (i == levelRows && levelRows > 0) y -= 18f; // a gap between the per-level rows and the totals
                RectTransform row = HudKit.Rect(_rows, "Row", new Vector2(600f, 40f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y));
                if (i % 2 == 0) HudKit.Fill(row, "Band", new Color(1f, 1f, 1f, 0.045f), HudKit.RoundSmall).rectTransform.offsetMin = Vector2.zero;
                HudKit.LabelAt(row, 24, TextAnchor.MiddleLeft, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(16f, 0f), new Vector2(380f, 40f), i < levelRows ? HudKit.Cream : HudKit.Muted, false).text = all[i][0];
                HudKit.LabelAt(row, 26, TextAnchor.MiddleRight, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-16f, 0f), new Vector2(240f, 40f), HudKit.Cream, true).text = all[i][1];
                y -= 44f;
            }
        }

        private void OnNav(MenuNav nav)
        {
            if (!Visible) return;
            if (nav == MenuNav.Up) _list.Move(-1);
            else if (nav == MenuNav.Down) _list.Move(1);
            else if (nav == MenuNav.Confirm) Choose(_list.Selected);
        }

        private void OnPointer(MenuPointer p)
        {
            if (!Visible) return;
            int hit = _list.HitTest(p.Position);
            if (hit < 0) return;
            _list.Select(hit);
            if (p.Pressed) Choose(hit);
        }

        private void Choose(int row)
        {
            bool again = _host && row == 0;
            Debug.Log("[CAMPAIGN] end screen choice: " + (again ? "play again" : "back to title"));
            CampaignEvents.EndChosen.Raise(again ? EndChoice.PlayAgain : EndChoice.Title);
        }
    }
}
