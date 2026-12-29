using UnityEngine;

namespace FragileCargo.Core.Audio
{
    /// <summary>Static master/music/SFX volume buses (0..1), persisted in PlayerPrefs under vol_master / vol_music / vol_sfx. The settings menu sets these; no AudioMixer.</summary>
    public static class AudioVolumes
    {
        public const string MasterKey = "vol_master", MusicKey = "vol_music", SfxKey = "vol_sfx";
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Reset() { _loaded = false; }
        private static bool _loaded;
        private static float _master = 1f, _music = 1f, _sfx = 1f;
        public static event System.Action Changed;

        private static void Load()
        {
            if (_loaded) return; _loaded = true;
            _master = PlayerPrefs.GetFloat(MasterKey, 1f); _music = PlayerPrefs.GetFloat(MusicKey, 1f); _sfx = PlayerPrefs.GetFloat(SfxKey, 1f);
        }
        public static float Master { get { Load(); return _master; } set { Load(); _master = Mathf.Clamp01(value); PlayerPrefs.SetFloat(MasterKey, _master); Changed?.Invoke(); } }
        public static float Music { get { Load(); return _music; } set { Load(); _music = Mathf.Clamp01(value); PlayerPrefs.SetFloat(MusicKey, _music); Changed?.Invoke(); } }
        public static float Sfx { get { Load(); return _sfx; } set { Load(); _sfx = Mathf.Clamp01(value); PlayerPrefs.SetFloat(SfxKey, _sfx); Changed?.Invoke(); } }
    }
}
