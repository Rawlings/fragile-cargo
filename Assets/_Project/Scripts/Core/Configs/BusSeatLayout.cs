using UnityEngine;

namespace FragileCargo.Core
{
    /// <summary>
    /// Where the four minibus seats are, in "art" space (ground-up metres at art scale 1, z forward, the space <c>CarModels.BuildMinibus</c> is authored in; the art is then scaled
    /// by <see cref="BusArtConfig.BusScale"/> about the ground point). One source of truth for the seat geometry (CarModels), the seated avatar's hip / feet / hand targets
    /// (CarBodyArt anchors, DriverPoseIK) and the on-foot player's seat snap (NetworkedPlayer). Slot 0 = driver (left-hand drive), 1 = front passenger, 2 = second-row bench (left),
    /// 3 = rear right side bench (faces the aisle, -x). Offsets of the avatar's limbs are in WORLD metres (human proportions do not scale with the bus).
    /// </summary>
    public static class BusSeatLayout
    {
        public const int Count = 4;
        /// <summary>Graphics-local y of the art's ground point (GreyboxVehicleBuilder.BusGround).</summary>
        public const float Ground = 0.65f;
        /// <summary>The front bucket seats sit this much higher than the benches (art metres): the driver reads through the glass and the cab feels like a truck's.</summary>
        public const float FrontSeatRise = 0.08f;
        public const float FloorY = 0.72f;
        /// <summary>Metres from the avatar's hip bone to the cushion surface it sits on (world).</summary>
        public const float HipAboveCushion = 0.11f;

        /// <summary>Steering-wheel hub in art space and the wheel plane's pitch about x. The wheel is sized for an arm's reach from the driver's shoulder (about 0.65 m).</summary>
        public static readonly Vector3 WheelHubArt = new Vector3(-0.45f, 1.34f, 1.30f);
        public const float WheelTilt = -62f;

        // cushion top y per seat (art): bucket seats cushion centre 0.98 + rise, half thickness 0.09; benches 0.97 + 0.09
        private static readonly Vector3[] HipArtTable =
        {
            new Vector3(-0.45f, 1.07f + FrontSeatRise + 0.07f, 0.97f),
            new Vector3(0.45f, 1.07f + FrontSeatRise + 0.07f, 0.97f),
            new Vector3(-0.59f, 1.06f + 0.07f, -0.15f),
            new Vector3(0.80f, 1.06f + 0.07f, -1.30f),
        };
        private static readonly float[] YawTable = { 0f, 0f, 0f, -90f };

        // where a sitter stands when they get up: in the aisle beside their seat on the cabin floor (art space; clear of the seat boxes)
        private static readonly Vector3[] StandArtTable =
        {
            new Vector3(-0.45f, FloorY, 0.50f),
            new Vector3(0.45f, FloorY, 0.50f),
            new Vector3(0.10f, FloorY, -0.15f),
            new Vector3(0.10f, FloorY, -1.30f),
        };

        /// <summary>Where a player lands when they stand up from this seat, art space (cabin floor, in the aisle).</summary>
        public static Vector3 StandArt(int slot) => StandArtTable[Mathf.Clamp(slot, 0, Count - 1)];

        /// <summary>The avatar's hip bone for this seat, art space.</summary>
        public static Vector3 HipArt(int slot) => HipArtTable[Mathf.Clamp(slot, 0, Count - 1)];
        /// <summary>Which way the sitter faces (degrees about up, 0 = bus forward).</summary>
        public static float Yaw(int slot) => YawTable[Mathf.Clamp(slot, 0, Count - 1)];
        public static Quaternion Rotation(int slot) => Quaternion.Euler(0f, Yaw(slot), 0f);

        /// <summary>Art-space point to Graphics-local (the car's visual child; the art root sits <see cref="Ground"/> below it and is scaled by <paramref name="scale"/>).</summary>
        public static Vector3 ToGraphicsLocal(Vector3 art, float scale) => new Vector3(art.x * scale, art.y * scale - Ground, art.z * scale);

        /// <summary>Ankle target relative to the hip, world metres in the seat frame (x right, y up, z forward). The driver's feet are on the pedals, the rest on the floor.</summary>
        public static Vector3 FootOffset(int slot, bool left)
        {
            float drop = HipArtTable[Mathf.Clamp(slot, 0, Count - 1)].y - (FloorY + 0.05f);
            drop *= BusArtConfig.Active.BusScale;
            if (slot == 0) return left ? new Vector3(-0.20f, -drop + 0.02f, 0.50f) : new Vector3(0.10f, -drop + 0.10f, 0.52f); // clutch-side footrest, accelerator on a raised pedal
            return new Vector3(left ? -0.17f : 0.17f, -drop, 0.46f);
        }

        /// <summary>Resting wrist target relative to the hip (hands on the thighs), world metres in the seat frame. Passengers only; the driver's hands go to the wheel.</summary>
        public static Vector3 HandOffset(bool left) => new Vector3(left ? -0.17f : 0.17f, 0.03f, 0.34f);
    }
}

namespace FragileCargo.Core
{
    /// <summary>Implemented by whatever puts a rider in a bus seat so the seated-pose layer (DriverPoseIK) knows which <see cref="BusSeatLayout"/> slot to use (none found = driver).</summary>
    public interface ISeatSlot
    {
        int SeatSlot { get; }
    }
}
