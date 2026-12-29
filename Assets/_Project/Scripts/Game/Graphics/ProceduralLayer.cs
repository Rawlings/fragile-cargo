using UnityEngine;

namespace FragileCargo.Game
{
    /// <summary>
    /// Continuous procedural audio synthesised on the audio thread (OnAudioFilterRead): no clips, no allocation. Two modes:
    /// Ambience (wind, river, insects, bird chirps) and Tyres (skid screech + surface roll). The main thread writes the target levels; the audio thread slews to them.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public sealed class ProceduralLayer : MonoBehaviour
    {
        public enum LayerMode { Ambience, Tyres }

        public LayerMode Mode;
        // Targets written by the main thread (benign races on floats). Ambience: A=wind B=river C=insects D=birds. Tyres: A=skid B=roll C=looseness (0 smooth tarmac .. 1 gravel/mud crunch).
        public volatile float A, B, C, D;
        public volatile float Gain = 1f;

        private float _a, _b, _c, _d;
        private uint _rng = 2463534242u;
        private float _lpA, _lpB, _lpC, _lpD, _lpE;
        private double _t;
        private int _birdWait, _birdLeft, _chirpsLeft;
        private float _birdF, _birdDF, _birdPan, _birdPhase;
        private int _sampleRate = 48000;
        private float _skidPhase;

        private void Awake()
        {
            _sampleRate = AudioSettings.outputSampleRate;
            if (_sampleRate <= 0) _sampleRate = 48000; // headless / no-audio devices report 0, and AudioClip.Create throws on frequency 0
            var src = GetComponent<AudioSource>();
            // OnAudioFilterRead only runs while the source plays; a looping 1-sample silent clip keeps it alive.
            var clip = AudioClip.Create("Silence", 1024, 1, _sampleRate, false);
            clip.hideFlags = HideFlags.HideAndDontSave;
            src.clip = clip; src.loop = true; src.spatialBlend = 0f; src.playOnAwake = false;
            src.Play();
        }

        /// <summary>Test/audit hook: set the sample rate without waiting for audio start-up.</summary>
        public void Reinit(int rate) { _sampleRate = rate; }

        private float Noise()
        {
            _rng ^= _rng << 13; _rng ^= _rng >> 17; _rng ^= _rng << 5;
            return (_rng & 0xFFFFFF) / 8388608f - 1f;
        }

        private void OnAudioFilterRead(float[] data, int channels) => Render(data, channels);

        /// <summary>Fills an interleaved buffer (the audio thread calls this; the audio audit calls it offline).</summary>
        public void Render(float[] data, int channels)
        {
            float ta = A, tb = B, tc = C, td = D, g = Gain;
            double dt = 1.0 / _sampleRate;
            for (int i = 0; i < data.Length; i += channels)
            {
                _a += (ta - _a) * 0.0008f; _b += (tb - _b) * 0.0008f; _c += (tc - _c) * 0.0008f; _d += (td - _d) * 0.0008f;
                _t += dt;
                float l, r;
                if (Mode == LayerMode.Ambience) Ambience(out l, out r); else Tyres(out l, out r);
                l *= g; r *= g;
                data[i] = l;
                if (channels > 1) data[i + 1] = r;
                for (int c = 2; c < channels; c++) data[i + c] = 0f;
            }
        }

        private void Ambience(out float l, out float r)
        {
            float w = Noise();
            _lpA += 0.012f * (w - _lpA); _lpB += 0.02f * (_lpA - _lpB);                       // wind rumble
            float gust = 0.55f + 0.45f * Mathf.Sin((float)(_t * 0.35)) * Mathf.Sin((float)(_t * 0.13 + 1f));
            float wind = _lpB * 9f * gust * _a;
            _lpC += 0.25f * (w - _lpC); _lpD += 0.03f * (w - _lpD);                           // river: band of hiss, slowly swelling
            float river = (_lpC - _lpD) * (0.5f + 0.25f * Mathf.Sin((float)(_t * 1.7))) * 0.9f * _b;
            float gate = Mathf.Max(0f, Mathf.Sin((float)(_t * 0.9))) * Mathf.Max(0f, Mathf.Sin((float)(_t * 0.37 + 2f)) + 0.3f);
            float pulse = Mathf.Sin((float)(_t * 2 * Mathf.PI * 34)) > 0.2f ? 1f : 0f;        // insects: pulsed high carrier
            float insects = Mathf.Sin((float)(_t * 2 * Mathf.PI * (4100 + 90 * Mathf.Sin((float)(_t * 5))))) * pulse * gate * 0.05f * _c;
            float bird = 0f;
            if (_birdLeft > 0)
            {
                float p = 1f - _birdLeft / (float)(_sampleRate * 0.12f);
                _birdPhase += 2f * Mathf.PI * (_birdF + _birdDF * p) / _sampleRate;
                float env = Mathf.Sin(Mathf.Clamp01(p) * Mathf.PI);
                bird = Mathf.Sin(_birdPhase) * env * 0.12f * _d;
                if (--_birdLeft == 0 && --_chirpsLeft > 0) { _birdLeft = (int)(_sampleRate * 0.12f); _birdF *= 1.06f; }
            }
            else if (--_birdWait <= 0)
            {
                _birdWait = (int)(_sampleRate * (1.5f + (Noise() * 0.5f + 0.5f) * 6f));
                if (_d > 0.01f)
                {
                    _chirpsLeft = 1 + (int)((Noise() * 0.5f + 0.5f) * 3f);
                    _birdLeft = (int)(_sampleRate * 0.12f);
                    _birdF = 1800f + (Noise() * 0.5f + 0.5f) * 1800f;
                    _birdDF = (Noise() > 0 ? 1f : -1f) * (600f + (Noise() * 0.5f + 0.5f) * 900f);
                    _birdPan = Noise();
                }
            }
            float bed = wind + river + insects;
            l = bed + bird * (1f - _birdPan) * 0.5f * 2f * 0.5f + bird * 0.5f;
            r = bed + bird * (1f + _birdPan) * 0.5f;
        }

        private void Tyres(out float l, out float r)
        {
            float w = Noise();
            _lpA += 0.4f * (w - _lpA); _lpB += 0.04f * (w - _lpB);
            _skidPhase += 2f * Mathf.PI * (640f + 60f * Mathf.Sin((float)(_t * 23))) / _sampleRate;
            float screech = (Mathf.Sin(_skidPhase) * 0.5f + (_lpA - _lpB) * 0.9f) * 0.35f * _a;
            _lpC += 0.08f * (w - _lpC);
            float crackle = (Noise() > 1f - 0.04f * _c) ? Noise() * 2f : 0f;                 // loose surface: random pops
            float roll = (_lpC * (0.6f - 0.3f * _c) + crackle * 0.35f * _c) * _b * 0.7f;
            l = r = screech + roll;
        }
    }
}
