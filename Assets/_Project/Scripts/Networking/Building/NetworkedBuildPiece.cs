using System.Collections.Generic;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using FishNet.Utility.Template;
using FragileCargo.Core;
using FragileCargo.Core.Build;
using FragileCargo.Core.Level;
using UnityEngine;

namespace FragileCargo.Networking
{
    /// <summary>Collects the weight a wheel pushes into one collider group (the two halves of a seesaw board).</summary>
    public sealed class BuildLoadReceiver : MonoBehaviour, ISupportLoad
    {
        public float Load;

        public void AddSupportLoad(float newtons)
        {
            if (newtons > 0f) Load += newtons;
        }
    }

    /// <summary>
    /// One player-built structure (bridge, ramp, jump, stairs, barrel stack, seesaw). Server-spawned from code like <see cref="NetworkedPlank"/>: the host
    /// owns strength, the clients mirror it. Colliders and visuals are rebuilt on every machine from the same <see cref="BuildLayout"/> parts, so the
    /// spawn payload is only the kind, variant and length (the pose comes with the spawn). Kinematic: nothing here needs prediction. What is replicated
    /// afterwards: hit points (1 byte), the current load (1 byte), a collapse flag and, for the seesaw, its tilt (1 byte).
    /// Under load the host wears the piece down (<see cref="BuildMath.OverloadDamage"/>), impacts hurt it, and at zero hit points it collapses into loose,
    /// tumbling planks (local, cosmetic physics on each machine) and despawns.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class NetworkedBuildPiece : TickNetworkBehaviour, ISupportLoad
    {
        [global::UnityEngine.RuntimeInitializeOnLoadMethod(global::UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            All.Clear();
            _gorgeStash = default;
            Changed = null;
            DebugLoadScale = 1f;
            RigColliders.Clear();
        }

        public static readonly List<NetworkedBuildPiece> All = new List<NetworkedBuildPiece>();

        [SerializeField] private BuildConfig _config;

        private readonly SyncVar<byte> _kind = new SyncVar<byte>();
        private readonly SyncVar<byte> _variant = new SyncVar<byte>();
        private readonly SyncVar<float> _length = new SyncVar<float>();
        private readonly SyncVar<byte> _hp = new SyncVar<byte>(255);
        private readonly SyncVar<byte> _load = new SyncVar<byte>();
        private readonly SyncVar<sbyte> _tilt = new SyncVar<sbyte>();
        private readonly SyncVar<bool> _collapsed = new SyncVar<bool>();
        // Hand-placed pieces are real rigid bodies on the host; clients mirror them from this (20 Hz, only while the body moves).
        private readonly SyncVar<Vector3> _freePos = new SyncVar<Vector3>(new SyncTypeSettings(0.05f));
        private readonly SyncVar<Quaternion> _freeRot = new SyncVar<Quaternion>(new SyncTypeSettings(0.05f));
        private Rigidbody _freeBody;
        private float _nextBendCheck, _bendFraction;
        private Vector3 _lastSentPos;
        private Quaternion _lastSentRot = Quaternion.identity;

        private readonly List<BuildPart> _parts = new List<BuildPart>();
        private BuildPieceDef _def;
        private IBuildVisual _visual;
        private Transform _colliderRoot, _pivot;
        private BuildLoadReceiver _backHalf, _frontHalf;
        private bool _built, _collapseHandled;
        private Transform _adopted, _adoptedArt;
        private Vector3 _adoptedArtLocal;
        private float _phase;
        public static bool HasGorgeStash => _gorgeStash != null;
        private static Transform _gorgeStash; // the hidden intact bridge after a collapse (per machine), re-adopted by the next gorge piece

        /// <summary>Host, development builds (smoke): every load the host measures is multiplied by this, to force an overload without a tractor.</summary>
        public static float DebugLoadScale = 1f;

        /// <summary>The scene object of the level's intact gorge bridge (adopted by the host-spawned <see cref="BuildKind.GorgeBridge"/> piece).</summary>
        public const string GorgeSceneName = "Bridge_C1_Gorge";
        private float _loadAccum, _hpValue, _tiltServer, _tiltShown, _sagShown, _lastLoadFraction, _lastLoadPeak;

        /// <summary>Server only: what the builder paid, for the 50 % refund.</summary>
        public readonly List<BuildCost> Paid = new List<BuildCost>();

        public BuildKind Kind => (BuildKind)_kind.Value;
        public int Variant => _variant.Value;
        public float Length => _length.Value;
        public float HpFraction => BuildMath.FractionOf(_hp.Value);
        public float LoadFraction => BuildMath.FractionOf(_load.Value);
        public bool Collapsed => _collapsed.Value;
        public float PeakLoadFraction { get; private set; }
        public BuildPieceDef Def => _def;
        public Vector2 HalfExtents => FreeDef != null ? new Vector2(FreeDef.LocalSize(_length.Value).x * 0.5f, FreeDef.LocalSize(_length.Value).z * 0.5f) : new Vector2(_def != null ? _def.Width * 0.5f : 1f, _length.Value * 0.5f);

        /// <summary>Hand-placed pieces: the tuning of this kind (null for everything else).</summary>
        public FreePieceDef FreeDef => _config != null && IsFree ? _config.Free((BuildKind)_kind.Value) : null;

        /// <summary>Hand-placed pieces: half the bounding box in the piece's own space (for snapping).</summary>
        public Vector3 LocalHalf => FreeDef != null ? FreeDef.LocalSize(_length.Value) * 0.5f : new Vector3(HalfExtents.x, 0.1f, HalfExtents.y);
        public float YawDegrees => transform.eulerAngles.y;

        private void Awake()
        {
            BuildPlacement.Occupied = IsOccupied;
            BuildPlacement.IsPieceCollider = IsPieceCollider;
            _collapsed.OnChange += OnCollapsedChanged;
        }

        private void OnEnable() => All.Add(this);

        private void OnDisable() { All.Remove(this); Changed?.Invoke(); }

        /// <summary>Raised on every machine when a piece appears, collapses or goes away (HUD cues re-evaluate on it instead of polling).</summary>
        public static event System.Action Changed;

        public override void OnStartNetwork()
        {
            SetTickCallbacks(TickCallback.PostTick);
            _phase = (transform.position.x * 0.37f + transform.position.z * 0.11f) % 6.28f;
        }

        public bool IsFree => FreePieceDef.IsFree((BuildKind)_kind.Value);

        public bool IsGorge => _kind.Value == (byte)BuildKind.GorgeBridge;

        /// <summary>Host: set what to build before <c>ServerManager.Spawn</c>; the values travel with the spawn.</summary>
        public void ServerPrepare(BuildKind kind, int variant, float length)
        {
            _kind.Value = (byte)kind;
            _variant.Value = (byte)variant;
            _length.Value = length;
            _hp.Value = 255;
            if (FreePieceDef.IsFree(kind)) { _freePos.Value = transform.position; _freeRot.Value = transform.rotation; }
        }

        public override void OnStartServer()
        {
            EnsureBuilt();
            _hpValue = _def != null ? _def.Hp : 100f;
            _tiltServer = -BuildLayout.SeesawMaxTilt;
            Debug.Log(string.Format("[BUILD] server: {0} spawned at {1} length={2:F2} variant={3} hp={4:F0}", Kind, transform.position, Length, Variant, _hpValue));
        }

        public override void OnStartClient()
        {
            EnsureBuilt();
            if (!IsServerStarted) Debug.Log(string.Format("[BUILD] client: sees {0} at {1} length={2:F2} parts={3}", Kind, transform.position, Length, _parts.Count));
            if (_collapsed.Value) HandleCollapse();
            else if (!IsGorge) Placed?.Invoke(transform.position, Mathf.Clamp(Length, 1.5f, 8f));
            Changed?.Invoke();
        }

        /// <summary>A new piece appeared on this machine (world position, rough size in metres): the Game layer plays the nailed-down flash and thump.</summary>
        public static event System.Action<Vector3, float> Placed;

        public override void OnStopNetwork()
        {
            if (_fulcrum != null) { _fulcrum.isKinematic = _fulcrumWasKinematic; _fulcrum = null; } // the pivot it froze is free again
            if (IsGorge && _adopted != null && !_collapseHandled) _adopted.SetParent(null, true); // keep the level object when the piece goes away
            if (_visual != null) _visual.Destroy();
            _visual = null;
        }

        private void EnsureBuilt()
        {
            if (_built || _config == null) return;
            _def = _config.Get((BuildKind)_kind.Value);
            if (_def == null) return;
            _built = true;
            FreePieceDef freeDef = FreePieceDef.IsFree((BuildKind)_kind.Value) ? _config.Free((BuildKind)_kind.Value) : null;
            if (freeDef != null) freeDef.Generate(_parts, _length.Value);
            else BuildLayout.Generate(_def, _length.Value, _variant.Value, _parts);
            if (IsGorge)
            {
                AdoptGorgeScene();
                var gorgeBody = GetComponent<Rigidbody>();
                gorgeBody.isKinematic = true;
                gorgeBody.interpolation = RigidbodyInterpolation.None;
                return; // colliders and art are the scene's own; the debris art is built when it snaps
            }

            var body = GetComponent<Rigidbody>();
            body.isKinematic = true;
            body.interpolation = RigidbodyInterpolation.None;
            if (IsFree) { BuildFree(body); return; }

            _colliderRoot = new GameObject("Colliders").transform;
            _colliderRoot.SetParent(transform, false);
            if (_def.Kind == BuildKind.Seesaw)
            {
                _pivot = new GameObject("Pivot").transform;
                _pivot.SetParent(transform, false);
                _pivot.localPosition = BuildLayout.SeesawPivot;
                _tiltShown = -BuildLayout.SeesawMaxTilt;
                _pivot.localRotation = Quaternion.Euler(_tiltShown, 0f, 0f);
            }

            foreach (BuildPart part in _parts)
            {
                if (!part.Collide) continue;
                Transform parent = part.Group == 1 && _pivot != null ? _pivot : _colliderRoot;
                if (part.Group == 1) AddBoardHalves(part, parent);
                else AddCollider(part, parent);
            }

            if (!_collapsed.Value && BuildVisuals.Create != null) _visual = BuildVisuals.Create(_def.Kind, _parts, _length.Value, transform);
            if (_visual != null && _pivot != null) _visual.SetTilt(_tiltShown);
        }

        /// <summary>Hand-placed piece: one real collider and a real mass. The host simulates it (gravity, friction, wheels pushing it); clients follow it kinematically.</summary>
        private void BuildFree(Rigidbody body)
        {
            FreePieceDef f = _config.Free((BuildKind)_kind.Value);
            if (f == null) return;
            float length = _length.Value;
            Vector3 size = f.LocalSize(length);
            _freeBody = body;
            // Owner rule: a put-down piece is anchored the instant it exists (nothing falls, slides or is shoved). Only pieces over the river float (rafts), and a board that finds a seesaw / raft joint below it (TryJoin) is freed.
            body.isKinematic = !(IsServerStarted && f.Floats && OverRiver(body.position));
            FreeBodyKit.ApplyBody(body, f, length);
            if (f.Shape != FreeShape.Board && f.Shape != FreeShape.Sheet) { body.linearDamping = Mathf.Min(f.LinearDamping, 0.05f); body.angularDamping = Mathf.Min(f.AngularDamping, 0.6f); } // logs/barrels/tyres/pads still roll and tumble
            _colliderRoot = new GameObject("Colliders").transform;
            _colliderRoot.SetParent(transform, false);
            var go = new GameObject("c");
            go.transform.SetParent(_colliderRoot, false);
            Collider col = FreeBodyKit.BuildCollider(_colliderRoot, go, f, length);
            _freeCol = col;
            if (!_collapsed.Value && BuildVisuals.Create != null) _visual = BuildVisuals.Create(_def.Kind, _parts, length, transform);
        }

        private Collider _freeCol;

        private static Collider ConvexCollider(GameObject go, Mesh mesh)
        {
            var mc = go.AddComponent<MeshCollider>();
            mc.convex = true;
            mc.sharedMesh = mesh;
            return mc;
        }

        /// <summary>The intact bridge is level content (baked art + deck colliders): this piece moves it under itself, so its colliders belong to this body (load, impacts) and it can sway and snap.</summary>
        private void AdoptGorgeScene()
        {
            GameObject scene = _gorgeStash != null ? _gorgeStash.gameObject : GameObject.Find(GorgeSceneName);
            _gorgeStash = null;
            if (scene != null && !scene.activeSelf) scene.SetActive(true); // restored after a collapse + restart
            if (scene == null) { Debug.LogWarning("[BUILD] gorge bridge '" + GorgeSceneName + "' not found in the scene: the gorge piece has nothing to carry"); return; }
            _adopted = scene.transform;
            _adopted.SetParent(transform, true);
            _adoptedArt = _adopted.Find("BridgeArt");
            if (_adoptedArt != null) _adoptedArtLocal = _adoptedArt.localPosition;
            if (_adoptedArt != null) _adoptedArt.localRotation = Quaternion.identity;
        }

        private static void AddCollider(BuildPart part, Transform parent)
        {
            var go = new GameObject("c");
            go.transform.SetParent(parent, false);
            go.transform.SetLocalPositionAndRotation(part.Center, part.Rotation);
            go.AddComponent<BoxCollider>().size = part.Size;
        }

        /// <summary>The seesaw board is two colliders (back half, front half) so the host can see which side the weight is on.</summary>
        private void AddBoardHalves(BuildPart board, Transform parent)
        {
            for (int s = -1; s <= 1; s += 2)
            {
                var go = new GameObject(s < 0 ? "Back" : "Front");
                go.transform.SetParent(parent, false);
                go.transform.localPosition = board.Center + new Vector3(0f, 0f, s * board.Size.z * 0.25f);
                go.AddComponent<BoxCollider>().size = new Vector3(board.Size.x, board.Size.y, board.Size.z * 0.5f - 0.01f);
                var receiver = go.AddComponent<BuildLoadReceiver>();
                if (s < 0) _backHalf = receiver;
                else _frontHalf = receiver;
            }
        }

        public void AddSupportLoad(float newtons)
        {
            if (newtons > 0f) _loadAccum += newtons;
        }

        // ---------------------------------------------------------------- host rules

        protected override void TimeManager_OnPostTick()
        {
            if (!IsServerStarted || _def == null || _collapsed.Value) return;
            float dt = (float)TimeManager.TickDelta;
            float load = _loadAccum * DebugLoadScale;
            _loadAccum = 0f;
            if (_def.Kind == BuildKind.Seesaw) SeesawStep(dt, ref load);
            if (IsFree) { FreeStep(load); return; }

            // Smooth the per-step wheel force so a single bounce does not flicker the replicated byte.
            _lastLoadPeak = Mathf.Lerp(_lastLoadPeak, load, 0.35f);
            float limit = BuildMath.LimitFor(_def, _length.Value);
            float fraction = Mathf.Clamp01(_lastLoadPeak / limit);
            byte q = BuildMath.QuantiseFraction(fraction);
            if (Mathf.Abs(q - _load.Value) >= 4 || (q == 0 && _load.Value != 0)) _load.Value = q;
            PeakLoadFraction = Mathf.Max(PeakLoadFraction, _lastLoadPeak / limit);

            float damage = BuildMath.OverloadDamage(_lastLoadPeak, _def, dt, _length.Value);
            if (damage > 0f) Damage(damage, "overload " + Mathf.RoundToInt(_lastLoadPeak) + " N");
        }

        /// <summary>
        /// Host, hand-placed piece: mirrors the body to clients, seats ramps / pads / level planks once they lie still, builds the emergent joints (seesaw, lashed raft)
        /// and, for boards and logs, turns the weight on it (wheels report it) times the span between the places it really rests on into a bending moment.
        /// Past <see cref="FreePieceDef.BendCapacity"/> it snaps. Nothing here knows about gaps or banks: a plank resting on both edges of a wide gap
        /// has a long span and breaks sooner than one with the car over a short span.
        /// </summary>
        private void FreeStep(float load)
        {
            _lastLoadPeak = Mathf.Lerp(_lastLoadPeak, load, 0.35f);
            FreePieceDef f = _config.Free(Kind);
            SeatIfResting(f);
            if (_freeBody != null && !_freeBody.IsSleeping())
            {
                Vector3 p = _freeBody.position;
                Quaternion r = _freeBody.rotation;
                if ((p - _lastSentPos).sqrMagnitude > 1e-6f || Quaternion.Angle(r, _lastSentRot) > 0.1f)
                {
                    _lastSentPos = p;
                    _lastSentRot = r;
                    _freePos.Value = p;
                    _freeRot.Value = r;
                }
            }

            if (f == null || !f.Bends) return;
            if (_lastLoadPeak < 300f || Time.time < _nextBendCheck)
            {
                if (_lastLoadPeak < 300f && _bendFraction > 0f) { _bendFraction = 0f; _load.Value = 0; }
                return;
            }

            _nextBendCheck = Time.time + 0.1f;
            float span = UnsupportedSpan(f);
            float moment = FreePlaceMath.BendingMoment(_lastLoadPeak * DebugLoadScale, span);
            _bendFraction = Mathf.Clamp01(moment / f.BendCapacity);
            byte q = BuildMath.QuantiseFraction(_bendFraction);
            if (Mathf.Abs(q - _load.Value) >= 4) _load.Value = q;
            PeakLoadFraction = Mathf.Max(PeakLoadFraction, moment / f.BendCapacity);
            if (moment > f.BendCapacity) Damage(1e6f, string.Format("snapped: {0:F0} N over {1:F1} m unsupported = {2:F0} N*m (limit {3:F0})", _lastLoadPeak, span, moment, f.BendCapacity));
        }

        private static bool OverRiver(Vector3 pos) => pos.y < LevelContext.Current.WaterY + 1.5f && LevelContext.Current.HeightAt(pos.x, pos.z) <= LevelContext.Current.WaterY - 0.05f;

        /// <summary>
        /// Host: a put-down piece stays exactly where it was put (kinematic from its first frame). The one exception is a board that, a moment after it appears,
        /// has a barrel / log under its middle (seesaw) or floating logs under it (lashed raft deck): <see cref="TryJoin"/> builds the joint and the board is freed to use it.
        /// </summary>
        private void SeatIfResting(FreePieceDef f)
        {
            if (_freeBody == null || _collapsed.Value || f == null || _jointTried) return;
            _seatTimer += Time.fixedDeltaTime;
            if (_seatTimer < 0.3f) return; // colliders of the neighbours are in the physics world
            _jointTried = true;
            if (f.Shape == FreeShape.Board) TryJoin(f);
            if (_jointed) { _freeBody.isKinematic = false; }
        }

        private float _seatTimer;
        private bool _jointTried, _jointed;

        private Rigidbody _fulcrum;
        private bool _fulcrumWasKinematic;
        private static readonly Collider[] JoinHits = new Collider[24];

        /// <summary>
        /// Emergent joints, decided once when a board comes to rest: one barrel / log under its middle = a seesaw (hinge across the board, the support is frozen as the pivot);
        /// two or more floating supports under it = a lashed deck (fixed joints that give way under enough force), so logs + planks make a raft.
        /// </summary>
        private void TryJoin(FreePieceDef f)
        {
            float len = _length.Value;
            Vector3 centre = transform.TransformPoint(0f, -f.Thickness * 0.5f - 0.12f, 0f);
            int n = Physics.OverlapBoxNonAlloc(centre, new Vector3(f.Width * 0.5f, 0.1f, len * 0.5f), JoinHits, transform.rotation, ~0, QueryTriggerInteraction.Ignore);
            var supports = new List<NetworkedBuildPiece>(4);
            for (int i = 0; i < n; i++)
            {
                NetworkedBuildPiece other = JoinHits[i].GetComponentInParent<NetworkedBuildPiece>();
                if (other == null || other == this || other._freeBody == null || supports.Contains(other)) continue;
                FreePieceDef of = other.FreeDef;
                if (of == null || (of.Shape != FreeShape.Log && of.Shape != FreeShape.Barrel)) continue;
                supports.Add(other);
            }

            if (supports.Count == 1)
            {
                NetworkedBuildPiece s = supports[0];
                Vector3 local = transform.InverseTransformPoint(s.transform.position);
                if (Mathf.Abs(local.z) > len * 0.22f) return;
                _fulcrum = s._freeBody;
                _fulcrumWasKinematic = _fulcrum.isKinematic;
                _fulcrum.isKinematic = true;
                s._freePos.Value = _fulcrum.position;
                s._freeRot.Value = _fulcrum.rotation;
                var hinge = gameObject.AddComponent<HingeJoint>();
                hinge.connectedBody = _fulcrum;
                hinge.autoConfigureConnectedAnchor = true;
                hinge.anchor = new Vector3(0f, -f.Thickness * 0.5f, local.z * 0f);
                hinge.axis = Vector3.right;
                hinge.useLimits = true;
                hinge.limits = new JointLimits { min = -SeesawLimit, max = SeesawLimit };
                hinge.useSpring = true;
                hinge.spring = new JointSpring { spring = 70f, damper = 25f, targetPosition = 0f };
                _jointed = true;
                Debug.Log("[BUILD] server: " + Kind + " hinged on " + s.Kind + " at " + transform.position + " (seesaw)");
            }
            else if (supports.Count >= 2)
            {
                foreach (NetworkedBuildPiece s in supports) if (s._freeBody.isKinematic) return; // only floating logs / barrels make a raft; on land the board stays anchored
                foreach (NetworkedBuildPiece s in supports)
                {
                    if (s._freeBody.isKinematic) continue;
                    var fj = gameObject.AddComponent<FixedJoint>();
                    fj.connectedBody = s._freeBody;
                    fj.breakForce = 14000f;
                    fj.breakTorque = 14000f;
                }

                _jointed = true;
                Debug.Log("[BUILD] server: " + Kind + " lashed to " + supports.Count + " supports at " + transform.position + " (deck)");
            }
        }

        private const float SeesawLimit = 28f;

        /// <summary>Longest stretch between two resting points along the piece (ground, bank, another piece), found by probing just under it. No support at all counts as the full length.</summary>
        private float UnsupportedSpan(FreePieceDef f)
        {
            float len = _length.Value;
            int n = Mathf.Max(7, Mathf.CeilToInt(len / 0.35f));
            float step = len / (n - 1);
            float below = (f.Round ? f.Width : f.Thickness) * 0.5f - 0.03f; // probe starts 3 cm INSIDE the plank (a ray starting inside the deck it rests on would miss it)
            float last = float.NaN, best = 0f;
            int supported = 0;
            for (int i = 0; i < n; i++)
            {
                float z = -len * 0.5f + i * step;
                Vector3 o = transform.TransformPoint(0f, -below, z);
                if (!Physics.Raycast(o, -transform.up, out RaycastHit hit, 0.14f, ~0, QueryTriggerInteraction.Ignore) || hit.collider.transform.IsChildOf(transform)) continue;
                supported++;
                if (!float.IsNaN(last)) best = Mathf.Max(best, z - last);
                last = z;
            }

            return supported < 2 ? len : best;
        }

        private void FixedUpdate()
        {
            if (!IsFree || _freeBody == null || _collapsed.Value) return;
            if (IsServerStarted) { FloatStep(); return; }
            _freeBody.MovePosition(Vector3.Lerp(_freeBody.position, _freePos.Value, 0.5f));
            _freeBody.MoveRotation(Quaternion.Slerp(_freeBody.rotation, _freeRot.Value, 0.5f));
        }

        /// <summary>Host: logs, planks and barrels over open water float (buoyancy at four points so they right themselves), and things that float drag a little.</summary>
        private void FloatStep()
        {
            if (_freeBody.isKinematic || _freeCol == null) return;
            FreePieceDef f = FreeDef;
            if (f == null || !f.Floats) return;
            Vector3 pos = _freeBody.position;
            FragileCargo.Core.Level.ILevel level = LevelContext.Current;
            float waterY = level.WaterY;
            if (pos.y > waterY + 1.5f || level.HeightAt(pos.x, pos.z) > waterY - 0.05f) return; // not over the river
            Bounds b = _freeCol.bounds;
            float h = Mathf.Max(0.1f, b.size.y);
            Vector3 size = f.LocalSize(_length.Value);
            float volume = f.Shape == FreeShape.Log ? Mathf.PI * 0.25f * size.x * size.x * size.z : f.Shape == FreeShape.Barrel ? Mathf.PI * 0.25f * size.x * size.x * size.y : size.x * size.y * size.z;
            float perPoint = 1000f * 9.81f * volume * 0.25f;
            float wet = 0f;
            for (int i = 0; i < 4; i++)
            {
                Vector3 local = new Vector3((i & 1) == 0 ? -1f : 1f, 0f, (i & 2) == 0 ? -1f : 1f);
                local.x *= size.x * 0.4f;
                local.z *= (f.Shape == FreeShape.Barrel ? size.x : size.z) * 0.4f;
                Vector3 world = transform.TransformPoint(local);
                float s = Mathf.Clamp01((waterY - (world.y - h * 0.5f)) / h);
                wet += s * 0.25f;
                if (s > 0f) _freeBody.AddForceAtPosition(Vector3.up * (perPoint * s), world, ForceMode.Force);
            }

            if (wet <= 0f) return;
            _freeBody.AddForce(-_freeBody.linearVelocity * (wet * _freeBody.mass * 0.9f), ForceMode.Force);
            _freeBody.AddTorque(-_freeBody.angularVelocity * (wet * _freeBody.mass * 0.25f), ForceMode.Force);
        }

        private float _nextLaunch;

        /// <summary>Host, spring pad: whatever lands on it (a car, a crate, a plank with a barrel on it) is thrown up the pad's own axis.</summary>
        private void OnCollisionStay(Collision collision) => LaunchFrom(collision);

        private void LaunchFrom(Collision collision)
        {
            if (!IsServerStarted || _collapsed.Value || Kind != BuildKind.FreeSpring || Time.time < _nextLaunch) return;
            Rigidbody other = collision.rigidbody;
            FreePieceDef f = FreeDef;
            if (other == null || other.isKinematic || f == null || f.LaunchSpeed <= 0f) return;
            Vector3 up = transform.up;
            if (Vector3.Dot(other.worldCenterOfMass - transform.position, up) < f.Height * 0.3f) return; // only from above
            float along = Vector3.Dot(other.linearVelocity, up);
            if (along > f.LaunchSpeed) return;
            other.AddForce(up * (f.LaunchSpeed - along), ForceMode.VelocityChange);
            _nextLaunch = Time.time + 0.35f;
            Debug.Log("[BUILD] server: spring launched " + other.name + " at " + f.LaunchSpeed.ToString("F1") + " m/s");
        }

        private void SeesawStep(float dt, ref float load)
        {
            float back = _backHalf != null ? _backHalf.Load : 0f, front = _frontHalf != null ? _frontHalf.Load : 0f;
            if (_backHalf != null) _backHalf.Load = 0f;
            if (_frontHalf != null) _frontHalf.Load = 0f;
            foreach (NetworkedPlayer player in NetworkedPlayer.All)
            {
                if (player == null || player.Driving) continue;
                Vector3 local = transform.InverseTransformPoint(player.transform.position);
                if (Mathf.Abs(local.x) > _def.Width * 0.5f || Mathf.Abs(local.z) > Length * 0.5f || local.y < 0.2f || local.y > 3f) continue;
                if (local.z < 0f) back += 900f;
                else front += 900f;
            }

            load = back + front;
            float target = BuildMath.SeesawTarget(back, front, BuildLayout.SeesawMaxTilt, 600f);
            _tiltServer = Mathf.MoveTowards(_tiltServer, target, 55f * dt);
            var rounded = (sbyte)Mathf.RoundToInt(_tiltServer);
            if (rounded != _tilt.Value) _tilt.Value = rounded;
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (!IsServerStarted || _def == null || _collapsed.Value) return;
            float damage = BuildMath.ImpactDamage(collision.impulse.magnitude, _def);
            if (damage > 0f) Damage(damage, "impact " + Mathf.RoundToInt(collision.impulse.magnitude) + " Ns");
        }

        /// <summary>Host: wear the piece down; at zero it collapses.</summary>
        public void Damage(float amount, string cause)
        {
            if (!IsServerStarted || _collapsed.Value || _def == null) return;
            _hpValue = Mathf.Max(0f, _hpValue - amount);
            byte q = BuildMath.QuantiseFraction(_hpValue / _def.Hp);
            if (q != _hp.Value) _hp.Value = q;
            if (_hpValue > 0f) return;
            Debug.Log(string.Format("[BUILD] collapse: server: {0} at {1} COLLAPSED ({2}); peak load {3:P0} of its limit", Kind, transform.position, cause, PeakLoadFraction));
            _collapsed.Value = true;
            Invoke(nameof(ServerDespawn), 2f);
        }

        /// <summary>Host, restart: the gorge piece is whole again (full hit points, nothing loaded).</summary>
        public void ServerRepair()
        {
            if (!IsServerStarted || _collapsed.Value || _def == null) return;
            _hpValue = _def.Hp;
            _hp.Value = 255;
            _loadAccum = 0f;
        }

        /// <summary>Host, restart: drop a collapsed piece right now (it would otherwise despawn after a delay).</summary>
        public void ServerDespawnNow()
        {
            CancelInvoke(nameof(ServerDespawn));
            ServerDespawn();
        }

        private void ServerDespawn()
        {
            if (IsSpawned) ServerManager.Despawn(NetworkObject);
        }

        // ---------------------------------------------------------------- every machine

        private void OnCollapsedChanged(bool previous, bool next, bool asServer)
        {
            if (next) HandleCollapse();
            Changed?.Invoke();
        }

        private void HandleCollapse()
        {
            if (_collapseHandled) return;
            _collapseHandled = true;
            if (_freeBody != null) { _freeBody.isKinematic = true; }
            if (_colliderRoot != null) Destroy(_colliderRoot.gameObject);
            if (_pivot != null) Destroy(_pivot.gameObject);
            if (IsGorge)
            {
                if (_adopted != null)
                {
                    // deck, rails and the baked art: hidden (not destroyed) so a restart can bring the intact bridge back; the planks come back as loose debris below
                    _adopted.SetParent(null, true);
                    _adopted.gameObject.SetActive(false);
                    _gorgeStash = _adopted;
                    _adopted = null;
                    _adoptedArt = null;
                }
                if (_visual == null && BuildVisuals.Create != null && _parts.Count > 0) _visual = BuildVisuals.Create(_def.Kind, _parts, _length.Value, transform);
            }

            BuildVisuals.DebrisIgnore = CollectRigColliders();
            if (_visual != null) _visual.Collapse(transform, _config != null ? _config.DebrisSeconds : 10f, Mathf.RoundToInt(transform.position.x * 31f + transform.position.z * 17f));
            BuildVisuals.DebrisIgnore = null;
            _visual = null;
            Debug.Log(string.Format("[BUILD] {0}: {1} at {2} collapsed", IsServerStarted ? "server" : "client", Kind, transform.position));
        }

        private static readonly List<Collider> RigColliders = new List<Collider>();

        /// <summary>Everything the rig is made of (car, trailer, crate): collapsing planks pass through it, so debris never hurts the crate.</summary>
        private static List<Collider> CollectRigColliders()
        {
            RigColliders.Clear();
            foreach (NetworkedVehicle v in NetworkedVehicle.All) if (v != null) RigColliders.AddRange(v.GetComponentsInChildren<Collider>(true));
            foreach (NetworkedTrailer t in FindObjectsByType<NetworkedTrailer>(FindObjectsSortMode.None)) RigColliders.AddRange(t.GetComponentsInChildren<Collider>(true));
            foreach (NetworkedCrate c in FindObjectsByType<NetworkedCrate>(FindObjectsSortMode.None)) RigColliders.AddRange(c.GetComponentsInChildren<Collider>(true));
            return RigColliders;
        }

        private void Update()
        {
            if (_def == null || _collapsed.Value) return;
            if (IsGorge)
            {
                SwayGorge();
                return;
            }

            if (_visual == null || IsFree) return;
            if (_def.Kind == BuildKind.Seesaw)
            {
                float goal = IsServerStarted ? _tiltServer : _tilt.Value;
                _tiltShown = Mathf.MoveTowards(_tiltShown, goal, 70f * Time.deltaTime);
                if (_pivot != null) _pivot.localRotation = Quaternion.Euler(_tiltShown, 0f, 0f);
                _visual.SetTilt(_tiltShown);
            }
            else if (BuildConfig.IsBridge(_def.Kind))
            {
                // Sag follows load and damage; a loaded bridge also shakes (visual only). The deck colliders follow the sag a little (a few cm to 15 cm), so the car feels it.
                float sag = BuildMath.Sag(Length, LoadFraction, HpFraction);
                float wobble = BuildMath.Wobble(LoadFraction, Time.time, _phase);
                _sagShown = Mathf.MoveTowards(_sagShown, sag, 0.6f * Time.deltaTime);
                float shown = _sagShown + wobble;
                if (Mathf.Abs(shown - _wobbleShown) > 0.004f)
                {
                    _wobbleShown = shown;
                    _visual.SetSag(shown);
                }

                if (_colliderRoot != null)
                {
                    float drop = Mathf.Min(0.15f, _sagShown * 0.4f);
                    if (Mathf.Abs(drop - _colliderDrop) > 0.004f)
                    {
                        _colliderDrop = drop;
                        _colliderRoot.localPosition = new Vector3(0f, -drop, 0f);
                    }
                }
            }
        }

        private float _wobbleShown, _colliderDrop;

        /// <summary>The intact gorge bridge: creaks and sways with the weight on it (visual only), sinks a little, then snaps (host decides).</summary>
        private void SwayGorge()
        {
            if (_adoptedArt == null) return;
            float load = LoadFraction, hurt = 1f - HpFraction;
            float k = Mathf.Clamp01((load - 0.2f) / 0.8f);
            float sway = k * (0.9f * Mathf.Sin(Time.time * 2.1f + _phase) + 0.5f * Mathf.Sin(Time.time * 5.3f)) + hurt * 1.2f * Mathf.Sin(Time.time * 3.4f);
            float bob = BuildMath.Wobble(Mathf.Clamp01(load + hurt), Time.time, _phase) * 1.4f - BuildMath.Sag(Length, load, HpFraction) * 0.5f;
            _adoptedArt.localPosition = _adoptedArtLocal + new Vector3(0f, bob, 0f);
            _adoptedArt.localRotation = Quaternion.Euler(0f, 0f, sway);
        }

        // ---------------------------------------------------------------- queries

        /// <summary>Is a built piece already on this footprint? (Host and client ghost use the same answer.)</summary>
        public static bool IsOccupied(Vector3 center, float yawDegrees, float halfWidth, float halfLength)
        {
            for (int i = 0; i < All.Count; i++)
            {
                NetworkedBuildPiece p = All[i];
                if (p == null || p._def == null || p._collapsed.Value) continue;
                if (BuildPlacement.FootprintsOverlap(center, yawDegrees, new Vector2(halfWidth, halfLength), p.transform.position, p.YawDegrees, p.HalfExtents)) return true;
            }

            return false;
        }

        public static bool IsPieceCollider(Collider collider) => collider != null && collider.GetComponentInParent<NetworkedBuildPiece>() != null;

        /// <summary>Nearest standing piece within <paramref name="radius"/> of a point (flat distance to its centre), or null.</summary>
        public static NetworkedBuildPiece Nearest(Vector3 point, float radius)
        {
            NetworkedBuildPiece best = null;
            float bestSq = radius * radius;
            for (int i = 0; i < All.Count; i++)
            {
                NetworkedBuildPiece p = All[i];
                if (p == null || p._def == null || p._collapsed.Value || p.IsGorge) continue;
                Vector3 d = p.transform.position - point;
                d.y = 0f;
                float sq = d.sqrMagnitude;
                // measure to the footprint, not the centre, so long bridges are easy to target
                float reach = Mathf.Max(0f, p.HalfExtents.y - 0.5f);
                sq = Mathf.Max(0f, Mathf.Sqrt(sq) - reach);
                sq *= sq;
                if (sq <= bestSq) { bestSq = sq; best = p; }
            }

            return best;
        }

        /// <summary>
        /// Ghost snapping: when the aim point is near the end of a ramp, jump, stairs or barrel stack the new (ground) piece lines up end to end with it
        /// (same heading, butted against that end).
        /// </summary>
        public static bool TrySnap(Vector3 origin, float yawDegrees, float newHalfLength, out Vector3 snappedOrigin, out float snappedYaw)
        {
            snappedOrigin = origin;
            snappedYaw = yawDegrees;
            float best = 3.2f;
            bool found = false;
            for (int i = 0; i < All.Count; i++)
            {
                NetworkedBuildPiece p = All[i];
                if (p == null || p._def == null || p._collapsed.Value || BuildConfig.IsBridge(p.Kind) || p.Kind == BuildKind.Seesaw) continue;
                Quaternion rot = Quaternion.Euler(0f, p.YawDegrees, 0f);
                for (int end = -1; end <= 1; end += 2)
                {
                    Vector3 socket = p.transform.position + rot * new Vector3(0f, 0f, end * p.HalfExtents.y);
                    Vector3 delta = origin - socket;
                    delta.y = 0f;
                    if (delta.magnitude >= best) continue;
                    best = delta.magnitude;
                    float aligned = Mathf.Abs(Mathf.DeltaAngle(yawDegrees, p.YawDegrees)) <= 90f ? p.YawDegrees : p.YawDegrees + 180f;
                    Vector3 outward = rot * new Vector3(0f, 0f, end);
                    snappedYaw = aligned;
                    snappedOrigin = socket + outward * newHalfLength;
                    snappedOrigin.y = origin.y;
                    found = true;
                }
            }

            return found;
        }
    }
}
