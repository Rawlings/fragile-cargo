using FragileCargo.Core.Events;
using FragileCargo.Core.Level;
using FragileCargo.Core.UI;
using FragileCargo.Networking;
using UnityEngine;

namespace FragileCargo.Game
{
    /// <summary>
    /// Bridges the host's run verdict (Networking facade) onto the UI's FishNet-free channel, and feeds the objective marker: the nearest
    /// checkpoint that has not given its package yet, then the delivery zone once every package is aboard (published a few times a second).
    /// </summary>
    public sealed class RunHudBinder : MonoBehaviour
    {
        private const float ObjectiveInterval = 0.2f;

        private LocalVehicle _vehicle;
        private PackageCounter _packages;
        private bool _finished, _carrying;
        private float _next;
        private float _runStart;
        private int _lastSpeed = -1, _lastSeconds = -1;

        private void OnEnable()
        {
            NetworkEvents.RunFinished += OnFinished;
            NetworkEvents.RunRestarted += OnRestarted;
            NetworkEvents.LocalVehicleStarted += OnVehicle;
            PackageEvents.Changed.Subscribe(OnPackages);
            PackageEvents.Carrying.Subscribe(OnCarrying);
        }

        private void OnDisable()
        {
            NetworkEvents.RunFinished -= OnFinished;
            NetworkEvents.RunRestarted -= OnRestarted;
            NetworkEvents.LocalVehicleStarted -= OnVehicle;
            PackageEvents.Changed.Unsubscribe(OnPackages);
            PackageEvents.Carrying.Unsubscribe(OnCarrying);
        }

        private void OnVehicle(LocalVehicle vehicle)
        {
            _vehicle = vehicle;
            _runStart = Time.unscaledTime;
            _lastSeconds = -1;
            HudEvents.Mode.Raise(ControlMode.Driving);
        }

        private void OnCarrying(bool carrying) => _carrying = carrying;

        private void OnPackages(PackageProgress progress) => _packages.Mask = progress.Mask;

        private void OnRestarted(int runNumber)
        {
            _finished = false;
            _runStart = Time.unscaledTime;
            _lastSeconds = -1;
            _packages.Reset();
            RunEvents.Restarted.Raise(runNumber);
        }

        private void OnFinished(RunResult result)
        {
            _finished = true;
            PackageEvents.Objective.Raise(new ObjectiveInfo(false, Vector3.zero, 0f, null));
            RunEvents.Finished.Raise(result);
        }

        private void Update()
        {
            PublishStatus();
            if (_finished || Time.unscaledTime < _next) return;
            if (_carrying && PickupManager.TryGetDeckAndPlayer(out Vector3 deck, out Vector3 who))
            {
                // a package in the hands: the trailer is the next stop (the world prompt takes over once close)
                _next = Time.unscaledTime + ObjectiveInterval;
                float away = Vector2.Distance(new Vector2(who.x, who.z), new Vector2(deck.x, deck.z));
                PackageEvents.Objective.Raise(new ObjectiveInfo(away > 6f, deck, away, "Trailer"));
                return;
            }

            if (_vehicle == null || _vehicle.Root == null) return;
            _next = Time.unscaledTime + ObjectiveInterval;
            Vector3 from = _vehicle.Root.position;
            Vector3 target;
            string label;
            if (_packages.CanDeliver)
            {
                target = FragileCargo.Core.Level.LevelContext.Current.DeliveryZone;
                label = "Delivery";
            }
            else
            {
                int best = ObjectiveMath.NearestMissing(_packages.Mask, from);
                target = FragileCargo.Core.Level.LevelContext.Current.Checkpoints[best];
                label = FragileCargo.Core.Level.LevelContext.Current.CheckpointNames[best];
            }

            Vector3 flat = target - from;
            flat.y = 0f;
            if (_packages.CanDeliver && flat.magnitude < 40f) label = "Delivery: park inside, hold still";
            PackageEvents.Objective.Raise(new ObjectiveInfo(true, target, flat.magnitude, label));
        }

        /// <summary>Speed (km/h) and run clock for the status HUD; events fire only when the shown whole number changes.</summary>
        private void PublishStatus()
        {
            if (_vehicle == null) return;
            if (_vehicle.Vehicle != null)
            {
                int kmh = Mathf.RoundToInt(Mathf.Abs(_vehicle.Vehicle.Telemetry.ForwardSpeed) * 3.6f);
                if (kmh != _lastSpeed)
                {
                    _lastSpeed = kmh;
                    HudEvents.SpeedKmh.Raise(kmh);
                }
            }

            if (_finished) return;
            int seconds = Mathf.FloorToInt(Time.unscaledTime - _runStart);
            if (seconds != _lastSeconds)
            {
                _lastSeconds = seconds;
                HudEvents.RunSeconds.Raise(seconds);
            }
        }
    }
}
