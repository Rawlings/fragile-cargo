using System.Collections.Generic;
using FragileCargo.Core.Build;
using FragileCargo.Core.UI;
using FragileCargo.Game.Art;
using FragileCargo.Networking;
using UnityEngine;

namespace FragileCargo.Game
{
    /// <summary>
    /// Build mode for the on-foot player (Docs/design/CONTROLS.md "Build mode"): B toggles, the mouse wheel / [ ] / 1-7 pick a piece, Z X rotate, V changes the
    /// angle, left click places, hold E near a piece takes it apart, Esc or B leaves. Shows a green / red ghost where the piece would go (snapped to the
    /// ground and to the ends of other pieces) and feeds <see cref="BuildHud"/> for the menu. The host re-solves and re-checks everything; this is only the preview.
    /// Installs itself (no scene wiring).
    /// </summary>
    [DefaultExecutionOrder(200)]
    public sealed class BuildInput : MonoBehaviour
    {
        [global::UnityEngine.RuntimeInitializeOnLoadMethod(global::UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            DebugActive = default;
            DebugRopeSet = default;
            _ropeMat = null;
            DebugPiece = -1;
            DebugAim = default;
            DebugPlaceNow = default;
            DebugOriginSet = default;
            DebugOrigin = default;
            DebugYaw = default;
            LastResult = default;
            DebugFreePoseSet = default;
            DebugFreePosition = default;
            DebugFreeEuler = default;
            DebugFreeLength = default;
            DebugFreeSnap = default;
            TestCursorLocked = false;
            Current = null;
        }

        private const float YawStep = 15f;

        /// <summary>Smoke / tour hooks (-buildtour): drive build mode without a keyboard. DebugAim = (lateral, extra forward) metres added to the aim point.</summary>
        public static bool DebugActive;
        public static int DebugPiece = -1;
        public static Vector2 DebugAim;
        public static bool DebugPlaceNow;
        /// <summary>Smoke (-gorgetest): build mode works while seated in the car, and bridges are aimed from this ground point / heading instead of the player's feet.</summary>
        public static bool DebugOriginSet;
        public static Vector3 DebugOrigin;
        public static float DebugYaw;
        public static BuildPlacementResult LastResult;

        /// <summary>Smoke / tour (-buildtour): hold the piece at this world pose instead of at the view (position, euler). Lets a still show a plank leaning across a gap.</summary>
        public static bool DebugFreePoseSet;
        public static Vector3 DebugFreePosition;
        public static Vector3 DebugFreeEuler;
        /// <summary>Tour: with <see cref="DebugFreePoseSet"/>, the length dialled in (0 = the piece's own).</summary>
        public static float DebugFreeLength;
        /// <summary>Tour: let the forced pose snap to other pieces like a real one would (off = exactly the pose given).</summary>
        public static bool DebugFreeSnap;

        private struct Entry { public BuildPieceDef Def; public FreePieceDef Free; public bool Rope; public RopeKind RopeKind; }

        private readonly List<Entry> _entries = new List<Entry>();
        private float _carryDistance = 3.2f, _yawOffset, _pitch, _roll;
        private static Material _ropeMat;
        private bool _freeValid, _curRope, _ropeHasA, _ropeAOnBus;
        private Vector3 _ropeA;
        private GameObject _ropeGhost;
        private LineRenderer _ropeLine;
        private readonly Vector3[] _ropePts = new Vector3[24];
        private string _freeStatus;
        private FreePieceDef _curFree;
        private Camera _cam;
        private readonly List<BuildPart> _parts = new List<BuildPart>();
        private readonly List<BuildCost> _cost = new List<BuildCost>();
        private readonly int[] _variant = new int[BuildHud.MaxPieces];
        private int _selected, _yawSteps, _ghostKey = int.MinValue, _freeCount;
        private readonly float[] _lengthOf = new float[BuildHud.MaxPieces + 8];
        private readonly List<SnapTarget> _targets = new List<SnapTarget>();
        private float _lift, _adjustShownUntil, _turnHeld;
        private bool _snapped;
        private static readonly RaycastHit[] AimHits = new RaycastHit[16];
        private bool _active;
        private float _deconstructHeld, _nextToast;
        private GameObject _ghost;
        private Renderer[] _ghostRenderers;
        private bool _ghostGood = true;
        private BuildPlacementResult _result;
        private float _lastSeenLength;
        private int _hudSignature;
        private string _lastStatus;
        private bool _debugDriven;

        /// <summary>Smoke (-buildkeys): the live build-mode state as one line, so a scripted run of real key events can assert on it.</summary>
        internal static BuildInput Current;
        /// <summary>-buildkeys: a headless player cannot hold the cursor lock, so the scripted run says it is locked.</summary>
        internal static bool TestCursorLocked;
        private Collider _dbgCol;
        private Vector3 _dbgHitPoint;
        private Vector3 _dbgPos;
        private void Awake() => Current = this;
        internal bool IsActive => _active;
        internal bool CanBuildNow => CanBuild;
        internal bool CfgNull => BuildBridge.Config == null;
        internal int Selected => _selected;
        internal Vector3 GhostPos => _dbgPos;
        internal string Snapshot()
        {
            int slot = Mathf.Clamp(_selected, 0, _lengthOf.Length - 1);
            return string.Format("active={0} sel={1} piece={2} yaw={3:F0} pitch={4:F0} roll={5:F0} lift={6:F1} len={7:F2} valid={8} snapped={9} status={10} ghost={11:F2} hit={12}", _active, _selected, _curFree != null ? _curFree.Name : "?", _yawOffset, _pitch, _roll, _lift, _lengthOf[slot], _freeValid, _snapped, _freeStatus ?? "-", _dbgPos, _dbgCol != null ? _dbgCol.name + "@" + _dbgHitPoint.ToString("F2") : "-");
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            RopeVisuals.RopeMaterial = () => _ropeMat != null ? _ropeMat : (_ropeMat = ArtMaterials.Tint(new Color(0.95f, 0.88f, 0.62f)));
            if (FindFirstObjectByType<BuildInput>() != null) return;
            new GameObject("BuildInput").AddComponent<BuildInput>();
        }

        private void OnDisable()
        {
            SetActive(false);
        }

        private void SetActive(bool on)
        {
            if (_active == on) return;
            _active = on;
            BuildBridge.Active = on;
            BuildHud.Active = on;
            _deconstructHeld = 0f;
            BuildHud.DeconstructProgress = -1f;
            if (!on) { DestroyGhost(); Highlight(-1, null); GameInput.BuildRotateCapture = false; }
            else
            {
                BuildHud.KeyPlace = "LMB";
                BuildHud.KeyRotate = "Q E";
                BuildHud.KeyPiece = "Wheel";
                BuildHud.KeyVariant = GameInput.Label(GameAction.BuildVariant);
                BuildHud.KeyExit = GameInput.Label(GameAction.BuildToggle);
                BuildHud.KeyTake = GameInput.Label(GameAction.Interact);
                _hudSignature = -1;
                // Full tutorial line only the first few times; after that the contextual key strip is enough.
                int seen = PlayerPrefs.GetInt("fc.buildHintSeen", 0);
                if (seen < 3)
                {
                    PlayerPrefs.SetInt("fc.buildHintSeen", seen + 1);
                    HudEvents.Toast.Raise(new HudToast("Aim anywhere in reach and click. Wheel or Q E turns it, hold middle mouse or Alt to turn it freely, right-click picks up, " + GameInput.Label(GameAction.BuildUndo) + " undoes", ToastTone.Info));
                }
            }

            BuildHud.Touch();
        }

        private bool CanBuild => ((PlayerBridge.PlayerMode && !PlayerBridge.LocalDriving) || (DebugActive && DebugOriginSet)) && BuildBridge.Ready && PlayerBridge.Local != null && PlayerBridge.Local.Root != null;

        private void Update()
        {
            if (!CanBuild)
            {
                SetActive(false);
                return;
            }

            if (GameInput.Pressed(GameAction.BuildToggle)) SetActive(!_active);
            if (DebugActive && !_active) SetActive(true);
            if (!DebugActive && _active && _debugDriven) { SetActive(false); _debugDriven = false; }
            if (!_active) return;
            if (GameInput.Pressed(GameAction.Pause)) { SetActive(false); return; }

            BuildConfig cfg = BuildBridge.Config;
            if (cfg == null) return;
            if (_entries.Count == 0)
            {
                // Hand-placed pieces first (plank, long plank, log), then the old ground pieces. The solved bridges (PlankBridge / LogBridge) are gone: players span gaps themselves.
                foreach (FreePieceDef f in cfg.HotbarPieces()) if (f != null) _entries.Add(new Entry { Def = cfg.Get(f.Kind), Free = f });
                // Ropes (zipline, tow line): host-authoritative (carriage advanced by the host, tow pull inside the predicted vehicle step); net_smoke --ropetest guards them (D-rope-2).
                {
                    _entries.Add(new Entry { Rope = true, RopeKind = RopeKind.Zipline, Def = new BuildPieceDef { Kind = BuildKind.Zipline, Name = "Zipline", Blurb = "Two clicks: high end, low end. Hang on with E and slide.", Cost = new[] { new BuildCost(BuildItems.Rope, 2) } } });
                    _entries.Add(new Entry { Rope = true, RopeKind = RopeKind.TowLine, Def = new BuildPieceDef { Kind = BuildKind.TowLine, Name = "Tow Line", Blurb = "Two clicks: the bus, then a tree or post. It winches the bus toward it.", Cost = new[] { new BuildCost(BuildItems.Rope, 1) } } });
                }
                _freeCount = _entries.Count;
                foreach (BuildPieceDef d in cfg.Pieces) if (!BuildConfig.IsBridge(d.Kind)) _entries.Add(new Entry { Def = d }); // old ground-solved pieces: only the dev smoke tours reach these
            }

            int count = Mathf.Min(_freeCount, BuildHud.MaxPieces);

            if (DebugActive) _debugDriven = true;
            int pick = DebugActive && DebugPiece >= 0 ? DebugPiece : _selected;
            if (GameInput.Pressed(GameAction.BuildNextPiece)) pick++;
            if (GameInput.Pressed(GameAction.BuildPrevPiece)) pick--;
            int digit = GameInput.DigitPressed();
            if (digit >= 1 && digit <= count) pick = digit - 1;
            if (pick >= count && !(DebugActive && DebugPiece >= 0)) pick = pick % count;
            pick = DebugActive && DebugPiece >= 0 ? Mathf.Clamp(pick, 0, _entries.Count - 1) : ((pick % count) + count) % count;
            if (pick != _selected) { _selected = pick; _ghostKey = int.MinValue; _ropeHasA = false; DestroyGhost(); }

            Entry entry = _entries[_selected];
            BuildPieceDef def = entry.Def;
            _curFree = entry.Free;
            _curRope = entry.Rope;
            if (GameInput.Pressed(GameAction.BuildVariant) && def.VariantCount > 1)
            {
                _variant[_selected] = (_variant[_selected] + 1) % def.VariantCount;
                _ghostKey = int.MinValue;
            }

            GameInput.BuildRotateCapture = false;
            if (entry.Rope)
            {
                UpdateRope(cfg, entry, count);
                UpdateDeconstruct(cfg);
                return;
            }

            if (entry.Free != null)
            {
                UpdateFree(cfg, entry, count);
                return;
            }

            if (GameInput.Pressed(GameAction.BuildRotateLeft)) _yawSteps--;
            if (GameInput.Pressed(GameAction.BuildRotateRight)) _yawSteps++;

            Vector3 feet = PlayerBridge.Local.Root.position;
            float baseYaw = Mathf.Round(PlayerBridge.Intent.CameraYaw / YawStep) * YawStep;
            float yaw = baseYaw + _yawSteps * YawStep;
            Vector3 forward = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            Vector3 origin = feet;
            if (DebugOriginSet) { origin = DebugOrigin; yaw = DebugYaw; }
            Quaternion aimRot = Quaternion.Euler(0f, baseYaw, 0f);
            if (!BuildConfig.IsBridge(def.Kind))
            {
                float half = BuildLayout.PieceLength(def, def.MaxSpan) * 0.5f;
                origin = feet + aimRot * Vector3.forward * (half + 2.4f);
                if (DebugActive) origin += aimRot * new Vector3(DebugAim.x, 0f, DebugAim.y);
                if (GameInput.Held(GameAction.Sprint) && BuildBridge.TrySnap(origin, yaw, half, out Vector3 snapped, out float snappedYaw))
                {
                    origin = snapped;
                    yaw = snappedYaw;
                }
            }

            _result = BuildPlacement.Solve(cfg, def.Kind, _variant[_selected], origin, yaw);
            LastResult = _result;
            cfg.CostFor(def.Kind, _curFree != null ? 1f : _result.Valid ? _result.Length : BuildLayout.PieceLength(def, def.MaxSpan), _cost);
            bool afford = true;
            for (int i = 0; i < _cost.Count; i++) if (BuildBridge.Have(_cost[i].ItemId) < _cost[i].Count) afford = false;

            UpdateGhost(cfg, def, afford);
            UpdateHud(cfg, def, count);
            OfferHints(def);

            if ((GameInput.PrimaryPressed && (Cursor.lockState == CursorLockMode.Locked || TestCursorLocked)) || DebugPlaceNow)
            {
                DebugPlaceNow = false;
                TryPlace(def, origin, yaw);
            }

            UpdateDeconstruct(cfg);
        }

        private void LateUpdate()
        {
            // E belongs to "take apart" while building: do not let it also climb into the car.
            if (_active) { PlayerIntent i = PlayerBridge.Intent; i.Interact = false; PlayerBridge.Intent = i; }
        }

        /// <summary>
        /// Placement (Valheim / Scrap Mechanic style): the piece's ghost sits where the crosshair meets the world, resting on that surface (ground, a plank, a ramp, a wall)
        /// and snapped to the ends and sides of pieces already put down. The wheel turns it (15 degree steps), Shift + wheel stretches planks / logs / ramps, Ctrl + wheel
        /// lifts it off the surface, Z X / R F turn and tilt it freely, Alt switches snapping off. Green = it can go there, red = no (the reason shows above the hotbar).
        /// Left click puts it down as a real rigid body; the host re-checks reach, stock and room, and physics does the rest.
        /// </summary>
        private void UpdateFree(BuildConfig cfg, Entry entry, int count)
        {
            FreePieceDef f = entry.Free;
            float dt = Time.unscaledDeltaTime, speed = cfg.FreeRotateSpeed * dt;
            bool shift = GameInput.Held(GameAction.Sprint), ctrl = GameInput.CtrlHeld;
            bool freeRot = GameInput.FreeRotateHeld;
            GameInput.BuildRotateCapture = true;
            // Free rotate: hold middle mouse / Alt and move the mouse (X = turn, Y = tilt; with Ctrl, X = roll). The camera stays put meanwhile.
            if (freeRot)
            {
                Vector2 md = GameInput.RawLook * cfg.FreeMouseRotate;
                if (ctrl) _roll = Mathf.Clamp(_roll + md.x, -89f, 89f);
                else { _yawOffset += md.x; _pitch = Mathf.Clamp(_pitch + md.y, -89f, 89f); }
                if (md.sqrMagnitude > 0f) _adjustShownUntil = Time.unscaledTime + 1.2f;
            }

            // Q / E (and the old Z / X): one 15 degree step per tap, repeating while held.
            int turn = (GameInput.Pressed(GameAction.BuildTurnRight) || GameInput.Pressed(GameAction.BuildRotateRight) ? 1 : 0) - (GameInput.Pressed(GameAction.BuildTurnLeft) || GameInput.Pressed(GameAction.BuildRotateLeft) ? 1 : 0);
            if (ctrl) turn = 0; // Ctrl+Z is undo
            int heldDir = ctrl ? 0 : (GameInput.Held(GameAction.BuildTurnRight) || GameInput.Held(GameAction.BuildRotateRight) ? 1 : 0) - (GameInput.Held(GameAction.BuildTurnLeft) || GameInput.Held(GameAction.BuildRotateLeft) ? 1 : 0);
            if (heldDir == 0 || turn != 0) _turnHeld = 0f;
            else if (!shift)
            {
                float before = _turnHeld;
                _turnHeld += dt;
                if (_turnHeld > cfg.TurnRepeatDelay && Mathf.FloorToInt((_turnHeld - cfg.TurnRepeatDelay) * cfg.TurnRepeatRate) > Mathf.FloorToInt(Mathf.Max(0f, before - cfg.TurnRepeatDelay) * cfg.TurnRepeatRate)) turn = heldDir;
            }

            if (turn != 0 && !shift) { _yawOffset = Mathf.Round((_yawOffset + turn * YawStep) / YawStep) * YawStep; _adjustShownUntil = Time.unscaledTime + 1.2f; }
            if (shift && heldDir != 0) _roll = Mathf.Clamp(_roll + heldDir * speed, -89f, 89f); // old Shift+Z/X roll
            if (GameInput.Held(GameAction.BuildPitchUp)) _pitch = Mathf.Clamp(_pitch + speed, -89f, 89f);
            if (GameInput.Held(GameAction.BuildPitchDown)) _pitch = Mathf.Clamp(_pitch - speed, -89f, 89f);

            int slot = Mathf.Clamp(_selected, 0, _lengthOf.Length - 1);
            if (_lengthOf[slot] <= 0f) _lengthOf[slot] = f.Length;
            float wheel = GameInput.ScrollNotches;
            if (Mathf.Abs(wheel) > 0.3f)
            {
                float sign = Mathf.Sign(wheel);
                if (shift && f.Scalable)
                {
                    _lengthOf[slot] = f.ClampLength(Mathf.Round((_lengthOf[slot] + sign * f.Length * 0.1f) * 20f) / 20f);
                    _adjustShownUntil = Time.unscaledTime + 1.4f;
                }
                else if (ctrl) { _lift = Mathf.Clamp(_lift + sign * 0.2f, 0f, 3f); _adjustShownUntil = Time.unscaledTime + 1.2f; }
                else { _yawOffset = Mathf.Round((_yawOffset + sign * 15f) / 15f) * 15f; _adjustShownUntil = Time.unscaledTime + 1.2f; }
            }

            float length = DebugFreePoseSet && DebugFreeLength > 0f ? DebugFreeLength : _lengthOf[slot];
            Vector3 size = f.LocalSize(length), half = size * 0.5f;
            if (_cam == null) _cam = Camera.main;
            Vector3 eye = _cam != null ? _cam.transform.position : PlayerBridge.Local.Root.position + Vector3.up * 1.6f;
            Vector3 view = _cam != null ? _cam.transform.forward : Vector3.forward;
            Transform self = PlayerBridge.Local.Root;

            // 1. where the crosshair meets the world (not the player's own body)
            bool hitSomething = false;
            float aimRange = Mathf.Max(cfg.FreeAimRange, cfg.FreeReach);
            Vector3 point = eye + view * aimRange, normal = Vector3.up;
            int n = Physics.RaycastNonAlloc(eye, view, AimHits, aimRange, ~0, QueryTriggerInteraction.Ignore);
            float nearest = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                RaycastHit h = AimHits[i];
                if (h.collider is CharacterController || h.collider.transform.IsChildOf(self) || h.distance >= nearest) continue;
                nearest = h.distance;
                point = h.point;
                normal = h.normal;
                hitSomething = true;
                _dbgCol = h.collider;
                _dbgHitPoint = h.point;
            }

            // aimed at an existing piece? (right click picks it up; a plank over a log must not tilt to the log's curve)
            bool aimedPiece = false;
            int aimedId = -1;
            string aimedName = null;
            if (hitSomething)
            {
                for (int i = 0; i < n; i++)
                    if (Mathf.Approximately(AimHits[i].distance, nearest) && BuildBridge.PieceOf(AimHits[i].collider, out aimedId, out aimedName)) { aimedPiece = true; Highlight(aimedId, BuildBridge.PieceRenderers(AimHits[i].collider)); break; }
            }

            if (!aimedPiece) Highlight(-1, null);

            // 2. orientation, then rest the box on the surface
            float yaw = PlayerBridge.Intent.CameraYaw + _yawOffset;
            // every piece lies along the ground / slope / ramp it is aimed at; only another hand-placed piece keeps the old rule (a plank across a log stays level)
            bool align = !aimedPiece || f.Shape == FreeShape.Ramp || f.Shape == FreeShape.Pad || f.Shape == FreeShape.Tyre || f.Shape == FreeShape.Sheet || f.Shape == FreeShape.Barrel;
            Quaternion rot = FreePlaceMath.Orient(yaw, _pitch, _roll, normal, align && hitSomething);
            Vector3 pos = hitSomething ? point + normal * FreePlaceMath.RestOffset(rot, half, normal) : point;
            pos += Vector3.up * _lift;

            bool noLift = false;
            if (DebugFreePoseSet) { pos = DebugFreePosition; rot = Quaternion.Euler(DebugFreeEuler); noLift = true; }

            // 3. snap to other pieces, then make room (rise until the box no longer overlaps the world)
            _snapped = false;
            if (!ctrl && (!noLift || DebugFreeSnap))
            {
                BuildBridge.CollectSnapTargets(_targets);
                _snapped = BuildSnap.Snap(ref pos, ref rot, half, _targets, 0.8f);
            }

            _dbgPos = pos;
            bool room = BuildBridge.IsClear(pos, rot, half);
            if (!room && !noLift) room = BuildBridge.LiftUntilClear(ref pos, rot, half);

            if (DebugFreePoseSet && !room) { Collider bl = BuildProbe.Blocker(pos, rot, half); Debug.Log("[BuildProbe] blocked by " + (bl != null ? bl.name + " (" + bl.GetType().Name + ", layer " + bl.gameObject.layer + ", parent " + (bl.transform.parent != null ? bl.transform.parent.name : "-") + ")" : "?") + " pos=" + pos + " half=" + half); }
            bool afford = BuildBridge.Have(f.ItemId) >= f.ItemCount;
            float distFromPlayer = (pos - self.position).magnitude;
            bool inReach = (hitSomething && distFromPlayer <= cfg.FreeReach + size.z * 0.5f) || DebugFreePoseSet;
            _freeValid = afford && inReach && room;
            _freeStatus = !afford ? "No " + f.ItemId + " left in the car" : !inReach ? (hitSomething ? "Too far: walk closer (" + distFromPlayer.ToString("0") + " m, reach " + cfg.FreeReach.ToString("0") + ")" : "Aim at the ground or a piece") : !room ? (BuildProbe.BlockedReason(pos, rot, half) ?? "No room: something is in the way") : null;
            _cost.Clear();
            _cost.Add(new BuildCost(f.ItemId, f.ItemCount));

            int key = 7000 + _selected * 1000 + Mathf.RoundToInt(length * 20f);
            if (key != _ghostKey)
            {
                _ghostKey = key;
                DestroyGhost();
                f.Generate(_parts, length);
                _ghost = BuildPiecesArt.BuildGhost(_parts, null, out _ghostRenderers);
                _ghostGood = true;
            }

            if (_ghost != null)
            {
                if (_freeValid != _ghostGood)
                {
                    _ghostGood = _freeValid;
                    foreach (Renderer r in _ghostRenderers) r.sharedMaterial = BuildPiecesArt.GhostMaterial(_freeValid);
                }

                _ghost.transform.SetPositionAndRotation(pos, rot);
            }

            if (_adjustShownUntil > Time.unscaledTime && _freeStatus == null)
            {
                float yawShown = Mathf.Repeat(_yawOffset + 180f, 360f) - 180f;
                _freeStatus = f.Name + "  turn " + yawShown.ToString("0") + "\u00b0" + (Mathf.Abs(_pitch) > 0.5f ? "  tilt " + _pitch.ToString("0") + "\u00b0" : "") + (Mathf.Abs(_roll) > 0.5f ? "  roll " + _roll.ToString("0") + "\u00b0" : "") + (f.Scalable ? "  " + length.ToString("0.0") + " m" : "") + (_lift > 0.01f ? "  lift " + _lift.ToString("0.0") + " m" : "");
            }

            Vector3 flat = rot * Vector3.forward; flat.y = 0f;
            UpdateRing(hitSomething ? new Vector3(pos.x, point.y, pos.z) : pos, PlayerBridge.Intent.CameraYaw, flat.sqrMagnitude > 0.0001f ? Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg : yaw, Mathf.Clamp(Mathf.Max(half.x, half.z) + 0.45f, 0.9f, 3.2f), _freeValid, freeRot || _adjustShownUntil > Time.unscaledTime);
            UpdateHud(cfg, entry.Def, count);

            // Only what matters right now: place (or why not), turn, the piece's own extra, pick up / undo, done.
            if (_freeValid) ContextHints.Offer(BuildHud.KeyPlace, "Put down", PromptPriority.Modal, PromptGroup.None);
            else if (!afford || !room) ContextHints.Offer(BuildHud.KeyPlace, "Can't put here", PromptPriority.Modal, PromptGroup.None);
            else ContextHints.Offer("Walk", "Closer", PromptPriority.Modal, PromptGroup.None);
            ContextHints.Offer("Wheel", "Turn", PromptPriority.Modal, PromptGroup.None);
            if (f.Scalable) ContextHints.Offer("Shift+Wheel", "Length", PromptPriority.Modal, PromptGroup.None);
            if (aimedPiece) ContextHints.Offer("RMB", "Remove " + aimedName, PromptPriority.Modal, PromptGroup.None);
            else ContextHints.Offer(GameInput.Label(GameAction.BuildUndo), "Undo", PromptPriority.Modal, PromptGroup.None);
            ContextHints.Offer(BuildHud.KeyExit, "Done", PromptPriority.Modal, PromptGroup.None);

            if (GameInput.SecondaryPressed && aimedPiece) BuildBridge.RequestDeconstruct(aimedId);
            if (GameInput.Pressed(GameAction.BuildUndo) || GameInput.CtrlZPressed) BuildBridge.RequestUndo();
            if ((GameInput.PrimaryPressed && (Cursor.lockState == CursorLockMode.Locked || TestCursorLocked)) || DebugPlaceNow)
            {
                DebugPlaceNow = false;
                if (!_freeValid) Toast(_freeStatus, ToastTone.Warn);
                else BuildBridge.RequestPlaceFree(f.Kind, pos, rot, length);
            }
        }

