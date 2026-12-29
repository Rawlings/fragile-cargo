using UnityEngine;

namespace FragileCargo.Core.Level
{
    /// <summary>Level 2 (Desert) as an <see cref="ILevel"/>. No water; one broken crossing (the dry wadi).</summary>
    [global::FragileCargo.Core.AllowStatic("Immutable adapter singleton over constant level tables.")]
    public sealed class DesertLevel : ILevel
    {
        public static readonly DesertLevel Instance = new DesertLevel();
        private readonly Vector3[] _checkpoints;

        private DesertLevel()
        {
            _checkpoints = new Vector3[DesertLayout.CheckpointIndex.Length];
            for (int i = 0; i < _checkpoints.Length; i++) _checkpoints[i] = DesertLayout.Control[DesertLayout.CheckpointIndex[i]];
        }

        public string Name => "Desert";
        public float MinX => DesertLayout.MinX;
        public float MaxX => DesertLayout.MaxX;
        public float MinZ => DesertLayout.MinZ;
        public float MaxZ => DesertLayout.MaxZ;
        public Vector3 BaseCamp => DesertLayout.BaseCamp;
        public Vector3 DeliveryZone => DesertLayout.Delivery + Vector3.up * 1.5f;
        public float DeliveryPadSize => 10f;
        public Vector3[] Checkpoints => _checkpoints;
        public string[] CheckpointNames => DesertLayout.CheckpointNames;
        public float PadRadius => DesertLayout.PadRadius;
        public float PickupRadius => 7f;
        public float TrackWidth => DesertLayout.TrackWidth;
        public string DeliveryName => "Oasis";
        public string GoalText => "Goal:  pick up the packages at the camps, load them on the trailer, deliver them to the Oasis";
        public bool HasDayCycle => false;
        public Vector2[] Track => DesertLayout.Track;
        public float[] TrackElev => DesertLayout.TrackElev;
        public float[] TrackArc => DesertLayout.TrackArc;
        public float TrackLength => DesertLayout.TrackLength;
        public bool NearestTrack(Vector2 p, float maxDist, out float dist, out int index) => DesertLayout.NearestTrack(p, maxDist, out dist, out index);
        public bool NearestTrack(Vector2 p, float y, float maxDist, out float dist, out int index, float yWeight = 2f) => DesertLayout.NearestTrackAt(p, y, maxDist, out dist, out index, yWeight);
        public TrackCrossing[] Crossings => DesertLayout.Crossings;
        public float WaterY => float.NegativeInfinity;
        public bool InWaterZone(Vector3 feet) => false;
        public float HeightAt(float x, float z) => DesertHeight.SurfaceHeight(x, z);
    }
}
