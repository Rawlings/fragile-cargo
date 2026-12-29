using System.Collections.Generic;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using FragileCargo.Core.Build;
using FragileCargo.Core.UI;
using UnityEngine;

namespace FragileCargo.Networking
{
    /// <summary>
    /// Two-anchor ropes (zipline, tow line). The owner clicks anchor A and anchor B; the host re-checks span, room, reach and stock, pays, and appends a
    /// <see cref="RopeRec"/> to a replicated list (no new prefab: every client draws the rope from the list, late joiners get it for free). Riders hang from a
    /// zipline with a pure-maths carriage (<see cref="RopeMath.Step"/>) run by the owner and mirrored by the host, which validates the grab and clears it. The host
    /// pulls the bus toward a tow line's fixed anchor.
    /// </summary>
    public sealed partial class BuildAgent
    {
        private const int MaxRopesPerPlayer = 6;
        private const float RopeReach = 26f;

        private readonly SyncList<RopeRec> _ropes = new SyncList<RopeRec>();
        private readonly Dictionary<int, RopeView> _ropeViews = new Dictionary<int, RopeView>();
        private int _nextRope;
        private bool _lastWasRope;

        public static readonly List<BuildAgent> Agents = new List<BuildAgent>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetRopeStatics() => Agents.Clear();

        private void Awake()
        {
            Agents.Add(this);
            _ropes.OnChange += RopesChanged;
            _zip.OnChange += ZipChanged;
        }

        private void OnDestroy()
        {
            Agents.Remove(this);
            foreach (RopeView v in _ropeViews.Values) v.Destroy();
            _ropeViews.Clear();
        }

        public IReadOnlyList<RopeRec> Ropes => _ropes.Collection;

        // ---- placing ------------------------------------------------------------------------------------------------

        /// <summary>Owner: tie a rope between two anchors (world points, or bus-local offsets for the ends flagged in <paramref name="busMask"/>).</summary>
        public void RequestPlaceRope(RopeKind kind, Vector3 a, Vector3 b, byte busMask, bool devIgnoreRange = false)
        {
            if (IsOwner) ServerPlaceRope((byte)kind, a, b, busMask, devIgnoreRange);
        }

        [ServerRpc]
        private void ServerPlaceRope(byte kindByte, Vector3 a, Vector3 b, byte busMask, bool devIgnoreRange)
        {
            if (!ServerPlaceRopeCore(kindByte, a, b, busMask, devIgnoreRange && DebugGate.Open, out string message)) TargetResult(Owner, false, message);
            else TargetResult(Owner, true, message);
        }

        private bool ServerPlaceRopeCore(byte kindByte, Vector3 a, Vector3 b, byte busMask, bool ignoreRange, out string message)
        {
            message = "Tied off";
            if (_config == null || kindByte > (byte)RopeKind.TowLine) { message = "Unknown rope"; return false; }
            if (!Finite(a) || !Finite(b)) { message = "Bad placement"; return false; }
            var kind = (RopeKind)kindByte;
            if (Time.time - _lastBuild < _config.PlaceCooldown) { message = "Easy there"; return false; }
            if (!RopeBridge.ResolveEnds(a, b, busMask, out Vector3 wa, out Vector3 wb)) { message = "The bus is not there"; return false; }
            RopeVerdict v = RopeBridge.Check(kind, wa, wb, busMask);
            if (v == RopeVerdict.None && !RopeBridge.IsClear(wa, wb)) v = RopeVerdict.Blocked;
            if (v == RopeVerdict.None && !ignoreRange && Mathf.Min((wa - transform.position).magnitude, (wb - transform.position).magnitude) > RopeReach) v = RopeVerdict.TooFar;
            if (v != RopeVerdict.None) { message = RopeMath.Reason(v); return false; }

            int cost = RopeMath.Cost(kind, (wb - wa).magnitude);
            if (!ignoreRange)
            {
                IMaterialSource stock = BuildMaterials.For(transform.position, out string note);
                if (stock == null) { message = note; return false; }
                if (stock.Count(BuildItems.Rope) < cost) { message = RopeMath.Reason(RopeVerdict.NoRope); return false; }
                stock.TryConsume(BuildItems.Rope, cost);
            }

            while (_ropes.Count >= MaxRopesPerPlayer) _ropes.RemoveAt(0);
            _ropes.Add(new RopeRec { Id = (OwnerId + 1) * 1000 + ++_nextRope, Kind = kindByte, A = a, B = b, BusMask = busMask });
            _lastBuild = Time.time;
            _lastWasRope = true;
            Built++;
            return true;
        }

