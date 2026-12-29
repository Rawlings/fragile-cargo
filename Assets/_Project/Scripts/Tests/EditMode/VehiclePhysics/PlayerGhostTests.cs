using FragileCargo.VehiclePhysics;
using NUnit.Framework;
using UnityEngine;

namespace FragileCargo.VehiclePhysics.Tests
{
    /// <summary>A walking player must never shove the rig: the capsule is an immovable object to PhysX.</summary>
    public class PlayerGhostTests
    {
        private SimulationMode _mode;

        [SetUp] public void SetUp() { _mode = Physics.simulationMode; Physics.simulationMode = SimulationMode.Script; }
        [TearDown] public void TearDown() { Physics.simulationMode = _mode; }

        [Test, Category("Critical")]
        public void BusDrivenIntoAPlayerCapsule_KeepsItsPath()
        {
            float without = DisplacedBy(ghost: false), with = DisplacedBy(ghost: true);
            TestContext.WriteLine("sideways/vertical push without ghost=" + without + " with=" + with);
            Assert.Greater(without, 0.2f, "the capsule should disturb an unfiltered body, or this test proves nothing");
            Assert.Less(with, 0.05f);
        }

        private static float DisplacedBy(bool ghost)
        {
            var bus = new GameObject("rig", typeof(BoxCollider), typeof(Rigidbody));
            var person = new GameObject("player", typeof(CharacterController));
            var origin = new Vector3(0f, 500f, 0f);
            bus.GetComponent<BoxCollider>().size = new Vector3(2f, 1f, 4f);
            var rb = bus.GetComponent<Rigidbody>();
            rb.mass = 2800f;
            rb.useGravity = false;
            bus.transform.position = origin;
            var cc = person.GetComponent<CharacterController>();
            cc.radius = 0.3f;
            cc.height = 1.8f;
            person.transform.position = origin + new Vector3(0.9f, 0f, 0.5f); // inside the hull, off centre
            Physics.SyncTransforms();
            if (ghost) { PlayerGhost.RegisterRig(rb); PlayerGhost.RegisterPlayer(cc); cc.enabled = false; cc.enabled = true; PlayerGhost.RegisterPlayer(cc); } // as after standing up from a seat
            for (int i = 0; i < 25; i++) Physics.Simulate(0.02f);
            float moved = Vector3.Distance(rb.position, origin);
            Object.DestroyImmediate(bus);
            Object.DestroyImmediate(person);
            return moved;
        }
    }
}
