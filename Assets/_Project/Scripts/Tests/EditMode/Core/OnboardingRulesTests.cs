using FragileCargo.Core.Level;
using NUnit.Framework;

namespace FragileCargo.Core.Tests
{
    public class OnboardingRulesTests
    {
        private const float Timeout = 60f, Radius = 40f;

        [TestCase(false, false, 5f, 0f, false, TestName = "fresh spawn keeps the hint")]
        [TestCase(false, false, 59f, 39.9f, false, TestName = "just inside both limits keeps the hint")]
        [TestCase(true, false, 5f, 0f, true, TestName = "seated ends it")]
        [TestCase(false, true, 5f, 0f, true, TestName = "a loaded package ends it")]
        [TestCase(false, false, 61f, 0f, true, TestName = "timeout ends it")]
        [TestCase(false, false, 5f, 40.1f, true, TestName = "rig moved more than 40 m ends it")]
        public void StarterStepOverTable(bool seated, bool loaded, float seconds, float distance, bool expected)
            => Assert.AreEqual(expected, OnboardingRules.StarterStepOver(seated, loaded, seconds, Timeout, distance, Radius));
    
        [Test]
        public void LoadedPackage_EndsTheStarterPrompt_ForEveryLaterTimeAndPlace()
        {
            // the step only ever moves forward (Starter -> GetIn ...), so 'over' must hold for the rest of the run, incl. respawn (distance 0, fresh clock) and a handoff
            for (float seconds = 0f; seconds < 400f; seconds += 7f)
                for (float distance = 0f; distance < 600f; distance += 13f)
                    Assert.IsTrue(OnboardingRules.StarterStepOver(false, true, seconds, Timeout, distance, Radius), seconds + "s " + distance + "m");
        }

        [Test]
        public void NothingLoaded_NotSeated_StarterPromptNeverOutlastsTheTimeout()
            => Assert.IsTrue(OnboardingRules.StarterStepOver(false, false, Timeout + 0.01f, Timeout, 0f, Radius));
    }
}
