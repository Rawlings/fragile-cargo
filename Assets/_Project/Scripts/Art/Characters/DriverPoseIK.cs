using FragileCargo.Core;
using UnityEngine;

namespace FragileCargo.Game.Art
{
    /// <summary>
    /// Seated pose layer for a humanoid character (sits on the Animator's GameObject; the controller layer needs "IK Pass" for the head look): while the animator's "Seated" bool is set and a
    /// bus is within reach, after the animator has run it (1) slides the avatar so its hip bone sits on the seat's <see cref="BusSeatLayout"/> anchor and turns it to the seat's facing,
    /// (2) stands the spine up against the backrest (the head keeps the animator's look), (3) solves both arms with an analytic two-bone IK: the driver's palms wrap the steering wheel
    /// rim at 9 and 3 (the grips are children of the wheel, so the hands turn with it), passengers rest their hands on their thighs, and the wrist orientation is built from the
    /// hand's own finger axes so the fingers follow the rim and the wrists never cross, (4) puts both feet on the pedals / floor. The head looks down the road, a little into the steering.
    /// Visual only; reads the bus art, never writes physics. Slot comes from an <see cref="ISeatSlot"/> on a parent (default 0 = driver).
    /// </summary>
    [RequireComponent(typeof(Animator))]
    [DefaultExecutionOrder(200)]
    public sealed class DriverPoseIK : MonoBehaviour
    {
        private static readonly int SeatedId = Animator.StringToHash("Seated");
        private const float Reach = 9f;
        private const float BackLean = 5f; // degrees the spine leans back against the rest

        /// <summary>Dev override (AvatarLineup): seat slot to use when no <see cref="ISeatSlot"/> is found on a parent.</summary>
        public int SlotOverride = -1;

        private Animator _anim;
        private CarBodyArt _car;
        private float _weight, _lookYaw, _nextSearch;
        private Vector3 _baseLocalPos;
        private Quaternion _baseLocalRot;
        private int _slot;
        private Transform _hips, _spine, _neck, _head;
        private Transform _lUp, _lLow, _lHand, _rUp, _rLow, _rHand;
        private Transform _lThigh, _lCalf, _lFoot, _lToes, _rThigh, _rCalf, _rFoot, _rToes;
        private HandFrame _lFrame, _rFrame;
        private bool _bones;
        // ---- life: where the head looks (glances at the road, mirrors, other riders, the window), body sway with the bus, fidgets, breathing ----
        private static readonly System.Collections.Generic.List<DriverPoseIK> Sitters = new System.Collections.Generic.List<DriverPoseIK>();
        private enum Gaze { Road, Mirror, Rider, Window, Dash }
        private System.Random _rng;
        private Gaze _gaze;
        private float _gazeUntil, _nextFidget, _fidgetStart = -10f, _fidgetDur = 1.6f, _fidgetYaw, _fidgetRoll;
        private Vector3 _lookWorld;
        private bool _lookInit;
        private float _swayRoll, _swayPitch;
        private int _riderPick;
        private bool IsSeated => _weight > 0.5f && _car != null;
        private void OnEnable() { if (!Sitters.Contains(this)) Sitters.Add(this); }
        private void OnDisable() { Sitters.Remove(this); }
        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { Sitters.Clear(); }
        private readonly Transform[][] _fingersL = new Transform[5][], _fingersR = new Transform[5][];   // thumb, index, middle, ring, little: 3 joints each
        private static readonly float[][] CurlWheel = { new[] { 10f, 22f, 25f }, new[] { 52f, 72f, 40f }, new[] { 58f, 76f, 40f }, new[] { 62f, 76f, 38f }, new[] { 64f, 72f, 34f } };
        private static readonly float[][] CurlRest = { new[] { 6f, 8f, 8f }, new[] { 18f, 24f, 14f }, new[] { 22f, 26f, 14f }, new[] { 26f, 28f, 14f }, new[] { 30f, 28f, 14f } };

        /// <summary>The hand's own axes (fingers, palm normal) and where its grip point sits, in the hand bone's frame; measured once from the rig so any humanoid works.</summary>
        private struct HandFrame
        {
            public bool Valid;
            public Quaternion Local;  // LookRotation(fingers, palm) in the hand bone's local frame
            public Vector3 Grip;      // wrist -> palm point, in hand axes (world metres)
        }

        private void Awake()
        {
            _anim = GetComponent<Animator>();
            _baseLocalPos = transform.localPosition;
            _baseLocalRot = transform.localRotation;
        }

