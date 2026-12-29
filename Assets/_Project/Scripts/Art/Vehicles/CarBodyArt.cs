using FragileCargo.Core;
using FragileCargo.VehiclePhysics;
using UnityEngine;
using UnityEngine.Rendering;

namespace FragileCargo.Game.Art
{
    /// <summary>
    /// Dresses the greybox car as the expedition station wagon (<see cref="CarModels.BuildWagon"/>): orange body, cream roof, roof rack, chrome bumpers, round
    /// lamps, glass, interior, spare wheel and mud, built once at runtime into the vehicle's Graphics child, plus real tyres on each wheel visual (which keep
    /// spinning and steering from the suspension as before). Visual only: colliders and physics are untouched. A headless machine (no GPU) skips it.
    /// Put it on the car's <c>Graphics</c> child; the wheel visuals are the children named <c>*Wheel</c>, the box body/cabin are <c>Body</c>/<c>Cabin</c>.
    /// Exposes <see cref="DriverEye"/> (the driver's head, for a first-person camera) and <see cref="DriverDoor"/> (left door, facing outwards).
    /// </summary>
    public sealed class CarBodyArt : MonoBehaviour
    {
        [SerializeField] private Color _bodyColour = new Color(0.21f, 0.47f, 0.43f);
        [SerializeField] private Color _roofColour = new Color(0.90f, 0.85f, 0.68f);
        [Tooltip("Height of the ground under the rig at rest, relative to this object (wheel mount - suspension rest length - wheel radius).")]
        [SerializeField] private float _groundY = -0.65f;
        [SerializeField] private float _physicsWheelRadius = 0.45f;
        /// <summary>The lofted wagon is 4.6 m; the game car is this much bigger (4.7 m with the spare wheel and bumpers is ~5.4 m).</summary>
        public static float ArtScale => BusArtConfig.Active.BusScale;

        /// <summary>The driver's head position (children of Graphics, so they follow the smoothed visual body). Null until Awake has built the art (or on a headless machine).</summary>
        public Transform DriverEye { get; private set; }
        /// <summary>A transform on the left door's outside, +Z forward = away from the car (-X of the car).</summary>
        public Transform DriverDoor { get; private set; }

        /// <summary>The steering wheel (turns with the steering) and the two hand grips on its rim (children of it, so they turn too). Null on a headless machine.</summary>
        public Transform SteeringWheel { get; private set; }
        public Transform GripLeft { get; private set; }
        public Transform GripRight { get; private set; }
        /// <summary>The scaled art root (BusScale); the seat anchors below are its children, so their world positions follow the visual body.</summary>
        public Transform ArtRoot { get; private set; }
        /// <summary>Per seat slot (<see cref="BusSeatLayout"/>): where the sitter's hip bone, ankles and resting wrists go. Rotation = the seat's facing.</summary>
        public Transform[] SeatHip { get; } = new Transform[BusSeatLayout.Count];
        public Transform[] SeatFootL { get; } = new Transform[BusSeatLayout.Count];
        public Transform[] SeatFootR { get; } = new Transform[BusSeatLayout.Count];
        public Transform[] SeatHandL { get; } = new Transform[BusSeatLayout.Count];
        public Transform[] SeatHandR { get; } = new Transform[BusSeatLayout.Count];
        /// <summary>Front-wheel steer angle in degrees (+ = right); 0 when no vehicle is attached.</summary>
        public float SteerDegrees => _vehicle != null ? _vehicle.SteerAngle : 0f;

        public static readonly System.Collections.Generic.List<CarBodyArt> All = new System.Collections.Generic.List<CarBodyArt>();

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { All.Clear(); }

        private RaycastVehicle _vehicle;
        private Quaternion _wheelRest;
        private float _wheelSpin;
        /// <summary>The wheel turns this many times further than the road wheels (a real column ratio is ~15:1 lock-to-lock; slapstick needs it readable).</summary>
        private const float WheelRatio = 4.5f;

        private void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        private void OnDisable() => All.Remove(this);

