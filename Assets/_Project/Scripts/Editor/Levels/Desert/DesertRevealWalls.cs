using System.Collections.Generic;
using FragileCargo.Core.Level;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// Lane REVEAL4: smooth visual skin for the steep faces of the two reveal set pieces. The 2.8 m terrain heightmap cannot hold a 26-78 m wall: the diagonals of its cells show as big triangular
    /// facets. This samples the SAME analytic <see cref="DesertHeight"/> on a 0.6-1.6 m grid along the route frame, keeps only the steep quads, lifts the skin to the highest of five samples (so the coarse
    /// terrain never pokes through) and fades it under the terrain where the slope eases (no visible seam). Three strata roles by height band, triplanar-ish UVs (along x height). Visual only: the terrain still collides.
    /// </summary>
    internal static class DesertRevealWalls
    {
        internal const bool VistaSkin = false, SlotSkin = false;   // REVEAL5: both off, see Docs/DECISIONS.md: the skin sat on the terrain like a tarp (flat orange flaps, scalloped edges, a seam); the baked terrain's strata layers read better
        private static readonly string[] Roles = { "RedRock", "RedRockPale", "RedRockDark" };

        private struct Dom { public float S0, S1, Step, Lat0, Lat1, LatStep; public bool Left, Slot; }

        internal static void Build(Transform parent)
        {
            var root = new GameObject("RevealWalls"); root.transform.SetParent(parent, false);
            var slot = new Dom { S0 = DesertReveals.SlotA - 20f, S1 = DesertReveals.SlotB + 20f, Step = 0.9f, Lat0 = -1f, Lat1 = 17f, LatStep = 0.6f, Slot = true };
            if (SlotSkin) { Make(root.transform, "SlotWallL", slot, -1); Make(root.transform, "SlotWallR", slot, 1); }
            if (!VistaSkin) return;   // REVEAL5: off. The baked terrain's own strata layers read far better on the 78 m canyon wall than this smooth skin (compare shots/REVEAL5), and the lip needs no skin
            var vista = new Dom { S0 = DesertReveals.VistaA - 120f, S1 = DesertReveals.VistaB + 250f, Step = 1.6f, Lat0 = 4f, Lat1 = 2f * DesertReveals.RadMax + DesertReveals.RimLat + 30f, LatStep = 1.6f, Left = true };   // REVEAL5: covers the whole bowl, near and far wall
            Make(root.transform, "VistaWall", vista, -1);
        }

        private static float Hmax(float x, float z, float d)
        {
            float h = DesertHeight.Height(x, z);
            for (int i = -1; i <= 1; i++)
                for (int j = -1; j <= 1; j++)
                    if (i != 0 || j != 0) h = Mathf.Max(h, DesertHeight.Height(x + i * d, z + j * d));
            return h;
        }

        private static void Make(Transform parent, string name, Dom d, int side)
        {
            int rows = Mathf.CeilToInt((d.S1 - d.S0) / d.Step) + 1, cols = Mathf.CeilToInt((d.Lat1 - d.Lat0) / d.LatStep) + 1;
            var H = new float[rows, cols]; var P = new Vector2[rows, cols];
            var frames = new CanyonSetPieces.Frame[rows]; var halves = new float[rows];
            for (int i = 0; i < rows; i++) { float s = d.S0 + i * d.Step; frames[i] = CanyonSetPieces.At(s); halves[i] = d.Slot ? DesertReveals.SlotHalf(s) : 0f; }
            for (int i = 0; i < rows; i++)
                for (int j = 0; j < cols; j++)
                {
                    float lat = d.Slot ? halves[i] + d.Lat0 + j * d.LatStep : d.Lat0 + j * d.LatStep;
                    P[i, j] = frames[i].P + frames[i].R * (lat * side);
                }
            System.Threading.Tasks.Parallel.For(0, rows, i => { for (int j = 0; j < cols; j++) H[i, j] = Hmax(P[i, j].x, P[i, j].y, 2.4f); });
            // REVEAL5: the baked heightmap is built with DesertReveals.Coarse (no ledge steps), so on a ledge tread it is HIGHER than the analytic ledged height and poked through the skin as the
            // orange "tarp" arches and sawtooth. The skin now never sits below the real terrain surface (main thread: Terrain.SampleHeight).
            Terrain ter = Terrain.activeTerrain;
            if (ter != null)
            {
                float oy = ter.transform.position.y;
                for (int i = 0; i < rows; i++)
                    for (int j = 0; j < cols; j++)
                    {
                        Vector2 p = P[i, j]; float hs = float.MinValue;
                        for (int a = -1; a <= 1; a++) for (int b = -1; b <= 1; b++) hs = Mathf.Max(hs, ter.SampleHeight(new Vector3(p.x + a * 1.4f, 0f, p.y + b * 1.4f)) + oy);
                        H[i, j] = Mathf.Max(H[i, j], hs);
                    }
            }
            // slope per vertex (rise over run in the grid)
            var slope = new float[rows, cols];
            for (int i = 0; i < rows; i++)
                for (int j = 0; j < cols; j++)
                {
                    int i0 = Mathf.Max(i - 1, 0), i1 = Mathf.Min(i + 1, rows - 1), j0 = Mathf.Max(j - 1, 0), j1 = Mathf.Min(j + 1, cols - 1);
                    float dl = Vector2.Distance(P[i, j0], P[i, j1]) + 1e-3f, ds = Vector2.Distance(P[i0, j], P[i1, j]) + 1e-3f;
                    float gx = (H[i, j1] - H[i, j0]) / dl, gz = (H[i1, j] - H[i0, j]) / ds;
                    slope[i, j] = Mathf.Sqrt(gx * gx + gz * gz);
                }
            var vid = new int[rows, cols]; for (int i = 0; i < rows; i++) for (int j = 0; j < cols; j++) vid[i, j] = -1;
            var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>[] { new List<int>(), new List<int>(), new List<int>() };
            int V(int i, int j)
            {
                if (vid[i, j] >= 0) return vid[i, j];
                // REVEAL5: no hard cull line. The skin sinks smoothly 3 m under the ground as the slope eases, so it emerges from the terrain along the steep toe instead of ending in scalloped
                // tarp edges, and it dives under the crest instead of hanging off it.
                float wt = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.16f, 0.62f, slope[i, j]));
                float y = H[i, j] + 0.3f - (1f - wt) * 3.2f;
                vid[i, j] = verts.Count; verts.Add(new Vector3(P[i, j].x, y, P[i, j].y));
                float s = d.S0 + i * d.Step; uvs.Add(new Vector2(s * 0.16f + P[i, j].x * 0.0f, y * 0.16f + (j % 2) * 0f));
                return vid[i, j];
            }
            for (int i = 0; i < rows - 1; i++)
                for (int j = 0; j < cols - 1; j++)
                {
                    float m = Mathf.Max(Mathf.Max(slope[i, j], slope[i + 1, j]), Mathf.Max(slope[i, j + 1], slope[i + 1, j + 1]));
                    if (m < 0.16f) continue;
                    float yc = (H[i, j] + H[i + 1, j + 1]) * 0.5f;
                    float band = Mathf.Floor((yc + 3.1f * Mathf.Sin((d.S0 + i * d.Step) * 0.07f + yc * 0.05f)) / 2.6f);
                    int role = ((int)Mathf.Abs(band) * 7 + (int)Mathf.Abs(band * 0.5f)) % 5; role = role == 1 || role == 4 ? 1 : (role == 3 ? 2 : 0);
                    int a = V(i, j), b = V(i + 1, j), c = V(i + 1, j + 1), e = V(i, j + 1);
                    // winding so the face points toward the road (up / lateral toward the centreline)
                    // REVEAL5: cut each quad along the diagonal that follows the surface (smaller height difference), so the triangulation never reads as a crease or shear
                    bool diagAC = Mathf.Abs(verts[a].y - verts[c].y) <= Mathf.Abs(verts[b].y - verts[e].y);
                    if (side > 0) { if (diagAC) tris[role].AddRange(new[] { a, b, c, a, c, e }); else tris[role].AddRange(new[] { a, b, e, b, c, e }); }
                    else { if (diagAC) tris[role].AddRange(new[] { a, c, b, a, e, c }); else tris[role].AddRange(new[] { a, e, b, b, e, c }); }
                }
            if (verts.Count == 0) return;
            var mesh = new Mesh { name = name, indexFormat = verts.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            mesh.SetVertices(verts); mesh.SetUVs(0, uvs); mesh.subMeshCount = 3;
            for (int r = 0; r < 3; r++) mesh.SetTriangles(tris[r], r);
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            var go = new GameObject(name); go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = new[] { OwnAssets.RoleMaterial(Roles[0]), OwnAssets.RoleMaterial(Roles[1]), OwnAssets.RoleMaterial(Roles[2]) };
            UnityEditor.GameObjectUtility.SetStaticEditorFlags(go, UnityEditor.StaticEditorFlags.OccluderStatic);
            Debug.Log("[RevealWalls] " + name + " verts " + verts.Count + " tris " + (tris[0].Count + tris[1].Count + tris[2].Count) / 3);
        }
    }
}
