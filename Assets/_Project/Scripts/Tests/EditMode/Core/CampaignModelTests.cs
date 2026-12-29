using FragileCargo.Core.Campaign;
using NUnit.Framework;

namespace FragileCargo.Core.Tests
{
    public sealed class CampaignModelTests
    {
        [Test]
        public void StartsInAmazonasAndAdvancesToDesert()
        {
            var m = new CampaignModel();
            Assert.AreEqual("Amazonas", m.Current.Id);
            m.Checkpoint = 7; m.CrateIntegrity = 40f;
            Assert.IsTrue(m.CompleteLevel());
            Assert.AreEqual("Desert", m.Current.Id);
            Assert.AreEqual(-1, m.Checkpoint);
            Assert.Less(m.CrateIntegrity, 0f);
            Assert.IsTrue(m.IsLastLevel);
            Assert.IsFalse(m.CompleteLevel(), "no level after the last");
            Assert.AreEqual(2, m.RunsCompleted);
        }

        [Test]
        public void ReconnectGetsTheSameSlotAndNewcomersTakeFreeOnes()
        {
            var m = new CampaignModel();
            Assert.AreEqual(0, m.Join("a").Slot);
            Assert.AreEqual(1, m.Join("b").Slot);
            m.Leave("a");
            Assert.AreEqual(2, m.Join("c").Slot, "a's slot stays reserved");
            Assert.AreEqual(0, m.Join("a").Slot);
            Assert.IsTrue(m.Find("a").Connected);
        }

        [Test]
        public void FullRosterEvictsTheLongestGonePlayer()
        {
            var m = new CampaignModel();
            foreach (string id in new[] { "a", "b", "c", "d" }) m.Join(id);
            m.Leave("b"); m.Leave("c");
            Assert.AreEqual(1, m.Join("e").Slot);
            Assert.IsNull(m.Find("b"));
            Assert.IsNotNull(m.Find("c"));
        }

        [Test]
        public void SaveRoundTripKeepsProgressAndSlots()
        {
            var m = new CampaignModel();
            m.Join("a"); m.Join("b");
            m.CompleteLevel();
            m.Checkpoint = 12; m.CrateIntegrity = 63.5f; m.Balance = 300;
            CampaignModel r = CampaignModel.FromSave(m.ToSave());
            Assert.AreEqual("Desert", r.Current.Id);
            Assert.AreEqual(12, r.Checkpoint);
            Assert.AreEqual(63.5f, r.CrateIntegrity, 1e-4f);
            Assert.AreEqual(300, r.Balance);
            Assert.AreEqual(1, r.Find("b").Slot);
            Assert.IsFalse(r.Find("b").Connected, "nobody is connected after a load");
            Assert.AreEqual(1, r.Join("b").Slot);
        }

        [Test]
        public void GarbageSavesClampInsteadOfThrowing()
        {
            var s = new CampaignSave { LevelIndex = 99, LevelId = "Nope", Checkpoint = -50, Balance = -5 };
            s.Players.Add(null); s.Players.Add(new CampaignPlayer { Id = "" });
            CampaignModel m = CampaignModel.FromSave(s);
            Assert.AreEqual(m.LevelCount - 1, m.LevelIndex);
            Assert.AreEqual(-1, m.Checkpoint);
            Assert.AreEqual(0, m.Balance);
            Assert.AreEqual(0, m.Players.Count);
            Assert.AreEqual("Amazonas", CampaignModel.FromSave(null).Current.Id);
        }

        [Test]
        public void SaveLevelIdBeatsIndexWhenTheCampaignWasReordered()
        {
            var s = new CampaignSave { LevelIndex = 0, LevelId = "Desert" };
            Assert.AreEqual("Desert", CampaignModel.FromSave(s).Current.Id);
        }

