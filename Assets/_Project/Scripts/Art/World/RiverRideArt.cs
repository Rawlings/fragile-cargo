using FragileCargo.Core.Events;
using FragileCargo.Core.Level;
using UnityEngine;
using UnityEngine.Rendering;

namespace FragileCargo.Game.Art
{
    /// <summary>
    /// The river ride's set dressing and bank hazards, built at runtime on every machine (static colliders are deterministic, so host and clients agree):
    /// rocks and half-sunk snags the raft can bump, an overhanging branch near the north bank, whitewater over the rapid, the whirlpool, and the landing pier
    /// (a solid timber dock whose face the raft nose docks against). Colliders are always built (a headless server draws nothing); art only with a GPU.
    /// Every position is a function of <see cref="RiverRide"/>/river maths, so the terrain is never sampled here.
    /// </summary>
    public sealed class RiverRideArt : MonoBehaviour
    {
        private const float WaterY = -0.45f;

        /// <summary>x along the ride, lateral offset from the centre line (+ = north), radius (m).</summary>
        public static readonly Vector3[] Rocks =
        {
            // D-raft-2: the raft rides broadside (22 m across the current, +-11 m about the centre line), so the rocks sit on its south end and scrape it; the raft is the one river crossing (D-raft-3).
            new Vector3(24f, -18f, 2.0f), new Vector3(33f, -18.5f, 2.4f), new Vector3(52f, -19f, 2.2f),
            new Vector3(66f, -18f, 1.8f), new Vector3(74f, -19f, 2.2f), new Vector3(83f, -18.5f, 2.0f),
            new Vector3(90f, -19f, 1.7f), new Vector3(100f, -18.5f, 2.6f), // none past x=110: the raft turns south into the dock there and pinned itself on one
        };

        /// <summary>x, lateral offset, tilt toward upstream (degrees from vertical): half-sunk trees the current has snagged.</summary>
        private static readonly Vector3[] Snags =
        {
            new Vector3(42f, -17f, 62f), new Vector3(58f, -17.5f, 68f), new Vector3(78f, -17f, 74f), new Vector3(122f, -14f, 66f),
        };

        private void OnDestroy()
        {
            RiverEvents.JamsStruck.Unsubscribe(OnJams);
            ArtShapes.DestroyGeneratedMeshes(transform);
        }

