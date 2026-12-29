using UnityEngine;

namespace FragileCargo.Game.Art
{
    /// <summary>
    /// Code-built models of the car mounts (roof box, lamp bar, tyre chains, mud flaps + skid plate). Each builder draws into a <see cref="ProcMesh.Bank"/> around its own
    /// anchor origin (<c>VehicleMountVisuals</c> puts the anchors on the bus; <c>MountPickupArt</c> shows the same models on a pallet), so nothing here knows the bus
    /// mesh: if the roof rack or bumper moves, only the anchor table in <c>VehicleMountVisuals</c> changes. Units are bus-art metres (the art root carries BusScale). Visual only.
    /// </summary>
    internal static class MountArt
    {
        private static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        /// <summary>Roof box: origin = the box floor's centre (x across, z along the bus). 1.74 x 0.38 x 1.9 m, on four steel posts that stand on the rack rails (post length <paramref name="legs"/>).</summary>
        public static void RoofBox(ProcMesh.Bank bank, float legs)
        {
            var shell = bank.Of(ArtMaterials.Enamel(new Color(0.16f, 0.17f, 0.18f), 0.55f, 0.1f), true);
            var lid = bank.Of(ArtMaterials.Enamel(new Color(0.86f, 0.40f, 0.11f), 0.6f, 0.1f), true);
            var steel = bank.Of(ArtMaterials.Textured(ArtTextures.Steel(), new Color(0.88f, 0.88f, 0.9f), 0.3f, 0.5f), true);
            var rubber = bank.Of(new Color(0.05f, 0.05f, 0.055f), 0.2f, 0f, true);
            var strap = bank.Of(ArtMaterials.Textured(ArtTextures.Canvas(), new Color(0.74f, 0.62f, 0.40f), 0.05f, 0f), true);
            var reflect = bank.Of(ArtMaterials.Glow("Mount reflector", new Color(1f, 0.55f, 0.08f), 0.6f), false);
            const float w = 1.74f, h = 0.40f, l = 1.9f;
            shell.RoundBox(V(0f, h * 0.30f, 0f), V(w, h * 0.60f, l), 0.07f);                       // base tray
            lid.RoundBox(V(0f, h * 0.60f + 0.075f, 0f), V(w - 0.04f, 0.15f, l - 0.04f), 0.07f);    // domed lid, painted
            lid.RoundBox(V(0f, h * 0.60f + 0.16f, 0f), V(w - 0.34f, 0.06f, l - 0.34f), 0.03f);
            rubber.Box(V(0f, h * 0.60f, 0f), V(w + 0.005f, 0.02f, l + 0.005f));                   // seal line
            foreach (float sx in new[] { -1f, 1f })
            {
                for (int i = 0; i < 5; i++) shell.Box(V(sx * (w * 0.5f + 0.004f), h * 0.30f, -l * 0.5f + 0.2f + i * (l - 0.4f) / 4f), V(0.012f, h * 0.44f, 0.04f));   // moulded ribs
                foreach (float lz in new[] { -0.62f, 0.62f })
                {   // strap + steel latch each side
                    strap.Box(V(sx * (w * 0.5f + 0.006f), h * 0.52f, lz), V(0.014f, h * 0.9f, 0.075f));
                    steel.RoundBox(V(sx * (w * 0.5f + 0.02f), h * 0.60f, lz), V(0.03f, 0.075f, 0.11f), 0.01f);
                }
                reflect.Box(V(sx * (w * 0.5f + 0.007f), h * 0.20f, 0.0f), V(0.012f, 0.045f, 0.55f));
                // Posts from the rack rails up to the floor, plus a cross bar tying them.
                foreach (float pz in new[] { -l * 0.5f + 0.18f, l * 0.5f - 0.18f })
                    steel.Tube(0.022f, 6, V(sx * 0.80f, -legs, pz), V(sx * 0.80f, 0f, pz));
            }
            foreach (float pz in new[] { -l * 0.5f + 0.18f, l * 0.5f - 0.18f }) steel.Tube(0.016f, 5, V(-0.80f, -legs * 0.5f, pz), V(0.80f, -legs * 0.5f, pz));
            reflect.Box(V(0f, h * 0.20f, -l * 0.5f - 0.004f), V(0.9f, 0.045f, 0.012f));
        }

