using FragileCargo.Core.Mounts;
using UnityEngine;
using UnityEngine.Rendering;

namespace FragileCargo.Game.Art
{
    /// <summary>
    /// Shows the installed car mounts on the bus and drives its headlights. Lives on the car's <c>Graphics</c> child next to <see cref="CarBodyArt"/> (which adds it) and listens to
    /// <see cref="VehicleMounts.Changed"/>, so host and clients show the same thing. Mounts hang on named anchors created under the bus art root (the small attach-point
    /// API: <see cref="Anchor"/>); the anchor table below is the ONLY place that knows where the roof rack, roof front edge, wheels and axles are on the bus mesh.
    /// Dev: <c>-mounts all</c> (host) fits everything at start; <c>-mountsdark</c> dims the sun so the lamp cones can be judged in a still.
    /// </summary>
    public sealed class VehicleMountVisuals : MonoBehaviour
    {
        // ---- the attach points (bus-art metres: origin on the ground under the middle of the bus, nose +z). Roof rack top rail = 2.88 + 0.20; roof deck 2.84. ----
        private const float RackRail = 2.88f + 0.20f;
        private static readonly Vector3 RoofBoxAnchor = new Vector3(0f, RackRail + 0.54f, -1.30f);   // box floor centre; clears the rack luggage (tarp roll tops out at rack + 0.69)
        private static readonly Vector3 LampBarAnchor = new Vector3(0f, 2.84f + 0.075f, 1.60f);       // roof deck front edge, behind the windscreen header
        private static readonly Vector3 SkidAnchor = new Vector3(0f, 0.36f, 2.30f);                    // under the nose, ahead of the front axle
        private static readonly Vector3 WinchAnchor = new Vector3(0f, 0.46f, 3.08f);                   // bumper front face, centre (the bumper box is 2.78..3.08)
        private static readonly Vector3 BullBarAnchor = new Vector3(0f, 0.58f, 3.08f);                // bumper top edge, front face
        private static readonly Vector3 SnorkelAnchor = new Vector3(1.07f, 1.10f, 2.05f);             // right front wing top, ahead of the A-pillar
        private static readonly Vector3 BeaconAnchor = new Vector3(0.55f, 2.84f, 1.10f);              // roof deck, front right (ahead of the rack)
        private static readonly Vector3 SpotAnchor = new Vector3(-0.55f, 2.84f, 1.10f);               // roof deck, front left
        private static readonly Vector3 HeadlampAnchor = new Vector3(0.72f, 0.97f, 2.76f);             // stock headlamps (wing tops)

        private VehicleMounts _car;
        private Transform _art;
        private readonly Transform[] _root = new Transform[MountMask.Count];
        private Light[] _stock, _bar;
        private byte _shown = 0xFF;
        private Transform _beaconSpin, _spotPan;
        private LineRenderer _rope;
        private VehiclePhysics.RaycastVehicle _vehicle;
        private float _pan;

        /// <summary>The attach-point API: a named child of the bus art root (created once). Other systems can hang their own mounts here without touching the bus art.</summary>
        public Transform Anchor(string name, Vector3 artPosition, Quaternion rotation = default)
        {
            Transform t = _art.Find(name);
            if (t == null)
            {
                t = new GameObject(name).transform;
                t.SetParent(_art, false);
            }

            t.localPosition = artPosition;
            t.localRotation = rotation == default ? Quaternion.identity : rotation;
            return t;
        }

        private void Awake()
        {
            _car = VehicleMounts.Of(this);
            var body = GetComponent<CarBodyArt>();
            _art = body != null ? body.ArtRoot : transform.Find("CarArt");
            if (_car == null || _art == null || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) { enabled = false; return; }
            _car.Changed += Apply;
            _vehicle = GetComponentInParent<VehiclePhysics.RaycastVehicle>();
            BuildStockLights();
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-mountsdark") >= 0) Darken();
        }

        private void Start() => Apply(_car != null ? _car.Mask : (byte)0);

        private void OnDestroy()
        {
            if (_car != null) _car.Changed -= Apply;
        }

        private void Apply(byte mask)
        {
            if (mask == _shown) return;
            _shown = mask;
            for (int i = 0; i < MountMask.Count; i++)
            {
                bool on = mask.Has((MountId)i);
                if (on && _root[i] == null) _root[i] = Build((MountId)i);
                if (_root[i] != null && _root[i].gameObject.activeSelf != on) _root[i].gameObject.SetActive(on);
            }

            SetLamps(mask.Has(MountId.LampBar));
        }

        private void Update()
        {
            MountTuning t = MountConfig.Active.Tuning;
            if (_beaconSpin != null && _beaconSpin.gameObject.activeInHierarchy) _beaconSpin.Rotate(0f, t.BeaconSpinDegPerSec * Time.deltaTime, 0f, Space.Self);
            if (_spotPan != null && _spotPan.gameObject.activeInHierarchy)
            {
                float steer = _vehicle != null ? _vehicle.CurrentInput.Steer : 0f;
                _pan = Mathf.MoveTowards(_pan, steer * t.SpotPanDegrees, 70f * Time.deltaTime);
                _spotPan.localRotation = Quaternion.Euler(0f, _pan, 0f);
            }
        }

