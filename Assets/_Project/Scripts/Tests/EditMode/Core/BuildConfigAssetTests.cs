using System;
using System.IO;
using System.Text.RegularExpressions;
using FragileCargo.Core.Build;
using NUnit.Framework;

namespace FragileCargo.Core.Tests
{
    public class BuildConfigAssetTests
    {
        [Test]
        public void CommittedBuildConfigAssetMatchesDataVersion()
        {
            string root = Directory.GetCurrentDirectory();
            while (root != null && !Directory.Exists(Path.Combine(root, "Assets"))) root = Path.GetDirectoryName(root);
            if (root == null) root = AppDomain.CurrentDomain.BaseDirectory;
            string path = Path.Combine(root, "Assets", "_Project", "ScriptableObjects", "Build", "BuildConfig.asset");
            Assert.IsTrue(File.Exists(path), "BuildConfig.asset not found at " + path);
            Match m = Regex.Match(File.ReadAllText(path), @"^\s*Version:\s*(\d+)\s*$", RegexOptions.Multiline);
            Assert.IsTrue(m.Success, "no top-level 'Version:' line in " + path);
            Assert.AreEqual(BuildConfig.DataVersion, int.Parse(m.Groups[1].Value),
                "BuildConfig.asset is stale: BuildConfig.DataVersion changed (or Defaults() did) but the regenerated asset was not committed. Run the scene build (python3 Tools/go.py) and commit ScriptableObjects/Build/BuildConfig.asset.");
        }
    }
}
