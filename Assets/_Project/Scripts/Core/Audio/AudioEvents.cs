using FragileCargo.Core.Events;
using UnityEngine;

namespace FragileCargo.Core.Audio
{
    public readonly struct ImpactEvent
    {
        public readonly ImpactKind Kind;
        /// <summary>Closing speed (m/s) or damage; 0..~15 typical.</summary>
        public readonly float Strength;
        public ImpactEvent(ImpactKind kind, float strength) { Kind = kind; Strength = strength; }
    }

    public enum UiBlipKind { Click, Confirm, Deny, Pickup, Hover, Tick }

    /// <summary>A rider on foot: speed and what is under them. Raised by whoever drives the rider (rate-limited by the raiser).</summary>
    public readonly struct FootState
    {
        public readonly float Speed;
        public readonly bool Grounded;
        public readonly SurfaceKind Surface;
        public FootState(float speed, bool grounded, SurfaceKind surface) { Speed = speed; Grounded = grounded; Surface = surface; }
    }

    /// <summary>Audio triggers any module may raise (Core only); the Game audio rig plays them.</summary>
    public static class AudioEvents
    {
        [global::UnityEngine.RuntimeInitializeOnLoadMethod(global::UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Impact.Clear();
            UiBlip.Clear();
            Foot.Clear();
        }

        public static readonly EventChannel<ImpactEvent> Impact = new EventChannel<ImpactEvent>();
        public static readonly EventChannel<UiBlipKind> UiBlip = new EventChannel<UiBlipKind>();
        public static readonly EventChannel<FootState> Foot = new EventChannel<FootState>();
    }

    /// <summary>
    /// Audio tunables (ScriptableObjects/Resources/AudioConfig.asset). <see cref="Active"/> loads it once and falls back to these defaults when missing.
    /// Master volume is applied by Game.AudioMute; F10 mutes.
    /// </summary>
    [CreateAssetMenu(menuName = "Fragile Cargo/Audio Config", fileName = "AudioConfig")]
    public sealed class AudioConfig : ScriptableObject
    {
        [global::UnityEngine.RuntimeInitializeOnLoadMethod(global::UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _active = default;
        }

        [Range(0f, 1f)] public float Master = 1f;
        [Range(0f, 1f)] public float Engine = 0.8f, Tyres = 0.7f, Impacts = 0.9f, Ambience = 0.6f, Footsteps = 0.5f, Ui = 0.5f, Music = 0.5f;
        [Tooltip("Music stub: off by default; no track is shipped.")] public bool MusicEnabled;
        public float TopSpeed = 18f;
        public float IdlePitch = 0.75f, TopPitch = 2.1f;
        [Range(0f, 1f)] public float SlipStart = 0.18f, SlipFull = 0.55f;
        [Tooltip("Full-volume impact strength (m/s closing speed or damage).")] public float FullImpact = 12f;
        public float RiverNear = 12f, RiverFar = 90f;
        [Tooltip("Crate strain (0..1) at which the crate starts creaking, and at which it also rattles.")]
        [Range(0f, 1f)] public float CreakStrain = 0.35f, RattleStrain = 0.75f;
        [Tooltip("Forward speed change (m/s within 0.1 s) that clanks the hitch.")] public float ClankJolt = 2f;
        [Range(0f, 1f)] public float FireVolume = 0.6f, RapidsVolume = 0.8f;
        public float FireRange = 28f, RapidsRange = 70f;
        public AnimationCurve EngineVolumeByRpm = AnimationCurve.Linear(0f, 0.35f, 1f, 1f);

        private static AudioConfig _active;
        public static AudioConfig Active
        {
            get
            {
                if (_active == null)
                {
                    _active = Resources.Load<AudioConfig>("AudioConfig");
                    if (_active == null) { _active = CreateInstance<AudioConfig>(); _active.hideFlags = HideFlags.HideAndDontSave; }
                }
                return _active;
            }
        }
    }
}
