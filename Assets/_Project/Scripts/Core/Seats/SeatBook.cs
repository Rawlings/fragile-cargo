namespace FragileCargo.Core
{
    /// <summary>Why a sit request was refused (or <see cref="Ok"/>).</summary>
    public enum SitResult
    {
        Ok,
        InvalidSeat,
        /// <summary>Somebody else is in that seat (the driver seat can only be taken over when empty).</summary>
        Taken,
        /// <summary>The player already sits somewhere: stand up first.</summary>
        AlreadySeated,
    }

    /// <summary>
    /// Who sits where in one vehicle. Engine-free rules: seat 0 is the driver, the rest are passengers; a seat holds one player; a player holds one seat; nobody is
    /// bumped out of a seat (taking over the driver seat only works when it is empty). The host rebuilds one from its replicated player seats and asks it before it
    /// changes anything.
    /// </summary>
    public sealed class SeatBook
    {
        public const int DriverSeat = 0;
        public const int NoSeat = -1;
        public const int NoPlayer = -1;

        private readonly int[] _occupant;

        public SeatBook(int seatCount)
        {
            _occupant = new int[seatCount];
            for (int i = 0; i < seatCount; i++) _occupant[i] = NoPlayer;
        }

        public int Count => _occupant.Length;

        /// <summary>Empties every seat (so one book can be reused each frame without allocating).</summary>
        public void Clear()
        {
            for (int i = 0; i < _occupant.Length; i++) _occupant[i] = NoPlayer;
        }

        /// <summary>Player id in the driver seat, or <see cref="NoPlayer"/>.</summary>
        public int DriverId => _occupant.Length > 0 ? _occupant[DriverSeat] : NoPlayer;

        public int OccupantOf(int seat) => seat >= 0 && seat < _occupant.Length ? _occupant[seat] : NoPlayer;

        public bool IsFree(int seat) => seat >= 0 && seat < _occupant.Length && _occupant[seat] == NoPlayer;

        public int SeatOf(int player)
        {
            for (int i = 0; i < _occupant.Length; i++) if (_occupant[i] == player) return i;
            return NoSeat;
        }

        /// <summary>Records a player already seated (rebuilding from replicated state); ignores bad or duplicate entries.</summary>
        public void Restore(int player, int seat)
        {
            if (seat >= 0 && seat < _occupant.Length && _occupant[seat] == NoPlayer && SeatOf(player) == NoSeat) _occupant[seat] = player;
        }

        public SitResult TrySit(int player, int seat)
        {
            if (seat < 0 || seat >= _occupant.Length) return SitResult.InvalidSeat;
            if (SeatOf(player) != NoSeat) return SitResult.AlreadySeated;
            if (_occupant[seat] != NoPlayer) return SitResult.Taken;
            _occupant[seat] = player;
            return SitResult.Ok;
        }

        /// <summary>The player leaves their seat; false if they had none.</summary>
        public bool Stand(int player)
        {
            int seat = SeatOf(player);
            if (seat == NoSeat) return false;
            _occupant[seat] = NoPlayer;
            return true;
        }

        /// <summary>
        /// The nearest free seat a standing player can sit in: flat distance to the seat's hip anchor within <paramref name="reach"/>, and the feet on the cabin floor
        /// (between <paramref name="floorY"/> - <paramref name="below"/> and <paramref name="floorY"/> + <paramref name="above"/>, in the vehicle's local frame) so
        /// somebody on the running board, the roof or the ground outside cannot sit through a wall. Returns <see cref="NoSeat"/> if none.
        /// </summary>
        public int PickSeat(float[] hipX, float[] hipZ, float px, float py, float pz, float floorY, float reach, float below, float above)
        {
            if (py < floorY - below || py > floorY + above) return NoSeat;
            int best = NoSeat;
            float bestSq = reach * reach;
            for (int i = 0; i < _occupant.Length && i < hipX.Length; i++)
            {
                if (_occupant[i] != NoPlayer) continue;
                float dx = hipX[i] - px, dz = hipZ[i] - pz;
                float sq = dx * dx + dz * dz;
                if (sq <= bestSq) { bestSq = sq; best = i; }
            }

            return best;
        }
    }

    /// <summary>What the bus does when nobody sits in the driver seat.</summary>
    public static class DriverlessBrake
    {
        public const float StopSpeed = 1.2f;   // m/s: below this the parking brake holds it
        public const float BrakeAxis = 0.55f;  // service-brake strength while it is still rolling (no wheel lock, no flip)

        /// <summary>Drive axis (-1 brake/reverse .. 1 throttle) for a driverless bus rolling at <paramref name="forwardSpeed"/> (m/s, + forward).</summary>
        public static float Axis(float forwardSpeed)
        {
            if (forwardSpeed > StopSpeed) return -BrakeAxis;
            if (forwardSpeed < -StopSpeed) return BrakeAxis;
            return 0f;
        }

        /// <summary>True once it is slow enough for the handbrake to take over.</summary>
        public static bool Park(float forwardSpeed) => forwardSpeed < StopSpeed && forwardSpeed > -StopSpeed;
    }
}
