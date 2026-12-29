using System.Collections.Generic;
using FragileCargo.Core.Level;
using FragileCargo.Game.Art;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// Makes the three checkpoint camps places worth arriving at (Tools/blender/props_village.py -> Art/Own/Village): a parcel depot with its clerk behind each
    /// package pile, villagers at work and rest, laundry, animals and each camp's trade (market stall, saw yard, fishing). Everything stays 8 m or more off the
    /// centre line. People and structures go under the camp root (boxed by the collider pass); animals go under the "Decor" root (no collider).
    /// </summary>
    public static partial class AmazonSettlements
    {
        private static void BuildCampLife()
        {
            _villagerMat = null;
            VillageLife(_root.Find("Village"));
            SawmillLife(_root.Find("Sawmill"));
            RiverCampLife(_root.Find("RiverCamp"));
        }

        private static void Life(Transform parent, string id, Frame f, float lat, float fwd, float yaw)
        {
            GameObject g = Prop(parent, "Own_Prop_" + id, P(f, lat, fwd), yaw + 180f);   // the village models' fronts import as -z
            if (g == null) { Debug.LogWarning("[LIFE] missing " + id); return; }
            if (id.StartsWith("Villager")) Animate(g, id, Quaternion.Euler(0f, yaw, 0f) * Vector3.forward);
            else SplitByMaterial(g);
        }

        private static Material _villagerMat;

        private static readonly string[] VillagerRoles = { "Wood", "WoodDark", "Metal", "Dark", "Rope", "Burlap", "Cream", "Skin", "Olive", "Orange", "Teal", "RedPaint" };

        /// <summary>All roles a villager wears in one tiny palette strip, so each moving villager costs one draw (two with a waving / sawing part).</summary>
        private static Material VillagerMaterial()
        {
            if (_villagerMat != null) return _villagerMat;
            var tex = new Texture2D(VillagerRoles.Length, 1, TextureFormat.RGBA32, false) { name = "VillagerPalette", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            for (int i = 0; i < VillagerRoles.Length; i++) tex.SetPixel(i, 0, OwnAssets.RoleMaterial(VillagerRoles[i]).GetColor("_BaseColor"));
            tex.Apply();
            _villagerMat = new Material(OwnAssets.RoleMaterial("Skin")) { name = "VillagerPalette" };
            _villagerMat.SetColor("_BaseColor", Color.white);
            _villagerMat.SetTexture("_BaseMap", tex);
            return _villagerMat;
        }

        /// <summary>The model's meshes as one palette-coloured mesh in <paramref name="root"/>'s space.</summary>
        private static Mesh PaletteMesh(GameObject model, Transform root)
        {
            var parts = new List<CombineInstance>();
            foreach (MeshFilter mf in model.GetComponentsInChildren<MeshFilter>())
            {
                Mesh src = mf.sharedMesh;
                Material[] mats = mf.GetComponent<MeshRenderer>().sharedMaterials;
                for (int i = 0; i < src.subMeshCount && i < mats.Length; i++)
                {
                    var sub = new Mesh();
                    sub.CombineMeshes(new[] { new CombineInstance { mesh = src, subMeshIndex = i, transform = root.worldToLocalMatrix * mf.transform.localToWorldMatrix } }, true, true);
                    int role = Mathf.Max(0, System.Array.IndexOf(VillagerRoles, mats[i].name));
                    var uv = new Vector2[sub.vertexCount];
                    for (int v = 0; v < uv.Length; v++) uv[v] = new Vector2((role + 0.5f) / VillagerRoles.Length, 0.5f);
                    sub.uv = uv;
                    parts.Add(new CombineInstance { mesh = sub });
                }
            }

            var mesh = new Mesh { name = model.name + "_palette" };
            mesh.CombineMeshes(parts.ToArray(), true, false);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Transform MeshChild(Transform parent, string name, Mesh mesh)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = VillagerMaterial();
            return go.transform;
        }

        /// <summary>Re-builds a villager as root > Rig (breathes, turns) > body [+ arm pivot] and adds the idle motion (visual only; the collider stays on the root).</summary>
        private static void Animate(GameObject g, string id, Vector3 front)
        {
            Transform root = g.transform;
            Mesh body = PaletteMesh(g, root);
            var old = new List<GameObject>();
            foreach (MeshFilter mf in g.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.gameObject == g) { Object.DestroyImmediate(mf.GetComponent<MeshRenderer>()); Object.DestroyImmediate(mf); }
                else old.Add(mf.gameObject);
            }

            foreach (GameObject o in old) if (o != null) Object.DestroyImmediate(o);
            var rig = new GameObject("Rig").transform;
            rig.SetParent(root, false);
            MeshChild(rig, "Body", body);

            CampIdle.Kind kind = id.StartsWith("VillagerWave") ? CampIdle.Kind.Wave : id.StartsWith("VillagerWork") ? CampIdle.Kind.Saw : id.StartsWith("VillagerSit") ? CampIdle.Kind.Sit : CampIdle.Kind.Carry;
            Transform arm = null;
            if (kind == CampIdle.Kind.Wave || kind == CampIdle.Kind.Saw)
            {
                string part = kind == CampIdle.Kind.Wave ? "Own_Prop_VillagerWaveArm_01" : "Own_Prop_VillagerWorkArms_01";
                GameObject m = VendorProps.Spawn(part);
                if (m == null) Debug.LogWarning("[LIFE] missing " + part);
                else
                {
                    // the part was exported in the body's own frame, so it drops straight onto it
                    m.transform.SetParent(root, false);
                    m.transform.localPosition = Vector3.zero;
                    m.transform.localRotation = Quaternion.identity;
                    m.transform.localScale = Vector3.one;
                    Mesh am = PaletteMesh(m, root);
                    Object.DestroyImmediate(m);
                    // shoulder: the lower, inner end of the raised arm
                    Vector3 pivot = Vector3.zero;
                    if (kind == CampIdle.Kind.Wave)
                    {
                        Bounds b = am.bounds;
                        pivot = new Vector3(Mathf.Abs(b.min.x) < Mathf.Abs(b.max.x) ? b.min.x + 0.05f : b.max.x - 0.05f, b.min.y + 0.06f, b.center.z);
                        Vector3[] v = am.vertices;
                        for (int i = 0; i < v.Length; i++) v[i] -= pivot;
                        am.vertices = v;
                        am.RecalculateBounds();
                    }

                    arm = MeshChild(rig, "Arm", am);
                    arm.localPosition = pivot;
                }
            }

            g.AddComponent<CampIdle>().Configure(kind, rig, arm, front);
        }

        /// <summary>One renderer per material, so the visual combine pass can merge the people and props of a camp into one draw per material.</summary>
        private static void SplitByMaterial(GameObject go)
        {
            foreach (MeshFilter mf in go.GetComponentsInChildren<MeshFilter>())
            {
                var mr = mf.GetComponent<MeshRenderer>();
                Mesh src = mf.sharedMesh;
                if (mr == null || src == null || src.subMeshCount < 2) continue;
                Material[] mats = mr.sharedMaterials;
                for (int i = 0; i < src.subMeshCount && i < mats.Length; i++)
                {
                    var mesh = new Mesh { name = src.name + "_" + mats[i].name };
                    mesh.CombineMeshes(new[] { new CombineInstance { mesh = src, subMeshIndex = i, transform = Matrix4x4.identity } }, true, true);
                    var part = new GameObject("Part_" + mats[i].name);
                    part.transform.SetParent(mf.transform, false);
                    part.AddComponent<MeshFilter>().sharedMesh = mesh;
                    part.AddComponent<MeshRenderer>().sharedMaterial = mats[i];
                }

                Object.DestroyImmediate(mr);
                Object.DestroyImmediate(mf);
            }
        }

        /// <summary>The collection point: depot beside the pile (on the side the driver arrives from), its clerk behind the counter waving, a porter bringing a parcel over.</summary>
        private static void Depot(Transform camp, Frame f, float side, float fwd)
        {
            float porter = fwd < 0f ? 3.2f : -3.4f;
            float face = FaceTrack(f, side);
            Life(camp, "ParcelDepot_01", f, side * 12.6f, fwd, face);
            Life(camp, "VillagerWave_01", f, side * 12.5f, fwd - 0.4f * side, face);
            Life(camp, "VillagerCarry_01", f, side * 8.8f, porter, Toward(f, side * 8.8f, porter, side * 9f, 0f));
        }

        private static void VillageLife(Transform c)
        {
            if (c == null) return;
            Frame f = FrameAtPoint(AmazonLayout.Checkpoints[0]);
            float tr = YawOf(f.T);
            Depot(c, f, 1f, -4.4f);
            // market on the far side, laundry strung between the huts, neighbours sitting out
            Life(c, "FruitStall_01", f, 10.6f, -13.6f, FaceTrack(f, 10.6f) + 20f);
            Life(c, "VillagerSit_01", f, 9.8f, -16f, FaceTrack(f, 9.8f) - 15f);
            Life(c, "Laundry_01", f, -9.6f, 15.5f, FaceTrack(f, -9.6f) + 22f);
            Life(c, "Laundry_01", f, 10.4f, 16f, FaceTrack(f, 10.4f) - 18f);
            Life(c, "VillagerSit_01", f, -13.2f, 2.4f, Toward(f, -13.2f, 2.4f, -15f, 1f));
            Life(c, "VillagerWork_01", f, -9.2f, -2.2f, tr);
            Life(c, "VillagerWave_01", f, -8.7f, 8.8f, FaceTrack(f, -8.7f) + 25f);
            Life(_props, "Chickens_01", f, 9.0f, -6.6f, 30f);
            Life(_props, "Chickens_01", f, -8.6f, -6.2f, 160f);
            Life(_props, "Dog_01", f, 10.4f, 7.0f, tr + 140f);
        }

        private static void SawmillLife(Transform c)
        {
            if (c == null) return;
            Frame f = FrameAtPoint(AmazonLayout.Checkpoints[1]);
            float tr = YawOf(f.T);
            Depot(c, f, -1f, 9.5f);
            // two sawyers at the bench, the timber cart waiting for its load, sawdust under it all
            // out in the open yard at the sawhorses, where the road sees them (under the shed roof they were half hidden)
            Life(c, "VillagerWork_01", f, 11.2f, 8.0f, Toward(f, 11.2f, 8.0f, 10.3f, 8.0f));
            Life(c, "VillagerWork_01", f, 9.3f, 9.3f, Toward(f, 9.3f, 9.3f, 10.3f, 9.3f));
            Life(c, "TimberCart_01", f, 9.8f, 13.2f, tr + 8f);
            Life(c, "VillagerCarry_01", f, 11.0f, 11.6f, tr);
            Life(c, "Sawdust_01", f, 12.0f, 5.6f, 20f);
            Life(c, "Sawdust_01", f, 18.4f, 4.6f, 110f);
            // the sawyers' camp across the road: fire, a man resting, washing
            FirePit(c, P(f, -11.5f, -13.5f));
            Life(c, "VillagerSit_01", f, -10.2f, -11.6f, Toward(f, -10.2f, -11.6f, -11.5f, -13.5f));
            Life(c, "Laundry_01", f, -11.8f, 15f, FaceTrack(f, -11.8f) + 12f);
            Life(_props, "Dog_01", f, -9.4f, -6.0f, tr + 30f);
            Life(_props, "Chickens_01", f, -9.2f, -1.6f, 80f);
        }

        private static void RiverCampLife(Transform c)
        {
            if (c == null) return;
            Frame f = FrameAtPoint(AmazonLayout.Checkpoints[2]);
            float tr = YawOf(f.T);
            Depot(c, f, 1f, -4.4f);
            // fishing is the trade: nets drying, fish smoking, a fisher mending by the boats, cooking by the fire
            Life(c, "NetRack_01", f, -9.4f, 6.5f, FaceTrack(f, -9.4f) + 15f);
            Life(c, "NetRack_01", f, 10.2f, -18f, FaceTrack(f, 10.2f) - 20f);
            Life(c, "SmokeRack_01", f, -9.6f, -16.5f, FaceTrack(f, -9.6f));
            Life(c, "VillagerWork_01", f, -9.4f, -18.4f, Toward(f, -9.4f, -18.4f, -9.6f, -16.5f));
            Life(c, "VillagerSit_01", f, 9.0f, -6.2f, FaceTrack(f, 9f) + 20f);
            Life(c, "VillagerSit_01", f, -12.8f, -9.4f, Toward(f, -12.8f, -9.4f, -11f, -11f));
            Life(c, "Laundry_01", f, -12.4f, 2.4f, FaceTrack(f, -12.4f) - 10f);
            Life(_props, "Chickens_01", f, -8.8f, -2.8f, 200f);
            Life(_props, "Dog_01", f, 10.6f, 7.6f, tr + 210f);
        }
    }
}
