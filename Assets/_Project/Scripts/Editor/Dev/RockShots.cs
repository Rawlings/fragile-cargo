using UnityEditor.SceneManagement;
using UnityEngine;
using FragileCargo.Core.Level;

namespace FragileCargo.EditorTools
{
    /// <summary>ROCKSKIN: drop_edge, canyon_wall_slot, canyon_wall_road proof poses on the built desert scene (matches the VEGIN probe pose). Run: -executeMethod FragileCargo.EditorTools.RockShots.Run -lookout DIR</summary>
    internal static class RockShots
    {
        public static void Run()
        {
            string[] args = System.Environment.GetCommandLineArgs(); int k = System.Array.IndexOf(args, "-lookout"); string dir = k >= 0 ? args[k + 1] : "Logs/strata";
            System.IO.Directory.CreateDirectory(dir);
            if (System.Array.IndexOf(args, "-rsbuild") >= 0) GameSceneBuilder.RunDesert(); else EditorSceneManager.OpenScene("Assets/_Project/Scenes/Game_Desert.unity");
            OwnAssets.CanyonWallMaterial(); foreach (string rr in new[] { "RedRock", "RedRockPale", "RedRockDark", "RedRockCream", "RedRockMaroon", "RedRockVarnish", "RedRockCave" }) OwnAssets.RoleMaterial(rr); UnityEditor.AssetDatabase.SaveAssets();
            float mid = 0.5f * (CanyonSetPieces.DropArc0 + CanyonSetPieces.DropArc1); int side = CanyonSetPieces.DropSide;
            { CanyonSetPieces.Frame m = CanyonSetPieces.At(mid); Vector2 p = m.P + m.R * side * 3f; LookShots.Shoot(dir, "drop_edge", p.x, m.Y + 3.2f, p.y, Mathf.Atan2((m.R * side).x, (m.R * side).y) * Mathf.Rad2Deg + 20f, 9f); }
            CanyonSetPieces.Frame g = CanyonSetPieces.At(CanyonSetPieces.SqueezeArc - 40f);
            LookShots.Shoot(dir, "canyon_wall_slot", g.P.x, DesertPlace.Ground(g.P.x, g.P.y) + 3.2f, g.P.y, Mathf.Atan2(g.D.x, g.D.y) * Mathf.Rad2Deg, 9f);
            { DesertLayout.NearestTrack(new Vector2(DesertLayout.Control[16].x, DesertLayout.Control[16].z), 80f, out _, out int kk);
              CanyonSetPieces.Frame r = CanyonSetPieces.At(DesertLayout.TrackArc[Mathf.Max(kk, 0)] + 40f); Vector2 q = r.P + r.D * -6f;
              LookShots.Shoot(dir, "canyon_wall_road", q.x, DesertPlace.Ground(q.x, q.y) + 3.2f, q.y, Mathf.Atan2(r.D.x, r.D.y) * Mathf.Rad2Deg, 9f); }
            if (System.Array.IndexOf(args, "-rsprobe") >= 0)
            { DesertLayout.NearestTrack(new Vector2(DesertLayout.Control[16].x, DesertLayout.Control[16].z), 80f, out _, out int kq);
              CanyonSetPieces.Frame r2 = CanyonSetPieces.At(DesertLayout.TrackArc[Mathf.Max(kq, 0)] + 40f);
              for (float s = -6f; s <= 24f; s += 1f) { Vector2 q2 = r2.P + r2.D * s; Debug.Log("[RSPROBE] s=" + s + " soft=" + DesertSoftness.At(q2.x, q2.y).ToString("F3") + " pit=" + CanyonSetPieces.PitSoftness(q2.x, q2.y).ToString("F3") + " h=" + DesertHeight.Height(q2.x, q2.y).ToString("F2")); } }
            Debug.Log("[ROCKSKIN] done");
        }
    }
}