        /// <summary>
        /// Two-click rope: aim at an anchor (ground, tree, post, wall, the bus), click; aim at the second, click. The ghost line shows the span and sag, green when the host
        /// would accept it. A tow line wants one end on the bus. RMB or changing piece cancels the first click.
        /// </summary>
        private void UpdateRope(BuildConfig cfg, Entry entry, int count)
        {
            RopeKind kind = entry.RopeKind;
            if (_ghost != null) DestroyGhost();
            if (_cam == null) _cam = Camera.main;
            Vector3 eye = _cam != null ? _cam.transform.position : PlayerBridge.Local.Root.position + Vector3.up * 1.6f;
            Vector3 view = _cam != null ? _cam.transform.forward : Vector3.forward;
            Transform self = PlayerBridge.Local.Root;
            bool hit = false, onBus = false;
            Vector3 point = eye + view * 8f, local = default;
            int n = Physics.RaycastNonAlloc(eye, view, AimHits, 40f, ~0, QueryTriggerInteraction.Ignore);
            float nearest = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                RaycastHit h = AimHits[i];
                if (h.collider is CharacterController || h.collider.transform.IsChildOf(self) || h.distance >= nearest) continue;
                nearest = h.distance;
                point = h.point + h.normal * 0.05f;
                hit = true;
                onBus = RopeBridge.BusAnchor(h.collider, point, out local);
            }