        /// <summary>Lamp bar: origin = the bar's centre at the roof front edge, +z = forward. A black bar on two brackets with five big driving lamps on chrome buckets.</summary>
        public static void LampBar(ProcMesh.Bank bank, float standoff)
        {
            var blackSteel = bank.Of(ArtMaterials.Textured(ArtTextures.Steel(), new Color(0.22f, 0.22f, 0.24f), 0.35f, 0.5f), true);
            var chrome = bank.Of(new Color(0.92f, 0.94f, 0.97f), 1.0f, 1.0f, false);
            var lamp = bank.Of(ArtMaterials.Glow("Mount lamp bar", new Color(1f, 0.97f, 0.86f), 3.2f), false);
            var dark = bank.Of(new Color(0.035f, 0.035f, 0.04f), 0.3f, 0f, false);
            blackSteel.RoundBox(V(0f, 0.17f, 0f), V(1.62f, 0.26f, 0.20f), 0.05f);
            foreach (float sx in new[] { -1f, 1f })
            {
                blackSteel.Box(V(sx * 0.70f, 0.04f - standoff * 0.5f, -0.02f), V(0.10f, 0.08f + standoff, 0.12f));      // brackets down onto the roof
                blackSteel.Box(V(sx * 0.70f, -standoff, -0.02f), V(0.16f, 0.025f, 0.16f));
            }
            var forward = Quaternion.Euler(90f, 0f, 0f);
            for (int i = 0; i < 5; i++)
            {
                float x = -0.64f + i * 0.32f;
                chrome.Lathe(V(x, 0.17f, 0.095f), forward, 18, new Vector2(0f, 0f), new Vector2(0.125f, 0f), new Vector2(0.125f, 0.06f), new Vector2(0.105f, 0.095f), new Vector2(0f, 0.095f));
                lamp.Lathe(V(x, 0.17f, 0.095f + 0.085f), forward, 18, new Vector2(0f, 0f), new Vector2(0.10f, 0f), new Vector2(0.09f, 0.014f), new Vector2(0f, 0.018f));
                dark.Lathe(V(x, 0.17f, 0.095f + 0.108f), forward, 14, new Vector2(0.045f, 0f), new Vector2(0.045f, 0.003f), new Vector2(0.02f, 0.003f), new Vector2(0.02f, 0f));
            }
        }

        /// <summary>Tyre chains around one bus tyre. Origin = the wheel centre, axle along x, tyre radius 0.45 and width 0.30 (<c>CarModels.BusTyreR/W</c>); drawn in the wheel's own art space so they spin with it.</summary>
        public static void TyreChains(ProcMesh.Bank bank)
        {
            var link = bank.Of(new Color(0.93f, 0.94f, 0.97f), 0.75f, 0.9f, true);   // bright zinc steel: has to read against dark rubber
            const float r = 0.482f, hw = CarModels.BusTyreW * 0.5f + 0.012f;
            const int seg = 36;
            for (int side = 0; side < 2; side++)
            {   // side chains round each shoulder
                var ring = new Vector3[seg + 1];
                float x = side == 0 ? -hw : hw;
                for (int i = 0; i <= seg; i++) { float a = i * Mathf.PI * 2f / seg; ring[i] = V(x, Mathf.Cos(a) * (r - 0.012f), Mathf.Sin(a) * (r - 0.012f)); }
                link.Tube(0.015f, 5, ring);
            }
            // Cross chains: a ladder of links over the tread (one per 15 degrees) with the next one staggered, so it reads as a net, not rings.
            const int rungs = 24;
            for (int i = 0; i < rungs; i++)
            {
                float a = i * Mathf.PI * 2f / rungs, b = a + Mathf.PI * 2f / rungs * 0.5f;
                link.Tube(0.0125f, 4, V(-hw, Mathf.Cos(a) * (r - 0.012f), Mathf.Sin(a) * (r - 0.012f)), V(-hw * 0.4f, Mathf.Cos(a + 0.05f) * r, Mathf.Sin(a + 0.05f) * r),
                    V(hw * 0.4f, Mathf.Cos(b - 0.05f) * r, Mathf.Sin(b - 0.05f) * r), V(hw, Mathf.Cos(b) * (r - 0.012f), Mathf.Sin(b) * (r - 0.012f)));
            }
        }

