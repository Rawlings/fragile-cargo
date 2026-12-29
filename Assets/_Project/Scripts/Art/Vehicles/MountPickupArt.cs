using FragileCargo.Core.Mounts;
using UnityEngine;
using UnityEngine.Rendering;

namespace FragileCargo.Game.Art
{
    /// <summary>Builds the model of a MountPickup at runtime (the same <see cref="MountArt"/> shapes the bus shows once fitted, small, on a wooden pallet with a glowing ring). No prefab meshes; headless machines skip it.</summary>
    public sealed class MountPickupArt : MonoBehaviour
    {
        [SerializeField] private byte _mount; // MountId (set by the prefab builder, same as MountPickup)
        private Transform _ring;
        private Vector3 _ringScale = Vector3.one;
        private float _phase;

        private void Awake()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) { enabled = false; return; }
            MountId id = (MountId)_mount;
            _phase = (GetInstanceID() & 255) / 40f;

            var ring = new GameObject("Ring").transform;
            ring.SetParent(transform, false);
            var ringBank = new ProcMesh.Bank(ring, "Ring");
            MountArt.GroundRing(ringBank, 1.25f, 1.5f);
            ringBank.Flush();
            _ring = ring;

            var pallet = new GameObject("Pallet").transform;
            pallet.SetParent(transform, false);
            var palletBank = new ProcMesh.Bank(pallet, "Pallet");
            MountArt.Pallet(palletBank);
            palletBank.Flush();

            var model = new GameObject("Model").transform;
            model.SetParent(transform, false);
            switch (id)
            {
                case MountId.RoofBox:
                {
                    model.localPosition = new Vector3(0f, 0.32f, 0f);
                    model.localScale = Vector3.one * 0.62f;
                    var bank = new ProcMesh.Bank(model, "Box");
                    MountArt.RoofBox(bank, 0.10f);
                    bank.Flush();
                    break;
                }

                case MountId.LampBar:
                {
                    model.localPosition = new Vector3(0f, 0.20f, 0f);
                    model.localScale = Vector3.one * 0.85f;
                    var bank = new ProcMesh.Bank(model, "Bar");
                    MountArt.LampBar(bank, 0.06f);
                    bank.Flush();
                    break;
                }

                case MountId.TyreChains:
                {
                    // A tyre lying on the pallet, chains already wrapped round it.
                    model.localPosition = new Vector3(0f, 0.32f, 0f);
                    model.localRotation = Quaternion.Euler(0f, 0f, 90f);
                    model.localScale = Vector3.one * 0.78f;
                    var bank = new ProcMesh.Bank(model, "Wheel");
                    CarModels.BuildBusWheel(bank);
                    MountArt.TyreChains(bank);
                    bank.Flush();
                    break;
                }

                case MountId.MudKit:
                {
                    var plate = new GameObject("Plate").transform;
                    plate.SetParent(model, false);
                    plate.localPosition = new Vector3(0f, 0.19f, 0.05f);
                    plate.localScale = Vector3.one * 0.85f;
                    var plateBank = new ProcMesh.Bank(plate, "Plate");
                    MountArt.SkidPlate(plateBank);
                    plateBank.Flush();
                    for (int i = 0; i < 2; i++)
                    {
                        var flap = new GameObject("Flap").transform;
                        flap.SetParent(model, false);
                        flap.localPosition = new Vector3(i == 0 ? -0.28f : 0.28f, 0.20f + 0.40f, -0.30f);
                        flap.localRotation = Quaternion.Euler(0f, 90f, 0f);
                        var bank = new ProcMesh.Bank(flap, "Flap");
                        MountArt.MudFlap(bank);
                        bank.Flush();
                    }

                    break;
                }

                case MountId.Winch:
                {
                    model.localPosition = new Vector3(0f, 0.30f, 0f);
                    model.localRotation = Quaternion.Euler(0f, 0f, 0f);
                    model.localScale = Vector3.one * 1.5f;
                    var bank = new ProcMesh.Bank(model, "Winch");
                    MountArt.Winch(bank);
                    bank.Flush();
                    break;
                }

                case MountId.BullBar:
                {
                    model.localPosition = new Vector3(0f, 0.18f, -0.1f);
                    model.localScale = Vector3.one * 0.85f;
                    var bank = new ProcMesh.Bank(model, "Bar");
                    MountArt.BullBar(bank);
                    bank.Flush();
                    var snorkel = new GameObject("Snorkel").transform;
                    snorkel.SetParent(model, false);
                    snorkel.localPosition = new Vector3(0.95f, 0.0f, 0.1f);
                    snorkel.localRotation = Quaternion.Euler(0f, 0f, 90f);
                    snorkel.localScale = Vector3.one * 0.6f;
                    var sb = new ProcMesh.Bank(snorkel, "Snorkel");
                    MountArt.Snorkel(sb, 1.0f);
                    sb.Flush();
                    break;
                }

                case MountId.Beacon:
                {
                    model.localPosition = new Vector3(0f, 0.17f, 0f);
                    model.localScale = Vector3.one * 1.1f;
                    var bank = new ProcMesh.Bank(model, "Beacon");
                    MountArt.BeaconBase(bank);
                    bank.Flush();
                    var spot = new GameObject("Spot").transform;
                    spot.SetParent(model, false);
                    spot.localPosition = new Vector3(0.55f, 0f, 0f);
                    var pb = new ProcMesh.Bank(spot, "Pedestal");
                    MountArt.SpotPedestal(pb);
                    pb.Flush();
                    var can = new GameObject("Can").transform;
                    can.SetParent(spot, false);
                    can.localPosition = new Vector3(0f, 0.26f, 0f);
                    can.localRotation = Quaternion.Euler(-12f, 35f, 0f);
                    var cb = new ProcMesh.Bank(can, "Can");
                    MountArt.SpotCan(cb);
                    cb.Flush();
                    break;
                }
            }

            var lightGo = new GameObject("Glow");
            lightGo.transform.SetParent(transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 1.6f, 0f);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point; light.range = 6f; light.intensity = 3.5f; light.color = new Color(1f, 0.78f, 0.38f); light.shadows = LightShadows.None;
            _ringScale = ring.localScale;
        }

        private void OnDestroy() => ArtShapes.DestroyGeneratedMeshes(transform);

        private void Update()
        {
            if (_ring == null) return;
            _ring.localScale = _ringScale * (1f + 0.07f * Mathf.Sin(Time.time * 2.4f + _phase));
        }
    }
}
