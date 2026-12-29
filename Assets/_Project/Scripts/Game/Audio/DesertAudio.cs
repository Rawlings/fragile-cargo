using System.Collections.Generic;
using FragileCargo.Core.Audio;
using FragileCargo.Core.Slapstick;
using FragileCargo.FieldBuilding;
using UnityEngine;

namespace FragileCargo.Game
{
    /// <summary>
    /// Desert sound layer (lane AUDIO), added by <see cref="AudioRig"/>. A client-side READ of the slapstick devices (SaltGust cycle clock, CrumblingCauseway sag fractions, RunawayWheel phase and speed);
    /// it never writes to a device and touches no networking. Sources are created once in Start (devices are registered by then) and a small voice pool plays the one-shots; device state is sampled at ~15 Hz,
    /// only the wheel's source follows its transform every frame. Clips come from Resources/Audio/Desert (Tools/audio/gen_desert_audio.py). Missing clips are skipped with a warning.
    /// Everything here is NOT human-verified: nobody has listened to it.
    /// </summary>
    public sealed class DesertAudio : MonoBehaviour
    {
        private const float Tick = 1f / 15f, GustRange = 70f, SlabRange = 80f, WheelRange = 100f;
        private const int Voices = 5;

        private sealed class Gust { public SaltGust Dev; public AudioSource Warn, Blow; public float Prev = -1f; }
        private sealed class Causeway { public CrumblingCauseway Dev; public AudioSource Rumble; public float[] Prev = { 1f, 1f, 1f }; public float NextGrind; }
        private sealed class Wheel { public RunawayWheel Dev; public AudioSource Roll; public WheelChaseRules.Phase Prev; }

        private readonly List<Gust> _gusts = new List<Gust>();
        private readonly List<Causeway> _causeways = new List<Causeway>();
        private readonly List<Wheel> _wheels = new List<Wheel>();
        private AudioSource _bed, _hum;
        private AudioSource[] _pool;
        private int _next;
        private AudioClip _warn, _blow, _grind, _crumble, _rumble, _roll, _impact, _puff, _land;
        private float _tick, _bedBase, _duck = 1f, _bedGust;
        private Transform _listener;
        private bool _desert;

        private static AudioClip Load(string n) { var c = Resources.Load<AudioClip>("Audio/Desert/" + n); if (c == null && AudioRig.Log) Debug.LogWarning("[Audio] missing desert clip " + n); return c; }

        private AudioSource Source(string name, AudioClip clip, bool loop, float range, bool spatial = true)
        {
            var go = new GameObject(name); go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>(); s.clip = clip; s.loop = loop; s.playOnAwake = false; s.volume = 0f;
            s.spatialBlend = spatial ? 1f : 0f; s.dopplerLevel = 0f; s.rolloffMode = AudioRolloffMode.Linear; s.minDistance = 4f; s.maxDistance = range;
            return s;
        }

        private void Start()
        {
            _warn = Load("gust_warn"); _blow = Load("gust_blow_loop"); _grind = Load("slab_grind"); _crumble = Load("slab_crumble"); _rumble = Load("slab_rumble_loop");
            _roll = Load("wheel_roll_loop"); _impact = Load("wheel_impact"); _puff = Load("dust_puff"); _land = Load("sand_land");
            var devices = SlapstickWorld.Devices;
            for (int i = 0; i < devices.Count; i++)
            {
                if (devices[i] is SaltGust g) _gusts.Add(new Gust { Dev = g, Warn = Source("GustWarn", _warn, false, GustRange), Blow = LoopOn(Source("GustBlow", _blow, true, GustRange)) });
                else if (devices[i] is CrumblingCauseway c) _causeways.Add(new Causeway { Dev = c, Rumble = LoopOn(Source("SlabRumble", _rumble, true, SlabRange)) });
                else if (devices[i] is RunawayWheel w) _wheels.Add(new Wheel { Dev = w, Roll = LoopOn(Source("WheelRoll", _roll, true, WheelRange)), Prev = w.Phase });
            }

            _desert = _gusts.Count + _causeways.Count + _wheels.Count > 0;
            if (!_desert) { enabled = false; return; }
            _pool = new AudioSource[Voices];
            for (int i = 0; i < Voices; i++) _pool[i] = Source("Voice" + i, null, false, 90f);
            _bed = Source("DesertWind", Load("desert_wind_loop"), true, 1f, false); LoopOn(_bed);
            _hum = Source("DistantHum", Load("distant_hum_loop"), true, 1f, false); LoopOn(_hum);
            AudioEvents.Impact.Subscribe(OnImpact); AudioVolumes.Changed += Apply; Apply();
            if (AudioRig.Log) Debug.Log($"[Audio] desert layer: {_gusts.Count} gust, {_causeways.Count} causeway, {_wheels.Count} wheel devices");
        }

        private static AudioSource LoopOn(AudioSource s) { if (s.clip != null) { s.volume = 0f; s.Play(); } return s; }
        private void OnDestroy() { if (_desert) { AudioEvents.Impact.Unsubscribe(OnImpact); AudioVolumes.Changed -= Apply; } }
        private void Apply() { _bedBase = 0.5f * AudioVolumes.Sfx * AudioVolumes.Master; }

