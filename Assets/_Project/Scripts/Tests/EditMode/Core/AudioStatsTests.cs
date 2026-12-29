using FragileCargo.Core.Audio;
using NUnit.Framework;

namespace FragileCargo.Core.Tests
{
    public class AudioStatsTests
    {
        [Test]
        public void SineStats_PeakRmsCentroidDc()
        {
            const int rate = 22050;
            var d = new float[rate];
            for (int i = 0; i < d.Length; i++) d[i] = 0.5f * (float)System.Math.Sin(2 * System.Math.PI * 1000 * i / rate);
            AudioStats s = AudioStats.Analyse(d, d.Length, rate);
            Assert.AreEqual(0.5f, s.Peak, 0.01f);
            Assert.AreEqual(0.354f, s.Rms, 0.01f);
            Assert.AreEqual(1000f, s.CentroidHz, 60f);
            Assert.Less(System.Math.Abs(s.Dc), 0.01f);
        }

        [Test]
        public void SilenceHasNoCentroid() => Assert.AreEqual(0f, AudioStats.Analyse(new float[4096], 4096, 22050).CentroidHz);
    }
}
