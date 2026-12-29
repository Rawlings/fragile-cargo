using FishNet.Object;
using FishNet.Object.Synchronizing;
using FragileCargo.Core.Events;
using FragileCargo.Core.Level;
using FragileCargo.Core.UI;
using UnityEngine;

namespace FragileCargo.Networking
{
    /// <summary>
    /// D-raft-7: the sweep oars. On foot on the raft, E at an oar takes it (host decides, one per oar); WASD then pushes the raft that way across the river
    /// (camera-relative, only the cross-river part counts); E lets go. The owner sends intent only; <see cref="NetworkedBarge"/> sums it on the host.
    /// </summary>
    public sealed partial class NetworkedPlayer
    {
        private const string TakeVerb = "Take the sweep oar", OarTarget = "steer the raft", PoleKeys = "W A S D", PoleVerb = "Pole the raft across", LetGoVerb = "Let go";
        private const float OarSendInterval = 0.1f;

        /// <summary>0 = none, otherwise 1 + the oar station. Host-owned.</summary>
        private readonly SyncVar<int> _oar = new SyncVar<int>();
        private float _oarInput, _oarInputUntil;           // host
        private float _nextOarSend, _nextAutoOar;          // owner
        private bool _autoOarWorking, _autoOarPlaced;      // smoke only
        private int _autoStation;
        private bool _wasManning;
        private OarPrompt _oarPrompt;

        public bool ManningOar => _oar.Value > 0;

        private static NetworkedBarge Raft => NetworkedBarge.All.Count > 0 ? NetworkedBarge.All[0] : null;

        private static Vector3 StationWorld(NetworkedBarge raft, int i)
        {
            Vector2 s = RaftHazards.Station(i);
            return raft.transform.TransformPoint(new Vector3(s.x, raft.Barge.Config.Size.y * 0.5f + 0.03f, s.y));
        }

        /// <summary>Where the player at an oar stands and faces (outboard, at the post).</summary>
        private bool OarPose(out Vector3 position, out float yaw)
        {
            position = default;
            yaw = 0f;
            NetworkedBarge raft = Raft;
            if (raft == null || !ManningOar) return false;
            int i = _oar.Value - 1;
            position = StationWorld(raft, i);
            Vector3 outboard = raft.transform.TransformDirection(new Vector3(Mathf.Sign(RaftHazards.Station(i).x), 0f, 0f));
            yaw = Mathf.Atan2(outboard.x, outboard.z) * Mathf.Rad2Deg;
            return true;
        }

        private void OarStartClient()
        {
            _oarPrompt = new OarPrompt();
            InteractionPrompts.Register(_oarPrompt);
        }

        private void OarStopClient() => InteractionPrompts.Unregister(_oarPrompt);

        /// <summary>Owner, every frame. True while at an oar (the walking code is skipped).</summary>
        private bool OarOwnerTick(ref PlayerIntent intent, float now)
        {
            NetworkedBarge raft = Raft;
            if (!IsServerStarted)
            {
                int manned = 0;
                for (int i = 0; i < All.Count; i++) if (All[i] != null && All[i].ManningOar) manned |= 1 << (All[i]._oar.Value - 1);
                RiverEvents.OarsManned = manned;
            }

            if (_oarPrompt != null) _oarPrompt.Active = false;
            if (raft == null) return false;
            if (_options.AutoOar) AutoOar(raft, now);

            if (OarPose(out Vector3 at, out float yaw))
            {
                _wasManning = true;
                SetCapsule(false);
                _platform = null;
                _vy = 0f;
                _horizontal = Vector3.zero;
                _yaw = yaw;
                _animSpeed = 0f;
                transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
                float push = (Quaternion.Euler(0f, intent.CameraYaw, 0f) * new Vector3(intent.Move.x, 0f, intent.Move.y)).z;
                float input = Mathf.Abs(push) > 0.35f ? Mathf.Sign(push) : 0f;
                if (_options.AutoOar) input = RaftHazards.Dodge(raft.transform.position, raft.Barge.Config.Size.x * 0.5f, raft.Barge.Config.Size.z * 0.5f);
                if (now >= _nextOarSend) { _nextOarSend = now + OarSendInterval; ServerOar(input); }
                ContextHints.Offer(PoleKeys, PoleVerb);
                ContextHints.Offer(PlayerBridge.InteractLabel, LetGoVerb);
                if (intent.Interact) ServerLeaveOar();
                if (now >= _nextPose) { _nextPose = now + PoseInterval; ServerPose(at, yaw, 0f); }
                return true;
            }

            if (_wasManning)
            {
                _wasManning = false;
                SetCapsule(!InSeat);
            }

            if (InSeat || _carrying.Value || _hoverSeat >= 0 || raft.Barge.Docked) return false;
            float reach = raft.Barge.Config.OarReach;
            for (int i = 0; i < RaftHazards.StationCount; i++)
            {
                Vector3 p = StationWorld(raft, i);
                if ((p - transform.position).sqrMagnitude > reach * reach || OarTaken(i)) continue;
                _oarPrompt.Active = true;
                _oarPrompt.Position = p + Vector3.up * 1.7f;
                if (intent.Interact) { intent.Interact = false; ServerTakeOar(i); }
                break;
            }

            return false;
        }

