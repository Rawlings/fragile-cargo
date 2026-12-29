using FragileCargo.Core.Level;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace FragileCargo.Game.Art
{
    /// <summary>
    /// GRADE runtime driver for <see cref="DesertZoneGradeTable"/>: reads the camera's route arc and eases the volume's post exposure / saturation / white balance / bloom, the sun
    /// intensity, the haze (fog) colour and the cool ambient fill toward the zone's row. Works on an instance of the volume profile (never dirties the baked grade asset). Visual only.
    /// Camera moves are polled only when the camera has moved 6 m (not every frame); a teleport (> 150 m) snaps instead of easing.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class DesertZoneGrade : MonoBehaviour
    {
        /// <summary>Sun shadow strength (1 = black shadow side). Lifts every terrain/prop shadow by the same fraction, so big ridge shadows no longer cut the ground with a hard grey edge.</summary>
        public const float SunShadowStrength = 0.72f;
        private Volume _volume;
        private ColorAdjustments _colour; private WhiteBalance _balance; private Bloom _bloom;
        private Light _sun;
        private float _exp0, _sat0, _temp0, _bloom0, _sun0;
        private Color _fog0, _sky0;
        private Camera _cam;
        private Vector3 _lastPos = new Vector3(1e9f, 0f, 0f);
        private DesertZoneGradeTable.Grade _cur, _target;
        private bool _have;

        private void Start()
        {
            _volume = FindFirstObjectByType<Volume>();
            if (_volume == null || _volume.sharedProfile == null) { enabled = false; return; }
            var p = _volume.profile;   // instance: the baked asset stays untouched
            if (!p.TryGet(out _colour) || !p.TryGet(out _balance) || !p.TryGet(out _bloom)) { enabled = false; return; }
            _exp0 = _colour.postExposure.value; _sat0 = _colour.saturation.value; _temp0 = _balance.temperature.value; _bloom0 = _bloom.intensity.value;
            _sun = RenderSettings.sun; _sun0 = _sun != null ? _sun.intensity : 0f;
            if (_sun != null) _sun.shadowStrength = SunShadowStrength;   // ARTIFACTS: a ridge shadow was a hard-edged flat grey band (g7); sand in shade keeps ~28 % of the sun, so the edge reads as shade, not a cut-out
            _fog0 = RenderSettings.fogColor; _sky0 = RenderSettings.ambientSkyColor;
        }

        private void LateUpdate()
        {
            if (_cam == null || !_cam.isActiveAndEnabled) { _cam = Camera.main; if (_cam == null) return; }
            Vector3 pos = _cam.transform.position;
            float moved = (pos - _lastPos).magnitude;
            if (moved > 6f)
            {
                _lastPos = pos;
                if (DesertLayout.NearestTrack(new Vector2(pos.x, pos.z), 2500f, out _, out int idx))
                    _target = DesertZoneGradeTable.At(DesertLayout.TrackArc[idx]);
                if (!_have || moved > 150f) { _cur = _target; _have = true; }
            }
            if (!_have) return;
            _cur = DesertZoneGradeTable.Lerp(_cur, _target, 1f - Mathf.Exp(-1.2f * Time.unscaledDeltaTime));
            Apply(_cur);
        }

        private void Apply(DesertZoneGradeTable.Grade g)
        {
            _colour.postExposure.value = _exp0 + g.Exposure;
            _colour.saturation.value = _sat0 + g.Saturation;
            _balance.temperature.value = _temp0 + g.Temperature;
            _bloom.intensity.value = _bloom0 * g.Bloom;
            if (_sun != null) _sun.intensity = _sun0 * g.SunScale;
            float w = g.HazeWarmth;
            RenderSettings.fogColor = new Color(Mathf.Clamp01(_fog0.r + 0.05f * w), _fog0.g, Mathf.Clamp01(_fog0.b - 0.06f * w), 1f);
            float c = g.ShadowCool;
            RenderSettings.ambientSkyColor = new Color(Mathf.Clamp01(_sky0.r / c), _sky0.g, Mathf.Clamp01(_sky0.b * Mathf.Sqrt(c)), 1f);
        }
    }
}