        private void CacheBones()
        {
            _bones = true;
            Transform B(HumanBodyBones b) => _anim.GetBoneTransform(b);
            _hips = B(HumanBodyBones.Hips); _spine = B(HumanBodyBones.Spine); _neck = B(HumanBodyBones.Neck); _head = B(HumanBodyBones.Head);
            _lUp = B(HumanBodyBones.LeftUpperArm); _lLow = B(HumanBodyBones.LeftLowerArm); _lHand = B(HumanBodyBones.LeftHand);
            _rUp = B(HumanBodyBones.RightUpperArm); _rLow = B(HumanBodyBones.RightLowerArm); _rHand = B(HumanBodyBones.RightHand);
            _lThigh = B(HumanBodyBones.LeftUpperLeg); _lCalf = B(HumanBodyBones.LeftLowerLeg); _lFoot = B(HumanBodyBones.LeftFoot); _lToes = B(HumanBodyBones.LeftToes);
            _rThigh = B(HumanBodyBones.RightUpperLeg); _rCalf = B(HumanBodyBones.RightLowerLeg); _rFoot = B(HumanBodyBones.RightFoot); _rToes = B(HumanBodyBones.RightToes);
            _lFrame = MeasureHand(true, _lHand, B(HumanBodyBones.LeftMiddleProximal), B(HumanBodyBones.LeftIndexProximal), B(HumanBodyBones.LeftLittleProximal));
            _rFrame = MeasureHand(false, _rHand, B(HumanBodyBones.RightMiddleProximal), B(HumanBodyBones.RightIndexProximal), B(HumanBodyBones.RightLittleProximal));
            CacheFingers(_fingersL, true); CacheFingers(_fingersR, false);
            Debug.Log("[SEATIK] bones ok hips=" + (_hips != null) + " lHandFrame=" + _lFrame.Valid + " rHandFrame=" + _rFrame.Valid + " slot=" + _slot);
        }

        private void CacheFingers(Transform[][] dst, bool left)
        {
            string side = left ? "Left" : "Right";
            string[] names = { "Thumb", "Index", "Middle", "Ring", "Little" };
            string[] joints = { "Proximal", "Intermediate", "Distal" };
            for (int f = 0; f < 5; f++)
            {
                dst[f] = new Transform[3];
                for (int j = 0; j < 3; j++)
                    if (System.Enum.TryParse(side + names[f] + joints[j], out HumanBodyBones hb)) dst[f][j] = _anim.GetBoneTransform(hb);
            }
        }

        /// <summary>Curls every finger joint towards the palm normal (world-space axis = fingers x palm), proximal first so children inherit the parent's curl: a gripping / resting hand instead of a straight fist.</summary>
        private static void Curl(Transform hand, Transform[][] fingers, float[][] angles, Vector3 palm, float w)
        {
            if (hand == null || fingers[2] == null || fingers[2][0] == null) return;
            for (int f = 0; f < 5; f++)
            {
                Transform[] chain = fingers[f];
                if (chain == null || chain[0] == null) continue;
                for (int j = 0; j < 3; j++)
                {
                    Transform b = chain[j];
                    if (b == null) continue;
                    Transform next = j < 2 ? chain[j + 1] : null;
                    Vector3 dir = next != null ? next.position - b.position : b.position - (j > 0 && chain[j - 1] != null ? chain[j - 1].position : hand.position);
                    if (dir.sqrMagnitude < 1e-10f) continue;
                    dir.Normalize();
                    Vector3 n = Vector3.ProjectOnPlane(palm, dir);
                    if (n.sqrMagnitude < 1e-6f) continue;
                    Vector3 axis = Vector3.Cross(dir, n.normalized);
                    b.rotation = Quaternion.AngleAxis(angles[f][j] * w * (f == 0 ? 0.8f : 1f), axis.normalized) * b.rotation;
                }
            }
        }

