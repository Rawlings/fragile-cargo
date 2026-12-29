using System.Collections.Generic;
using UnityEngine;

namespace FragileCargo.Game.Art
{
    /// <summary>
    /// A soft warm ground fill around a camp clearing. The URP asset lights extra lights per vertex, which a coarse terrain mesh barely shows, so the terrain
    /// shader lifts its own indirect term inside these zones (global <c>_FcFill</c> array: xyz = centre, w = radius). Registers on enable, no per-frame work.
    /// </summary>
    [ExecuteAlways]
    public sealed class CampFillZone : MonoBehaviour
    {
        public const int Max = 8;
        public float Radius = 34f;
        private static readonly List<CampFillZone> Zones = new List<CampFillZone>();
        private static readonly Vector4[] Data = new Vector4[Max];
        private static readonly int FillId = Shader.PropertyToID("_FcFill");
        private static readonly int CountId = Shader.PropertyToID("_FcFillCount");

        private void OnEnable() { Zones.Add(this); Upload(); }
        private void OnDisable() { Zones.Remove(this); Upload(); }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Zones.Clear();
        }

        private static void Upload()
        {
            int n = Mathf.Min(Zones.Count, Max);
            for (int i = 0; i < Max; i++)
            {
                if (i < n) { Vector3 p = Zones[i].transform.position; Data[i] = new Vector4(p.x, p.y, p.z, Zones[i].Radius); }
                else Data[i] = Vector4.zero;
            }
            Shader.SetGlobalVectorArray(FillId, Data);
            Shader.SetGlobalFloat(CountId, n);
        }
    }
}
