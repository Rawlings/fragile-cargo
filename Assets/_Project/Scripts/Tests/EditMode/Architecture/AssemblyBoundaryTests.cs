using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace FragileCargo.Architecture.Tests
{
    /// <summary>
    /// Enforces the assembly dependency graph documented in CLAUDE.md. If you change a boundary
    /// on purpose, change the table here and in CLAUDE.md in the same commit.
    /// </summary>
    public class AssemblyBoundaryTests
    {
        [Serializable]
        private class AsmdefData
        {
            public string name;
            public string[] references;
        }

        private const string Prefix = "FragileCargo.";

        // Allowed FragileCargo.* references per runtime module. Third-party/Unity references are checked separately.
        private static readonly Dictionary<string, string[]> Allowed = new Dictionary<string, string[]>
        {
            { "FragileCargo.Core", new string[0] },
            { "FragileCargo.VehiclePhysics", new[] { "FragileCargo.Core" } },
            { "FragileCargo.CargoSystem", new[] { "FragileCargo.Core" } },
            { "FragileCargo.FieldBuilding", new[] { "FragileCargo.Core" } },
            { "FragileCargo.UI", new[] { "FragileCargo.Core" } },
            {
                "FragileCargo.Networking",
                new[] { "FragileCargo.Core", "FragileCargo.VehiclePhysics", "FragileCargo.CargoSystem", "FragileCargo.FieldBuilding" }
            },
            {
                // Dev-only diagnostics/bots/benches (screenshot recorder, net smoke): may see everything, nothing may see it except Editor tools.
                "FragileCargo.DevTools",
                new[]
                {
                    "FragileCargo.Core", "FragileCargo.VehiclePhysics", "FragileCargo.CargoSystem", "FragileCargo.FieldBuilding",
                    "FragileCargo.Networking", "FragileCargo.UI", "FragileCargo.Game", "FragileCargo.Art"
                }
            },
            {
                // Code-built visuals (split from Game): Networking items are drawn by it, Game and DevTools use it.
                "FragileCargo.Art",
                new[]
                {
                    "FragileCargo.Core", "FragileCargo.VehiclePhysics", "FragileCargo.CargoSystem", "FragileCargo.FieldBuilding",
                    "FragileCargo.Networking", "FragileCargo.UI"
                }
            },
            {
                "FragileCargo.Game",
                new[]
                {
                    "FragileCargo.Core", "FragileCargo.VehiclePhysics", "FragileCargo.CargoSystem",
                    "FragileCargo.FieldBuilding", "FragileCargo.Networking", "FragileCargo.UI", "FragileCargo.Art"
                }
            },
        };

        // Only these assemblies may touch the network stack or Steam.
        private static readonly string[] NetworkAllowed = { "FragileCargo.Networking", "FragileCargo.DevTools" };

        private static List<AsmdefData> LoadProjectAsmdefs()
        {
            string scripts = Path.Combine(Application.dataPath, "_Project", "Scripts");
            return Directory.GetFiles(scripts, "*.asmdef", SearchOption.AllDirectories)
                .Select(p => JsonUtility.FromJson<AsmdefData>(File.ReadAllText(p)))
                .ToList();
        }

        [Test]
        public void AllRuntimeModulesExist()
        {
            var names = LoadProjectAsmdefs().Select(a => a.name).ToHashSet();
            foreach (string module in Allowed.Keys)
            {
                Assert.IsTrue(names.Contains(module), $"Missing assembly definition {module}");
            }
        }

        [Test, Category("Critical")]
        public void RuntimeModules_OnlyReferenceAllowedFragileCargoAssemblies()
        {
            foreach (AsmdefData asm in LoadProjectAsmdefs().Where(a => Allowed.ContainsKey(a.name)))
            {
                string[] refs = asm.references ?? new string[0];
                foreach (string r in refs.Where(r => r.StartsWith(Prefix, StringComparison.Ordinal)))
                {
                    Assert.Contains(r, Allowed[asm.name],
                        $"{asm.name} must not reference {r}. Allowed: [{string.Join(", ", Allowed[asm.name])}]");
                }
            }
        }

        [Test, Category("Critical")]
        public void OnlyNetworkingModules_ReferenceFishNetOrSteam()
        {
            foreach (AsmdefData asm in LoadProjectAsmdefs().Where(a => Allowed.ContainsKey(a.name)))
            {
                if (NetworkAllowed.Contains(asm.name)) continue;
                string bad = (asm.references ?? new string[0]).FirstOrDefault(r =>
                    r.StartsWith("FishNet", StringComparison.OrdinalIgnoreCase) ||
                    r.StartsWith("FishyFacepunch", StringComparison.OrdinalIgnoreCase) ||
                    r.IndexOf("Steamworks", StringComparison.OrdinalIgnoreCase) >= 0);
                Assert.IsNull(bad, $"{asm.name} references {bad}; only FragileCargo.Networking may depend on the network/Steam stack.");
            }
        }

        [Test]
        public void DependencyGraph_IsAcyclic()
        {
            var graph = LoadProjectAsmdefs().ToDictionary(
                a => a.name,
                a => (a.references ?? new string[0]).Where(r => r.StartsWith(Prefix, StringComparison.Ordinal)).ToArray());

            var state = new Dictionary<string, int>(); // 0 = unseen, 1 = visiting, 2 = done
            void Visit(string node, Stack<string> path)
            {
                state.TryGetValue(node, out int s);
                if (s == 2) return;
                path.Push(node);
                Assert.AreNotEqual(1, s, "Assembly dependency cycle: " + string.Join(" -> ", path.Reverse()));
                state[node] = 1;
                if (graph.TryGetValue(node, out string[] deps))
                {
                    foreach (string d in deps) Visit(d, path);
                }
                state[node] = 2;
                path.Pop();
            }

            foreach (string node in graph.Keys) Visit(node, new Stack<string>());
        }
    }
}
