using FragileCargo.Core.Events;
using FragileCargo.Core.UI;
using UnityEngine;
using UnityEngine.UI;

namespace FragileCargo.UI
{
    /// <summary>Pure text/grade rules so they are testable without a canvas.</summary>
    public static class ResultsMath
    {
        [global::UnityEngine.RuntimeInitializeOnLoadMethod(global::UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            PackagesDelivered = -1;
        }

        /// <summary>Letter grade for a delivered crate by the fraction of integrity left. A destroyed or undelivered crate is "F".</summary>
        public static string Grade(bool delivered, float integrityFraction)
        {
            if (!delivered || float.IsNaN(integrityFraction)) return "F";
            if (integrityFraction >= 0.9f) return "S";
            if (integrityFraction >= 0.7f) return "A";
            if (integrityFraction >= 0.5f) return "B";
            if (integrityFraction >= 0.25f) return "C";
            return "D";
        }

        public static string Title(RunResult result) => "DELIVERED";

        public static string FormatTime(float seconds)
        {
            if (float.IsNaN(seconds) || seconds < 0f) seconds = 0f;
            int total = Mathf.FloorToInt(seconds);
            return total >= 3600 ? string.Format("{0}:{1:00}:{2:00}", total / 3600, total / 60 % 60, total % 60) : string.Format("{0}:{1:00}", total / 60, total % 60);
        }

        /// <summary>Packages on the trailer when the run ended (kept by <see cref="ResultsScreen"/> from <see cref="PackageEvents.Changed"/>); -1 = unknown.</summary>
        public static int PackagesDelivered = -1;

        /// <summary>Label/value pairs for the results card rows.</summary>
        public static string[][] Rows(RunResult result)
        {
            float fraction = IntegrityMath.Fraction(result.Integrity, result.MaxIntegrity);
            var rows = new System.Collections.Generic.List<string[]>
            {
                new[] { "Payout", "$" + result.Payout },
                new[] { "Cargo condition", string.Format("{0:0}%", fraction * 100f) },
                new[] { "Damage taken", string.Format("{0:0}%", (1f - fraction) * 100f) },
            };
            if (PackagesDelivered >= 0) rows.Add(new[] { "Packages", PackagesDelivered + " / " + FragileCargo.Core.Level.PickupTuning.Total });
            rows.Add(new[] { "Time", FormatTime(result.Seconds) });
            return rows.ToArray();
        }

        public static string Summary(RunResult result)
        {
            float fraction = IntegrityMath.Fraction(result.Integrity, result.MaxIntegrity);
            string packages = PackagesDelivered >= 0 ? string.Format("\nPackages {0}/{1}", PackagesDelivered, FragileCargo.Core.Level.PickupTuning.Total) : string.Empty;
            return string.Format("Payout ${0}\nCargo condition {1:0}%\nDamage taken {2:0}%{3}\nTime {4}", result.Payout, fraction * 100f, (1f - fraction) * 100f, packages, FormatTime(result.Seconds));
        }
    }

