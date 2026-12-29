using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using NUnit.Framework;

namespace FragileCargo.Architecture.Tests
{
    /// <summary>Every .cs under Assets/_Project has a tracked .meta (Unity assigns the GUID on import; a script without one gets a fresh GUID on every clone, which breaks any serialized reference to it). Engine-free: runs in Tools/fast.py.</summary>
    public class MetaFileTests
    {
        /// <summary>KNOWN GAP (2026-12-16): scripts added by agents without a Unity import. A lead must run one Unity import (never hand-write GUIDs), commit the generated metas and then EMPTY this list. The test fails when an entry has become fixed, so it cannot go stale.</summary>
        private static readonly string[] KnownMissing =
        {
        };

        private static string Root()
        {
            foreach (string start in new[] { Directory.GetCurrentDirectory(), AppDomain.CurrentDomain.BaseDirectory })
                for (var d = new DirectoryInfo(start); d != null; d = d.Parent)
                    if (Directory.Exists(Path.Combine(d.FullName, "Assets", "_Project", "Scripts"))) return d.FullName;
            return null;
        }

        /// <summary>Paths git tracks under Assets/_Project, or null when git is unavailable (then the .meta must merely exist on disk).</summary>
        private static HashSet<string> Tracked(string root)
        {
            try
            {
                var psi = new ProcessStartInfo("git", "ls-files -- Assets/_Project") { WorkingDirectory = root, RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
                using (Process p = Process.Start(psi))
                {
                    string o = p.StandardOutput.ReadToEnd(); p.WaitForExit();
                    return p.ExitCode == 0 ? new HashSet<string>(o.Split('\n').Select(s => s.Trim())) : null;
                }
            }
            catch (Exception) { return null; }
        }

        [Test]
        public void EveryScriptHasATrackedMeta()
        {
            string root = Root();
            if (root == null) Assert.Ignore("project root not found");
            HashSet<string> tracked = Tracked(root);
            var missing = new List<string>();
            foreach (string f in Directory.GetFiles(Path.Combine(root, "Assets", "_Project"), "*.cs", SearchOption.AllDirectories))
            {
                string rel = f.Substring(root.Length + 1).Replace('\\', '/');
                bool ok = tracked != null ? tracked.Contains(rel + ".meta") : File.Exists(f + ".meta");
                if (!ok) missing.Add(rel);
            }

            missing.Sort(StringComparer.Ordinal);
            string[] unexpected = missing.Except(KnownMissing).ToArray(), fixedNow = KnownMissing.Except(missing).ToArray();
            Assert.IsEmpty(unexpected, "scripts without a tracked .meta (run a Unity import and commit the .meta next to each; never hand-write GUIDs):\n" + string.Join("\n", unexpected));
            Assert.IsEmpty(fixedNow, "these now have a .meta: remove them from KnownMissing:\n" + string.Join("\n", fixedNow));
        }
    }
}
