using System;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FragileCargo.Game
{
    /// <summary>
    /// The camera rig, HUD, build input, inventory and build menu are created once at app start (<c>AfterSceneLoad</c>). The title -> saved-game handoff
    /// and every level change reload the scene (<c>SceneManager.LoadScene(Single)</c>), which destroys them: the player then sat on the title camera with no
    /// HUD and no controls. After every later scene load this re-runs those installers; each one already refuses to create a second copy.
    /// </summary>
    internal static class LevelReinstall
    {
        private static readonly string[] Installers =
        {
            "FragileCargo.Game.PlayerCameraRig",
            "FragileCargo.Game.HudBootstrap",
            "FragileCargo.Game.BuildInput",
            "FragileCargo.Game.InventoryInput",
            "FragileCargo.UI.BuildMenu",
        };

        private static bool _booted;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (_booted) return;
            _booted = true;
            SceneManager.sceneLoaded += OnSceneLoaded; // the first scene already ran the installers; every load after this one is a reload
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Single || Application.isBatchMode) return;
            foreach (string typeName in Installers)
            {
                Type t = FindType(typeName);
                MethodInfo m = t?.GetMethod("Install", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
                if (m == null) { Debug.LogWarning("[REINSTALL] installer not found: " + typeName); continue; }
                m.Invoke(null, null);
            }

            Debug.Log("[REINSTALL] scene '" + scene.name + "' reloaded: re-ran " + Installers.Length + " installers");
        }

        private static Type FindType(string fullName)
        {
            foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (!a.GetName().Name.StartsWith("FragileCargo", StringComparison.Ordinal)) continue;
                Type t = a.GetType(fullName, false);
                if (t != null) return t;
            }

            return null;
        }
    }
}
