using FragileCargo.VehiclePhysics;
using NUnit.Framework;
using UnityEngine;

namespace FragileCargo.Networking.Tests
{
    public class NetworkingPureTests
    {
        [Test]
        public void InputQuantizer_RoundTripsWithinOneStepAndIsIdempotent()
        {
            var raw = new VehicleInput { Throttle = 0.7345f, Steer = -0.3333f, Brake = 0.5f, Handbrake = true };
            VehicleInput once = InputQuantizer.Dequantize(InputQuantizer.Quantize(raw));
            VehicleInput twice = InputQuantizer.Dequantize(InputQuantizer.Quantize(once));

            Assert.AreEqual(raw.Throttle, once.Throttle, 1f / 127f);
            Assert.AreEqual(raw.Steer, once.Steer, 1f / 127f);
            Assert.AreEqual(raw.Brake, once.Brake, 1f / 255f);
            Assert.IsTrue(once.Handbrake);
            // Server and owner both simulate the dequantised value: re-quantising it must not drift.
            Assert.AreEqual(once.Throttle, twice.Throttle);
            Assert.AreEqual(once.Steer, twice.Steer);
            Assert.AreEqual(once.Brake, twice.Brake);
        }

        [Test]
        public void InputQuantizer_ClampsAndNeutralisesGarbage()
        {
            QuantizedVehicleInput q = InputQuantizer.Quantize(new VehicleInput { Throttle = 9f, Steer = float.NaN, Brake = -2f });
            Assert.AreEqual(127, q.Throttle);
            Assert.AreEqual(0, q.Steer);
            Assert.AreEqual(0, q.Brake);
        }

        [Test]
        public void NetworkConditions_SplitsRoundTripIntoPerDirectionHalves()
        {
            NetworkConditions typical = NetworkConditions.Typical;
            Assert.AreEqual(50, typical.OneWayLatencyMs);
            double perDirection = typical.PerDirectionLoss;
            Assert.AreEqual(typical.RoundTripLoss, 1d - (1d - perDirection) * (1d - perDirection), 1e-9, "two directions must recombine to the quoted loss");
            Assert.IsTrue(NetworkConditions.Perfect.IsPerfect);
            Assert.IsFalse(typical.IsPerfect);
            Assert.AreEqual(0d, NetworkConditions.Perfect.PerDirectionLoss);
        }

        [Test]
        public void NetworkConditions_ParseIsCaseInsensitiveAndPresetsAreOrdered()
        {
            Assert.IsTrue(NetworkConditions.TryParse("tYpIcAl", out NetworkConditions c));
            Assert.AreEqual(100, c.RttMs);
            Assert.IsFalse(NetworkConditions.TryParse("nope", out _));
            for (int i = 1; i < NetworkConditions.All.Length; i++)
            {
                Assert.GreaterOrEqual(NetworkConditions.All[i].RttMs, NetworkConditions.All[i - 1].RttMs, "presets must get worse");
            }

            var clamped = new NetworkConditions("x", -5, 3f, -1f);
            Assert.AreEqual(0, clamped.RttMs);
            Assert.AreEqual(1f, clamped.RoundTripLoss);
            Assert.AreEqual(0f, clamped.OutOfOrder);
        }

        [Test]
        public void ReconcileStats_ComputesPercentilesCountsAndSurvivesNaN()
        {
            var stats = new ReconcileStats();
            Assert.AreEqual(0f, stats.Percentile(0.95f));
            for (int i = 1; i <= 100; i++) stats.Record(i / 100f); // 0.01 .. 1.00
            Assert.AreEqual(100, stats.Count);
            Assert.AreEqual(0.95f, stats.Percentile(0.95f), 1e-4f);
            Assert.AreEqual(1f, stats.Max, 1e-6f);
            Assert.AreEqual(75, stats.CountAbove(0.25f));

            stats.Record(float.NaN);
            stats.RecordUnmatched();
            Assert.AreEqual(101, stats.Count);
            Assert.AreEqual(1, stats.Unmatched);
            Assert.AreEqual(float.MaxValue, stats.Max, "NaN must read as catastrophic, not as zero");
        }

