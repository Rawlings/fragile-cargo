using System;
using System.Diagnostics;
using System.Reflection;
using System.Text;
using UnityEngine;

namespace FragileCargo.Game
{
    /// <summary>
    /// <c>-hudbench</c>: once the HUD exists, invokes every FragileCargo.UI component's Update/LateUpdate 600 times through cached delegates (no reflection cost in the loop)
    /// and logs per-component ms/frame and bytes allocated/frame (steady state, after a warm-up) to the player log. Script cost only: canvas batching is not included.
    /// </summary>
    public static class HudBench
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            foreach (string a in Environment.GetCommandLineArgs())
            {
                if (a != "-hudbench") continue;
                new GameObject("HudBench").AddComponent<Runner>();
                return;
            }
        }

        private sealed class Runner : MonoBehaviour
        {
            private float _at = 3f;

            private void Update()
            {
                if (Time.realtimeSinceStartup < _at) return;
                enabled = false;
                var sb = new StringBuilder("[hudbench]\n");
                double totalMs = 0;
                long totalBytes = 0;
                foreach (MonoBehaviour mb in FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    if (mb == null || mb.GetType().Namespace != "FragileCargo.UI") continue;
                    foreach (string name in new[] { "Update", "LateUpdate" })
                    {
                        MethodInfo m = mb.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                        if (m == null || m.GetParameters().Length != 0) continue;
                        var call = (Action)Delegate.CreateDelegate(typeof(Action), mb, m);
                        for (int i = 0; i < 100; i++) call();
                        long b0 = GC.GetAllocatedBytesForCurrentThread();
                        var sw = Stopwatch.StartNew();
                        for (int i = 0; i < 600; i++) call();
                        sw.Stop();
                        double ms = sw.Elapsed.TotalMilliseconds / 600.0;
                        long bytes = (GC.GetAllocatedBytesForCurrentThread() - b0) / 600;
                        totalMs += ms;
                        totalBytes += bytes;
                        sb.Append("  ").Append(mb.GetType().Name).Append('.').Append(name).Append(": ").Append(ms.ToString("0.0000")).Append(" ms, ").Append(bytes).Append(" B/frame\n");
                    }
                }

                int canvases = 0, graphics = 0;
                foreach (Canvas c in FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) canvases++;
                foreach (UnityEngine.UI.Graphic g in FindObjectsByType<UnityEngine.UI.Graphic>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) graphics++;
                sb.Append("  active canvases: ").Append(canvases).Append(", active graphics: ").Append(graphics).Append('\n');
                sb.Append("  TOTAL: ").Append(totalMs.ToString("0.000")).Append(" ms/frame, ").Append(totalBytes).Append(" B/frame");
                UnityEngine.Debug.Log(sb.ToString());
            }
        }
    }
}