        // ---- body motion (visual only): weight transfer, leans and road buzz on the art root, so the bus reads as a heavy thing on springs ----
        /// <summary>Smoothed acceleration in the car's frame (x right, z forward, m/s^2); riders lean and the body pitches/rolls with it.</summary>
        public Vector3 LocalAccel { get; private set; }
        private Rigidbody _rb;
        private Vector3 _vPrev, _accWorld, _rootBase;
        private bool _hasPrev;
        private float _roll, _rollV, _pitch, _pitchV, _heave, _heaveV;

        private void FixedUpdate()
        {
            if (ArtRoot == null) return;
            if (_rb == null) { _rb = GetComponentInParent<Rigidbody>(); if (_rb == null) return; }
            Vector3 v = _rb.linearVelocity;
            if (_hasPrev)
            {
                Vector3 a = (v - _vPrev) / Time.fixedDeltaTime;
                a = Vector3.ClampMagnitude(a, 30f);                       // a collision spike is not a lean
                _accWorld = Vector3.Lerp(_accWorld, a, 0.12f);
                LocalAccel = transform.InverseTransformDirection(_accWorld);
            }
            _vPrev = v; _hasPrev = true;
        }

        /// <summary>Spring-damped body tilt about the roll centre (about axle height): leans out in corners, nose up under power, nose down braking, a little buzz at speed.</summary>
        private void BodyMotion()
        {
            if (ArtRoot == null) return;
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (dt <= 0f) return;
            Vector3 acc = LocalAccel;
            float speed = _rb != null ? _rb.linearVelocity.magnitude : 0f;
            float rollT = Mathf.Clamp(acc.x * 0.16f, -1.6f, 1.6f);       // right turn (+x accel): body leans left = +z rotation
            float pitchT = Mathf.Clamp(-acc.z * 0.14f, -1.4f, 1.2f);     // braking (-z accel): nose dives = +x rotation
            float buzz = Mathf.Clamp01(speed / 10f);
            float t = Time.time;
            rollT += (Mathf.PerlinNoise(t * 7f, 3.1f) - 0.5f) * 0.10f * buzz;
            pitchT += (Mathf.PerlinNoise(t * 6f, 9.7f) - 0.5f) * 0.08f * buzz;
            float heaveT = (Mathf.PerlinNoise(t * 9f, 5.3f) - 0.5f) * 0.012f * buzz + (0.0035f * Mathf.Sin(t * 41f) * (0.35f + 0.65f * buzz)); // engine shudder
            const float w = 2f * Mathf.PI * 1.7f, zeta = 0.42f;
            Spring(ref _roll, ref _rollV, rollT, w, zeta, dt);
            Spring(ref _pitch, ref _pitchV, pitchT, w, zeta, dt);
            Spring(ref _heave, ref _heaveV, heaveT, w * 1.6f, 0.5f, dt);
            Quaternion rot = Quaternion.Euler(_pitch, 0f, _roll);
            Vector3 pivot = new Vector3(0f, 0.55f, 0f);                  // parent-space metres above the art origin
            ArtRoot.localRotation = rot;
            ArtRoot.localPosition = _rootBase + pivot - rot * pivot + new Vector3(0f, _heave, 0f);
        }

        private static void Spring(ref float x, ref float v, float target, float w, float zeta, float dt)
        {
            v += (w * w * (target - x) - 2f * zeta * w * v) * dt;
            x += v * dt;
        }

        private void LateUpdate()
        {
            BodyMotion();
            if (SteeringWheel == null) return;
            float target = Mathf.Clamp(SteerDegrees * WheelRatio, -150f, 150f);
            _wheelSpin = Mathf.Lerp(_wheelSpin, target, 1f - Mathf.Exp(-18f * Time.deltaTime));
            SteeringWheel.localRotation = _wheelRest * Quaternion.Euler(0f, _wheelSpin, 0f);
        }

        private void OnDestroy() => ArtShapes.DestroyGeneratedMeshes(transform);

        private Transform _placeholderDriver;

        /// <summary>Hides the block-figure driver while any real player character exists (checked twice a second; it would double up with the animated seated player).</summary>
        private System.Collections.IEnumerator WatchPlaceholder()
        {
            var wait = new WaitForSeconds(0.5f);
            while (true)
            {
                bool real = FragileCargo.Networking.NetworkedPlayer.All.Count > 0;
                if (_placeholderDriver != null && _placeholderDriver.gameObject.activeSelf == real) _placeholderDriver.gameObject.SetActive(!real);
                yield return wait;
            }
        }

