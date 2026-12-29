using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace FragileCargo.Game.Art
{
    /// <summary>
    /// A box-projected realtime reflection probe that travels with the rig so paint, chrome and glass reflect the jungle and the sky instead of a
    /// flat default cubemap. Refreshed by script (first frames, then every few seconds at low resolution) with the car's own art hidden for the capture.
    /// Visual only. Sits above the vehicle so the capture sees the surroundings, and covers the trailer behind it.
    /// </summary>
    public sealed class RigReflectionProbe : MonoBehaviour
    {
        [SerializeField] private int _resolution = 128;
        [SerializeField] private Vector3 _boxSize = new Vector3(16f, 9f, 24f);
        [SerializeField] private float _refreshSeconds = 3f;

        /// <summary>Dev-only (the perf probe): skip captures so a 6-face render (~4 M tris) cannot land in a measured frame.</summary>
        public static bool Suspended;
        private ReflectionProbe _probe;
        private GameObject _hide;

        public static RigReflectionProbe Attach(Transform art, Transform parent)
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return null;
            var go = new GameObject("RigReflectionProbe");
            go.transform.SetParent(parent, false);
            var rp = go.AddComponent<RigReflectionProbe>();
            rp._hide = art.gameObject;
            return rp;
        }

        private void OnEnable()
        {
            var go = gameObject;
            _probe = go.GetComponent<ReflectionProbe>();
            if (_probe == null) _probe = go.AddComponent<ReflectionProbe>();
            _probe.mode = ReflectionProbeMode.Custom;
            _probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            _probe.resolution = _resolution;
            _probe.hdr = true;
            _probe.boxProjection = true;
            _probe.size = _boxSize;
            _probe.center = Vector3.zero;
            _probe.blendDistance = 1.5f;
            _probe.importance = 10;
            _probe.intensity = 1.6f;
            _probe.nearClipPlane = 0.3f;
            _probe.farClipPlane = 260f;
            _probe.clearFlags = ReflectionProbeClearFlags.Skybox;
            _probe.shadowDistance = 60f;
            transform.localPosition = new Vector3(0f, 3.2f, -1.2f);
            StartCoroutine(Refresh());
        }

        private IEnumerator Refresh()
        {
            yield return null; yield return null;
            Capture();
            yield return new WaitForSeconds(1.5f);
            Capture();
            var wait = new WaitForSeconds(_refreshSeconds);
            while (true)
            {
                yield return wait;
                Capture();
            }
        }

        private RenderTexture _cube;
        private Camera _cam;

        /// <summary>Synchronous capture with a throwaway camera (works in the batch-mode player too, unlike a scripted realtime probe), rig art hidden meanwhile.</summary>
        private void Capture()
        {
            if (_probe == null || Suspended) return;
            if (_cube == null)
            {
                _cube = new RenderTexture(_resolution, _resolution, 16, RenderTextureFormat.ARGBHalf) { dimension = TextureDimension.Cube, useMipMap = true, autoGenerateMips = false, hideFlags = HideFlags.HideAndDontSave, name = "RigReflectionCube" };
                _cube.Create();
                var camGo = new GameObject("RigReflectionCam") { hideFlags = HideFlags.HideAndDontSave };
                _cam = camGo.AddComponent<Camera>();
                _cam.enabled = false;
                _cam.nearClipPlane = 0.3f; _cam.farClipPlane = 260f;
                _cam.clearFlags = CameraClearFlags.Skybox;
                _cam.allowHDR = true;
                _probe.mode = ReflectionProbeMode.Custom;
                _probe.customBakedTexture = _cube;
               
            }
            bool wasOn = _hide != null && _hide.activeSelf;
            if (wasOn) _hide.SetActive(false);
            _cam.transform.position = transform.position;
            RenderFaces();
            _cube.GenerateMips();
            if (wasOn) _hide.SetActive(true);
        }

        private static readonly Vector3[] FaceFwd = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
        private static readonly Vector3[] FaceUp = { Vector3.down, Vector3.down, Vector3.forward, Vector3.back, Vector3.down, Vector3.down };
        private RenderTexture _face;

        /// <summary>Renders the six faces with ordinary 2D camera renders (reliable under URP) and copies them into the cube.</summary>
        private void RenderFaces()
        {
            if (_face == null) _face = new RenderTexture(_resolution, _resolution, 16, RenderTextureFormat.ARGBHalf) { hideFlags = HideFlags.HideAndDontSave, name = "RigReflectionFace" };
            _cam.fieldOfView = 90f; _cam.aspect = 1f; _cam.targetTexture = _face;
            for (int f = 0; f < 6; f++)
            {
                _cam.transform.rotation = Quaternion.LookRotation(FaceFwd[f], FaceUp[f]);
                _cam.Render();
                Graphics.CopyTexture(_face, 0, 0, _cube, f, 0);
            }
            _cam.targetTexture = null;
        }

        private void OnDestroy()
        {
            if (_cam != null) Destroy(_cam.gameObject);
            if (_face != null) { _face.Release(); Destroy(_face); }
            if (_cube != null) { _cube.Release(); Destroy(_cube); }
        }
    }
}
