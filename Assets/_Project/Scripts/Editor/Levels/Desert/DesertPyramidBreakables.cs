#if UNITY_EDITOR
using FragileCargo.Core.Level;
using FragileCargo.FieldBuilding;
using FragileCargo.Networking;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>Builds the breakable sandstone parapet along every pyramid terrace's outer edge (cubes now; swap the mesh for Own_Pyramid_Parapet when it lands). One call from the desert scene builder: <c>DesertPyramidBreakables.Build(parent)</c>.</summary>
    public static class DesertPyramidBreakables
    {
        private const float Spacing = 3.05f;

        /// <summary>Parapet blocks along every terrace edge (convex DesertRuinKit parapets, 3 damage-state variants). <paramref name="skip"/> drops blocks where dressing (corner obelisks) stands.</summary>
        public static GameObject Build(Transform parent, System.Func<Vector3, bool> skip = null)
        {
            var root = new GameObject("PyramidParapet");
            root.transform.SetParent(parent, false);
            var samples = PyramidLayout.ParapetSamples(Spacing);
            for (int i = 0; i < samples.Count; i++)
            {
                var s = samples[i];
                if (skip != null && skip(s.Pos)) continue;
                int variant = PyramidBeats.IsWeak(s.Lap, PyramidBeats.LapFraction(s.Pos.x, s.Pos.z)) ? 2 : i % 5 == 0 ? 1 : 0;   // the visibly broken stretch (the crash-through spot) moves every lap
                GameObject go = DesertRuinKit.ParapetVariant(variant, true);
                if (go == null) return root;
                go.name = "ParapetBlock_" + i;
                go.transform.SetParent(root.transform, false);
                Vector3 outward = new Vector3(s.Outward.x, 0f, s.Outward.y);
                go.transform.SetPositionAndRotation(s.Pos, Quaternion.LookRotation(outward, Vector3.up));
                go.AddComponent<Rigidbody>();
                go.AddComponent<ParapetBlock>().Lap = s.Lap;
            }

            var net = root.AddComponent<ParapetNet>();
            var nm = Object.FindFirstObjectByType<FishNet.Managing.NetworkManager>();
            var so = new UnityEditor.SerializedObject(net);
            so.FindProperty("_networkManager").objectReferenceValue = nm;
            so.ApplyModifiedPropertiesWithoutUndo();
            return root;
        }
    }
}
#endif
