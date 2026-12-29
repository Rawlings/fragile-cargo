using FragileCargo.Core.Build;
using FragileCargo.Core.Level;
using FragileCargo.Networking;
using UnityEngine;

namespace FragileCargo.Game
{
    // -segsolve (with -routeseg): the scripted SOLVE of the build-to-cross obstacles, placed through the same server path a player uses
    // (BuildBridge.RequestPlaceFree -> BuildAgent.ServerPlaceFree: free planks as real rigid bodies, host-checked). Dev range/stock rules are skipped (DevIgnoreRange, -dev builds only).
    //   k == 3  Timber barricade (arc 330, 1.75 m log wall, 3.2 m deep): a plank ramp up the front and one down the back, 5 long planks abreast (3.5 m deck).
    //   k == 9  Culvert gap (arc 646 frame, ditch fwd 11..18.9 at deck level): 5 long planks abreast across it.
    public sealed partial class ScreenshotRecorder
    {
        private static bool GroundAt(Vector3 xz, float fromY, out float y)
        {
            y = 0f;
            if (!Physics.Raycast(new Vector3(xz.x, fromY, xz.z), Vector3.down, out RaycastHit h, 80f, ~0, QueryTriggerInteraction.Ignore)) return false;
            y = h.point.y; return true;
        }

        private System.Collections.IEnumerator PlacePlank(Vector3 a, Vector3 b, float lat, Vector3 rightDir, float thick, float len)
        {
            Vector3 mid = (a + b) * 0.5f + rightDir * lat + Vector3.up * (thick * 0.5f + 0.03f);
            Quaternion rot = Quaternion.LookRotation((b - a).normalized, Vector3.up);
            if (Mathf.Abs(lat) < 0.1f)
            {
                var ov = Physics.OverlapBox(mid, new Vector3(0.28f, 0.04f, len * 0.5f - 0.1f), rot, ~0, QueryTriggerInteraction.Ignore);
                foreach (Collider oc in ov) if (!(oc is TerrainCollider)) Debug.Log("[SOLVE] plank corridor blocked by " + (oc.transform.parent != null ? oc.transform.parent.name : "") + "/" + oc.name + " " + oc.GetType().Name + " bounds=" + oc.bounds.center.ToString("F1") + " " + oc.bounds.size.ToString("F1"));
                foreach (Collider oc in ov) if (oc is TerrainCollider) Debug.Log("[SOLVE] plank corridor touches terrain, mid=" + mid.ToString("F2"));
            }

            BuildBridge.RequestPlaceFree(BuildKind.FreeLongPlank, mid, rot, len);
            yield return new WaitForSecondsRealtime(0.45f);
        }