            if (DebugRopeSet) { point = DebugRopeEnd; hit = true; onBus = DebugRopeEndOnBus; if (onBus) local = DebugRopeEndLocal; }
            byte mask = 0;
            Vector3 aW = _ropeA, bW = point, aSend = _ropeA, bSend = onBus ? local : point;
            if (_ropeHasA && _ropeAOnBus) mask |= 1;
            if (onBus) mask |= 2;
            if (_ropeHasA && _ropeAOnBus) { RopeBridge.ResolveEnds(_ropeA, point, 1, out aW, out _); aSend = _ropeA; }

            RopeVerdict verdict = RopeVerdict.None;
            float span = 0f, drop = 0f;
            int cost = RopeMath.Cost(kind, 8f);
            if (!_ropeHasA)
            {
                if (!hit) verdict = RopeVerdict.TooFar;
                _freeStatus = !hit ? "Aim at an anchor" : kind == RopeKind.Zipline ? "Click the HIGH end (a tree, post or the bus roof)" : "Click the bus to tie the winch end";
                _freeValid = hit;
            }
            else
            {
                span = (bW - aW).magnitude;
                drop = Mathf.Abs(bW.y - aW.y);
                cost = RopeMath.Cost(kind, span);
                verdict = hit ? RopeBridge.Check(kind, aW, bW, mask) : RopeVerdict.TooFar;
                if (verdict == RopeVerdict.None && !RopeBridge.IsClear(aW, bW)) verdict = RopeVerdict.Blocked;
                if (verdict == RopeVerdict.None && Mathf.Min((aW - self.position).magnitude, (bW - self.position).magnitude) > 26f && !DebugRopeSet) verdict = RopeVerdict.TooFar;
                if (verdict == RopeVerdict.None && BuildBridge.Have(BuildItems.Rope) < cost) verdict = RopeVerdict.NoRope;
                _freeValid = verdict == RopeVerdict.None;
                _freeStatus = _freeValid ? RopeMath.Status(kind, span, drop) : RopeMath.Reason(verdict);
            }

