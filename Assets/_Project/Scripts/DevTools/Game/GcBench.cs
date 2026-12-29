using System;
using Unity.Profiling;
using UnityEngine;

namespace FragileCargo.Game
{
    /// <summary>
    /// <c>-gcbench</c>: samples the engine's "GC Allocated In Frame" counter every Update and logs, every 10 s, how many frames allocated, the bytes per frame
    /// (mean and worst) and the frame-time hitches (> 2x the median). Development players only; use with <c>-host -autodrive</c> (batch mode runs Update, draws nothing).
    /// </summary>
    public static class GcBench
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            foreach (string a in Environment.GetCommandLineArgs())
            {
                if (a != "-gcbench") continue;
                new GameObject("GcBench").AddComponent<Runner>();
                return;
            }
        }

        private sealed class Runner : MonoBehaviour
        {
            private ProfilerRecorder _gc, _gcCount;
            private float _next = 8f, _t0;
            private int _frames, _allocFrames, _hitch;
            private long _bytes, _worst, _allocs;
            private float _sumDt;

            private void OnEnable()
            {
                _gc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
                _gcCount = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocation In Frame Count");
                _t0 = Time.realtimeSinceStartup;
            }

            private void OnDisable() { _gc.Dispose(); _gcCount.Dispose(); }

            private void Update()
            {
                if (Time.realtimeSinceStartup < _t0 + _next - 2f) return;   // warm-up
                long b = _gc.Valid ? _gc.LastValue : -1;
                _frames++; _sumDt += Time.unscaledDeltaTime;
                if (b > 0) { _allocFrames++; _bytes += b; _allocs += _gcCount.Valid ? _gcCount.LastValue : 0; if (b > _worst) _worst = b; }
                if (Time.unscaledDeltaTime > 0.05f) _hitch++;
                if (Time.realtimeSinceStartup < _t0 + _next + 10f) return;
                Debug.Log(string.Format("[GCBENCH] 10s: frames={0} allocFrames={1} bytes/frame={2:F0} worst={3} allocs/frame={4:F2} hitches(>50ms)={5} avgDt={6:F1}ms valid={7}",
                    _frames, _allocFrames, _frames > 0 ? (double)_bytes / _frames : 0, _worst, _frames > 0 ? (double)_allocs / _frames : 0, _hitch, _frames > 0 ? 1000f * _sumDt / _frames : 0, _gc.Valid));
                _frames = _allocFrames = _hitch = 0; _bytes = _worst = _allocs = 0; _sumDt = 0f; _next += 10f;
            }
        }
    }
}