        private static HandFrame MeasureHand(bool left, Transform hand, Transform middle, Transform index, Transform little)
        {
            var f = new HandFrame();
            if (hand == null || middle == null || index == null || little == null) return f;
            Vector3 fingers = middle.position - hand.position;
            Vector3 across = index.position - little.position; // pinky -> index (thumb side)
            if (fingers.sqrMagnitude < 1e-8f || across.sqrMagnitude < 1e-8f) return f;
            // palm normal: T-pose left hand fingers +x, thumb side +z, palm down = fingers x across; the right hand mirrors it
            Vector3 palm = left ? Vector3.Cross(fingers, across) : Vector3.Cross(across, fingers);
            if (palm.sqrMagnitude < 1e-10f) return f;
            Vector3 fl = hand.InverseTransformDirection(fingers.normalized), nl = hand.InverseTransformDirection(palm.normalized);
            f.Local = Quaternion.LookRotation(fl, nl);
            Vector3 gripWorld = fingers * 0.7f + palm.normalized * 0.02f; // the rim sits in the curl of the fingers, a little palm-side of the knuckle line
            f.Grip = hand.InverseTransformDirection(gripWorld);
            f.Valid = true;
            return f;
        }

        private CarBodyArt FindCar()
        {
            CarBodyArt best = null;
            float bestD = Reach * Reach;
            for (int i = 0; i < CarBodyArt.All.Count; i++)
            {
                CarBodyArt c = CarBodyArt.All[i];
                if (c == null || c.SeatHip[0] == null) continue;
                float d = (c.transform.position - transform.position).sqrMagnitude;
                if (d < bestD) { bestD = d; best = c; }
            }
            return best;
        }

        private void OnAnimatorIK(int layer)
        {
            if (_anim == null || !_anim.isHuman) return;
            bool seated = _anim.GetBool(SeatedId);
            if (seated && (_car == null || Time.time >= _nextSearch))
            {
                _car = FindCar(); _nextSearch = Time.time + 1f;
                var s = GetComponentInParent<ISeatSlot>();
                _slot = Mathf.Clamp(s != null ? s.SeatSlot : SlotOverride >= 0 ? SlotOverride : 0, 0, BusSeatLayout.Count - 1);
            }
            // sit down over ~0.6 s, stand up over ~0.45 s (eased in LateUpdate): no teleport onto the seat
            _weight = Mathf.MoveTowards(_weight, seated && _car != null ? 1f : 0f, Time.deltaTime * (seated ? 1.7f : 2.2f));
            if (_weight <= 0.001f) { WalkLook(); return; }
            _walkLook = 0f;

            // head: the road ahead most of the time, leading into corners; now and then the mirror, a passenger, the window or the dash
            if (_rng == null) _rng = new System.Random(7919 * (_slot + 3));
            Quaternion seatRot = _car.SeatHip[_slot].rotation;
            Transform head = _anim.GetBoneTransform(HumanBodyBones.Head);
            Vector3 hp = head != null ? head.position : transform.position + Vector3.up * 1.4f;
            if (Time.time >= _gazeUntil) PickGaze(seatRot);
            float steer = _slot == 0 ? _car.SteerDegrees : 0f;
            float lead = Mathf.Clamp(steer * 1.2f + _car.LocalAccel.x * 1.1f, -32f, 32f);      // eyes go to the apex before the wheel does
            _lookYaw = Mathf.Lerp(_lookYaw, lead, 1f - Mathf.Exp(-5f * Time.deltaTime));
            Vector3 target = GazePoint(seatRot, hp);
            float rate = _gaze == Gaze.Road ? 4.5f : 9f;
            if (!_lookInit) { _lookWorld = target; _lookInit = true; }
            _lookWorld = Vector3.Lerp(_lookWorld, target, 1f - Mathf.Exp(-rate * Time.deltaTime));
            _anim.SetLookAtWeight(_weight, _gaze == Gaze.Road ? 0.12f : 0.3f, 0.9f, 0.35f, 0.7f);
            _anim.SetLookAtPosition(_lookWorld);
        }

        private float _walkLook;
        private Vector3 _walkLookPos;
        /// <summary>On foot: glance at the nearest other rider within 5 m, otherwise ease the head back to the animation's own (forward).</summary>
        private void WalkLook()
        {
            Transform best = null; float bd = 25f;
            Transform mine = _anim.GetBoneTransform(HumanBodyBones.Head);
            if (mine == null) return;
            for (int i = 0; i < Sitters.Count; i++)
            {
                var o = Sitters[i];
                if (o == null || o == this) continue;
                Transform h = o._anim != null ? o._anim.GetBoneTransform(HumanBodyBones.Head) : null;
                if (h == null) continue;
                float d = (h.position - mine.position).sqrMagnitude;
                Vector3 to = h.position - mine.position; to.y = 0f;
                if (d < bd && Vector3.Angle(transform.forward, to) < 100f) { bd = d; best = h; }
            }
            if (best != null) _walkLookPos = best.position;
            _walkLook = Mathf.MoveTowards(_walkLook, best != null ? 1f : 0f, Time.deltaTime * 2.5f);
            if (_walkLook <= 0.001f) return;
            _anim.SetLookAtWeight(_walkLook * 0.8f, 0.15f, 0.7f, 0.2f, 0.6f);
            _anim.SetLookAtPosition(_walkLookPos);
        }