            _cost.Clear();
            _cost.Add(new BuildCost(BuildItems.Rope, cost));

            // ghost: a marker at the first anchor, a sagging line once there are two
            if (_ropeGhost == null)
            {
                _ropeGhost = new GameObject("RopeGhost");
                _ropeLine = _ropeGhost.AddComponent<LineRenderer>();
                _ropeLine.positionCount = _ropePts.Length;
                _ropeLine.widthMultiplier = 0.09f;
                _ropeLine.numCapVertices = 4;
                _ropeLine.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _ropeLine.receiveShadows = false;
                var knot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(knot.GetComponent<Collider>());
                knot.name = "Knot";
                knot.transform.SetParent(_ropeGhost.transform, false);
                knot.transform.localScale = Vector3.one * 0.34f;
            }

            Material gm = BuildPiecesArt.GhostMaterial(_freeValid);
            _ropeLine.sharedMaterial = gm;
            foreach (Renderer r in _ropeGhost.GetComponentsInChildren<MeshRenderer>()) r.sharedMaterial = gm;
            Vector3 a = _ropeHasA ? aW : point, b = point;
            float sag = RopeMath.Sag(kind, (b - a).magnitude);
            for (int i = 0; i < _ropePts.Length; i++) _ropePts[i] = RopeMath.Point(a, b, sag, i / (_ropePts.Length - 1f));
            _ropeLine.SetPositions(_ropePts);
            _ropeLine.enabled = _ropeHasA;
            _ropeGhost.transform.GetChild(0).position = point;

