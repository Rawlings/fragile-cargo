using FragileCargo.Core.Rendering;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace FragileCargo.Game
{
    /// <summary>
    /// Water that really mirrors the level: one hidden camera draws the scene from below the water plane into a texture, and a thin sheet laid
    /// over this object's top face shows it (the FragileCargoWater shader). Presentation only:
    /// every machine renders its own, nothing is replicated, and a headless server (no camera) does nothing. Put it on the water's visual cube.
    /// </summary>
    public sealed class WaterReflection : MonoBehaviour
    {
        [global::UnityEngine.RuntimeInitializeOnLoadMethod(global::UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            PictureHeight = 360;
            MirrorFarClip = 350f;
            Detail = 2;
            Instances.Clear();
        }

        /// <summary>Mirror picture height in pixels (the picture is never taller than the viewer); a quality knob.</summary>
        public static int PictureHeight = 360;
        /// <summary>The mirror camera sees no further than this (a ripple does not need a reflected horizon).</summary>
        public static float MirrorFarClip = 350f;
        /// <summary>The sheet only mirrors while the viewer is within this distance of it (m). Far lakes are a few pixels wide: the planar mirror re-renders the whole scene (1.2 M tris in the desert's col3_back probe, +8 ms) for nothing, so small lakes set this low and show the cube's skybox reflection beyond it.</summary>
        public float MaxDistance = 600f;
        private readonly Plane[] _planes = new Plane[6];
        /// <summary>Graphics setting: 0 = no reflection (the sheet is never drawn), 1 = half-size picture, 2 = full.</summary>
        public static int Detail = 2;
        private static readonly Camera[] CameraBuffer = new Camera[16];

        private Renderer _cube;
        private Camera _viewer, _mirror;
        private RenderTexture _picture;
        private Material _material;
        private MeshRenderer _sheet;
        private GameObject _sheetObject;
        private float _level;
        private Bounds _sheetBounds;
        private bool _debug;
        private static readonly System.Collections.Generic.List<WaterReflection> Instances = new System.Collections.Generic.List<WaterReflection>();
        private int _mirrorRenders;
        private int _otherRenders;
        private float _nextProbe;

        private bool _prepared;

        private void Awake()
        {
            Prepare();
        }

        /// <summary>Builds the sheet. Awake does this in the player; the editor look tool (no Play Mode) calls it by hand, then <see cref="RenderMirrorsFor"/> per shot.</summary>
        public void Prepare()
        {
            if (_prepared) return;
            _prepared = true;
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                enabled = false; // headless: no render textures to make
                return;
            }

            Shader shader = Resources.Load<Shader>("Shaders/FragileCargoWater");
            Renderer own = GetComponent<Renderer>();
            if (shader == null || own == null)
            {
                enabled = false;
                return;
            }

            _cube = own;
            Bounds b = own.bounds;
            _level = b.max.y;
            _sheetBounds = new Bounds(b.center, new Vector3(b.size.x, 0.2f, b.size.z));
            _sheetBounds.center = new Vector3(b.center.x, b.max.y, b.center.z);
            _material = new Material(shader) { name = "Water (runtime)" };
            Material src = own.sharedMaterial;   // a Water-shader material on the cube carries the colours (desert lakes): copy them to the sheet
            if (src != null && src.shader == shader)
                foreach (string c in new[] { "_Deep", "_Shallow", "_Silt", "_Foam" }) _material.SetColor(c, src.GetColor(c));
            if (src != null && src.shader == shader) { _material.SetFloat("_Desert", src.GetFloat("_Desert")); _material.SetFloat("_Opacity", src.GetFloat("_Opacity")); }
            _debug = System.Array.Exists(System.Environment.GetCommandLineArgs(), a => a.ToLowerInvariant() == "-waterdebug");
            if (_debug) _material.SetFloat("_Debug", System.Array.Exists(System.Environment.GetCommandLineArgs(), a => a.ToLowerInvariant() == "-waterdepth") ? 2f : 1f); // show only the mirrored picture and log what the mirror camera does
            string sheetName = "WaterSheet#" + GetInstanceID();
            if (!Application.isPlaying)
            {
                // Editor look tool: a domain reload forgets _prepared but keeps the hidden sheet alive, so each reload stacked another (stale-shader) sheet on top.
                foreach (MeshRenderer old in Resources.FindObjectsOfTypeAll<MeshRenderer>())
                    if (old != null && old.name == sheetName && old.gameObject.hideFlags == HideFlags.HideAndDontSave) DestroyImmediate(old.gameObject);
            }

            _sheetObject = new GameObject(sheetName);
            var mesh = new Mesh { name = "WaterSheet" };
            float y = _level + 0.004f;
            mesh.vertices = new[] { new Vector3(b.min.x, y, b.min.z), new Vector3(b.min.x, y, b.max.z), new Vector3(b.max.x, y, b.max.z), new Vector3(b.max.x, y, b.min.z) };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            _sheetObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            _sheet = _sheetObject.AddComponent<MeshRenderer>();
            _sheet.sharedMaterial = _material;
            _sheet.shadowCastingMode = ShadowCastingMode.Off;
            _sheet.receiveShadows = false;
            _sheet.enabled = false; // until there is a reflection to show
            if (!Application.isPlaying)
            {
                _sheetObject.hideFlags = HideFlags.HideAndDontSave;
                if (!Instances.Contains(this)) Instances.Add(this);
            }
        }

        private void OnEnable()
        {
            Instances.Add(this);
            WaterDepthRequest.Acquire();
            RenderPipelineManager.beginContextRendering += Place;
            RenderPipelineManager.beginCameraRendering += CountCamera;
            RenderPipelineManager.endCameraRendering += EndMirrorCamera;
        }

        // The sheet replaces the cube's flat top: the cube must not draw (nor write depth) or the water has no depth to read and the river bed is hidden.
        private void SetSheet(bool on)
        {
            if (_sheet.enabled != on) _sheet.enabled = on;
            if (_cube != null && _cube.enabled == on) _cube.enabled = !on;
        }

        private void OnDisable()
        {
            Instances.Remove(this);
            WaterDepthRequest.Release();
            RenderPipelineManager.beginContextRendering -= Place;
            RenderPipelineManager.beginCameraRendering -= CountCamera;
            RenderPipelineManager.endCameraRendering -= EndMirrorCamera;
            if (_sheet != null) SetSheet(false); // do not leave a stale reflection drawn
            if (_mirror != null) _mirror.enabled = false;
        }

        // The mirror camera's renderShadows=false does not stop URP re-rendering the main-light cascades for it (about 1.0 M triangles, 5+ ms at the river):
        // squeeze the shadow distance to nothing for just that camera (perf-5).
        public static bool MirrorShadows;
        private float _shadowDistance = -1f;

        private void EndMirrorCamera(ScriptableRenderContext context, Camera camera)
        {
            if (camera != _mirror || _shadowDistance < 0f) return;
            UniversalRenderPipeline.asset.shadowDistance = _shadowDistance;
            _shadowDistance = -1f;
        }

        private void CountCamera(ScriptableRenderContext context, Camera camera)
        {
            if (camera == _mirror && !MirrorShadows && _shadowDistance < 0f)
            {
                var asset = UniversalRenderPipeline.asset;
                _shadowDistance = asset.shadowDistance;
                asset.shadowDistance = 0.1f;
            }
            if (!_debug) return;
            if (camera == _mirror) _mirrorRenders++;
            else _otherRenders++;
        }

        private void OnDestroy()
        {
            if (_picture != null)
            {
                _picture.Release();
                Destroy(_picture);
            }

            if (_material != null) Destroy(_material);
            if (_sheetObject != null)
            {
                var filter = _sheetObject.GetComponent<MeshFilter>();
                if (filter != null && filter.sharedMesh != null) Destroy(filter.sharedMesh);
                Destroy(_sheetObject);
            }
        }

        private void LateUpdate()
        {
            _viewer = null;
            int count = Camera.GetAllCameras(CameraBuffer);
            float best = float.NegativeInfinity;
            for (int i = 0; i < count; i++)
            {
                Camera c = CameraBuffer[i];
                if (c == null || c == _mirror || c.targetTexture != null || c.cameraType != CameraType.Game || c.depth < best) continue;
                best = c.depth;
                _viewer = c;
            }

            if (_viewer != null) WaterDepthRequest.Ensure(_viewer);
            bool wanted = Detail > 0 && _viewer != null && _viewer.transform.position.y > _level + 0.05f && Visible(_viewer);
            SetSheet(wanted);
            if (wanted) WaterDepthRequest.WantColor();
            if (!wanted)
            {
                if (_mirror != null) _mirror.enabled = false;
                return;
            }

            Ensure();
            _mirror.enabled = Detail != 1 || (Time.frameCount & 1) == 0; // reduced-detail water (Medium/Low) refreshes its half-size picture every other frame
            if (_debug && Time.unscaledTime >= _nextProbe) Probe();
        }

        // Only mirror when the water can be on screen: the sheet's box against the viewer's frustum, and not further than the mirror can show.
        private bool Visible(Camera viewer)
        {
            GeometryUtility.CalculateFrustumPlanes(viewer, _planes);
            return GeometryUtility.TestPlanesAABB(_planes, _sheetBounds) && _sheetBounds.SqrDistance(viewer.transform.position) < MaxDistance * MaxDistance;
        }

        // Diagnostic (-waterdebug): log what the mirror camera and its picture look like, a few times a second at most.
        private void Probe()
        {
            _nextProbe = Time.unscaledTime + 3f;
            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = _picture;
            var read = new Texture2D(1, 1, TextureFormat.RGBAFloat, false);
            read.ReadPixels(new Rect(_picture.width * 0.5f, _picture.height * 0.4f, 1, 1), 0, 0);
            Color centre = read.GetPixel(0, 0);
            Destroy(read);
            RenderTexture.active = previous;
            Debug.Log(string.Format("[WATER] viewer={0} mirrorEnabled={1} active={2} picture={3}x{4} centre={5} sheet={6} level={7:F2} mirrorPos={8} mirrorRenders={9} otherRenders={10} clip={11}-{12} mask={13}",
                _viewer.name, _mirror.enabled, _mirror.isActiveAndEnabled, _picture.width, _picture.height, centre, _sheet.enabled, _level, _mirror.transform.position, _mirrorRenders, _otherRenders, _mirror.nearClipPlane, _mirror.farClipPlane, _mirror.cullingMask));
        }

        private void Ensure()
        {
            int height = Mathf.Min(Detail == 1 ? PictureHeight / 2 : PictureHeight, Mathf.Max(64, _viewer.pixelHeight));
            int width = Mathf.Max(64, Mathf.RoundToInt(height * _viewer.aspect));
            if (_mirror == null)
            {
                var go = new GameObject("Water reflection camera");
                go.transform.SetParent(transform, false);
                if (!Application.isPlaying) go.hideFlags = HideFlags.HideAndDontSave;
                _mirror = go.AddComponent<Camera>();
                _mirror.enabled = false;
                _mirror.cameraType = CameraType.Reflection;
                _mirror.clearFlags = CameraClearFlags.Skybox;
                _mirror.cullingMask = ~(1 << 5); // everything but the UI
                _mirror.allowMSAA = false;
                _mirror.allowHDR = true;
                _mirror.useOcclusionCulling = false;
                UniversalAdditionalCameraData data = _mirror.GetUniversalAdditionalCameraData();
                data.renderShadows = false;
                data.renderPostProcessing = false;
                data.antialiasing = AntialiasingMode.None;
                data.requiresColorOption = CameraOverrideOption.Off;
                data.requiresDepthOption = CameraOverrideOption.Off;
            }

            if (_picture != null && _picture.width == width && _picture.height == height) return;
            if (_picture != null)
            {
                _picture.Release();
                Destroy(_picture);
            }

            _picture = new RenderTexture(width, height, 24, RenderTextureFormat.DefaultHDR, RenderTextureReadWrite.Linear) { name = "Water picture", antiAliasing = 1, useMipMap = true, autoGenerateMips = true, filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp };
            _picture.Create();
            _mirror.targetTexture = _picture;
            _material.SetTexture("_ReflectionTex", _picture);
        }

        /// <summary>
        /// For a manual <c>viewer.Render()</c> (the screenshot recorder; a batch-mode player draws no frames of its own): update every water's mirror picture
        /// for this viewer first, since the render pipeline's frame callbacks do not fire for it.
        /// </summary>
        public static void RenderMirrorsFor(Camera viewer)
        {
            Instances.RemoveAll(w => w == null); // the look tool rebuilds the scene while the Editor stays up
            foreach (WaterReflection water in Instances)
            {
                if (water._sheet == null || Detail == 0 || viewer.transform.position.y <= water._level + 0.05f || !water.Visible(viewer)) continue;
                water._viewer = viewer;
                WaterDepthRequest.WantColor();
                WaterDepthRequest.Ensure(viewer);
                water.SetSheet(true);
                water.Ensure();
                water._mirror.enabled = true;
                water.Place(default, null);
                water._mirror.enabled = false; // rendered by hand just now; the pipeline must not draw it again
                water._mirror.Render();
            }
        }

        // After everything has moved: put the camera where the viewer's mirror image would stand.
        private void Place(ScriptableRenderContext context, System.Collections.Generic.List<Camera> rendering)
        {
            if (_viewer == null || _mirror == null || !_mirror.enabled) return;
            Transform t = _viewer.transform;
            var plane = new Vector3(0f, _level, 0f);
            _mirror.transform.SetPositionAndRotation(MirrorMath.ReflectPoint(t.position, plane, Vector3.up),
                Quaternion.LookRotation(MirrorMath.ReflectDirection(t.forward, Vector3.up), MirrorMath.ReflectDirection(t.up, Vector3.up)));
            _mirror.fieldOfView = _viewer.fieldOfView;
            _mirror.aspect = _viewer.aspect;
            _mirror.nearClipPlane = _viewer.nearClipPlane;
            _mirror.farClipPlane = Mathf.Min(_viewer.farClipPlane, MirrorFarClip);
            _mirror.depth = _viewer.depth - 20f;
            _mirror.ResetProjectionMatrix();
            _mirror.projectionMatrix = _mirror.CalculateObliqueMatrix(MirrorMath.CameraSpacePlane(_mirror.worldToCameraMatrix, plane, Vector3.up));
        }
    }
}
