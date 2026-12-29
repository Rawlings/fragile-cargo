using FragileCargo.Core.UI;
using UnityEngine;

namespace FragileCargo.UI
{
    /// <summary>
    /// Floating "[E] Enter car" prompts over interactables registered in <see cref="InteractionPrompts"/>. Up to <see cref="Slots"/> pills,
    /// nearest first, each fading in/out; pills are pooled and only re-laid out when their strings change. One projection per visible prompt per frame.
    /// </summary>
    public sealed class WorldPrompts : MonoBehaviour
    {
        private const int Slots = 3;
        private const float MaxDistance = 18f, InfoMaxDistance = 32f, FadeSpeed = 8f, LiftPixels = 44f;

        private sealed class Pill
        {
            public RectTransform Root;
            public CanvasGroup Group;
            public KeyHintRow Row;
            public float Alpha;
        }

        private readonly Pill[] _pills = new Pill[Slots];
        private readonly float[] _distance = new float[Slots];
        private Canvas _canvas;
        private Camera _camera;

        public int ActiveCount { get; private set; }

        private void Awake() => Build();

        public void Build()
        {
            if (_canvas != null) return;
            _canvas = HudKit.MakeAmbientCanvas("WorldPromptCanvas", transform, 4);
            for (int i = 0; i < Slots; i++)
            {
                var pill = new Pill();
                pill.Root = HudKit.Card(_canvas.transform, "Prompt", new Vector2(200f, 52f), Vector2.zero, new Vector2(0.5f, 0f), Vector2.zero, new Color(0.05f, 0.06f, 0.08f, 0.93f));
                pill.Group = pill.Root.gameObject.AddComponent<CanvasGroup>();
                pill.Row = new KeyHintRow(pill.Root, HudKit.Body);
                pill.Row.Root.anchoredPosition = new Vector2(16f, 0f);
                pill.Group.alpha = 0f;
                pill.Root.gameObject.SetActive(false);
                _pills[i] = pill;
            }
        }

        private void LateUpdate()
        {
            if (_camera == null || !_camera.isActiveAndEnabled) _camera = Camera.main;
            int used = 0;
            if (_camera != null)
            {
                float scale = Mathf.Max(0.01f, _canvas.scaleFactor);
                int count = InteractionPrompts.Count;
                for (int i = 0; i < count; i++)
                {
                    IInteractionPrompt prompt = InteractionPrompts.At(i);
                    if (!prompt.PromptActive) continue;
                    Vector3 world = prompt.PromptPosition;
                    float distance = Vector3.Distance(_camera.transform.position, world);
                    // key-less pills are information ('Gate opening . 14 s') read from the driving camera ~10 m behind the rig, so they carry further than the 'press E' pills
                    if (distance > (string.IsNullOrEmpty(prompt.PromptKey) ? InfoMaxDistance : MaxDistance)) continue;
                    Vector3 screen = _camera.WorldToScreenPoint(world);
                    if (screen.z <= 0f) continue;

                    // keep the Slots nearest: insert by distance
                    int slot = used < Slots ? used : -1;
                    if (slot < 0)
                    {
                        float worst = -1f;
                        for (int s = 0; s < Slots; s++) if (_distance[s] > worst) { worst = _distance[s]; slot = s; }
                        if (distance >= worst) continue;
                    }
                    else used++;

                    _distance[slot] = distance;
                    Pill pill = _pills[slot];
                    pill.Row.Set(prompt.PromptKey, prompt.PromptVerb, prompt.PromptTarget);
                    pill.Root.sizeDelta = new Vector2(pill.Row.Width + 36f, 52f);
                    float half = pill.Root.sizeDelta.x * 0.5f + 12f, canvasWidth = Screen.width / scale;
                    pill.Root.anchoredPosition = new Vector2(Mathf.Clamp(screen.x / scale, half, Mathf.Max(half, canvasWidth - half)), screen.y / scale + LiftPixels);
                    pill.Alpha = Mathf.MoveTowards(pill.Alpha, 1f, FadeSpeed * Time.unscaledDeltaTime);
                    pill.Group.alpha = HudKit.EaseOut(pill.Alpha);
                    pill.Root.localScale = Vector3.one * (0.94f + 0.06f * HudKit.EaseOut(pill.Alpha));
                    if (!pill.Root.gameObject.activeSelf) pill.Root.gameObject.SetActive(true);
                }
            }

            ActiveCount = used;
            for (int s = used; s < Slots; s++)
            {
                Pill pill = _pills[s];
                if (!pill.Root.gameObject.activeSelf) continue;
                pill.Alpha = Mathf.MoveTowards(pill.Alpha, 0f, FadeSpeed * Time.unscaledDeltaTime);
                pill.Group.alpha = pill.Alpha;
                if (pill.Alpha <= 0f) pill.Root.gameObject.SetActive(false);
            }
        }
    }
}
