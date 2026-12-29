using FragileCargo.Core.UI;
using NUnit.Framework;

namespace FragileCargo.Core.Tests
{
    public class PromptArbiterTests
    {
        private static PromptRow R(string k, string v, int prio = PromptPriority.Ambient, int g = PromptGroup.None) => new PromptRow { Keys = k, Verb = v, Priority = prio, Group = g };

        private static int Groups(PromptRow[] rows, int[] picks, int n)
        {
            int mask = 0;
            for (int i = 0; i < n; i++) mask |= 1 << rows[picks[i]].Group;
            return mask;
        }

        [Test]
        public void ObjectiveBeatsEverything_AndNoContradiction()
        {
            var a = new PromptArbiter();
            var picks = new int[8];
            var rows = new[]
            {
                R("", "Wait: your crew must bridge the gap", PromptPriority.Objective, PromptGroup.Objective),
                R("WASD", "Drive", PromptPriority.Onboarding, PromptGroup.Onboarding),
                R("Space", "Handbrake", PromptPriority.Onboarding, PromptGroup.Onboarding),
                R("", "Watch the crate bar", PromptPriority.Tip, PromptGroup.Tip),
                R("E", "Stand up"),
            };
            int n = a.Resolve(rows, rows.Length, 1f, picks);
            Assert.AreEqual(1, n);
            Assert.AreEqual(0, picks[0]);
        }

        [Test]
        public void HeadlinePlusOneCompanion_SameGroupOnly()
        {
            var a = new PromptArbiter();
            var picks = new int[8];
            var rows = new[]
            {
                R("WASD", "Drive", PromptPriority.Onboarding, PromptGroup.Onboarding),
                R("Space", "Handbrake", PromptPriority.Onboarding, PromptGroup.Onboarding),
                R("X", "Third", PromptPriority.Onboarding, PromptGroup.Onboarding),
                R("E", "Stand up"),
            };
            int n = a.Resolve(rows, rows.Length, 1f, picks);
            Assert.AreEqual(2, n);
            Assert.AreEqual(1 << PromptGroup.Onboarding, Groups(rows, picks, n));
        }

        [Test]
        public void TieGoesToMostRecentGroup()
        {
            var a = new PromptArbiter();
            var picks = new int[8];
            var onlyA = new[] { R("", "A", 50, PromptGroup.Beat) };
            a.Resolve(onlyA, 1, 1f, picks);
            var both = new[] { R("", "A", 50, PromptGroup.Beat), R("", "B", 50, PromptGroup.Tip) };
            int n = a.Resolve(both, 2, 5f, picks);
            Assert.AreEqual(1, n);
            Assert.AreEqual(1, picks[0], "newcomer wins the tie");
            n = a.Resolve(both, 2, 6f, picks);
            Assert.AreEqual(1, picks[0], "and keeps it");
        }

        [Test]
        public void AmbientRowsCappedAtTwo_ModalKeepsAll()
        {
            var a = new PromptArbiter();
            var picks = new int[8];
            var amb = new[] { R("E", "Take"), R("Space", "Brace", 20), R("H", "Shout") };
            Assert.AreEqual(2, a.Resolve(amb, 3, 1f, picks));
            Assert.AreEqual(1, picks[0], "higher priority first");
            var modal = new[] { R("a", "1", PromptPriority.Modal), R("b", "2", PromptPriority.Modal), R("c", "3", PromptPriority.Modal), R("E", "Stand up") };
            Assert.AreEqual(3, a.Resolve(modal, 4, 2f, picks));
        }

        [Test]
        public void GapObjective_EnterSolveCross_PromptGone()
        {
            const float lip = 12f;
            var ph = GapPhase.Far;
            ph = GapObjective.Evaluate(true, -80f, -85f, lip, 80f, ph);
            Assert.AreEqual(GapPhase.Far, ph);
            ph = GapObjective.Evaluate(true, -30f, -35f, lip, 30f, ph);
            Assert.AreEqual(GapPhase.Approach, ph, "entered the zone");
            Assert.IsTrue(GapObjective.DriverShouldWait(ph, -30f));
            ph = GapObjective.Evaluate(true, 3f, -3f, lip, 3f, ph);
            Assert.AreEqual(GapPhase.Approach, ph, "bus over the middle, trailer still behind: objective not done");
            Assert.IsFalse(GapObjective.DriverShouldWait(ph, 3f), "bus is over the middle: no more Wait");
            ph = GapObjective.Evaluate(true, 20f, 8f, lip, 20f, ph);
            Assert.AreEqual(GapPhase.Approach, ph, "bus across, trailer on the deck");
            ph = GapObjective.Evaluate(true, 40f, 17f, lip, 40f, ph);
            Assert.AreEqual(GapPhase.Crossed, ph, "trailer past the far lip: gone");
            ph = GapObjective.Evaluate(true, 10f, -20f, lip, 10f, ph);
            Assert.AreEqual(GapPhase.Crossed, ph, "latched, never returns");
        }

        [Test]
        public void TipShownOncePerSession_OnlyWhileConditionHolds()
        {
            var l = new TipLedger(2);
            Assert.IsFalse(l.May(0, false), "crate already on trailer: no tip");
            Assert.IsTrue(l.May(0, true));
            l.Retire(0);
            Assert.IsFalse(l.May(0, true), "once only");
            Assert.IsTrue(l.May(1, true));
        }
    }
}
