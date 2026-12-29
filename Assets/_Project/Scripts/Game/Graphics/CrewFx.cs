using FragileCargo.Core;
using FragileCargo.Core.Audio;
using FragileCargo.Core.Events;
using FragileCargo.Networking;
using UnityEngine;

namespace FragileCargo.Game
{
    /// <summary>
    /// Makes crew actions readable on every machine: the horn and shouts carry to everybody nearby, a brace creaks the straps and kicks dust off the
    /// deck, a saved hit chimes, and everyone shoving the bus kicks up dirt with their heels. Presentation only.
    /// </summary>
    public sealed class CrewFx : MonoBehaviour
    {
        private const float HearRange = 70f;
        private static AudioClip _shout;
        private AudioSource _voice;
        private ParticleSystem _dust;
        private Material _mat;
        private Texture2D _tex;
        private Camera _cam;
        private float _nextPushPuff, _nextGrunt, _strapUntil;
        private GameObject _straps;
        private Material _strapMat;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if (Application.isBatchMode && SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            var go = new GameObject("CrewFx");
            DontDestroyOnLoad(go);
            go.AddComponent<CrewFx>();
        }

        private void Awake()
        {
            _voice = gameObject.AddComponent<AudioSource>();
            _voice.playOnAwake = false;
            _voice.spatialBlend = 0.8f;
            _voice.minDistance = 6f;
            _voice.maxDistance = HearRange;
            Shader sh = Resources.Load<Shader>("Shaders/FragileCargoSplash");
            if (sh == null) sh = Shader.Find("Sprites/Default");
            _tex = WaterSplash.Sprite(false);
            _mat = new Material(sh) { name = "CrewDust (runtime)", mainTexture = _tex, renderQueue = 3001 };
            var child = new GameObject("Dust");
            child.transform.SetParent(transform, false);
            _dust = child.AddComponent<ParticleSystem>();
            _dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule m = _dust.main;
            m.loop = false; m.playOnAwake = false;
            m.simulationSpace = ParticleSystemSimulationSpace.World;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 1f);
            m.startColor = new Color(0.82f, 0.68f, 0.52f, 0.75f);
            m.maxParticles = 160;
            ParticleSystem.EmissionModule e = _dust.emission; e.enabled = false;
            ParticleSystem.ShapeModule s = _dust.shape; s.enabled = false;
            var r = child.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = _mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private void OnEnable() => CrewEvents.Cue.Subscribe(OnCue);
        private void OnDisable() => CrewEvents.Cue.Unsubscribe(OnCue);

        private void OnDestroy()
        {
            if (_mat != null) Destroy(_mat);
            if (_tex != null) Destroy(_tex);
            if (_strapMat != null) Destroy(_strapMat);
            if (_straps != null) Destroy(_straps);
        }

        private bool Near(Vector3 at)
        {
            if (_cam == null) _cam = Camera.main;
            return _cam == null || (_cam.transform.position - at).sqrMagnitude < HearRange * HearRange;
        }

        private void OnCue(CrewCue cue)
        {
            if (!Near(cue.Position) && cue.Kind != CrewCueKind.Saved) return;
            switch (cue.Kind)
            {
                case CrewCueKind.Horn:
                    SfxPlayer.Honk();
                    break;
                case CrewCueKind.Shout:
                    if (_shout == null) _shout = Shout();
                    transform.position = cue.Position + Vector3.up * 1.4f;
                    _voice.PlayOneShot(_shout, AudioVolumes.Sfx);
                    break;
                case CrewCueKind.Brace:
                    AudioEvents.Impact.Raise(new ImpactEvent(ImpactKind.CrateCreak, AudioConfig.Active.FullImpact * 0.8f));
                    _strapUntil = Time.unscaledTime + CrewConfig.Active.BraceSeconds;
                    if (PlayerBridge.StashValid) Puff(PlayerBridge.StashDeck, 14, 0.35f, 1.6f);
                    break;
                case CrewCueKind.Saved:
                    AudioEvents.UiBlip.Raise(UiBlipKind.Confirm);
                    break;
            }
        }

