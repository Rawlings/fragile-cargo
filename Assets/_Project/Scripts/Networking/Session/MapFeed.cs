using System.Collections.Generic;
using UnityEngine;

namespace FragileCargo.Networking
{
    /// <summary>
    /// FishNet-free view of "what is where" for the map: the composition root (Game) calls <see cref="Collect"/> a couple of times a second and turns the transforms into map markers.
    /// Lists are cleared and refilled (no allocation once they have grown).
    /// </summary>
    public static class MapFeed
    {
        /// <param name="players">Every networked player that is on foot or riding (drivers are represented by their car).</param>
        /// <param name="localPlayer">This machine's player (may be among <paramref name="players"/>), or null.</param>
        /// <param name="localCar">The car this machine drives, or null.</param>
        public static void Collect(List<Transform> players, List<Transform> cars, List<Transform> trailers, List<Transform> barges, out Transform localPlayer, out Transform localCar)
        {
            players.Clear();
            cars.Clear();
            trailers.Clear();
            barges.Clear();
            localCar = null;
            localPlayer = NetworkedPlayer.Local != null ? NetworkedPlayer.Local.transform : null;

            for (int i = 0; i < NetworkedPlayer.All.Count; i++)
            {
                NetworkedPlayer p = NetworkedPlayer.All[i];
                if (p != null && !p.Driving) players.Add(p.transform);
            }

            for (int i = 0; i < NetworkedVehicle.All.Count; i++)
            {
                NetworkedVehicle v = NetworkedVehicle.All[i];
                if (v == null) continue;
                cars.Add(v.transform);
                if (v.IsOwner) localCar = v.transform;
                NetworkedTrailer t = v.Trailer;
                if (t != null) trailers.Add(t.transform);
            }

            for (int i = 0; i < NetworkedBarge.All.Count; i++)
                if (NetworkedBarge.All[i] != null) barges.Add(NetworkedBarge.All[i].transform);
        }
    }
}
