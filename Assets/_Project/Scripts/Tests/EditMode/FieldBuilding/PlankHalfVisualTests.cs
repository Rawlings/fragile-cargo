using NUnit.Framework;
using UnityEngine;

namespace FragileCargo.FieldBuilding.Tests
{
    /// <summary>The broken halves of a plank must carry the deck model at the collider's thickness: a fixed Y scale made the art float or sink when the config thickness differs from the model's 0.15 m slab.</summary>
    public class PlankHalfVisualTests
    {
        [Test]
        public void DeckModel_HalfScaleFollowsColliderThickness()
        {
            var mesh = new Vector3(3.8f, 0.215f, 6f);   // slab 0.15 + battens + straps
            Vector3 s = Plank.HalfVisualScale(mesh, new Vector3(3.8f, 0.15f, 2.98f));
            Assert.AreEqual(1f, s.y, 1e-4f, "default thickness keeps the slab at collider size");
            Assert.AreEqual(2f, Plank.HalfVisualScale(mesh, new Vector3(3.8f, 0.30f, 2.98f)).y, 1e-4f, "double thickness doubles the slab");
            Assert.AreEqual(2.98f / 6f, s.z, 1e-4f);
        }

        [Test]
        public void UnitMesh_ScalesToCollider()
        {
            Assert.AreEqual(new Vector3(3.8f, 0.15f, 3f), Plank.HalfVisualScale(Vector3.one, new Vector3(3.8f, 0.15f, 3f)));
        }
    }
}