    /// <summary>Results overlay (uGUI). Hidden until <see cref="RunEvents.Finished"/> fires; builds its own canvas in the shared HUD style.</summary>
    public sealed class ResultsScreen : MonoBehaviour
    {
        [global::UnityEngine.RuntimeInitializeOnLoadMethod(global::UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            RestartKey = "Enter";
        }

        /// <summary>Key label on the "play again" hint; the composition root sets it from GameInput before the first build.</summary>
        public static string RestartKey = "Enter";

        private GameObject _root;
        private Text _title;
        private Text _body;
        private MenuList _list;
        private RectTransform _card;
        private CanvasGroup _group;
        private Text _grade;
        private Image _gradeDisc;
        private Transform _rowsHost;
        private float _shownAt = -1f;

        public bool Visible => _root != null && _root.activeSelf;
        public string TitleText => _title != null ? _title.text : "";
        public string BodyText => _body != null ? _body.text : "";

        private void Awake() => Build();

        private void Update()
        {
            if (_shownAt < 0f || _card == null) return;
            float t = Mathf.Clamp01((Time.unscaledTime - _shownAt) / 0.28f);
            float e = 1f - (1f - t) * (1f - t);
            _group.alpha = e;
            _card.localScale = Vector3.one * Mathf.Lerp(0.94f, 1f, e);
            if (t >= 1f) _shownAt = -1f;
        }

        private void OnEnable()
        {
            RunEvents.Finished.Subscribe(OnFinished);
            RunEvents.Restarted.Subscribe(OnRestarted);
            CampaignEvents.Completed.Subscribe(OnCampaignDone);
            PackageEvents.Changed.Subscribe(OnPackages);
            HudEvents.MenuInput.Subscribe(OnNav);
            HudEvents.MenuPointerMoved.Subscribe(OnPointer);
        }

        private void OnDisable()
        {
            HudEvents.MenuInput.Unsubscribe(OnNav);
            HudEvents.MenuPointerMoved.Unsubscribe(OnPointer);
            MenuState.ResultsOpen = false;
            RunEvents.Finished.Unsubscribe(OnFinished);
            RunEvents.Restarted.Unsubscribe(OnRestarted);
            CampaignEvents.Completed.Unsubscribe(OnCampaignDone);
            PackageEvents.Changed.Unsubscribe(OnPackages);
        }

        private static void OnPackages(PackageProgress p) => ResultsMath.PackagesDelivered = p.Count;

        /// <summary>The campaign ending takes over from the per-run card (two menus must never answer the same Enter).</summary>
        private void OnCampaignDone(CampaignSummary _)
        {
            if (_root != null) _root.SetActive(false);
        }

        private void OnRestarted(int runNumber)
        {
            if (_root != null) _root.SetActive(false);
            MenuState.ResultsOpen = false;
            MenuState.ResultsQuitSelected = false;
        }

        private void OnNav(MenuNav nav)
        {
            if (!Visible) return;
            if (nav == MenuNav.Up) _list.Move(-1);
            else if (nav == MenuNav.Down) _list.Move(1);
            else if (nav == MenuNav.Confirm) Choose(_list.Selected);
            MenuState.ResultsQuitSelected = _list.Selected == 1;
        }

        private void OnPointer(MenuPointer p)
        {
            if (!Visible) return;
            int hit = _list.HitTest(p.Position);
            if (hit < 0) return;
            _list.Select(hit);
            MenuState.ResultsQuitSelected = hit == 1;
            if (p.Pressed) Choose(hit);
        }

        private static void Choose(int row) => HudEvents.ResultsChosen.Raise(row == 0 ? ResultsChoice.PlayAgain : ResultsChoice.Quit);

        public void OnEnable_ForTests() => OnEnable();

        public void OnDisable_ForTests() => OnDisable();

        public void Build()
        {
            if (_root != null) return;
            Canvas canvas = HudKit.MakeCanvas("ResultsCanvas", transform, 15);
            _root = canvas.gameObject;
            HudKit.Fill(canvas.transform, "Dim", new Color(0f, 0f, 0f, 0.5f), null);
            RectTransform card = HudKit.Card(canvas.transform, "Card", new Vector2(680f, 560f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, HudKit.PanelDeep);
            _card = card;
            _group = card.gameObject.AddComponent<CanvasGroup>();
            _title = HudKit.LabelAt(card, HudKit.Title + 10, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-40f, -34f), new Vector2(520f, 70f), HudKit.Cream, true);
            HudKit.AccentRule(card, -108f, 96f).rectTransform.anchoredPosition = new Vector2(-40f, -108f);
            _gradeDisc = HudKit.Fill(card, "GradeDisc", new Color(1f, 1f, 1f, 0.08f), null);
            RectTransform disc = _gradeDisc.rectTransform;
            disc.anchorMin = disc.anchorMax = new Vector2(1f, 1f);
            disc.pivot = new Vector2(1f, 1f);
            disc.sizeDelta = new Vector2(84f, 84f);
            disc.anchoredPosition = new Vector2(-34f, -28f);
            _gradeDisc.sprite = HudKit.Circle;
            _grade = HudKit.LabelAt(disc, 52, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(84f, 84f), HudKit.Cream, true);
            _rowsHost = HudKit.Rect(card, "Rows", new Vector2(540f, 220f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -132f));
            _body = HudKit.LabelAt(card, 30, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -116f), new Vector2(640f, 190f), HudKit.Cream, false);
            _body.enabled = false; // plain-text mirror kept for logs/tests; the rows above are what the player sees
            _list = new MenuList(card, 2, 540f, 392f);
            _list.Set("Play again", "Quit game");
            _list.SetHint(0, RestartKey);
            _list.SetHint(1, "");
            _root.SetActive(false);
        }

        private void BuildRows(RunResult result)
        {
            for (int i = _rowsHost.childCount - 1; i >= 0; i--) Destroy(_rowsHost.GetChild(i).gameObject);
            string[][] rows = ResultsMath.Rows(result);
            for (int i = 0; i < rows.Length; i++)
            {
                float y = -i * 44f;
                RectTransform row = HudKit.Rect(_rowsHost, "Row", new Vector2(540f, 40f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y));
                if (i % 2 == 0)
                {
                    Image band = HudKit.Fill(row, "Band", new Color(1f, 1f, 1f, 0.045f), HudKit.RoundSmall);
                    band.rectTransform.offsetMin = Vector2.zero;
                }

                HudKit.LabelAt(row, 24, TextAnchor.MiddleLeft, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(16f, 0f), new Vector2(300f, 40f), HudKit.Muted, false).text = rows[i][0];
                HudKit.LabelAt(row, 26, TextAnchor.MiddleRight, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-16f, 0f), new Vector2(220f, 40f), i == 0 ? HudKit.Amber : HudKit.Cream, true).text = rows[i][1];
            }
        }

        public void OnFinished(RunResult result)
        {
            Build();
            _title.text = ResultsMath.Title(result);
            _title.color = result.Delivered ? HudKit.Good : HudKit.Warn;
            _body.text = ResultsMath.Summary(result);
            BuildRows(result);
            string grade = ResultsMath.Grade(result.Delivered, IntegrityMath.Fraction(result.Integrity, result.MaxIntegrity));
            _grade.text = grade;
            Color gc = grade == "S" ? HudKit.Amber : grade == "A" || grade == "B" ? HudKit.Good : grade == "F" ? HudKit.Warn : HudKit.Muted;
            _grade.color = gc;
            _gradeDisc.color = new Color(gc.r, gc.g, gc.b, 0.18f);
            _shownAt = Time.unscaledTime;
            _group.alpha = 0f;
            Debug.Log("[DELIVERY] results screen: " + _body.text.Replace("\n", " | "));
            _root.SetActive(true);
            MenuState.ResultsOpen = true;
            MenuState.ResultsQuitSelected = false;
            _list.Select(0);
        }
    }
}