        private void Awake()
        {
            bool draw = SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null;
            var bank = draw ? new ProcMesh.Bank(transform, "RiverRideArt") : null;
            ProcMesh stone = draw ? bank.Of(new Color(0.34f, 0.32f, 0.29f), 0.25f) : null;
            ProcMesh bark = draw ? bank.Of(new Color(0.30f, 0.22f, 0.15f), 0.1f) : null;
            ProcMesh leaf = draw ? bank.Of(new Color(0.17f, 0.34f, 0.12f), 0.15f) : null;
            ProcMesh leafLight = draw ? bank.Of(new Color(0.27f, 0.46f, 0.14f), 0.15f) : null;
            ProcMesh timber = draw ? bank.Of(ArtMaterials.Textured(ArtTextures.Planks(false), new Color(1.5f, 1.3f, 1.1f), 0.15f)) : null;
            ProcMesh pile = draw ? bank.Of(ArtMaterials.Textured(ArtTextures.Planks(true), new Color(1.1f, 0.95f, 0.8f), 0.1f)) : null;

            for (int i = 0; i < Rocks.Length; i++)
            {
                Vector3 p = OnRiver(Rocks[i].x, Rocks[i].y);
                float r = Rocks[i].z;
                Vector3 c = new Vector3(p.x, WaterY + r * 0.3f, p.z);
                Collider("Rock" + i, c).gameObject.AddComponent<SphereCollider>().radius = r * 0.9f;
                // art: mossy Blender boulders placed by the scene builder (AmazonRiverRide)
            }

            for (int i = 0; i < Snags.Length; i++)
            {
                Vector3 root = OnRiver(Snags[i].x, Snags[i].y);
                root.y = WaterY - 1.4f;
                float tilt = Snags[i].z * Mathf.Deg2Rad;
                // leans upstream (west) with the crown out of the water: the current has pinned it by the roots
                Vector3 dir = new Vector3(-Mathf.Sin(tilt), Mathf.Cos(tilt), 0f).normalized;
                float length = 5.2f;
                Vector3 tip = root + dir * length;
                Transform t = Collider("Snag" + i, (root + tip) * 0.5f);
                t.rotation = Quaternion.FromToRotation(Vector3.up, dir);
                var cap = t.gameObject.AddComponent<CapsuleCollider>();
                cap.radius = 0.42f; cap.height = length;
                if (draw)
                {
                    bark.Tube(0.38f, 7, root, Vector3.Lerp(root, tip, 0.5f), tip);
                    Vector3 mid = Vector3.Lerp(root, tip, 0.75f);
                    bark.Tube(0.14f, 5, mid, mid + new Vector3(-0.9f, 0.5f, 0.6f));
                    bark.Tube(0.12f, 5, mid, mid + new Vector3(-0.7f, 0.35f, -0.7f));
                    stone.Blob(root + dir * 0.4f + Vector3.up * 0.9f, new Vector3(1.0f, 0.55f, 0.9f), Quaternion.identity, 8, 6, 0.3f, i + 20); // root ball
                }
            }

            // the low branch: a stout limb reaching out over the water from the south bank, at crate height
            {
                float x = 36f;
                Vector3 a = OnRiver(x, -24f), b = OnRiver(x + 2f, -16f);
                a.y = 3.4f; b.y = 3.2f;
                Transform t = Collider("LowBranch", (a + b) * 0.5f);
                t.rotation = Quaternion.FromToRotation(Vector3.up, (b - a).normalized);
                var cap = t.gameObject.AddComponent<CapsuleCollider>();
                cap.radius = 0.3f; cap.height = (b - a).magnitude;
                if (draw)
                {
                    bark.Tube(0.3f, 7, a + (a - b).normalized * 3f + Vector3.up * 2.4f, a, (a + b) * 0.5f, b);
                    for (int k = 0; k < 7; k++)
                    {
                        Vector3 q = Vector3.Lerp(a, b, k / 6f);
                        // a spray of separate hanging leaves: one smooth ellipsoid per clump read as a flat green slab on the water
                        for (int n = 0; n < 70; n++)
                        {
                            var off = new Vector3(ArtShapes.Hash01(n, k, 41) - 0.5f, ArtShapes.Hash01(n, k, 43) - 0.5f, ArtShapes.Hash01(n, k, 47) - 0.5f);
                            Vector3 at = q + Vector3.Scale(off, new Vector3(2.2f, 1.3f, 2.0f)) + Vector3.down * 0.45f;
                            Quaternion turn = Quaternion.Euler(20f + 45f * ArtShapes.Hash01(n, k, 53), 360f * ArtShapes.Hash01(n, k, 59), 0f);
                            Vector3 along = turn * Vector3.forward * 0.3f, side = turn * Vector3.right * 0.11f, up = turn * Vector3.up;
                            ProcMesh m = n % 3 == 0 ? leafLight : leaf;
                            m.Quad(at - along, at - side, at + along, at + side, up, Vector2.zero, Vector2.up, Vector2.one, Vector2.right);
                            m.Quad(at - along, at + side, at + along, at - side, -up, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
                        }
                    }
                }
            }

            if (draw)
            {
                // pier: deck over the solid collider, with timber piles and bollards
                float nose = RiverRide.PierNoseZ, back = RiverRide.EdgeZ - 12f, cx = RiverRide.LandX;
                ProcMesh sub = bank.Of(new Color(0.09f, 0.065f, 0.045f), 0.05f);
                sub.Box(new Vector3(cx, -0.04f, (nose + back) * 0.5f), new Vector3(RiverRide.PierHalfWidth * 2f - 0.4f, 0.12f, nose - back));
                Deck(bank, cx - RiverRide.PierHalfWidth + 0.2f, cx + RiverRide.PierHalfWidth - 0.2f, back, nose, 0.026f, 1);
                for (int k = -6; k <= 6; k++)
                {
                    Vector3 p = new Vector3(cx + k * 2.4f, -1.1f, nose + 0.15f);
                    pile.Tube(0.3f, 8, p, p + Vector3.up * (Mathf.Abs(p.x - RiverRide.DockX) <= 7f ? 1.08f : 1.7f)); // flush with the deck where the bus drives off
                }

                foreach (float sx in new[] { -15.3f, -0.8f, 0.8f, 15.3f })
                {
                    Vector3 p = new Vector3(cx + sx, 0f, nose - 1.2f);
                    ProcMesh iron = bank.Of(new Color(0.1f, 0.1f, 0.11f), 0.4f, 0.7f);
                    iron.Tube(0.22f, 8, p, p + Vector3.up * 0.7f);
                }

                // the whirlpool: a dark dimple with three foam spiral arms (turned by Update)
                Vector3 w = RiverRide.WhirlCentre;
                var spin = new GameObject("Whirlpool").transform;
                spin.SetParent(transform, false);
                spin.position = new Vector3(w.x, WaterY + 0.05f, w.z);
                var wbank = new ProcMesh.Bank(spin, "Whirl");
                ProcMesh dark = wbank.Of(new Color(0.05f, 0.1f, 0.09f), 0.6f, 0f, false);
                ProcMesh arms = wbank.Of(new Color(0.62f, 0.64f, 0.58f), 0.05f, 0f, false);
                dark.Blob(Vector3.zero, new Vector3(RiverRide.WhirlRadius * 0.55f, 0.02f, RiverRide.WhirlRadius * 0.55f), Quaternion.identity, 24, 2);
                for (int arm = 0; arm < 3; arm++)
                {
                    for (int k = 0; k < 110; k++)
                    {
                        float u = k / 109f;
                        float ang = arm * 2.094f + u * 4.2f, rad = Mathf.Lerp(RiverRide.WhirlRadius * 0.95f, 1.2f, u) + (ArtShapes.Hash01(k, arm, 61) - 0.5f) * 0.9f;
                        Fleck(arms, new Vector3(Mathf.Cos(ang) * rad, 0.02f, Mathf.Sin(ang) * rad), ang + Mathf.PI * 0.5f, 0.1f + 0.28f * ArtShapes.Hash01(k, arm, 63) * (1f - u * 0.5f));
                    }
                }

                wbank.Flush();
                spin.gameObject.AddComponent<SpinY>().DegreesPerSecond = -55f;
                bank.Flush();
            }

            if (draw) BuildJams();

            // D-raft-2: the bank dock, a solid timber jetty running from the quay out over the shelving bed (top at the empty raft's deck height, a ramp up from the quay);
            // the raft moors against its face and the bus drives straight on
            {
                const float top = 0.12f, rampLen = 4.2f;
                float zb = AmazonLayout.HarborDockZ + 0.2f, zf = AmazonLayout.HarborDockZ - RiverRide.JettyLength, x0 = RiverRide.RaftMoorX;
                Transform t = Collider("RaftJetty", new Vector3(x0, top - 0.8f, (zb + zf) * 0.5f));
                t.gameObject.AddComponent<BoxCollider>().size = new Vector3(13f, 1.6f, zb - zf);
                Transform r = Collider("RaftRamp", new Vector3(x0, top * 0.5f - 0.15f, zb + rampLen * 0.5f));
                float ang = Mathf.Atan2(top, rampLen) * Mathf.Rad2Deg;
                r.rotation = Quaternion.Euler(ang, 0f, 0f);
                r.gameObject.AddComponent<BoxCollider>().size = new Vector3(13f, 0.3f, rampLen / Mathf.Cos(ang * Mathf.Deg2Rad));
                if (draw)
                {
                    var jb = new ProcMesh.Bank(transform, "RaftJettyArt");
                    ProcMesh jt = jb.Of(ArtMaterials.Textured(ArtTextures.Planks(false), new Color(1.6f, 1.45f, 1.25f), 0.15f));
                    ProcMesh jbeam = jb.Of(new Color(0.24f, 0.17f, 0.11f), 0.1f);
                    ProcMesh jp = jb.Of(ArtMaterials.Textured(ArtTextures.Planks(true), new Color(1.1f, 0.95f, 0.8f), 0.1f));
                    jbeam.Box(new Vector3(x0, top - 0.05f, (zb + zf) * 0.5f), new Vector3(12.8f, 0.1f, zb - zf));
                    Deck(jb, x0 - 6.4f, x0 + 6.4f, zf, zb, top + 0.004f, 7);
                    jbeam.Box(new Vector3(x0, top * 0.5f - 0.1f, zb + rampLen * 0.5f), new Vector3(12.8f, 0.1f, rampLen / Mathf.Cos(ang * Mathf.Deg2Rad)), Quaternion.Euler(ang, 0f, 0f));
                    Deck(jb, x0 - 6.4f, x0 + 6.4f, zb, zb + rampLen, top - 0.004f, 3, 0.004f);
                    jbeam.Box(new Vector3(x0, top - 0.12f, zb + 0.02f), new Vector3(12.9f, 0.2f, 0.18f));
                    foreach (float sx in new[] { -6.4f, 6.4f }) jbeam.Box(new Vector3(x0 + sx, top - 0.1f, (zb + zf) * 0.5f), new Vector3(0.2f, 0.22f, zb - zf));
                    for (float bz = zf + 0.6f; bz < zb; bz += 2f) jbeam.Box(new Vector3(x0, top - 0.005f, bz), new Vector3(12.8f, 0.04f, 0.2f));
                    jt.Box(new Vector3(x0, -0.6f, zf + 0.05f), new Vector3(12.8f, 1.7f, 0.12f));
                    for (int k = -3; k <= 3; k++)
                    {
                        Vector3 pp = new Vector3(x0 + k * 2f, -1.4f, zf - 0.1f);
                        jp.Tube(0.28f, 8, pp, pp + Vector3.up * 2.0f);
                    }

                    // gravel / mud blend where the ramp meets the orange approach dirt: lying patches, dense at the ramp foot and thinning outwards (no hard edge)
                    {
                        ProcMesh mud = jb.Of(new Color(0.16f, 0.1f, 0.07f), 0.05f), gravel = jb.Of(new Color(0.24f, 0.17f, 0.13f), 0.1f), dust = jb.Of(new Color(0.3f, 0.16f, 0.1f), 0.05f);
                        float zStart = zb + rampLen - 0.2f;
                        for (int i = 0; i < 520; i++)
                        {
                            float fz = ArtShapes.Hash01(i, 1, 71), fx = ArtShapes.Hash01(i, 2, 71);
                            float dz = fz * fz * 11f;                                          // squared: most patches near the ramp foot
                            if (ArtShapes.Hash01(i, 3, 71) > 1f - dz / 11f * 0.85f) continue;   // thin out with distance
                            float px = x0 + (fx - 0.5f) * (13.4f + dz * 1.2f), pz = zStart + dz;
                            float sx = 0.18f + ArtShapes.Hash01(i, 4, 71) * 0.4f, sz = 0.16f + ArtShapes.Hash01(i, 5, 71) * 0.3f;
                            float yaw = ArtShapes.Hash01(i, 6, 71) * 180f;
                            ProcMesh pm = ArtShapes.Hash01(i, 7, 71) < 0.45f ? mud : ArtShapes.Hash01(i, 7, 71) < 0.75f ? gravel : dust;
                            pm.Blob(new Vector3(px, 0.004f + (i % 4) * 0.002f, pz), new Vector3(sx * 0.32f, 0.016f, sz * 0.3f), Quaternion.Euler(0f, yaw, 0f), 7, 4, 0.35f, i);
                        }
                    }

                    jb.Flush();
                }
            }

            // the pier is solid: its top is the dock level (y = 0) and its face stops the raft nose
            {
                float nose = RiverRide.PierNoseZ, back = RiverRide.EdgeZ - 12f;
                Transform t = Collider("Pier", new Vector3(RiverRide.LandX, -2f, (nose + back) * 0.5f));
                t.gameObject.AddComponent<BoxCollider>().size = new Vector3(RiverRide.PierHalfWidth * 2f, 4f, nose - back);
            }
        }

        /// <summary>A flat streak of foam lying on the water, long side along <paramref name="heading"/> (radians).</summary>
        private static void Fleck(ProcMesh m, Vector3 at, float heading, float size)
        {
            Vector3 along = new Vector3(Mathf.Cos(heading), 0f, Mathf.Sin(heading)) * (size * 2.2f), side = new Vector3(-along.z, 0f, along.x) * 0.22f;
            m.Quad(at - along, at - side, at + along, at + side, Vector3.up, Vector2.zero, Vector2.up, Vector2.one, Vector2.right);
            m.Quad(at - along, at + side, at + along, at - side, Vector3.up, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
        }

        private GameObject[] _jams;

        [SerializeField, Tooltip("Blender driftwood jam templates (Own_Prop_RiverJam_0x, origin = waterline), baked inactive by AmazonRiverRide. Empty = the code-built fallback jam.")]
        private GameObject[] _jamModels;

        /// <summary>Scene builder hook: the Blender jam templates cloned per hazard in <see cref="BuildJams"/>.</summary>
        public void SetJamModels(GameObject[] models) => _jamModels = models;

        /// <summary>D-raft-7: driftwood jams the oars must clear. No colliders: the raft smashes through (the host charges the crate) and the jam goes.</summary>
        private void BuildJams()
        {
            _jams = new GameObject[RaftHazards.Count];
            for (int i = 0; i < _jams.Length; i++)
            {
                var go = new GameObject("Jam" + i);
                go.transform.SetParent(transform, false);
                Vector3 p = RaftHazards.Position(i);
                go.transform.position = new Vector3(p.x, WaterY, p.z);
                float r = RaftHazards.Radius(i);
                if (_jamModels != null && _jamModels.Length > 0 && _jamModels[i % _jamModels.Length] != null)
                {
                    // the Blender prop (logs, branches, root ball, foam skirt); no collider, the jam is a hazard through RaftHazards.Hits
                    GameObject model = Instantiate(_jamModels[i % _jamModels.Length], go.transform, false);
                    model.name = "JamModel";
                    model.transform.localPosition = Vector3.zero;
                    model.transform.localRotation = Quaternion.Euler(0f, (ArtShapes.Hash01(i, 5, 97) - 0.5f) * 40f, 0f);
                    model.SetActive(true);
                    _jams[i] = go;
                    continue;
                }

                var b = new ProcMesh.Bank(go.transform, "Jam");
                ProcMesh bark = b.Of(new Color(0.36f, 0.24f, 0.14f), 0.1f), cut = b.Of(new Color(0.72f, 0.55f, 0.32f), 0.1f);
                ProcMesh foam = b.Of(new Color(0.9f, 0.95f, 0.93f), 0.05f, 0f, false), weed = b.Of(new Color(0.28f, 0.44f, 0.12f), 0.15f);
                for (int k = 0; k < 6; k++)
                {
                    float a = k * 1.13f + i;
                    Vector3 d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    Vector3 from = -d * r * 0.95f + Vector3.up * (-0.1f + 0.09f * k), to = d * r * 0.75f + Vector3.up * (0.25f + 0.17f * k);
                    bark.Tube(0.2f, 7, from, to);
                    cut.Blob(to, Vector3.one * 0.2f, Quaternion.identity, 8, 5, 0.1f, k);
                }

                bark.Tube(0.12f, 6, new Vector3(-0.3f, 0.2f, 0f), new Vector3(0.3f, 0.5f, 0.15f), new Vector3(0.85f, 0.62f, 0.25f)); // a snapped limb lying along the pile: low and sideways, so it never reads as a figure standing on the water
                for (int n = 0; n < 26; n++) // a ragged tuft of drooping leaves, not a ball
                {
                    float a = n * 2.4f, droop = ArtShapes.Hash01(n, i, 91);
                    Vector3 root = new Vector3(0.85f, 0.62f, 0.25f), tip = root + new Vector3(Mathf.Cos(a) * 0.5f, 0.05f - droop * 0.4f, Mathf.Sin(a) * 0.5f);
                    Vector3 side = Vector3.Cross(tip - root, Vector3.up).normalized * 0.1f, mid = Vector3.Lerp(root, tip, 0.55f);
                    weed.Quad(root, mid - side, tip, mid + side, Vector3.up, Vector2.zero, Vector2.up, Vector2.one, Vector2.right);
                    weed.Quad(root, mid + side, tip, mid - side, Vector3.down, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
                }
                for (int k = 0; k < 90; k++)
                {
                    float a = k / 90f * Mathf.PI * 2f, wr = r * (0.95f + 0.4f * ArtShapes.Hash01(k, i, 83));
                    if (ArtShapes.Hash01(k, i, 85) < 0.25f) continue;
                    Fleck(foam, new Vector3(Mathf.Cos(a) * wr, 0.03f, Mathf.Sin(a) * wr), a + Mathf.PI * 0.5f, 0.07f + 0.16f * ArtShapes.Hash01(k, i, 87));
                }
                b.Flush();
                _jams[i] = go;
            }

            RiverEvents.JamsStruck.Subscribe(OnJams);
        }

        private void OnJams(int struck)
        {
            for (int i = 0; _jams != null && i < _jams.Length; i++)
                if (_jams[i] != null) _jams[i].SetActive((struck & (1 << i)) == 0);
        }

        /// <summary>
        /// A weathered plank deck: boards 0.22 m wide running along z in staggered lengths (2-3.4 m), hairline gaps, per-board height/tone/grain variation, a few missing or
        /// split boards. Four tones of the plank texture (bleached, warm, dark, silver). One quad per board, so ~900 quads for the whole pier.
        /// </summary>
        private static void Deck(ProcMesh.Bank bank, float x0, float x1, float z0, float z1, float top, int seed, float topFar = float.NaN)
        {
            Texture2D tex = ArtTextures.Planks(false);
            ProcMesh[] tone =
            {
                bank.Of(ArtMaterials.Textured(tex, new Color(1.28f, 1.2f, 1.08f), 0.08f)),   // tones kept close together: the wide spread read as pixel noise at distance
                bank.Of(ArtMaterials.Textured(tex, new Color(1.36f, 1.22f, 1.04f), 0.1f)),
                bank.Of(ArtMaterials.Textured(tex, new Color(1.16f, 1.04f, 0.9f), 0.1f)),
                bank.Of(ArtMaterials.Textured(tex, new Color(1.24f, 1.2f, 1.12f), 0.06f)),
            };
            const float w = 0.22f, gap = 0.018f;
            int cols = Mathf.FloorToInt((x1 - x0) / w);
            for (int c = 0; c < cols; c++)
            {
                float xa = x0 + c * w + gap * 0.5f, xb = x0 + (c + 1) * w - gap * 0.5f;
                float z = z0 + ArtShapes.Hash01(c, 1, seed) * 2.2f - 2.2f;   // staggered start
                int r = 0;
                while (z < z1)
                {
                    float len = 2f + 1.4f * ArtShapes.Hash01(c, r, seed + 5);
                    float za = Mathf.Max(z, z0) + 0.012f, zb2 = Mathf.Min(z + len, z1) - 0.012f;
                    z += len; r++;
                    if (zb2 - za < 0.15f) continue;
                    float h = ArtShapes.Hash01(c, r, seed + 9);
                    if (h > 0.995f) continue;   // missing board: the dark substrate shows
                    float y = Mathf.Lerp(top, float.IsNaN(topFar) ? top : topFar, Mathf.InverseLerp(z0, z1, (za + zb2) * 0.5f)) + (ArtShapes.Hash01(c, r, seed + 13) - 0.5f) * 0.006f;
                    float skew = (ArtShapes.Hash01(c, r, seed + 17) - 0.5f) * 0.006f;   // lifted end: boards are not dead flat
                    ProcMesh m = tone[Mathf.FloorToInt(ArtShapes.Hash01(c, r, seed + 21) * 3.999f)];
                    float u0 = Mathf.Floor(ArtShapes.Hash01(c, r, seed + 25) * 5f) * 0.2f, v0 = ArtShapes.Hash01(c, r, seed + 29) * 3f;
                    m.Quad(new Vector3(xa, y, za), new Vector3(xa, y + skew, zb2), new Vector3(xb, y + skew, zb2), new Vector3(xb, y, za), Vector3.up,
                        new Vector2(u0, v0), new Vector2(u0, v0 + (zb2 - za)), new Vector2(u0 + 0.2f, v0 + (zb2 - za)), new Vector2(u0 + 0.2f, v0));
                }
            }
        }

        /// <summary>World position on the river at x, lateral metres north of the centre line (y = 0).</summary>
        private static Vector3 OnRiver(float x, float lateral) => new Vector3(x, 0f, AmazonHeight.RiverCenterAt(x) + lateral);

        private Transform Collider(string name, Vector3 position)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.position = position;
            go.isStatic = true;
            return go.transform;
        }

        /// <summary>Turns a transform about the vertical axis (visual only).</summary>
        public sealed class SpinY : MonoBehaviour
        {
            public float DegreesPerSecond = 30f;
            private void Update() => transform.Rotate(0f, DegreesPerSecond * Time.deltaTime, 0f, Space.World);
        }
    }
}
