using FragileCargo.Core.Items;
using FragileCargo.Core.UI;
using UnityEngine;

namespace FragileCargo.UI
{
    /// <summary>
    /// Puts an ambient HUD canvas (cargo value, minimap, hints, toasts, prompts) to sleep while a full panel owns the screen: title, results, pause, graphics,
    /// inventory, big map or the held controls sheet. One primary focus at a time; the ambient layer fades back in when the panel closes. Add it through
    /// <see cref="HudKit.MakeAmbientCanvas"/>; any new ambient widget (e.g. pickup prompts) gets this for free.
    /// </summary>
    public sealed class AmbientFade : MonoBehaviour
    {
        private const float Speed = 7f;
        private static bool _paused, _controls, _panel;
        private CanvasGroup _group;

        /// <summary>True while a full-screen panel is up.</summary>
        public static bool Modal => _paused || _controls || _panel || MenuState.Any || MapEvents.IsOpen;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => _paused = _controls = _panel = false;

        private void Awake() => _group = GetComponent<CanvasGroup>() ?? gameObject.AddComponent<CanvasGroup>();

        private void OnEnable()
        {
            HudEvents.Paused.Subscribe(OnPaused);
            HudEvents.ControlsHeld.Subscribe(OnControls);
            InventoryHub.PanelRequested.Subscribe(OnPanel);
        }

        private void OnDisable()
        {
            HudEvents.Paused.Unsubscribe(OnPaused);
            HudEvents.ControlsHeld.Unsubscribe(OnControls);
            InventoryHub.PanelRequested.Unsubscribe(OnPanel);
        }

        private static void OnPaused(bool v) => _paused = v;

        private static void OnControls(bool v) => _controls = v;

        private static void OnPanel(bool v) => _panel = v;

        private void Update()
        {
            if (_group == null) return;
            float target = Modal ? 0f : 1f;
            // title / results screens own the whole frame: cut the ambient HUD at once so no card or chip ghosts through the panel
            _group.alpha = MenuState.Any && target == 0f ? 0f : Mathf.MoveTowards(_group.alpha, target, Speed * Time.unscaledDeltaTime);
        }
    }
}
