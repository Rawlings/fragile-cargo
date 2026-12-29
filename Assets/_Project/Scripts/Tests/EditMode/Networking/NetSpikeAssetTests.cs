using FishNet.Managing;
using FishNet.Managing.Object;
using FishNet.Managing.Timing;
using FishNet.Object;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FragileCargo.Networking.Tests
{
    /// <summary>Guards the generated Phase 0 net assets: a misconfigured prefab/scene fails silently at runtime, so check it here.</summary>
    public class NetSpikeAssetTests
    {
        private const string PrefabPath = "Assets/_Project/Prefabs/Vehicles/NetworkedGreyboxCar.prefab";
        private const string ScenePath = "Assets/_Project/Scenes/Game_Amazon.unity";

        [TearDown]
        public void TearDown() => EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        [Test]
        public void NetworkedCarPrefab_IsPredictedRigidbodyWithSeparateGraphics()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Assert.IsNotNull(prefab, "run Fragile Cargo > Phase 0 > Build Net Spike");

            var nob = prefab.GetComponent<NetworkObject>();
            Assert.IsNotNull(nob);
            Assert.IsTrue(nob.EnablePrediction, "prediction must be enabled on the NetworkObject");
            Assert.IsNotNull(nob.GetGraphicalObject(), "graphical object is what FishNet smooths");
            Assert.AreEqual("Graphics", nob.GetGraphicalObject().name);
            Assert.IsNotNull(prefab.GetComponent<NetworkedVehicle>());

            var vehicle = prefab.GetComponent<FragileCargo.VehiclePhysics.RaycastVehicle>();
            Assert.IsFalse(vehicle.AutoStep, "FishNet steps the vehicle; it must not step itself");
            Assert.IsFalse(vehicle.InterpolateBody, "rigidbody interpolation fights prediction smoothing");
        }

        [Test, Category("Critical")]
        public void NetworkedCarPrefab_IsRegisteredForClientSpawning()
        {
            var dpo = AssetDatabase.LoadAssetAtPath<DefaultPrefabObjects>("Assets/DefaultPrefabObjects.asset");
            var prefab = AssetDatabase.LoadAssetAtPath<NetworkObject>(PrefabPath);
            bool found = false;
            for (int i = 0; i < dpo.GetObjectCount(); i++)
            {
                if (dpo.GetObject(true, i) == prefab) found = true;
            }

            Assert.IsTrue(found, "clients cannot spawn a prefab that is not in DefaultPrefabObjects");
        }

        [Test]
        public void BargePrefab_IsPredictedRegisteredAndConfigured()
        {
            var barge = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Cargo/NetworkedBarge.prefab");
            Assert.IsNotNull(barge);
            var nob = barge.GetComponent<NetworkObject>();
            Assert.IsTrue(nob.EnablePrediction, "riders push on the barge, so it must be predicted");
            Assert.IsNotNull(nob.GetGraphicalObject());
            Assert.IsNotNull(new SerializedObject(barge.GetComponent<NetworkedBarge>()).FindProperty("_config").objectReferenceValue);

            var dpo = AssetDatabase.LoadAssetAtPath<DefaultPrefabObjects>("Assets/DefaultPrefabObjects.asset");
            bool found = false;
            for (int i = 0; i < dpo.GetObjectCount(); i++)
            {
                if (dpo.GetObject(true, i) == nob) found = true;
            }

            Assert.IsTrue(found, "NetworkedBarge must be in DefaultPrefabObjects or clients cannot spawn it");
        }

        [Test]
        public void SupportPrefab_IsRegisteredAndWiredToTheSpawner()
        {
            var support = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Vehicles/NetworkedSupport.prefab");
            Assert.IsNotNull(support);
            Assert.IsNotNull(support.GetComponent<NetworkedSupport>());
            var nob = support.GetComponent<NetworkObject>();
            Assert.IsFalse(nob.EnablePrediction, "riders are placed locally on the car; there is nothing to predict");
            Assert.IsNull(support.GetComponentInChildren<Collider>(), "a rider must not add collisions to the car");

            var dpo = AssetDatabase.LoadAssetAtPath<DefaultPrefabObjects>("Assets/DefaultPrefabObjects.asset");
            bool found = false;
            for (int i = 0; i < dpo.GetObjectCount(); i++)
            {
                if (dpo.GetObject(true, i) == nob) found = true;
            }

            Assert.IsTrue(found, "NetworkedSupport must be in DefaultPrefabObjects or clients cannot spawn it");
        }

        [Test]
        public void PlankPrefab_IsRegisteredStaticAndWiredToTheCarsPlacer()
        {
            var car = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            var plank = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Cargo/NetworkedPlank.prefab");
            Assert.IsNotNull(plank);
            var nob = plank.GetComponent<NetworkObject>();
            Assert.IsFalse(nob.EnablePrediction, "a plank is static until it breaks; the host's SyncVar carries the break");
            Assert.IsNotNull(new SerializedObject(plank.GetComponent<NetworkedPlank>()).FindProperty("_config").objectReferenceValue, "plank needs a PlankConfig");

            var placerSo = new SerializedObject(car.GetComponent<PlankPlacer>());
            Assert.AreEqual(nob, placerSo.FindProperty("_plankPrefab").objectReferenceValue, "the car's placer must spawn this plank");
            Assert.IsNotNull(placerSo.FindProperty("_config").objectReferenceValue);

            var dpo = AssetDatabase.LoadAssetAtPath<DefaultPrefabObjects>("Assets/DefaultPrefabObjects.asset");
            bool found = false;
            for (int i = 0; i < dpo.GetObjectCount(); i++)
            {
                if (dpo.GetObject(true, i) == nob) found = true;
            }

            Assert.IsTrue(found, "NetworkedPlank must be in DefaultPrefabObjects or clients cannot spawn it");
        }

        [Test, Category("Critical")]
        public void CargoPrefabs_ArePredictedRegisteredAndWiredToTheCar()
        {
            var car = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            var trailer = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Vehicles/NetworkedGreyboxTrailer.prefab");
            var crate = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Cargo/NetworkedCrate.prefab");
            Assert.IsNotNull(trailer);
            Assert.IsNotNull(crate);

            var vehicleSo = new SerializedObject(car.GetComponent<NetworkedVehicle>());
            Assert.AreEqual(trailer.GetComponent<NetworkObject>(), vehicleSo.FindProperty("_trailerPrefab").objectReferenceValue, "car must spawn the trailer");
            Assert.AreEqual(crate.GetComponent<NetworkObject>(), vehicleSo.FindProperty("_cratePrefab").objectReferenceValue, "car must spawn the crate");

            var dpo = AssetDatabase.LoadAssetAtPath<DefaultPrefabObjects>("Assets/DefaultPrefabObjects.asset");
            foreach (GameObject prefab in new[] { trailer, crate })
            {
                var nob = prefab.GetComponent<NetworkObject>();
                Assert.IsTrue(nob.EnablePrediction, prefab.name + " must be predicted");
                Assert.IsNotNull(nob.GetGraphicalObject(), prefab.name + " needs a Graphics child to smooth");
                bool found = false;
                for (int i = 0; i < dpo.GetObjectCount(); i++)
                {
                    if (dpo.GetObject(true, i) == nob) found = true;
                }

                Assert.IsTrue(found, prefab.name + " must be in DefaultPrefabObjects or clients cannot spawn it");
            }

            Assert.IsFalse(trailer.GetComponent<FragileCargo.VehiclePhysics.RaycastVehicle>().AutoStep);
            Assert.IsNotNull(new SerializedObject(trailer.GetComponent<NetworkedTrailer>()).FindProperty("_hitch").objectReferenceValue, "trailer needs a HitchConfig");
            Assert.IsNotNull(new SerializedObject(crate.GetComponent<NetworkedCrate>()).FindProperty("_config").objectReferenceValue, "crate needs a CrateConfig");
        }

        [Test]
        public void NetSpikeScene_RunsPhysicsAt50HzThroughTimeManager()
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var nm = Object.FindFirstObjectByType<NetworkManager>();
            Assert.IsNotNull(nm);
            var time = nm.GetComponent<TimeManager>();
            Assert.AreEqual(50, time.TickRate);
            Assert.AreEqual(PhysicsMode.TimeManager, time.PhysicsMode, "predicted rigidbodies need FishNet to own physics stepping");
            Assert.IsNotNull(nm.GetComponent<NetSession>());
            Assert.IsNotNull(nm.GetComponent<RoleSpawner>(), "players are spawned by role (driver / support)");
        }
    }
}
