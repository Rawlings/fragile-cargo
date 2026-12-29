using System.Collections.Generic;
using FragileCargo.Core.Level;
using FragileCargo.Game.Art;
using NUnit.Framework;
using UnityEngine;

namespace FragileCargo.Game.Tests
{
    /// <summary>Beat props must sit ON the pyramid surface (not below or above it, not off the terrace) and carry real textured art, never flat greybox.</summary>
    public class PyramidBeatPropsTests
    {
        [Test]
        public void EveryBeatPropRestsOnTheTerraceSurface()
        {
            int checkedProps = 0;
            for (int lap = 0; lap < PyramidLayout.Laps; lap++)
            {
                PyramidBeat b = PyramidBeats.For(lap);
                var pts = new List<Vector3>();
                if (b.Type == PyramidBeatType.Drums || b.Type == PyramidBeatType.Gauntlet)
                {
                    float f = b.Type == PyramidBeatType.Gauntlet ? PyramidBeats.FracAlong(lap, b.Fraction, b.Length * 0.25f) : b.Fraction;
                    var pos = new Vector3[3]; PyramidBeats.DrumPoints(lap, f, pos, new float[3]); pts.AddRange(pos);
                }

                if (b.Type == PyramidBeatType.Bounce) pts.Add(PyramidBeats.BouncePoint(lap, b.Fraction));
                foreach (Vector3 p in pts)
                {
                    checkedProps++;
                    Assert.AreEqual(PyramidLayout.Height(p.x, p.z), p.y, 0.05f, "lap " + lap + " prop is not on the surface");
                    Assert.IsTrue(PyramidLayout.Terrace(p.x, p.z, out int k, out _) && k == lap, "lap " + lap + " prop is on terrace " + k);
                    Assert.IsFalse(PyramidLayout.InParapet(p.x, p.z), "lap " + lap + " prop sits in the breakable parapet");
                }
            }

            Assert.Greater(checkedProps, 10);
        }

        [TestCase(PropArt.PropKind.Log, 0.84f, 0.84f, 6.4f), TestCase(PropArt.PropKind.Barrel, 0.56f, 0.6f, 0.56f)]
        public void RuntimePropArtIsTexturedAndRestsOnItsOrigin(PropArt.PropKind kind, float x, float y, float z)
        {
            var go = new GameObject("P"); var gfx = new GameObject("Graphics"); gfx.transform.SetParent(go.transform, false);
            try
            {
                var art = go.AddComponent<PropArt>(); art.Configure(kind, new Vector3(x, y, z));
                typeof(PropArt).GetMethod("Awake", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(art, null);
                var r = go.GetComponentInChildren<MeshRenderer>();
                Assert.IsNotNull(r, "no mesh built");
                Assert.IsTrue(r.sharedMaterials[0] != null && r.sharedMaterials[0].mainTexture != null, kind + " body is untextured");   // slot 1 is the plain dark hoop steel by design
                Bounds bb = r.bounds;
                Assert.That(bb.min.y, Is.InRange(-y * 0.65f, 0.05f), "mesh hangs above its origin");
                Assert.That(bb.max.y, Is.InRange(0.05f, y * 1.3f), "mesh sits below its origin");
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