        [Test]
        public void SaveJsonRoundTripsWithMissingAndExtraSlots()
        {
            var m = new CampaignModel();
            m.Join("a"); m.Join("b"); m.Join("c");
            m.Checkpoint = 2; m.Balance = 40; m.CrateIntegrity = 77f;
            string json = UnityEngine.JsonUtility.ToJson(m.ToSave());

            // plain round trip: same slots, same progress
            CampaignModel r = CampaignModel.FromSave(UnityEngine.JsonUtility.FromJson<CampaignSave>(json));
            Assert.AreEqual(0, r.Find("a").Slot); Assert.AreEqual(1, r.Find("b").Slot); Assert.AreEqual(2, r.Find("c").Slot);
            Assert.AreEqual(2, r.Checkpoint); Assert.AreEqual(40, r.Balance); Assert.AreEqual(77f, r.CrateIntegrity, 0.01f);

            // missing slot: the file lost player b; a and c keep their seats and a newcomer takes the hole
            CampaignSave missing = UnityEngine.JsonUtility.FromJson<CampaignSave>(json);
            missing.Players.RemoveAt(1);
            CampaignModel mm = CampaignModel.FromSave(UnityEngine.JsonUtility.FromJson<CampaignSave>(UnityEngine.JsonUtility.ToJson(missing)));
            Assert.AreEqual(2, mm.Players.Count);
            Assert.AreEqual(2, mm.Find("c").Slot);
            Assert.AreEqual(1, mm.Join("d").Slot, "the freed seat is reused");

            // extra slots: unknown JSON fields are ignored; a duplicate id, a null/empty id, a clashing seat and an out-of-range seat never corrupt the table
            string extra = json.Replace("\"Players\":[", "\"FutureField\":123,\"Players\":[{\"Id\":\"a\",\"Slot\":3},{\"Id\":\"\",\"Slot\":1},{\"Id\":\"x\",\"Slot\":1},{\"Id\":\"y\",\"Slot\":99},");
            CampaignModel em = CampaignModel.FromSave(UnityEngine.JsonUtility.FromJson<CampaignSave>(extra));
            var seats = new System.Collections.Generic.HashSet<int>();
            for (int i = 0; i < em.Players.Count; i++) Assert.IsTrue(seats.Add(em.Players[i].Slot), "two players share seat " + em.Players[i].Slot);
            Assert.AreEqual(3, em.Find("a").Slot, "the first entry for an id wins");
            Assert.IsNotNull(em.Find("x")); Assert.IsNotNull(em.Find("y"));
            foreach (int s in seats) Assert.Less(s, CampaignModel.MaxSlots);
        }

        [Test]
        public void LastDeliveryCompletesTheCampaignAndFilesStats()
        {
            var m = new CampaignModel();
            m.NoteRecovery(true); m.NoteRecovery(false);
            Assert.IsTrue(m.CompleteLevel(0.8f, 250f, 40, out LevelRecord a));
            Assert.AreEqual(1, a.Falls); Assert.AreEqual(2, a.Recoveries);
            Assert.IsFalse(m.Complete);
            m.NoteRecovery(true); m.NoteRecovery(true);
            Assert.IsFalse(m.CompleteLevel(0.5f, 300f, 20, out LevelRecord b));
            Assert.IsTrue(m.Complete);
            Assert.AreEqual("Desert", m.Current.Id, "stays on the last level");
            Assert.AreEqual(2, m.Stats.LevelsDelivered);
            Assert.AreEqual(3, m.Stats.TotalFalls);
            Assert.AreEqual(4, m.Stats.TotalRecoveries);
            Assert.AreEqual(550f, m.Stats.TotalSeconds, 0.01f);
            Assert.AreEqual(0.65f, m.Stats.AverageIntegrity, 0.001f);
            Assert.AreEqual(60, m.Stats.TotalPayout);
        }

        [Test]
        public void CompleteFlagAndStatsSurviveSaveRoundTrip()
        {
            var m = new CampaignModel();
            m.Join("a"); m.Join("b");
            m.NoteRecovery(true);
            m.CompleteLevel(0.9f, 100f, 10, out _);
            m.CompleteLevel(0.4f, 200f, 5, out _);
            CampaignModel r = CampaignModel.FromSave(m.ToSave());
            Assert.IsTrue(r.Complete);
            Assert.AreEqual(2, r.Stats.LevelsDelivered);
            Assert.AreEqual(1, r.Stats.TotalFalls);
            Assert.AreEqual("Amazonas", r.Stats.Levels[0].LevelId);
            Assert.AreEqual(2, r.Players.Count);
        }

