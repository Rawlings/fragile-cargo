using System.Reflection;
using FragileCargo.FieldBuilding;
using NUnit.Framework;
using UnityEngine;

namespace FragileCargo.FieldBuilding.Tests
{
    /// <summary>Seg 94 (wadi pond): PlankAnchorPoint.LoadScaleNear used to cap at 1, so the 2.0 'sound span' scale never reached the plank and the rig snapped it (21.6 kN > 20 kN).</summary>
    public class PlankLoadScaleTests
    {
        private static PlankAnchorPoint Anchor(Vector3 pos, float scale)
        {
            var go = new GameObject("a"); go.transform.position = pos;
            var a = go.AddComponent<PlankAnchorPoint>(); a.LoadScale = scale;
            typeof(PlankAnchorPoint).GetMethod("OnEnable", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(a, null);
            return a;
        }

        [Test]
        public void SoundAnchorsRaiseTheLimitAndCrumblingOnesLowerIt()
        {
            var made = new[] { Anchor(new Vector3(500, 0, 0), 2f), Anchor(new Vector3(504, 0, 0), 2f), Anchor(new Vector3(600, 0, 0), 0.7f) };
            try
            {
                Assert.AreEqual(2f, PlankAnchorPoint.LoadScaleNear(new Vector3(502, 0, 0), 3f), 1e-4f);
                Assert.AreEqual(0.7f, PlankAnchorPoint.LoadScaleNear(new Vector3(600, 0, 0), 3f), 1e-4f);
                Assert.AreEqual(1f, PlankAnchorPoint.LoadScaleNear(new Vector3(0, 0, 0), 3f), 1e-4f);
            }
            finally { foreach (var a in made) { typeof(PlankAnchorPoint).GetMethod("OnDisable", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(a, null); Object.DestroyImmediate(a.gameObject); } }
        }
    }
}
