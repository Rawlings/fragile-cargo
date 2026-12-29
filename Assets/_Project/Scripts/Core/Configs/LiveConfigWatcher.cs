using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace FragileCargo.Core
{
    /// <summary>
    /// Dev-only (`-livecfg` player argument, optional `-livecfgdir PATH` = the ScriptableObjects folder). Polls the plain-text
    /// .asset files every 0.2 s and overwrites the loaded ScriptableObject with the same name from the flat scalar / vector fields
    /// (lists, curves, nested structs and object references are left alone), then raises <see cref="ConfigEvents.Changed"/>.
    /// In the Editor use FragileCargo.EditorTools.LiveTune instead (AssetDatabase). Never active in a normal run.
    /// </summary>
    public sealed class LiveConfigWatcher : MonoBehaviour
    {
        private string _dir;
        private readonly Dictionary<string, DateTime> _stamps = new Dictionary<string, DateTime>();
        private float _next;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (Application.isEditor) return;
            string[] args = Environment.GetCommandLineArgs();
            string dir = null; bool on = false;
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "-livecfg") on = true;
                else if (args[i] == "-livecfgdir" && i + 1 < args.Length) dir = args[i + 1];
            }
            if (!on) return;
            if (dir == null)
            {
                string p = Application.dataPath;
                for (int i = 0; i < 6 && p != null && dir == null; i++, p = Path.GetDirectoryName(p))
                {
                    string c = Path.Combine(p, "Assets/_Project/ScriptableObjects");
                    if (Directory.Exists(c)) dir = c;
                }
            }
            if (dir == null || !Directory.Exists(dir)) { Debug.LogWarning("[LiveCfg] ScriptableObjects folder not found; pass -livecfgdir"); return; }
            var go = new GameObject("LiveConfigWatcher") { hideFlags = HideFlags.HideAndDontSave };
            DontDestroyOnLoad(go);
            go.AddComponent<LiveConfigWatcher>()._dir = dir;
            Debug.Log("[LiveCfg] watching " + dir);
        }

        private void Update()
        {
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 0.2f;
            bool any = false;
            foreach (string f in Directory.GetFiles(_dir, "*.asset", SearchOption.AllDirectories))
            {
                DateTime t = File.GetLastWriteTimeUtc(f);
                if (!_stamps.TryGetValue(f, out DateTime old)) { _stamps[f] = t; continue; }
                if (old == t) continue;
                _stamps[f] = t;
                any |= Apply(f);
            }
            if (any) ConfigEvents.RaiseChanged();
        }

        private static bool Apply(string file)
        {
            string name = Path.GetFileNameWithoutExtension(file);
            ScriptableObject target = null;
            foreach (ScriptableObject so in Resources.FindObjectsOfTypeAll<ScriptableObject>())
                if (so.name == name) { target = so; break; }
            if (target == null) return false;
            var json = new StringBuilder("{");
            bool first = true;
            foreach (string raw in File.ReadAllLines(file))
            {
                if (raw.Length < 3 || raw[0] != ' ' || raw[1] != ' ' || raw[2] == ' ' || raw[2] == '-') continue; // top-level MonoBehaviour fields only
                int c = raw.IndexOf(':');
                if (c < 0) continue;
                string key = raw.Substring(2, c - 2), val = raw.Substring(c + 1).Trim();
                if (key.StartsWith("m_", StringComparison.Ordinal) || val.Length == 0 || val.StartsWith("[", StringComparison.Ordinal)) continue;
                string j;
                if (val.StartsWith("{", StringComparison.Ordinal))
                {
                    if (val.Contains("fileID")) continue;
                    j = val.Replace("x:", "\"x\":").Replace("y:", "\"y\":").Replace("z:", "\"z\":").Replace("w:", "\"w\":")
                           .Replace("r:", "\"r\":").Replace("g:", "\"g\":").Replace("b:", "\"b\":").Replace("a:", "\"a\":");
                }
                else if (double.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out double d)) j = d.ToString("R", CultureInfo.InvariantCulture);
                else continue; // strings / enums-by-name are not live
                if (!first) json.Append(',');
                json.Append('"').Append(key).Append("\":").Append(j);
                first = false;
            }
            json.Append('}');
            JsonUtility.FromJsonOverwrite(json.ToString(), target);
            Debug.Log("[LiveCfg] reloaded " + name);
            return true;
        }
    }
}