        private void Update()
        {
            float now = Time.unscaledTime;
            ShowStraps(now < _strapUntil);
            if (now < _nextPushPuff) return;
            _nextPushPuff = now + 0.22f;
            for (int i = 0; i < CrewView.Count; i++)
            {
                if (!CrewView.TryPusher(i, out Vector3 feet, out Vector3 forward) || !Near(feet)) continue;
                Puff(feet - forward * 0.35f, 3, 0.45f, 0.9f); // heels digging in
                if (now >= _nextGrunt)
                {
                    _nextGrunt = now + 1.4f;
                    AudioEvents.Impact.Raise(new ImpactEvent(ImpactKind.SuspensionThump, AudioConfig.Active.FullImpact * 0.35f));
                }
            }
        }

        // Two bright ratchet straps over the load while somebody holds it, so the driver and the other riders can see the brace.
        private void ShowStraps(bool on)
        {
            Transform deck = on ? CrewView.Deck : null;
            if (deck == null)
            {
                if (_straps != null && _straps.activeSelf) _straps.SetActive(false);
                return;
            }

            if (_straps == null) _straps = BuildStraps();
            if (!_straps.activeSelf) _straps.SetActive(true);
            _straps.transform.SetPositionAndRotation(deck.position, deck.rotation);
        }

        private GameObject BuildStraps()
        {
            var root = new GameObject("BraceStraps");
            DontDestroyOnLoad(root);
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            _strapMat = new Material(lit != null ? lit : Shader.Find("Sprites/Default")) { name = "BraceStrap (runtime)", color = new Color(1f, 0.55f, 0.05f) };
            for (int i = 0; i < 2; i++)
            {
                float z = i == 0 ? -1.1f : 1.1f;
                Band(root.transform, new Vector3(0f, 0.62f, z), new Vector3(3.2f, 0.05f, 0.16f));
                Band(root.transform, new Vector3(-1.6f, 0.31f, z), new Vector3(0.05f, 0.67f, 0.16f));
                Band(root.transform, new Vector3(1.6f, 0.31f, z), new Vector3(0.05f, 0.67f, 0.16f));
            }

            return root;
        }

        private void Band(Transform parent, Vector3 at, Vector3 size)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            DestroyImmediate(go.GetComponent<Collider>()); // art only
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            go.transform.localScale = size;
            go.GetComponent<MeshRenderer>().sharedMaterial = _strapMat;
        }

        private void Puff(Vector3 at, int count, float size, float speed)
        {
            for (int i = 0; i < count; i++)
            {
                Vector2 r = Random.insideUnitCircle;
                _dust.Emit(new ParticleSystem.EmitParams
                {
                    position = at + new Vector3(r.x * 0.25f, 0.1f, r.y * 0.25f),
                    velocity = new Vector3(r.x * speed, Random.Range(0.3f, 0.9f), r.y * speed),
                    startSize = size * Random.Range(0.7f, 1.4f),
                }, 1);
            }
        }

        // A two-syllable "hey-OH": a buzzy voice (harmonics) stepping up in pitch.
        private static AudioClip Shout()
        {
            const int rate = SynthClips.Rate;
            var data = new float[(int)(0.42f * rate)];
            float phase = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)rate;
                bool second = t > 0.16f;
                float local = second ? t - 0.16f : t, len = second ? 0.26f : 0.14f;
                phase += 2f * Mathf.PI * (second ? 430f - 260f * local : 300f) / rate;
                float v = 0f;
                for (int k = 1; k <= 7; k++) v += Mathf.Sin(phase * k) * (k == 3 || k == 4 ? 0.8f : 1f / k);
                data[i] = 0.16f * v * Mathf.Sin(Mathf.PI * Mathf.Clamp01(local / len));
            }

            var clip = AudioClip.Create("CrewShout", data.Length, 1, rate, false);
            if (clip.samples > 0) clip.SetData(data, 0);
            clip.hideFlags = HideFlags.HideAndDontSave;
            return clip;
        }
    }
}