        private System.Collections.IEnumerator SolveObstacle(int k)
        {
            BuildBridge.DevIgnoreRange = true;
            int mode = 0; { string[] ar = System.Environment.GetCommandLineArgs(); for (int i = 0; i + 1 < ar.Length; i++) if (ar[i] == "-solvemode") int.TryParse(ar[i + 1], out mode); }
            if (k == 15 || k == 68)
            {   // GORGE (broken 7 m bridge, seg 15) / RIVER-CAMP bridge (broken 3 m, seg 68): 5 long planks abreast across the gap, resting on both lips
                AmazonLayout.CreekCrossing cr = AmazonLayout.Crossings[k == 15 ? 0 : 2]; float plankLen = k == 15 ? 11f : 8f;
                var gd = new Vector3(cr.Dir.x, 0f, cr.Dir.y).normalized; var gc = new Vector3(cr.Center.x, cr.DeckY, cr.Center.y);
                float yw = Mathf.Atan2(gd.x, gd.z) * Mathf.Rad2Deg; Vector3 lt = Quaternion.Euler(0f, yw, 0f) * Vector3.right;
                foreach (float lat in new[] { -1.4f, -0.7f, 0f, 0.7f, 1.4f })
                {
                    { Collider bl = FragileCargo.Networking.BuildProbe.Blocker(gc + lt * lat + Vector3.up * 0.12f, Quaternion.Euler(0f, yw, 0f), new Vector3(0.28f, 0.075f, plankLen * 0.5f)); if (bl != null) Debug.Log("[SOLVE] gorge plank lat " + lat + " blocked by " + (bl.transform.parent != null ? bl.transform.parent.name : "") + "/" + bl.name + " " + bl.GetType().Name + " ctr=" + bl.bounds.center.ToString("F2") + " size=" + bl.bounds.size.ToString("F2")); }
                    BuildBridge.RequestPlaceFree(BuildKind.FreeLongPlank, gc + lt * lat + Vector3.up * 0.12f, Quaternion.Euler(0f, yw, 0f), plankLen);
                    yield return new WaitForSecondsRealtime(0.45f);
                }
                Debug.Log("[SOLVE] bridge seg " + k + ": 5 long planks at " + gc + " yaw " + yw.ToString("F0") + " lip=" + AmazonHeight.CrossingLipHalf(0).ToString("F1"));
                yield return new WaitForSecondsRealtime(1.5f);
                yield break;
            }

            if (k == FordSeg)
            {   // TWO-HOP FORD (frame at s0+6 = 2736; pit edges fwd 11 and 25.9, floor 5 m + 3.9 m climb-out): one long plank abreast set per gap, resting on deck / island / far deck
                Vector2 fp = FragileCargo.Game.Art.TrackPath.At(2736f), ft = FragileCargo.Game.Art.TrackPath.Tangent(2736f);
                Vector3 FT = new Vector3(ft.x, 0f, ft.y), FR = new Vector3(ft.y, 0f, -ft.x), FP = new Vector3(fp.x, 0f, fp.y);
                float fy = DevRig.Car.Body.position.y + 30f;
                float[][] spans = { new[] { 10.2f, 21.0f }, new[] { 24.9f, 35.7f } };
                foreach (float[] sp in spans)
                {
                    if (!GroundAt(FP + FT * sp[0], fy, out float ya) || !GroundAt(FP + FT * sp[1], fy, out float yb)) { Debug.Log("[SOLVE] ford: no ground at " + sp[0]); continue; }
                    Vector3 pa = FP + FT * sp[0], pb = FP + FT * sp[1]; pa.y = ya; pb.y = yb;
                    Debug.Log("[SOLVE] ford span " + sp[0] + "-" + sp[1] + " ends y " + ya.ToString("F2") + " / " + yb.ToString("F2"));
                    foreach (float lat in new[] { -1.4f, -0.7f, 0f, 0.7f, 1.4f }) yield return PlacePlank(pa, pb, lat, FR, 0.1f, (pb - pa).magnitude + 0.1f);
                }

                yield return new WaitForSecondsRealtime(1.5f);
                yield break;
            }

            float arc = k == 3 ? 330f : 646f;
            Vector2 p = FragileCargo.Game.Art.TrackPath.At(arc), t = FragileCargo.Game.Art.TrackPath.Tangent(arc);
            Vector3 T = new Vector3(t.x, 0f, t.y), R = new Vector3(t.y, 0f, -t.x), P = new Vector3(p.x, 0f, p.y);
            float[] lats = { -1.4f, -0.7f, 0f, 0.7f, 1.4f };
            if (k == 9)
            {
                // deck level = top of the near Deck block at fwd 9.5; the far deck starts where the climb-out meets it (fwd 18.9)
                float cy = DevRig.Car.Body.position.y + 30f;
                if (!GroundAt(P + T * 9.9f, cy, out float deckY) || !GroundAt(P + T * 20.0f, cy, out float farY)) { Debug.Log("[SOLVE] culvert: no deck found"); yield break; }
                string prof = ""; for (float fw = 0f; fw <= 36f; fw += 4f) { GroundAt(P + T * fw, cy, out float gy); prof += fw.ToString("F0") + ":" + gy.ToString("F2") + " "; }
                Debug.Log("[SOLVE] culvert profile (fwd:y) " + prof);
                for (float fw = 0f; fw <= 24f; fw += 4f)
                {
                    string hs = "";
                    foreach (RaycastHit rh in Physics.RaycastAll(new Vector3(P.x + T.x * fw, cy, P.z + T.z * fw), Vector3.down, 90f, ~0, QueryTriggerInteraction.Ignore))
                        hs += " " + rh.collider.transform.parent?.name + "/" + rh.collider.name + "@" + rh.point.y.ToString("F2");
                    FragileCargo.Core.Level.AmazonHeight.Prepare();
                    Debug.Log("[SOLVE] culvert fwd " + fw.ToString("F0") + " G=" + FragileCargo.Core.Level.AmazonHeight.Height(P.x + T.x * fw, P.z + T.z * fw).ToString("F2") + " terrainSample=" + (Terrain.activeTerrain != null ? Terrain.activeTerrain.SampleHeight(new Vector3(P.x + T.x * fw, 0f, P.z + T.z * fw)) + Terrain.activeTerrain.transform.position.y : -1f).ToString("F2") + ":" + hs);
                }
                float h = deckY;
                Vector3 a = P + T * 9.9f, b = P + T * 20.0f; a.y = h; b.y = farY;
                foreach (float lat in lats) yield return PlacePlank(a, b, lat, R, 0.1f, (b - a).magnitude + 0.1f);
                Debug.Log("[SOLVE] culvert: 5 long planks laid at deck y=" + h.ToString("F2"));
            }
            else
            {
                if (!GroundAt(P + T * 1.6f, DevRig.Car.Body.position.y + 30f, out float topY) || !GroundAt(P - T * 8f, DevRig.Car.Body.position.y + 30f, out float lowY) || !GroundAt(P + T * ((mode & 2) != 0 ? 15.5f : 11f), DevRig.Car.Body.position.y + 30f, out float lowY2)) { Debug.Log("[SOLVE] barricade: no ground"); yield break; }
                Vector3 u0 = P - T * 8f, u1 = P + T * 0.35f; u0.y = lowY; u1.y = topY;
                Vector3 d0 = P + T * 2.85f, d1 = P + T * ((mode & 2) != 0 ? 15.5f : 11f); d0.y = topY; d1.y = lowY2;
                float lenU = (u1 - u0).magnitude + 0.1f, lenD = (d1 - d0).magnitude + 0.1f;
                foreach (float lat in lats) yield return PlacePlank(u0, u1, lat, R, 0.1f, lenU);
                if ((mode & 1) == 0) foreach (float lat in lats) yield return PlacePlank(d0, d1, lat, R, 0.1f, lenD);
                Debug.Log("[SOLVE] barricade: ramps up (" + lenU.ToString("F1") + " m) and down (" + lenD.ToString("F1") + " m) top y=" + topY.ToString("F2") + " low=" + lowY.ToString("F2") + "/" + lowY2.ToString("F2"));
            }

            yield return new WaitForSecondsRealtime(1.5f);   // let the boards settle and seat
        }
    }
}