        private void Awake()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            Build();
        }

        /// <summary>Builds the art now (Awake does not run for objects created in Edit mode, e.g. the look harness).</summary>
        public void Build()
        {
            if (transform.Find("CarArt") != null) return;
            var root = new GameObject("CarArt").transform;
            root.SetParent(transform, false);
            root.localPosition = new Vector3(0f, _groundY, 0f);
            float k = ArtScale;
            root.localScale = Vector3.one * k;
            var bank = new ProcMesh.Bank(root, "CarArt");
            CarModels.BuildMinibus(bank, _bodyColour, _roofColour);
            bank.Flush();
            BusEnhancedMeshes.Apply(root);   // Blender-polished meshes (Resources/BusEnhanced.obj) where they still match
            BusInteriorModel.Attach(root);   // Blender seats/benches/steps (Resources/BusInterior.obj)
            RigReflectionProbe.Attach(root, transform);

            _placeholderDriver = root.Find("PlaceholderDriver");
            if (_placeholderDriver != null && Application.isPlaying) StartCoroutine(WatchPlaceholder());
            _vehicle = GetComponentInParent<RaycastVehicle>();
            SteeringWheel = root.Find("SteeringWheel");
            if (SteeringWheel != null)
            {
                SteeringWheel.localPosition = CarModels.BusWheelHub;
                _wheelRest = Quaternion.Euler(CarModels.BusWheelTilt, 0f, 0f);
                SteeringWheel.localRotation = _wheelRest;
                GripLeft = MakeAnchor(SteeringWheel, "GripL", new Vector3(-0.200f, 0f, 0.085f), Quaternion.identity);
                GripRight = MakeAnchor(SteeringWheel, "GripR", new Vector3(0.200f, 0f, 0.085f), Quaternion.identity);
            }
            ArtRoot = root;
            _rootBase = root.localPosition;
            for (int i = 0; i < BusSeatLayout.Count; i++)
            {
                Quaternion seatRot = BusSeatLayout.Rotation(i);
                Vector3 hip = BusSeatLayout.HipArt(i);
                SeatHip[i] = MakeAnchor(root, "SeatHip" + i, hip, seatRot);
                // limb offsets are world metres in the seat frame; the art root is scaled by k, so convert to art metres
                SeatFootL[i] = MakeAnchor(root, "SeatFootL" + i, hip + seatRot * BusSeatLayout.FootOffset(i, true) / k, seatRot);
                SeatFootR[i] = MakeAnchor(root, "SeatFootR" + i, hip + seatRot * BusSeatLayout.FootOffset(i, false) / k, seatRot);
                SeatHandL[i] = MakeAnchor(root, "SeatHandL" + i, hip + seatRot * BusSeatLayout.HandOffset(true) / k, seatRot);
                SeatHandR[i] = MakeAnchor(root, "SeatHandR" + i, hip + seatRot * BusSeatLayout.HandOffset(false) / k, seatRot);
            }
            DriverEye = MakeAnchor(root, "DriverEye", CarModels.BusDriverEye, Quaternion.identity);
            DriverDoor = MakeAnchor(root, "DriverDoor", CarModels.BusDriverDoor, Quaternion.Euler(0f, -90f, 0f));
            DressChildren(transform, root, CarModels.Model.Bus, _physicsWheelRadius * k * BusArtConfig.Active.WheelBoost);
            // Physical wheels stay put (track 1.0, radius 0.45): push the oversized visuals out under the scaled arches and up so the tyre still touches the ground.
            var vehicle = GetComponentInParent<RaycastVehicle>();
            if (vehicle != null)
            {
                // Lift by the tyre's REAL radius (tread lugs make it larger than the nominal BusTyreR scale), so the lowest point of the tread sits on the physics contact.
                float lift = MeasureTyreRadius(transform) - _physicsWheelRadius;
                if (lift < 0.01f) lift = _physicsWheelRadius * (k - 1f) + _physicsWheelRadius * k * (BusArtConfig.Active.WheelBoost - 1f);
                vehicle.WheelVisualOffset = new Vector3(0.34f * (k - 1f) / 0.3f, lift, 0f);
            }
            if (GetComponent<VehicleMountVisuals>() == null) gameObject.AddComponent<VehicleMountVisuals>(); // car upgrades (roof box, lamp bar, chains, mud kit) hang off the art root
            var lightGo = new GameObject("CabinLight");
            lightGo.transform.SetParent(root, false);
            lightGo.transform.localPosition = new Vector3(0f, 2.45f, -0.5f);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point; light.range = 4.5f; light.intensity = 0.9f; light.color = new Color(1f, 0.88f, 0.65f); light.shadows = LightShadows.None;
            var fill = new GameObject("CabinFill");   // warm low fill from the dash so seats, floor and faces are not flat
            fill.transform.SetParent(root, false);
            fill.transform.localPosition = new Vector3(0f, 1.6f, 1.1f);
            var fl = fill.AddComponent<Light>();
            fl.type = LightType.Point; fl.range = 3.5f; fl.intensity = 0.6f; fl.color = new Color(1f, 0.8f, 0.55f); fl.shadows = LightShadows.None;
        }