        private bool ServerUndoRope()
        {
            if (_ropes.Count == 0) { _lastWasRope = false; return false; }
            RopeRec last = _ropes[_ropes.Count - 1];
            int cost = RopeMath.Cost((RopeKind)last.Kind, (last.B - last.A).magnitude);
            RopeBridge.ResolveEnds(last.A, last.B, last.BusMask, out Vector3 wa, out Vector3 wb);
            cost = RopeMath.Cost((RopeKind)last.Kind, (wb - wa).magnitude);
            _ropes.RemoveAt(_ropes.Count - 1);
            IMaterialSource stock = BuildMaterials.For(transform.position, out _);
            if (stock != null) stock.Add(BuildItems.Rope, cost);
            TargetResult(Owner, true, "Untied: " + cost + " Rope back");
            if (_ropes.Count == 0) _lastWasRope = false;
            return true;
        }

        private static bool Finite(Vector3 p) => !(float.IsNaN(p.x + p.y + p.z) || float.IsInfinity(p.x + p.y + p.z));

        // ---- drawing ------------------------------------------------------------------------------------------------

        private void RopesChanged(SyncListOperation op, int index, RopeRec oldItem, RopeRec newItem, bool asServer)
        {
            if (asServer && IsClientStarted) return; // the host draws once, from its client side
            var keep = new HashSet<int>();
            for (int i = 0; i < _ropes.Count; i++)
            {
                RopeRec r = _ropes[i];
                keep.Add(r.Id);
                if (!_ropeViews.ContainsKey(r.Id)) _ropeViews[r.Id] = new RopeView(r);
            }

            var gone = new List<int>();
            foreach (int id in _ropeViews.Keys) if (!keep.Contains(id)) gone.Add(id);
            foreach (int id in gone) { _ropeViews[id].Destroy(); _ropeViews.Remove(id); }
        }

        private void LateUpdate()
        {
            foreach (RopeView v in _ropeViews.Values) if (v.Rec.BusMask != 0) v.Refresh();
        }

        // ---- tow line: applied INSIDE the predicted vehicle step on every peer (see NetworkedVehicle.ApplyTow), from the replicated rope list ----

        /// <summary>
        /// Pull the bus toward each tow line's fixed anchor. Called from the predicted step (server, owner and replays), so reconciliation sees the same force.
        /// Reads the replicated rope lists only and the body's own pose; no allocation.
        /// </summary>
        public static void ApplyTow(Rigidbody body)
        {
            if (body == null) return;
            BuildConfig cfg = BuildBridge.Config;
            float slack = cfg != null ? cfg.TowSlack : RopeMath.TowSlack, stiff = cfg != null ? cfg.TowStiffness : RopeMath.TowStiffness, max = cfg != null ? cfg.TowMaxForce : RopeMath.TowMaxForce;
            for (int a = 0; a < Agents.Count; a++)
            {
                IReadOnlyList<RopeRec> list = Agents[a].Ropes;
                for (int i = 0; i < list.Count; i++)
                {
                    RopeRec r = list[i];
                    if (r.Kind != (byte)RopeKind.TowLine || (r.BusMask != 1 && r.BusMask != 2)) continue;
                    Vector3 local = r.BusMask == 1 ? r.A : r.B, anchor = r.BusMask == 1 ? r.B : r.A;
                    Vector3 bus = body.position + body.rotation * local;
                    Vector3 to = anchor - bus;
                    float d = to.magnitude;
                    float f = RopeMath.TowForce(d, slack, stiff, max);
                    if (f > 0f) body.AddForceAtPosition(to / d * f, bus, ForceMode.Force);
                }
            }
        }