            UpdateHud(cfg, entry.Def, count);
            ContextHints.Offer(BuildHud.KeyPlace, _ropeHasA ? "Tie off" : "First anchor", PromptPriority.Modal, PromptGroup.None);
            if (_ropeHasA) ContextHints.Offer("RMB", "Cancel", PromptPriority.Modal, PromptGroup.None);
            ContextHints.Offer(BuildHud.KeyExit, "Done", PromptPriority.Modal, PromptGroup.None);
            if (GameInput.SecondaryPressed && _ropeHasA) { _ropeHasA = false; return; }
            if (GameInput.Pressed(GameAction.BuildUndo) || GameInput.CtrlZPressed) BuildBridge.RequestUndo();
            if ((GameInput.PrimaryPressed && (Cursor.lockState == CursorLockMode.Locked || TestCursorLocked)) || DebugPlaceNow)
            {
                DebugPlaceNow = false;
                if (!_ropeHasA)
                {
                    if (!hit) { Toast("Aim at something to tie to", ToastTone.Warn); return; }
                    _ropeHasA = true;
                    _ropeAOnBus = onBus;
                    _ropeA = onBus ? local : point;
                    _hudSignature = -1;
                }
                else if (!_freeValid) Toast(_freeStatus, ToastTone.Warn);
                else
                {
                    RopeBridge.Place(kind, aSend, bSend, mask);
                    _ropeHasA = false;
                    _hudSignature = -1;
                }
            }
        }