        /// <summary>Mud flap (origin = the flap's top edge centre, hanging down -y, face towards +/-x): black rubber with an orange reflective stripe and two bolts.</summary>
        public static void MudFlap(ProcMesh.Bank bank)
        {
            var rubber = bank.Of(new Color(0.045f, 0.045f, 0.05f), 0.15f, 0f, true);
            var stripe = bank.Of(ArtMaterials.Glow("Mount reflector", new Color(1f, 0.55f, 0.08f), 0.6f), false);
            var steel = bank.Of(new Color(0.8f, 0.8f, 0.82f), 0.8f, 0.9f, false);
            rubber.RoundBox(V(0f, -0.20f, 0f), V(0.026f, 0.40f, 0.52f), 0.008f);
            rubber.Box(V(0f, -0.405f, 0f), V(0.034f, 0.03f, 0.56f));                    // weighted lower edge
            stripe.Box(V(0.015f, -0.15f, 0f), V(0.004f, 0.05f, 0.44f));
            stripe.Box(V(-0.015f, -0.15f, 0f), V(0.004f, 0.05f, 0.44f));
            foreach (float bz in new[] { -0.19f, 0.19f })
            {
                steel.Lathe(V(0.013f, -0.03f, bz), Quaternion.Euler(0f, 0f, -90f), 8, new Vector2(0f, 0f), new Vector2(0.022f, 0f), new Vector2(0.022f, 0.012f), new Vector2(0f, 0.012f));
                steel.Lathe(V(-0.025f, -0.03f, bz), Quaternion.Euler(0f, 0f, 90f), 8, new Vector2(0f, 0f), new Vector2(0.022f, 0f), new Vector2(0.022f, 0.012f), new Vector2(0f, 0.012f));
            }
        }

        /// <summary>Skid plate: origin = the plate's centre, +z = forward. Thick steel with a bent-up front lip, bolt heads and a recovery-point slot.</summary>
        public static void SkidPlate(ProcMesh.Bank bank)
        {
            var steel = bank.Of(ArtMaterials.Textured(ArtTextures.Steel(), new Color(0.55f, 0.56f, 0.60f), 0.35f, 0.6f), true);
            var bolt = bank.Of(new Color(0.82f, 0.82f, 0.85f), 0.8f, 0.9f, false);
            var dark = bank.Of(new Color(0.035f, 0.035f, 0.04f), 0.3f, 0f, false);
            steel.RoundBox(V(0f, 0f, 0f), V(1.34f, 0.05f, 0.80f), 0.015f);
            steel.RoundBox(V(0f, 0.065f, 0.43f), V(1.34f, 0.05f, 0.20f), 0.015f, Quaternion.Euler(-32f, 0f, 0f));
            dark.Box(V(0f, 0.027f, 0.02f), V(0.30f, 0.004f, 0.12f));
            foreach (float bx in new[] { -0.58f, -0.2f, 0.2f, 0.58f })
                foreach (float bz in new[] { -0.3f, 0.28f })
                    bolt.Lathe(V(bx, 0.025f, bz), Quaternion.identity, 6, new Vector2(0f, 0f), new Vector2(0.026f, 0f), new Vector2(0.022f, 0.014f), new Vector2(0f, 0.014f));
        }

