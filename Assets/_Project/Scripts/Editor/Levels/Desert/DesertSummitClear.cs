using System.Collections.Generic;
using FragileCargo.Core.Level;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// Post-build sweep for the desert start plaza (owner 2026-12-18: only the rig, the players and the floor stand on top of the pyramid). Destroys every visual / solid /
    /// light / particle object whose centre lies in <see cref="SummitClear"/>, so a prop added by any current or future builder cannot land there. Kept: the pyramid and its
    /// trim (the floor), the terrain, trigger volumes and anything carrying a gameplay script.
    /// </summary>
    internal static class DesertSummitClear
    {
        internal static void Apply(Transform root)
        {
            var doomed = new List<GameObject>();
            var counts = new SortedDictionary<string, int>();
            foreach (Transform top in root)
            {
                if (top.name.StartsWith("DesertPyramid") || top.name.Contains("Terrain") || top.name.StartsWith("DesertScatter")) continue;
                foreach (Transform t in top.GetComponentsInChildren<Transform>(true))
                {
                    GameObject go = t.gameObject;
                    if (!go.TryGetComponent(out Renderer r) && !go.TryGetComponent(out Light _) && !(go.TryGetComponent(out Collider c0) && !c0.isTrigger)) continue;
                    if (go.GetComponent<MonoBehaviour>() != null) continue;
                    if (go.TryGetComponent(out Collider c) && c.isTrigger) continue;
                    Vector3 at = r != null ? r.bounds.center : go.TryGetComponent(out Collider cc) ? cc.bounds.center : t.position;
                    if (!SummitClear.Contains(at)) continue;
                    doomed.Add(go);
                    string key = top.name + "/" + (t.parent != null && t.parent != top ? t.parent.name : t.name);
                    counts[key] = counts.TryGetValue(key, out int n) ? n + 1 : 1;
                }
            }

            foreach (GameObject go in doomed) if (go != null) Object.DestroyImmediate(go);
            Debug.Log("[SummitClear] removed " + doomed.Count + " objects from the start plaza: " + string.Join(", ", counts));
        }
    }
}
