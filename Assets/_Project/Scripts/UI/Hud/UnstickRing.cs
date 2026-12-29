using FragileCargo.Core.Events;
using FragileCargo.Core.UI;
using UnityEngine;
using UnityEngine.UI;

namespace FragileCargo.UI
{
    /// <summary>
    /// Radial hold-progress ring in the middle of the lower screen while the unstick key is held (<see cref="UnstickEvents.Progress"/>, raised by the Game
    /// layer from GameInput), plus the host's verdict as a toast. <c>-showunstickring [fromSeconds]</c> fakes a hold for 8 s (scripted screenshots).
    /// </summary>
    public sealed class UnstickRing : MonoBehaviour
    {
        private RectTransform _root;
        private Image _fill;
        private Text _label;
        private float _showAt = -1f, _started;

        private void Awake()
        {
            _started = Time.realtimeSinceStartup;
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i].ToLowerInvariant() != "-showunstickring") continue;
                _showAt = 12f;
                if (i + 1 < args.Length && float.TryParse(args[i + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v)) _showAt = v;
            }

            Build();
        }

        private void OnEnable()
        {
            UnstickEvents.Progress.Subscribe(OnProgress);
            UnstickEvents.Result.Subscribe(OnResult);
        }

        private void OnDisable()
        {
            UnstickEvents.Progress.Unsubscribe(OnProgress);
            UnstickEvents.Result.Unsubscribe(OnResult);
        }

        private void Build()
        {
            if (_root != null) return;
            Canvas canvas = HudKit.MakeCanvas("UnstickCanvas", transform, 9);
            _root = HudKit.Rect(canvas.transform, "UnstickRing", new Vector2(120f, 120f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, 250f));
            Image back = HudKit.Fill(_root, "Back", HudKit.PanelDeep, HudKit.Circle);
            back.type = Image.Type.Simple;
            Image track = HudKit.Fill(_root, "Track", HudKit.Track, HudKit.CircleRing);
            track.type = Image.Type.Simple;
            _fill = HudKit.Fill(_root, "Fill", HudKit.Accent, HudKit.CircleRing);
            _fill.type = Image.Type.Filled;
            _fill.fillMethod = Image.FillMethod.Radial360;
            _fill.fillOrigin = (int)Image.Origin360.Top;
            _fill.fillClockwise = true;
            _fill.fillAmount = 0f;
            _label = HudKit.Label(_root, HudKit.Small, TextAnchor.MiddleCenter, HudKit.Cream, true);
            _label.text = "UNSTICK";
            _root.gameObject.SetActive(false);
        }

        private void OnProgress(float progress)
        {
            Build();
            bool show = progress > 0.001f;
            if (_root.gameObject.activeSelf != show) _root.gameObject.SetActive(show);
            _fill.fillAmount = Mathf.Clamp01(progress);
        }

        private static void OnResult(UnstickKind kind)
        {
            switch (kind)
            {
                case UnstickKind.Rig: HudEvents.Toast.Raise(new HudToast("Back on the track", ToastTone.Good)); break;
                case UnstickKind.Player: HudEvents.Toast.Raise(new HudToast("Unstuck: back at the car", ToastTone.Good)); break;
                case UnstickKind.Cooldown: HudEvents.Toast.Raise(new HudToast("Unstick is cooling down", ToastTone.Warn)); break;
            }
        }

        private void Update()
        {
            if (_showAt < 0f) return;
            float t = Time.realtimeSinceStartup - _started - _showAt;
            if (t < 0f || t > 8f) return;
            OnProgress(0.1f + Mathf.Clamp01(t / 4f) * 0.8f);
        }
    }

    /// <summary>A subtle toast when the team passes an invisible checkpoint ("Checkpoint 12 / 36").</summary>
    public sealed class CheckpointToasts : MonoBehaviour
    {
        private void OnEnable() => CheckpointEvents.Reached.Subscribe(OnReached);

        private void OnDisable() => CheckpointEvents.Reached.Unsubscribe(OnReached);

        // Owner: no checkpoint popups (checkpoints are invisible recovery points, not a score); the event still drives the tracker and the minimap.
        private static void OnReached(CheckpointInfo info) { }
    }
}
