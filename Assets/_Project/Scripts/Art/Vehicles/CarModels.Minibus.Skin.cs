using System.Collections.Generic;
using UnityEngine;

namespace FragileCargo.Game.Art
{
    internal static partial class CarModels
    {
        private const float SkinBelt = 1.50f, SkinSill = 0.50f, SkinArchR = 0.68f, SkinArchY = 0.52f, SkinHalf = 1.10f;

        /// <summary>
        /// One smooth outer body panel for a flank, rear to front (z0..z1) from the sill to the belt line: a continuous surface with wheel-arch cut-outs that follow the
        /// wheel circle, a gentle convex bulge, tumblehome towards the beltline and a pressed character line. <paramref name="topY"/> lets the sliding-door sill reuse it.
        /// With <paramref name="decalUv"/> the UVs map the whole flank once (u rear to front across -2.8..2.0 m, v sill up 1.2 m) for the mud decal.
        /// </summary>
        private static Mesh BuildFlank(float sx, float z0, float z1, float topY, float[] axleZ, float lift, bool decalUv)
        {
            int nz = Mathf.Max(2, Mathf.CeilToInt((z1 - z0) / (decalUv ? 0.075f : 0.05f))), nv = decalUv ? 10 : 14;   // coarser grid = fewer tris; the decal only carries a soft mud noise
            var verts = new List<Vector3>((nz + 1) * (nv + 1));
            var uvs = new List<Vector2>();
            for (int i = 0; i <= nz; i++)
            {
                float z = Mathf.Lerp(z0, z1, i / (float)nz);
                float yl = SkinSill;
                foreach (float az in axleZ)
                {
                    float dz = Mathf.Abs(z - az);
                    if (dz < SkinArchR) yl = Mathf.Max(yl, SkinArchY + Mathf.Sqrt(SkinArchR * SkinArchR - dz * dz) * 0.92f);
                }
                yl = Mathf.Min(yl, topY - 0.1f);
                // Soften the arch lip into a rolled edge: pull the panel slightly out near the opening.
                for (int j = 0; j <= nv; j++)
                {
                    float v = j / (float)nv;
                    float y = Mathf.Lerp(yl, topY, v);
                    float hv = (y - SkinSill) / (SkinBelt - SkinSill);                          // 0 sill .. 1 belt
                    float bulge = 0.028f * Mathf.Sin(Mathf.Clamp01(hv) * Mathf.PI) - 0.05f * Mathf.Pow(Mathf.Clamp01(hv), 3f) - 0.04f * Mathf.Pow(1f - Mathf.Clamp01(hv), 4f);
                    float crease = 0.014f * Mathf.Exp(-Mathf.Pow((y - 1.12f) / 0.028f, 2f));    // pressed waist line
                    float rib = 0.008f * Mathf.Exp(-Mathf.Pow((y - 0.74f) / 0.03f, 2f));       // lower swage
                    float x = sx * (SkinHalf + bulge + crease + rib + lift);
                    verts.Add(new Vector3(x, y, z));
                    uvs.Add(decalUv ? new Vector2(Mathf.InverseLerp(-2.8f, 2.0f, z), Mathf.Clamp01((y - 0.40f) / 1.2f)) : Vector2.zero);
                }
            }
            var tris = new List<int>();
            int k = nv + 1;
            for (int i = 0; i < nz; i++)
                for (int j = 0; j < nv; j++)
                {
                    int a = i * k + j, b = (i + 1) * k + j, c = (i + 1) * k + j + 1, d = i * k + j + 1;
                    if (sx > 0f) { tris.Add(a); tris.Add(d); tris.Add(c); tris.Add(a); tris.Add(c); tris.Add(b); }
                    else { tris.Add(a); tris.Add(c); tris.Add(d); tris.Add(a); tris.Add(b); tris.Add(c); }
                }
            var mesh = new Mesh { name = "CarArt flank", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(verts); mesh.SetTriangles(tris, 0); mesh.SetUVs(0, uvs);
            mesh.RecalculateNormals(); mesh.RecalculateBounds(); mesh.RecalculateTangents();
            return mesh;
        }

        /// <summary>The flank surface's x (unsigned, art metres) at height y: lets shut lines, handles and rust strips follow the tumblehome instead of floating off it.</summary>
        private static float FlankX(float y)
        {
            float hv = Mathf.Clamp01((y - SkinSill) / (SkinBelt - SkinSill));
            float bulge = 0.028f * Mathf.Sin(hv * Mathf.PI) - 0.05f * hv * hv * hv - 0.04f * Mathf.Pow(1f - hv, 4f);
            return SkinHalf + bulge + 0.014f * Mathf.Exp(-Mathf.Pow((y - 1.12f) / 0.028f, 2f)) + 0.008f * Mathf.Exp(-Mathf.Pow((y - 0.74f) / 0.03f, 2f));
        }

        /// <summary>Adds both body flanks in paint and a mud-splash decal over each. Right side leaves the sliding-door opening (only the sill is skinned).</summary>
        private static void AddBusSkin(ProcMesh paint, ProcMesh decal, float[] axleZ)
        {
            foreach (float sx in new[] { -1f, 1f })
            {
                var segs = sx < 0f
                    ? new[] { new Vector3(-2.74f, 1.92f, SkinBelt) }
                    : new[] { new Vector3(-2.74f, -0.62f, SkinBelt), new Vector3(0.62f, 1.92f, SkinBelt), new Vector3(-0.62f, 0.62f, 0.86f) };
                foreach (Vector3 s in segs)
                {
                    paint.Add(BuildFlank(sx, s.x, s.y, s.z, axleZ, 0f, false), Matrix4x4.identity, true);
                    decal.Add(BuildFlank(sx, s.x, s.y, Mathf.Min(s.z, 1.50f), axleZ, 0.012f, true), Matrix4x4.identity, false);
                }
            }
        }

        /// <summary>Mud decal material: cloned from the Resources glass material so a player build keeps the alpha-blend shader variant (a runtime-built transparent URP material gets stripped).</summary>
        private static Material MudDecalMaterial()
        {
            Material src = Resources.Load<Material>("Car_Glass");
            if (src == null) return null;
            var m = new Material(src) { name = "Art mud decal", hideFlags = HideFlags.HideAndDontSave };
            m.SetTexture("_BaseMap", ArtTextures.MudDecal());
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", 0.1f); m.SetFloat("_Metallic", 0f); m.SetFloat("_EnvironmentReflections", 0f); m.SetFloat("_SpecularHighlights", 0f);
            m.renderQueue = 2990;
            return m;
        }
    }
}
