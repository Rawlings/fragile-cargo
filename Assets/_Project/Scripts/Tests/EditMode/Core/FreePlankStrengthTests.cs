using System.Linq;
using FragileCargo.Core.Build;
using NUnit.Framework;

namespace FragileCargo.Tests.Core
{
    /// <summary>
    /// Guards the plank strength tuning (2026-12-17: Long Plank 36000 -> 80000 because scripted solves snapped it at up to 129 % load with car + trailer).
    /// A short Plank must still snap under the car (that is its design: "short planks are for bridging small gaps / people"), the Long Plank must carry the rig.
    /// If you change these, re-run `Tools/route_seg.py --solve` on the barricade and culvert segments.
    /// </summary>
    public sealed class FreePlankStrengthTests
    {
        private static FreePieceDef Def(BuildKind kind) => FreePieceDef.Defaults().First(d => d.Kind == kind);

        [Test]
        public void LongPlankIsStrongerThanLogAndShortPlank()
        {
            float plank = Def(BuildKind.FreePlank).BendCapacity, log = Def(BuildKind.FreeLog).BendCapacity, longPlank = Def(BuildKind.FreeLongPlank).BendCapacity;
            Assert.Greater(longPlank, log, "the Long Plank is the one piece that carries car + trailer over a 1.7 m ditch");
            Assert.Greater(log, plank);
        }

        [Test]
        public void LongPlankStaysInTheTunedBand()
        {
            float c = Def(BuildKind.FreeLongPlank).BendCapacity;
            Assert.GreaterOrEqual(c, 70000f, "below this the scripted culvert/barricade solves snapped the plank");
            Assert.LessOrEqual(c, 120000f, "above this a single plank trivialises every gap");
        }

        [Test]
        public void ShortPlankStillSnapsUnderTheCar()
        {
            Assert.LessOrEqual(Def(BuildKind.FreePlank).BendCapacity, 8000f);
        }
    }
}
