using FragileCargo.Core.Audio;
using FragileCargo.Networking;
using FragileCargo.VehiclePhysics;
using UnityEngine;

namespace FragileCargo.Game
{
    /// <summary>
    /// The local car's engine: one looping clip synthesised in code (a few harmonics of a low note plus a little noise, an integer number of cycles so it
    /// loops without a click) with pitch and volume driven by speed. Zero audio assets, no per-frame allocation. Heard only by the local player; other
    /// players' cars stay silent for now (3D engine sounds for remote cars are a later step).
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public sealed class EngineAudio : MonoBehaviour
    {
        [SerializeField] private float _topSpeed = 18f;
        [SerializeField] private float _idlePitch = 0.75f;
        [SerializeField] private float _topPitch = 2.1f;
        [SerializeField] private float _idleVolume = 0.12f;
        [SerializeField] private float _topVolume = 0.32f;
        [SerializeField] private float _throttleBoost = 0.12f;

        private const int SampleRate = 22050;
        private const float BaseHz = 55f; // 55 Hz x 1 s = 55 whole cycles
        private static AudioClip _clip;

        private float _nextLog;
        private AudioSource _source;
        private RaycastVehicle _vehicle;

        private void Awake()
        {
            AudioMute.Apply();
            _source = GetComponent<AudioSource>();
            _source.loop = true;
            _source.playOnAwake = false;
            _source.spatialBlend = 0f;
            _source.clip = Clip();
        }

        private void OnEnable() => NetworkEvents.LocalVehicleStarted += Bind;

        private void OnDisable() => NetworkEvents.LocalVehicleStarted -= Bind;

        private void Bind(LocalVehicle vehicle)
        {
            _vehicle = vehicle.Vehicle;
            if (_source != null && _source.clip != null && !_source.isPlaying) _source.Play();
        }

        private void Update()
        {
            AudioMute.PollToggle();
            if (_vehicle == null) return;
            VehicleTelemetry t = _vehicle.Telemetry;
            float throttle = Mathf.Abs(GameInput.Drive);
            float rpm = AudioMath.Rpm01(t.ForwardSpeed, _topSpeed, throttle);
            float load = AudioMath.Load(throttle, rpm);
            var cfg = AudioConfig.Active;
            _source.pitch = EngineSoundMath.PitchFromRpm(rpm, _idlePitch, _topPitch);
            _source.volume = cfg.Engine * FragileCargo.Core.Audio.AudioVolumes.Sfx * EngineSoundMath.Volume(t.ForwardSpeed, _topSpeed, load, _idleVolume, _topVolume, _throttleBoost) * cfg.EngineVolumeByRpm.Evaluate(rpm);
            if (Time.unscaledTime > _nextLog && System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-audiodebug") >= 0) { _nextLog = Time.unscaledTime + 1f; Debug.Log($"[Audio] speed {t.ForwardSpeed:0.0} rpm {rpm:0.00} pitch {_source.pitch:0.00} vol {_source.volume:0.00} load {load:0.00}"); }
        }

        private static AudioClip Clip()
        {
            if (_clip != null) return _clip;
            var data = new float[SampleRate];
            uint noise = 12345;
            float lowpass = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float phase = 2f * Mathf.PI * BaseHz * i / SampleRate;
                // Fundamental plus odd and even harmonics with a falling spectrum, then a clipped saw edge for the throaty buzz.
                float tone = Mathf.Sin(phase) + 0.6f * Mathf.Sin(2f * phase + 0.4f) + 0.45f * Mathf.Sin(3f * phase + 1.1f) + 0.3f * Mathf.Sin(4f * phase) + 0.18f * Mathf.Sin(6f * phase + 0.7f);
                noise = noise * 1664525u + 1013904223u;
                float white = ((noise >> 9) / 4194304f) - 1f;
                lowpass += 0.15f * (white - lowpass);
                data[i] = Mathf.Clamp(0.28f * tone + 0.5f * lowpass, -0.9f, 0.9f);
            }

            _clip = AudioClip.Create("EngineLoop", data.Length, 1, SampleRate, false);
            if (_clip.samples > 0) _clip.SetData(data, 0); // no audio device (batch/headless) yields an empty clip: SetData would log an error
            _clip.hideFlags = HideFlags.HideAndDontSave;
            return _clip;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => _clip = null;
    }
}