        /// <summary>Largest distance of any tyre vertex from the axle (x axis) in metres, world scale; 0 if no wheel art was built.</summary>
        public static float MeasureTyreRadius(Transform graphics)
        {
            float best = 0f;
            for (int i = 0; i < graphics.childCount; i++)
            {
                Transform wheel = graphics.GetChild(i);
                if (!wheel.name.EndsWith("Wheel")) continue;
                Transform art = wheel.Find("WheelArt");
                if (art == null) continue;
                foreach (MeshFilter mf in art.GetComponentsInChildren<MeshFilter>())
                {
                    if (mf.sharedMesh == null) continue;
                    Matrix4x4 m = wheel.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                    foreach (Vector3 v in mf.sharedMesh.vertices)
                    {
                        Vector3 w = m.MultiplyPoint3x4(v);
                        best = Mathf.Max(best, new Vector2(w.y, w.z).magnitude);
                    }
                }
                return best * wheel.lossyScale.y;
            }
            return best;
        }

        private static Transform MakeAnchor(Transform root, string name, Vector3 position, Quaternion rotation)
        {
            var t = new GameObject(name).transform;
            t.SetParent(root, false);
            t.localPosition = position;
            t.localRotation = rotation;
            return t;
        }

        /// <summary>Hides the greybox Body/Cabin/wheel meshes under <paramref name="graphics"/> and gives each wheel visual a tyre and rim mesh.</summary>
        internal static void DressChildren(Transform graphics, Transform art, CarModels.Model model, float physicsWheelRadius)
        {
            float wheelScale = model == CarModels.Model.Bus ? physicsWheelRadius / CarModels.BusTyreR : physicsWheelRadius / CarModels.WheelRadius(model);
            for (int i = 0; i < graphics.childCount; i++)
            {
                Transform child = graphics.GetChild(i);
                if (child == art) continue;
                if (child.name == "Body" || child.name == "Cabin")
                {
                    HideRenderers(child);
                }
                else if (child.name.EndsWith("Wheel"))
                {
                    HideRenderers(child);
                    if (child.Find("WheelArt") != null) continue;
                    var wheelArt = new GameObject("WheelArt").transform;
                    wheelArt.SetParent(child, false);
                    wheelArt.localScale = Vector3.one * wheelScale;
                    wheelArt.localRotation = child.name.Contains("Left") ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity; // rim faces outward
                    var wheelBank = new ProcMesh.Bank(wheelArt, "WheelArt");
                    if (model == CarModels.Model.Wagon) CarModels.BuildWagonWheel(wheelBank);
                    else if (model == CarModels.Model.Bus) CarModels.BuildBusWheel(wheelBank);
                    else CarModels.BuildWheel(wheelBank, model);
                    wheelBank.Flush();
                }
            }
        }

        private static void HideRenderers(Transform holder)
        {
            foreach (Renderer renderer in holder.GetComponentsInChildren<Renderer>()) renderer.enabled = false;
        }
    }
}