        private float Rand(float a, float b) => a + (float)_rng.NextDouble() * (b - a);

        private void PickGaze(Quaternion seatRot)
        {
            double r = _rng.NextDouble();
            bool driver = _slot == 0;
            if (driver) _gaze = r < 0.74 ? Gaze.Road : r < 0.84 ? Gaze.Mirror : r < 0.94 ? Gaze.Rider : Gaze.Dash;
            else _gaze = r < 0.42 ? Gaze.Road : r < 0.68 ? Gaze.Window : r < 0.90 ? Gaze.Rider : Gaze.Dash;
            if (_gaze == Gaze.Rider) { _riderPick = _rng.Next(0, 8); if (!OtherRider(out _)) _gaze = Gaze.Road; }
            if (driver && _gaze == Gaze.Road) _gazeUntil = Time.time + Rand(3f, 7f);
            else if (_gaze == Gaze.Road) _gazeUntil = Time.time + Rand(2f, 5f);
            else _gazeUntil = Time.time + Rand(0.9f, 2.2f);
            if (_gaze == Gaze.Mirror) _gazeUntil = Time.time + Rand(0.6f, 1.1f);
        }

        /// <summary>Another seated rider in the same bus (picked by index so the choice is stable across a glance).</summary>
        private bool OtherRider(out DriverPoseIK other)
        {
            other = null;
            int n = 0;
            for (int i = 0; i < Sitters.Count; i++) { var o = Sitters[i]; if (o != this && o != null && o.IsSeated && o._car == _car && o._head != null) n++; }
            if (n == 0) return false;
            int want = _riderPick % n;
            for (int i = 0; i < Sitters.Count; i++)
            {
                var o = Sitters[i];
                if (o == this || o == null || !o.IsSeated || o._car != _car || o._head == null) continue;
                if (want-- == 0) { other = o; return true; }
            }
            return false;
        }

        private Vector3 GazePoint(Quaternion seatRot, Vector3 hp)
        {
            Vector3 up = seatRot * Vector3.up, fwd = seatRot * Vector3.forward, right = seatRot * Vector3.right;
            Quaternion busRot = _car.ArtRoot != null ? _car.ArtRoot.rotation : seatRot;
            switch (_gaze)
            {
                case Gaze.Mirror: // the left wing mirror, forward and out
                    return hp + busRot * new Vector3(-0.9f, -0.05f, 0.6f).normalized * 6f;
                case Gaze.Rider:
                    if (OtherRider(out DriverPoseIK o) && o._head != null) return o._head.position;
                    break;
                case Gaze.Window:
                    {
                        Vector3 side = _slot == 2 ? -Vector3.right : Vector3.right;
                        Vector3 dir = (busRot * (side * 1.0f + Vector3.forward * (_slot == 3 ? -0.2f : 0.25f))).normalized;
                        return hp + dir * 12f;
                    }
                case Gaze.Dash:
                    return hp + (fwd * 0.55f - up * 0.45f);
            }
            Vector3 d = Quaternion.AngleAxis(_lookYaw, up) * fwd;
            return hp + d * 12f;
        }