        /// <summary>Front winch: origin = the bumper face centre (+z forward). A mounting plate bolted to the bumper, a yellow-black motor housing, the cable drum between two cheeks, a roller fairlead and a hooked cable end.</summary>
        public static void Winch(ProcMesh.Bank bank)
        {
            var plate = bank.Of(ArtMaterials.Textured(ArtTextures.Steel(), new Color(0.2f, 0.2f, 0.22f), 0.35f, 0.5f), true);
            var housing = bank.Of(ArtMaterials.Enamel(new Color(0.95f, 0.70f, 0.08f), 0.5f, 0.2f), true);
            var steel = bank.Of(ArtMaterials.Textured(ArtTextures.Steel(), new Color(0.78f, 0.79f, 0.82f), 0.3f, 0.6f), true);
            var cable = bank.Of(new Color(0.12f, 0.12f, 0.13f), 0.25f, 0.4f, true);
            var bolt = bank.Of(new Color(0.85f, 0.85f, 0.88f), 0.8f, 0.9f, false);
            plate.RoundBox(V(0f, 0f, 0.02f), V(0.86f, 0.30f, 0.04f), 0.01f);                                  // mounting plate on the bumper
            foreach (float sx in new[] { -1f, 1f })
            {
                steel.RoundBox(V(sx * 0.27f, 0.02f, 0.17f), V(0.045f, 0.24f, 0.26f), 0.012f);                   // drum cheeks
                housing.RoundBox(V(sx * 0.42f, -0.01f, 0.15f), V(0.20f, 0.22f, 0.22f), 0.05f);                  // motor (right) and gearbox (left)
                foreach (float bz in new[] { 0.05f, 0.05f }) foreach (float by in new[] { -0.11f, 0.11f })
                    bolt.Lathe(V(sx * 0.40f, by * 1.2f, 0.045f), Quaternion.Euler(90f, 0f, 0f), 6, new Vector2(0f, 0f), new Vector2(0.022f, 0f), new Vector2(0.018f, 0.012f), new Vector2(0f, 0.012f));
            }
            steel.Lathe(V(-0.25f, 0.02f, 0.17f), Quaternion.Euler(0f, 0f, -90f), 16, new Vector2(0f, 0f), new Vector2(0.085f, 0f), new Vector2(0.085f, 0.5f), new Vector2(0f, 0.5f));   // drum
            cable.Lathe(V(-0.22f, 0.02f, 0.17f), Quaternion.Euler(0f, 0f, -90f), 16, new Vector2(0f, 0f), new Vector2(0.10f, 0f), new Vector2(0.10f, 0.44f), new Vector2(0f, 0.44f));      // wound cable
            // Roller fairlead: four rollers in a frame, in front of the drum.
            foreach (float sx in new[] { -1f, 1f }) plate.Box(V(sx * 0.13f, 0.02f, 0.40f), V(0.03f, 0.17f, 0.10f));
            plate.Box(V(0f, 0.085f, 0.42f), V(0.28f, 0.03f, 0.08f));
            plate.Box(V(0f, -0.065f, 0.42f), V(0.28f, 0.03f, 0.08f));
            steel.Lathe(V(-0.12f, 0.02f, 0.41f), Quaternion.Euler(0f, 0f, -90f), 10, new Vector2(0f, 0f), new Vector2(0.03f, 0f), new Vector2(0.03f, 0.24f), new Vector2(0f, 0.24f));
            // Hook on a short loop of cable, hanging off the fairlead.
            cable.Tube(0.012f, 5, V(0f, 0.02f, 0.30f), V(0f, 0.02f, 0.46f), V(0f, -0.04f, 0.50f));
            steel.Tube(0.018f, 6, V(0f, -0.04f, 0.50f), V(0f, -0.11f, 0.50f), V(0.05f, -0.15f, 0.50f), V(0.07f, -0.10f, 0.50f));
        }

