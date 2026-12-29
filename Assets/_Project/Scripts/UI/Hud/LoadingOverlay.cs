using FragileCargo.Core.Campaign;
using FragileCargo.Core.Events;
using FragileCargo.Core.UI;
using UnityEngine;
using UnityEngine.UI;

namespace FragileCargo.UI
{
    /// <summary>
    /// Level-change curtain. Survives scene loads (DontDestroyOnLoad, self-booting): fades to black on <c>HudEvents.LevelLoading(true)</c>, shows
    /// "Next level loading...", stays black through the scene swap and the rig/props settling, and fades back in on <c>LevelLoading(false)</c>.
    /// Unscaled time; never blocks input. A watchdog drops it after <see cref="MaxHold"/> s so a failed load can never leave a black screen.
    /// </summary>
    public sealed class LoadingOverlay : MonoBehaviour
    {
        private const float FadeOut = 0.5f, FadeIn = 0.8f, MaxHold = 40f;

        private static LoadingOverlay _instance;
        private CanvasGroup _group;
        private Text _label, _summary;
        private float _target, _since;
        private bool _active;

        /// <summary>0..1 current opacity (tests/diagnostics).</summary>
        public static float Alpha => _instance != null && _instance._group != null ? _instance._group.alpha : 0f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Boot()
        {
            _instance = null;
            var go = new GameObject("LoadingOverlay");
            DontDestroyOnLoad(go);
            go.AddComponent<LoadingOverlay>();
        }

        private void Awake()
        {
            _instance = this;
            Canvas canvas = HudKit.MakeCanvas("LoadingCanvas", transform, 200);
            _group = canvas.gameObject.AddComponent<CanvasGroup>();
            _group.blocksRaycasts = false;
            _group.interactable = false;
            Image black = HudKit.Fill(canvas.transform, "Black", new Color(0.03f, 0.035f, 0.045f, 1f), null);
            black.raycastTarget = false;
            _label = HudKit.LabelAt(canvas.transform, HudKit.Heading + 6, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900f, 60f), HudKit.Cream, true);
            _label.text = "Next level loading...";
            // the previous level's result, one quiet line under the label (set by CampaignEvents.LevelDelivered just before the curtain drops)
            _summary = HudKit.LabelAt(canvas.transform, HudKit.Heading - 2, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -56f), new Vector2(1100f, 50f), HudKit.Muted, false);
            _summary.text = "";
            _group.alpha = 0f;
            canvas.gameObject.SetActive(false);
        }

        private void OnEnable() { HudEvents.LevelLoading.Subscribe(OnLoading); CampaignEvents.LevelDelivered.Subscribe(OnDelivered); }

        private void OnDisable() { HudEvents.LevelLoading.Unsubscribe(OnLoading); CampaignEvents.LevelDelivered.Unsubscribe(OnDelivered); }

        private void OnDelivered(LevelRecord record) { if (_summary != null) _summary.text = EndingText.LevelLine(record); }

        private void OnLoading(bool loading)
        {
            _target = loading ? 1f : 0f;
            _since = Time.unscaledTime;
            if (loading) { _active = true; _group.gameObject.SetActive(true); }
        }

        private void Update()
        {
            if (!_active) return;
            if (_target > 0f && Time.unscaledTime - _since > MaxHold) _target = 0f; // watchdog
            float rate = _target > _group.alpha ? 1f / FadeOut : 1f / FadeIn;
            _group.alpha = Mathf.MoveTowards(_group.alpha, _target, Time.unscaledDeltaTime * rate);
            if (_target <= 0f && _group.alpha <= 0f) { _active = false; _group.gameObject.SetActive(false); if (_summary != null) _summary.text = ""; } // the level line is cleared once the curtain is fully gone
        }
    }
}
