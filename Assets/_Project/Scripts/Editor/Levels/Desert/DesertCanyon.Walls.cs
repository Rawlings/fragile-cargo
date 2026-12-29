using FragileCargo.Core.Level;
using UnityEditor;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// CANYONWALL (2026-12-15): the canyon's walls as continuous, overlapping Blender segments (Tools/blender/props_canyonwall.py: 48 m long, 36-66 m tall, shared strata so the colour
    /// bands run unbroken, fluting, alcoves, caves, overhangs, one waterfall-stained face, slot roofs) laid along both rims on the canyon line with smooth (non-periodic) offsets and
    /// terrain-matched heights, plus talus fans at the foot. The terrain behind is a near-sheer rise (DesertHeight.CanyonWall) that the segments clad; where no segment stands (set-piece
    /// zones) the terrain face shows. ~1 draw call per variant after static batching, no per-object scripts.
    /// </summary>
    internal static partial class DesertCanyon
    {
        private static readonly string[] WallModel = { "Own_CanyonWall_A", "Own_CanyonWall_B", "Own_CanyonWall_C", "Own_CanyonWall_D", "Own_CanyonWall_E" };
        private static readonly float[] WallHeight = { 46f, 58f, 36f, 66f, 52f };
        private static readonly string[] ScreeModel = { "Own_CanyonScree_A", "Own_CanyonScree_B", "Own_CanyonScree_C" };
        private static readonly float[] ScreeDepth = { 9f, 11f, 7f };
        private static int _wallCount, _screeCount;

        private static GameObject PutRock(string model, Vector3 pos, float yaw, Vector3 scale)
        {
            GameObject go = DesertPlace.Spawn(model, _root);
            if (go == null) return null;
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f)); go.transform.localScale = scale;
            foreach (MeshFilter mf in go.GetComponentsInChildren<MeshFilter>()) if (mf.sharedMesh != null) mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
            foreach (Transform t in go.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.ContributeGI);
            _n++;
            return go;
        }

        private static bool WallSkip(float arc, int side, float margin, Vector2 p, Vector2 camp)
        {
            if (Vector2.Distance(p, camp) < 36f + margin) return true;
            if (NearSlot(arc, side, 15f + margin)) return true;
            if (side == CanyonSetPieces.DropSide && arc > CanyonSetPieces.DropArc0 - 35f - margin && arc < CanyonSetPieces.DropArc1 + 35f + margin) return true;
            return Mathf.Abs(arc - CanyonSetPieces.BridgeArc) < 10f + margin;
        }

        private static void Walls(float arc0, float arc1, Vector2 camp)
        {
            var rng = new System.Random(20261216);
            float Rr(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            float stainArcR = ArcOfControl(15) + 95f, stainArcL = ArcOfControl(18) + 45f;
            foreach (int side in new[] { -1, 1 })
            {
                int last = -1;
                for (float a = arc0 - 10f; a < arc1 + 14f; a += 44f)
                {
                    float c = a + 22f;
                    CanyonSetPieces.Frame f = CanyonSetPieces.At(c);
                    if (WallSkip(c, side, 6f, f.P, camp)) continue;
                    if (side < 0 && DesertBiomes.LeftWallEased(c)) continue;   // BIOMES3: eased left wall, terrain face only
                    Vector2 w = f.R * side;
                    float fh = FloorHalf(c);
                    float lat = fh + 1.0f + 2.2f * (Mathf.PerlinNoise(c * 0.017f, 31f + side * 11f) - 0.5f) * 2f;
                    Vector2 pf = f.P + w * lat;
                    float yG = MinGround(pf, f.D, 22f);
                    float hp = G(f.P + w * (fh + 16f)) - yG;
                    int v;
                    if (Mathf.Abs(c - CanyonSetPieces.SqueezeArc) < 36f) v = 4;                                   // the slot: both walls lean over the road
                    else if (Mathf.Abs(c - (side > 0 ? stainArcR : stainArcL)) < 24f) v = 3;                      // the waterfall-stained face + side-canyon alcove
                    else
                    {
                        int best = 0, second = 1; float b0 = 1e9f, b1 = 1e9f;
                        for (int i = 0; i < 4; i++) { float d = Mathf.Abs(WallHeight[i] - hp); if (d < b0) { b1 = b0; second = best; b0 = d; best = i; } else if (d < b1) { b1 = d; second = i; } }
                        v = rng.Next(3) == 0 ? second : best;
                        if (v == last) v = v == best ? second : best;
                    }

                    last = v;
                    float sy = Mathf.Clamp((hp + 0.8f) / WallHeight[v], 0.92f, 1.08f);
                    PutRock(WallModel[v], new Vector3(pf.x, yG - 0.4f, pf.y), YawOf(-w) + 0f * Rr(-2f, 2f), new Vector3(1f, sy, 1f));   // SALTSURF: no random yaw (it opened 1.5 m cracks at the joints); Rr call kept so the seeded sequence of later segments is unchanged
                    _wallCount++;
                }

                // talus fans at the foot: spaced irregularly, different sizes, buried against the face (never on the 12 m road)
                for (float a = arc0 + Rr(0f, 14f); a < arc1; a += Rr(15f, 34f))
                {
                    CanyonSetPieces.Frame f = CanyonSetPieces.At(a);
                    if (WallSkip(a, side, 6f, f.P, camp) || Mathf.Abs(a - CanyonSetPieces.ChasmArc) < 40f) continue;
                    Vector2 w = f.R * side;
                    float fh = FloorHalf(a);
                    int m = rng.Next(3); float sc = Rr(0.8f, 1.35f) * (CanyonSetPieces.Squeeze(a) > 0.05f ? 0.6f : 1f);
                    float toe = Mathf.Max(fh + 1.2f - ScreeDepth[m] * sc * 0.9f, 8.2f);
                    Vector2 p = f.P + w * toe + f.D * Rr(-6f, 6f);
                    Put(ScreeModel[m], new Vector3(p.x, MinGround(p, f.D, 5f) - 0.25f, p.y), YawOf(-w) + Rr(-14f, 14f), sc);   // model back (+Y in Blender) = -Z in Unity: back to the wall
                    _screeCount++;
                }
            }

            // overview stills for the lane
            CanyonSetPieces.Frame g = CanyonSetPieces.At(ArcOfControl(16) + 40f);
            { Vector2 p = g.P - g.D * 55f; Shot("canyon_aerial_cw", new Vector3(p.x, G(p) + 70f, p.y), YawOf(g.D)); }
            ShotAt("canyon_wall_road", g, -6f, 0f, 3.2f, 0f);
            ShotAt("canyon_wall_look_r", g, -4f, 0f, 3.5f, 55f);
            ShotAt("canyon_wall_look_l", g, -4f, 0f, 3.5f, -55f);
            g = CanyonSetPieces.At(CanyonSetPieces.SqueezeArc - 40f); ShotAt("canyon_wall_slot", g, 0f, 0f, 3.2f, 0f);
            g = CanyonSetPieces.At(stainArcR); ShotAt("canyon_wall_stain", g, -14f, 0f, 3.2f, 60f);
            Debug.Log("[DesertCanyon] CANYONWALL segments " + _wallCount + ", scree " + _screeCount);
        }
    }
}