        /// <summary>Bull bar: origin = the bumper face centre (z 0 = the bumper's front face, +z forward). Round tube hoop around the bonnet nose with wings, a lower rail and plated brackets; the centre is left open for the winch cable.</summary>
        public static void BullBar(ProcMesh.Bank bank)
        {
            var tube = bank.Of(ArtMaterials.Textured(ArtTextures.Steel(), new Color(0.13f, 0.13f, 0.15f), 0.4f, 0.55f), true);
            var chrome = bank.Of(new Color(0.9f, 0.92f, 0.95f), 0.95f, 1f, false);
            var rubber = bank.Of(new Color(0.04f, 0.04f, 0.045f), 0.2f, 0f, true);
            const float r = 0.034f, w = 0.56f;
            foreach (float sx in new[] { -1f, 1f })
            {
                // Hoop upright: from the bumper top, forward and up to a top cross bar.
                tube.Tube(r, 8, V(sx * w, 0.02f, 0.02f), V(sx * w, 0.02f, 0.30f), V(sx * w, 0.14f, 0.34f), V(sx * w, 0.54f, 0.30f), V(sx * w, 0.62f, 0.22f));
                // Wing: lower rail swings outward and back to the bumper corner.
                tube.Tube(r, 8, V(sx * w, 0.02f, 0.30f), V(sx * (w + 0.22f), 0.00f, 0.26f), V(sx * (w + 0.42f), 0.00f, 0.12f), V(sx * (w + 0.50f), 0.02f, 0.0f));
                chrome.Tube(0.014f, 6, V(sx * w, 0.54f, 0.30f), V(sx * w, 0.14f, 0.34f));                      // bright inner stripe
                tube.RoundBox(V(sx * w, 0.01f, 0.03f), V(0.10f, 0.12f, 0.05f), 0.01f);                            // bracket plate on the bumper
            }

            tube.Tube(r, 8, V(-w, 0.62f, 0.22f), V(0f, 0.63f, 0.24f), V(w, 0.62f, 0.22f));                         // top cross bar
            tube.Tube(r, 8, V(-w, 0.02f, 0.30f), V(-w * 0.45f, 0.00f, 0.32f));                                       // short lower rail stubs, the middle is the winch gap
            tube.Tube(r, 8, V(w, 0.02f, 0.30f), V(w * 0.45f, 0.00f, 0.32f));
            rubber.Box(V(0f, 0.63f, 0.245f), V(0.50f, 0.02f, 0.03f));
        }

        /// <summary>Snorkel: origin = the intake at the front right wing top (x +, y up). A tall tube hugging the A-pillar to above the roofline ending in a forward-facing ram head. Mirrored by the caller if needed.</summary>
        public static void Snorkel(ProcMesh.Bank bank, float height)
        {
            var tube = bank.Of(ArtMaterials.Textured(ArtTextures.Steel(), new Color(0.10f, 0.10f, 0.11f), 0.4f, 0.5f), true);
            var rubber = bank.Of(new Color(0.03f, 0.03f, 0.035f), 0.2f, 0f, true);
            var steel = bank.Of(new Color(0.8f, 0.8f, 0.83f), 0.7f, 0.9f, false);
            tube.Tube(0.055f, 10, V(-0.06f, -0.08f, 0.10f), V(0f, 0.04f, 0.02f), V(0.02f, 0.30f, 0f), V(0.02f, height - 0.15f, 0f), V(0.02f, height, 0.02f), V(0.02f, height + 0.05f, 0.10f));
            foreach (float k in new[] { 0.28f, 0.62f }) steel.Lathe(V(0.02f, height * k, 0f), Quaternion.identity, 12, new Vector2(0.056f, -0.018f), new Vector2(0.066f, -0.018f), new Vector2(0.066f, 0.018f), new Vector2(0.056f, 0.018f));   // clamp bands
            // Ram head: a scoop opening facing forward.
            tube.Lathe(V(0.02f, height + 0.05f, 0.10f), Quaternion.Euler(90f, 0f, 0f), 14, new Vector2(0f, 0f), new Vector2(0.11f, 0f), new Vector2(0.095f, 0.10f), new Vector2(0.06f, 0.15f));
            rubber.Lathe(V(0.02f, height + 0.05f, 0.10f + 0.002f), Quaternion.Euler(90f, 0f, 0f), 14, new Vector2(0f, 0f), new Vector2(0.075f, 0f), new Vector2(0.06f, 0.004f), new Vector2(0f, 0.004f));
        }

