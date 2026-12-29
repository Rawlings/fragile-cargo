using FragileCargo.Core;
using UnityEngine;

namespace FragileCargo.Game.Art
{
    /// <summary>Seat index holder for <see cref="AvatarLineup"/> clones (dev stills): gives each cloned look its own clothing colour and, for the bus-seat lineup, its seat slot.</summary>
    public sealed class AvatarLineupSeat : MonoBehaviour, IRiderIdentity, ISeatSlot
    {
        public int Index;
        public int Slot;
        public int RiderIndex => Index;
        public int SeatSlot => Slot;
    }
}
