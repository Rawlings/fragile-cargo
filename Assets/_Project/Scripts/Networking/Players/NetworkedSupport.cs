using System;
using FragileCargo.Core.Events;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;

namespace FragileCargo.Networking
{
    /// <summary>
    /// A support player (everyone after the driver). They ride on the driver's car in a seat and, for now, have one action: ask the host to
    /// lay a plank ahead of the car. Nothing about the seat is simulated or sent: every machine already knows where the car is, so each
    /// places the rider locally each frame. The host derives everything that matters (the aim point) from the car, not from the rider.
    /// </summary>
    public sealed class NetworkedSupport : NetworkBehaviour, FragileCargo.Core.IRiderIdentity, FragileCargo.Core.ISeatSlot
    {
        [global::UnityEngine.RuntimeInitializeOnLoadMethod(global::UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Local = default;
            LocalReady = null;
        }

        [Tooltip("Seat positions in the car's local space, one per support player (cycled if there are more riders).")]
        [SerializeField] private Vector3[] _seats =
        {
            new Vector3(0.45f, -0.08f, 1.10f), new Vector3(-0.59f, -0.10f, 0.0f), new Vector3(0.75f, -0.10f, -1.3f),
        };

        [Tooltip("Optional rider looks (children of Graphics); the one matching the seat is shown, the rest hidden. Feet at each look's origin.")]
        [SerializeField] private GameObject[] _looks;

        private readonly SyncVar<NetworkObject> _car = new SyncVar<NetworkObject>();
        private readonly SyncVar<int> _seat = new SyncVar<int>();
        private Transform _follow;
        private bool _announced;
        private bool _onFoot; // the same object is also a NetworkedPlayer: it walks, so nothing seats it on the car until it sits in a seat itself
        private NetworkedPlayer _player;

        /// <summary>The support player this machine controls (null on a driver, or before spawn).</summary>
        public static NetworkedSupport Local { get; private set; }

        /// <summary>Raised on the owning machine once it knows which car it rides (smoke runs watch this).</summary>
        internal static event Action<NetworkedSupport> LocalReady;

        public NetworkedVehicle Car => _car.Value != null ? _car.Value.GetComponent<NetworkedVehicle>() : null;
        public int Seat => _seat.Value;
        int FragileCargo.Core.IRiderIdentity.RiderIndex => _seat.Value;
        /// <summary>Bus seat slot (BusSeatLayout): on-foot players use the driver's seat when they enter the car; riders take the front passenger, second-row and rear benches in turn.</summary>
        int FragileCargo.Core.ISeatSlot.SeatSlot => _onFoot ? Mathf.Max(0, _player != null ? _player.SeatIndex : 0) : 1 + Mathf.Abs(_seat.Value) % (FragileCargo.Core.BusSeatLayout.Count - 1);

        /// <summary>Gestures actually played on this machine (0 without animated looks); the smoke run reports them.</summary>
        public int Flinches { get; private set; }

        public int Cheers { get; private set; }

        /// <summary>Damage events that arrived while the replicated seat state had this rider sitting (only those may flinch); the smoke run reports them.</summary>
        public int SeatedHits { get; private set; }

        public bool Animated => _looks != null && _looks.Length > 0;

        /// <summary>True if this machine's support player rides <paramref name="car"/>.</summary>
        public static bool RidesLocally(NetworkObject car) => Local != null && car != null && Local._car.Value == car;

        private void Awake()
        {
            _player = GetComponent<NetworkedPlayer>();
            _onFoot = _player != null;
            _car.OnChange += (prev, next, asServer) => OnCarChanged();
            _seat.OnChange += (prev, next, asServer) => ShowLook();
        }

        /// <summary>Host only: which of the rider looks this player wears (players with their own car use a look no rider seat shows).</summary>
        public void ServerSetLook(int look)
        {
            _seat.Value = look;
            ShowLook();
        }

        /// <summary>Host only: seat this rider on a car.</summary>
        public void ServerAssign(NetworkObject car, int seat)
        {
            _seat.Value = seat;
            _car.Value = car;
            ShowLook();
            OnCarChanged();
        }

        public override void OnStartClient()
        {
            if (IsOwner) Local = this;
            CargoEvents.LocalCrateIntegrity.Subscribe(OnIntegrity);
            RunEvents.Finished.Subscribe(OnFinished);
            ShowLook();
            OnCarChanged();
        }

        public override void OnStopClient()
        {
            if (Local == this) Local = null;
            CargoEvents.LocalCrateIntegrity.Unsubscribe(OnIntegrity);
            RunEvents.Finished.Unsubscribe(OnFinished);
        }

        // Every machine mirrors the same crate damage events and the same verdict, so every rider reacts the same way everywhere.
        private void OnIntegrity(CargoIntegrity value)
        {
            // hand-to-head facepalm only for a rider sitting still on a seat, and not more than once every 6 s: an on-foot player walking, carrying or building must never pop into it
            if (value.Damage <= 0f) return;
            if (!_onFoot || _player.InSeat) SeatedHits++;
            if (Time.unscaledTime < _nextFlinch) return;
            bool seated = false;
            if (_looks != null)
                foreach (GameObject look in _looks)
                {
                    if (look == null || !look.activeInHierarchy) continue;
                    var a = look.GetComponentInChildren<Animator>();
                    if (a != null && a.runtimeAnimatorController != null && a.GetBool("Seated")) { seated = true; break; }
                }
            if (!seated) return;
            _nextFlinch = Time.unscaledTime + 6f;
            Gesture("Flinch");
        }

        private float _nextFlinch;

        private void OnFinished(RunResult result)
        {
            if (result.Delivered) Gesture("Cheer");
        }

        /// <summary>Plays a one-shot trigger ("Point", "Cheer") on whichever rider look is showing; a no-op without animators.</summary>
        public void Gesture(string trigger, bool count = true)
        {
            if (_looks == null) return;
            bool played = false;
            foreach (GameObject look in _looks)
            {
                if (look == null || !look.activeInHierarchy) continue;
                var animator = look.GetComponentInChildren<Animator>();
                if (animator == null || animator.runtimeAnimatorController == null) continue;
                animator.SetTrigger(trigger);
                played = true;
            }

            if (!played || !count) return;
            if (trigger == "Flinch") Flinches++;
            else if (trigger == "Cheer") Cheers++;
        }

        private void OnDestroy()
        {
            // OnStopClient may not run if the object goes away with the scene; the channels are static, so never leave a dead listener behind.
            CargoEvents.LocalCrateIntegrity.Unsubscribe(OnIntegrity);
            RunEvents.Finished.Unsubscribe(OnFinished);
        }

        private void ShowLook()
        {
            if (_looks == null || _looks.Length == 0) return;
            int pick = Mathf.Abs(_seat.Value) % _looks.Length;
            for (int i = 0; i < _looks.Length; i++)
            {
                if (_looks[i] != null) _looks[i].SetActive(i == pick);
            }
            if (!_onFoot && _looks[pick] != null)
            {
                Animator seatedAnim = _looks[pick].GetComponentInChildren<Animator>(true);
                if (seatedAnim != null && seatedAnim.runtimeAnimatorController != null) seatedAnim.SetBool("Seated", true);
            }
        }

        private void OnCarChanged()
        {
            _follow = null;
            if (_car.Value == null) return;
            Transform graphics = _car.Value.transform.Find("Graphics");
            _follow = graphics != null ? graphics : _car.Value.transform;

            if (!IsClientStarted || !IsOwner || _announced) return;
            _announced = true;
            var car = _car.Value.GetComponent<NetworkedVehicle>();
            NetworkEvents.RaiseLocalVehicleStarted(new LocalVehicle
            {
                Root = _car.Value.transform,
                Graphics = _follow,
                Vehicle = car != null ? car.Vehicle : null,
                Stats = new ReconcileStats(),
                RequestPlank = RequestPlank,
            });
            foreach (NetworkedCrate crate in NetworkedCrate.All) crate.RecheckAnnounce(); // so this rider's HUD shows the crate too
            LocalReady?.Invoke(this);
        }

        private void LateUpdate()
        {
            if (_follow == null || _onFoot) return;
            int slot = ((FragileCargo.Core.ISeatSlot)this).SeatSlot;
            Vector3 offset = FragileCargo.Core.BusSeatLayout.ToGraphicsLocal(FragileCargo.Core.BusSeatLayout.HipArt(slot), FragileCargo.Core.BusArtConfig.Active.BusScale) + Vector3.down * 0.57f; // the seat's hip anchor minus the sit pose's hip height
            transform.SetPositionAndRotation(_follow.TransformPoint(offset), _follow.rotation * FragileCargo.Core.BusSeatLayout.Rotation(slot));
        }

        /// <summary>Owner side: ask the host to lay a plank ahead of the car being ridden.</summary>
        public void RequestPlank()
        {
            if (!IsOwner) return;
            Gesture("Point");
            ServerRequestPlank();
        }

        [ServerRpc]
        private void ServerRequestPlank()
        {
            if (_car.Value == null) return;
            var placer = _car.Value.GetComponent<PlankPlacer>();
            if (placer != null) placer.PlaceAheadOnServer();
        }
    }
}
