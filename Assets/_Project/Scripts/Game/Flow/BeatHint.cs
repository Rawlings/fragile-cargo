using FragileCargo.Core.Level;
using FragileCargo.Core.UI;
using FragileCargo.Networking;
using UnityEngine;

namespace FragileCargo.Game
{
    /// <summary>One-line contextual prompt for a route beat: shows in the bottom hint bar only while the local car is near this point (see <see cref="RouteBeats.HintActive"/>).</summary>
    public sealed class BeatHint : MonoBehaviour
    {
        public string Keys = "";
        public string Verb = "";
        private Transform _car;
        private bool _on;

        private void OnEnable() => NetworkEvents.LocalVehicleStarted += OnCar;

        private void OnDisable() => NetworkEvents.LocalVehicleStarted -= OnCar;

        private void OnCar(LocalVehicle v) => _car = v != null ? v.Root : null;

        private void Update()
        {
            if (_car == null) return;
            _on = RouteBeats.HintActive(Vector3.Distance(_car.position, transform.position), _on);
            if (_on) ContextHints.Offer(string.IsNullOrEmpty(Keys) ? GameInput.Label(GameAction.BuildToggle) : Keys, Verb, PromptPriority.Beat, PromptGroup.Beat);
        }
    }
}
