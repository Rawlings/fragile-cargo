using System.Collections.Generic;
using FragileCargo.Core.Level;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>Lane REVEAL5 diagnostic: where does a view ray from the vista pose end (terrain, map edge, nothing)?</summary>
    internal static class Reveal5Probe
    {
        /// <summary>Fast loop: re-skin the already-built scene's reveal walls (no terrain rebake) and shoot the reveal poses. Does not save the scene.</summary>
        public static void Walls()
        {
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/Game_Desert.unity");
            string dir = System.Environment.GetEnvironmentVariable("R5OUT");
            var dress = GameObject.Find("RevealDress");
            Transform parent = dress.transform.parent; Object.DestroyImmediate(dress);
            DesertRevealDress.Build(parent);
            dress = GameObject.Find("RevealDress");
            if (System.Environment.GetEnvironmentVariable("R5HIDE") == "1")
            {
                float sa = DesertReveals.SlotA; var f = CanyonSetPieces.At(sa - 6f); float yaw = Mathf.Atan2(f.D.x, f.D.y) * Mathf.Rad2Deg;
                LookShots.Shoot(dir, "hide_slot_2_mouth", f.P.x, DesertHeight.Height(f.P.x, f.P.y) + 2.8f, f.P.y, yaw, 2f);
                Debug.Log("[LOOK] done"); return;
            }
            ReskinStone();
            if (System.Environment.GetEnvironmentVariable("R5BIOME") == "1") { BiomeShots.Run(dir); Debug.Log("[LOOK] done"); return; }
            Reveal3Shots.Run(dir, "r5_");
            Debug.Log("[LOOK] done");
        }

        /// <summary>RIMMESH fast loop: swaps the flat-coloured "Stone" challenge cubes for the textured rock boxes (same code path as DesertChallenges.Box).</summary>
        private static void ReskinStone()
        {
            int n = 0; Material rock = OwnAssets.RoleMaterial("RedRockPale");
            foreach (var mr in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (mr.sharedMaterial == null || mr.sharedMaterial.name != "Stone" || mr.transform.parent == null || mr.transform.parent.name != "DesertChallenges") continue;
                var mf = mr.GetComponent<MeshFilter>(); Vector3 size = mr.transform.localScale; var tr = mr.transform;
                var bc = mr.GetComponent<BoxCollider>(); Vector3 sz = Vector3.Scale(bc != null ? bc.size : Vector3.one, size);
                tr.localScale = Vector3.one; mf.sharedMesh = DesertRockBox.Make(sz, Mathf.Min(0.4f, Mathf.Min(sz.x, Mathf.Min(sz.y, sz.z)) * 0.3f), 0.22f, n + 1);
                if (bc != null) bc.size = sz; mr.sharedMaterial = rock; n++;
            }
            Debug.Log("[RM] reskinned stone boxes: " + n);
        }

        /// <summary>RIMMESH: full desert scene rebuild (needed once the terrain changed), then the reveal + biome poses. Output dir from R5OUT.</summary>
        public static void Rebuild()
        {
            string dir = System.Environment.GetEnvironmentVariable("R5OUT");
            GameSceneBuilder.RunDesert();
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/Game_Desert.unity");
            Reveal3Shots.Run(dir, "r5_"); BiomeShots.Run(dir);
            Debug.Log("[LOOK] done");
        }

        public static void Diag()
        {
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/Game_Desert.unity");
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (t.name.StartsWith("Own_Reveal_Berm")) { var rr = t.GetComponentInChildren<Renderer>(); Debug.Log("[RM] BERM " + t.position.ToString("F1") + " scale " + t.localScale.ToString("F2") + " bounds " + (rr ? rr.bounds.ToString() : "norend") + " gy " + DesertHeight.Height(t.position.x, t.position.z).ToString("F1")); }
            if (System.Environment.GetEnvironmentVariable("R5BERM") == "1") return;
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/Game_Desert.unity");
            var f = CanyonSetPieces.At(DesertReveals.VistaA + 8f); float yaw = Mathf.Atan2(f.D.x, f.D.y) * Mathf.Rad2Deg - 42f;
            var cgo = new GameObject("ProbeCam"); var pc = cgo.AddComponent<Camera>(); pc.fieldOfView = 60f; pc.aspect = 16f / 9f;
            cgo.transform.SetPositionAndRotation(new Vector3(f.P.x, DesertHeight.Height(f.P.x, f.P.y) + 2.8f, f.P.y), Quaternion.Euler(9f, yaw, 0f));
            foreach (Vector2 px in new[] { new Vector2(470, 390), new Vector2(420, 340), new Vector2(560, 400) })
            {
                Ray ray = pc.ScreenPointToRay(new Vector3(px.x / 1280f * pc.pixelWidth, (720f - px.y) / 720f * pc.pixelHeight, 0f));
                foreach (var h in Physics.RaycastAll(ray, 400f)) Debug.Log("[RM] COL " + px + " d=" + h.distance.ToString("F1") + " " + h.collider.gameObject.name + " par=" + (h.collider.transform.parent ? h.collider.transform.parent.name : "-"));
                foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    if (r.enabled && r.bounds.IntersectRay(ray, out float dd) && dd < 400f && r.bounds.size.x < 300f) Debug.Log("[RM] RND " + px + " d=" + dd.ToString("F1") + " " + r.gameObject.name + " par=" + (r.transform.parent ? r.transform.parent.name : "-") + " size " + r.bounds.size.ToString("F0") + " mat " + (r.sharedMaterial ? r.sharedMaterial.name : "-"));
            }
        }

        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/Game_Desert.unity");
            float va = DesertReveals.VistaA; var f = CanyonSetPieces.At(va + 45f);
            Debug.Log("[R5] vistaA frame P=" + f.P + " map x " + DesertLayout.MinX + ".." + DesertLayout.MaxX + " z " + DesertLayout.MinZ + ".." + DesertLayout.MaxZ + " D=" + f.D + " R=" + f.R);
            Terrain ter = Terrain.activeTerrain; var td = ter.terrainData; Debug.Log("[R5] terrain pos " + ter.transform.position + " size " + td.size);
            var cgo = new GameObject("ProbeCam"); var pc = cgo.AddComponent<Camera>(); pc.fieldOfView = 60f; pc.aspect = 16f / 9f;
            float yaw = Mathf.Atan2(f.D.x, f.D.y) * Mathf.Rad2Deg - 70f;
            cgo.transform.SetPositionAndRotation(new Vector3(f.P.x, DesertHeight.Height(f.P.x, f.P.y) + 2.8f, f.P.y), Quaternion.Euler(11f, yaw, 0f));
            foreach (Vector2 px in new[] { new Vector2(300, 290), new Vector2(150, 300), new Vector2(500, 270), new Vector2(300, 150) })
            {
                Ray ray = pc.ScreenPointToRay(new Vector3(px.x / 1280f * pc.pixelWidth, (720f - px.y) / 720f * pc.pixelHeight, 0f)); Vector3 q = ray.origin; float t = 0f; bool hit = false;
                for (; t < 3000f; t += 1f) { q = ray.origin + ray.direction * t; if (q.y < ter.SampleHeight(q) + ter.transform.position.y) { hit = true; break; } }
                Debug.Log("[R5] px " + px + " hit=" + hit + " dist " + t + " at " + q.ToString("F0") + " analytic h " + DesertHeight.Height(q.x, q.z).ToString("F1") + " dirY " + ray.direction.y.ToString("F3"));
            }
            foreach (Vector2 px in new[] { new Vector2(300, 290), new Vector2(300, 160) })
            {
                Ray ray = pc.ScreenPointToRay(new Vector3(px.x / 1280f * pc.pixelWidth, (720f - px.y) / 720f * pc.pixelHeight, 0f));
                foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    if (r.enabled && r.bounds.IntersectRay(ray, out float dd) && dd < 1500f) Debug.Log("[R5] RAY " + px + " d=" + dd.ToString("F0") + " " + r.GetType().Name + " " + r.gameObject.name + " par=" + (r.transform.parent ? r.transform.parent.name : "-") + " size " + r.bounds.size.ToString("F0") + " mat " + (r.sharedMaterial ? r.sharedMaterial.name + "/" + r.sharedMaterial.shader.name : "-"));
            }
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (r.sharedMaterial != null && r.sharedMaterial.renderQueue >= 2500 && (r.bounds.size.x > 60f || r.bounds.size.z > 60f)) Debug.Log("[R5] TRANSP " + r.GetType().Name + " " + r.gameObject.name + " en=" + r.enabled + " act=" + r.gameObject.activeInHierarchy + " size " + r.bounds.size.ToString("F0") + " centre " + r.bounds.center.ToString("F0") + " q=" + r.sharedMaterial.renderQueue + " " + r.sharedMaterial.shader.name);
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (r.bounds.size.x > 400f || r.bounds.size.z > 400f) Debug.Log("[R5] BIG " + r.GetType().Name + " " + r.gameObject.name + " size " + r.bounds.size + " centre " + r.bounds.center + " mat " + (r.sharedMaterial ? r.sharedMaterial.shader.name : "-"));
        }
    }
}