        /// <summary>Tour: with <see cref="DebugRopeSet"/> the ray is replaced by this point (and optionally a bus-local one).</summary>
        public static bool DebugRopeSet, DebugRopeEndOnBus;
        public static Vector3 DebugRopeEnd, DebugRopeEndLocal;

        private void TryPlace(BuildPieceDef def, Vector3 origin, float yaw)
        {
            if (!_result.Valid)
            {
                Toast(_result.Reason, ToastTone.Warn);
                return;
            }

            BuildBridge.RequestBuild(def.Kind, _variant[_selected], origin, yaw);
        }

        private void UpdateDeconstruct(BuildConfig cfg)
        {
            bool near = BuildBridge.FindNearestPiece(PlayerBridge.Local.Root.position, cfg.DeconstructReach, out int targetId, out string targetName);
            if (near && GameInput.Held(GameAction.Interact))
            {
                _deconstructHeld += Time.deltaTime;
                BuildHud.DeconstructProgress = Mathf.Clamp01(_deconstructHeld / cfg.DeconstructHoldSeconds);
                BuildHud.DeconstructTarget = targetName;
                if (_deconstructHeld >= cfg.DeconstructHoldSeconds)
                {
                    BuildBridge.RequestDeconstruct(targetId);
                    _deconstructHeld = -0.6f; // a short pause so one hold takes apart one piece
                }
            }
            else
            {
                _deconstructHeld = Mathf.Min(0f, _deconstructHeld);
                if (_deconstructHeld < 0f) _deconstructHeld = Mathf.Min(0f, _deconstructHeld + Time.deltaTime);
                BuildHud.DeconstructProgress = -1f;
            }

            BuildHud.Version += BuildHud.DeconstructProgress >= 0f ? 1 : 0;
        }