        // ---- zipline: the host advances the carriage along the rope every FixedUpdate and replicates it (rope id, metres, speed) ----

        public struct ZipState
        {
            public int Rope;
            public float S;
            public float Speed;
            public bool Done;
        }

        private readonly SyncVar<ZipState> _zip = new SyncVar<ZipState>();
        private RopeMath.Carriage _hostCarriage;
        private float _hostLen, _hostSag, _hostDoneAt;
        private float _zipRecv;
        public ZipState Zip => _zip.Value;
        /// <summary>Metres off the host's carriage the owner showed last frame (smoke diagnostics).</summary>
        public float ZipDivergence { get; private set; }

        private void ZipChanged(ZipState prev, ZipState next, bool asServer) => _zipRecv = Time.time;

        private bool FindRope(int id, out RopeRec rec)
        {
            for (int i = 0; i < _ropes.Count; i++) if (_ropes[i].Id == id) { rec = _ropes[i]; return true; }
            rec = default;
            return false;
        }

        private void FixedUpdate()
        {
            if (!IsServerStarted) return;
            ZipState z = _zip.Value;
            if (z.Rope == 0) return;
            if (!FindRope(z.Rope, out RopeRec rec)) { _hostCarriage = default; _zip.Value = default; return; }
            if (_hostCarriage.Done)
            {
                if (Time.time - _hostDoneAt > 1.5f) _zip.Value = default; // the owner normally drops first
                return;
            }

            RopeMath.Order(RopeBridge.World(rec, true), RopeBridge.World(rec, false), out Vector3 hi, out Vector3 lo);
            float chord = (lo - hi).magnitude;
            float sin = Mathf.Clamp01((hi.y - lo.y) / Mathf.Max(chord, 0.01f));
            RopeMath.Step(ref _hostCarriage, _hostLen, sin, Time.fixedDeltaTime);
            if (_hostCarriage.Done) _hostDoneAt = Time.time;
            _zip.Value = new ZipState { Rope = z.Rope, S = _hostCarriage.S, Speed = _hostCarriage.Speed, Done = _hostCarriage.Done };
        }

        // ---- zipline ride (owner) ---------------------------------------------------------------------------------------

        private int _rideRope = -1;
        private RopeMath.Carriage _ride;
        private Vector3 _rideHigh, _rideLow;
        private float _rideSag, _rideLen;
        private float _lastRideEnd, _rideBegan;

        public bool Riding => _rideRope >= 0;

