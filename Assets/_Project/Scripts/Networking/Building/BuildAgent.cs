using System.Collections.Generic;
using FishNet.Connection;
using FishNet.Object;
using FragileCargo.Core.Build;
using FragileCargo.Core.Level;
using FragileCargo.Core.UI;
using UnityEngine;

namespace FragileCargo.Networking
{
    /// <summary>
    /// Sits on the player prefab (added by AmazonBuildSetup). The owner asks to build / take apart; the host decides. The request carries only
    /// "this piece, from this point, facing this way": the host re-solves the placement from the terrain it simulates (<see cref="BuildPlacement.Solve"/>),
    /// checks the builder is near the spot and near the car (materials), pays from the vehicle's stock and spawns the piece.
    /// </summary>
    public sealed partial class BuildAgent : NetworkBehaviour
    {
        [global::UnityEngine.RuntimeInitializeOnLoadMethod(global::UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Spawned.Clear();
            CostBuffer.Clear();
            _gorgeSpawned = default;
            _gorgeOwner = default;
        }

        [SerializeField] private BuildConfig _config;
        [SerializeField] private NetworkObject _piecePrefab;

        private static readonly Queue<NetworkedBuildPiece> Spawned = new Queue<NetworkedBuildPiece>();
        private static readonly List<BuildCost> CostBuffer = new List<BuildCost>();
        private float _lastBuild = float.NegativeInfinity;

        public BuildConfig Config => _config;
        public int Built { get; private set; }
        public int Rejected { get; private set; }

        private static bool _gorgeSpawned;
        private static BuildAgent _gorgeOwner;

        public override void OnStartServer()
        {
            if (!_gorgeSpawned) { _gorgeOwner = this; SpawnGorgeBridge(); }
        }

        /// <summary>Host, run restart: the gorge bridge is intact again (a collapsed one is replaced by a fresh piece, a damaged one repaired).</summary>
        public static void ServerResetGorge() => ServerResetGorge(false);

        /// <summary>
        /// <paramref name="zoneOnly"/> (checkpoint restore before the gorge zone): only the crossings players built inside the gorge zone go, everything else they built stays;
        /// the gorge bridge itself returns to its initial state exactly as on a restart.
        /// </summary>
        public static void ServerResetGorge(bool zoneOnly)
        {
            TrackCrossing gorge = LevelContext.Current.Crossings.Length > 0 ? LevelContext.Current.Crossings[0] : default;
            float reach = ChallengeZones.DeckLength(0) * 0.5f + ChallengeZones.BridgeMargin + 10f;
            foreach (NetworkedBuildPiece built in NetworkedBuildPiece.All.ToArray()) // restart: every player-built crossing goes, the gap is open again
            {
                if (built == null || built.IsGorge || !built.IsSpawned) continue;
                if (zoneOnly)
                {
                    Vector3 bp = built.transform.position;
                    if ((new Vector2(bp.x, bp.z) - gorge.Center).sqrMagnitude > reach * reach) continue;
                }

                built.ServerDespawnNow();
            }

            if (!_gorgeSpawned) return;
            if (_gorgeOwner == null || !_gorgeOwner.IsServerStarted)
            {
                // the player whose agent spawned the bridge left: any live agent can respawn it (restart only, not a hot path)
                _gorgeOwner = null;
                foreach (BuildAgent agent in FindObjectsByType<BuildAgent>(FindObjectsSortMode.None))
                    if (agent != null && agent.IsServerStarted) { _gorgeOwner = agent; break; }
                if (_gorgeOwner == null) return;
            }

            bool alive = false;
            foreach (NetworkedBuildPiece p in NetworkedBuildPiece.All.ToArray())
            {
                if (p == null || !p.IsGorge) continue;
                if (p.Collapsed) p.ServerDespawnNow();
                else { p.ServerRepair(); alive = true; }
            }

            if (!alive) _gorgeOwner.SpawnGorgeBridge();
        }

        public override void OnStopServer()
        {
            _gorgeSpawned = false;
            NetworkedBuildPiece.DebugLoadScale = 1f;
        }

        /// <summary>
        /// Host, once: the level's intact suspension bridge at the gorge gets a networked piece that carries it (load, sway, snapping). Scene NetworkObjects
        /// are not an option (no scene ids), so it is spawned from the first player's agent like every other piece.
        /// </summary>
        private void SpawnGorgeBridge()
        {
            if (_piecePrefab == null || _config == null || LevelContext.Current.Crossings.Length == 0) return;
            if (LevelContext.Current.Crossings[0].Broken) return; // the gorge bridge is out: players bridge the gap themselves
            if (!NetworkedBuildPiece.HasGorgeStash && GameObject.Find(NetworkedBuildPiece.GorgeSceneName) == null) return; // a test level without the Amazon route
            _gorgeSpawned = true;
            TrackCrossing c = LevelContext.Current.Crossings[0];
            var dir = new Vector3(c.Dir.x, 0f, c.Dir.y).normalized;
            NetworkObject nob = Instantiate(_piecePrefab, new Vector3(c.Center.x, c.DeckY, c.Center.y), Quaternion.LookRotation(dir, Vector3.up));
            var piece = nob.GetComponent<NetworkedBuildPiece>();
            piece.ServerPrepare(BuildKind.GorgeBridge, 0, Mathf.Max(32f, LevelContext.Current.Crossings[0].LipHalf * 2f + 6f));
            ServerManager.Spawn(nob);
        }

        public override void OnStartClient()
        {
            if (IsOwner) BuildBridge.Local = this;
        }

        public override void OnStopClient()
        {
            if (BuildBridge.Local == this) BuildBridge.Local = null;
        }

        /// <summary>Owner: ask the host to build. <paramref name="origin"/> is a ground point (bridges: where the builder stands at the edge), <paramref name="yawDegrees"/> the heading.</summary>
        public void RequestBuild(BuildKind kind, int variant, Vector3 origin, float yawDegrees, bool devIgnoreRange = false)
        {
            if (!IsOwner) return;
            ServerBuild((byte)kind, (byte)variant, origin, yawDegrees, devIgnoreRange);
        }

        public void RequestDeconstruct(NetworkedBuildPiece piece)
        {
            if (!IsOwner || piece == null) return;
            ServerDeconstruct(piece.NetworkObject);
        }

        /// <summary>Development builds only (the -buildtour smoke): collapse every piece of a kind.</summary>
        public void RequestDebugCollapse(BuildKind kind)
        {
            if (IsOwner && DebugGate.Open) ServerDebugCollapse((byte)kind);
        }

        /// <summary>Development builds only (the -gorgetest smoke): 0 = put the rig at <paramref name="position"/> facing <paramref name="value"/> degrees, 1 = multiply the weight the host measures on bridges by <paramref name="value"/>, 2 = snap the gorge bridge.</summary>
        public void RequestDebugGorge(byte op, Vector3 position, float value)
        {
            if (IsOwner && DebugGate.Open) ServerDebugGorge(op, position, value);
        }

        [ServerRpc]
        private void ServerDebugGorge(byte op, Vector3 position, float value)
        {
            if (!DebugGate.Open) return;
            if (op == 0)
            {
                if (NetworkedVehicle.All.Count > 0 && NetworkedVehicle.All[0] != null) NetworkedVehicle.All[0].ServerWarpTo(new CheckpointPose(position, Quaternion.Euler(0f, value, 0f), 0f, false));
            }
            else if (op == 1) NetworkedBuildPiece.DebugLoadScale = Mathf.Max(0.1f, value);
            else if (op == 2)
            {
                foreach (NetworkedBuildPiece p in NetworkedBuildPiece.All.ToArray()) if (p != null && p.IsGorge) p.Damage(1e6f, "debug");
            }
        }

        [ServerRpc]
        private void ServerDebugCollapse(byte kind)
        {
            if (!DebugGate.Open) return;
            foreach (NetworkedBuildPiece p in NetworkedBuildPiece.All.ToArray())
                if (p != null && (byte)p.Kind == kind && !p.IsGorge) p.Damage(1e6f, "debug");
        }

        [ServerRpc]
        private void ServerBuild(byte kindByte, byte variant, Vector3 origin, float yawDegrees, bool devIgnoreRange)
        {
            if (!ServerBuildCore(kindByte, variant, origin, yawDegrees, devIgnoreRange && DebugGate.Open, out string message))
            {
                Rejected++;
                Debug.Log("[BUILD] server: refused (" + message + ")");
                TargetResult(Owner, false, message);
            }
            else TargetResult(Owner, true, message);
        }

        private bool ServerBuildCore(byte kindByte, byte variant, Vector3 origin, float yawDegrees, bool ignoreRange, out string message)
        {
            message = "ok";
            if (_config == null || _piecePrefab == null) { message = "Building is not set up"; return false; }
            if (kindByte > (byte)BuildKind.Seesaw || FreePieceDef.IsFree((BuildKind)kindByte)) { message = "Unknown piece"; return false; }
            if (float.IsNaN(origin.x + origin.y + origin.z + yawDegrees) || float.IsInfinity(origin.x + origin.y + origin.z)) { message = "Bad placement"; return false; }
            if (Time.time - _lastBuild < _config.PlaceCooldown) { message = "Easy there"; return false; }
            var kind = (BuildKind)kindByte;
            BuildPieceDef def = _config.Get(kind);
            if (def == null) { message = "Unknown piece"; return false; }
            if (!ignoreRange && (origin - transform.position).magnitude > _config.PlaceReach) { message = "Too far away to build there"; return false; }

            BuildPlacementResult placement = BuildPlacement.Solve(_config, kind, variant, origin, yawDegrees);
            if (!placement.Valid) { message = placement.Reason; return false; }

            IMaterialSource stock = BuildMaterials.For(transform.position, out string note);
            if (stock == null) { message = note; return false; }
            _config.CostFor(kind, placement.Length, CostBuffer);
            foreach (BuildCost c in CostBuffer)
            {
                if (stock.Count(c.ItemId) < c.Count) { message = "Not enough " + c.ItemId + " (need " + c.Count + ")"; return false; }
            }

            var paid = new List<BuildCost>(CostBuffer);
            foreach (BuildCost c in paid) stock.TryConsume(c.ItemId, c.Count);

            while (Spawned.Count >= _config.MaxPieces)
            {
                NetworkedBuildPiece oldest = Spawned.Dequeue();
                if (oldest != null && oldest.IsSpawned) ServerManager.Despawn(oldest.NetworkObject);
            }

            NetworkObject nob = Instantiate(_piecePrefab, placement.Position, placement.Rotation);
            var piece = nob.GetComponent<NetworkedBuildPiece>();
            piece.ServerPrepare(kind, variant, placement.Length);
            piece.Paid.AddRange(paid);
            ServerManager.Spawn(nob, Owner);
            Spawned.Enqueue(piece);
            _lastBuild = Time.time;
            Built++;
            Debug.Log(string.Format("[BUILD] server: client {0} built {1} at {2} length={3:F2} span={4:F2} cost={5}", Owner.ClientId, kind, placement.Position, placement.Length, placement.Span, FormatCost(paid)));
            message = def.Name + " built";
            return true;
        }

        /// <summary>Owner: put a carried piece down exactly here (pose chosen by the player; <paramref name="length"/> = the length they dialled in for scalable pieces). The host checks reach, stock and that it is not inside something, then drops it as a real rigid body.</summary>
        public void RequestPlaceFree(BuildKind kind, Vector3 position, Quaternion rotation, float length, bool devIgnoreRange = false)
        {
            if (!IsOwner) return;
            ServerPlaceFree((byte)kind, position, rotation, length, devIgnoreRange);
        }

        /// <summary>Owner: take back the last piece this player put down (full refund).</summary>
        public void RequestUndo()
        {
            if (IsOwner) ServerUndo();
        }

        [ServerRpc]
        private void ServerPlaceFree(byte kindByte, Vector3 position, Quaternion rotation, float length, bool devIgnoreRange)
        {
            if (!ServerPlaceFreeCore(kindByte, position, rotation, length, devIgnoreRange && DebugGate.Open, out string message))
            {
                Rejected++;
                Debug.Log("[BUILD] server: free placement refused (" + message + ")");
                TargetResult(Owner, false, message);
            }
        }

        private readonly List<NetworkedBuildPiece> _mine = new List<NetworkedBuildPiece>();

        [ServerRpc]
        private void ServerUndo()
        {
            if (_lastWasRope && ServerUndoRope()) return;
            for (int i = _mine.Count - 1; i >= 0; i--)
            {
                NetworkedBuildPiece piece = _mine[i];
                _mine.RemoveAt(i);
                if (piece == null || !piece.IsSpawned || piece.Collapsed) continue;
                TakeApart(piece, "Took it back");
                return;
            }

            TargetResult(Owner, false, "Nothing left to take back");
        }

        private bool ServerPlaceFreeCore(byte kindByte, Vector3 position, Quaternion rotation, float length, bool ignoreRange, out string message)
        {
            message = "ok";
            var kind = (BuildKind)kindByte;
            if (_config == null || _piecePrefab == null || !FreePieceDef.IsFree(kind)) { message = "Unknown piece"; return false; }
            FreePieceDef def = _config.Free(kind);
            if (def == null) { message = "Unknown piece"; return false; }
            if (float.IsNaN(position.x + position.y + position.z + rotation.x + rotation.y + rotation.z + rotation.w + length) || float.IsInfinity(position.x + position.y + position.z)) { message = "Bad placement"; return false; }
            if (Time.time - _lastBuild < _config.PlaceCooldown) { message = "Easy there"; return false; }
            length = length <= 0f ? def.Length : def.ClampLength(length);
            Vector3 size = def.LocalSize(length);
            if (!ignoreRange && (position - transform.position).magnitude > _config.FreeReach + size.z * 0.5f) { message = "Too far away to put that down"; return false; }
            if (!ignoreRange && LevelContext.Current.Crossings.Length > 0 && LevelContext.Current.Crossings[0].Broken)
            {   // BRIDGE OUT: the driver holds the lip, the crew on foot lays the planks
                Vector2 gc = LevelContext.Current.Crossings[0].Center;
                float gr = LevelContext.Current.Crossings[0].LipHalf + 6f;
                if ((new Vector2(position.x, position.z) - gc).sqrMagnitude < gr * gr)
                    for (int i = 0; i < NetworkedPlayer.ServerAll.Count; i++)
                    {
                        NetworkedPlayer d = NetworkedPlayer.ServerAll[i];
                        if (d != null && d.Owner == Owner && d.ServerDriving) { message = "Wait: your crew must bridge the gap"; return false; }
                    }
            }

            if (FragileCargo.Core.Build.HeavyCarry.NeedsHelper(kind, length))
            {
                bool helper = false;
                int players = 0;
                for (int i = 0; i < NetworkedPlayer.ServerAll.Count; i++)
                {
                    NetworkedPlayer p = NetworkedPlayer.ServerAll[i];
                    if (p == null) continue;
                    players++;
                    if (p.Owner == Owner) continue;
                    if ((p.transform.position - position).sqrMagnitude <= FragileCargo.Core.Build.HeavyCarry.HelperReach * FragileCargo.Core.Build.HeavyCarry.HelperReach) helper = true;
                }

                if (!ignoreRange && !FragileCargo.Core.Build.HeavyCarry.Allowed(kind, length, players, helper)) { message = "Too heavy: a mate has to take the other end"; return false; }
            }

            float mag = Mathf.Sqrt(rotation.x * rotation.x + rotation.y * rotation.y + rotation.z * rotation.z + rotation.w * rotation.w);
            if (mag < 0.5f) { message = "Bad placement"; return false; }
            rotation = new Quaternion(rotation.x / mag, rotation.y / mag, rotation.z / mag, rotation.w / mag);

            // Not inside the world: a slightly shrunk box so resting on things is fine, burying it is not.
            { string blocked = BuildProbe.BlockedReason(position, rotation, size * 0.5f); if (blocked != null) { message = blocked; return false; } }

            if (!ignoreRange) // development tours skip the stock rule
            {
                IMaterialSource stock = BuildMaterials.For(transform.position, out string note);
                if (stock == null) { message = note; return false; }
                if (stock.Count(def.ItemId) < def.ItemCount) { message = "Not enough " + def.ItemId + " in the car"; return false; }
                stock.TryConsume(def.ItemId, def.ItemCount);
            }

            while (Spawned.Count >= _config.MaxPieces)
            {
                NetworkedBuildPiece oldest = Spawned.Dequeue();
                if (oldest != null && oldest.IsSpawned) ServerManager.Despawn(oldest.NetworkObject);
            }

            NetworkObject nob = Instantiate(_piecePrefab, position, rotation);
            var piece = nob.GetComponent<NetworkedBuildPiece>();
            piece.ServerPrepare(kind, 0, length);
            piece.Paid.Add(new BuildCost(def.ItemId, def.ItemCount));
            ServerManager.Spawn(nob, Owner);
            Spawned.Enqueue(piece);
            _mine.Add(piece);
            _lastWasRope = false;
            if (_mine.Count > 64) _mine.RemoveAt(0);
            _lastBuild = Time.time;
            Built++;
            TargetResult(Owner, true, def.Name + " down");
            Debug.Log(string.Format("[BUILD] server: client {0} put down a {1} at {2} rot={3} length={4:F2}", Owner.ClientId, def.Name, position, rotation.eulerAngles, length));
            return true;
        }

        [ServerRpc]
        private void ServerDeconstruct(NetworkObject target)
        {
            NetworkedBuildPiece piece = target != null ? target.GetComponent<NetworkedBuildPiece>() : null;
            if (piece == null || !piece.IsSpawned || piece.Collapsed || piece.IsGorge || _config == null) return;
            Vector3 d = piece.transform.position - transform.position;
            d.y = 0f;
            if (Mathf.Max(0f, d.magnitude - piece.HalfExtents.y) > Mathf.Max(_config.DeconstructReach, _config.FreeReach) + 1f) { TargetResult(Owner, false, "Too far away"); return; }
            TakeApart(piece, "Picked it up");
        }

        private void TakeApart(NetworkedBuildPiece piece, string verb)
        {
            string refund = "no refund (no stash)";
            IMaterialSource stock = BuildMaterials.For(transform.position, out _);
            if (stock != null)
            {
                var back = new List<BuildCost>();
                foreach (BuildCost c in piece.Paid)
                {
                    int n = Mathf.FloorToInt(c.Count * (piece.IsFree ? 1f : _config.RefundFraction));
                    if (n <= 0) continue;
                    stock.Add(c.ItemId, n);
                    back.Add(new BuildCost(c.ItemId, n));
                }

                refund = "refunded " + FormatCost(back);
            }

            Debug.Log(string.Format("[BUILD] server: client {0} took apart {1} at {2}: {3}", Owner.ClientId, piece.Kind, piece.transform.position, refund));
            ServerManager.Despawn(piece.NetworkObject);
            TargetResult(Owner, true, verb + ": " + refund);
        }

        [TargetRpc]
        private void TargetResult(NetworkConnection conn, bool ok, string message)
        {
            HudEvents.Toast.Raise(new HudToast(message, ok ? ToastTone.Good : ToastTone.Warn));
        }

        private static string FormatCost(List<BuildCost> costs)
        {
            var sb = new System.Text.StringBuilder();
            foreach (BuildCost c in costs) sb.Append(c.Count).Append("x ").Append(c.ItemId).Append(' ');
            return sb.ToString().TrimEnd();
        }
    }
}
