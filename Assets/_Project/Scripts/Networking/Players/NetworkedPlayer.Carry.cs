using FishNet.Object;
using FishNet.Object.Synchronizing;
using FragileCargo.Core.Events;
using FragileCargo.Core.Level;
using FragileCargo.Core.UI;
using UnityEngine;

namespace FragileCargo.Networking
{
    /// <summary>
    /// The package part of the on-foot player: pick a package up from a pile (or from the ground / deck) with the interact key, carry it in front of
    /// the chest (one at a time, slower, no sprint or jump), load it onto the trailer deck with the interact key near the deck, or drop it with the
    /// interact key anywhere else. The host decides everything (reach, one package, deck range); the client only asks and shows prompts.
    /// </summary>
    public sealed partial class NetworkedPlayer
    {
        private const string PickVerb = "Pick up package", LoadVerb = "Load onto trailer", DropVerb = "Drop package";

        private readonly SyncVar<bool> _carrying = new SyncVar<bool>();
        private NetworkedPackage _carriedByMe;   // host only
        private CarryPrompt _carryPrompt;
        private NetworkedPackage _reachable;
        private bool _nearDeck;
        private float _nextCarryScan;
        private float _nextAutoStep;
        private int _autoDrops;

        /// <summary>True while this player holds a package (everyone sees it).</summary>
        public bool Carrying => _carrying.Value;

        private float CarrySpeedScale => _carrying.Value ? PickupTuning.CarrySpeedScale : 1f;

        private sealed class CarryPrompt : IInteractionPrompt
        {
            public bool Active;
            public Vector3 Position;
            public string Verb = PickVerb;
            public string Target;
            public bool PromptActive => Active;
            public Vector3 PromptPosition => Position;
            public string PromptKey => PlayerBridge.InteractLabel;
            public string PromptVerb => Verb;
            public string PromptTarget => Target;
        }

        private void CarryStartClient()
        {
            _carryPrompt = new CarryPrompt();
            InteractionPrompts.Register(_carryPrompt);
            _carrying.OnChange += OnCarryingChanged;
        }

        private void OnCarryingChanged(bool previous, bool next, bool asServer)
        {
            if (!asServer && IsOwner) PackageEvents.Carrying.Raise(next);
        }

        private void CarryStopClient()
        {
            _carrying.OnChange -= OnCarryingChanged;
            if (_carrying.Value && IsOwner) PackageEvents.Carrying.Raise(false);
            InteractionPrompts.Unregister(_carryPrompt);
            _carryPrompt = null;
        }

        public override void OnStopServer()
        {
            if (_carriedByMe != null) ServerDropCarried(true); // the player left: the box stays where it was
        }