        /// <summary>
        /// Owner, every frame on foot. While hanging returns true and the player's target position (feet). On the frame the ride ends <paramref name="exited"/> is true with
        /// the release velocity. Pressing the interact key near a zipline grabs it (consuming the key).
        /// </summary>
        public bool RopeTick(ref PlayerIntent intent, Vector3 feet, bool blocked, float dt, out Vector3 target, out Vector3 exitVelocity, out bool exited)
        {
            target = feet;
            exitVelocity = Vector3.zero;
            exited = false;
            if (!IsOwner) return false;
            if (_rideRope >= 0)
            {
                if (blocked) { EndRide(false); return false; }
                RopeRec rec = default;
                bool found = false;
                for (int i = 0; i < _ropes.Count; i++) if (_ropes[i].Id == _rideRope) { rec = _ropes[i]; found = true; }
                if (!found) { exited = true; exitVelocity = Vector3.up; EndRide(false); return false; }
                RopeMath.Order(RopeBridge.World(rec, true), RopeBridge.World(rec, false), out _rideHigh, out _rideLow);
                float chord = (_rideLow - _rideHigh).magnitude;
                float sin = Mathf.Clamp01((_rideHigh.y - _rideLow.y) / Mathf.Max(chord, 0.01f));
                _rideLen = RopeMath.Length(_rideHigh, _rideLow, _rideSag);
                RopeMath.Step(ref _ride, _rideLen, sin, dt); // local prediction between host reports; the host carriage is the truth
                ZipState hz = _zip.Value;
                bool hostDone = false;
                if (hz.Rope == _rideRope)
                {
                    float expect = RopeMath.Extrapolate(hz.S, hz.Speed, Time.time - _zipRecv, _rideLen);
                    ZipDivergence = Mathf.Abs(_ride.S - expect);
                    _ride.S = ZipDivergence > 3f ? expect : Mathf.Lerp(_ride.S, expect, 0.25f);
                    _ride.Speed = hz.Speed;
                    _ride.Done = false;
                    hostDone = hz.Done;
                }
                else if (Time.unscaledTime - _rideBegan > 1.0f)
                {
                    // the host never confirmed (or ended) this ride: let go
                    exited = true;
                    exitVelocity = Vector3.up;
                    EndRide(false);
                    return false;
                }

                target = RopeMath.CarriagePoint(_rideHigh, _rideLow, _rideSag, _rideLen, _ride.S) + Vector3.down * RopeMath.ZipHang;
                bool drop = intent.Jump || intent.Interact;
                intent.Interact = false;
                intent.Jump = false;
                if (hostDone || drop)
                {
                    exited = true;
                    exitVelocity = hostDone ? RopeMath.ReleaseVelocity(_rideHigh, _rideLow, _ride.Speed) : (_rideLow - _rideHigh).normalized * _ride.Speed * 0.4f + Vector3.up * 1.5f;
                    EndRide(true);
                    return false;
                }

                return true;
            }

            if (blocked || Time.unscaledTime - _lastRideEnd < 0.6f) return false;
            Vector3 hands = feet + Vector3.up * (RopeMath.ZipHang - 0.1f);
            for (int i = 0; i < Agents.Count; i++)
            {
                IReadOnlyList<RopeRec> list = Agents[i].Ropes;
                for (int j = 0; j < list.Count; j++)
                {
                    RopeRec r = list[j];
                    if (r.Kind != (byte)RopeKind.Zipline) continue;
                    RopeMath.Order(RopeBridge.World(r, true), RopeBridge.World(r, false), out Vector3 hi, out Vector3 lo);
                    float sag = RopeMath.Sag(RopeKind.Zipline, (lo - hi).magnitude);
                    float t = RopeMath.Nearest(hi, lo, hands, out _);
                    Vector3 p = RopeMath.Point(hi, lo, sag, t);
                    if ((p - hands).magnitude > 1.5f) continue;
                    ContextHints.Offer(PlayerBridge.InteractLabel, "Hang on the zipline");
                    if (!intent.Interact) continue;
                    intent.Interact = false;
                    BeginRide(r, hi, lo, sag, t);
                    return false;
                }
            }

            return false;
        }

        private void BeginRide(RopeRec rec, Vector3 hi, Vector3 lo, float sag, float t)
        {
            _rideRope = rec.Id;
            _rideBegan = Time.unscaledTime;
            _rideHigh = hi;
            _rideLow = lo;
            _rideSag = sag;
            _rideLen = RopeMath.Length(hi, lo, sag);
            _ride = new RopeMath.Carriage { S = t * _rideLen, Speed = RopeMath.ZipStartSpeed };
            ServerGrabZip(rec.Id, t);
        }

        private void EndRide(bool wasRiding)
        {
            if (_rideRope < 0) return;
            _rideRope = -1;
            _lastRideEnd = Time.unscaledTime;
            if (wasRiding) ServerDropZip();
        }

