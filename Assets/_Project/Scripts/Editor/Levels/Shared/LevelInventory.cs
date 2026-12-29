using FragileCargo.Networking;
using UnityEditor;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// Inventory workstream (INV): makes sure the car prefab carries a <see cref="VehicleInventory"/> (the shared car + trailer inventory). The runtime UI,
    /// input glue and hands HUD create themselves (see <c>InventoryInput.Install</c>), so nothing else needs wiring in the scene.
    /// The lead calls <see cref="Build(Transform)"/> from the scene builder: pass the car's root transform BEFORE it is saved as a prefab (adds the component
    /// in place), or pass null / any scene transform AFTER the prefab exists to patch the saved prefab asset. Idempotent.
    /// </summary>
    public static class LevelInventory
    {
        private const string CarPrefabPath = "Assets/_Project/Prefabs/Vehicles/NetworkedGreyboxCar.prefab";

        public static void Build(Transform root)
        {
            if (root != null && root.GetComponent<NetworkedVehicle>() != null)
            {
                if (root.GetComponent<VehicleInventory>() == null) root.gameObject.AddComponent<VehicleInventory>();
                return;
            }

            GameObject contents;
            try { contents = PrefabUtility.LoadPrefabContents(CarPrefabPath); }
            catch (System.Exception)
            {
                Debug.LogWarning("[LevelInventory] car prefab not found at " + CarPrefabPath + "; call Build with the car root before saving it.");
                return;
            }

            try
            {
                if (contents.GetComponent<VehicleInventory>() == null)
                {
                    contents.AddComponent<VehicleInventory>();
                    PrefabUtility.SaveAsPrefabAsset(contents, CarPrefabPath);
                    Debug.Log("[LevelInventory] VehicleInventory added to " + CarPrefabPath);
                }
            }
            finally { PrefabUtility.UnloadPrefabContents(contents); }
        }
    }
}