        /// <summary>Beacon base: origin = the roof deck under the beacon. A black bolted flange and a clear amber dome shell (static; the spinning reflector is <see cref="BeaconSpinner"/>).</summary>
        public static void BeaconBase(ProcMesh.Bank bank)
        {
            var black = bank.Of(ArtMaterials.Textured(ArtTextures.Steel(), new Color(0.12f, 0.12f, 0.14f), 0.35f, 0.5f), true);
            var bolt = bank.Of(new Color(0.85f, 0.85f, 0.88f), 0.8f, 0.9f, false);
            var dome = bank.Of(ArtMaterials.Glow("Mount beacon dome", new Color(1f, 0.38f, 0.02f), 0.7f), false);
            black.Lathe(V(0f, 0f, 0f), Quaternion.identity, 20, new Vector2(0f, 0f), new Vector2(0.20f, 0f), new Vector2(0.20f, 0.025f), new Vector2(0.15f, 0.04f), new Vector2(0.15f, 0.09f), new Vector2(0f, 0.09f));
            for (int i = 0; i < 4; i++) { float a = i * Mathf.PI * 0.5f + 0.4f; bolt.Lathe(V(Mathf.Cos(a) * 0.175f, 0.025f, Mathf.Sin(a) * 0.175f), Quaternion.identity, 6, new Vector2(0f, 0f), new Vector2(0.018f, 0f), new Vector2(0.015f, 0.012f), new Vector2(0f, 0.012f)); }
            dome.Lathe(V(0f, 0.09f, 0f), Quaternion.identity, 20, new Vector2(0.14f, 0f), new Vector2(0.15f, 0.07f), new Vector2(0.115f, 0.17f), new Vector2(0.06f, 0.22f), new Vector2(0f, 0.235f));
        }

        /// <summary>Beacon spinner: origin = centre of the dome. The rotating reflector inside (a bright amber bar and a lens block) that makes the sweep readable.</summary>
        public static void BeaconSpinner(ProcMesh.Bank bank)
        {
            var bright = bank.Of(ArtMaterials.Glow("Mount beacon reflector", new Color(1f, 0.82f, 0.25f), 4.5f), false);
            var dark = bank.Of(new Color(0.05f, 0.05f, 0.06f), 0.2f, 0f, false);
            bright.RoundBox(V(0f, 0f, 0.05f), V(0.10f, 0.07f, 0.06f), 0.015f);
            dark.Box(V(0f, 0f, -0.04f), V(0.05f, 0.05f, 0.10f));
        }

        /// <summary>Spotlight pedestal: origin = the roof deck under it (static). A round base, a short post, a yoke for the can.</summary>
        public static void SpotPedestal(ProcMesh.Bank bank)
        {
            var black = bank.Of(ArtMaterials.Textured(ArtTextures.Steel(), new Color(0.12f, 0.12f, 0.14f), 0.35f, 0.5f), true);
            black.Lathe(V(0f, 0f, 0f), Quaternion.identity, 16, new Vector2(0f, 0f), new Vector2(0.15f, 0f), new Vector2(0.15f, 0.025f), new Vector2(0.06f, 0.05f), new Vector2(0.05f, 0.26f), new Vector2(0f, 0.26f));
        }