        private void Update()
        {
            for (int i = 0; i < _wheels.Count; i++) { Transform t = _wheels[i].Dev.WheelTransform; if (t != null) _wheels[i].Roll.transform.position = t.position; }
            _tick -= Time.unscaledDeltaTime; if (_tick > 0f) return;
            float dt = Tick - _tick; _tick = Tick;
            if (_listener == null) { Camera cam = Camera.main; if (cam != null) _listener = cam.transform; }
            Vector3 ear = _listener != null ? _listener.position : Vector3.zero;
            float vol = AudioVolumes.Sfx * AudioVolumes.Master, activity = 0f; _bedGust = 0f;
            for (int i = 0; i < _gusts.Count; i++) TickGust(_gusts[i], ear, vol);
            for (int i = 0; i < _causeways.Count; i++) activity = Mathf.Max(activity, TickCauseway(_causeways[i], ear, vol, dt));
            for (int i = 0; i < _wheels.Count; i++) activity = Mathf.Max(activity, TickWheel(_wheels[i], ear, vol));
            _duck = Mathf.MoveTowards(_duck, DesertAudioMath.Duck(activity), 1.5f * dt);
            if (_bed != null && _bed.clip != null) _bed.volume = _bedBase * (0.4f + 0.6f * _bedGust) * _duck;
            if (_hum != null && _hum.clip != null) _hum.volume = _bedBase * 0.25f;
        }

        private void TickGust(Gust g, Vector3 ear, float vol)
        {
            GustRules.Tune c = g.Dev.CycleTune; float t = g.Dev.CycleTime;
            Transform dt = g.Dev.transform; float z = DesertAudioMath.AxisZ(dt.InverseTransformPoint(ear).z, c.Length);
            Vector3 at = dt.TransformPoint(0f, 0f, z);
            g.Warn.transform.position = at; g.Blow.transform.position = at;
            if (g.Prev >= 0f && DesertAudioMath.WarnStarted(g.Prev, t, c) && _warn != null) { g.Warn.Stop(); g.Warn.volume = 0.8f * vol; g.Warn.Play(); }
            g.Prev = t;
            if (g.Blow.clip != null) g.Blow.volume = 0.7f * vol * DesertAudioMath.BlowGain(t, c);
            _bedGust = Mathf.Max(_bedGust, (DesertAudioMath.BedGain(t, c) - 0.4f) / 0.6f);
        }

        private float TickCauseway(Causeway c, Vector3 ear, float vol, float dt)
        {
            float worst = 0f; Vector3 near = c.Dev.transform.position; float best = float.MaxValue;
            for (int i = 0; i < CausewayRules.Slabs; i++)
            {
                float sag = c.Dev.Sag(i), grind = DesertAudioMath.GrindGain(c.Prev[i], sag, dt);
                if (grind > worst) worst = grind;
                Vector3 p = c.Dev.transform.TransformPoint(0f, 0f, 8f + 28f * i + 11f); float d = (p - ear).sqrMagnitude; if (d < best) { best = d; near = p; }
                if (DesertAudioMath.SlabSettled(c.Prev[i], sag)) Play(_crumble, p, 0.9f * vol, 1f);
                else if (grind > 0.35f && Time.unscaledTime >= c.NextGrind) { c.NextGrind = Time.unscaledTime + 3.2f; Play(_grind, p, 0.8f * vol * grind, 1f); }
                c.Prev[i] = sag;
            }

            c.Rumble.transform.position = near;
            if (c.Rumble.clip != null) c.Rumble.volume = 0.6f * vol * worst;
            return worst;
        }

        private float TickWheel(Wheel w, Vector3 ear, float vol)
        {
            var phase = w.Dev.Phase; float v = w.Dev.Speed;
            switch (DesertAudioMath.Cue(w.Prev, phase))
            {
                case DesertAudioMath.WheelCue.Start: Play(_puff, w.Roll.transform.position, 0.8f * vol, 0.8f); break;
                case DesertAudioMath.WheelCue.Hit: Play(_impact, w.Roll.transform.position, vol, 1f); break;
                case DesertAudioMath.WheelCue.Crumble: Play(_crumble, w.Roll.transform.position, vol, 0.8f); break;
            }

            w.Prev = phase;
            float gain = DesertAudioMath.RollGain(phase, v, 14f);
            if (w.Roll.clip != null) { w.Roll.volume = 0.9f * vol * gain; w.Roll.pitch = DesertAudioMath.RollPitch(v, 14f); }
            return gain;
        }

        // Rig-wide hard landings on desert ground: a sand thump and a dust puff at the listener (2D-ish, position = the rig, which rides near the camera).
        private void OnImpact(ImpactEvent e)
        {
            if (e.Kind != ImpactKind.SuspensionThump) return;
            DesertAudioMath.Landing(e.Strength, out float thump, out float puff);
            Vector3 at = _listener != null ? _listener.position : transform.position; float vol = AudioVolumes.Sfx * AudioVolumes.Master;
            if (thump > 0f) Play(_land, at, thump * vol, Random.Range(0.92f, 1.08f));
            if (puff > 0f) Play(_puff, at, puff * 0.7f * vol, 1f);
        }

        private void Play(AudioClip clip, Vector3 at, float volume, float pitch)
        {
            if (clip == null || _pool == null) return;
            AudioSource s = _pool[_next]; _next = (_next + 1) % Voices;
            s.transform.position = at; s.clip = clip; s.volume = Mathf.Clamp01(volume); s.pitch = pitch; s.Play();
            if (AudioRig.Log) Debug.Log($"[Audio] desert {clip.name} vol {volume:0.00}");
        }
    }
}