        /// <summary>
        /// Owner side, once a frame while on foot. Returns true when the package logic took the interact key (the car door must not also react).
        /// While carrying the player may not sprint or jump.
        /// </summary>
        private bool CarryOwnerUpdate(ref PlayerIntent intent, float now, bool driving)
        {
            if (_carryPrompt == null) return false;
            _carryPrompt.Active = false;
            PlayerBridge.LoadCue = false;
            PlayerBridge.StashPlayer = transform.position;
            PlayerBridge.StashValid = NetworkedTrailer.All.Count > 0 && NetworkedTrailer.All[0] != null && NetworkedTrailer.All[0].LoadDeck != null;
            if (PlayerBridge.StashValid) PlayerBridge.StashDeck = NetworkedTrailer.All[0].LoadDeck.position;
            if (driving) return false;

            if (now >= _nextCarryScan)
            {
                _nextCarryScan = now + 0.1f;
                ScanPackages();
            }

            // a scripted seat walk (-autoseat) goes first: the hook used to teleport the walker away before it ever sat down; after the scripted exit it takes over
            if (NetworkedPackageTestHooks.AutoCarry && !NetworkedPackageTestHooks.LoopHandOver && !_options.AutoDrive && (_options.AutoSeat < 0 || _autoExitDone)) AutoCarryStep(ref intent, now);

            if (_carrying.Value)
            {
                intent.Sprint = false;
                intent.Jump = false;
                if (_nearDeck && PickupManager.TryNearestDeck(transform.position, PickupTuning.LoadRange, out NetworkedTrailer deck, out _))
                {
                    _carryPrompt.Active = true;
                    _carryPrompt.Verb = LoadVerb;
                    _carryPrompt.Target = null;
                    _carryPrompt.Position = deck.LoadDeck.TransformPoint(new Vector3(0f, 1.6f, 0f));
                    PlayerBridge.LoadCueSlot = PickupManager.PreviewSlot(deck, null);
                    PlayerBridge.LoadCueDeck = deck.LoadDeck.position;
                    PlayerBridge.LoadCue = true;
                    ContextHints.Offer(PlayerBridge.InteractLabel, LoadVerb);
                }
                else ContextHints.Offer(PlayerBridge.InteractLabel, DropVerb);

                if (intent.Interact)
                {
                    intent.Interact = false;
                    if (_nearDeck) ServerLoadPackage();
                    else ServerDropPackage();
                }

                return true;
            }

            if (_reachable == null) return false;
            _carryPrompt.Active = true;
            _carryPrompt.Verb = PickVerb;
            _carryPrompt.Target = null;
            _carryPrompt.Position = _reachable.transform.position + Vector3.up * 0.9f;
            // the floating world prompt on the package is the only pick-up prompt (the bottom bar showed it twice)
            if (!intent.Interact) return false;
            intent.Interact = false;
            ServerPickUpPackage();
            return true;
        }

        private void ScanPackages()
        {
            _reachable = null;
            Vector3 me = transform.position;
            float best = PickupTuning.ReachRange * PickupTuning.ReachRange;
            var all = NetworkedPackage.All;
            for (int i = 0; i < all.Count; i++)
            {
                NetworkedPackage p = all[i];
                if (p == null || !p.IsSpawned || p.IsCarried) continue;
                Vector3 d = p.transform.position - me;
                if (Mathf.Abs(d.y) > PickupTuning.ReachHeight) continue;
                float sq = d.x * d.x + d.z * d.z;
                if (sq < best) { best = sq; _reachable = p; }
            }

            _nearDeck = _carrying.Value && PickupManager.TryNearestDeck(me, PickupTuning.LoadRange, out _, out _);
        }

        // ---------------------------------------------------------------- host

        private NetworkedPackage ServerFindReachable(Vector3 from, float extra)
        {
            NetworkedPackage best = null;
            float bestSq = (PickupTuning.ReachRange + extra) * (PickupTuning.ReachRange + extra);
            var all = NetworkedPackage.All;
            for (int i = 0; i < all.Count; i++)
            {
                NetworkedPackage p = all[i];
                if (p == null || !p.IsSpawned || p.IsCarried) continue;
                Vector3 d = p.Body.position - from;
                if (Mathf.Abs(d.y) > PickupTuning.ReachHeight + extra) continue;
                float sq = d.x * d.x + d.z * d.z;
                if (sq < bestSq) { bestSq = sq; best = p; }
            }

            return best;
        }

        [ServerRpc]
        private void ServerPickUpPackage()
        {
            if (InSeat || _carriedByMe != null) return;
            NetworkedPackage package = ServerFindReachable(_serverPos, 0.8f);
            if (package == null)
            {
                Debug.Log("[PACKAGE] pick-up refused: nothing within reach");
                return;
            }

            package.ServerPickUp(NetworkObject);
            _carriedByMe = package;
            _carrying.Value = true;
            Debug.Log(string.Format("[PACKAGE] connection {0} picked up package {1} ({2})", Owner.ClientId, package.Index, Core.Level.LevelContext.Current.CheckpointNames[package.Camp]));
        }

