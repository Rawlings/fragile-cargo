using UnityEditor.SceneManagement;
using UnityEngine;
using FragileCargo.Core.Level;

namespace FragileCargo.EditorTools
{
    /// <summary>STRATA: the camp1_causeway proof pose on the built desert scene (matches the VEGIN probe pose). Run: -executeMethod FragileCargo.EditorTools.StrataShots.Run -lookout DIR</summary>
    internal static class StrataShots
    {
        public static void Run()
        {
            string[] args = System.Environment.GetCommandLineArgs(); int k = System.Array.IndexOf(args, "-lookout"); string dir = k >= 0 ? args[k + 1] : "Logs/strata";
            System.IO.Directory.CreateDirectory(dir);
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/Game_Desert.unity");
            OwnAssets.CanyonWallMaterial(); UnityEditor.AssetDatabase.SaveAssets();
            int n = DesertLayout.Track.Length;
            Vector3 cp = DesertLayout.Control[DesertLayout.CheckpointIndex[1]];
            DesertLayout.NearestTrack(new Vector2(cp.x, cp.z), 40f, out _, out int i);
            Vector2 t0 = DesertLayout.Track[Mathf.Max(i - 3, 0)], t1 = DesertLayout.Track[Mathf.Min(i + 3, n - 1)];
            Vector2 cd = (t1 - t0).normalized; Vector2 cc = new Vector2(cp.x, cp.z); float cy = Mathf.Atan2(cd.x, cd.y) * Mathf.Rad2Deg;
            Vector2 p4 = cc - cd * 50f; LookShots.Shoot(dir, "camp1_causeway", p4.x, DesertHeight.Height(p4.x, p4.y) + 3f, p4.y, cy, 7f);
            CanyonSetPieces.Frame g = CanyonSetPieces.At(CanyonSetPieces.SqueezeArc - 40f);
            LookShots.Shoot(dir, "canyon_wall_slot", g.P.x, DesertPlace.Ground(g.P.x, g.P.y) + 3.2f, g.P.y, Mathf.Atan2(g.D.x, g.D.y) * Mathf.Rad2Deg, 9f);
            { DesertLayout.NearestTrack(new Vector2(DesertLayout.Control[16].x, DesertLayout.Control[16].z), 80f, out _, out int kk);
              CanyonSetPieces.Frame r = CanyonSetPieces.At(DesertLayout.TrackArc[Mathf.Max(kk, 0)] + 40f); Vector2 q = r.P + r.D * -6f;
              LookShots.Shoot(dir, "canyon_wall_road", q.x, DesertPlace.Ground(q.x, q.y) + 3.2f, q.y, Mathf.Atan2(r.D.x, r.D.y) * Mathf.Rad2Deg, 9f); }
            Debug.Log("[STRATA] done");
        }
    }
}
