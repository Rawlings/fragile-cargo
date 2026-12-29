using FragileCargo.Core.Events;
using UnityEngine;
using UnityEngine.UI;

namespace FragileCargo.UI
{
    /// <summary>
    /// Restart feedback: "Play again" teleports the whole rig back in one frame, so cover that cut with a short curtain
    /// that names where the team now is and fades away. Unscaled time; never blocks input.
    /// </summary>
    public sealed class ScreenCurtain : MonoBehaviour
    {
        private const float Hold = 0.55f, Fade = 0.7f;

        private GameObject _root;
        private CanvasGroup _group;
        private float _since = -1f;

        private void Awake()
        {
            Canvas canvas = HudKit.MakeCanvas("CurtainCanvas", transform, 25);
            _root = canvas.gameObject;
            _group = _root.AddComponent<CanvasGroup>();
            _group.blocksRaycasts = false;
            Image black = HudKit.Fill(canvas.transform, "Black", new Color(0.03f, 0.035f, 0.045f, 1f), null);
            black.raycastTarget = false;
            Text text = HudKit.LabelAt(canvas.transform, HudKit.Heading + 6, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900f, 60f), HudKit.Cream, true);
            text.text = "Back to base camp";
            _root.SetActive(false);
        }

        private void OnEnable() => RunEvents.Restarted.Subscribe(OnRestarted);

        private void OnDisable() => RunEvents.Restarted.Unsubscribe(OnRestarted);

        private void OnRestarted(int run)
        {
            _since = Time.unscaledTime;
            _group.alpha = 1f;
            _root.SetActive(true);
        }

        private void Update()
        {
            if (_since < 0f) return;
            float t = (Time.unscaledTime - _since - Hold) / Fade;
            _group.alpha = 1f - Mathf.Clamp01(t);
            if (t < 1f) return;
            _since = -1f;
            _root.SetActive(false);
        }
    }
}
