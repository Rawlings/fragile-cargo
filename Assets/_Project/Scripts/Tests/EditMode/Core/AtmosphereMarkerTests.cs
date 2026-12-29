using FragileCargo.Core.Build;
using NUnit.Framework;

namespace FragileCargo.Core.Tests
{
    public class AtmosphereMarkerTests
    {
        [Test] public void DesertMarkerMatchesDesert() => Assert.AreEqual(AtmosphereVerdict.Match, AtmosphereMarker.Judge("desert", "desert"));
        [Test] public void AmazonMarkerMatchesAmazon() => Assert.AreEqual(AtmosphereVerdict.Match, AtmosphereMarker.Judge("amazon", "amazon"));
        [Test] public void OtherLevelsMarkerIsAMismatch()
        {
            Assert.AreEqual(AtmosphereVerdict.Mismatch, AtmosphereMarker.Judge("amazon", "desert"));
            Assert.AreEqual(AtmosphereVerdict.Mismatch, AtmosphereMarker.Judge("desert", "amazon"));
        }
        [Test] public void NoMarkerIsMissingNotAMismatch() => Assert.AreEqual(AtmosphereVerdict.Missing, AtmosphereMarker.Judge(null, "desert"));
        [Test] public void GarbageAndEmptyAreAMismatch()
        {
            Assert.AreEqual(AtmosphereVerdict.Mismatch, AtmosphereMarker.Judge("???", "amazon"));
            Assert.AreEqual(AtmosphereVerdict.Mismatch, AtmosphereMarker.Judge("", "amazon"));
            Assert.AreEqual(AtmosphereVerdict.Mismatch, AtmosphereMarker.Judge("desertamazon", "desert"));
        }
        [Test] public void WhitespaceNewlinesAndCaseAreIgnored()
        {
            Assert.AreEqual(AtmosphereVerdict.Match, AtmosphereMarker.Judge("desert\n", "desert"));
            Assert.AreEqual(AtmosphereVerdict.Match, AtmosphereMarker.Judge("  Amazon \r\n", "amazon"));
            Assert.AreEqual(AtmosphereVerdict.Match, AtmosphereMarker.Judge("DESERT", "desert"));
        }
        [Test] public void EmptyRequestedLevelNeverMatches() => Assert.AreEqual(AtmosphereVerdict.Mismatch, AtmosphereMarker.Judge("", ""));
    }
}
