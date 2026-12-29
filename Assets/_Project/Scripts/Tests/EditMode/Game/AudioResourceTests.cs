using System;
using System.Collections.Generic;
using System.IO;
using FragileCargo.Core.Audio;
using NUnit.Framework;

namespace FragileCargo.Game.Tests
{
    /// <summary>Every clip AudioRig loads from Resources/Audio exists and has audio data (RIFF data chunk &gt; 0 bytes). Engine-free: reads the wav headers.</summary>
    public sealed class AudioResourceTests
    {
        private static string Dir
        {
            get
            {
                string d = TestContextDir();
                return Path.Combine(d, "Assets", "_Project", "Resources", "Audio");
            }
        }

        private static string TestContextDir()
        {
            string d = Directory.GetCurrentDirectory();
            while (d != null && !Directory.Exists(Path.Combine(d, "Assets"))) d = Path.GetDirectoryName(d);
            return d ?? Directory.GetCurrentDirectory();
        }

        private static IEnumerable<string> Keys()
        {
            foreach (ImpactKind k in Enum.GetValues(typeof(ImpactKind))) yield return "imp_" + k;
            foreach (UiBlipKind k in Enum.GetValues(typeof(UiBlipKind))) yield return "blip_" + k;
            foreach (SurfaceKind k in Enum.GetValues(typeof(SurfaceKind))) yield return "step_" + k;
            yield return "amb_jungle";
            yield return "music_loop";
            yield return "loop_campfire";
            yield return "loop_rapids";
        }

        [Test]
        public void EveryAudioRigKeyResolvesToANonEmptyWav()
        {
            foreach (string key in Keys())
            {
                string path = Path.Combine(Dir, key + ".wav");
                Assert.IsTrue(File.Exists(path), "missing clip " + key);
                byte[] b = File.ReadAllBytes(path);
                if (b.Length < 200 && System.Text.Encoding.ASCII.GetString(b).StartsWith("version https://git-lfs")) Assert.Ignore("LFS pointer, not fetched: " + key);
                Assert.Greater(DataBytes(b), 0, key + " has no audio data");
            }
        }

        private static int DataBytes(byte[] b)
        {
            if (b.Length < 12 || b[0] != 'R' || b[1] != 'I' || b[2] != 'F' || b[3] != 'F') return 0;
            int p = 12;
            while (p + 8 <= b.Length)
            {
                int size = BitConverter.ToInt32(b, p + 4);
                if (b[p] == 'd' && b[p + 1] == 'a' && b[p + 2] == 't' && b[p + 3] == 'a') return Math.Min(size, b.Length - p - 8);
                if (size < 0) return 0;
                p += 8 + size + (size & 1);
            }

            return 0;
        }
    }
}
