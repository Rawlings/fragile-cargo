using UnityEngine;

namespace FragileCargo.Game.Art
{
    /// <summary>Adds the Blender-built bus interior (Resources/BusInterior.obj: seats, benches, boarding steps; Tools/blender/make_bus_interior.py) under the art root.
    /// One mesh per material role, named SeatUph / SeatPiping / SeatSteel / StepTread. Authored in art space, so identity transform. Visual only.</summary>
    internal static class BusInteriorModel
    {
        public static void Attach(Transform artRoot)
        {
            var prefab = Resources.Load<GameObject>("BusInterior");
            if (prefab == null) return;
            foreach (MeshFilter mf in prefab.GetComponentsInChildren<MeshFilter>(true))
            {
                Material m = MaterialFor(mf.sharedMesh != null ? mf.sharedMesh.name : mf.name);
                if (m == null) continue;
                var go = new GameObject("Interior_" + mf.name);
                go.transform.SetParent(artRoot, false);
                go.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = m;
            }
        }

        private static Material MaterialFor(string n)
        {
            if (n.StartsWith("SeatUph")) return ArtMaterials.Upholstery(new Color(0.70f, 0.48f, 0.30f), 0.3f);
            if (n.StartsWith("SeatPiping")) return ArtMaterials.Upholstery(new Color(0.46f, 0.30f, 0.17f), 0.35f);
            if (n.StartsWith("SeatSteel")) return ArtMaterials.Textured(ArtTextures.Steel(), new Color(0.6f, 0.6f, 0.62f), 0.35f, 0.5f);
            if (n.StartsWith("StepTread")) return ArtMaterials.Tint(new Color(0.07f, 0.07f, 0.075f));
            return null;
        }
    }
}