        /// <summary>The host starts this rider's carriage on the rope at fraction <paramref name="t"/> (one rider per agent); an unknown or non-zipline rope is ignored.</summary>
        [ServerRpc]
        private void ServerGrabZip(int ropeId, float t)
        {
            if (!FindRope(ropeId, out RopeRec rec) || rec.Kind != (byte)RopeKind.Zipline || float.IsNaN(t)) return;
            RopeMath.Order(RopeBridge.World(rec, true), RopeBridge.World(rec, false), out Vector3 hi, out Vector3 lo);
            _hostSag = RopeMath.Sag(RopeKind.Zipline, (lo - hi).magnitude);
            _hostLen = RopeMath.Length(hi, lo, _hostSag);
            _hostCarriage = new RopeMath.Carriage { S = Mathf.Clamp01(t) * _hostLen, Speed = RopeMath.ZipStartSpeed };
            _zip.Value = new ZipState { Rope = ropeId, S = _hostCarriage.S, Speed = _hostCarriage.Speed };
        }

        [ServerRpc]
        private void ServerDropZip()
        {
            _hostCarriage = default;
            _zip.Value = default;
        }

        public int HostRide => _zip.Value.Rope;

        /// <summary>Smoke: the owner grabs the newest zipline from its start (the real key press needs hands near the rope).</summary>
        public bool DevStartRide()
        {
            for (int i = _ropes.Count - 1; i >= 0; i--)
            {
                RopeRec r = _ropes[i];
                if (r.Kind != (byte)RopeKind.Zipline) continue;
                RopeMath.Order(RopeBridge.World(r, true), RopeBridge.World(r, false), out Vector3 hi, out Vector3 lo);
                BeginRide(r, hi, lo, RopeMath.Sag(RopeKind.Zipline, (lo - hi).magnitude), 0.01f);
                return true;
            }

            return false;
        }

        public int DevRopeCount(RopeKind k)
        {
            int n = 0;
            for (int i = 0; i < _ropes.Count; i++) if (_ropes[i].Kind == (byte)k) n++;
            return n;
        }
    }

    /// <summary>One drawn rope: a LineRenderer along the sagging curve plus a knot at each end.</summary>
    internal sealed class RopeView
    {
        private const int Points = 24;
        public readonly RopeRec Rec;
        private readonly GameObject _root;
        private readonly LineRenderer _line;
        private readonly Vector3[] _pts = new Vector3[Points];

        public RopeView(RopeRec rec)
        {
            Rec = rec;
            _root = new GameObject("Rope " + rec.Id);
            _line = _root.AddComponent<LineRenderer>();
            _line.positionCount = Points;
            _line.widthMultiplier = rec.Kind == (byte)RopeKind.Zipline ? 0.07f : 0.1f;
            _line.numCapVertices = 3;
            _line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _line.useWorldSpace = true;
            _line.sharedMaterial = RopeVisuals.RopeMaterial != null ? RopeVisuals.RopeMaterial() : new Material(Shader.Find("Sprites/Default"));
            _knotA = Knot(rec);
            _knotB = Knot(rec);
            Refresh();
        }

        private Transform _knotA, _knotB;

        private Transform Knot(RopeRec rec)
        {
            GameObject k = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.Destroy(k.GetComponent<Collider>());
            k.transform.SetParent(_root.transform, false);
            k.transform.localScale = Vector3.one * (rec.Kind == (byte)RopeKind.Zipline ? 0.3f : 0.38f);
            k.GetComponent<Renderer>().sharedMaterial = _line.sharedMaterial;
            k.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return k.transform;
        }

        public void Refresh()
        {
            Vector3 a = RopeBridge.World(Rec, true), b = RopeBridge.World(Rec, false);
            float sag = RopeMath.Sag((RopeKind)Rec.Kind, (b - a).magnitude);
            for (int i = 0; i < Points; i++) _pts[i] = RopeMath.Point(a, b, sag, i / (Points - 1f));
            _line.SetPositions(_pts);
            _knotA.position = a;
            _knotB.position = b;
        }

