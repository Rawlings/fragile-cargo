using UnityEngine;

namespace FragileCargo.Networking
{
    /// <summary>Ragdoll glue on <see cref="NetworkedPlayer"/> (a partial in its own file so the many hands on the main file stay clear of it).</summary>
    public sealed partial class NetworkedPlayer
    {
        private NetworkedRagdoll _ragdoll;

        private void RagdollAwake() { _ragdoll = GetComponent<NetworkedRagdoll>(); }

        /// <summary>True while this player is limp (or the host believes so): it cannot walk, enter the car or place planks.</summary>
        public bool Ragdolled => _ragdoll != null && _ragdoll.IsRagdolled;

        internal bool Grounded => _cc != null && _cc.enabled && _cc.isGrounded;
        internal Transform Platform => _platform;
        internal Vector3 ServerPosition => _serverPos;
        internal Vector3 RemoteTarget => _targetPos;
        internal Transform GraphicsRoot => _graphics;
        internal float Yaw => _yaw;

        /// <summary>Every machine, when the ragdoll starts: the owner hands its body to the physics.</summary>
        internal void RagdollBegin()
        {
            _platform = null;
            _horizontal = Vector3.zero;
            _vy = 0f;
            _animSpeed = 0f;
            if (IsOwner && _cc != null && _cc.enabled) SetCapsule(false);
        }

        /// <summary>Every machine, when the ragdoll ends: stand up at <paramref name="position"/> facing <paramref name="yaw"/>.</summary>
        internal void RagdollEnd(Vector3 position, float yaw)
        {
            _yaw = yaw;
            _targetYaw = yaw;
            _targetPos = position;
            _vy = 0f;
            _horizontal = Vector3.zero;
            if (IsOwner && IsClientStarted)
            {
                transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
                SetCapsule(!InSeat);
                _graceUntil = Time.time + 1f;
                if (_view != null) _view.CharacterYaw = yaw;
            }
            else transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
        }

        /// <summary>Host: accept the stand-up position as the player's authoritative one.</summary>
        internal void ServerRagdollEnd(Vector3 position)
        {
            _serverPos = position;
            _lastPoseTime = Time.time;
            _graceUntil = Time.time + 1.5f;
            if (!IsClientStarted) transform.position = position;
        }

        /// <summary>Owner, every frame while limp: the pelvis position is the pose the host and others get.</summary>
        private bool RagdollOwnerTick(float now)
        {
            if (!Ragdolled) return false;
            if (_ragdoll.Active && now >= _nextPose)
            {
                _nextPose = now + PoseInterval;
                ServerPose(transform.position, _yaw, 0f);
            }

            return true;
        }
    }
}
