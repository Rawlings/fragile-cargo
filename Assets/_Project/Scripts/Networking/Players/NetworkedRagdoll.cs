using System.Collections.Generic;
using FragileCargo.Core.Events;
using FishNet.Object;
using UnityEngine;

namespace FragileCargo.Networking
{
    /// <summary>Static entry point for hazards that live on the host: <c>Ragdoll.Hit(player, impulse)</c>.</summary>
    public static class Ragdoll
    {
        /// <summary>Host only. Knocks <paramref name="player"/> over with a velocity change of <paramref name="impulse"/> (m/s). False if refused (cooldown, driving, already limp, not host).</summary>
        public static bool Hit(NetworkedPlayer player, Vector3 impulse, RagdollCause cause = RagdollCause.Other)
        {
            if (player == null) return false;
            var r = player.GetComponent<NetworkedRagdoll>();
            return r != null && r.ServerTrigger(impulse, Vector3.zero, cause);
        }
    }

    /// <summary>
    /// Slapstick ragdoll for a <see cref="NetworkedPlayer"/>. The owner DETECTS (a heavy body hits it, a long fall, a jerking platform, the flop key), asks the host,
    /// the host validates (cooldown, not driving, clamped impulse) and tells everyone ONE small message: start position, velocity, impulse, seed. Every machine then runs
    /// the same limb physics locally (<see cref="RagdollCharacter"/>), visual only on remote peers; the owner's capsule follows the pelvis and its pose message
    /// (the pelvis only) is what the host and the others get. The owner asks for the stand-up once calm; the host broadcasts it. Never predicted.
    /// </summary>
    [RequireComponent(typeof(NetworkedPlayer))]
    public sealed class NetworkedRagdoll : NetworkBehaviour
    {
        [global::UnityEngine.RuntimeInitializeOnLoadMethod(global::UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_all.Clear();
            s_subscribed = default;
        }

        [SerializeField] private RagdollConfig _config;

        private const float SampleInterval = 0.1f;
        private static readonly Collider[] s_cols = new Collider[24];
        private static readonly RaycastHit[] s_hits = new RaycastHit[16];
        private static readonly List<NetworkedRagdoll> s_all = new List<NetworkedRagdoll>();
        private static bool s_subscribed;

        private NetworkedPlayer _player;
        private Animator _anim;
        private readonly Dictionary<Transform, RagdollCharacter> _rigs = new Dictionary<Transform, RagdollCharacter>();
        private RagdollCharacter _rig;
        private Transform _model, _modelParent;
        private Vector3 _modelPos, _modelScale;
        private Quaternion _modelRot;
        private Vector3[] _pausedVel, _pausedAng;
        private LaunchOptions _options;

        // state
        private float _activeSince, _cooldownUntil;
        private bool _getUpAsked;
        private RagdollCause _cause;
        private Vector3 _lastImpulse;

        // host bookkeeping
        private bool _srvActive;
        private float _srvSince, _srvCooldownUntil;

        // owner detection
        private float _requestDebounce, _nextSample, _sampleTime, _onFootSince = -1f, _peakY, _ignoreFallUntil;
        private Vector3 _samplePos, _velocity, _platVel;
        private bool _wasGrounded, _autoDone, _prewarmed;
        private Transform _platform;
        private Rigidbody _platBody;
        private int _debugHits;

        public RagdollConfig Config => _config;

        /// <summary>This machine is simulating the limp body.</summary>
        public bool Active { get; private set; }

        /// <summary>Limp, as far as this machine (or the host) knows.</summary>
        public bool IsRagdolled => Active || _srvActive;

        public int Started { get; private set; }
        public int Recovered { get; private set; }

        private void Awake()
        {
            _player = GetComponent<NetworkedPlayer>();
            _options = LaunchOptions.Parse(System.Environment.GetCommandLineArgs());
            if (_config == null) _config = ScriptableObject.CreateInstance<RagdollConfig>();
        }

        private void OnDestroy()
        {
            if (_model != null && _model.parent == null) Destroy(_model.gameObject);
        }

        public override void OnStartServer()
        {
            if (!s_all.Contains(this)) s_all.Add(this);
            if (!s_subscribed) { s_subscribed = true; RagdollEvents.HitRequested.Subscribe(OnHitRequested); }
        }

        public override void OnStopServer()
        {
            s_all.Remove(this);
            if (s_all.Count == 0 && s_subscribed) { s_subscribed = false; RagdollEvents.HitRequested.Unsubscribe(OnHitRequested); }
        }

        public override void OnStartClient()
        {
            if (PredictionManager != null) { PredictionManager.OnPreReconcile += OnPreReconcile; PredictionManager.OnPostReconcile += OnPostReconcile; }
        }

        public override void OnStopClient()
        {
            if (PredictionManager != null) { PredictionManager.OnPreReconcile -= OnPreReconcile; PredictionManager.OnPostReconcile -= OnPostReconcile; }
            if (Active) EndLocal(transform.position, transform.eulerAngles.y);
        }

        // ---------------------------------------------------------------- host

        private static void OnHitRequested(RagdollHitRequest r)
        {
            foreach (NetworkedRagdoll target in s_all)
            {
                if (target == null || !target.IsServerStarted) continue;
                Vector3 d = target._player.ServerPosition + Vector3.up - r.Position;
                float dist = d.magnitude;
                if (dist > r.Radius) continue;
                Vector3 dir = (d.sqrMagnitude > 1e-4f ? d.normalized : Vector3.up) + Vector3.up * 0.6f;
                target.ServerTrigger(dir.normalized * (r.Impulse * (1f - dist / Mathf.Max(0.01f, r.Radius))), Vector3.zero, r.Cause);
            }
        }

        /// <summary>Host: validates and broadcasts a knock-over.</summary>
        public bool ServerTrigger(Vector3 impulse, Vector3 velocity, RagdollCause cause)
        {
            if (!IsServerStarted || _srvActive || Time.time < _srvCooldownUntil || _player.Driving) return false;
            if (float.IsNaN(impulse.x + impulse.y + impulse.z + velocity.x + velocity.y + velocity.z)) return false;
            impulse = Vector3.ClampMagnitude(impulse, _config.MaxImpulse);
            velocity = Vector3.ClampMagnitude(velocity, 40f);
            _srvActive = true;
            _srvSince = Time.time;
            _player.RagdollBegin();
            Vector3 start = _player.ServerPosition;
            int seed = (ObjectId * 7919) ^ (int)(Time.time * 1000f);
            Debug.Log("[RAGDOLL] hit " + name + " cause=" + cause + " impulse=" + impulse.ToString("F1") + " vel=" + velocity.ToString("F1") + " at " + start.ToString("F1") + " (host)");
            ObserversBegin(start, velocity, impulse, _player.Yaw, seed, (byte)cause);
            return true;
        }

        [ServerRpc]
        private void ServerRequest(Vector3 impulse, Vector3 velocity, byte cause)
        {
            ServerTrigger(impulse, velocity, (RagdollCause)cause);
        }

        [ServerRpc]
        private void ServerGetUp(Vector3 position, float yaw)
        {
            if (!_srvActive) return;
            if (Time.time - _srvSince < _config.StunTime * 0.6f) return;
            if (float.IsNaN(position.x + position.y + position.z) || (position - _player.ServerPosition).magnitude > 80f) position = _player.ServerPosition;
            ServerFinish(position, yaw);
        }

        private void ServerFinish(Vector3 position, float yaw)
        {
            _srvActive = false;
            _srvCooldownUntil = Time.time + _config.Cooldown;
            _player.ServerRagdollEnd(position);
            Debug.Log("[RAGDOLL] get up " + name + " after " + (Time.time - _srvSince).ToString("F1") + " s at " + position.ToString("F1") + " (host)");
            ObserversGetUp(position, yaw);
        }

        // ---------------------------------------------------------------- everyone

        [ObserversRpc]
        private void ObserversBegin(Vector3 start, Vector3 velocity, Vector3 impulse, float yaw, int seed, byte cause)
        {
            BeginLocal(start, velocity, impulse, yaw, seed, (RagdollCause)cause);
        }

        [ObserversRpc]
        private void ObserversGetUp(Vector3 position, float yaw)
        {
            EndLocal(position, yaw);
        }

        private Animator FindAnimator()
        {
            Transform g = _player.GraphicsRoot;
            return g != null ? g.GetComponentInChildren<Animator>(false) : null;
        }

        private RagdollCharacter EnsureRig(Animator anim)
        {
            if (anim == null) return null;
            if (_rigs.TryGetValue(anim.transform, out RagdollCharacter rig)) return rig;
            rig = RagdollCharacter.TryBuild(anim.transform, _config);
            _rigs[anim.transform] = rig; // null is remembered too: do not retry every hit
            if (rig == null) Debug.LogWarning("[RAGDOLL] skeleton of " + anim.name + " not recognised: stun without limbs");
            else Debug.Log("[RAGDOLL] built rig for " + anim.name + " (" + rig.PartCount + " bodies)");
            return rig;
        }

        private void BeginLocal(Vector3 start, Vector3 velocity, Vector3 impulse, float yaw, int seed, RagdollCause cause)
        {
            if (Active) return;
            Active = true;
            Started++;
            _activeSince = Time.time;
            _getUpAsked = false;
            _cause = cause;
            _lastImpulse = impulse;
            _player.RagdollBegin();
            transform.SetPositionAndRotation(start, Quaternion.Euler(0f, yaw, 0f));
            _anim = FindAnimator();
            _rig = EnsureRig(_anim);
            if (_rig != null)
            {
                _model = _rig.Model;
                _modelParent = _model.parent;
                _modelPos = _model.localPosition;
                _modelRot = _model.localRotation;
                _modelScale = _model.localScale;
                _anim.enabled = false;
                _model.SetParent(null, true);
                _rig.Activate(velocity, impulse * _config.ImpulseMultiplier, seed, _config);
                if (_pausedVel == null || _pausedVel.Length < _rig.PartCount) { _pausedVel = new Vector3[_rig.PartCount]; _pausedAng = new Vector3[_rig.PartCount]; }
            }

            var notice = new RagdollNotice(OwnerId, IsOwner, start, impulse, cause);
            RagdollEvents.PlayerRagdolled.Raise(notice);
            float strength = Mathf.Clamp01(impulse.magnitude / 10f * _config.BoingPer10);
            if (strength > 0.02f) RagdollEvents.Boing.Raise(new RagdollBoing(start, strength));
            Debug.Log("[RAGDOLL] hit " + name + " cause=" + cause + " impulse=" + impulse.magnitude.ToString("F1") + " owner=" + IsOwner + " server=" + IsServerStarted + " limbs=" + (_rig != null ? _rig.PartCount : 0));
        }

        private void EndLocal(Vector3 position, float yaw)
        {
            if (!Active) return;
            Active = false;
            Recovered++;
            _cooldownUntil = Time.time + _config.Cooldown;
            _ignoreFallUntil = Time.time + 1f;
            _player.RagdollEnd(position, yaw);
            if (_rig != null)
            {
                _rig.Deactivate(_config.GetUpBlend);
                _model.SetParent(_modelParent, false);
                _model.SetLocalPositionAndRotation(_modelPos, _modelRot);
                _model.localScale = _modelScale;
                _anim.enabled = true;
                _anim.Update(0f);
            }

            RagdollEvents.PlayerRecovered.Raise(new RagdollNotice(OwnerId, IsOwner, position, _lastImpulse, _cause));
            Debug.Log("[RAGDOLL] get up " + name + " after " + (Time.time - _activeSince).ToString("F1") + " s owner=" + IsOwner);
        }

        private void OnPreReconcile(uint clientTick, uint serverTick)
        {
            if (Active && _rig != null) _rig.Pause(true, _pausedVel, _pausedAng);
        }

        private void OnPostReconcile(uint clientTick, uint serverTick)
        {
            if (Active && _rig != null) _rig.Pause(false, _pausedVel, _pausedAng);
        }

        // ---------------------------------------------------------------- update

        private void Update()
        {
            if (IsServerStarted && _srvActive && Time.time - _srvSince > _config.MaxStunTime + 3f)
            {
                Debug.Log("[RAGDOLL] host forced a stand-up (owner never asked)");
                ServerFinish(_player.ServerPosition, _player.Yaw);
            }

            if (!IsClientStarted) return;
            if (Active)
            {
                ActiveUpdate();
                return;
            }

            if (IsOwner) OwnerDetect();
        }

        private void LateUpdate()
        {
            if (_rig != null && !Active && _rig.Blending) _rig.BlendTick(Time.deltaTime);
        }

        private void ActiveUpdate()
        {
            if (_rig == null)
            {
                // no limbs (skeleton unknown): just wait out the stun
                if (IsOwner && !_getUpAsked && Time.time - _activeSince >= _config.StunTime) AskGetUp(transform.position, _player.Yaw);
                return;
            }

            Vector3 pelvis = _rig.Pelvis.position;
            transform.position = pelvis;
            if (!IsOwner)
            {
                Vector3 d = _player.RemoteTarget - pelvis;
                float dist = d.magnitude;
                if (dist > _config.RemoteSnapDistance * 2.4f) _rig.Teleport(d);
                else if (dist > _config.RemoteSnapDistance) _rig.Pelvis.AddForce(d * 4f, ForceMode.Acceleration);
                return;
            }

            float t = Time.time - _activeSince;
            if (!_getUpAsked && t >= _config.StunTime && (_rig.PelvisSpeed < _config.SettleSpeed || t >= _config.MaxStunTime))
            {
                Vector3 ground = GroundBelow(pelvis);
                AskGetUp(ground, _rig.FacingYaw(_player.Yaw));
            }
        }

        private void AskGetUp(Vector3 position, float yaw)
        {
            _getUpAsked = true;
            ServerGetUp(position, yaw);
        }

        private Vector3 GroundBelow(Vector3 p)
        {
            int n = Physics.RaycastNonAlloc(p + Vector3.up * 0.8f, Vector3.down, s_hits, 6f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            Vector3 point = p;
            for (int i = 0; i < n; i++)
            {
                RaycastHit h = s_hits[i];
                if (_rig != null && _rig.Owns(h.collider)) continue;
                if (h.collider.transform.IsChildOf(transform)) continue;
                if (h.distance < best) { best = h.distance; point = h.point + Vector3.up * 0.05f; }
            }

            return point;
        }

        // ---------------------------------------------------------------- owner detection

        private void OwnerDetect()
        {
            float now = Time.time;
            if (_player.Driving) { _onFootSince = -1f; _wasGrounded = true; return; }
            if (_onFootSince < 0f) { _onFootSince = now; _samplePos = transform.position; _sampleTime = now; _ignoreFallUntil = now + 2f; }

            if (!_prewarmed && now - _onFootSince > 1f)
            {
                _prewarmed = true;
                EnsureRig(FindAnimator());
            }

            bool cooling = now < _cooldownUntil || now < _requestDebounce;

            // deliberate flop and the scripted test hook
            bool flop = PlayerBridge.Intent.Flop;
            if (!_autoDone && _options.AutoRagdollSeconds > 0f && now - _onFootSince >= _options.AutoRagdollSeconds) { _autoDone = true; flop = true; }
            if (flop && !cooling && !_player.Ragdolled)
            {
                Vector3 fwd = Quaternion.Euler(0f, _player.Yaw, 0f) * Vector3.forward;
                Request(fwd * _config.FlopHop + Vector3.up * _config.FlopUp, _velocity, RagdollCause.Manual);
                return;
            }

            if (now < _nextSample) return;
            float dt = Mathf.Max(0.02f, now - _sampleTime);
            _nextSample = now + SampleInterval;
            _sampleTime = now;
            Vector3 pos = transform.position;
            _velocity = Vector3.ClampMagnitude((pos - _samplePos) / dt, 40f);
            _samplePos = pos;
            if (cooling || _player.Ragdolled) return;

            bool grounded = _player.Grounded;

            // a long fall
            if (grounded) { if (!_wasGrounded && now > _ignoreFallUntil && _peakY - pos.y >= _config.FallHeight) { _wasGrounded = true; Request(new Vector3(_velocity.x, 0f, _velocity.z) * 0.3f, new Vector3(_velocity.x, -2f, _velocity.z), RagdollCause.Fall); return; } _peakY = pos.y; }
            else if (pos.y > _peakY) _peakY = pos.y;
            _wasGrounded = grounded;

            // a jerking platform under our feet
            Transform plat = grounded ? _player.Platform : null;
            if (plat != _platform) { _platform = plat; _platBody = plat != null ? plat.GetComponent<Rigidbody>() : null; _platVel = _platBody != null ? _platBody.linearVelocity : Vector3.zero; }
            else if (_platBody != null)
            {
                Vector3 v = _platBody.linearVelocity;
                Vector3 a = (v - _platVel) / dt;
                _platVel = v;
                Vector3 flat = new Vector3(a.x, 0f, a.z);
                if (flat.magnitude > _config.JerkAccel || Mathf.Abs(a.y) > _config.JerkAccel * 2.5f)
                {
                    Request((-flat * 0.3f + Vector3.up * Mathf.Clamp(a.y * 0.12f, 0f, 6f)), _velocity, RagdollCause.Jerk);
                    return;
                }
            }

            // a heavy body running into us
            Vector3 centre = pos + Vector3.up * 0.9f;
            int n = Physics.OverlapCapsuleNonAlloc(pos + Vector3.up * 0.35f, pos + Vector3.up * 1.4f, 0.8f, s_cols, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                Collider c = s_cols[i];
                Rigidbody rb = c.attachedRigidbody;
                if (rb == null || rb.isKinematic || rb.mass < _config.HitMinMass || c.transform.IsChildOf(transform) || rb.transform == _player.Platform) continue;
                Vector3 rel = rb.GetPointVelocity(centre) - _velocity;
                Vector3 toPlayer = centre - rb.worldCenterOfMass;
                if (toPlayer.sqrMagnitude < 1e-4f) continue;
                float closing = Vector3.Dot(rel, toPlayer.normalized);
                // the BODY has to be moving at you: a person running into a parked bus or trailer is not run over
                if (closing < _config.HitSpeed || Vector3.Dot(rb.GetPointVelocity(centre), toPlayer.normalized) < _config.HitSpeed * 0.6f) continue;
                Request(rel * 0.8f + Vector3.up * _config.HitUpBias, _velocity, RagdollCause.Vehicle);
                return;
            }
        }

        private void Request(Vector3 impulse, Vector3 velocity, RagdollCause cause)
        {
            _requestDebounce = Time.time + 0.5f; // do not ask twice while the answer is on its way
            if (_debugHits++ < 8) Debug.Log("[RAGDOLL] request " + cause + " impulse=" + impulse.ToString("F1"));
            ServerRequest(impulse, velocity, (byte)cause);
        }
    }
}
