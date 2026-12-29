using System.IO;
using FragileCargo.Core.Campaign;
using NUnit.Framework;

namespace FragileCargo.Core.Tests
{
    public sealed class CampaignSavePathTests
    {
        [Test]
        public void DefaultsToThePersistentFolder()
        {
            Assert.AreEqual(Path.Combine("/data", CampaignSavePath.FileName), CampaignSavePath.Resolve("/data", new[] { "game", "-host" }));
            Assert.AreEqual(Path.Combine("/data", CampaignSavePath.FileName), CampaignSavePath.Resolve("/data", null));
        }

        [Test]
        public void SaveDirRedirectsAndNeverTouchesTheRealFolder()
        {
            string p = CampaignSavePath.Resolve("/data", new[] { "game", "-savedir", "/tmp/smoke", "-host" });
            Assert.AreEqual(Path.Combine("/tmp/smoke", CampaignSavePath.FileName), p);
            StringAssert.DoesNotContain("/data", p);
        }

        [Test]
        public void DanglingOrEmptySaveDirFallsBack()
        {
            Assert.AreEqual(Path.Combine("/data", CampaignSavePath.FileName), CampaignSavePath.Resolve("/data", new[] { "-savedir" }));
            Assert.AreEqual(Path.Combine("/data", CampaignSavePath.FileName), CampaignSavePath.Resolve("/data", new[] { "-savedir", " " }));
        }

        [Test]
        public void TruncatedOrEmptySavesAreNotOfferedAsContinue()
        {
            Assert.IsFalse(CampaignSavePath.LooksComplete(null));
            Assert.IsFalse(CampaignSavePath.LooksComplete(""));
            Assert.IsFalse(CampaignSavePath.LooksComplete("   "));
            Assert.IsFalse(CampaignSavePath.LooksComplete("{\"Version\": 2, \"LevelIndex\": 1, \"Players\": [{\"Id\": \"a"));
            Assert.IsFalse(CampaignSavePath.LooksComplete("{\"Version\": 2}}"));
            Assert.IsFalse(CampaignSavePath.LooksComplete("not json"));
        }

        [Test]
        public void ACompleteSaveIsAccepted()
        {
            Assert.IsTrue(CampaignSavePath.LooksComplete("{\"Version\":2,\"Players\":[{\"Id\":\"a}b\\\"c\",\"Slot\":0}]}\n"));
        }
    }
}
