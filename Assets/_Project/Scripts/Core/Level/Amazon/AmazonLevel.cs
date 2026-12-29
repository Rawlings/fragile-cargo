using UnityEngine;

namespace FragileCargo.Core.Level
{
    /// <summary>Level 1 (Amazon) as an <see cref="ILevel"/>: forwards to AmazonLayout / AmazonHeight / RiverRide, so behaviour is identical to before the interface existed.</summary>
    [global::FragileCargo.Core.AllowStatic("Immutable adapter singleton over constant level tables.")]
    public sealed class AmazonLevel : ILevel
    {
        public static readonly AmazonLevel Instance = new AmazonLevel();
        private readonly TrackCrossing[] _crossings;

        private AmazonLevel()
        {
            _crossings = new TrackCrossing[AmazonLayout.Crossings.Length];
            for (int i = 0; i < _crossings.Length; i++)
            {
                AmazonLayout.CreekCrossing c = AmazonLayout.Crossings[i];
                _crossings[i] = new TrackCrossing { Center = c.Center, DeckY = c.DeckY, Dir = c.Dir, Width = c.Width, Depth = c.Depth, Broken = c.Broken, GapHalf = c.GapHalf, LipHalf = AmazonHeight.CrossingLipHalf(i) };
            }
        }

        public string Name => "Amazon";
        public float MinX => AmazonLayout.MinX;
        public float MaxX => AmazonLayout.MaxX;
        public float MinZ => AmazonLayout.MinZ;
        public float MaxZ => AmazonLayout.MaxZ;
        public Vector3 BaseCamp => AmazonLayout.BaseCamp;
        public Vector3 DeliveryZone => AmazonLayout.DeliveryZone;
        public float DeliveryPadSize => AmazonLayout.DeliveryPadSize;
        public Vector3[] Checkpoints => AmazonLayout.Checkpoints;
        public string[] CheckpointNames => AmazonLayout.CheckpointNames;
        public float PadRadius => AmazonLayout.PadRadius;
        public float PickupRadius => AmazonLayout.PickupRadius;
        public float TrackWidth => AmazonLayout.TrackWidth;
        public string DeliveryName => "Harbour";
        public string GoalText => "Goal:  get every package onto the trailer and deliver them to the Harbour";
        public bool HasDayCycle => true;
        public Vector2[] Track => AmazonLayout.Track;
        public float[] TrackElev => AmazonLayout.TrackElev;
        public float[] TrackArc => AmazonLayout.TrackArc;
        public float TrackLength => AmazonLayout.TrackLength;
        public bool NearestTrack(Vector2 p, float maxDist, out float dist, out int index) => AmazonLayout.NearestTrack(p, maxDist, out dist, out index);
        public bool NearestTrack(Vector2 p, float y, float maxDist, out float dist, out int index, float yWeight = 2f) => AmazonLayout.NearestTrack(p, y, maxDist, out dist, out index, yWeight);
        public TrackCrossing[] Crossings => _crossings;
        public float WaterY => AmazonLayout.WaterY;
        public bool InWaterZone(Vector3 feet) => RiverRide.InRiverZone(feet);
        public float HeightAt(float x, float z) => AmazonHeight.Height(x, z);
    }
}