        /// <summary>Spotlight can: origin = the swivel centre (pan about y at its foot, tilt axis x), +z = the beam. A chrome-ringed can with a glowing lens, a side handle for the "steerable" read and a fork yoke.</summary>
        public static void SpotCan(ProcMesh.Bank bank)
        {
            var body = bank.Of(ArtMaterials.Enamel(new Color(0.09f, 0.09f, 0.10f), 0.5f, 0.3f), true);
            var chrome = bank.Of(new Color(0.92f, 0.94f, 0.97f), 1.0f, 1.0f, false);
            var lens = bank.Of(ArtMaterials.Glow("Mount spot lens", new Color(1f, 0.98f, 0.9f), 3.6f), false);
            var yoke = bank.Of(ArtMaterials.Textured(ArtTextures.Steel(), new Color(0.12f, 0.12f, 0.14f), 0.35f, 0.5f), true);
            var fwd = Quaternion.Euler(90f, 0f, 0f);
            foreach (float sx in new[] { -1f, 1f }) yoke.Tube(0.018f, 6, V(0f, -0.04f, 0f), V(sx * 0.16f, 0.0f, 0f), V(sx * 0.16f, 0.16f, 0.0f));
            body.Lathe(V(0f, 0.16f, -0.18f), fwd, 20, new Vector2(0f, 0f), new Vector2(0.11f, 0f), new Vector2(0.135f, 0.12f), new Vector2(0.135f, 0.28f), new Vector2(0f, 0.28f));
            chrome.Lathe(V(0f, 0.16f, 0.09f), fwd, 20, new Vector2(0.125f, 0f), new Vector2(0.145f, 0f), new Vector2(0.145f, 0.03f), new Vector2(0.125f, 0.03f));
            lens.Lathe(V(0f, 0.16f, 0.105f), fwd, 20, new Vector2(0f, 0f), new Vector2(0.125f, 0f), new Vector2(0.115f, 0.014f), new Vector2(0f, 0.018f));
            yoke.Tube(0.012f, 5, V(0.16f, 0.16f, 0f), V(0.30f, 0.16f, -0.18f));                                      // handle
            foreach (float sx in new[] { -1f, 1f }) chrome.Lathe(V(sx * 0.165f, 0.16f, 0f), Quaternion.Euler(0f, 0f, sx * -90f), 8, new Vector2(0f, 0f), new Vector2(0.03f, 0f), new Vector2(0.03f, 0.02f), new Vector2(0f, 0.02f));
        }

        /// <summary>Pickup-only: a flat glowing ring on the ground (the "something to take here" marker).</summary>
        public static void GroundRing(ProcMesh.Bank bank, float inner, float outer)
        {
            var glow = bank.Of(ArtMaterials.Glow("Mount pickup ring", new Color(1f, 0.74f, 0.25f), 1.6f), false);
            glow.Lathe(V(0f, 0.04f, 0f), Quaternion.identity, 36, new Vector2(inner, 0f), new Vector2(outer, 0f), new Vector2(outer, 0.014f), new Vector2(inner, 0.014f));
        }

        /// <summary>Pickup-only: a small pallet for the model to stand on.</summary>
        public static void Pallet(ProcMesh.Bank bank)
        {
            var wood = bank.Of(ArtMaterials.Textured(ArtTextures.Planks(false), new Color(0.85f, 0.78f, 0.7f), 0.2f, 0f), true);
            for (int i = 0; i < 5; i++) wood.Box(V(0f, 0.115f, -0.45f + i * 0.225f), V(1.5f, 0.03f, 0.17f));
            foreach (float px in new[] { -0.6f, 0f, 0.6f }) wood.Box(V(px, 0.05f, 0f), V(0.14f, 0.08f, 1.1f));
        }
    }
}
