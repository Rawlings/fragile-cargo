using FragileCargo.Core.Economy;
using NUnit.Framework;

namespace FragileCargo.Tests.Core
{
    public sealed class CargoValueTests
    {
        [Test] public void FullIntegrityPaysBase() => Assert.AreEqual(1000, CargoValueMath.Value(1000f, 100f, 100f));
        [Test] public void HalfIntegrityPaysHalf() => Assert.AreEqual(500, CargoValueMath.Value(1000f, 50f, 100f));
        [Test] public void TrashedCargoIsWorthNothingButValid() => Assert.AreEqual(0, CargoValueMath.Value(1000f, 0f, 100f));
        [Test] public void NeverNegativeOrAboveBase()
        {
            Assert.AreEqual(0, CargoValueMath.Value(1000f, -5f, 100f));
            Assert.AreEqual(1000, CargoValueMath.Value(1000f, 500f, 100f));
        }
        [Test] public void BadInputsPayNothing() => Assert.AreEqual(0, CargoValueMath.Value(1000f, float.NaN, 100f));
    
        [Test] public void NothingAboardIsWorthNothing() => Assert.AreEqual(0, CargoValueMath.Cargo(0, 100f, 100f));
        [Test] public void FirstPackageIsOneHundred() => Assert.AreEqual(100, CargoValueMath.Cargo(1, 100f, 100f));
        [Test] public void TenPackagesIsOneThousand() => Assert.AreEqual(1000, CargoValueMath.Cargo(10, 100f, 100f));
        [Test] public void ScrapeCostsNothing() => Assert.AreEqual(100, CargoValueMath.Cargo(1, 98f, 100f));
        [Test] public void HardCrashCostsAFewDollars() => Assert.AreEqual(96, CargoValueMath.Cargo(1, 75f, 100f));
        [Test] public void WreckedCrateCostsAtMostFifteen() => Assert.AreEqual(85, CargoValueMath.Cargo(1, 0f, 100f));
        [Test] public void BadIntegrityNeverBreaksTheValue()
        {
            Assert.AreEqual(100, CargoValueMath.Cargo(1, float.NaN, 100f));
            Assert.AreEqual(100, CargoValueMath.Cargo(1, 500f, 100f));
        }
        [Test] public void ChangeText()
        {
            Assert.AreEqual("+$100", CargoValueMath.FormatChange(100));
            Assert.AreEqual("-$4", CargoValueMath.FormatChange(-4));
            Assert.AreEqual(string.Empty, CargoValueMath.FormatChange(0));
        }
    }
}
