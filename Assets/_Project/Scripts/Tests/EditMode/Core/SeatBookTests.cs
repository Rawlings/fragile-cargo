using FragileCargo.Core;
using NUnit.Framework;

namespace FragileCargo.Tests.Core
{
    public class SeatBookTests
    {
        private static readonly float[] X = { -0.7f, 0.7f, -1.0f, 1.3f };
        private static readonly float[] Z = { 1.6f, 1.6f, -0.25f, -2.1f };

        [Test]
        public void SittingInTheDriverSeatMakesYouTheDriver()
        {
            var b = new SeatBook(4);
            Assert.AreEqual(SeatBook.NoPlayer, b.DriverId);
            Assert.AreEqual(SitResult.Ok, b.TrySit(7, SeatBook.DriverSeat));
            Assert.AreEqual(7, b.DriverId);
            Assert.AreEqual(SitResult.Ok, b.TrySit(8, 1));
            Assert.AreEqual(7, b.DriverId);
        }

        [Test]
        public void DriverSeatCanOnlyBeTakenWhenEmpty()
        {
            var b = new SeatBook(4);
            b.TrySit(1, 0);
            Assert.AreEqual(SitResult.Taken, b.TrySit(2, 0));
            Assert.AreEqual(1, b.DriverId);
            Assert.IsTrue(b.Stand(1));
            Assert.AreEqual(SitResult.Ok, b.TrySit(2, 0));
            Assert.AreEqual(2, b.DriverId);
        }

        [Test]
        public void OneSeatPerPlayerAndBadSeatsRefused()
        {
            var b = new SeatBook(4);
            b.TrySit(1, 2);
            Assert.AreEqual(SitResult.AlreadySeated, b.TrySit(1, 3));
            Assert.AreEqual(SitResult.InvalidSeat, b.TrySit(5, 9));
            Assert.AreEqual(SitResult.InvalidSeat, b.TrySit(5, -1));
            Assert.IsFalse(b.Stand(99));
        }

        [Test]
        public void RestoreRebuildsFromReplicatedSeats()
        {
            var b = new SeatBook(4);
            b.Restore(3, 1);
            b.Restore(4, 1); // duplicate ignored
            Assert.AreEqual(3, b.OccupantOf(1));
            Assert.AreEqual(1, b.SeatOf(3));
            Assert.AreEqual(SeatBook.NoSeat, b.SeatOf(4));
        }

        [Test]
        public void PickSeatChoosesNearestFreeSeatOnTheCabinFloor()
        {
            var b = new SeatBook(4);
            Assert.AreEqual(0, b.PickSeat(X, Z, -0.5f, 0.54f, 1.4f, 0.54f, 1.3f, 0.45f, 1f));
            Assert.AreEqual(1, b.PickSeat(X, Z, 0.5f, 0.54f, 1.4f, 0.54f, 1.3f, 0.45f, 1f));
            b.TrySit(1, 1);
            Assert.AreEqual(0, b.PickSeat(X, Z, 0.2f, 0.54f, 1.4f, 0.54f, 1.3f, 0.45f, 1f)); // nearest is taken, the free one is picked
            b.TrySit(2, 0);
            Assert.AreEqual(SeatBook.NoSeat, b.PickSeat(X, Z, 0.2f, 0.54f, 1.4f, 0.54f, 1.3f, 0.45f, 1f));
        }

        [Test]
        public void PickSeatRefusesGroundRoofAndFarAway()
        {
            var b = new SeatBook(4);
            Assert.AreEqual(SeatBook.NoSeat, b.PickSeat(X, Z, 1.3f, -0.65f, -2.1f, 0.54f, 1.3f, 0.45f, 1f)); // outside on the ground by the rear bench
            Assert.AreEqual(SeatBook.NoSeat, b.PickSeat(X, Z, 1.3f, 4.0f, -2.1f, 0.54f, 1.3f, 0.45f, 1f));   // on the roof
            Assert.AreEqual(SeatBook.NoSeat, b.PickSeat(X, Z, 0f, 0.54f, -6f, 0.54f, 1.3f, 0.45f, 1f));      // far behind
            Assert.AreEqual(3, b.PickSeat(X, Z, 0.6f, 0.54f, -2.0f, 0.54f, 1.3f, 0.45f, 1f));
        }

        [Test]
        public void DriverlessBusBrakesGentlyThenParks()
        {
            Assert.Less(DriverlessBrake.Axis(15f), 0f);
            Assert.Greater(DriverlessBrake.Axis(-15f), 0f);
            Assert.AreEqual(0f, DriverlessBrake.Axis(0.5f));
            Assert.IsTrue(DriverlessBrake.Park(0.5f));
            Assert.IsFalse(DriverlessBrake.Park(10f));
            Assert.Greater(DriverlessBrake.Axis(15f), -1f); // never a full lock
        }
    }
}

namespace FragileCargo.Core.Tests
{
    public class SeatLayoutScaleTests
    {
        [Test]
        public void SeatAndStandAnchorsStayInsideTheCabinForEveryBusScale()
        {
            for (float k = 1.0f; k <= 1.701f; k += 0.1f)
            {
                for (int i = 0; i < BusSeatLayout.Count; i++)
                {
                    foreach (UnityEngine.Vector3 art in new[] { BusSeatLayout.HipArt(i), BusSeatLayout.StandArt(i) })
                    {
                        UnityEngine.Vector3 l = BusSeatLayout.ToGraphicsLocal(art, k);
                        Assert.LessOrEqual(UnityEngine.Mathf.Abs(l.x), 0.98f * k, "x seat " + i + " k " + k);
                        Assert.That(l.z, Is.InRange(-2.7f * k, 1.6f * k), "z seat " + i + " k " + k);
                    }
                }
            }
        }
    }
}