        private void LateUpdate()
        {
            bool on = _car.WinchOn && _car.Has(MountId.Winch);
            if (!on) { if (_rope != null && _rope.enabled) _rope.enabled = false; return; }
            if (_rope == null) _rope = BuildRope();
            _rope.enabled = true;
            Vector3 a = _art.TransformPoint(WinchAnchor + new Vector3(0f, 0.0f, 0.50f)), b = _car.WinchAnchor;
            float slack = Mathf.Clamp01(1f - Vector3.Distance(a, b) / 22f);
            for (int i = 0; i < _rope.positionCount; i++)
            {
                float f = i / (float)(_rope.positionCount - 1);
                _rope.SetPosition(i, Vector3.Lerp(a, b, f) + Vector3.down * (0.18f * slack + 0.05f) * 4f * f * (1f - f));
            }
        }

        private LineRenderer BuildRope()
        {
            var go = new GameObject("WinchRope");
            go.transform.SetParent(transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.positionCount = 12;
            lr.widthMultiplier = 0.07f;
            lr.useWorldSpace = true;
            lr.sharedMaterial = ArtMaterials.Tint(new Color(0.10f, 0.10f, 0.11f));
            lr.shadowCastingMode = ShadowCastingMode.Off;
            lr.numCapVertices = 3;
            return lr;
        }

        private Transform Build(MountId id)
        {
            var root = new GameObject("Mount_" + id).transform;
            root.SetParent(_art, false);
            switch (id)
            {
                case MountId.RoofBox:
                {
                    root.localPosition = RoofBoxAnchor;
                    var bank = new ProcMesh.Bank(root, "RoofBox");
                    MountArt.RoofBox(bank, 0.54f);
                    bank.Flush();
                    break;
                }

                case MountId.LampBar:
                {
                    root.localPosition = LampBarAnchor;
                    var bank = new ProcMesh.Bank(root, "LampBar");
                    MountArt.LampBar(bank, 0.075f);
                    bank.Flush();
                    break;
                }

                case MountId.TyreChains:
                {
                    // One set per wheel, parented to the wheel's own art so the chains spin and steer with the tyre.
                    for (int i = 0; i < transform.childCount; i++)
                    {
                        Transform wheel = transform.GetChild(i);
                        if (!wheel.name.EndsWith("Wheel")) continue;
                        Transform wheelArt = wheel.Find("WheelArt");
                        if (wheelArt == null || wheelArt.Find("Chains") != null) continue;
                        var chains = new GameObject("Chains").transform;
                        chains.SetParent(wheelArt, false);
                        var bank = new ProcMesh.Bank(chains, "Chains");
                        MountArt.TyreChains(bank);
                        bank.Flush();
                        // Not under `root`: the wheel hides/shows them through this tracker.
                        chains.SetParent(wheelArt, false);
                    }

                    root.gameObject.AddComponent<ChainsTracker>().Owner = transform;
                    break;
                }

                case MountId.MudKit:
                {
                    float axle = 1.32f; // physical axle offset in art metres (CarModels.Minibus: BusAxle * stretch / BusScale)
                    foreach (float sx in new[] { -1f, 1f })
                        foreach (float az in new[] { axle, -axle })
                        {
                            var flap = new GameObject("MudFlap").transform;
                            flap.SetParent(root, false);
                            flap.localPosition = new Vector3(sx * 1.10f, 0.60f, az - 0.76f);
                            flap.localRotation = sx > 0f ? Quaternion.identity : Quaternion.Euler(0f, 180f, 0f);
                            var bank = new ProcMesh.Bank(flap, "Flap");
                            MountArt.MudFlap(bank);
                            bank.Flush();
                        }

                    var skid = new GameObject("SkidPlate").transform;
                    skid.SetParent(root, false);
                    skid.localPosition = SkidAnchor;
                    var skidBank = new ProcMesh.Bank(skid, "Skid");
                    MountArt.SkidPlate(skidBank);
                    skidBank.Flush();
                    break;
                }

                case MountId.Winch:
                {
                    root.localPosition = WinchAnchor;
                    var bank = new ProcMesh.Bank(root, "Winch");
                    MountArt.Winch(bank);
                    bank.Flush();
                    break;
                }

                case MountId.BullBar:
                {
                    root.localPosition = BullBarAnchor;
                    var bank = new ProcMesh.Bank(root, "BullBar");
                    MountArt.BullBar(bank);
                    bank.Flush();
                    var snorkel = new GameObject("Snorkel").transform;
                    snorkel.SetParent(root, false);
                    snorkel.position = _art.TransformPoint(SnorkelAnchor);
                    snorkel.rotation = _art.rotation;
                    var sb = new ProcMesh.Bank(snorkel, "Snorkel");
                    MountArt.Snorkel(sb, 1.80f);
                    sb.Flush();
                    break;
                }

                case MountId.Beacon:
                {
                    var baseT = new GameObject("BeaconBase").transform;
                    baseT.SetParent(root, false);
                    baseT.position = _art.TransformPoint(BeaconAnchor);
                    baseT.rotation = _art.rotation;
                    var bank = new ProcMesh.Bank(baseT, "Beacon");
                    MountArt.BeaconBase(bank);
                    bank.Flush();
                    var spin = new GameObject("BeaconSpin").transform;
                    spin.SetParent(baseT, false);
                    spin.localPosition = new Vector3(0f, 0.16f, 0f);
                    var sb = new ProcMesh.Bank(spin, "Spinner");
                    MountArt.BeaconSpinner(sb);
                    sb.Flush();
                    MountTuning t = MountConfig.Active.Tuning;
                    var beam = MakeSpot(spin, 26f, 38f, 260f, new Color(1f, 0.55f, 0.08f));
                    beam.transform.localRotation = Quaternion.Euler(6f, 0f, 0f);
                    _beaconSpin = spin;
                    var ped = new GameObject("SpotPedestal").transform;
                    ped.SetParent(root, false);
                    ped.position = _art.TransformPoint(SpotAnchor);
                    ped.rotation = _art.rotation;
                    var pb = new ProcMesh.Bank(ped, "Pedestal");
                    MountArt.SpotPedestal(pb);
                    pb.Flush();
                    var pan = new GameObject("SpotPan").transform;
                    pan.SetParent(ped, false);
                    pan.localPosition = new Vector3(0f, 0.26f, 0f);
                    var tilt = new GameObject("SpotTilt").transform;
                    tilt.SetParent(pan, false);
                    tilt.localRotation = Quaternion.Euler(-3f, 0f, 0f);
                    var cb = new ProcMesh.Bank(tilt, "Can");
                    MountArt.SpotCan(cb);
                    cb.Flush();
                    var spot = MakeSpot(tilt, t.SpotRange, t.SpotAngle, t.SpotIntensity, new Color(1f, 0.97f, 0.88f));
                    spot.transform.localPosition = new Vector3(0f, 0.16f, 0.12f);
                    _spotPan = pan;
                    break;
                }
            }

            return root;
        }

        /// <summary>The chains live under each wheel's art (so they spin); this follows the mount's enabled state and shows/hides them.</summary>
        private sealed class ChainsTracker : MonoBehaviour
        {
            public Transform Owner;

            private void OnEnable() => Set(true);

            private void OnDisable() => Set(false);

            private void Set(bool on)
            {
                if (Owner == null) return;
                for (int i = 0; i < Owner.childCount; i++)
                {
                    Transform wheelArt = Owner.GetChild(i).Find("WheelArt");
                    Transform chains = wheelArt != null ? wheelArt.Find("Chains") : null;
                    if (chains != null) chains.gameObject.SetActive(on);
                }
            }
        }

        // ---- headlights -------------------------------------------------------------------------------------------------

        private void BuildStockLights()
        {
            MountConfig cfg = MountConfig.Active;
            _stock = new Light[2];
            for (int i = 0; i < 2; i++)
            {
                float sx = i == 0 ? -1f : 1f;
                Transform t = Anchor("Headlamp" + i, new Vector3(sx * HeadlampAnchor.x, HeadlampAnchor.y, HeadlampAnchor.z), Quaternion.Euler(4f, 0f, 0f));
                _stock[i] = MakeSpot(t, cfg.StockRange, cfg.StockAngle, cfg.StockIntensity, new Color(1f, 0.94f, 0.78f));
            }
        }

        private void SetLamps(bool bar)
        {
            MountConfig cfg = MountConfig.Active;
            if (bar && _bar == null)
            {
                _bar = new Light[2];
                for (int i = 0; i < 2; i++)
                {
                    float sx = i == 0 ? -0.4f : 0.4f;
                    Transform t = Anchor("LampBarLight" + i, LampBarAnchor + new Vector3(sx, 0.2f, 0.2f), Quaternion.Euler(3f, 0f, 0f));
                    _bar[i] = MakeSpot(t, cfg.BarRange, cfg.BarAngle, cfg.BarIntensity, new Color(1f, 0.97f, 0.9f));
                }
            }

            if (_bar != null) foreach (Light l in _bar) l.enabled = bar;
        }

        private static Light MakeSpot(Transform parent, float range, float angle, float intensity, Color colour)
        {
            var go = new GameObject("Spot");
            go.transform.SetParent(parent, false);
            var l = go.AddComponent<Light>();
            l.type = LightType.Spot;
            l.range = range;
            l.spotAngle = angle;
            l.innerSpotAngle = angle * 0.55f;
            l.intensity = intensity;
            l.color = colour;
            l.shadows = LightShadows.None;
            return l;
        }

        /// <summary>Dev stills only (<c>-mountsdark</c>): a dusk look so the lamp cones read.</summary>
        private static void Darken()
        {
            foreach (Light l in FindObjectsByType<Light>(FindObjectsSortMode.None)) if (l.type == LightType.Directional) l.intensity *= 0.05f;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.03f, 0.035f, 0.05f);
            RenderSettings.fogColor = new Color(0.02f, 0.025f, 0.035f);
            RenderSettings.reflectionIntensity = 0.1f;
        }
    }
}