        [ServerRpc]
        private void ServerLoadPackage()
        {
            if (_carriedByMe == null) return;
            PickupManager manager = PickupManager.Instance;
            if (manager == null || !PickupManager.TryNearestDeck(_serverPos, PickupTuning.LoadRange + 1f, out NetworkedTrailer deck, out _))
            {
                Debug.Log("[PACKAGE] load refused: too far from the trailer deck");
                return;
            }

            NetworkedPackage package = _carriedByMe;
            _carriedByMe = null;
            _carrying.Value = false;
            manager.ServerLoadOntoDeck(package, deck);
            Debug.Log(string.Format("[PACKAGE] connection {0} loaded package {1} onto the trailer", Owner.ClientId, package.Index));
        }

        [ServerRpc]
        private void ServerDropPackage() => ServerDropCarried();

        private static readonly Collider[] DropOverlap = new Collider[16];

        /// <summary>True when a carried-box-sized volume at <paramref name="at"/> overlaps solid geometry other than this player.</summary>
        private bool DropSpotBlocked(Vector3 at, Quaternion rot)
        {
            int n = Physics.OverlapBoxNonAlloc(at, PickupTuning.BoxSize * 0.5f * 0.95f, DropOverlap, rot, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                Collider c = DropOverlap[i];
                if (c == null || c.transform.IsChildOf(transform)) continue;
                NetworkedPackage other = c.GetComponentInParent<NetworkedPackage>();
                if (other != null) continue; // another loose box is fine: physics pushes them apart
                if (c.GetComponentInParent<NetworkedPlayer>() != null) continue; // another player never blocks a drop
                return true;
            }
            return false;
        }

        private Quaternion _dropRot;

        private bool DropBlockedAt(Vector3 at) => DropSpotBlocked(at, _dropRot);

        private void ServerDropCarried(bool force = false)
        {
            if (_carriedByMe == null) return;
            float yaw = transform.eulerAngles.y;
            _dropRot = Quaternion.Euler(0f, yaw, 0f);
            // carry point (no pop) -> behind -> feet; refuse if all are inside geometry
            int spot = DropSpots.Choose(_serverPos, yaw, DropBlockedAt, force);
            if (spot < 0)
            {
                Debug.Log("[PACKAGE] drop refused: no free spot around the carrier");
                return;
            }

            NetworkedPackage package = _carriedByMe;
            _carriedByMe = null;
            _carrying.Value = false;
            Vector3 position = DropSpots.Candidate(spot, _serverPos, yaw);
            // on a moving trailer/bus the box must leave with the deck's velocity or it slides off
            Vector3 release = _dropRot * Vector3.forward * 0.5f;
            if (Physics.Raycast(_serverPos + Vector3.up * 0.2f, Vector3.down, out RaycastHit hit, 0.9f, ~0, QueryTriggerInteraction.Ignore)
                && hit.rigidbody != null && !hit.collider.transform.IsChildOf(transform))
                release += hit.rigidbody.GetPointVelocity(position);
            package.ServerPlace(position, _dropRot, release);
            Debug.Log("[PACKAGE] package " + package.Index + " dropped at spot " + spot + " release speed " + release.magnitude.ToString("F2"));
        }

        // ---------------------------------------------------------------- test hook (-autocarry)

        /// <summary>Scripted proof of the real path: teleport next to a pile package, press interact, teleport next to the trailer, press interact.</summary>
        private float _deckHoldUntil = -1f;