        [Test]
        public void CompleteFlagOnAnEarlyLevelIsIgnoredAndBadStatsAreCleaned()
        {
            var save = new CampaignSave { LevelIndex = 0, LevelId = "Amazonas", Complete = true };
            save.Stats.Levels.Add(null);
            save.Stats.Levels.Add(new LevelRecord { LevelId = "x", IntegrityFraction = 7f, Seconds = -3f, Payout = -1, Falls = 5, Recoveries = 1 });
            save.Stats.PendingFalls = -4;
            CampaignModel m = CampaignModel.FromSave(save);
            Assert.IsFalse(m.Complete);
            Assert.AreEqual(1, m.Stats.LevelsDelivered);
            Assert.AreEqual(1f, m.Stats.Levels[0].IntegrityFraction);
            Assert.AreEqual(0f, m.Stats.Levels[0].Seconds);
            Assert.AreEqual(5, m.Stats.Levels[0].Recoveries, "a fall is also a recovery");
            Assert.AreEqual(0, m.Stats.PendingFalls);
            Assert.IsNotNull(CampaignModel.FromSave(new CampaignSave { Stats = null }).Stats);
        }

        [Test]
        public void RestartIsANewCampaignAtLevelZeroKeepingTheSeats()
        {
            var m = new CampaignModel();
            m.Join("a"); m.Join("b");
            m.Balance = 99; m.Checkpoint = 4;
            m.CompleteLevel(1f, 10f, 1, out _); m.CompleteLevel(1f, 10f, 1, out _);
            m.Restart();
            Assert.IsFalse(m.Complete);
            Assert.AreEqual("Amazonas", m.Current.Id);
            Assert.AreEqual(0, m.Stats.LevelsDelivered);
            Assert.AreEqual(0, m.Balance); Assert.AreEqual(-1, m.Checkpoint); Assert.AreEqual(0, m.RunsCompleted);
            Assert.AreEqual(1, m.Find("b").Slot);
        }

        [Test]
        public void EndingTextIsNeutralAndAlwaysShowsTheEdgeRow()
        {
            var s = new CampaignStats();
            Assert.AreEqual("Times you drove off the edge", EndingText.TotalRows(s)[2][0]);
            s.NoteRecovery(true); s.NoteRecovery(false); s.NoteRecovery(false);
            LevelRecord r = s.CloseLevel("Amazonas", 0.824f, 252f, 10);
            Assert.AreEqual("Amazonas delivered: cargo 82%, 4:12, 1 fall", EndingText.LevelLine(r));
            Assert.AreEqual("1", EndingText.TotalRows(s)[2][1]);
            Assert.AreEqual("2", EndingText.TotalRows(s)[3][1]);
            Assert.AreEqual("One trip over the edge. It happens.", EndingText.Remark(s));
            Assert.AreEqual("1:01:05", EndingText.FormatTime(3665f));
            Assert.AreEqual("0:00", EndingText.FormatTime(float.NaN));
        }

        [Test]
        public void CompleteSaveJsonRoundTrips()
        {
            var m = new CampaignModel();
            m.NoteRecovery(true);
            m.CompleteLevel(0.9f, 100f, 10, out _);
            m.CompleteLevel(0.4f, 200f, 5, out _);
            CampaignModel r = CampaignModel.FromSave(UnityEngine.JsonUtility.FromJson<CampaignSave>(UnityEngine.JsonUtility.ToJson(m.ToSave())));
            Assert.IsTrue(r.Complete);
            Assert.AreEqual(1, r.Stats.TotalFalls);
            Assert.AreEqual(2, r.Stats.LevelsDelivered);
        }
    }
}
