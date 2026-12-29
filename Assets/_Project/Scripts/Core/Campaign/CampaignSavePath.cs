using System.IO;

namespace FragileCargo.Core.Campaign
{
    /// <summary>
    /// Where the campaign save lives. Pure (no engine): the default is the persistent data folder; <c>-savedir DIR</c> redirects it so harness runs
    /// (net_smoke --levelchange) never touch the player's real <c>campaign_save.json</c>.
    /// </summary>
    public static class CampaignSavePath
    {
        public const string FileName = "campaign_save.json";

        /// <summary>The value after <c>-savedir</c>, or null when absent or empty.</summary>
        public static string DirFromArgs(string[] args)
        {
            if (args == null) return null;
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "-savedir" && !string.IsNullOrWhiteSpace(args[i + 1])) return args[i + 1];
            return null;
        }

        public static string Resolve(string persistentDir, string[] args)
        {
            string dir = DirFromArgs(args);
            return Path.Combine(string.IsNullOrEmpty(dir) ? persistentDir : dir, FileName);
        }

        /// <summary>The save path for this process (engine data path + command line).</summary>
        public static string Current() => Resolve(UnityEngine.Application.persistentDataPath, System.Environment.GetCommandLineArgs());

        /// <summary>A save that offers Continue: the file exists and is not empty/truncated (see <see cref="LooksComplete"/>).</summary>
        public static bool Exists()
        {
            try { string path = Current(); return File.Exists(path) && LooksComplete(File.ReadAllText(path)); }
            catch (System.Exception) { return false; }
        }

        /// <summary>Cheap integrity check for the JSON save: a single object, closed. A half-written or emptied file fails it (JsonUtility would otherwise load it as a default campaign).</summary>
        public static bool LooksComplete(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return false;
            string t = json.Trim();
            if (t.Length < 2 || t[0] != '{' || t[t.Length - 1] != '}') return false;
            int depth = 0;
            bool inString = false;
            for (int i = 0; i < t.Length; i++)
            {
                char c = t[i];
                if (inString) { if (c == '\\') i++; else if (c == '"') inString = false; continue; }
                if (c == '"') inString = true;
                else if (c == '{' || c == '[') depth++;
                else if (c == '}' || c == ']') { depth--; if (depth < 0 || (depth == 0 && i != t.Length - 1)) return false; }
            }

            return depth == 0 && !inString;
        }
    }
}