        private void OfferHints(BuildPieceDef def)
        {
            ContextHints.Offer(BuildHud.KeyPlace, "Place", PromptPriority.Modal, PromptGroup.None);
            ContextHints.Offer(BuildHud.KeyRotate, "Rotate", PromptPriority.Modal, PromptGroup.None);
            ContextHints.Offer(BuildHud.KeyPiece, "Piece", PromptPriority.Modal, PromptGroup.None);
            if (def.VariantCount > 1) ContextHints.Offer(BuildHud.KeyVariant, "Angle", PromptPriority.Modal, PromptGroup.None);
            ContextHints.Offer(BuildHud.KeyExit, "Done", PromptPriority.Modal, PromptGroup.None);
        }

        private void Toast(string text, ToastTone tone)
        {
            if (Time.unscaledTime < _nextToast) return;
            _nextToast = Time.unscaledTime + 1.2f;
            HudEvents.Toast.Raise(new HudToast(text, tone));
        }

        // ---- ghost ---------------------------------------------------------------------------------------------------------

        private void UpdateGhost(BuildConfig cfg, BuildPieceDef def, bool afford)
        {
            float length = _result.Valid && BuildConfig.IsBridge(def.Kind) ? _result.Length : BuildLayout.PieceLength(def, def.MaxSpan);
            int key = (_selected * 31 + _variant[_selected]) * 1000 + Mathf.RoundToInt(length * 4f);
            if (BuildConfig.IsBridge(def.Kind) && !_result.Valid) key = -1; // nothing to show while there is no gap
            if (key != _ghostKey)
            {
                _ghostKey = key;
                DestroyGhost();
                if (key != -1)
                {
                    BuildLayout.Generate(def, length, _variant[_selected], _parts);
                    _ghost = BuildPiecesArt.BuildGhost(_parts, null, out _ghostRenderers);
                    _ghostGood = true;
                }
            }

            if (_ghost == null) return;
            bool good = _result.Valid && afford;
            if (good != _ghostGood)
            {
                _ghostGood = good;
                foreach (Renderer r in _ghostRenderers) r.sharedMaterial = BuildPiecesArt.GhostMaterial(good);
            }

            Vector3 pos = _result.Position;
            Quaternion rot = _result.Rotation;
            if (!_result.Valid)
            {
                pos = PlayerBridge.Local.Root.position + Quaternion.Euler(0f, _result.YawDegrees, 0f) * Vector3.forward * 4f;
                rot = Quaternion.Euler(0f, _result.YawDegrees, 0f);
            }

            _ghost.transform.SetPositionAndRotation(pos, rot);
        }

        private int _hot = -1;
        private Renderer[] _hotRenderers;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        private MaterialPropertyBlock _hotBlock;

        /// <summary>The piece under the crosshair glows red-orange (RMB removes it); null clears it.</summary>
        private void Highlight(int id, Renderer[] renderers)
        {
            if (id == _hot) return;
            if (_hotRenderers != null) foreach (Renderer r in _hotRenderers) if (r != null) r.SetPropertyBlock(null);
            _hot = id;
            _hotRenderers = null;
            if (id < 0 || renderers == null) return;
            _hotRenderers = renderers;
            _hotBlock = _hotBlock ?? new MaterialPropertyBlock();
            foreach (Renderer r in _hotRenderers)
            {
                if (r == null || r is LineRenderer) continue;
                Material m = r.sharedMaterial;
                Color c = m != null && m.HasProperty(BaseColorId) ? m.GetColor(BaseColorId) : Color.white;
                r.GetPropertyBlock(_hotBlock);
                _hotBlock.SetColor(BaseColorId, Color.Lerp(c, new Color(1f, 0.35f, 0.2f), 0.55f));
                _hotBlock.SetColor(EmissionId, new Color(0.9f, 0.25f, 0.1f) * 0.8f);
                r.SetPropertyBlock(_hotBlock);
            }
        }

        private LineRenderer _ring, _ringArrow;
        private bool _ringGood = true;
        private readonly Vector3[] _ringPts = new Vector3[24 * 3 + 1];
        private readonly Vector3[] _arrowPts = new Vector3[5];