        private void AutoCarryStep(ref PlayerIntent intent, float now)
        {
            if (now < _nextAutoStep || now - _startedAt < 3f) return;
            _nextAutoStep = now + 1.2f;
            float nearest = float.MaxValue;
            Vector3 at = Vector3.zero;
            for (int i = 0; i < NetworkedPackage.All.Count; i++)
            {
                float d = (NetworkedPackage.All[i].transform.position - transform.position).magnitude;
                if (d < nearest) { nearest = d; at = NetworkedPackage.All[i].transform.position; }
            }

            Debug.Log(string.Format("[PACKAGE] -autocarry step: player {0} carrying={1} reachable={2} packages={3} nearest={4:F1} m at {5}", transform.position, _carrying.Value, _reachable != null, NetworkedPackage.All.Count, nearest, at));
            if (_carrying.Value && !_nearDeck && _autoDrops < 4)
            {
                _autoDrops++; // -autocarry also proves the drop path: put the box down on the spot, then the next step picks it up again
                Debug.Log("[PACKAGE] -autocarry drop " + _autoDrops + " at " + transform.position);
                ServerDropPackage();
            }
            else if (_carrying.Value)
            {
                if (_nearDeck)
                {
                    if (_deckHoldUntil < 0f) _deckHoldUntil = now + 5f; // test: stand at the deck with the box for 5 s so stills show the loading camera and slot cue
                    if (now >= _deckHoldUntil) intent.Interact = true;
                }
                else ServerTestTeleport(1);
            }
            else if (_reachable != null && !PickupDeckHas(_reachable)) intent.Interact = true;
            else ServerTestTeleport(0);
        }

        /// <summary>Test hook only (<c>-looptest</c>, host): put this player at a world point as if it had walked there.</summary>
        internal void DevTeleport(Vector3 position) => ServerRelocate(position);

        /// <summary>
        /// Test hook only (<c>-pickuptest</c> on the host process, ignored otherwise): the owner asks the host to put its body at <paramref name="playerPos"/>, optionally park the
        /// bus (with trailer) at <paramref name="busPos"/> (<paramref name="clearHands"/> is unused now that there are no pockets), so the pickup run can walk to each pile without the real drive.
        /// </summary>
        [ServerRpc]
        public void ServerDevPickupPlace(Vector3 playerPos, bool moveBus, Vector3 busPos, float busYaw, bool clearHands)
        {
            if (!PickupTestHooks.Enabled) return;
            NetworkedVehicle car = ServerCar;
            if (moveBus && car != null) car.DevWarpTo(busPos, busYaw);
            ServerRelocate(playerPos);
        }

        [ServerRpc]
        private void ServerTestTeleport(int where)
        {
            if (!NetworkedPackageTestHooks.AutoCarry) return;
            Vector3 target = _serverPos;
            if (where == 0)
            {
                NetworkedPackage pick = null;
                for (int i = 0; i < NetworkedPackage.All.Count; i++)
                {
                    NetworkedPackage p = NetworkedPackage.All[i];
                    if (p != null && p.IsSpawned && !p.IsCarried && !PickupDeckHas(p) && (pick == null || (p.Body.position - _serverPos).sqrMagnitude < (pick.Body.position - _serverPos).sqrMagnitude)) pick = p;
                }

                if (pick == null) return;
                Vector3 camp = Core.Level.LevelContext.Current.Checkpoints[pick.Camp];
                Vector3 toCamp = camp - pick.Body.position;
                toCamp.y = 0f;
                target = pick.Body.position + (toCamp.sqrMagnitude > 0.01f ? toCamp.normalized : Vector3.forward) * 1.2f;
                target.y = pick.Body.position.y - PickupTuning.BoxSize.y * 0.5f + 0.1f;
            }
            else
            {
                NetworkedTrailer t = NetworkedTrailer.All.Count > 0 ? NetworkedTrailer.All[0] : null;
                if (t == null) return;
                target = t.LoadDeck.TransformPoint(new Vector3(0f, -0.21f, -2.9f));
            }

            if (where == 1 && Physics.Raycast(target + Vector3.up * 2f, Vector3.down, out RaycastHit hit, 8f, ~0, QueryTriggerInteraction.Ignore)) target = hit.point + Vector3.up * 0.1f;
            _serverPos = target;
            _lastPoseTime = Time.time;
            _graceUntil = Time.time + 2f;
            if (!IsClientStarted) transform.position = target;
            TargetCorrect(Owner, target);
            Debug.Log("[PACKAGE] -autocarry test hook: teleported to " + (where == 0 ? "a pile" : "the trailer") + " at " + target);
        }

        private static bool PickupDeckHas(NetworkedPackage p)
        {
            PickupManager m = PickupManager.Instance;
            return m != null && m.IsOnDeck(p.Index);
        }
    }
}
