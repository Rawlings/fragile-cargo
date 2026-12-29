using System.Collections.Generic;
using FragileCargo.Core;
using FragileCargo.Core.Level;
using FragileCargo.Core.Slapstick;
using FragileCargo.FieldBuilding;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// Rider jobs on the long stretches of the Amazon route between the set pieces (agent amazonjobs, 2026-12-19). Two kinds, four placements, never a lock for a lone driver:
    /// MUD WALLOW = a short sink in the road (the same SurfaceGrip_Sink asset (grip 0.4, drag 0.23) as the tow pull-out) with a firm lane beside it: take the lane, run it fast, or stall and let the crew shove (Shift+W) with the shove
    /// digging the drag out (PushRules.SandRelief now also applies to mud zones); the host raises the "Bogged" hint. BRANCH PILE = a fallen-branch pile hugging one verge with a lane a hitched rig fits;
    /// riders step off and hold the work key beside it to clear it (more hands are faster), the driver can swerve round it. Arcs are requested here and nudged clear of camps, bridges and set pieces.
    /// </summary>
    public static partial class AmazonSettlements
    {
        private const float WallowLen = 10f, WallowLatA = -5.4f, WallowLatB = 2.4f;
        private const float PileWidth = 5.2f, PileDepth = 3.4f, PileHeight = 1.4f, RoadHalf = 5f;
        private static int _jobId;
        /// <summary>Final arcs the road jobs ended up at (name -> arc), logged and read by tests/tools.</summary>
        public static readonly List<KeyValuePair<string, float>> RoadJobArcs = new List<KeyValuePair<string, float>>();

        private static float ClearArc(float want, float length)
        {
            float[] blocked = BlockedArcs(out float[] radii);
            for (float a = want; a < want + 260f; a += 6f)
            {
                bool ok = true;
                for (int i = 0; i < blocked.Length && ok; i++) if (a + length > blocked[i] - radii[i] - 8f && a < blocked[i] + radii[i] + 8f) ok = false;
                foreach (ChallengeZone z in ChallengeZones.For(AmazonLevel.Instance)) if (ok && a + length > z.Start - 40f && a < z.End + 20f) ok = false;
                if (ok) return a;
            }

            return want;
        }

        private static void BuildRoadJobs()
        {
            RoadJobArcs.Clear();
            _jobId = 200;
            var root = new GameObject("RoadJobs");
            root.transform.SetParent(_root, false);
            root.AddComponent<FragileCargo.Networking.SlapstickNet>();
            Transform keep = _ch;
            _ch = root.transform;
            Wallow(ClearArc(190f, WallowLen), "Mud wallow A");
            BranchJob(ClearArc(1290f, PileDepth), "Branch pile A", 1f);
            Wallow(ClearArc(1860f, WallowLen), "Mud wallow B");
            BranchJob(ClearArc(3395f, PileDepth), "Branch pile B", -1f);
            _ch = keep;
        }

        private static void Wallow(float arc, string name)
        {
            var g0 = new GameObject(name);
            g0.transform.SetParent(_ch, false);
            Transform keep = _ch; _ch = g0.transform;
            RoadJobArcs.Add(new KeyValuePair<string, float>(name, arc));
            Frame f = FrameAt(arc);
            float l = WallowLen;
            Material sinkMat = Mat("SinkMud", TrackDir + "pad_alpha.png", TrackDir + "aerial_mud_1_nor.jpg", new Color(0.10f, 0.06f, 0.04f, 1f), Vector2.one, 0.3f, true);
            Decal("WallowDecal", f, WallowLatA - 0.6f, WallowLatB + 0.6f, -1.5f, l + 1.5f, sinkMat, 0.12f);
            Decal("WallowDeep", f, WallowLatA + 1f, WallowLatB - 1f, 1f, l - 1f, sinkMat, 0.15f);
            float c = (WallowLatA + WallowLatB) * 0.5f, w = WallowLatB - WallowLatA;
            var g = new GameObject("WallowSurface");
            g.transform.SetParent(_ch, false);
            Vector3 p0 = Wd(f, c, 0f, 0.03f), p1 = Wd(FrameAt(arc + l), c, 0f, 0.03f);
            g.transform.SetPositionAndRotation((p0 + p1) * 0.5f - Vector3.up * 0.05f, Quaternion.LookRotation((p1 - p0).normalized, Vector3.up));
            g.AddComponent<BoxCollider>().size = new Vector3(w, 0.1f, l);
            g.AddComponent<SurfaceGripZone>().Config = GripCfg("SurfaceGrip_Sink", RouteBeats.SinkGrip, RouteBeats.SinkRoll);
            Material pool = Mat("SinkMudWet", TrackDir + "track_albedo.png", null, new Color(0.22f, 0.13f, 0.09f, 1f), Vector2.one, 0.85f, false);
            for (float d = 0.5f; d < l; d += 2.2f)
            {
                Frame pf = FrameAt(arc + d);
                for (float pl = WallowLatA + 1.4f; pl < WallowLatB; pl += 2.4f)
                    Prim(PrimitiveType.Sphere, _ch, "MudPool", Wd(pf, pl, 0f, 0.0f), new Vector3(3.0f, 0.1f, 3.0f), Quaternion.identity, pool, false);
            }

            // the firm lane beside it reads as a lane: dark berm on the wallow side, reeds, ruts leading in
            var rr = new System.Random((int)arc);
            for (float d = -1f; d <= l + 1f; d += 2.6f)
            {
                Frame bf = FrameAt(arc + d);
                Prim(PrimitiveType.Sphere, _ch, "MudBerm", Wd(bf, WallowLatA - 0.4f, 0f, 0.04f), new Vector3(3.4f, 0.14f, 2.8f), Quaternion.identity, pool, false);
                for (int r = 0; r < 4; r++)
                    Prim(PrimitiveType.Cylinder, _ch, "Reed", Wd(bf, WallowLatA - 1.2f - (float)rr.NextDouble() * 1.6f, (float)rr.NextDouble() * 2f, 1.1f), new Vector3(0.07f, 1.1f, 0.07f), Quaternion.identity, _dark, false);
            }

            foreach (float rl in new[] { -1.7f, 0.9f })
                for (float rd = -16f; rd < 0f; rd += 4.4f)
                {
                    Frame rf = FrameAt(arc + rd);
                    Prim(PrimitiveType.Sphere, _ch, "Rut", Wd(rf, rl, 0f, 0.02f), new Vector3(0.4f, 0.04f, 4.4f), Quaternion.Euler(0f, YawOf(rf.T), 0f), pool, false);
                }

            _ch = keep;
            Debug.Log("[ROADJOB] " + name + " arc=" + arc.ToString("F0"));
        }

        private static void BranchJob(float arc, string name, float side)
        {
            var root = new GameObject(name);
            root.transform.SetParent(_ch, false);
            RoadJobArcs.Add(new KeyValuePair<string, float>(name, arc));
            Frame f = FrameAt(arc);
            float lat = BranchRules.PileCentreLat(RoadHalf, PileWidth, side);   // hugging the verge on `side`
            Vector3 centre = Wd(f, lat, 0f, 0f);
            Quaternion yawRot = Quaternion.Euler(0f, YawOf(f.T), 0f);
            root.transform.SetPositionAndRotation(centre, Quaternion.identity);
            var pile = new GameObject("Pile").transform;
            pile.SetParent(root.transform, false);
            // visual: the Blender log-jam pile when the model exists, else a heap of branches from logs; the whole thing shrinks while it is worked
            string model = "Own_Prop_LogJam_0" + (1 + (_jobId % 4));
            if (Prop(pile, model, new Vector3(centre.x, -0.4f, centre.z), YawOf(f.T) + 90f, 1.0f)   /* Prop adds the terrain height itself */ == null)
            {
                var rng = new System.Random((int)arc);
                for (int k = 0; k < 9; k++)
                {
                    float la = ((float)rng.NextDouble() - 0.5f) * (PileWidth - 0.8f), fa = ((float)rng.NextDouble() - 0.5f) * (PileDepth - 0.6f);
                    LogAlong(pile, "Branch", Wd(f, lat + la, fa, 0.35f + 0.28f * (k % 3)), Dir3(f.R) * ((float)rng.NextDouble() - 0.5f) + Dir3(f.T) * ((float)rng.NextDouble() - 0.5f), 0.14f + 0.08f * (float)rng.NextDouble(), 3.2f, _bark, false);
                }
            }

            var block = new GameObject("PileBlock");
            block.transform.SetParent(root.transform, false);
            block.transform.rotation = yawRot;
            var box = block.AddComponent<BoxCollider>();
            box.size = new Vector3(PileWidth, PileHeight, PileDepth);
            box.center = new Vector3(0f, PileHeight * 0.5f, 0f);
            // where a rider stands: on the open side of the pile, an arm's length from its inner face
            var work = new GameObject("WorkPoint").transform;
            work.SetParent(root.transform, false);
            work.position = Wd(f, lat - side * (PileWidth * 0.5f + 0.9f), 0f, 0f);
            var dev = root.AddComponent<BranchPile>();
            dev.Cfg = DesertSlapstick.Config();
            dev.Id = _jobId++;
            dev.Setup(pile, work, new Collider[] { box });
            // a contextual one-line cue on approach (any player), like the other beats
            BeatHintAt(Wd(f, 0f, -8f, 1f), "", "Fallen branches: go round, or stop and clear them together (hold the work key beside the pile)");
            Debug.Log("[ROADJOB] " + name + " arc=" + arc.ToString("F0") + " id=" + dev.Id + " freeLane=" + BranchRules.FreeLane(RoadHalf * 2f, PileWidth).ToString("F1"));
        }
    }
}
