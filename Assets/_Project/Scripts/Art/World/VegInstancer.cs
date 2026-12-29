using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace FragileCargo.Game
{
    /// <summary>
    /// Draws the jungle: tens of thousands of static plant instances as GPU-instanced draws (Graphics.RenderMeshInstanced), culled per camera by
    /// spatial chunk (frustum + per-prototype distance), and gives trees and big rocks near the track cheap static colliders (one trunk capsule /
    /// boulder sphere each, grouped per 64 m cell). No GameObject per plant, nothing allocated per frame.
    /// The scene builder (Editor/Amazon/AmazonVegetation) fills the serialized, byte-packed data; matrices are rebuilt once on enable.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public sealed class VegInstancer : MonoBehaviour
    {
        [global::UnityEngine.RuntimeInitializeOnLoadMethod(global::UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            DistanceScale = 1f;
            Density = 1f;
            LastInstances = default;
            LastTriangles = default;
            LastDraws = default;
            FarDensity = 0.15f;
            FarStart = 0.3f;
            HeavyMeshTriangles = 1500f;
            MinHeavyDistanceFactor = 0.35f;
            MirrorDistanceScale = 0.12f;
            UseLod = true;
            ShadowCap = 40f;
            NearDensity = 0.6f;
            HeavyNearScale = 0.7f;
            GroundCoverNearScale = 1.2f;
            DistanceBias = 0.8f;
        }

        /// <summary>Graphics settings: multiplier on every draw distance, and the fraction of each batch drawn.</summary>
        public static float DistanceScale = 1f, Density = 1f;

        public const int InstanceBytes = 20; // x y z (float) + yaw (float) + scale (float)
        public const int ColliderBytes = 20; // x y z (base of the object) radius height (0 = sphere centred height=radius above y)
        private static float NearScaleFor(string name)
        {
            if (string.IsNullOrEmpty(name)) return 1f;
            if (name.StartsWith("PHAnthurium", StringComparison.Ordinal) || name.StartsWith("PHFern", StringComparison.Ordinal)) return HeavyNearScale;
            if (name.StartsWith("Gc", StringComparison.Ordinal)) return GroundCoverNearScale;
            return 1f;
        }

        private const float ColliderCell = 64f;

        [Serializable]
        public sealed class Proto
        {
            public string Name;
            public Mesh Mesh;
            public Material[] Materials;      // one per submesh
            public Matrix4x4 Local = Matrix4x4.identity; // mesh-to-species-root (carries the fit scale and ground offset)
            public float MaxDistance = 200f;  // beyond this from the camera the batch is skipped
            public float ShadowDistance = 60f; // casts shadows only when the chunk is closer than this
            public float MinDistance;          // far-LOD protos: skipped while the chunk is closer than this (pairs with the near LOD's MaxDistance)
            public bool FixedRange;            // ignore the heavy-mesh distance cap (LOD pairs must hand over at an exact distance)
            [NonSerialized] public int TriCount = -1;
            [NonSerialized] public float NearScale = -1f; // per-species multiplier on NearDensity (heavy Poly Haven scans thinner, ground cover barely)
            public Mesh[] Lods;   // quadric-simplified chain (MeshSimplify, baked by the scene builder): Lods[i] is used beyond LodStart(i); heavy meshes only
            [NonSerialized] public int[] LodTris;
            [NonSerialized] public int FarTriCount; // triangles of the coarsest mesh this proto is drawn with (the heavy-distance cap is about THAT cost)
            [NonSerialized] public float Radius; // generous bounding radius (for the behind-camera instance cull)
        }

        [Serializable]
        public struct Instance
        {
            public Vector3 Position;
            public float Yaw;
            public float Scale;
        }

        [Serializable]
        public sealed class Batch
        {
            public int Proto;
            public byte[] Packed;
            [NonSerialized] public Matrix4x4[] Matrices;

            public static byte[] Pack(List<Instance> list)
            {
                var data = new byte[list.Count * InstanceBytes];
                for (int i = 0; i < list.Count; i++)
                {
                    int o = i * InstanceBytes;
                    Buffer.BlockCopy(BitConverter.GetBytes(list[i].Position.x), 0, data, o, 4);
                    Buffer.BlockCopy(BitConverter.GetBytes(list[i].Position.y), 0, data, o + 4, 4);
                    Buffer.BlockCopy(BitConverter.GetBytes(list[i].Position.z), 0, data, o + 8, 4);
                    Buffer.BlockCopy(BitConverter.GetBytes(list[i].Yaw), 0, data, o + 12, 4);
                    Buffer.BlockCopy(BitConverter.GetBytes(list[i].Scale), 0, data, o + 16, 4);
                }

                return data;
            }
        }

        [Serializable]
        public sealed class Chunk
        {
            public Vector3 Center;
            public Vector3 Extents;
            public Batch[] Batches;
        }

        /// <summary>Instances / triangles / draws submitted for the main camera in its last pass (diagnostics for the perf probe).</summary>
        public static long LastInstances, LastTriangles; public static int LastDraws;

        // Quality knobs (see GraphicsTuning). Defaults are the shipped "High" look.
        /// <summary>Scales how far every species is drawn (1 = as authored).</summary>
        /// <summary>Fraction of instances still drawn at the far end of a species' range.</summary>
        public static float FarDensity = 0.15f;
        /// <summary>Fraction of instances drawn close to the camera (perf pass: the near ring was far denser than it reads on screen). Heavy PH scans use <see cref="HeavyNearScale"/> on top.</summary>
        public static float NearDensity = 0.6f, HeavyNearScale = 0.7f, GroundCoverNearScale = 1.2f;
        /// <summary>Draw distance of every species relative to the authored range (perf pass).</summary>
        public static float DistanceBias = 0.8f;
        /// <summary>Fraction of the draw range (per species) where thinning begins.</summary>
        public static float FarStart = 0.3f;
        /// <summary>Meshes above this triangle count get their draw distance cut in proportion, down to MinHeavyDistanceFactor.</summary>
        public static float HeavyMeshTriangles = 1500f;
        public static float MinHeavyDistanceFactor = 0.35f;
        /// <summary>Draw distance of secondary views (water mirrors) relative to the main camera.</summary>
        public static float MirrorDistanceScale = 0.12f;
        /// <summary>Heavy meshes (>= 2500 tris) switch to a clustered copy with ~LodKeep of the triangles beyond LodDistance metres (also in shadow passes).</summary>
        public static bool UseLod = true;
        /// <summary>Vegetation never casts shadows beyond this many metres (sub-pixel shadows from far trees are the single biggest shadow-pass cost).</summary>
        public static float ShadowCap = 40f;
        public static readonly float[] LodKeep = { 0.45f, 0.18f, 0.06f };           // triangle fraction of each baked LOD (MeshSimplify)
        public static readonly float[] LodStartHeavy = { 6f, 16f, 40f };         // metres at which each LOD starts: heavy scans (>= 2500 tris)
        public static readonly float[] LodStartLight = { 22f, 60f, 140f };       // light = 700..2500 tris (trees, cards)

        public static readonly long[] ProtoTris = new long[128], ProtoInst = new long[128];

        public Proto[] Protos;
        public Chunk[] Chunks;
        /// <summary>Packed collider specs (see <see cref="PackColliders"/>): trunks (height &gt; 0, capsule) and boulders (height = 0, sphere).</summary>
        public byte[] ColliderData;

        private readonly Plane[] _planes = new Plane[6];
        /// <summary>One pending instanced draw: every visible instance of one (species, LOD, shadow) across ALL chunks, so draw calls do not scale with the chunk count.</summary>
        private sealed class Bucket
        {
            public Matrix4x4[] Data = new Matrix4x4[64]; // grows to 1023 (the instanced-draw limit) once, then is reused
            public int Count;
            public Bounds Bounds;
            public int Chunk = -1; // last chunk that widened Bounds
        }

        /// <summary>Half-width of the dithered cross-fade band around each LOD switch, as a fraction of the switch distance (0 = hard pop).</summary>
        public static float LodBand = 0.12f;
        /// <summary>Only the nearest bands cross-fade (the far switch is hidden by haze and costs the most instances); beyond this a hard switch.</summary>
        public const int MaxFadeBands = 2;
        /// <summary>Cross-fading bands centred beyond this distance draw the shadow of the incoming level only.</summary>
        public const float FadeShadowMax = 25f;
        private bool InView(float x, float y, float z, float r)
        {
            for (int i = 0; i < 6; i++) if (_planes[i].GetDistanceToPoint(new Vector3(x, y, z)) < -r) return false;
            return true;
        }
        // Slots 0..7: (LOD 0..3) x (no shadow / shadow). Slots 8..19: cross-fade draws, (band 0..2) x (fading-out LOD / fading-in LOD) x (no shadow / shadow).
        private const int Slots = 20;
        // Cross-fade material clones (one fading-out, one fading-in per proto material): the shader finds its band from the distance itself, so no per-draw property
        // blocks (those split every batch: setPass x3). The switch distances are baked per clone (re-baked if DistanceScale changes).
        private Material[][] _fadeMats;
        private float _fadeScale = -1f;
        private Material FadeMaterial(Proto proto, int mi, int role)
        {
            if (_fadeMats == null || _fadeMats.Length != Protos.Length) _fadeMats = new Material[Protos.Length][];
            int pi = System.Array.IndexOf(Protos, proto);
            bool rebake = !Mathf.Approximately(_fadeScale, DistanceScale);
            _fadeScale = DistanceScale;
            var arr = _fadeMats[pi] ?? (_fadeMats[pi] = new Material[proto.Materials.Length * 2]);
            int k = mi * 2 + (role > 0 ? 1 : 0);
            Material m = arr[k];
            if (m == null)
            {
                m = new Material(proto.Materials[mi]) { name = proto.Materials[mi].name + (role > 0 ? "_fadeIn" : "_fadeOut"), enableInstancing = true };
                rebake = true;
                arr[k] = m;
            }
            if (rebake || m.GetVector(LodStartsId).w != LodBand)
            {
                float[] st = proto.TriCount >= 2500 ? LodStartHeavy : LodStartLight;
                m.SetVector(LodStartsId, new Vector4(st[0] * DistanceScale, st[1] * DistanceScale, st[2] * DistanceScale, LodBand));
                m.SetVector(LodFadeId, new Vector4(0, 0, role, 0));
            }
            return m;
        }
        private Bucket[] _buckets;
        private float[] _order;
        private int[] _visible;

        private void Flush(ref RenderParams rp, int protoIdx, int slot, ref int draws, ref long tris, ref long insts, bool main)
        {
            Bucket bucket = _buckets[protoIdx * Slots + slot];
            Proto proto = Protos[protoIdx];
            int count = bucket.Count, lodIdx = slot >> 1;
            int fadeRole = 0;
            if (slot >= 8)
            {
                int f = slot - 8, band = f >> 2;
                fadeRole = (f & 2) != 0 ? 1 : -1;
                lodIdx = band + (fadeRole > 0 ? 1 : 0);
                slot = f & 1; // shadow bit only (lodIdx handled above)
            }
            bucket.Count = 0;
            bucket.Chunk = -1;
            Mesh drawMesh = lodIdx == 0 ? proto.Mesh : proto.Lods[lodIdx - 1];
            int triCount = lodIdx == 0 ? proto.TriCount : proto.LodTris[lodIdx - 1];
            rp.shadowCastingMode = (slot & 1) == 1 ? ShadowCastingMode.On : ShadowCastingMode.Off;
            rp.worldBounds = bucket.Bounds;
            insts += count; tris += (long)count * triCount;
            if (main && protoIdx < ProtoTris.Length) { ProtoTris[protoIdx] += (long)count * triCount; ProtoInst[protoIdx] += count; }
            for (int sub = 0; sub < drawMesh.subMeshCount; sub++)
            {
                int mi = Mathf.Min(sub, proto.Materials.Length - 1);
                rp.material = fadeRole == 0 ? proto.Materials[mi] : FadeMaterial(proto, mi, fadeRole);
                Graphics.RenderMeshInstanced(rp, drawMesh, sub, bucket.Data, count, 0);
                draws++;
            }
        }
        private static readonly int LodFadeId = Shader.PropertyToID("_LodFade"), LodStartsId = Shader.PropertyToID("_LodStarts");
        private bool _ready, _logged;
        private int _statLogs;
        private GameObject _colliderRoot;

        public static byte[] PackColliders(List<Vector3> basePos, List<Vector2> radiusHeight)
        {
            var data = new byte[basePos.Count * ColliderBytes];
            for (int i = 0; i < basePos.Count; i++)
            {
                int o = i * ColliderBytes;
                Buffer.BlockCopy(BitConverter.GetBytes(basePos[i].x), 0, data, o, 4);
                Buffer.BlockCopy(BitConverter.GetBytes(basePos[i].y), 0, data, o + 4, 4);
                Buffer.BlockCopy(BitConverter.GetBytes(basePos[i].z), 0, data, o + 8, 4);
                Buffer.BlockCopy(BitConverter.GetBytes(radiusHeight[i].x), 0, data, o + 12, 4);
                Buffer.BlockCopy(BitConverter.GetBytes(radiusHeight[i].y), 0, data, o + 16, 4);
            }

            return data;
        }

        private void OnEnable()
        {
            if (Application.isPlaying) BuildColliders(); // on every peer, including the dedicated server: the physics must agree

            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null || Protos == null || Chunks == null) return; // dedicated server: nothing to draw

            { string[] ca = Environment.GetCommandLineArgs(); int bi = Array.IndexOf(ca, "-veglodband"); if (bi >= 0 && bi + 1 < ca.Length && float.TryParse(ca[bi + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float lb)) LodBand = lb; }
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-veglodfade0") >= 0) LodBand = 0f; // A/B: hard LOD pops
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-veglod0") >= 0) { UseLod = false; ShadowCap = 1e6f; } // A/B for perf runs
            int total = 0;
            foreach (Proto pr in Protos)
            {
                pr.TriCount = 0;
                if (pr.Mesh != null) for (int m = 0; m < pr.Mesh.subMeshCount; m++) pr.TriCount += (int)(pr.Mesh.GetIndexCount(m) / 3);
                if (pr.Mesh != null) { Vector3 ls = pr.Local.lossyScale; pr.Radius = pr.Mesh.bounds.extents.magnitude * Mathf.Max(ls.x, Mathf.Max(ls.y, ls.z)) * 1.6f; }
                pr.LodTris = new int[pr.Lods != null ? pr.Lods.Length : 0];
                for (int l = 0; l < pr.LodTris.Length; l++)
                    for (int m = 0; m < pr.Lods[l].subMeshCount; m++) pr.LodTris[l] += (int)(pr.Lods[l].GetIndexCount(m) / 3);
                pr.FarTriCount = UseLod && pr.LodTris.Length > 0 ? pr.LodTris[pr.LodTris.Length - 1] : pr.TriCount;
            }

            foreach (Chunk chunk in Chunks)
            {
                foreach (Batch batch in chunk.Batches)
                {
                    Proto proto = Protos[batch.Proto];
                    int n = batch.Packed.Length / InstanceBytes;
                    batch.Matrices = new Matrix4x4[n];
                    total += n;
                    for (int i = 0; i < n; i++)
                    {
                        int o = i * InstanceBytes;
                        var pos = new Vector3(BitConverter.ToSingle(batch.Packed, o), BitConverter.ToSingle(batch.Packed, o + 4), BitConverter.ToSingle(batch.Packed, o + 8));
                        float yaw = BitConverter.ToSingle(batch.Packed, o + 12), scale = BitConverter.ToSingle(batch.Packed, o + 16);
                        batch.Matrices[i] = Matrix4x4.TRS(pos, Quaternion.Euler(0f, yaw, 0f), Vector3.one * scale) * proto.Local;
                    }

                    // Shuffle (seeded) so that drawing only the first k instances of a batch is a uniform thinning, not a bald stripe.
                    var rng = new System.Random(n * 31 + batch.Proto);
                    for (int i = n - 1; i > 0; i--)
                    {
                        int j = rng.Next(i + 1);
                        (batch.Matrices[i], batch.Matrices[j]) = (batch.Matrices[j], batch.Matrices[i]);
                    }
                }
            }

            _buckets = new Bucket[Protos.Length * Slots];
            _order = new float[Chunks.Length];
            _visible = new int[Chunks.Length];
            _ready = true;
            var tab = new System.Text.StringBuilder("[VEG] protos (name tris maxDist shadowDist instances):");
            var perProto = new int[Protos.Length];
            foreach (Chunk chunk in Chunks) foreach (Batch batch in chunk.Batches) perProto[batch.Proto] += batch.Matrices.Length;
            for (int i = 0; i < Protos.Length; i++) tab.Append($"\n  {Protos[i].Name} tris={Protos[i].TriCount} max={Protos[i].MaxDistance} shadow={Protos[i].ShadowDistance} lodTris={(Protos[i].LodTris != null && Protos[i].LodTris.Length > 0 ? Protos[i].LodTris[0] : 0)} n={perProto[i]}");
            Debug.Log(tab.ToString());
            Debug.Log($"[VEG] ready: {Chunks.Length} chunks, {Protos.Length} protos, {total} proto-instances");
            RenderPipelineManager.beginCameraRendering += OnBeginCamera;
        }

        public string TopProtos()
        {
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < Protos.Length; i++) if (ProtoTris[i] > 300000 || (ProtoInst[i] > 0 && Protos[i].Name.Contains("Hero"))) sb.Append($" {Protos[i].Name}={ProtoTris[i] / 1000}k({ProtoInst[i]})");
            return sb.ToString();
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
            _ready = false;
            if (_colliderRoot != null) { if (Application.isPlaying) Destroy(_colliderRoot); else DestroyImmediate(_colliderRoot); _colliderRoot = null; }
        }

        private void BuildColliders()
        {
            if (ColliderData == null || ColliderData.Length < ColliderBytes) return;
            _colliderRoot = new GameObject("VegColliders");
            _colliderRoot.transform.SetParent(transform, false);
            var cells = new Dictionary<long, Transform>();
            int trunks = 0, rocks = 0;
            int n = ColliderData.Length / ColliderBytes;
            for (int i = 0; i < n; i++)
            {
                int o = i * ColliderBytes;
                float x = BitConverter.ToSingle(ColliderData, o), y = BitConverter.ToSingle(ColliderData, o + 4), z = BitConverter.ToSingle(ColliderData, o + 8);
                float radius = BitConverter.ToSingle(ColliderData, o + 12), height = BitConverter.ToSingle(ColliderData, o + 16);
                long key = ((long)Mathf.FloorToInt(x / ColliderCell) << 24) ^ (long)(Mathf.FloorToInt(z / ColliderCell) & 0xFFFFFF);
                if (!cells.TryGetValue(key, out Transform cell))
                {
                    var go = new GameObject("VegCol_" + cells.Count);
                    go.isStatic = true;
                    cell = go.transform;
                    cell.SetParent(_colliderRoot.transform, false);
                    cells[key] = cell;
                }

                var holder = cell.gameObject;
                if (height > 0.01f)
                {
                    var cap = holder.AddComponent<CapsuleCollider>();
                    cap.direction = 1;
                    cap.radius = radius;
                    cap.height = Mathf.Max(height, radius * 2f);
                    cap.center = new Vector3(x, y + cap.height * 0.5f, z);
                    trunks++;
                }
                else
                {
                    var sph = holder.AddComponent<SphereCollider>();
                    sph.radius = radius;
                    sph.center = new Vector3(x, y + radius * 0.8f, z);
                    rocks++;
                }
            }

            Debug.Log($"[VEG] trunkColliders={trunks} rockColliders={rocks} cells={cells.Count}");
        }

        private void AddInstance(ref RenderParams rp, int protoIdx, int slot, int c, Bounds bounds, ref Matrix4x4 m, ref int draws, ref long tris, ref long insts, bool main)
        {
            int key = protoIdx * Slots + slot;
            Bucket bucket = _buckets[key] ?? (_buckets[key] = new Bucket());
            if (bucket.Chunk != c)
            {
                if (bucket.Count == 0) bucket.Bounds = bounds; else bucket.Bounds.Encapsulate(bounds);
                bucket.Chunk = c;
            }
            if (bucket.Count == bucket.Data.Length) Array.Resize(ref bucket.Data, Mathf.Min(1023, bucket.Count * 2));
            bucket.Data[bucket.Count++] = m;
            if (bucket.Count == 1023) Flush(ref rp, protoIdx, slot, ref draws, ref tris, ref insts, main);
        }

        private void OnBeginCamera(ScriptableRenderContext context, Camera cam)
        {
            if (!_ready || cam.cameraType == CameraType.Preview) return;
            bool main = cam.CompareTag("MainCamera") || cam.name == "LookCam";
            float distanceScale = main || cam.cameraType == CameraType.SceneView ? 1f : MirrorDistanceScale; // water mirrors and other secondary views see a shorter jungle
            Vector3 eye = cam.transform.position, fwd = cam.transform.forward;
            GeometryUtility.CalculateFrustumPlanes(cam, _planes);

            if (!_logged) { _logged = true; Debug.Log($"[VEG] first camera {cam.name} type={cam.cameraType} fog={RenderSettings.fog} mode={RenderSettings.fogMode}"); }
            var rp = new RenderParams { camera = cam, layer = gameObject.layer, receiveShadows = true, renderingLayerMask = 1u };
            int draws = 0, visible = 0;
            long tris = 0, insts = 0;
            if (main) { System.Array.Clear(ProtoTris, 0, ProtoTris.Length); System.Array.Clear(ProtoInst, 0, ProtoInst.Length); }
            // Visible chunks first, then nearest first: merged draws keep a front-to-back order, which saves overdraw on the alpha-cut leaves.
            for (int c = 0; c < Chunks.Length; c++)
            {
                var b = new Bounds(Chunks[c].Center, Chunks[c].Extents * 2f);
                float sq = b.SqrDistance(eye), limit = 760f * DistanceScale * distanceScale;
                if (sq > limit * limit || !GeometryUtility.TestPlanesAABB(_planes, b)) continue;
                _order[visible] = sq;
                _visible[visible++] = c;
            }
            Array.Sort(_order, _visible, 0, visible);

            for (int v = 0; v < visible; v++)
            {
                int c = _visible[v];
                Chunk chunk = Chunks[c];
                var bounds = new Bounds(chunk.Center, chunk.Extents * 2f);
                float distance = Mathf.Sqrt(_order[v]);
                float chunkFar = distance + chunk.Extents.magnitude * 2f; // upper bound of the distance to any instance (for MinDistance rejection)

                foreach (Batch batch in chunk.Batches)
                {
                    Proto proto = Protos[batch.Proto];
                    // Heavy meshes (Poly Haven anthurium: ~10k triangles) are only worth drawing close up: the cap shrinks with triangle count.
                    float maxDistance = proto.MaxDistance * (proto.FixedRange ? 1f : Mathf.Clamp(HeavyMeshTriangles / (float)Mathf.Max(1, proto.FarTriCount), MinHeavyDistanceFactor, 1f)) * DistanceScale * distanceScale * DistanceBias;
                    if (distance > maxDistance) continue;
                    float minDistance = proto.MinDistance * DistanceScale * distanceScale;
                    if (proto.MinDistance > 0f && chunkFar < minDistance) continue;
                    float shadowDistance = Mathf.Min(proto.ShadowDistance, ShadowCap) * Mathf.Min(1f, DistanceScale);
                    float[] starts = proto.TriCount >= 2500 ? LodStartHeavy : LodStartLight;
                    int lodCount = UseLod && proto.Lods != null ? Mathf.Min(proto.Lods.Length, starts.Length) : 0;
                    if (proto.NearScale < 0f) proto.NearScale = NearScaleFor(proto.Name);
                    float near = Mathf.Min(1f, NearDensity * proto.NearScale);
                    Matrix4x4[] mats = batch.Matrices;
                    int n = mats.Length;
                    float invN = 1f / Mathf.Max(1, n), farSpan = Mathf.Max(0.01f, 1f - FarStart), invMax = 1f / Mathf.Max(1f, maxDistance);
                    float cullR = proto.Radius, maxSq = maxDistance * maxDistance, minSq = minDistance * minDistance, shadowSq = shadowDistance * shadowDistance;
                    for (int i = 0; i < n; i++)
                    {
                        Matrix4x4 m = mats[i];
                        float dx = m.m03 - eye.x, dy = m.m13 - eye.y, dz = m.m23 - eye.z;
                        float dsq = dx * dx + dy * dy + dz * dz;
                        if (dsq > maxSq || dsq < minSq) continue;
                        float d = Mathf.Sqrt(dsq);
                        // Per-instance far thinning: instances are shuffled, so index rank is a uniform random in [0,1); fog hides the thinning.
                        float farT = Mathf.Clamp01((d * invMax - FarStart) / farSpan);
                        float density = Mathf.Lerp(near, FarDensity, farT * farT * (3f - 2f * farT)) * Density;
                        if ((i + 0.5f) * invN > density) continue;
                        bool shadow = dsq < shadowSq;
                        if (!shadow && dx * fwd.x + dy * fwd.y + dz * fwd.z < -cullR) continue; // behind the camera and not casting into view
                        int lodIdx = 0, fadeBand = -1;
                        for (int l = 0; l < lodCount; l++)
                        {
                            float cen = starts[l] * DistanceScale, w = cen * LodBand;
                            if (d > cen + w) lodIdx = l + 1;
                            else { if (d > cen - w && w > 0f) fadeBand = l; break; }
                        }
                        int sh = shadow ? 1 : 0;
                        if (fadeBand >= MaxFadeBands) { fadeBand = -1; lodIdx = d > starts[lodIdx] * DistanceScale ? lodIdx + 1 : lodIdx; }
                        if (fadeBand >= 0 && !InView(m.m03, m.m13, m.m23, cullR))
                        {   // not visible: no point drawing both levels (only its shadow matters); pick the level by distance
                            lodIdx = d > starts[fadeBand] * DistanceScale ? fadeBand + 1 : fadeBand;
                            fadeBand = -1;
                        }
                        if (fadeBand < 0) AddInstance(ref rp, batch.Proto, lodIdx * 2 + sh, c, bounds, ref m, ref draws, ref tris, ref insts, main);
                        else
                        {   // inside a cross-fade band: both adjacent levels draw, with complementary screen-space dither in the shader
                            // beyond ~25 m only the incoming level casts a (full, un-dithered) shadow: the second shadow draw is not worth it
                            bool both = sh == 1 && starts[fadeBand] * DistanceScale <= FadeShadowMax;
                            AddInstance(ref rp, batch.Proto, 8 + fadeBand * 4 + (both ? 1 : 0), c, bounds, ref m, ref draws, ref tris, ref insts, main);
                            AddInstance(ref rp, batch.Proto, 8 + fadeBand * 4 + 2 + sh, c, bounds, ref m, ref draws, ref tris, ref insts, main);
                        }
                    }
                }
            }

            for (int key = 0; key < _buckets.Length; key++)
                if (_buckets[key] != null && _buckets[key].Count > 0) Flush(ref rp, key / Slots, key % Slots, ref draws, ref tris, ref insts, main);
            if (main) { LastInstances = insts; LastTriangles = tris; LastDraws = draws; }
            if (main && cam.cameraType == CameraType.Game && Time.frameCount % 240 == 0 && _statLogs < 6) { _statLogs++; Debug.Log($"[VEG] frame {Time.frameCount}: vegDraws={draws} chunksDrawn={visible} dt={Time.unscaledDeltaTime * 1000f:0.0}ms"); }
        }
    }
}
