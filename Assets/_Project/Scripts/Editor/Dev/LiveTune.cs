using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using FragileCargo.Core;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// Dev-only live tuning for the resident Editor. Config assets are plain-text YAML: an agent edits them with
    /// Tools/tune.py, then calls <see cref="Refresh"/> (or just waits: Play Mode polls every 0.2 s). Changed assets are
    /// re-imported (updates the loaded ScriptableObject instance in place, no script compile / no domain reload) and
    /// <see cref="ConfigEvents.Changed"/> fires so consumers that copied values (rigidbody mass, hitch joint) re-apply.
    /// </summary>
    [InitializeOnLoad]
    public static class LiveTune
    {
        private static readonly string[] Roots = { "Assets/_Project/ScriptableObjects", "Assets/_Project/Settings" };
        private static readonly Dictionary<string, System.DateTime> Stamps = new Dictionary<string, System.DateTime>();
        private static double _next;

        static LiveTune()
        {
            Scan(false);
            EditorApplication.update += Poll;
        }

        private static void Poll()
        {
            if (!EditorApplication.isPlaying || EditorApplication.timeSinceStartup < _next) return;
            _next = EditorApplication.timeSinceStartup + 0.2;
            Refresh();
        }

        /// <summary>Re-imports config assets whose file changed on disk since the last call; returns how many. Safe to call any time.</summary>
        public static int Refresh()
        {
            List<string> changed = Scan(true);
            if (changed.Count == 0) return 0;
            AssetDatabase.StartAssetEditing();
            try { foreach (string p in changed) AssetDatabase.ImportAsset(p, ImportAssetOptions.ForceUpdate); }
            finally { AssetDatabase.StopAssetEditing(); }
            ConfigEvents.RaiseChanged();
            Debug.Log("[LiveTune] reloaded " + string.Join(", ", changed));
            return changed.Count;
        }

        private static List<string> Scan(bool collect)
        {
            var changed = new List<string>();
            foreach (string root in Roots)
            {
                if (!Directory.Exists(root)) continue;
                foreach (string f in Directory.GetFiles(root, "*.asset", SearchOption.AllDirectories))
                {
                    System.DateTime t = File.GetLastWriteTimeUtc(f);
                    string key = f.Replace('\\', '/');
                    if (!Stamps.TryGetValue(key, out System.DateTime old)) { Stamps[key] = t; continue; }
                    if (old != t) { Stamps[key] = t; if (collect) changed.Add(key); }
                }
            }
            return changed;
        }
    }
}
