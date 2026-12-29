using FragileCargo.Core.UI;
using NUnit.Framework;

namespace FragileCargo.Core.Tests
{
    public class PromptRulesTests
    {
        [Test]
        public void Storage_OnlyOnFootNearStorage()
        {
            Assert.IsTrue(PromptRules.StorageHint(ControlMode.OnFoot, false, 2f, false));
            Assert.IsFalse(PromptRules.StorageHint(ControlMode.OnFoot, false, 9f, false), "far");
            Assert.IsFalse(PromptRules.StorageHint(ControlMode.Driving, true, 0f, false), "seated");
            Assert.IsFalse(PromptRules.StorageHint(ControlMode.Rider, false, 1f, false), "raft");
            Assert.IsFalse(PromptRules.StorageHint(ControlMode.OnFoot, false, 1f, true), "panel open");
            Assert.IsFalse(PromptRules.StorageHint(ControlMode.OnFoot, false, -1f, false), "no storage");
        }

        [Test]
        public void StandUp_OnlyWhenStopped()
        {
            Assert.IsTrue(PromptRules.StandUpHint(true, 0.2f, false));
            Assert.IsFalse(PromptRules.StandUpHint(true, 8f, false), "driving");
            Assert.IsFalse(PromptRules.StandUpHint(false, 0f, false), "not seated");
            Assert.IsFalse(PromptRules.StandUpHint(true, 0f, true), "panel");
        }

        [Test]
        public void CardAlpha_NeverHalfResting()
        {
            Assert.AreEqual(0f, PromptRules.CardAlpha(100f, false));
            Assert.AreEqual(1f, PromptRules.CardAlpha(100f, true));
        }
    }
}