        [Test]
        public void ReconcileStats_CountsRunsOfBigErrorsAsOneEvent()
        {
            var stats = new ReconcileStats();
            foreach (float e in new[] { 0.01f, 0.4f, 0.4f, 0.4f, 0.02f, 0.5f, 0.01f, 0.3f, 0.3f })
            {
                stats.Record(e);
            }

            Assert.AreEqual(6, stats.CountAbove(0.25f), "per-reconcile count");
            Assert.AreEqual(3, stats.CountEventsAbove(0.25f), "a run of consecutive big errors is one rubber-band event");
            stats.RecordSlip();
            Assert.AreEqual(1, stats.Slips);
        }

        [Test]
        public void ReconcileHistory_ScoresExactMatchSlipAndMissingTicks()
        {
            var h = new ReconcileHistory();
            for (uint t = 100; t < 110; t++) h.Record(t, new Vector3(0f, 0f, t * 0.4f), Quaternion.Euler(0f, t, 0f));

            Assert.IsTrue(h.TryScore(105, new Vector3(0f, 0f, 105 * 0.4f), Quaternion.Euler(0f, 105f, 0f), out float pos, out float angle, out bool slipped));
            Assert.AreEqual(0f, pos, 1e-5f);
            Assert.AreEqual(0f, angle, 1e-3f);
            Assert.IsFalse(slipped);

            // Server state is really the state of tick 106 but labelled 105: scored against the neighbour and flagged as a slip.
            Assert.IsTrue(h.TryScore(105, new Vector3(0f, 0f, 106 * 0.4f), Quaternion.Euler(0f, 106f, 0f), out pos, out angle, out slipped));
            Assert.IsTrue(slipped);
            Assert.AreEqual(0f, pos, 1e-5f);

            // A genuine error stays an error (no neighbour matches).
            Assert.IsTrue(h.TryScore(105, new Vector3(3f, 0f, 105 * 0.4f), Quaternion.identity, out pos, out _, out slipped));
            Assert.IsFalse(slipped);
            Assert.AreEqual(3f, pos, 1e-4f);

            Assert.IsFalse(h.TryScore(500, Vector3.zero, Quaternion.identity, out _, out _, out _), "tick never recorded");
        }

        [Test]
        public void LaunchOptions_ParsesRoleAddressPortConditionAndSmoke()
        {
            LaunchOptions o = LaunchOptions.Parse(new[] { "game.exe", "-CLIENT", "-address", "10.0.0.5", "-port", "9000", "-netcond", "Poor", "-autodrive", "-smoke", "12.5" });
            Assert.AreEqual(LaunchMode.Client, o.Mode);
            Assert.AreEqual("10.0.0.5", o.Address);
            Assert.AreEqual(9000, o.Port);
            Assert.AreEqual("Poor", o.ConditionName);
            Assert.IsTrue(o.AutoDrive);
            Assert.AreEqual(12.5f, o.SmokeSeconds, 1e-4f);
        }

        [Test]
        public void LaunchOptions_SteamIsOffUnlessAsked()
        {
            Assert.IsFalse(LaunchOptions.Parse(new[] { "-host" }).Steam);
            LaunchOptions o = LaunchOptions.Parse(new[] { "-client", "-steam", "-address", "76561198000000000" });
            Assert.IsTrue(o.Steam);
            Assert.AreEqual("76561198000000000", o.Address);
        }

        [Test]
        public void LaunchOptions_DefaultsAndBadValues()
        {
            LaunchOptions o = LaunchOptions.Parse(new[] { "-port", "notanumber", "-smoke", "x", "-address" });
            Assert.AreEqual(LaunchMode.None, o.Mode);
            Assert.AreEqual("127.0.0.1", o.Address);
            Assert.AreEqual(7770, o.Port);
            Assert.AreEqual(0f, o.SmokeSeconds);
            Assert.AreEqual(LaunchMode.None, LaunchOptions.Parse(null).Mode);
        }

        [Test]
        public void DebugGate_RejectsReleasePlayers()
        {
            Assert.IsFalse(DebugGate.Allowed(false, false), "debug RPCs/dev warps must reject in a release player");
            Assert.IsTrue(DebugGate.Allowed(true, false));
            Assert.IsTrue(DebugGate.Allowed(false, true));
        }
    }
}