        private void LateUpdate()
        {
            if (_anim == null || !_anim.isHuman) return;
            if (_weight <= 0.001f)
            {
                // released: ease the slide / turn back out
                if (transform.localPosition != _baseLocalPos || transform.localRotation != _baseLocalRot)
                {
                    transform.localPosition = Vector3.MoveTowards(transform.localPosition, _baseLocalPos, 3f * Time.deltaTime);
                    transform.localRotation = Quaternion.RotateTowards(transform.localRotation, _baseLocalRot, 360f * Time.deltaTime);
                }
                return;
            }
            if (_car == null) return;
            if (!_bones) CacheBones();
            if (_hips == null || _head == null) return;
            float w = _weight * _weight * (3f - 2f * _weight);   // smoothstep: sit/stand eases in and out
            Transform hipAnchor = _car.SeatHip[_slot];
            Quaternion seatRot = hipAnchor.rotation;
            Vector3 up = seatRot * Vector3.up, fwd = seatRot * Vector3.forward, right = seatRot * Vector3.right;

            // (1) hip on the seat, facing along it
            float rootYaw = Vector3.SignedAngle(Vector3.ProjectOnPlane(transform.forward, up), fwd, up);
            transform.RotateAround(_hips.position, up, rootYaw * w);
            transform.position += (hipAnchor.position - _hips.position) * w + up * (0.10f * Mathf.Sin(Mathf.PI * w)); // a small hop-arc over the seat edge instead of a straight glide

            // (2) spine stands up against the backrest; the head keeps the animator's look
            Transform top = _neck != null ? _neck : _head;
            Vector3 cur = (top.position - _hips.position).normalized;
            Vector3 want = up * Mathf.Cos(BackLean * Mathf.Deg2Rad) - fwd * Mathf.Sin(BackLean * Mathf.Deg2Rad);
            Quaternion fix = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(cur, want), w);
            Quaternion headRot = _head.rotation;
            if (_spine != null) _spine.rotation = Sway(up, fwd, right) * fix * _spine.rotation;
            _head.rotation = headRot;

            // (3) arms
            Vector3 elbowL = right * -0.35f - up * 0.9f - fwd * 0.25f, elbowR = right * 0.35f - up * 0.9f - fwd * 0.25f; // relaxed: elbows hang down, slightly out
            if (_slot == 0 && _car.SteeringWheel != null && _car.GripLeft != null)
            {
                Transform wheel = _car.SteeringWheel;
                Vector3 wx = wheel.TransformDirection(Vector3.right), wz = wheel.TransformDirection(Vector3.forward);
                // 9 o'clock: palm inward (+x of the wheel), fingers up the rim, leaning in; 3 o'clock mirrors it
                Hand(_lUp, _lLow, _lHand, _lFrame, _car.GripLeft.position, wz + wx * 0.35f, wx, elbowL, w);
                Hand(_rUp, _rLow, _rHand, _rFrame, _car.GripRight.position, wz - wx * 0.35f, -wx, elbowR, w);
                Curl(_lHand, _fingersL, CurlWheel, wx, w); Curl(_rHand, _fingersR, CurlWheel, -wx, w);
            }
            else
            {
                Vector3 relaxed = (fwd - up * 0.2f).normalized;
                Hand(_lUp, _lLow, _lHand, _lFrame, _car.SeatHandL[_slot].position, relaxed, -up, elbowL, w);
                Hand(_rUp, _rLow, _rHand, _rFrame, _car.SeatHandR[_slot].position, relaxed, -up, elbowR, w);
                Curl(_lHand, _fingersL, CurlRest, -up, w); Curl(_rHand, _fingersR, CurlRest, -up, w);
            }

            // (4) feet: the driver's rest on pedals (toes pitched down), the rest flat on the floor
            float toePitch = _slot == 0 ? 35f : 8f;
            Vector3 toeDir = fwd * Mathf.Cos(toePitch * Mathf.Deg2Rad) - up * Mathf.Sin(toePitch * Mathf.Deg2Rad);
            Vector3 kneeHint = fwd * 0.8f + up * 0.35f;
            Foot(_lThigh, _lCalf, _lFoot, _lToes, _car.SeatFootL[_slot].position, kneeHint - right * 0.25f, toeDir, w);
            Foot(_rThigh, _rCalf, _rFoot, _rToes, _car.SeatFootR[_slot].position, kneeHint + right * 0.25f, toeDir, w);
        }