        /// <summary>Turn dial under the ghost: a ring with a tick every 15 degrees (ticks are relative to the camera, so the arrow sits exactly on a tick after a wheel / Q E step) and an arrow showing where the piece faces.</summary>
        private void UpdateRing(Vector3 center, float camYaw, float pieceYaw, float radius, bool good, bool emphasise)
        {
            if (_ring == null)
            {
                _ring = MakeLine("BuildTurnRing", 0.05f);
                _ringArrow = MakeLine("BuildTurnArrow", 0.09f);
            }

            if (good != _ringGood || _ring.sharedMaterial == null)
            {
                _ringGood = good;
                _ring.sharedMaterial = _ringArrow.sharedMaterial = BuildPiecesArt.GhostMaterial(good);
            }

            _ring.widthMultiplier = emphasise ? 1.6f : 1f;
            Vector3 c = center + Vector3.up * 0.06f;
            int idx = 0;
            for (int k = 0; k < 24; k++)
            {
                float a0 = (camYaw + k * 15f) * Mathf.Deg2Rad, a1 = (camYaw + (k + 1) * 15f) * Mathf.Deg2Rad;
                Vector3 on = c + new Vector3(Mathf.Sin(a0), 0f, Mathf.Cos(a0)) * radius;
                Vector3 outer = c + new Vector3(Mathf.Sin(a0), 0f, Mathf.Cos(a0)) * (radius + (k % 6 == 0 ? 0.28f : 0.14f));
                _ringPts[idx++] = on;
                _ringPts[idx++] = outer;
                _ringPts[idx++] = on;
            }

            _ringPts[idx] = _ringPts[0];
            _ring.positionCount = _ringPts.Length;
            _ring.SetPositions(_ringPts);
            float p = pieceYaw * Mathf.Deg2Rad;
            Vector3 dir = new Vector3(Mathf.Sin(p), 0f, Mathf.Cos(p)), side = new Vector3(dir.z, 0f, -dir.x);
            Vector3 tip = c + dir * (radius + 0.5f);
            _arrowPts[0] = c;
            _arrowPts[1] = tip;
            _arrowPts[2] = tip - dir * 0.3f + side * 0.2f;
            _arrowPts[3] = tip;
            _arrowPts[4] = tip - dir * 0.3f - side * 0.2f;
            _ringArrow.positionCount = 5;
            _ringArrow.SetPositions(_arrowPts);
        }

        private static LineRenderer MakeLine(string name, float width)
        {
            var go = new GameObject(name);
            LineRenderer lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.widthMultiplier = 1f;
            lr.startWidth = lr.endWidth = width;
            lr.numCornerVertices = 2;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.alignment = LineAlignment.View;
            return lr;
        }

        private void DestroyGhost()
        {
            if (_ring != null) { Destroy(_ring.gameObject); _ring = null; }
            if (_ringArrow != null) { Destroy(_ringArrow.gameObject); _ringArrow = null; }
            if (_ropeGhost != null) { Destroy(_ropeGhost); _ropeGhost = null; _ropeLine = null; }
            if (_ghost == null) return;
            foreach (MeshFilter f in _ghost.GetComponentsInChildren<MeshFilter>()) if (f.sharedMesh != null) Destroy(f.sharedMesh);
            Destroy(_ghost);
            _ghost = null;
        }

        // ---- HUD -----------------------------------------------------------------------------------------------------------

        private void UpdateHud(BuildConfig cfg, BuildPieceDef def, int count)
        {
            string status = _curFree != null || _curRope ? _freeStatus : _result.Valid ? (BuildConfig.IsBridge(def.Kind) ? "Spans " + _result.Span.ToString("0.0") + " m: ready" : "Ready") : _result.Reason;
            int sig = _selected * 7 + _variant[_selected] * 131 + ((_curFree != null || _curRope ? _freeValid : _result.Valid) ? 1 : 0) + (status != null ? status.GetHashCode() * 17 : 0);
            for (int i = 0; i < _cost.Count; i++) sig = sig * 31 + BuildBridge.Have(_cost[i].ItemId) + _cost[i].Count * 1000;
            sig = sig * 31 + Mathf.RoundToInt(_lengthOf[Mathf.Clamp(_selected, 0, _lengthOf.Length - 1)] * 20f);
            if (sig == _hudSignature) return;
            _hudSignature = sig;

            BuildHud.PieceCount = count;
            for (int i = 0; i < count; i++)
            {
                BuildHud.PieceNames[i] = _entries[i].Def.Name;
                BuildHud.PieceItemKeys[i] = _entries[i].Rope ? BuildItems.Rope : _entries[i].Free != null ? _entries[i].Free.ItemId : null;
                bool ok = true;
                if (_entries[i].Rope)
                {
                    BuildHud.Counts[i] = BuildBridge.Have(BuildItems.Rope);
                    ok = BuildHud.Counts[i] >= (_entries[i].RopeKind == RopeKind.Zipline ? 2 : 1);
                }
                else if (_entries[i].Free != null)
                {
                    BuildHud.Counts[i] = BuildBridge.Have(_entries[i].Free.ItemId);
                    ok = BuildHud.Counts[i] >= _entries[i].Free.ItemCount;
                }
                else
                {
                    cfg.CostFor(_entries[i].Def.Kind, _entries[i].Def.CostReferenceLength, _cost);
                    foreach (BuildCost c in _cost) if (BuildBridge.Have(c.ItemId) < c.Count) ok = false;
                    BuildHud.PieceItemKeys[i] = _cost.Count > 0 ? _cost[0].ItemId : null;
                }

                BuildHud.Affordable[i] = ok;
            }

            BuildHud.Selected = _selected;
            BuildHud.Title = def.Name;
            BuildHud.Blurb = def.Blurb;
            BuildHud.KeyPiece = "1-" + count;
            BuildHud.Variant = _curRope ? null : _curFree != null ? "Held " + _carryDistance.ToString("0.0") + " m out" : def.VariantCount > 1 ? "Angle " + Mathf.RoundToInt(BuildLayout.RampAngle(def, _variant[_selected])) + " deg" : null;
            if (!_curRope) cfg.CostFor(def.Kind, _curFree != null ? 1f : _result.Valid ? _result.Length : (BuildConfig.IsBridge(def.Kind) ? def.CostReferenceLength : BuildLayout.PieceLength(def, def.MaxSpan)), _cost);
            BuildHud.CostCount = Mathf.Min(_cost.Count, BuildHud.MaxCost);
            for (int i = 0; i < BuildHud.CostCount; i++) BuildHud.Cost[i] = new BuildHud.CostLine { Item = _cost[i].ItemId, Need = _cost[i].Count, Have = BuildBridge.Have(_cost[i].ItemId) };
            BuildHud.Valid = _curFree != null || _curRope ? _freeValid : _result.Valid;
            BuildHud.Status = status;
            _lastStatus = status;
            BuildHud.Touch();
        }

    }
}
