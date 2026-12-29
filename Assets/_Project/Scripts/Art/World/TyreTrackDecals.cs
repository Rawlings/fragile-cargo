using FragileCargo.Networking;
using FragileCargo.VehiclePhysics;
using UnityEngine;
using UnityEngine.Rendering;

namespace FragileCargo.Game.Art
{
    /// <summary>
    /// Tyre-track decal strips that follow the local car: one pooled ring buffer of quads (fixed arrays, one mesh, one draw call), a quad per wheel every
    /// <see cref="SegmentLength"/> metres of travel while the wheel is grounded and moving; the oldest are overwritten and older ones fade. Visual only, no allocations after Begin.
    /// </summary>
    public sealed class TyreTrackDecals : MonoBehaviour
    {
        public const float SegmentLength = 0.55f;
        private const int Capacity = 900;               // quads (4 wheels * ~225 segments = ~120 m of trail)
        private const float HalfWidth = 0.16f;
        private const float Lift = 0.06f;
        private const float FadeSeconds = 70f;

        private RaycastVehicle _car;
        private Mesh _mesh;
        private Vector3[] _v;
        private Color32[] _c;
        private Vector2[] _uv;
        private float[] _born;
        private int _head, _count;
        private Vector3[] _lastPos;
        private bool[] _has;
        private float _dist;
        private float _nextFade;
        private Material _mat;
        private Texture2D _tex;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            NetworkEvents.LocalVehicleStarted += OnVehicle;
        }

        private static void OnVehicle(LocalVehicle v)
        {
            if (v == null || v.Vehicle == null) return;
            var go = new GameObject("TyreTrackDecals");
            go.AddComponent<TyreTrackDecals>().Begin(v.Vehicle);
        }

        private void Begin(RaycastVehicle car)
        {
            _car = car;
            int w = car.WheelCount;
            _lastPos = new Vector3[w]; _has = new bool[w];
            _v = new Vector3[Capacity * 4];
            _c = new Color32[Capacity * 4];
            _uv = new Vector2[Capacity * 4];
            _born = new float[Capacity];
            var tris = new int[Capacity * 6];
            for (int i = 0; i < Capacity; i++)
            {
                int b = i * 4, t = i * 6;
                tris[t] = b; tris[t + 1] = b + 1; tris[t + 2] = b + 2; tris[t + 3] = b + 2; tris[t + 4] = b + 1; tris[t + 5] = b + 3;
            }
            _mesh = new Mesh { name = "TyreTracks (runtime)" };
            _mesh.MarkDynamic();
            _mesh.vertices = _v; _mesh.uv = _uv; _mesh.colors32 = _c; _mesh.triangles = tris;
            _mesh.bounds = new Bounds(Vector3.zero, new Vector3(1e5f, 1e4f, 1e5f));
            _tex = Tread();
            Shader sh = Resources.Load<Shader>("Shaders/FragileCargoTyreTrack");
            if (sh == null) sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            _mat = new Material(sh) { name = "TyreTracks (runtime)", mainTexture = _tex };
            if (_mat.HasProperty("_BaseMap")) _mat.SetTexture("_BaseMap", _tex);
            _mat.renderQueue = 2990;
            gameObject.AddComponent<MeshFilter>().sharedMesh = _mesh;
            var r = gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial = _mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        private void OnDestroy()
        {
            if (_mesh != null) Destroy(_mesh);
            if (_mat != null) Destroy(_mat);
            if (_tex != null) Destroy(_tex);
        }

        // herringbone tread, alpha = darkness; soft sides
        private static Texture2D Tread()
        {
            const int W = 32, H = 32;
            var px = new Color32[W * H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float u = x / (W - 1f) * 2f - 1f, v = y / (float)H;
                    float chev = Mathf.Abs(Mathf.Repeat(v * 2f + Mathf.Abs(u) * 0.55f, 1f) - 0.5f) * 2f;
                    float bar = chev > 0.45f ? 1f : 0.45f;
                    float edge = 1f - Mathf.Clamp01((Mathf.Abs(u) - 0.55f) / 0.45f);
                    byte a = (byte)(Mathf.Clamp01(bar * edge) * 255f);
                    px[y * W + x] = new Color32(16, 11, 7, a);
                }
            var t = new Texture2D(W, H, TextureFormat.RGBA32, true, false) { name = "TreadTex", wrapModeU = TextureWrapMode.Clamp, wrapModeV = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            t.SetPixels32(px); t.Apply(true, true);
            return t;
        }

        private void LateUpdate()
        {
            if (_car == null) { Destroy(gameObject); return; }
            bool dirty = false;
            int w = _car.WheelCount;
            for (int i = 0; i < w; i++)
            {
                WheelState s = _car.GetWheelState(i);
                if (!s.Grounded) { _has[i] = false; continue; }
                Vector3 p = s.ContactPoint;
                if (!_has[i]) { _has[i] = true; _lastPos[i] = p; continue; }
                Vector3 d = p - _lastPos[i];
                float len = d.magnitude;
                if (len < SegmentLength) continue;
                if (len > 3f) { _lastPos[i] = p; continue; }   // teleport / respawn: no streak
                Vector3 n = s.ContactNormal.sqrMagnitude > 0.1f ? s.ContactNormal : Vector3.up;
                Vector3 side = Vector3.Cross(n, d / len) * HalfWidth;
                Vector3 lift = n * Lift;
                int q = _head;
                _head = (_head + 1) % Capacity;
                if (_count < Capacity) _count++;
                int o = q * 4;
                _v[o] = _lastPos[i] - side + lift; _v[o + 1] = _lastPos[i] + side + lift; _v[o + 2] = p - side + lift; _v[o + 3] = p + side + lift;
                float v0 = _dist, v1 = _dist + len * 2.2f;
                _uv[o] = new Vector2(0f, v0); _uv[o + 1] = new Vector2(1f, v0); _uv[o + 2] = new Vector2(0f, v1); _uv[o + 3] = new Vector2(1f, v1);
                _dist = v1;
                _born[q] = Time.time;
                _lastPos[i] = p;
                dirty = true;
            }
            if (dirty || (_count > 0 && Time.time >= _nextFade))
            {
                _nextFade = Time.time + 1.5f;
                for (int q = 0; q < _count; q++)
                {
                    float age = Time.time - _born[q];
                    byte a = (byte)(Mathf.Clamp01(1f - age / FadeSeconds) * 215f);
                    int o = q * 4;
                    var col = new Color32(255, 255, 255, a);
                    _c[o] = col; _c[o + 1] = col; _c[o + 2] = col; _c[o + 3] = col;
                }
                _mesh.SetVertices(_v); _mesh.SetUVs(0, _uv); _mesh.SetColors(_c);
            }
        }
    }
}
