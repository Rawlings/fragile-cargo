using System;
using System.Collections.Generic;
using FragileCargo.Core;
using FragileCargo.Core.Level;
using FragileCargo.Game.Art;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// Settlements workstream (S), part 3: the challenge set pieces spread over the 3.6 km route (a hazard roughly every 25-35 s at 6-9 m/s).
    /// Each is placed by arc length on the v2 track, announced by a yellow warning sign ~45 m before it, passable at 6-9 m/s without luck (open lanes
    /// are at least 6 m wide), and has simplified colliders (boxes, capsules, spheres). Anything the car must drive over uses smooth boxes/capsules.
    /// The mud pits are VISUAL + a low-friction collider: the raycast car ignores PhysicsMaterial, so the lead may hook "MudSurface" into a grip multiplier.
    /// </summary>
    public static partial class AmazonSettlements
    {
        private static int _challengeCount;
        /// <summary>Spawn points for loose rigid logs (server-spawned NetworkedLog); read by GameSceneBuilder.</summary>
        public static readonly List<Transform> LooseLogPoints = new List<Transform>();
        // Log hop layout (metres along the track from the zone start / lateral): kicker ramp, then a heavy loose log across the road.
        private const float HopLogFwd = 16.5f, HopLogLength = 6.4f, HopSpareLat = 8.4f, HopSpareFwd = 6f;
        /// <summary>Spawn points for loose rigid barrels (server-spawned NetworkedProp); read by GameSceneBuilder.</summary>
        public static readonly List<Transform> LooseBarrelPoints = new List<Transform>();
        // Log jam: clusters of loose logs lie crossed over the road (metres from the zone start); tunables, no scripted fix.
        private static readonly float[] JamFwd = { 14f, 40f, 66f };
        private const float JamYaw = 22f, JamLatA = -2.4f, JamLatB = 2.6f, JamFwdGap = 3.2f;
        // Barrel slalom: gates of loose barrels (count, spacing m, wall barrels, barrel pitch m).
        private const int SlalomGates = 4, SlalomWall = 6;   // 6 barrels from the edge leave a >= 7 m straight-through gap
        private const float SlalomSpacing = 18f, SlalomPitch = 1.4f, SlalomInner = 3.9f;
        // Gaps for the 1.65x bus (~3.3 m wide) + 1.4x trailer (~3.1 m): the straight-through gap in log chicanes / switchback barriers is 2 x this (m), >= 5.5 m.
        private const float ChicaneInner = 3.5f, BarrierInner = 3.5f;
        private static Transform _ch;
        private static Material _mudDecal, _waterMat, _detourMat;
        private static PhysicsMaterial _slick;
        private static readonly Color Ink = new Color(0.1f, 0.06f, 0.04f);
        private static readonly Color Yellow = new Color(1f, 0.78f, 0.1f);

        private struct Spec { public string Name; public float S; public float Length; public Action<float, float> Build; }

        private static void BuildChallenges()
        {
            _challengeCount = 0;
            LooseLogPoints.Clear();
            LooseBarrelPoints.Clear();
            var go = new GameObject("Challenges");
            go.transform.SetParent(_root, false);
            _ch = go.transform;
            _mudDecal = Mat("MudPit", TrackDir + "pad_alpha.png", TrackDir + "aerial_mud_1_nor.jpg", new Color(0.30f, 0.20f, 0.15f, 1f), Vector2.one, 0.08f, true);
            _waterMat = Mat("FordWater", TrackDir + "pad_alpha.png", null, new Color(0.10f, 0.20f, 0.20f, 0.78f), Vector2.one, 0.55f, true);
            _detourMat = Mat("DetourTrack", TrackDir + "pad_alpha.png", TrackDir + "aerial_mud_1_nor.jpg", new Color(0.9f, 0.8f, 0.72f, 1f), Vector2.one, 0.02f, true);
            string slickPath = TrackDir + "MudSurface.asset";
            _slick = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(slickPath);
            if (_slick == null)
            {
                _slick = new PhysicsMaterial("MudSurface") { staticFriction = 0.3f, dynamicFriction = 0.25f, frictionCombine = PhysicsMaterialCombine.Minimum };
                AssetDatabase.CreateAsset(_slick, slickPath);
            }

            var specs = new List<Spec>
            {
                new Spec { Name = "Timber barricade", S = ChallengeZones.Get("Timber barricade").S, Length = ChallengeZones.Get("Timber barricade").Length, Build = (s, l) => TimberBarricade(s, l) },
                new Spec { Name = "Mud pit 1", S = ChallengeZones.Get("Mud pit 1").S, Length = ChallengeZones.Get("Mud pit 1").Length, Build = (s, l) => MudPit(s, 24f, -1f) },
                new Spec { Name = "Culvert gap", S = ChallengeZones.Get("Culvert gap").S, Length = ChallengeZones.Get("Culvert gap").Length, Build = (s, l) => CulvertGap(s, l) },
                new Spec { Name = "Cliff edge 1", S = ChallengeZones.Get("Cliff edge 1").S, Length = ChallengeZones.Get("Cliff edge 1").Length, Build = (s, l) => CliffEdge(s, 76f) },
                new Spec { Name = "Winch hill", S = ChallengeZones.Get("Winch hill").S, Length = ChallengeZones.Get("Winch hill").Length, Build = (s, l) => WinchHill(s, l) },
                new Spec { Name = "Narrow ledge", S = ChallengeZones.Get("Narrow ledge").S, Length = ChallengeZones.Get("Narrow ledge").Length, Build = (s, l) => NarrowLedge(s, 42f) },
                new Spec { Name = "Rickety planks", S = ChallengeZones.Get("Rickety planks").S, Length = ChallengeZones.Get("Rickety planks").Length, Build = (s, l) => PlankDeck(s, 38f) },
                new Spec { Name = "Slick bend", S = ChallengeZones.Get("Slick bend").S, Length = ChallengeZones.Get("Slick bend").Length, Build = (s, l) => SlickBend(s, 24f) },
                new Spec { Name = "Tow pull-out", S = ChallengeZones.Get("Tow pull-out").S, Length = ChallengeZones.Get("Tow pull-out").Length, Build = (s, l) => TowPullOut(s, l) },
                new Spec { Name = "Steep switchback", S = ChallengeZones.Get("Steep switchback").S, Length = ChallengeZones.Get("Steep switchback").Length, Build = (s, l) => Switchback(s) },
                new Spec { Name = "Sidehill", S = ChallengeZones.Get("Sidehill").S, Length = ChallengeZones.Get("Sidehill").Length, Build = (s, l) => Sidehill(s, l) },
                new Spec { Name = "Whoops", S = ChallengeZones.Get("Whoops").S, Length = ChallengeZones.Get("Whoops").Length, Build = (s, l) => Whoops(s, l) },
                new Spec { Name = "Mine tunnel", S = ChallengeZones.Get("Mine tunnel").S, Length = ChallengeZones.Get("Mine tunnel").Length, Build = (s, l) => MineTunnel(s, l) },
                new Spec { Name = "Mud bog", S = ChallengeZones.Get("Mud bog").S, Length = ChallengeZones.Get("Mud bog").Length, Build = (s, l) => MudBog(s, 36f) },
                new Spec { Name = "Zip drop", S = ChallengeZones.Get("Zip drop").S, Length = ChallengeZones.Get("Zip drop").Length, Build = (s, l) => ZipDrop(s, l) },
                new Spec { Name = "Two-hop ford", S = ChallengeZones.Get("Two-hop ford").S, Length = ChallengeZones.Get("Two-hop ford").Length, Build = (s, l) => TwoHopFord(s, l) },
                new Spec { Name = "Cliff edge 3", S = ChallengeZones.Get("Cliff edge 3").S, Length = ChallengeZones.Get("Cliff edge 3").Length, Build = (s, l) => CliffEdge(s, 62f) },
                new Spec { Name = "Flooded ford", S = ChallengeZones.Get("Flooded ford").S, Length = ChallengeZones.Get("Flooded ford").Length, Build = (s, l) => Ford(s, 38f) },
                new Spec { Name = "Log slalom", S = ChallengeZones.Get("Log slalom").S, Length = ChallengeZones.Get("Log slalom").Length, Build = (s, l) => Slalom(s, SlalomGates, SlalomSpacing) },
            };

            float[] blocked = BlockedArcs(out float[] radii);
            foreach (Spec sp in specs)
            {
                for (int i = 0; i < blocked.Length; i++)
                {
                    if (sp.S + sp.Length > blocked[i] - radii[i] && sp.S - 48f < blocked[i] + radii[i])
                        Debug.LogWarning("[SETTLE] challenge '" + sp.Name + "' (s=" + sp.S + ") overlaps a camp/bridge zone at s=" + blocked[i].ToString("F0"));
                }

                var g = new GameObject(sp.Name);
                g.transform.SetParent(_ch, false);
                Transform keep = _ch;
                _ch = g.transform;
                try { sp.Build(sp.S, sp.Length); } catch (Exception e) { Debug.LogError("[Settlements] challenge " + sp.Name + ": " + e); }
                _ch = keep;
                _challengeCount++;
                Vector2 p = TrackPath.At(sp.S);
                Debug.Log("[SETTLE] challenge " + sp.Name + " s=" + sp.S.ToString("F0") + " at (" + p.x.ToString("F0") + ", " + G(p.x, p.y).ToString("F1") + ", " + p.y.ToString("F0") + ")");
            }
            // Early set piece, ~150 m out from Base Camp: a log-built kicker with a heavy loose log past it (the same open-ended hop as Log jump 1). Plus a lookout tower on the far ridge.
            LogHop(DockKickerArc, true);
            // Owner: no banners/flags over the road (HopGantry removed 2026-12-12).
            RidgeTower();
            BuildRoadJobs();
        }

        /// <summary>Tall log gantry with a yellow board across the road ~100 m from Base Camp (in the spawn line of sight, before the washboard and the early hop), readable from far up the track.</summary>
        private static void HopGantry(float s0)
        {
            Frame f = FrameAt(s0);
            Vector3 r = Dir3(f.R);
            float half = Mathf.Max(7.4f, RouteClearance.MinClearWidth * 0.5f + 1f), hgt = Mathf.Max(8.5f, RouteClearance.MinClearHeight + 3.1f);   // tarps hang 3 m under the beam: their lower edge still clears the roof box
            foreach (float sx in new[] { -1f, 1f }) Post(_ch, "GantryPost", Wd(f, sx * half, 0f, -0.3f), 0.32f, hgt, _bark);
            Cube(_ch, "GantryBeam", Wd(f, 0f, 0f, hgt - 0.4f), new Vector3(half * 2f + 1f, 0.5f, 0.5f), _bark, YawOf(f.T));
            // no world signs (owner order): two bright hanging tarps read from far away instead
            Cube(_ch, "GantryTarpA", Wd(f, -3.4f, 0f, hgt - 1.7f), new Vector3(5.6f, 2.6f, 0.1f), _tarpOrange, YawOf(f.T));
            Cube(_ch, "GantryTarpB", Wd(f, 3.4f, 0f, hgt - 1.7f), new Vector3(5.6f, 2.6f, 0.1f), _tarpRed, YawOf(f.T));
        }

        /// <summary>Landmark on the far ridge above the gorge: a tall timber lookout with a red beacon, visual only (no collider), readable from Base Camp.</summary>
        private static void RidgeTower()
        {
            var g = new GameObject("Ridge lookout");
            g.transform.SetParent(_ch, false);
            const float x = 585f, z = 1045f, h = 64f;
            float y = G(x, z);
            for (int i = 0; i < 4; i++)
            {
                float sx = (i & 1) == 0 ? -1f : 1f, sz = (i & 2) == 0 ? -1f : 1f;
                Vector3 b = new Vector3(x + sx * 5f, y - 1f, z + sz * 5f), t = new Vector3(x + sx * 2.4f, y + h, z + sz * 2.4f);
                LogAlong(g.transform, "Leg", (b + t) * 0.5f, t - b, 0.7f, (t - b).magnitude, _dark, false);
            }
            for (int k = 1; k <= 3; k++)
            {
                float yy = y + k * 16f, half = Mathf.Lerp(5f, 2.4f, (k * 16f) / h);
                Cube(g.transform, "Brace", new Vector3(x, yy, z - half), new Vector3(half * 2f, 0.3f, 0.3f), _wood);
                Cube(g.transform, "Brace", new Vector3(x, yy, z + half), new Vector3(half * 2f, 0.3f, 0.3f), _wood);
                Cube(g.transform, "Brace", new Vector3(x - half, yy, z), new Vector3(0.3f, 0.3f, half * 2f), _wood);
                Cube(g.transform, "Brace", new Vector3(x + half, yy, z), new Vector3(0.3f, 0.3f, half * 2f), _wood);
            }
            // weathered timber cabin + corrugated iron roof (not flat red: director audit); the red stays as a painted band + the beacon so it still reads from base camp
            Cube(g.transform, "Cabin", new Vector3(x, y + h + 1.7f, z), new Vector3(9f, 3.6f, 9f), _wood);
            Cube(g.transform, "CabinBand", new Vector3(x, y + h + 2.5f, z), new Vector3(9.2f, 0.9f, 9.2f), _tarpRed);
            Cube(g.transform, "CabinRail", new Vector3(x, y + h + 0.25f, z), new Vector3(10.4f, 0.35f, 10.4f), _bark);
            Cube(g.transform, "Roof", new Vector3(x, y + h + 3.85f, z), new Vector3(10f, 0.7f, 10f), _metal);
            Post(g.transform, "Mast", new Vector3(x, y + h + 4.1f, z), 0.18f, 9f, _metal);   // base sunk into the roof (top at h+4.2)
            GameObject beacon = Prim(PrimitiveType.Sphere, g.transform, "Beacon", new Vector3(x, y + h + 13.6f, z), Vector3.one * 2.2f, Quaternion.identity, _tarpRed);
            Material glow = new Material(_tarpRed) { name = "BeaconGlow" };
            glow.EnableKeyword("_EMISSION"); glow.SetColor("_EmissionColor", new Color(3f, 0.25f, 0.1f));
            beacon.GetComponent<Renderer>().sharedMaterial = glow;
        }

        private static float[] BlockedArcs(out float[] radii)
        {
            var arcs = new List<float>(); var rad = new List<float>();
            arcs.Add(0f); rad.Add(40f);
            foreach (Vector3 cp in AmazonLayout.Checkpoints) { arcs.Add(TrackPath.ArcOf(cp.x, cp.z, out _)); rad.Add(24f); }
            foreach (AmazonLayout.CreekCrossing c in AmazonLayout.Crossings) { arcs.Add(TrackPath.ArcOf(c.Center.x, c.Center.y, out _)); rad.Add(c.Width * 0.5f + 12f); }
            radii = rad.ToArray();
            return arcs.ToArray();
        }

        // ---------------------------------------------------------------- helpers

        /// <summary>World position at (lat, fwd) with the terrain height plus <paramref name="dy"/>.</summary>
        private static Vector3 Wd(Frame f, float lat, float fwd, float dy)
        {
            Vector2 q = XZ(f, lat, fwd);
            return new Vector3(q.x, G(q.x, q.y) + dy, q.y);
        }

        private static Vector3 Dir3(Vector2 v) => new Vector3(v.x, 0f, v.y);

        /// <summary>Yellow warning board ~45 m before a hazard (right of the track) with an orange flag on the other side.</summary>
        private static void Warn(string text, float s0, float before = 46f)
        {
            Frame f = FrameAt(s0 - before);
            float w = Mathf.Clamp(0.5f * text.Length + 1.2f, 3.2f, 7f);
            GameObject sign = Sign(_ch, text, P(f, 7.4f, 0f, 2.9f), YawOf(-f.T), w, 1.2f, Ink, _dark, true, Yellow);
            Boxify(sign.transform);
        }

        private static GameObject Boulder(Transform parent, string name, Vector3 xzDy, float yaw, float size, int rockIndex)
        {
            string[] rocks = { "SM_Gen_Env_Rock_04", "SM_Gen_Env_Rock_08", "SM_Gen_Env_Rock_06", "SM_Gen_Env_Rock_02", "SM_Gen_Env_Rock_05", "SM_Gen_Env_Rock_07", "SM_Gen_Env_Rock_03" };
            GameObject r = Rock(parent, rocks[Mathf.Abs(rockIndex) % rocks.Length], xzDy, yaw, size, false);
            if (r == null)
            {
                r = Prim(PrimitiveType.Sphere, parent, name, new Vector3(xzDy.x, G(xzDy.x, xzDy.z) + size * 0.3f, xzDy.z), new Vector3(size, size * 0.65f, size), Quaternion.Euler(0f, yaw, 0f), _dark, true);
                return r;
            }

            r.name = name;
            Bounds b = VendorProps.RendererBounds(r);
            var sc = r.AddComponent<SphereCollider>();
            sc.center = r.transform.InverseTransformPoint(b.center);
            float s = r.transform.lossyScale.x;
            sc.radius = Mathf.Min(b.extents.x, b.extents.z, b.extents.y * 1.15f) * 0.95f / Mathf.Max(0.0001f, s);
            return r;
        }

        /// <summary>A low log lying across the track from lateral <paramref name="latA"/> to <paramref name="latB"/> at forward distance <paramref name="fwd"/> (capsule collider).</summary>
        /// <summary>First-30-seconds hint, visible from the spawn: a fallen trunk across most of the road with a gap at the right and a loose log in it. A situation, not a lock: ram the loose log, squeeze past, hop, or detour.</summary>
        private static void OpeningHint(float s0)
        {
            var g = new GameObject("Opening hint");
            g.transform.SetParent(_ch, false);
            Transform keep = _ch;
            _ch = g.transform;
            Frame f = FrameAt(s0);
            LogAcross(f, 0f, -7.5f, 0.6f, 0.62f, 0f, "FallenTrunk");
            LogAcross(f, 0.3f, -7.0f, -1.5f, 0.45f, 1.0f, "TrunkUpper");
            LogAlong(_ch, "TrunkStub", Wd(f, -8.2f, 0f, 0.5f), Dir3(f.T), 0.75f, 1.8f, _bark, true);
            AddLooseLog(f, 1.6f, 3.4f, "OpeningLog");
            _ch = keep;
        }

        private static GameObject LogAcross(Frame f, float fwd, float latA, float latB, float radius, float lift, string name)
        {
            float mid = (latA + latB) * 0.5f, len = Mathf.Abs(latB - latA);
            return LogAlong(_ch, name, Wd(f, mid, fwd, radius + lift), Dir3(f.R), radius, len, _bark, true);
        }

        /// <summary>A box whose top surface runs from <paramref name="a"/> to <paramref name="b"/> (world points), <paramref name="width"/> wide across <paramref name="rightH"/>.</summary>
        private static GameObject Slab(string name, Vector3 a, Vector3 b, float width, float thick, Vector3 rightH, Material m)
        {
            Vector3 fwd = (b - a).normalized;
            Vector3 right = (rightH - Vector3.Dot(rightH, fwd) * fwd).normalized;
            Vector3 up = Vector3.Cross(fwd, right);
            float len = (b - a).magnitude;
            Vector3 center = (a + b) * 0.5f - up * (thick * 0.5f);
            if (m != null) return Prim(PrimitiveType.Cube, _ch, name, center, new Vector3(width, thick, len), Quaternion.LookRotation(fwd, up), null, true);
            return null;
        }

        /// <summary>Invisible smooth collider: top surface from a to b.</summary>
        private static void SlabCollider(string name, Vector3 a, Vector3 b, float width, float thick, Vector3 rightH, PhysicsMaterial mat = null, bool mud = false, string gripAsset = "SurfaceGrip_Mud")
        {
            Vector3 fwd = (b - a).normalized;
            Vector3 right = (rightH - Vector3.Dot(rightH, fwd) * fwd).normalized;
            Vector3 up = Vector3.Cross(fwd, right);
            var g = new GameObject(name);
            g.transform.SetParent(_ch, false);
            g.transform.SetPositionAndRotation((a + b) * 0.5f - up * (thick * 0.5f), Quaternion.LookRotation(fwd, up));
            var bc = g.AddComponent<BoxCollider>();
            bc.size = new Vector3(width, thick, (b - a).magnitude);
            if (mat != null) bc.sharedMaterial = mat;
            if (mud) g.AddComponent<FragileCargo.Core.SurfaceGripZone>().Config = MudGrip(gripAsset);
        }

        /// <summary>The mud grip/drag config asset (tune in the inspector; RaycastVehicle ignores PhysicsMaterial so this is what makes mud slow).</summary>
        private static FragileCargo.Core.SurfaceGripConfig MudGrip(string asset = "SurfaceGrip_Mud")
        {
            string path = "Assets/_Project/ScriptableObjects/Physics/" + asset + ".asset";
            var c = AssetDatabase.LoadAssetAtPath<FragileCargo.Core.SurfaceGripConfig>(path);
            if (c == null)
            {
                c = ScriptableObject.CreateInstance<FragileCargo.Core.SurfaceGripConfig>();
                AssetDatabase.CreateAsset(c, path);
            }

            return c;
        }

        private static GameObject VisualSlab(string name, Vector3 a, Vector3 b, float width, float thick, Vector3 rightH, Material m)
        {
            GameObject g = Slab(name, a, b, width, thick, rightH, m);
            if (g == null) return null;
            Collider c = g.GetComponent<Collider>();
            if (c != null) Object.DestroyImmediate(c);
            g.GetComponent<Renderer>().sharedMaterial = m;
            return g;
        }

        /// <summary>A fence/rail post with a capsule collider.</summary>
        private static GameObject RailPost(Vector3 baseWorld, float height, float radius)
        {
            GameObject p = Post(_ch, "RailPost", baseWorld, radius, height, _hazard);
            Capsulify(p.transform, radius, height);
            return p;
        }

        /// <summary>A conformed flat quad grid (decal) with its own material.</summary>
        private static GameObject Decal(string name, Frame f, float lat0, float lat1, float fwd0, float fwd1, Material m, float lift)
        {
            const int nx = 8, nz = 14;
            var verts = new Vector3[(nx + 1) * (nz + 1)];
            var uvs = new Vector2[verts.Length];
            for (int j = 0; j <= nz; j++)
            {
                for (int i = 0; i <= nx; i++)
                {
                    float u = i / (float)nx, v = j / (float)nz;
                    Vector2 q = XZ(f, Mathf.Lerp(lat0, lat1, u), Mathf.Lerp(fwd0, fwd1, v));
                    verts[j * (nx + 1) + i] = new Vector3(q.x, G(q.x, q.y) + lift, q.y);
                    uvs[j * (nx + 1) + i] = new Vector2(u, v);
                }
            }

            var tris = new List<int>();
            for (int j = 0; j < nz; j++)
            {
                for (int i = 0; i < nx; i++)
                {
                    int a = j * (nx + 1) + i, b = a + 1, c = a + nx + 1, d = c + 1;
                    tris.Add(a); tris.Add(c); tris.Add(b); tris.Add(b); tris.Add(c); tris.Add(d);
                }
            }

            var mesh = new Mesh { name = name };
            mesh.vertices = verts; mesh.uv = uvs; mesh.triangles = tris.ToArray();
            mesh.RecalculateNormals(); mesh.RecalculateTangents(); mesh.RecalculateBounds();
            var go = new GameObject(name);
            go.transform.SetParent(_ch, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = m;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        private static void GateFlags(Frame f, float fwd, float lat, Material cloth)
        {
            // no waypoint flags (owner order)
        }

        // ---------------------------------------------------------------- 1. washboard

        private static void Washboard(float s0, int n, float spacing)
        {
            Warn("WASHBOARD", s0);
            const float r = 0.32f;
            for (int i = 0; i < n; i++)
            {
                Frame f = FrameAt(s0 + i * spacing);
                LogAlong(_ch, "Washboard" + i, Wd(f, 0f, 0f, 0.2f - r), Dir3(f.R), r, 15f, i % 2 == 0 ? _hazard : _tarpOrange, true);   // alternating yellow/orange bars: the bark logs were invisible on the red dirt
            }

            Frame e = FrameAt(s0 + n * spacing);
            GateFlags(FrameAt(s0), 0f, 7.6f, _tarpOrange);
            GateFlags(e, 0f, -7.6f, _tarpOrange);
        }

        // ---------------------------------------------------------------- 2. fallen-log chicane

        private static void LogChicane(float s0, int n, float spacing, bool tall)
        {
            Warn("FALLEN LOGS", s0);
            var rng = new System.Random((int)s0);
            for (int i = 0; i < n; i++)
            {
                Frame f = FrameAt(s0 + 6f + i * spacing);
                float side = i % 2 == 0 ? 1f : -1f;
                float outer = side * 10.5f, inner = side * ChicaneInner;   // 1.65x bus + 1.4x trailer: the log covers only the outer part, leaving a straight-through gap of 2 * ChicaneInner = 7 m at the centre (and 14 m beside the log)
                float r = 0.34f + (tall && i % 2 == 1 ? 0.06f : 0f);
                LogAcross(f, 0f, inner, outer, r, 0f, "FallenLog" + i);
                if (i % 2 == 1) LogAlong(_ch, "FallenLogTop" + i, Wd(f, (inner + outer) * 0.5f + side * 1.0f, -0.35f, r * 2.2f + 0.2f), Dir3(f.R), 0.26f, Mathf.Abs(outer - inner) * 0.62f, _bark, true);
                Boulder(_ch, "EndRock" + i, P(f, inner + side * 0.9f, 0f), rng.Next(360), 2.0f, i);
                Boulder(_ch, "OuterRock" + i, P(f, outer + side * 1.8f, 0.5f), rng.Next(360), 3.0f, i + 3);
                // broken branches and a stump to make it read as a fallen tree
                Prop(_ch, "SM_Gen_Env_Stump_0" + (1 + i % 2), P(f, outer + side * 0.6f, -1.0f), rng.Next(360), 1.6f);
            }
        }

        // ---------------------------------------------------------------- 3. mud pit with detour

        private static void MudPit(float s0, float len, float mudSide)
        {
            Warn("MUD PIT", s0);
            Frame f = FrameAt(s0);
            // mud covers the track centre and mudSide's shoulder; the detour runs along the other shoulder
            float m0 = mudSide < 0 ? -10.5f : -2.2f, m1 = mudSide < 0 ? 2.2f : 10.5f;
            MudSheet("MudSheet", s0, len, m0, m1, 7);
            Decal("MudDecal", f, m0 - 1.5f, m1 + 1.5f, -2f, len + 2f, _mudDecal, 0.2f);
            Decal("MudDecalDeep", f, m0 + 1.5f, m1 - 1.5f, 3f, len - 3f, _mudDecal, 0.22f);
            // detour: worn track along the other side, bordered by flagged posts
            float divide = (mudSide < 0 ? 1f : -1f) * (RouteClearance.EnvelopeWidth * 0.5f + RouteClearance.SideMargin + 0.2f);   // 3.7 m: a centred bus keeps 1.2 m to the divider posts
            float d0 = mudSide < 0 ? divide + 0.6f : -10.2f - 1f, d1 = mudSide < 0 ? 10.2f + 1f : divide - 0.6f;
            Decal("DetourTrack", f, d0, d1, -8f, len + 10f, _detourMat, 0.08f);
            // slick collider (ends tapered to the ground)
            Vector3 a = Wd(f, 0f, 0f, 0.03f), b = Wd(f, 0f, len, 0.03f);
            Frame mid = FrameAt(s0 + len * 0.5f);
            SlabCollider("MudSurface", a, b, m1 - m0, 0.1f, Dir3(f.R), _slick, true);
            // reeds-like logs and rocks framing the pit so it reads from afar, flags at the detour mouth
            var rng = new System.Random((int)s0 + 5);
            for (int k = 0; k < 4; k++)
            {
                float fw = len * (k + 0.5f) / 4f;
                Boulder(_ch, "MudRock" + k, P(f, (mudSide < 0 ? -11.8f : 11.8f), fw), rng.Next(360), 2.2f, k);
            }

            for (int k = 0; k < 4; k++)
            {
                float fw = -4f + k * (len + 8f) / 3f;
                RailPost(Wd(f, divide, fw, 0f), 1.6f, 0.11f);
            }

            GateFlags(f, -4f, divide, _tarpOrange);
            GateFlags(f, len + 4f, divide, _tarpOrange);
            Sign(_ch, "DETOUR", P(FrameAt(s0 - 12f), mudSide < 0 ? 7.6f : -7.6f, 0f, 2.4f), YawOf(-f.T), 3.0f, 0.8f, Ink, _dark, true, Yellow);
            Boxify(_ch.GetChild(_ch.childCount - 1));
        }

        // ---------------------------------------------------------------- 4. log ramp hop

        /// <summary>Arc of the dock kicker: a built-by-locals earth-and-log ramp just before the river-camp broken bridge (the bridge zone starts ~3303), so jumping the short gap at speed is a visible alternative to laying planks.</summary>
        private const float DockKickerArc = 3286f;

        private static void LogHop(float s0, bool dockKicker = false)
        {
            if (!dockKicker) Warn("LOG JUMP", s0);
            Frame f = FrameAt(s0);
            Vector3 r = Dir3(f.R);
            const float w = 7.4f, h = 0.7f;
            Vector3 a = Wd(f, 0f, 0f, 0f), b = Wd(f, 0f, 5.5f, h), c = Wd(f, 0f, 8.5f, h), d = Wd(f, 0f, 11.5f, 0f);
            VisualSlab("RampUp", a, b, w, 0.35f, r, _wood);
            VisualSlab("RampDeck", b, c, w, 0.35f, r, _wood);
            VisualSlab("RampDown", c, d, w, 0.35f, r, _wood);
            SlabCollider("RampUpCol", a, b, w, 0.35f, r);
            SlabCollider("RampDeckCol", b, c, w, 0.35f, r);
            SlabCollider("RampDownCol", c, d, w, 0.35f, r);
            // log faces (visual) along the sides of the ramp and a log rail either side, so it reads as built from logs
            for (int k = 0; k < 6; k++)
            {
                float fw = 0.7f + k * 1.7f;
                float dy = Mathf.Clamp(Mathf.Min(fw / 5.5f, (11.5f - fw) / 3f, 1f), 0f, 1f) * h;
                LogAlong(_ch, "RampLog" + k, Wd(f, 0f, fw, dy + 0.02f), Dir3(f.R), 0.17f, w + 0.4f, _bark, false);
            }

            foreach (float sx in new[] { -1f, 1f })
            {
                // audit4: one rail per ramp slope (up / deck / down), heights taken from the centre-line deck so it never floats over, or cuts into, the banks
                float lat = sx * (w * 0.5f + 0.5f);
                float[] rf = { 0f, 5.5f, 8.5f, 11.5f }, ry = { 0f, h, h, 0f };
                for (int k = 0; k < 3; k++)
                {
                    Vector3 p0 = Wd(f, lat, rf[k], 0f), p1 = Wd(f, lat, rf[k + 1], 0f);
                    p0.y = Wd(f, 0f, rf[k], ry[k] + 0.45f).y; p1.y = Wd(f, 0f, rf[k + 1], ry[k + 1] + 0.45f).y;
                    LogAlong(_ch, "RampRail", (p0 + p1) * 0.5f, p1 - p0, 0.2f, (p1 - p0).magnitude + 0.3f, _bark, true);
                    // a post at each rail joint that reaches the real ground under it
                    float gy = Wd(f, lat, rf[k], 0f).y;
                    Post(_ch, "RampRailPost", new Vector3(p0.x, gy - 0.1f, p0.z), 0.1f, Mathf.Max(0.3f, p0.y - gy + 0.2f), _bark);
                    // audit5: intermediate posts every ~1.8 m so the long rail never hangs over the bank edge as a bare stick
                    int mid = Mathf.CeilToInt((p1 - p0).magnitude / 1.8f);
                    for (int q = 1; q < mid; q++)
                    {
                        float tq = q / (float)mid, fq = Mathf.Lerp(rf[k], rf[k + 1], tq);
                        Vector3 pg = Wd(f, lat, fq, 0f);
                        float ry2 = Mathf.Lerp(p0.y, p1.y, tq);
                        Post(_ch, "RampRailPost", new Vector3(pg.x, pg.y - 0.1f, pg.z), 0.1f, Mathf.Max(0.3f, ry2 - pg.y + 0.2f), _bark);
                    }
                    if (k == 2) { gy = Wd(f, lat, rf[3], 0f).y; Post(_ch, "RampRailPost", new Vector3(p1.x, gy - 0.1f, p1.z), 0.1f, Mathf.Max(0.3f, p1.y - gy + 0.2f), _bark); }
                }
                GateFlags(f, 0.5f, sx * (w * 0.5f + 1.2f), sx < 0 ? _tarpOrange : _tarpRed);
            }

            // A heavy loose log lies across the road past the kicker (physical rigid body, shoves, rolls, can be hopped, towed or bridged),
            // plus a spare short log on the verge to improvise with. No scripted solution.
            if (dockKicker) return;
            AddLooseLog(f, HopLogFwd, 0f, "HopLog");
            AddLooseLog(f, HopSpareFwd, HopSpareLat, "HopSpareLog");
        }

        // ---------------------------------------------------------------- 3b. mud bog (full-width slick mud, no clean detour: lay planks / tyres as traction mats, or hit it fast)

        private static void MudBog(float s0, float len)
        {
            Warn("MUD BOG", s0);
            Frame f = FrameAt(s0);
            MudSheet("BogSheet", s0, len, -10f, 10f, 4);
            Decal("BogDecal", f, -10.5f, 10.5f, -2f, len + 2f, _mudDecal, 0.2f);
            Decal("BogDeep", f, -8f, 8f, 3f, len - 3f, _mudDecal, 0.22f);
            SlabCollider("BogSurface", Wd(f, 0f, 0f, 0.03f), Wd(f, 0f, len, 0.03f), 21f, 0.1f, Dir3(f.R), _slick, true, "SurfaceGrip_Bog");
            var rng = new System.Random((int)s0 + 9);
            for (int k = 0; k < 6; k++)
            {
                float fw = len * (k + 0.5f) / 6f;
                Boulder(_ch, "BogRockL" + k, P(f, -11.8f, fw), rng.Next(360), 2.2f, k);
                Boulder(_ch, "BogRockR" + k, P(f, 11.8f, fw), rng.Next(360), 2.2f, k + 2);
            }

            foreach (float sx in new[] { -1f, 1f })
            {
                RailPost(Wd(f, sx * 9.2f, -3f, 0f), 1.6f, 0.11f);
                RailPost(Wd(f, sx * 9.2f, len + 3f, 0f), 1.6f, 0.11f);
                GateFlags(f, -3f, sx * 9.2f, _tarpOrange);
            }
        }

        private static void AddLooseLog(Frame f, float fwd, float lat, string name, float yawOff = 0f)
        {
            Vector3 p = Wd(f, lat, fwd, 0.6f);
            p.y = G(p.x, p.z) + 0.6f;
            var t = new GameObject(name).transform;
            t.SetParent(_ch, false);
            t.position = p;
            t.rotation = Quaternion.AngleAxis(yawOff, Vector3.up) * Quaternion.LookRotation(Dir3(f.R), Vector3.up);
            LooseLogPoints.Add(t);
        }

        // ---------------------------------------------------------------- log jam (loose logs piled across the road)

        private static void LogJam(float s0)
        {
            Warn("LOG JAM", s0);
            for (int k = 0; k < JamFwd.Length; k++)
            {
                Frame f = FrameAt(s0 + JamFwd[k]);
                float flip = k % 2 == 0 ? 1f : -1f;
                // two heavy logs crossed in a shallow X over the road: shove, hop (ramp/planks over them), tow or go round
                AddLooseLog(f, 0f, JamLatA * flip, "JamLog" + k + "a", JamYaw * flip);
                AddLooseLog(f, JamFwdGap, JamLatB * flip, "JamLog" + k + "b", -JamYaw * flip);
            }

            // a spare log on the verge before the first pile, to improvise with
            AddLooseLog(FrameAt(s0 + 2f), 0f, HopSpareLat, "JamSpareLog");
        }

        private static void AddLooseBarrel(Frame f, float fwd, float lat, string name)
        {
            Vector3 p = Wd(f, lat, fwd, 0.6f);
            p.y = G(p.x, p.z) + 0.6f;
            var t = new GameObject(name).transform;
            t.SetParent(_ch, false);
            t.SetPositionAndRotation(p, Quaternion.Euler(0f, (lat * 37f + fwd * 11f) % 360f, 0f));
            LooseBarrelPoints.Add(t);
        }

        // ---------------------------------------------------------------- 5. cliff edge hairpin with rail posts

        private static void CliffEdge(float s0, float len)
        {
            Warn("CLIFF EDGE", s0);
            // outside of the bend = the side away from where the track turns
            Frame a = FrameAt(s0), b = FrameAt(s0 + len);
            float turn = a.T.x * b.T.y - a.T.y * b.T.x;
            Frame mid = FrameAt(s0 + len * 0.5f);
            float side = turn > 0f ? 1f : -1f;   // left turn (turn>0): the outer edge is on the right (+)
            var rng = new System.Random((int)s0);
            Vector3 prev = default; bool havePrev = false;
            for (float d = 0f; d <= len; d += 4f)
            {
                Frame f = FrameAt(s0 + d);
                float lat = side * 7.6f;
                Vector3 baseP = Wd(f, lat, 0f, 0f);
                RailPost(baseP, 1.35f, 0.12f);
                Vector3 top = baseP + Vector3.up * 1.15f;
                if (havePrev) LogAlong(_ch, "TopRail", (prev + top) * 0.5f, top - prev, 0.09f, (top - prev).magnitude + 0.1f, _bark, true);
                if (havePrev) LogAlong(_ch, "MidRail", (prev + top) * 0.5f - Vector3.up * 0.5f, top - prev, 0.07f, (top - prev).magnitude + 0.1f, _bark, true);
                prev = top; havePrev = true;
                if (((int)(d / 4f)) % 3 == 1) Boulder(_ch, "EdgeRock", P(f, side * 11.5f, 0f), rng.Next(360), 2.4f + (float)rng.NextDouble(), (int)d);
            }

            GateFlags(a, 0f, side * 8.4f, _tarpRed);
            GateFlags(b, 0f, side * 8.4f, _tarpRed);
            // reflective chevrons (yellow boards) on the outside of the bend
            for (float d = 12f; d < len; d += 20f)
            {
                Frame f = FrameAt(s0 + d);
                var ch = Sign(_ch, "TURN", P(f, side * 9.2f, 0f, 1.9f), YawOf(-f.T), 1.7f, 0.9f, Ink, _dark, true, Yellow);
                Boxify(ch.transform);
            }
        }

        // ---------------------------------------------------------------- 6. rockfall field with a clear line

        private static void Rockfall(float s0, float len, int seed, int variant)
        {
            Warn("ROCKFALL", s0);
            var rng = new System.Random(seed);
            // clear line meanders; boulders keep >= 3.6 m from it (a 7.2 m lane)
            Func<float, float> line = d => 3.8f * Mathf.Sin(d / len * Mathf.PI * 2.0f * (variant == 1 ? 1f : 1.5f) + seed);
            int placed = 0, guard = 0;
            while (placed < 30 && guard++ < 400)
            {
                float d = 4f + (float)rng.NextDouble() * (len - 8f);
                float lat = ((float)rng.NextDouble() * 2f - 1f) * 10.5f;
                float size = 1.4f + (float)rng.NextDouble() * 1.8f;
                if (Mathf.Abs(lat - line(d)) < 3.6f + size * 0.5f) continue;
                Frame f = FrameAt(s0 + d);
                Boulder(_ch, "Boulder" + placed, P(f, lat, 0f), rng.Next(360), size, placed + seed);
                placed++;
            }

            // a couple of fallen logs that came down with the rocks (off the line)
            for (int k = 0; k < 2; k++)
            {
                float d = len * (0.3f + 0.4f * k);
                float lat = line(d) + (k == 0 ? 7f : -7f);
                Frame f = FrameAt(s0 + d);
                LogAlong(_ch, "FallenLog", Wd(f, lat, 0f, 0.4f), Dir3(f.T) + Dir3(f.R) * 0.5f, 0.35f, 5f, _bark, true);
            }

            GateFlags(FrameAt(s0), 0f, line(0f) + 4f, _tarpYellowOrNone());
            GateFlags(FrameAt(s0 + len), 0f, line(len) - 4f, _tarpYellowOrNone());
        }

        private static Material _tarpYellowOrNone() => _tarpOrange;

        // ---------------------------------------------------------------- 7. narrow ledge

        private static void NarrowLedge(float s0, float len)
        {
            Warn("NARROW", s0);
            var rng = new System.Random((int)s0);
            for (float d = 0f; d <= len; d += 5f)
            {
                Frame f = FrameAt(s0 + d);
                float taper = Mathf.Clamp01(Mathf.Min(d / 12f, (len - d) / 12f));   // funnel in and out
                float wall = Mathf.Lerp(8.4f, 4.4f, taper);
                Boulder(_ch, "WallRock", P(f, -wall - 1.2f, 0f), rng.Next(360), 4.2f, (int)d);
                Boulder(_ch, "WallRock2", P(f, -wall - 3.2f, 1.5f), rng.Next(360), 5f, (int)d + 2);
                // right side: drop with a log rail
                float rail = Mathf.Lerp(8.4f, 4.6f, taper);
                RailPost(Wd(f, rail, 0f, 0f), 1.3f, 0.12f);
                Frame g = FrameAt(s0 + d + 5f);
                float railNext = Mathf.Lerp(8.4f, 4.6f, Mathf.Clamp01(Mathf.Min((d + 5f) / 12f, (len - d - 5f) / 12f)));
                if (d + 5f <= len) LogAlong(_ch, "Rail", (Wd(f, rail, 0f, 1.05f) + Wd(g, railNext, 0f, 1.05f)) * 0.5f, Wd(g, railNext, 0f, 1.05f) - Wd(f, rail, 0f, 1.05f), 0.09f, 5.2f, _bark, true);
            }

            GateFlags(FrameAt(s0), 0f, 7.2f, _tarpRed);
            GateFlags(FrameAt(s0 + len), 0f, 7.2f, _tarpRed);
        }

        // ---------------------------------------------------------------- 8. rickety plank section

        private static void PlankDeck(float s0, float len)
        {
            Warn("BAD PLANKS", s0);
            var rng = new System.Random((int)s0);
            const float w = 7.4f, deckH = 0.28f;
            Frame f0 = FrameAt(s0);
            Vector3 r = Dir3(f0.R);
            // smooth deck colliders: ramp in (3 m), 4 sections following the ground, ramp out
            float rampLen = 3.2f;
            SlabCollider("DeckInCol", Wd(f0, 0f, -rampLen, 0f), Wd(f0, 0f, 0f, deckH), w, 0.3f, r);
            VisualSlab("DeckIn", Wd(f0, 0f, -rampLen, 0f), Wd(f0, 0f, 0f, deckH), w, 0.12f, r, _wood);
            const int segs = 5;
            for (int k = 0; k < segs; k++)
            {
                Frame fa = FrameAt(s0 + len * k / segs), fb = FrameAt(s0 + len * (k + 1) / segs);
                Vector3 a = Wd(fa, 0f, 0f, deckH), b = Wd(fb, 0f, 0f, deckH);
                SlabCollider("DeckCol" + k, a, b, w, 0.3f, Dir3(fa.R));
                VisualSlab("DeckUnder" + k, a - Vector3.up * 0.05f, b - Vector3.up * 0.05f, w - 0.3f, 0.28f, Dir3(fa.R), _dark);
            }

            Frame f1 = FrameAt(s0 + len);
            SlabCollider("DeckOutCol", Wd(f1, 0f, 0f, deckH), Wd(f1, 0f, rampLen, 0f), w, 0.3f, Dir3(f1.R));
            VisualSlab("DeckOut", Wd(f1, 0f, 0f, deckH), Wd(f1, 0f, rampLen, 0f), w, 0.12f, Dir3(f1.R), _wood);
            // boards: slightly crooked, a few missing or tilted (visual only; the deck collider is continuous)
            for (float d = 0f; d < len; d += 0.62f)
            {
                if (rng.Next(14) == 0) continue;
                Frame f = FrameAt(s0 + d);
                Vector3 pos = Wd(f, 0f, 0f, deckH + 0.03f + (float)rng.NextDouble() * 0.02f);
                Quaternion rot = Quaternion.LookRotation(Dir3(f.T), Vector3.up) * Quaternion.Euler((float)(rng.NextDouble() - 0.5) * 4f, (float)(rng.NextDouble() - 0.5) * 5f, (float)(rng.NextDouble() - 0.5) * 3f);
                Prim(PrimitiveType.Cube, _ch, "Board", pos - Vector3.up * 0.04f, new Vector3(w - 0.1f, 0.08f, 0.54f), rot, _wood, false);
            }

            // side rails on posts (capsule colliders)
            Vector3 prevL = default, prevR = default; bool have = false;
            for (float d = 0f; d <= len; d += 4f)
            {
                Frame f = FrameAt(s0 + d);
                Vector3 pl = Wd(f, -w * 0.5f - 0.1f, 0f, 0f), pr = Wd(f, w * 0.5f + 0.1f, 0f, 0f);
                RailPost(pl, deckH + 1.0f, 0.1f); RailPost(pr, deckH + 1.0f, 0.1f);
                Vector3 tl = pl + Vector3.up * (deckH + 0.85f), tr = pr + Vector3.up * (deckH + 0.85f);
                if (have)
                {
                    LogAlong(_ch, "PlankRailL", (prevL + tl) * 0.5f, tl - prevL, 0.08f, (tl - prevL).magnitude + 0.1f, _bark, true);
                    LogAlong(_ch, "PlankRailR", (prevR + tr) * 0.5f, tr - prevR, 0.08f, (tr - prevR).magnitude + 0.1f, _bark, true);
                }

                prevL = tl; prevR = tr; have = true;
            }

            GateFlags(f0, -rampLen, -w * 0.5f - 1f, _tarpYellowOrNone());
            GateFlags(f1, rampLen, w * 0.5f + 1f, _tarpYellowOrNone());
        }

        // ---------------------------------------------------------------- 9. steep climb with a switchback

        private static void Switchback(float s0)
        {
            Warn("STEEP CLIMB", s0, 56f);
            var rng = new System.Random((int)s0);
            for (int i = 0; i < 3; i++)
            {
                Frame f = FrameAt(s0 + 8f + i * 22f);
                float side = i % 2 == 0 ? 1f : -1f;
                float outer = side * 10.8f, inner = side * BarrierInner;
                // two stacked logs and a top log: a head-high barrier wall, passable only through the 9 m opening
                LogAcross(f, 0f, inner, outer, 0.38f, 0f, "BarrierA" + i);
                LogAcross(f, 0.5f, inner, outer, 0.38f, 0.02f, "BarrierB" + i);
                LogAlong(_ch, "BarrierTop" + i, Wd(f, (inner + outer) * 0.5f, 0.25f, 1.05f), Dir3(f.R), 0.32f, Mathf.Abs(outer - inner), _bark, true);
                Boulder(_ch, "BarrierRock" + i, P(f, inner + side * 0.9f, 0.2f), rng.Next(360), 2.6f, i + 1);
                Boulder(_ch, "BarrierRockOuter" + i, P(f, outer + side * 1.5f, 0.2f), rng.Next(360), 3.4f, i + 4);
                GateFlags(f, 0f, inner + side * 0.3f, i % 2 == 0 ? _tarpRed : _tarpOrange);
            }

            Frame e = FrameAt(s0 + 8f + 3 * 22f);
            Boxify(Sign(_ch, "KEEP LEFT RIGHT", P(FrameAt(s0 + 2f), 7.6f, 0f, 2.6f), YawOf(-e.T), 5.8f, 0.9f, Ink, _dark, true, Yellow).transform);
        }

        // ---------------------------------------------------------------- 10. flooded ford

        private static void Ford(float s0, float len)
        {
            Warn("FORD", s0);
            Frame f = FrameAt(s0);
            // shallow water sheet: no collider, so the car simply wades through; edge rocks and posts frame it
            Decal("FordWater", f, -12.5f, 12.5f, -4f, len + 4f, _waterMat, 0.17f);
            var rng = new System.Random((int)s0);
            for (float d = 0f; d <= len; d += 5.5f)
            {
                Frame g = FrameAt(s0 + d);
                Boulder(_ch, "BankRock", P(g, 10.6f + (float)rng.NextDouble(), 0f), rng.Next(360), 2.6f + (float)rng.NextDouble(), (int)d);
                Boulder(_ch, "BankRock", P(g, -10.6f - (float)rng.NextDouble(), 0f), rng.Next(360), 2.6f + (float)rng.NextDouble(), (int)d + 1);
            }

            // stepping stones inside the water (outside the 7 m driving lane near the banks)
            for (int k = 0; k < 6; k++)
            {
                Frame g = FrameAt(s0 + 3f + k * (len - 6f) / 5f);
                float lat = (k % 2 == 0 ? 1f : -1f) * (6.6f + (float)rng.NextDouble() * 2f);
                Boulder(_ch, "WaterRock" + k, P(g, lat, 0f), rng.Next(360), 1.4f, k + 2);
            }

            foreach (float sx in new[] { -1f, 1f })
            {
                RailPost(Wd(f, sx * 6.2f, -4f, 0f), 2.2f, 0.12f);
                RailPost(Wd(FrameAt(s0 + len), sx * 6.2f, 4f, 0f), 2.2f, 0.12f);
                GateFlags(f, -4f, sx * 7.2f, sx < 0 ? _tarpBlue : _tarpOrange);
                GateFlags(FrameAt(s0 + len), 4f, sx * 7.2f, sx < 0 ? _tarpBlue : _tarpOrange);
            }
        }

        // ---------------------------------------------------------------- 11. final slalom

        private static void Slalom(float s0, int n, float spacing)
        {
            Warn("FALLEN LOGS", s0);
            var rng = new System.Random((int)s0);
            // Gates alternate sides: a fallen trunk (static, with a root stump, rocks and a mud berm) fills the outer 7 m of the road, the inner 7.8 m stays open
            // (bus 3.3 m + trailer 3.1 m). Loose barrels sit at the inner end of each gate to plough through or roll ahead.
            for (int i = 0; i < n; i++)
            {
                Frame f = FrameAt(s0 + 10f + i * spacing);
                float side = i % 2 == 0 ? 1f : -1f;
                float outer = side * 10.5f, inner = side * SlalomInner;
                float r = 0.36f + (i % 2) * 0.05f;
                LogAcross(f, 0f, inner, outer, r, 0f, "SlalomLog" + i);
                Boulder(_ch, "SlalomEndRock" + i, P(f, inner + side * 0.8f, 0f), rng.Next(360), 1.9f, i);
                Boulder(_ch, "SlalomOuterRock" + i, P(f, outer + side * 1.6f, 0.5f), rng.Next(360), 2.8f, i + 3);
                Prop(_ch, "SM_Gen_Env_Stump_0" + (1 + i % 2), P(f, outer + side * 0.4f, -1.0f), rng.Next(360), 1.7f);
                for (int k = 0; k < 2; k++)
                    AddLooseBarrel(f, ((k % 2) - 0.5f) * 0.4f, inner - side * (1.2f + k * SlalomPitch), "SlalomBarrel" + i + "_" + k);
            }
        }

        /// <summary>Upright capsule from renderer bounds (barrels, kegs).</summary>
        private static void CapsuleFromBounds(Transform t)
        {
            Bounds b = VendorProps.RendererBounds(t.gameObject);
            var c = t.gameObject.AddComponent<CapsuleCollider>();
            float s = Mathf.Max(0.0001f, t.lossyScale.x);
            c.direction = 1;
            c.center = t.InverseTransformPoint(b.center);
            c.radius = Mathf.Min(b.extents.x, b.extents.z) * 0.95f / s;
            c.height = b.size.y / s;
        }
    }
}
