using System;
using FragileCargo.Core.Events;

namespace FragileCargo.Core.Settings
{
    /// <summary>Where settings floats live. PlayerPrefs in the game; tests swap in a dictionary through <see cref="SettingsStorage.Use"/>.</summary>
    public static class SettingsStorage
    {
        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _read = (k, d) => UnityEngine.PlayerPrefs.GetFloat(k, d);
            _write = (k, v) => { UnityEngine.PlayerPrefs.SetFloat(k, v); UnityEngine.PlayerPrefs.Save(); };
        }

        private static Func<string, float, float> _read = (k, d) => UnityEngine.PlayerPrefs.GetFloat(k, d);
        private static Action<string, float> _write = (k, v) => { UnityEngine.PlayerPrefs.SetFloat(k, v); UnityEngine.PlayerPrefs.Save(); };

        public static float Read(string key, float fallback) => _read(key, fallback);
        public static void Write(string key, float value) => _write(key, value);

        public static void Use(Func<string, float, float> read, Action<string, float> write) { _read = read; _write = write; }
    }

    /// <summary>Master / music / SFX volume, 0-1, persisted under vol_master / vol_music / vol_sfx. Audio playback reads these and listens to <see cref="Changed"/>.</summary>
    public static class AudioSettings
    {
        public const string MasterKey = "vol_master", MusicKey = "vol_music", SfxKey = "vol_sfx";
        public const float MasterDefault = 0.8f, MusicDefault = 0.6f, SfxDefault = 0.8f;

        /// <summary>Raised after any volume changes.</summary>
        public static readonly EventChannel<bool> Changed = new EventChannel<bool>();

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { Changed.Clear(); _loaded = false; }

        private static bool _loaded;
        private static float _master = MasterDefault, _music = MusicDefault, _sfx = SfxDefault;

        public static float Master { get { Load(); return _master; } set => Set(ref _master, MasterKey, value); }
        public static float Music { get { Load(); return _music; } set => Set(ref _music, MusicKey, value); }
        public static float Sfx { get { Load(); return _sfx; } set => Set(ref _sfx, SfxKey, value); }

        /// <summary>Effective gains (master applied).</summary>
        public static float MusicGain => Master * Music;
        public static float SfxGain => Master * Sfx;

        public static void ResetToDefault() { Master = MasterDefault; Music = MusicDefault; Sfx = SfxDefault; }

        /// <summary>Forget the cache so the next read reloads from storage (tests, relaunch simulation).</summary>
        public static void ForgetCache() => _loaded = false;

        private static float Clamp01(float v) => float.IsNaN(v) ? 0f : v < 0f ? 0f : v > 1f ? 1f : v;

        private static void Load()
        {
            if (_loaded) return;
            _loaded = true;
            _master = Clamp01(SettingsStorage.Read(MasterKey, MasterDefault));
            _music = Clamp01(SettingsStorage.Read(MusicKey, MusicDefault));
            _sfx = Clamp01(SettingsStorage.Read(SfxKey, SfxDefault));
        }

        private static void Set(ref float field, string key, float value)
        {
            Load();
            value = Clamp01(value);
            if (value == field) return;
            field = value;
            SettingsStorage.Write(key, value);
            Changed.Raise(true);
        }
    }

    /// <summary>Mouse look sensitivity multiplier (1 = the authored feel), persisted under mouse_sens.</summary>
    public static class ControlSettings
    {
        public const string MouseKey = "mouse_sens";
        public const float MouseMin = 0.1f, MouseMax = 3f, MouseDefault = 1f;

        public static readonly EventChannel<bool> Changed = new EventChannel<bool>();

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { Changed.Clear(); _loaded = false; }

        private static bool _loaded;
        private static float _mouse = MouseDefault;

        public static float MouseSensitivity
        {
            get { Load(); return _mouse; }
            set
            {
                Load();
                value = float.IsNaN(value) ? MouseDefault : value < MouseMin ? MouseMin : value > MouseMax ? MouseMax : value;
                if (value == _mouse) return;
                _mouse = value;
                SettingsStorage.Write(MouseKey, value);
                Changed.Raise(true);
            }
        }

        public static void ForgetCache() => _loaded = false;

        private static void Load()
        {
            if (_loaded) return;
            _loaded = true;
            float v = SettingsStorage.Read(MouseKey, MouseDefault);
            _mouse = float.IsNaN(v) ? MouseDefault : v < MouseMin ? MouseMin : v > MouseMax ? MouseMax : v;
        }
    }
}
