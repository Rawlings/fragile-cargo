using UnityEngine;

namespace FragileCargo.Core.Level
{
    /// <summary>A place where the track crosses a gap (creek, gorge, wadi): the deck, the gap and the ravine around it. Level-independent so bridges, recovery and checkpoints work on any map.</summary>
    public struct TrackCrossing
    {
        public Vector2 Center;   // x, z
        public float DeckY;      // track elevation at the crossing (deck height)
        public Vector2 Dir;      // unit tangent along the track (x, z)
        public float Width;      // gap width across the track direction
        public float Depth;      // ravine depth below the deck (m)
        public bool Broken;      // the deck has a gap in the middle that the players must bridge
        public float GapHalf;    // half the missing deck length (m)
        public float LipHalf;    // half distance along the track at which the ravine bank meets the deck level again
    }

    /// <summary>
    /// What the shared gameplay needs to know about the current map: bounds, the track (route polyline with elevation and arc length), camps, delivery,
    /// crossings, water and terrain height. Every level (Amazon, Desert, ...) implements this once; recovery, checkpoints, packages, maps, HUD and building
    /// read <see cref="LevelContext.Current"/> and never an Amazon- or Desert-specific class. Pure data and math: no engine objects.
    /// </summary>
    public interface ILevel
    {
        string Name { get; }

        float MinX { get; }
        float MaxX { get; }
        float MinZ { get; }
        float MaxZ { get; }

        Vector3 BaseCamp { get; }
        /// <summary>Centre of the delivery pad.</summary>
        Vector3 DeliveryZone { get; }
        float DeliveryPadSize { get; }
        /// <summary>Package pickup camps along the route, in order.</summary>
        Vector3[] Checkpoints { get; }
        string[] CheckpointNames { get; }
        /// <summary>Radius (m) of the flat pad around the base camp and each camp.</summary>
        float PadRadius { get; }
        /// <summary>The driver must be inside this and slow to load a package.</summary>
        float PickupRadius { get; }
        float TrackWidth { get; }

        /// <summary>What the delivery pad is called in the HUD and toasts ("Harbour", "Oasis").</summary>
        string DeliveryName { get; }
        /// <summary>The one-line goal shown at the start of a run.</summary>
        string GoalText { get; }
        /// <summary>True when the level has a time-of-day cycle driven by track progress (Amazon); false for a fixed sky (Desert).</summary>
        bool HasDayCycle { get; }

        /// <summary>Dense route polyline (x = X, y = Z) with parallel elevation and cumulative arc length. Index 0 = base camp.</summary>
        Vector2[] Track { get; }
        float[] TrackElev { get; }
        float[] TrackArc { get; }
        float TrackLength { get; }

        bool NearestTrack(Vector2 p, float maxDist, out float dist, out int index);
        /// <summary>Elevation-aware pick: where the route doubles back over itself, the leg at the right height wins.</summary>
        bool NearestTrack(Vector2 p, float y, float maxDist, out float dist, out int index, float yWeight = 2f);

        TrackCrossing[] Crossings { get; }

        /// <summary>Water surface height (m); float.NegativeInfinity when the level has no water that people can fall into.</summary>
        float WaterY { get; }
        /// <summary>True inside the horizontal area where standing below <see cref="WaterY"/> means being in the river (people respawn aboard instead of swimming).</summary>
        bool InWaterZone(Vector3 feet);

        /// <summary>Terrain height (m) at world (x, z).</summary>
        float HeightAt(float x, float z);
    }
}
