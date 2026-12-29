using FishNet.Object;
using FragileCargo.Core;
using FragileCargo.Core.Events;
using FragileCargo.Core.UI;
using UnityEngine;

namespace FragileCargo.Networking
{
    /// <summary>What this machine has seen the crew do (the smoke report compares it across host and clients).</summary>
    public static class CrewStats
    {
        [global::UnityEngine.RuntimeInitializeOnLoadMethod(global::UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Braces = Calls = Saved = 0;

        public static int Braces, Calls, Saved;
    }

    /// <summary>FishNet-free view of the walkers for presentation code.</summary>
    public static class CrewView
    {
        public static int Count => NetworkedPlayer.All.Count;

        /// <summary>The trailer's load deck, or null before the rig exists.</summary>
        public static Transform Deck => NetworkedTrailer.All.Count > 0 && NetworkedTrailer.All[0] != null ? NetworkedTrailer.All[0].LoadDeck : null;

        /// <summary>True when player <paramref name="index"/> is on foot and shoving the bus.</summary>
        public static bool TryPusher(int index, out Vector3 feet, out Vector3 forward)
        {
            NetworkedPlayer p = NetworkedPlayer.All[index];
            bool pushing = p != null && !p.InSeat && p.Pushing;
            feet = pushing ? p.transform.position : default;
            forward = pushing ? p.transform.forward : default;
            return pushing;
        }
    }

    /// <summary>
    /// Crew verbs for whoever is not at the wheel: a seated rider braces the cargo (host: less damage for a short moment), everybody can call out
    /// (the driver's horn, a shout from anyone else). The owner only sends intent;
    /// the host checks seat and cooldown and broadcasts the cue.
    /// </summary>
    public sealed partial class NetworkedPlayer
    {
        private const string BraceVerb = "Brace the cargo", BracingVerb = "Holding the cargo", SavedVerb = "Braced! Half the damage", ShoutVerb = "Shout a warning", PushVerb = "Push the bus", BogVerb = "Bogged! Push the bus", BogSeatedVerb = "Bogged! Stand up, then push";

        private float _braceReadyAt, _bracingUntil, _callReadyAt, _savedUntil;   // owner
        private float _serverBraceReadyAt, _serverCallReadyAt;                    // host
        private float _nextAutoBrace, _nextAutoCall;
        private int _savedSeen;

        private const string MoveHintKey = "Shift+W";
        private int _noseStage;

        /// <summary>Smoke only (-autopush): walk wide of the bus, get ahead of the nose, then walk back into it (the one side a shove can roll it from).</summary>
        private Vector3 AutoPushTarget(Transform car, Vector3 hull)
        {
            Vector3 local = car.InverseTransformPoint(transform.position);
            if (_noseStage == 0 && Mathf.Abs(local.x) > 3.8f) _noseStage = 1;
            if (_noseStage == 1 && local.z > 6f) _noseStage = 2;
            if (_noseStage == 2 && Mathf.Abs(local.x) < 0.5f) _noseStage = 3;
            float side = local.x > 0f ? 1f : -1f;
            if (_noseStage == 0) return car.TransformPoint(new Vector3(side * 5f, 0f, local.z));
            if (_noseStage == 1) return car.TransformPoint(new Vector3(local.x, 0f, 7f));
            if (_noseStage == 2) return car.TransformPoint(new Vector3(0f, 0f, local.z));
            return hull;
        }

        private Transform _bogBusOf;
        private NetworkedVehicle _bogBus;
        private NetworkedVehicle BogBus(Transform car)
        {
            if (_bogBusOf != car) { _bogBusOf = car; _bogBus = car != null ? car.GetComponent<NetworkedVehicle>() : null; }
            return _bogBus;
        }

        private void CrewOwnerTick(PlayerIntent intent, float now)
        {
            CrewConfig cfg = CrewConfig.Active;
            Transform car = _vehicle.Value != null ? _vehicle.Value.transform : null;
            if (car == null) return;
            if (car != _speedBodyFor) { _speedBodyFor = car; _speedBody = car.GetComponent<Rigidbody>(); }
            float speed = _speedBody != null ? _speedBody.linearVelocity.magnitude : 0f;
            bool rider = InSeat && !IsDriver;
            if (!IsDriver && !_pushSent && BogBus(car) != null && BogBus(car).Bogged)
            {
                // Bogged in deep sand (host decides): tell the crew their job. Seated riders stand first (same key as every other seat hint). The driver can still cross solo.
                if (InSeat) ContextHints.Offer(PlayerBridge.InteractLabel, BogSeatedVerb);
                else ContextHints.Offer(MoveHintKey, BogVerb);
            }
            // On foot beside a (nearly) standing bus, facing it, and not already doing it.
            if (!InSeat && !_carrying.Value && !_pushSent && speed < 0.5f && _hoverSeat < 0 && HullPoint(car, transform.position, out Vector3 near))
            {
                Vector3 to = near - transform.position; to.y = 0f;
                if (to.magnitude <= PushConfig.Active.Reach && Vector3.Dot(to.normalized, transform.forward) > 0.7f) ContextHints.Offer(MoveHintKey, PushVerb);
            }
            if (CrewStats.Saved != _savedSeen) { _savedSeen = CrewStats.Saved; _savedUntil = now + 2f; }

            if (_options.AutoCrew && rider && now >= _nextAutoBrace) { _nextAutoBrace = now + 1f; intent.Jump = true; }
            if (_options.AutoCrew && !IsDriver && InSeat && now >= _nextAutoCall) { _nextAutoCall = now + 4f; intent.Call = true; }

            if (rider)
            {
                if (now < _savedUntil) ContextHints.Offer(PlayerBridge.BraceLabel, SavedVerb);
                else if (now < _bracingUntil) ContextHints.Offer(PlayerBridge.BraceLabel, BracingVerb);
                else if (speed > cfg.HintSpeed)
                {
                    if (now >= _braceReadyAt) ContextHints.Offer(PlayerBridge.BraceLabel, BraceVerb);
                    ContextHints.Offer(PlayerBridge.CallLabel, ShoutVerb);
                }

                if (intent.Jump && now >= _braceReadyAt)
                {
                    _braceReadyAt = now + cfg.BraceCooldown;
                    _bracingUntil = now + cfg.BraceSeconds;
                    ServerBrace();
                }
            }

            if (intent.Call && now >= _callReadyAt)
            {
                _callReadyAt = now + cfg.CallCooldown;
                ServerCall();
            }
        }

        [ServerRpc]
        private void ServerBrace()
        {
            CrewConfig cfg = CrewConfig.Active;
            if (!InSeat || IsDriver || _vehicle.Value == null || Time.time < _serverBraceReadyAt) return;
            _serverBraceReadyAt = Time.time + cfg.BraceCooldown - 0.25f; // slack for jitter
            for (int i = 0; i < NetworkedCrate.All.Count; i++)
                if (NetworkedCrate.All[i] != null && NetworkedCrate.All[i].Car == _vehicle.Value) NetworkedCrate.All[i].Crate.GrantBrace(cfg.BraceDamageScale, cfg.BraceSeconds);
            Debug.Log("[BRACE] host: connection " + Owner.ClientId + " braces the cargo");
            ObserversCrewCue((byte)CrewCueKind.Brace);
        }

        [ServerRpc]
        private void ServerCall()
        {
            if (Time.time < _serverCallReadyAt) return;
            _serverCallReadyAt = Time.time + CrewConfig.Active.CallCooldown - 0.25f;
            CrewCueKind kind = IsDriver ? CrewCueKind.Horn : CrewCueKind.Shout;
            Debug.Log("[CALL] host: connection " + Owner.ClientId + " " + kind);
            ObserversCrewCue((byte)kind);
        }

        [ObserversRpc]
        private void ObserversCrewCue(byte cue)
        {
            var kind = (CrewCueKind)cue;
            if (kind == CrewCueKind.Brace) CrewStats.Braces++;
            else CrewStats.Calls++;
            var support = GetComponent<NetworkedSupport>(); // a one-off cue, not a per-frame path
            if (support != null && kind != CrewCueKind.Horn) support.Gesture(kind == CrewCueKind.Brace ? "Flinch" : "Point", false); // not counted: the smoke run reads Flinches as damage reactions
            CrewEvents.Cue.Raise(new CrewCue(kind, transform.position));
        }
    }
}
