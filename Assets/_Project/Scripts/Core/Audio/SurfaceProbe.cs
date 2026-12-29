using System.Collections.Generic;
using UnityEngine;

namespace FragileCargo.Core.Audio
{
    /// <summary>
    /// What a ground hit sounds like: the dominant terrain layer on terrain (most of the track is painted terrain, so the collider name says nothing),
    /// otherwise the collider's name. The splat map is read once per terrain, so lookups do not allocate.
    /// </summary>
    public static class SurfaceProbe
    {
        private static readonly Dictionary<TerrainData, byte[,]> Maps = new Dictionary<TerrainData, byte[,]>();
        private static readonly Dictionary<TerrainData, string[]> Names = new Dictionary<TerrainData, string[]>();   // DUSTFX: layer names, so visuals can tell Desert_Salt from Desert_Road
        private static readonly Dictionary<TerrainData, byte[,]> Layers = new Dictionary<TerrainData, byte[,]>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { Maps.Clear(); Names.Clear(); Layers.Clear(); }

        public static SurfaceKind At(RaycastHit hit)
        {
            var terrain = hit.collider as TerrainCollider;
            if (terrain == null || terrain.terrainData == null) return AudioMath.SurfaceFromName(hit.collider.name);
            TerrainData data = terrain.terrainData;
            if (!Maps.TryGetValue(data, out byte[,] map)) Maps[data] = map = Bake(data);
            Vector3 local = hit.point - terrain.transform.position;
            int x = Mathf.Clamp((int)(local.x / data.size.x * map.GetLength(1)), 0, map.GetLength(1) - 1);
            int z = Mathf.Clamp((int)(local.z / data.size.z * map.GetLength(0)), 0, map.GetLength(0) - 1);
            return (SurfaceKind)map[z, x];
        }

        /// <summary>Name of the dominant terrain layer under a terrain hit, or null for non-terrain hits (shares the baked map with <see cref="At"/>; no allocation after the first call per terrain).</summary>
        public static string LayerNameAt(RaycastHit hit)
        {
            var terrain = hit.collider as TerrainCollider;
            if (terrain == null || terrain.terrainData == null) return null;
            TerrainData data = terrain.terrainData;
            if (!Maps.ContainsKey(data)) Maps[data] = Bake(data);
            byte[,] map = Layers[data]; string[] names = Names[data];
            Vector3 local = hit.point - terrain.transform.position;
            int x = Mathf.Clamp((int)(local.x / data.size.x * map.GetLength(1)), 0, map.GetLength(1) - 1);
            int z = Mathf.Clamp((int)(local.z / data.size.z * map.GetLength(0)), 0, map.GetLength(0) - 1);
            int i = map[z, x];
            return i < names.Length ? names[i] : null;
        }

        private static byte[,] Bake(TerrainData data)
        {
            float[,,] alpha = data.GetAlphamaps(0, 0, data.alphamapWidth, data.alphamapHeight);
            TerrainLayer[] layers = data.terrainLayers;
            var kinds = new byte[alpha.GetLength(2)];
            for (int i = 0; i < kinds.Length; i++) kinds[i] = (byte)AudioMath.SurfaceFromTerrainLayer(i < layers.Length && layers[i] != null ? layers[i].name : null);
            var map = new byte[alpha.GetLength(0), alpha.GetLength(1)];
            var layerMap = new byte[alpha.GetLength(0), alpha.GetLength(1)];
            var names = new string[kinds.Length];
            for (int i = 0; i < names.Length; i++) names[i] = i < layers.Length && layers[i] != null ? layers[i].name : null;
            for (int z = 0; z < map.GetLength(0); z++)
                for (int x = 0; x < map.GetLength(1); x++)
                {
                    int best = 0;
                    for (int i = 1; i < kinds.Length; i++) if (alpha[z, x, i] > alpha[z, x, best]) best = i;
                    map[z, x] = kinds.Length > 0 ? kinds[best] : (byte)SurfaceKind.Grass;
                    layerMap[z, x] = (byte)best;
                }

            Names[data] = names; Layers[data] = layerMap;

            return map;
        }
    }
}