        public void Destroy()
        {
            if (_root != null) Object.Destroy(_root);
        }
    }

    /// <summary>FishNet-free facade for the Game layer's rope placement ghost and probes.</summary>
    public static class RopeBridge
    {
        public static void Place(RopeKind kind, Vector3 a, Vector3 b, byte busMask)
        {
            if (BuildBridge.Local != null) BuildBridge.Local.RequestPlaceRope(kind, a, b, busMask, BuildBridge.DevIgnoreRange);
        }

        public static bool Riding => BuildBridge.Local != null && BuildBridge.Local.Riding;

        public static Rigidbody BusBody()
        {
            NetworkedVehicle v = Rig();
            return v == null ? null : v.Vehicle != null ? v.Vehicle.Body : v.GetComponent<Rigidbody>();
        }

        private static NetworkedVehicle Rig()
        {
            if (NetworkedVehicle.Rig != null) return NetworkedVehicle.Rig;
            foreach (NetworkedVehicle v in NetworkedVehicle.All) if (v != null) return v;
            return null;
        }

        private static Transform Bus()
        {
            NetworkedVehicle v = Rig();
            return v != null ? v.transform : null;
        }

        /// <summary>If the collider belongs to the bus (not the trailer), its local offset for the point.</summary>
        public static bool BusAnchor(Collider c, Vector3 point, out Vector3 local)
        {
            local = default;
            if (c == null) return false;
            NetworkedVehicle v = c.GetComponentInParent<NetworkedVehicle>();
            if (v == null) return false;
            local = v.transform.InverseTransformPoint(point);
            return true;
        }

        public static Vector3 World(RopeRec r, bool a)
        {
            ResolveEnds(r.A, r.B, r.BusMask, out Vector3 wa, out Vector3 wb);
            return a ? wa : wb;
        }

        /// <summary>World positions of both ends (bus-local ends follow the bus). False when an end is on the bus and there is no bus.</summary>
        public static bool ResolveEnds(Vector3 a, Vector3 b, byte busMask, out Vector3 wa, out Vector3 wb)
        {
            wa = a;
            wb = b;
            if (busMask == 0) return true;
            Transform bus = Bus();
            if (bus == null) return false;
            if ((busMask & 1) != 0) wa = bus.TransformPoint(a);
            if ((busMask & 2) != 0) wb = bus.TransformPoint(b);
            return true;
        }

        public static RopeVerdict Check(RopeKind kind, Vector3 wa, Vector3 wb, byte busMask)
        {
            if (kind == RopeKind.TowLine)
            {
                if (busMask == 0) return RopeVerdict.NoBusEnd;
                if (busMask == 3) return RopeVerdict.TwoBusEnds;
            }

            return RopeMath.CheckSpan(kind, wa, wb);
        }

        private static readonly RaycastHit[] Hits = new RaycastHit[16];

        /// <summary>The same room test on the ghost and on the host: the chord (ends pulled in 0.4 m, lifted 0.15 m) must not graze scenery, ignoring the rig and people.</summary>
        public static bool IsClear(Vector3 wa, Vector3 wb)
        {
            Vector3 d = wb - wa;
            float len = d.magnitude;
            if (len < 1f) return true;
            Vector3 dir = d / len, o = wa + dir * 0.4f + Vector3.up * 0.15f;
            int n = Physics.RaycastNonAlloc(o, dir, Hits, len - 0.8f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                Collider c = Hits[i].collider;
                if (c is CharacterController || c.GetComponentInParent<NetworkedVehicle>() != null || c.GetComponentInParent<NetworkedTrailer>() != null
                    || c.GetComponentInParent<NetworkedPlayer>() != null) continue;
                return false;
            }

            return true;
        }
    }
}
