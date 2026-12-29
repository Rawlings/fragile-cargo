using FragileCargo.VehiclePhysics;
using FragileCargo.VehiclePhysics.Greybox;
using NUnit.Framework;
using UnityEngine;

namespace FragileCargo.CargoSystem.Tests
{
    /// <summary>Packages on the flatbed must survive a hard sideways/tail shove thanks to the stake rails and grippy material.</summary>
    public class DeckRailTests
    {
        private const float Dt = 0.02f;

        [Test]
        public void Packages_StayOnDeck_ThroughHardSlideAndBumps()
        {
            SimulationMode prev = Physics.simulationMode;
            Physics.simulationMode = SimulationMode.Script;
            var ground = new GameObject("G");
            ground.transform.position = new Vector3(0f, -0.5f, 0f);
            ground.AddComponent<BoxCollider>().size = new Vector3(4000f, 1f, 4000f);
            var cfg = ScriptableObject.CreateInstance<VehicleConfig>();
            cfg.ApplyTrailerPreset();
            RaycastVehicle trailer = GreyboxVehicleBuilder.Build(cfg, GreyboxVehicleBuilder.TrailerLayout, new Vector3(0f, 1.1f, 0f), Quaternion.identity, name: "T");
            trailer.AutoStep = false;
            Assert.IsNotNull(trailer.transform.Find("StandRailL"));
            var mat = new PhysicsMaterial("PB") { dynamicFriction = 1.3f, staticFriction = 1.6f, bounciness = 0.05f, frictionCombine = PhysicsMaterialCombine.Maximum, bounceCombine = PhysicsMaterialCombine.Minimum };
            var boxes = new GameObject[9];
            for (int i = 0; i < boxes.Length; i++)
            {
                var b = new GameObject("Pkg" + i);
                b.transform.position = trailer.transform.TransformPoint(new Vector3(-0.66f + 0.66f * (i % 3), 0.21f + 0.23f, -0.99f + 0.66f * (i / 3)));
                var rb = b.AddComponent<Rigidbody>(); rb.mass = 6f; rb.linearDamping = 0.15f; rb.angularDamping = 1.2f;
                var c = b.AddComponent<BoxCollider>(); c.size = new Vector3(0.58f, 0.45f, 0.58f); c.sharedMaterial = mat;
                boxes[i] = b;
            }

            Physics.SyncTransforms();
            for (int i = 0; i < 100; i++) { trailer.SetInput(default); trailer.Step(Dt); Physics.Simulate(Dt); }
            TestContext.WriteLine("settled pkg0 local " + trailer.transform.InverseTransformPoint(boxes[4].transform.position) + " chassis " + trailer.GetComponent<BoxCollider>().center + trailer.GetComponent<BoxCollider>().size + " trailerY " + trailer.transform.position.y);
            // Hard slalom + bumps: ~0.9 g lateral shoves flipping every second, a 1 m/s kerb bump every 2 s, a 0.7 g emergency brake/launch.
            for (int i = 0; i < 500; i++)
            {
                float sign = (i / 50) % 2 == 0 ? 1f : -1f;
                Vector3 v = trailer.Body.linearVelocity;
                v.x += sign * 9f * Dt;
                v.z += ((i / 100) % 2 == 0 ? -1f : 1f) * 7f * Dt;
                if (i % 100 == 0) v.y += 1f;
                trailer.Body.linearVelocity = v;
                trailer.SetInput(default); trailer.Step(Dt); Physics.Simulate(Dt);
            }

            TestContext.WriteLine("trailer up.y=" + trailer.transform.up.y + " pos=" + trailer.transform.position);
            int off = 0;
            foreach (GameObject b in boxes)
            {
                Vector3 l = trailer.transform.InverseTransformPoint(b.transform.position);
                TestContext.WriteLine("pkg local " + l);
                if (Mathf.Abs(l.x) > 1.6f || Mathf.Abs(l.z) > 2.6f || l.y < 0f) off++;
            }

            foreach (GameObject b in boxes) Object.DestroyImmediate(b);
            Object.DestroyImmediate(trailer.gameObject);
            Object.DestroyImmediate(ground);
            Object.DestroyImmediate(cfg);
            Physics.simulationMode = prev;
            Assert.AreEqual(0, off, "packages that left the deck");
        }
    }
}
