using FragileCargo.Core.Events;
using UnityEngine;

namespace FragileCargo.Game
{
    /// <summary>
    /// One-shot feedback sounds, synthesised in code (no audio assets): a thump whose loudness follows the damage when the crate takes a hit,
    /// a rising chime when the run is delivered, a falling tone when the crate is lost. Driven by the same replicated events the riders react to,
    /// so every machine hears the same sequence.
    /// </summary>
    public sealed class SfxPlayer : MonoBehaviour
    {
        [SerializeField, Range(0f, 1f)] private float _volume = 0.8f;

        private const int Rate = 22050;
        private AudioSource _source;
        private static AudioClip _thump, _win, _lose, _horn;
        private static SfxPlayer _instance;

        /// <summary>Driver's horn (H): a local two-tone honk (owner hears it; not replicated).</summary>
        public static void Honk() { if (_instance != null && _horn != null) _instance.Shot(_horn, "Horn", _instance._volume); }

        private void Shot(AudioClip clip, string label, float volume)
        {
            _source.PlayOneShot(clip, volume);
            if (AudioRig.Log) Debug.Log($"[Audio] play {label} vol {volume:0.00}");
        }

        private void Awake()
        {
            AudioMute.Apply();
            // Its own source on a child: the engine loop on the same object changes its pitch every frame, which must not colour one-shots.
            var child = new GameObject("SfxSource");
            child.transform.SetParent(transform, false);
            _source = child.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.spatialBlend = 0f;
            if (_thump == null) Build();
            _instance = this;
            if (GetComponent<AudioRig>() == null) gameObject.AddComponent<AudioRig>(); // impacts, tyres, ambience, footsteps, UI blips
            if (GetComponent<FragileCargo.Game.Art.DustFx>() == null) gameObject.AddComponent<FragileCargo.Game.Art.DustFx>(); // DUSTFX: wheel dust, landings, plank/crate dust (visual only)
        }

        private void OnEnable()
        {
            CargoEvents.LocalCrateIntegrity.Subscribe(OnIntegrity);
            RunEvents.Finished.Subscribe(OnFinished);
        }

        private void OnDisable()
        {
            CargoEvents.LocalCrateIntegrity.Unsubscribe(OnIntegrity);
            RunEvents.Finished.Unsubscribe(OnFinished);
        }

        private void OnIntegrity(CargoIntegrity value)
        {
            if (value.Damage <= 0f) return;
            AudioEvents_ImpactHook(value);
            FragileCargo.Core.DamageFeedbackConfig c = FragileCargo.Core.DamageFeedbackConfig.Active;
            Shot(_thump, "CrateThump", c.ThumpVolume * Mathf.Lerp(c.ThumpMinFraction, 1f, Mathf.Clamp01(value.Damage / c.ThumpFullDamage)));
        }

        // A crate hit also lands in the shared impact channel (scaled by damage) so the wooden knock layers under the thump.
        private void AudioEvents_ImpactHook(CargoIntegrity v) => FragileCargo.Core.Audio.AudioEvents.Impact.Raise(new FragileCargo.Core.Audio.ImpactEvent(FragileCargo.Core.Audio.ImpactKind.CrateHit, v.Damage));

        private void OnFinished(RunResult result) => Shot(result.Delivered ? _win : _lose, result.Delivered ? "DeliveredChime" : "CrateLost", _volume);

        /// <summary>The one-shots this player owns (built on demand), for the audio audit.</summary>
        public static AudioClip[] OwnedClips() { if (_thump == null) Build(); return new[] { _thump, _win, _lose, _horn }; }

        private static void Build()
        {
            // Thump: a short sine sweeping 110 -> 45 Hz with a noise crack at the start, exponential decay.
            var thump = new float[(int)(0.4f * Rate)];
            uint seed = 777;
            float phase = 0f;
            for (int i = 0; i < thump.Length; i++)
            {
                float t = i / (float)Rate;
                float freq = Mathf.Lerp(110f, 45f, Mathf.Clamp01(t / 0.25f));
                phase += 2f * Mathf.PI * freq / Rate;
                seed = seed * 1664525u + 1013904223u;
                float white = ((seed >> 9) / 4194304f) - 1f;
                thump[i] = (0.9f * Mathf.Sin(phase) + 0.5f * white * Mathf.Exp(-t * 60f)) * Mathf.Exp(-t * 9f);
            }

            _thump = Make("CrateThump", thump);
            _win = Make("DeliveredChime", Chime(new[] { 523.25f, 659.25f, 783.99f, 1046.5f }, 0.11f, 0.9f));
            _horn = SynthClips.Horn();
            _lose = Make("CrateLost", Chime(new[] { 392f, 329.63f, 261.63f, 196f }, 0.2f, 0.9f));
        }

        // Bell-like notes (fundamental + a 2.76x partial) started one after another, each decaying.
        private static float[] Chime(float[] notes, float spacing, float length)
        {
            var data = new float[(int)((spacing * notes.Length + length) * Rate)];
            for (int n = 0; n < notes.Length; n++)
            {
                int start = (int)(n * spacing * Rate);
                for (int i = 0; start + i < data.Length && i < (int)(length * Rate); i++)
                {
                    float t = i / (float)Rate;
                    float env = Mathf.Exp(-t * 5f) * Mathf.Min(1f, t * 200f);
                    float v = Mathf.Sin(2f * Mathf.PI * notes[n] * t) + 0.35f * Mathf.Sin(2f * Mathf.PI * notes[n] * 2.76f * t);
                    data[start + i] += 0.28f * v * env;
                }
            }

            return data;
        }

        private static AudioClip Make(string name, float[] data)
        {
            var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            if (clip.samples > 0) clip.SetData(data, 0); // no audio device (batch/headless) yields an empty clip: SetData would log an error
            clip.hideFlags = HideFlags.HideAndDontSave;
            return clip;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { _thump = _win = _lose = _horn = null; _instance = null; }
    }
}
