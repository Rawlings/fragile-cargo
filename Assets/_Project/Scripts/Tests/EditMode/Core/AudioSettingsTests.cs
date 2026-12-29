using System.Collections.Generic;
using FragileCargo.Core.Settings;
using NUnit.Framework;

namespace FragileCargo.Core.Tests
{
    public sealed class AudioSettingsTests
    {
        private Dictionary<string, float> _disk;

        [SetUp]
        public void SetUp()
        {
            _disk = new Dictionary<string, float>();
            SettingsStorage.Use((k, d) => _disk.TryGetValue(k, out float v) ? v : d, (k, v) => _disk[k] = v);
            AudioSettings.ForgetCache();
            ControlSettings.ForgetCache();
        }

        [Test]
        public void Defaults()
        {
            Assert.AreEqual(0.8f, AudioSettings.Master, 1e-6f);
            Assert.AreEqual(0.6f, AudioSettings.Music, 1e-6f);
            Assert.AreEqual(0.8f, AudioSettings.Sfx, 1e-6f);
            Assert.AreEqual(1f, ControlSettings.MouseSensitivity, 1e-6f);
        }

        [Test]
        public void SaveThenReload_RestoresValues_AndClamps()
        {
            AudioSettings.Master = 0.3f; AudioSettings.Music = 2f; AudioSettings.Sfx = -1f; ControlSettings.MouseSensitivity = 1.7f;
            Assert.AreEqual(0.3f, _disk["vol_master"], 1e-6f);
            Assert.AreEqual(1.7f, _disk["mouse_sens"], 1e-6f);
            AudioSettings.ForgetCache(); ControlSettings.ForgetCache();
            Assert.AreEqual(0.3f, AudioSettings.Master, 1e-6f);
            Assert.AreEqual(1f, AudioSettings.Music, 1e-6f);
            Assert.AreEqual(0f, AudioSettings.Sfx, 1e-6f);
            Assert.AreEqual(1.7f, ControlSettings.MouseSensitivity, 1e-6f);
        }

        [Test]
        public void ChangeEventFiresOnlyOnChange()
        {
            int n = 0;
            System.Action<bool> h = _ => n++;
            AudioSettings.Changed.Subscribe(h);
            AudioSettings.Master = 0.5f; AudioSettings.Master = 0.5f;
            AudioSettings.Changed.Unsubscribe(h);
            Assert.AreEqual(1, n);
        }
    }
}
