using FragileCargo.Core.Level;
using FragileCargo.Core.UI;
using FragileCargo.Networking;
using UnityEngine;

namespace FragileCargo.Game
{
    /// <summary>
    /// The one objective prompt for every broken crossing (see <see cref="GapObjective"/>): on foot "[B] Build a bridge", seated "Wait: your crew must bridge the gap" until the bus is over the middle.
    /// Clears for good once the trailer (not just the bus) is past the far lip. No markers.
    /// </summary>
    public sealed class GapHint : MonoBehaviour
    {
        private const string WaitLine = "Wait: your crew must bridge the gap", BuildLine = "Build a bridge";
        private Transform _car;
        private GapPhase[] _phase = new GapPhase[0];
        private string _buildKey;

        private void OnEnable() => NetworkEvents.LocalVehicleStarted += OnCar;

        private void OnDisable() => NetworkEvents.LocalVehicleStarted -= OnCar;

        private void OnCar(LocalVehicle v)
        {
            _car = v != null ? v.Root : null;
        }

        private void Update()
        {
            if (_car == null) return;
            var xs = LevelContext.Current.Crossings;
            if (_phase.Length != xs.Length) _phase = new GapPhase[xs.Length];
            Vector3 p = _car.position;
            for (int i = 0; i < xs.Length; i++)
            {
                if (!xs[i].Broken) continue;
                Vector2 c = xs[i].Center, d = xs[i].Dir;
                float bus = (p.x - c.x) * d.x + (p.z - c.y) * d.y;
                float trailer = bus;
                if (PlayerBridge.TryGetTrailer(out Vector3 tp)) trailer = (tp.x - c.x) * d.x + (tp.z - c.y) * d.y;
                float dist = Mathf.Sqrt((p.x - c.x) * (p.x - c.x) + (p.z - c.y) * (p.z - c.y));
                _phase[i] = GapObjective.Evaluate(true, bus, trailer, xs[i].LipHalf, dist, _phase[i]);
                if (_phase[i] != GapPhase.Approach) continue;
                if (PlayerBridge.LocalDriving)
                {
                    if (GapObjective.DriverShouldWait(_phase[i], bus)) ContextHints.Offer("", WaitLine, PromptPriority.Objective, PromptGroup.Objective);
                }
                else ContextHints.Offer(_buildKey ?? (_buildKey = GameInput.Label(GameAction.BuildToggle)), BuildLine, PromptPriority.Objective, PromptGroup.Objective);
                return;
            }
        }
    }
}
