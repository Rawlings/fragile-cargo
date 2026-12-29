using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    internal static class FlameDebug
    {
        public static void Run()
        {
            DesertFlameFx.Regenerate(); AssetDatabase.Refresh();
            Debug.Log("[FLAMEDBG] regenerated");
        }
    }
}
