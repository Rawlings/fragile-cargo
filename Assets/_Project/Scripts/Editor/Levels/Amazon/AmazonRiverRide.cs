using FragileCargo.Core.Level;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>River ride workstream: adds the runtime-built hazards, whirlpool and landing pier (all in <see cref="FragileCargo.Game.Art.RiverRideArt"/>) to the scene.</summary>
    internal static class AmazonRiverRide
    {
        public static void Build(Transform root)
        {
            var go = new GameObject("RiverRide");
            go.transform.SetParent(root, false);
            go.AddComponent<FragileCargo.Game.Art.RiverRideArt>();
            var rocks = FragileCargo.Game.Art.RiverRideArt.Rocks;
            for (int i = 0; i < rocks.Length && VendorProps.Available; i++)
            {
                GameObject rock = VendorProps.Spawn("Own_Env_RiverRock_0" + (1 + (i * 5 + i / 3) % 6)) ?? VendorProps.Spawn("Own_Env_MossRock_0" + (i % 2 == 0 ? 4 : i % 4 == 1 ? 6 : 5));
                if (rock == null) continue;
                rock.name = "RiverBoulder" + i;
                rock.transform.SetParent(go.transform, false);
                rock.transform.SetPositionAndRotation(Vector3.zero, Quaternion.Euler(0f, i * 53f, 0f));
                Bounds b = VendorProps.RendererBounds(rock);
                float s = rocks[i].z * 2.2f / Mathf.Max(b.size.x, b.size.z, 0.01f);
                rock.transform.localScale = Vector3.Scale(rock.transform.localScale * s, new Vector3(1f, 1.05f, 1f));
                b = VendorProps.RendererBounds(rock);
                float z = AmazonHeight.RiverCenterAt(rocks[i].x) + rocks[i].y;
                // a third under water (surface at -0.45)
                var at = new Vector3(rocks[i].x, -0.45f - b.size.y * 0.22f, z);
                rock.transform.position += at - new Vector3(b.center.x, b.min.y, b.center.z);
            }

            // RIVERJAM: the Blender driftwood jams (Own_Prop_RiverJam_01/02) as inactive templates; RiverRideArt clones one per RaftHazards jam at runtime (the code-built jam stays the fallback when absent)
            var templates = new System.Collections.Generic.List<GameObject>();
            for (int k = 1; k <= 2 && VendorProps.Available; k++)
            {
                GameObject jam = VendorProps.Spawn("Own_Prop_RiverJam_0" + k);
                if (jam == null) continue;
                jam.name = "JamModel" + k;
                jam.transform.SetParent(go.transform, false);
                jam.SetActive(false);
                foreach (Renderer r in jam.GetComponentsInChildren<Renderer>(true))
                {
                    r.shadowCastingMode = r.sharedMaterial != null && r.sharedMaterial.name == "JamFoam" ? UnityEngine.Rendering.ShadowCastingMode.Off : UnityEngine.Rendering.ShadowCastingMode.On;
                    r.receiveShadows = r.sharedMaterial == null || r.sharedMaterial.name != "JamFoam";
                }

                templates.Add(jam);
            }

            go.GetComponent<FragileCargo.Game.Art.RiverRideArt>().SetJamModels(templates.ToArray());
        }
    }
}
