using System;
using System.Globalization;
using System.IO;
using System.Text;
using FragileCargo.Core.Level;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// Headless ground-contact audit (run: Unity -batchmode -executeMethod FragileCargo.EditorTools.GroundGapCheck.Run, ~15 s).
    /// Reports (1) height-function vs terrain heightmap vs collider raycast along the route and on a grid, (2) feet / wheel / collider offsets of the
    /// player, vehicle and prop prefabs relative to their pivot, (3) where the scene's spawn transforms sit relative to the ground.
    /// Output: Logs/groundgap.txt, plus "[GROUNDGAP]" lines in the Unity log. Exit code 1 if a gap exceeds the tolerance.
    /// </summary>
    public static class GroundGapCheck
    {
        private const string ScenePath = "Assets/_Project/Scenes/Game_Amazon.unity";
        private const float Tol = 0.08f;
        private static int Cnt, Over25, Over100;
        private static readonly StringBuilder Sb = new StringBuilder();

        private static void P(string s) { Sb.AppendLine(s); Debug.Log("[GROUNDGAP] " + s); }
        private static string F(float v) => v.ToString("0.000", CultureInfo.InvariantCulture);

        public static void Run()
        {
            EditorSceneManager.OpenScene(ScenePath);
            Physics.SyncTransforms();
            Terrain terrain = Terrain.activeTerrain;
            bool bad = false;
            if (terrain == null) { P("NO TERRAIN in scene"); Finish(true); return; }
            float ty = terrain.transform.position.y;
            P("terrain origin " + terrain.transform.position + " size " + terrain.terrainData.size + " heightmapRes " + terrain.terrainData.heightmapResolution + " pixelError " + terrain.heightmapPixelError);

            // The drawn terrain mesh is LOD-simplified to heightmapPixelError screen pixels; the collider is full resolution. Worst visual-vs-collider gap at distance d (1080p, 60 deg fov): px * d * 2 tan(30deg) / 1080.
            float lodErr40 = terrain.heightmapPixelError * 40f * 1.1547f / 1080f * 2f;
            P("visual LOD error bound at 40 m (props/people/cars in view): " + F(lodErr40) + " m (heightmapPixelError " + terrain.heightmapPixelError + ")");
            if (lodErr40 > 0.1f) bad = true;
            // 1) route + grid: AmazonHeight (intended visual/design height) vs heightmap (what is drawn) vs raycast (what physics collides with)
            float maxFnHm = 0f, maxHmRay = 0f, maxFnRay = 0f; int n = 0; Vector3 worst = default;
            Vector2[] tr = AmazonLayout.Track;
            for (int i = 0; i + 1 < tr.Length; i++)
            {
                int steps = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(tr[i], tr[i + 1]) / 4f));
                for (int s = 0; s < steps; s++)
                {
                    Vector2 p = Vector2.Lerp(tr[i], tr[i + 1], s / (float)steps);
                    for (int side = -1; side <= 1; side++)
                    {
                        Vector2 d = (tr[i + 1] - tr[i]).normalized; Vector2 q = p + new Vector2(-d.y, d.x) * (side * 3.1f);
                        Sample(terrain, ty, q.x, q.y, ref maxFnHm, ref maxHmRay, ref maxFnRay, ref worst); n++;
                    }
                }
            }
            P("ROUTE (track +/-3 m) | max|AmazonHeight - heightmap| " + F(maxFnHm) + " max|heightmap - raycast| " + F(maxHmRay) + " worst " + worst);
            float rFn = maxFnHm; maxFnHm = 0f; maxHmRay = 0f; maxFnRay = 0f;
            var rng = new System.Random(7);
            for (int k = 0; k < 4000; k++)
            {
                float x = Mathf.Lerp(AmazonLayout.MinX + 5, AmazonLayout.MaxX - 5, (float)rng.NextDouble()), z = Mathf.Lerp(AmazonLayout.MinZ + 5, AmazonLayout.MaxZ - 5, (float)rng.NextDouble());
                Sample(terrain, ty, x, z, ref maxFnHm, ref maxHmRay, ref maxFnRay, ref worst); n++;
            }
            P("samples " + n + " | max|AmazonHeight - heightmap| " + F(maxFnHm) + " | max|heightmap - raycast| " + F(maxHmRay) + " | max|AmazonHeight - raycast| " + F(maxFnRay) + " worst at " + worst);
            if (maxHmRay > Tol || rFn > 0.35f) bad = true;
            P("grid cells with |AmazonHeight - heightmap| > 0.25 m: " + Over25 + "/" + Cnt + ", > 1 m: " + Over100);
            P("(grid = whole world, incl. steep terraces/ravines; only the route figure is gated)");

            // 1b) ridge: how far the drawn track ribbon sits above the collider the wheels roll on (positive = tyre bottoms look sunk by that much)
            {
                float mn = 99f, mx = -99f, sum = 0f; int rn = 0; Vector3 wp = default;
                for (float s = 0f; s < FragileCargo.Game.Art.TrackPath.Length; s += 1.5f)
                {
                    Vector2 p = FragileCargo.Game.Art.TrackPath.At(s);
                    if (p.x < 450f || p.x > 800f || p.y < 750f || p.y > 1050f) continue;
                    if (!Physics.Raycast(new Vector3(p.x, 300f, p.y), Vector3.down, out RaycastHit rh, 600f, ~0, QueryTriggerInteraction.Ignore) || !(rh.collider is TerrainCollider)) continue;
                    float d = AmazonHeight.Height(p.x, p.y) + FragileCargo.Game.Art.TrackArt.Lift - rh.point.y;
                    if (d > mx) { mx = d; wp = new Vector3(p.x, rh.point.y, p.y); }
                    mn = Mathf.Min(mn, d); sum += d; rn++;
                }
                P("RIDGE ribbon(AmazonHeight+Lift) - collider: n " + rn + " min " + F(mn) + " max " + F(mx) + " mean " + F(rn > 0 ? sum / rn : 0f) + " worst at " + wp);
            }

            // 2) prefab pivots
            foreach (string path in new[]
            {
                "Assets/_Project/Prefabs/Vehicles/NetworkedPlayer.prefab", "Assets/_Project/Prefabs/Vehicles/NetworkedGreyboxCar.prefab",
                "Assets/_Project/Prefabs/Vehicles/NetworkedGreyboxTrailer.prefab", "Assets/_Project/Prefabs/Vehicles/NetworkedSupport.prefab",
                "Assets/_Project/Prefabs/Cargo/NetworkedProp.prefab", "Assets/_Project/Prefabs/Cargo/NetworkedCrate.prefab",
                "Assets/_Project/Prefabs/Loot/WorldItem_Barrel.prefab", "Assets/_Project/Prefabs/Loot/WorldItem_Log.prefab", "Assets/_Project/Prefabs/Loot/WorldItem_Crate.prefab",
            })
                Prefab(path);

            // 3) scene spawn transforms and vehicle/player instances: gap from the lowest collider/renderer point to the ground below
            foreach (Transform t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
            {
                string nm = t.name;
                if (!(nm.IndexOf("Spawn", StringComparison.OrdinalIgnoreCase) >= 0 || nm.StartsWith("Networked") || nm == "Minibus" || nm.IndexOf("Car", StringComparison.Ordinal) == 0)) continue;
                if (t.parent != null && t.parent.GetComponentInParent<Rigidbody>() != null) continue;
                if (!Physics.Raycast(t.position + Vector3.up * 50f, Vector3.down, out RaycastHit h, 200f, ~0, QueryTriggerInteraction.Ignore)) continue;
                P("scene '" + nm + "' pos " + t.position + " pivot y " + F(t.position.y) + " ground " + F(h.point.y) + " (" + h.collider.name + ") pivot-ground " + F(t.position.y - h.point.y));
            }
            Finish(bad);
        }

        private static void Sample(Terrain t, float ty, float x, float z, ref float fnHm, ref float hmRay, ref float fnRay, ref Vector3 worst)
        {
            float fn = AmazonHeight.Height(x, z);
            float hm = t.SampleHeight(new Vector3(x, 0f, z)) + ty;
            if (!Physics.Raycast(new Vector3(x, 200f, z), Vector3.down, out RaycastHit hit, 400f, ~0, QueryTriggerInteraction.Ignore)) return;
            if (!(hit.collider is TerrainCollider)) return;   // props above the ground are not the terrain's business
            float dfh = Mathf.Abs(fn - hm); Cnt++; if (dfh > 0.25f) Over25++; if (dfh > 1f) Over100++;
            fnHm = Mathf.Max(fnHm, dfh);
            hmRay = Mathf.Max(hmRay, Mathf.Abs(hm - hit.point.y));
            float g = Mathf.Abs(fn - hit.point.y);
            if (g > fnRay) { fnRay = g; worst = new Vector3(x, fn, z); }
        }

        private static void Prefab(string path)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                Transform r = root.transform;
                float minCol = float.MaxValue, minRend = float.MaxValue;
                foreach (Collider c in root.GetComponentsInChildren<Collider>())
                {
                    if (c.isTrigger) continue;
                    minCol = Mathf.Min(minCol, c.bounds.min.y - r.position.y);
                }
                foreach (Renderer rd in root.GetComponentsInChildren<Renderer>())
                    if (!(rd is ParticleSystemRenderer)) minRend = Mathf.Min(minRend, rd.bounds.min.y - r.position.y);
                string extra = "";
                var cc = root.GetComponent<CharacterController>();
                if (cc != null) extra += " CC bottom " + F(cc.center.y - cc.height * 0.5f) + " (skin " + F(cc.skinWidth) + ")";
                foreach (WheelCollider w in root.GetComponentsInChildren<WheelCollider>())
                {
                    float bottomRest = w.transform.localPosition.y + w.center.y - w.suspensionDistance * 0.5f * 0f - w.radius; // wheel bottom at the spring's top-of-travel rest
                    float bottomExt = w.transform.localPosition.y + w.center.y - w.suspensionDistance - w.radius;
                    extra += "\n    wheel " + w.name + " bottom(compressed) " + F(bottomRest) + " bottom(full droop) " + F(bottomExt);
                }
                P(System.IO.Path.GetFileName(path) + ": lowest solid collider " + (minCol == float.MaxValue ? "n/a" : F(minCol)) + " | lowest renderer " + (minRend == float.MaxValue ? "n/a" : F(minRend)) + " (relative to pivot)" + extra);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static void Finish(bool bad)
        {
            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/groundgap.txt", Sb.ToString());
            P(bad ? "RESULT: FAIL" : "RESULT: PASS");
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-quit") >= 0 || Application.isBatchMode) EditorApplication.Exit(bad ? 1 : 0);
        }
    }
}