        /// <summary>Torso sway: inertia leans riders out of corners and forward under braking (the driver is braced on the wheel), breathing, and an occasional shift in the seat.</summary>
        private Quaternion Sway(Vector3 up, Vector3 fwd, Vector3 right)
        {
            Vector3 acc = _car.LocalAccel;
            Vector3 a = Quaternion.Euler(0f, -BusSeatLayout.Yaw(_slot), 0f) * acc;   // seat frame: x right of the sitter, z ahead of the sitter
            float brace = _slot == 0 ? 0.45f : 1f;
            float rollT = Mathf.Clamp(a.x * 0.6f * brace, -7f, 7f);                  // right-hand turn (+x): lean left (+about forward)
            float pitchT = Mathf.Clamp(-a.z * 0.5f * brace, -6f, 5f);                // braking: lean forward
            float k = 1f - Mathf.Exp(-6f * Time.deltaTime);
            _swayRoll = Mathf.Lerp(_swayRoll, rollT, k); _swayPitch = Mathf.Lerp(_swayPitch, pitchT, k);
            if (_rng == null) _rng = new System.Random(7919 * (_slot + 3));
            if (Time.time >= _nextFidget)
            {
                _fidgetStart = Time.time; _fidgetDur = Rand(1.2f, 2.2f);
                _fidgetYaw = Rand(-7f, 7f) * (_slot == 0 ? 0.4f : 1f); _fidgetRoll = Rand(-3.5f, 3.5f);
                _nextFidget = Time.time + Rand(7f, 16f);
            }
            float f = Mathf.Clamp01((Time.time - _fidgetStart) / _fidgetDur);
            float env = Mathf.Sin(f * Mathf.PI); env *= env;
            float breath = Mathf.Sin(Time.time * 1.7f + _slot) * 0.45f;
            float w = _weight;
            Quaternion q = Quaternion.AngleAxis((_swayRoll + _fidgetRoll * env) * w, fwd)
                         * Quaternion.AngleAxis((_swayPitch + breath) * w, right)
                         * Quaternion.AngleAxis(_fidgetYaw * env * w, up);
            return q;
        }

        private static void Hand(Transform upper, Transform lower, Transform hand, HandFrame frame, Vector3 rimPoint, Vector3 fingers, Vector3 palm, Vector3 elbowHint, float w)
        {
            if (upper == null || lower == null || hand == null) return;
            Quaternion rot = hand.rotation;
            Vector3 wrist;
            if (frame.Valid)
            {
                Vector3 f = fingers.normalized;
                Vector3 n = Vector3.ProjectOnPlane(palm, f).normalized;
                Quaternion handRot = Quaternion.LookRotation(f, n) * Quaternion.Inverse(frame.Local);
                rot = Quaternion.Slerp(hand.rotation, handRot, w);
                wrist = Vector3.Lerp(hand.position, rimPoint - handRot * frame.Grip, w);
            }
            else wrist = Vector3.Lerp(hand.position, rimPoint, w);
            TwoBone(upper, lower, hand, wrist, elbowHint);
            hand.rotation = rot;
        }

        private static void Foot(Transform thigh, Transform calf, Transform foot, Transform toes, Vector3 ankle, Vector3 kneeHint, Vector3 toeDir, float w)
        {
            if (thigh == null || calf == null || foot == null) return;
            TwoBone(thigh, calf, foot, Vector3.Lerp(foot.position, ankle, w), kneeHint);
            if (toes != null)
            {
                Vector3 now = (toes.position - foot.position).normalized;
                foot.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(now, toeDir), w) * foot.rotation;
            }
        }

        /// <summary>Analytic two-bone IK: rotates <paramref name="a"/> (shoulder / hip) and <paramref name="b"/> (elbow / knee) so <paramref name="c"/> (wrist / ankle) reaches the target (clamped to the limb's reach), the middle joint bending towards <paramref name="pole"/>.</summary>
        private static void TwoBone(Transform a, Transform b, Transform c, Vector3 target, Vector3 pole)
        {
            Vector3 A = a.position, B = b.position, C = c.position;
            float l1 = (B - A).magnitude, l2 = (C - B).magnitude;
            if (l1 < 1e-4f || l2 < 1e-4f) return;
            Vector3 toT = target - A;
            float dist = toT.magnitude;
            if (dist < 1e-4f) return;
            Vector3 u = toT / dist;
            float d = Mathf.Clamp(dist, Mathf.Abs(l1 - l2) + 0.01f, l1 + l2 - 0.002f);
            float x = (l1 * l1 - l2 * l2 + d * d) / (2f * d);
            float h = Mathf.Sqrt(Mathf.Max(0f, l1 * l1 - x * x));
            Vector3 p = pole - Vector3.Dot(pole, u) * u;
            if (p.sqrMagnitude < 1e-6f) p = Vector3.up - Vector3.Dot(Vector3.up, u) * u;
            p.Normalize();
            Vector3 newB = A + u * x + p * h;
            a.rotation = Quaternion.FromToRotation(B - A, newB - A) * a.rotation;
            Vector3 reachedTarget = A + u * d;
            b.rotation = Quaternion.FromToRotation(c.position - b.position, reachedTarget - b.position) * b.rotation;
        }
    }
}
