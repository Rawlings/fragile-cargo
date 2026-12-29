using FragileCargo.Core.Level;
using NUnit.Framework;
using UnityEngine;

namespace FragileCargo.Core.Tests
{
    /// <summary>Regression: "I cannot pick up the ropes next to the bridge" (the host measured reach from the BUS, not the walking player).</summary>
    public class LootReachTests
    {
        [Test]
        public void ReachIsMeasuredFromTheBodyPassedIn()
        {
            Vector3 pile = new Vector3(100f, 5f, 100f);
            Vector3 bus = new Vector3(100f, 5f, 160f); // parked 60 m away
            Vector3 walker = new Vector3(101f, 5f, 100f);
            Assert.IsTrue(LootCatalog.InReach(walker, pile, 3f));
            Assert.IsFalse(LootCatalog.InReach(bus, pile, 3f));
        }

        [Test]
        public void ReachHasLatencySlackAndALevelLimit()
        {
            Vector3 pile = Vector3.zero;
            Assert.IsTrue(LootCatalog.InReach(new Vector3(3f + 2.4f, 0f, 0f), pile, 3f));
            Assert.IsFalse(LootCatalog.InReach(new Vector3(3f + 2.6f, 0f, 0f), pile, 3f));
            Assert.IsFalse(LootCatalog.InReach(new Vector3(0f, 4.5f, 0f), pile, 3f));
        }
    }
}
