using FragileCargo.Core.Level;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// Harbour landmarks (Tools/blender/props_harbour.py -> Art/Own/Harbour): warehouse with a smoking chimney, jib crane over the water, container yard and an intact lamp-lit pier.
    /// They sit on the north bank outside the raft corridor (x -10..10) and are solid (the parent is not a "Decor" root).
    /// </summary>
    public static partial class AmazonSettlements
    {
        private static GameObject HarbourPut(Transform p, string n, float x, float z, float yaw, float y = 0f, bool onGround = true)
        {
            GameObject g = VendorProps.Spawn(n);
            if (g == null) return null;
            g.transform.SetParent(p, false);
            float gy = onGround ? G(x, z) : 0f;
            g.transform.SetPositionAndRotation(new Vector3(x, gy + y, z), Quaternion.Euler(0f, yaw, 0f));
            return g;
        }

        private static void BuildHarbourLandmarks()
        {
            Transform h = new GameObject("HarbourLandmarks").transform;
            h.SetParent(_root, false);
            GameObject wh = HarbourPut(h, "Own_Prop_Warehouse_01", -47f, -45f, 180f);
            GameObject cr = HarbourPut(h, "Own_Prop_Crane_01", 41f, -47.5f, 180f);
            HarbourPut(h, "Own_Prop_Containers_01", 56f, -41f, 8f);
            HarbourPut(h, "Own_Prop_Pier_01", -26f, -59f, 180f, -2.9f, false);
            if (wh != null) ChimneySmoke(wh.transform, new Vector3(-7f, 11.5f, -5.25f));
        }

        /// <summary>A static stylised smoke column (Own_Prop_SmokePlume_01) standing on the warehouse's highest vertex (the chimney cap): reads in every still, unlike particles.</summary>
        private static void ChimneySmoke(Transform t, Vector3 unused)
        {
            Vector3 top = Vector3.zero; float best = float.MinValue;
            foreach (MeshFilter mf in t.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh == null) continue;
                foreach (Vector3 v in mf.sharedMesh.vertices) { Vector3 w = mf.transform.TransformPoint(v); if (w.y > best) { best = w.y; top = w; } }
            }

            GameObject s = VendorProps.Spawn("Own_Prop_SmokePlume_01");
            if (s == null) return;
            s.name = "ChimneyPlume";
            s.transform.SetParent(t.parent, false);
            s.transform.SetPositionAndRotation(top + Vector3.up * 0.2f, Quaternion.Euler(0f, 20f, 0f));
            foreach (Renderer r in s.GetComponentsInChildren<Renderer>()) { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; }
            foreach (Collider c in s.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
            s.AddComponent<FragileCargo.Game.SmokeColumnFx>();
        }

        /// <summary>A static stylised smoke column (Own_Prop_SmokePlume_01) at a world position: camp fires and the sawmill stack read from far away (visual only, no collider, no shadow).</summary>
        private static void SmokeColumn(Transform parent, Vector3 world, float scale, float yaw)
        {
            GameObject s = VendorProps.Spawn("Own_Prop_SmokePlume_01");
            if (s == null) return;
            s.name = "SmokeColumn";
            s.transform.SetParent(parent, false);
            s.transform.SetPositionAndRotation(world, Quaternion.Euler(0f, yaw, 0f));
            s.transform.localScale = Vector3.one * scale;
            foreach (Renderer r in s.GetComponentsInChildren<Renderer>()) { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; }
            foreach (Collider c in s.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
            s.AddComponent<FragileCargo.Game.SmokeColumnFx>();
        }

        /// <summary>Sawmill landmark: a tapered brick boiler stack beside a boiler house, ~17 m, smoking; the tall chimney silhouette of the sawmill from the road.</summary>
        private static void SawmillStack(Transform parent, Vector3 pos, float yaw)
        {
            Transform p = Pivot(parent, "SawmillStack", pos, yaw);
            Material brick = Colour("SawmillBrick", new Color(0.52f, 0.24f, 0.17f), false);
            Material band = Colour("SawmillBrickBand", new Color(0.78f, 0.7f, 0.58f), false);
            float gl = GroundLocal(p, Vector3.zero);
            for (int k = 0; k < 6; k++) { float a = k * 1.047f; gl = Mathf.Min(gl, GroundLocal(p, new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 1.6f)); }
            float baseY = gl - 0.4f;
            // boiler house
            Cube(p, "BoilerHouse", new Vector3(0f, baseY + 2.6f, 0f), new Vector3(5.2f, 5.2f - baseY * 0f, 4.4f), brick);
            Cube(p, "BoilerRoof", new Vector3(0f, baseY + 5.35f, 0f), new Vector3(5.8f, 0.3f, 5f), _metal);
            Cube(p, "BoilerDoor", new Vector3(0f, baseY + 1.1f, -2.22f), new Vector3(1.2f, 2.0f, 0.1f), _interior);
            // stack: three tapering drums with light bands
            float y = baseY + 5.5f;
            float[] r = { 1.0f, 0.85f, 0.7f }; float[] h = { 5f, 5f, 4.5f };
            for (int k = 0; k < 3; k++)
            {
                Prim(PrimitiveType.Cylinder, p, "Stack" + k, new Vector3(0f, y + h[k] * 0.5f, 0f), new Vector3(r[k] * 2f, h[k] * 0.5f, r[k] * 2f), Quaternion.identity, brick);
                Prim(PrimitiveType.Cylinder, p, "StackBand" + k, new Vector3(0f, y + h[k] - 0.15f, 0f), new Vector3(r[k] * 2.1f, 0.15f, r[k] * 2.1f), Quaternion.identity, band);
                y += h[k];
            }

            Prim(PrimitiveType.Cylinder, p, "StackCap", new Vector3(0f, y + 0.12f, 0f), new Vector3(1.6f, 0.12f, 1.6f), Quaternion.identity, _interior);
            SmokeColumn(parent, p.position + Vector3.up * (y + 0.3f), 1.7f, yaw * 0.5f);
        }

        /// <summary>Base camp landmark: a stilted water tank (four braced legs, banded drum, cone lid, ladder), ~15 m; a round-topped silhouette unlike the village bell tower.</summary>
        private static void WaterTank(Transform parent, Vector3 pos, float yaw)
        {
            Transform p = Pivot(parent, "WaterTank", pos, yaw);
            const float h = 11f;
            Material tank = Colour("TankSteel", new Color(0.46f, 0.52f, 0.50f), false);
            Material rust = Colour("TankRust", new Color(0.55f, 0.27f, 0.14f), false);
            foreach (float sx in new[] { -1f, 1f }) foreach (float sz in new[] { -1f, 1f })
            {
                float gl = GroundLocal(p, new Vector3(sx * 2f, 0f, sz * 2f)), by = Mathf.Min(-0.4f, gl - 0.4f);
                Post(p, "Leg", new Vector3(sx * 2f, by, sz * 2f), 0.22f, h - by, _bark);
                StonePier(p, sx * 2f, sz * 2f, gl + 0.5f, 0.9f, (int)(sx * 2f + sz));
            }

            foreach (float y in new[] { 3.5f, 7.5f })
            {
                Cube(p, "Brace", new Vector3(0f, y, -2f), new Vector3(4.2f, 0.18f, 0.18f), _wood);
                Cube(p, "Brace", new Vector3(0f, y, 2f), new Vector3(4.2f, 0.18f, 0.18f), _wood);
                Cube(p, "Brace", new Vector3(-2f, y, 0f), new Vector3(0.18f, 0.18f, 4.2f), _wood);
                Cube(p, "Brace", new Vector3(2f, y, 0f), new Vector3(0.18f, 0.18f, 4.2f), _wood);
            }

            Cube(p, "Platform", new Vector3(0f, h + 0.1f, 0f), new Vector3(5.2f, 0.25f, 5.2f), _wood);
            Prim(PrimitiveType.Cylinder, p, "Drum", new Vector3(0f, h + 0.25f + 1.9f, 0f), new Vector3(4.2f, 1.9f, 4.2f), Quaternion.identity, tank);
            foreach (float by in new[] { 0.9f, 2.8f }) Prim(PrimitiveType.Cylinder, p, "Hoop", new Vector3(0f, h + 0.25f + by, 0f), new Vector3(4.34f, 0.07f, 4.34f), Quaternion.identity, rust);
            Prim(PrimitiveType.Cylinder, p, "LidLow", new Vector3(0f, h + 0.25f + 3.85f, 0f), new Vector3(3.6f, 0.15f, 3.6f), Quaternion.identity, rust);
            Prim(PrimitiveType.Cylinder, p, "LidTop", new Vector3(0f, h + 0.25f + 4.1f, 0f), new Vector3(2.0f, 0.12f, 2.0f), Quaternion.identity, rust);
            Cube(p, "LadderL", new Vector3(-0.35f, h * 0.5f, -2.15f), new Vector3(0.08f, h, 0.08f), _dark);
            Cube(p, "LadderR", new Vector3(0.35f, h * 0.5f, -2.15f), new Vector3(0.08f, h, 0.08f), _dark);
            for (int k = 1; k < 11; k++) Cube(p, "Rung", new Vector3(0f, k * 1.0f, -2.15f), new Vector3(0.7f, 0.06f, 0.06f), _dark);
        }
    }
}