        /// <summary>Smoke only (-autooar): under way, stand up, take the first oar and dodge; past the last jam, go back to the wheel.</summary>
        private void AutoOar(NetworkedBarge raft, float now)
        {
            if (now < _nextAutoOar || (IsDriver && All.Count > 1)) return;
            Vector3 r = raft.transform.position;
            bool lone = All.Count == 1;
            bool work = !raft.Barge.Moored && !raft.Barge.Docked && r.x < 112f;
            _autoOarWorking = work;
            if (work && !ManningOar)
            {
                _nextAutoOar = now + 0.7f;
                if (InSeat) { ServerStand(); _autoOarPlaced = false; return; }
                if (!_autoOarPlaced) _autoStation = NearestStation(raft);
                Vector3 station = StationWorld(raft, _autoStation);
                bool first = !_autoOarPlaced;
                _autoOarPlaced = true;
                PlaceOwner(station);
                ServerPose(transform.position, _yaw, 0f);
                if (first) _nextAutoOar = now + 1.5f; // leave the take prompt up long enough to see it
                else ServerTakeOar(_autoStation);
            }
            else if (!work && lone && !raft.Barge.Moored)
            {
                _nextAutoOar = now + 0.7f;
                if (ManningOar) { ServerLeaveOar(); return; }
                if (InSeat || _vehicle.Value == null) return;
                PlaceOwner(StandPoint(0));
                ServerPose(transform.position, _yaw, 0f);
                ServerSit(0);
            }
        }

        private int NearestStation(NetworkedBarge raft)
        {
            int best = 0;
            for (int i = 1; i < RaftHazards.StationCount; i++)
                if ((StationWorld(raft, i) - transform.position).sqrMagnitude < (StationWorld(raft, best) - transform.position).sqrMagnitude) best = i;
            return best;
        }

        private static bool OarTaken(int station)
        {
            for (int i = 0; i < All.Count; i++)
                if (All[i] != null && All[i]._oar.Value == station + 1) return true;
            return false;
        }

        [ServerRpc]
        private void ServerTakeOar(int station)
        {
            NetworkedBarge raft = Raft;
            if (raft == null || raft.Barge.Docked || InSeat || ManningOar || station < 0 || station >= RaftHazards.StationCount) return;
            foreach (NetworkedPlayer p in ServerAll) if (p != null && p._oar.Value == station + 1) return;
            float slack = raft.Barge.Config.OarReach + 1.5f; // pose lag on a moving deck
            if ((_serverPos - StationWorld(raft, station)).sqrMagnitude > slack * slack) return;
            _oar.Value = station + 1;
            _oarInput = 0f;
            Debug.Log("[OAR] host: connection " + Owner.ClientId + " takes oar " + station);
        }

        [ServerRpc]
        private void ServerOar(float input)
        {
            if (!ManningOar || float.IsNaN(input)) return;
            _oarInput = Mathf.Clamp(input, -1f, 1f);
            _oarInputUntil = Time.time + 0.4f;
        }

        [ServerRpc]
        private void ServerLeaveOar() => _oar.Value = 0;

        /// <summary>Host: the summed push of everyone at an oar (and how many are pushing). Frees oars on docking, sitting or falling over.</summary>
        internal static float ServerOarInput(out int pushers)
        {
            float sum = 0f;
            pushers = 0;
            int manned = 0;
            NetworkedBarge raft = Raft;
            foreach (NetworkedPlayer p in ServerAll)
            {
                if (p == null || !p.ManningOar) continue;
                if (raft == null || raft.Barge.Docked || p.InSeat || p.Ragdolled) { p._oar.Value = 0; continue; }
                manned |= 1 << (p._oar.Value - 1);
                if (Time.time >= p._oarInputUntil || p._oarInput == 0f) continue;
                sum += p._oarInput;
                pushers++;
            }

            RiverEvents.OarsManned = manned;
            return sum;
        }

        private sealed class OarPrompt : IInteractionPrompt
        {
            public bool Active;
            public Vector3 Position;
            public bool PromptActive => Active;
            public Vector3 PromptPosition => Position;
            public string PromptKey => PlayerBridge.InteractLabel;
            public string PromptVerb => TakeVerb;
            public string PromptTarget => OarTarget;
        }
    }
}
