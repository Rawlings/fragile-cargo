using System.Collections.Generic;
using FragileCargo.Core.Level;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// Build-time ground snap for props that must sit ON the terrain (seats, tent poles, loose rocks, wall rocks): they are placed from a planning height and on slopes the downhill
    /// side ends up hanging in the air. After the terrain is final, every matching renderer whose lowest vertices are more than <see cref="Tolerance"/> above the terrain is lowered
    /// until it touches (props only ever move DOWN, at most <see cref="MaxDrop"/>; anything in water is left alone). Counterpart of FloatAudit / Tools/float_gate.py.
    /// </summary>
    public static class PropSnap
    {
        public const float Tolerance = 0.06f, MaxDrop = 2.0f;
        private static readonly string[] Names = { "Seat", "PoleFront", "PoleBack", "WallRock", "BogRock", "BankRock", "MudRock", "BarrierRock", "HighRock", "IslandRock", "RampLog" };

        public static int Apply(Transform root)
        {
            Terrain t = Terrain.activeTerrain; if (t == null) return 0;
            float ty = t.transform.position.y; int moved = 0;
            foreach (MeshRenderer r in root.GetComponentsInChildren<MeshRenderer>())
            {
                bool match = false; foreach (string n in Names) if (r.name.StartsWith(n)) { match = true; break; }
                MeshFilter mf = r.GetComponent<MeshFilter>(); if (!match || mf == null || mf.sharedMesh == null) continue;
                Vector3[] v = mf.sharedMesh.vertices; if (v.Length == 0) continue;
                Matrix4x4 m = r.transform.localToWorldMatrix; var w = new List<Vector3>(v.Length); float min = float.MaxValue;
                foreach (Vector3 p in v) { Vector3 q = m.MultiplyPoint3x4(p); w.Add(q); if (q.y < min) min = q.y; }
                float gap = float.MaxValue; bool wet = false;
                foreach (Vector3 q in w)
                {
                    if (q.y > min + 0.05f) continue;
                    float g = t.SampleHeight(new Vector3(q.x, 0f, q.z)) + ty; if (g < Water(q.x, q.z) - 0.05f) wet = true;
                    gap = Mathf.Min(gap, q.y - g);
                }
                if (wet || gap <= Tolerance || gap > MaxDrop) continue;
                r.transform.position += Vector3.down * (gap + 0.05f); moved++;
            }
            Debug.Log("[PROPSNAP] lowered " + moved + " props onto the terrain");
            return moved;
        }

        /// <summary>Water surface at (x, z): the river, or a creek crossing's own higher level within 45 m of it.</summary>
        public static float Water(float x, float z)
        {
            float wy = AmazonLayout.WaterY;
            for (int i = 0; i < AmazonLayout.Crossings.Length; i++)
            {
                Vector2 c = AmazonLayout.Crossings[i].Center;
                if ((c.x - x) * (c.x - x) + (c.y - z) * (c.y - z) < 45f * 45f) wy = Mathf.Max(wy, AmazonHeight.CrossingWaterY(i));
            }
            return wy;
        }
    }
}
