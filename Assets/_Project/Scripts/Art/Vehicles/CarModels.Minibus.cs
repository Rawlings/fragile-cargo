using UnityEngine;

namespace FragileCargo.Game.Art
{
    /// <summary>
    /// The hero expedition minibus (Land-Cruiser / VW-type safari van, see Docs/design/ART_BASELINE.md): 5.6 m x 2.2 m, roof deck 2.7 m, floor 0.72 m, tall window band,
    /// open right-hand doorway (no door), bull bar, snorkel, roof rack with luggage, spare wheel on the tailgate, two-tone faded paint with rust and mud.
    /// Everything is in car-art coordinates (origin on the ground under the middle of the car, nose +Z, y up) and drawn into a <see cref="ProcMesh.Bank"/>.
    /// The physics side (box shell colliders, wheel mounts) lives in GreyboxVehicleBuilder and uses the same numbers. Visual only.
    /// </summary>
    internal static partial class CarModels
    {
        public const float BusAxle = 1.65f, BusTrack = 1.0f, BusTyreR = 0.45f, BusTyreW = 0.30f;
        public const float BusFloor = 0.72f, BusHalf = 1.08f, BusRoofIn = 2.60f, BusRoofTop = 2.84f;

        public static readonly Color BusTeal = new Color(0.21f, 0.47f, 0.43f);
        public static readonly Color BusCream = new Color(0.90f, 0.85f, 0.68f);

        /// <summary>The driver's head (anchor; the camera rig moves 0.3 m back from it). Left-hand drive.</summary>
        /// <summary>Steering-wheel hub in bus-art space, and the wheel plane's pitch (about x).</summary>
        public static readonly Vector3 BusWheelHub = FragileCargo.Core.BusSeatLayout.WheelHubArt;
        public const float BusWheelTilt = FragileCargo.Core.BusSeatLayout.WheelTilt;
        /// <summary>Camera anchor: the driver's eye line (hip + 0.66 m up), 0.3 art-m ahead because PlayerCameraRig then steps 0.3 back in anchor space.</summary>
        public static readonly Vector3 BusDriverEye = new Vector3(-0.45f, 1.22f + 0.40f + 0.13f, 1.22f);
        /// <summary>Outside the left front door, facing outwards (-X).</summary>
        public static readonly Vector3 BusDriverDoor = new Vector3(-1.12f, 1.20f, 1.15f);

        private static readonly float[] BusSideZ = { -0.60f, 0.60f }; // sliding-door opening (right side)

        public static void BuildMinibus(ProcMesh.Bank bank, Color lower, Color upper)
        {
            Texture2D paintTex = ArtTextures.Paint();
            // Semi-matt weathered enamel with a soft clear-coat sheen: high smoothness + metal made the flanks mirror the jungle as wobbly "wet plastic" reflections.
            var paint = bank.Of(ArtMaterials.Enamel(new Color(lower.r * 0.78f, lower.g * 0.80f, lower.b * 0.80f), 0.40f, 0.02f), true); // a touch deeper: matte paint reads lighter than the old mirror finish
            var cream = bank.Of(ArtMaterials.Enamel(new Color(upper.r * 0.90f, upper.g * 0.89f, upper.b * 0.86f), 0.62f, 0.04f), true); // not blown out under the sun
            var accent = bank.Of(ArtMaterials.Enamel(new Color(0.86f, 0.40f, 0.11f), 0.60f, 0.04f), true);
            var glass = bank.Of(ArtMaterials.Glass(), false);
            var dark = bank.Of(new Color(0.035f, 0.035f, 0.04f), 0.3f, 0f, false);
            var plasticDark = bank.Of(new Color(0.08f, 0.08f, 0.085f), 0.22f, 0f, true);
            var rubber = bank.Of(new Color(0.06f, 0.06f, 0.065f), 0.25f, 0f, true);
            var chrome = bank.Of(new Color(0.92f, 0.94f, 0.97f), 1.0f, 1.0f, false);
            var mirrorFace = bank.Of(ArtMaterials.MirrorGlass(), false);
            var steel = bank.Of(ArtMaterials.Textured(ArtTextures.Steel(), new Color(0.88f, 0.88f, 0.9f), 0.3f, 0.5f), true);
            var blackSteel = bank.Of(ArtMaterials.Textured(ArtTextures.Steel(), new Color(0.22f, 0.22f, 0.24f), 0.35f, 0.5f), true);
            var bumperMat = bank.Of(new Color(0.11f, 0.11f, 0.12f), 0.35f, 0.05f, true);   // matte powder-coat: the steel texture read as blue sky-mirror slabs
            var bladeMat = bank.Of(new Color(0.40f, 0.41f, 0.43f), 0.3f, 0.2f, true);
            var rust = bank.Of(new Color(0.40f, 0.19f, 0.08f), 0.08f, 0.1f, false);
            var mud = bank.Of(ArtMaterials.Textured(ArtTextures.Mud(), new Color(0.30f, 0.24f, 0.19f), 0.3f, 0f), true);
            var crateWood = bank.Of(ArtMaterials.Textured(ArtTextures.Planks(false), new Color(0.85f, 0.78f, 0.7f), 0.2f, 0f), true);
            var canvasOlive = bank.Of(ArtMaterials.Textured(ArtTextures.Canvas(), new Color(0.50f, 0.50f, 0.30f), 0.1f, 0f), true);
            var canvasTan = bank.Of(ArtMaterials.Textured(ArtTextures.Canvas(), new Color(0.78f, 0.66f, 0.46f), 0.1f, 0f), true);
            var canvasOrange = bank.Of(ArtMaterials.Textured(ArtTextures.Canvas(), new Color(0.85f, 0.42f, 0.12f), 0.1f, 0f), true);
            var seatMat = bank.Of(ArtMaterials.Upholstery(new Color(0.70f, 0.48f, 0.30f), 0.3f), false);   // stitched vinyl/cloth with channel seams
            var seatPiping = bank.Of(ArtMaterials.Upholstery(new Color(0.46f, 0.30f, 0.17f), 0.35f), false);
            var trim = bank.Of(ArtMaterials.Upholstery(new Color(0.60f, 0.54f, 0.42f), 0.25f), false);   // door cards: stitched vinyl
            var floorMat = bank.Of(new Color(0.06f, 0.055f, 0.05f), 0.08f, 0f, false);
            var rubberMat = bank.Of(ArtMaterials.Textured(ArtTextures.RubberMat(), new Color(0.36f, 0.35f, 0.33f), 0.22f, 0f), false);
            var dashVinyl = bank.Of(ArtMaterials.Upholstery(new Color(0.20f, 0.19f, 0.18f), 0.28f), false);
            var dialSpeed = bank.Of(ArtMaterials.Textured(ArtTextures.Dial("speed", 40f, new Color(0.85f, 0.14f, 0.08f)), Color.white, 0.55f, 0f), false);
            var dialRev = bank.Of(ArtMaterials.Textured(ArtTextures.Dial("rev", 70f, new Color(0.85f, 0.14f, 0.08f)), Color.white, 0.55f, 0f), false);
            var dialFuel = bank.Of(ArtMaterials.Textured(ArtTextures.Dial("fuel", 120f, new Color(0.95f, 0.62f, 0.12f)), Color.white, 0.55f, 0f), false);
            var liner = bank.Of(ArtMaterials.Matte(new Color(0.55f, 0.49f, 0.37f), 0.10f), false);   // SUMMITFX: was a 0.55 emissive cream that blew out under sun; now matte, mild self-light
            var jerry = bank.Of(new Color(0.62f, 0.10f, 0.07f), 0.35f, 0.1f, true);
            var jerryGreen = bank.Of(new Color(0.28f, 0.34f, 0.18f), 0.3f, 0.1f, true);
            var lamp = bank.Of(ArtMaterials.Glow("Bus headlamp", new Color(1f, 0.95f, 0.78f), 1.4f), false);
            var tail = bank.Of(ArtMaterials.Glow("Bus tail lamp", new Color(0.9f, 0.05f, 0.04f), 1.2f), false);
            var amber = bank.Of(ArtMaterials.Glow("Bus indicator", new Color(1f, 0.55f, 0.05f), 1.0f), false);
            var gauge = bank.Of(ArtMaterials.Glow("Bus gauge", new Color(0.95f, 0.85f, 0.45f), 0.5f), false);
            var plate = bank.Of(PlateMaterial(true), false);
            var tyreMat = bank.Of(ArtMaterials.Paint(new Color(0.05f, 0.05f, 0.055f), 0.25f, 0f, true), true);
            var tyreText = bank.Of(new Color(0.20f, 0.19f, 0.17f), 0.12f, 0f, false);
            var rimMat = bank.Of(ArtMaterials.Textured(paintTex, new Color(0.88f, 0.86f, 0.78f), 0.35f, 0.4f), false);

            const float floorY = BusFloor, belt = 1.50f, roofIn = BusRoofIn, roofTop = BusRoofTop, half = BusHalf;
            const float zNose = 2.80f, zTail = -2.80f, zWind = 1.90f;
            // The art is scaled up as a whole (BusArtConfig.BusScale) but the physical axles are not: arches sit where the wheels really are.
            float bs = FragileCargo.Core.BusArtConfig.Active.BusScale;
            float axleArt = BusAxle / 1.25f; // physical wheelbase is stretched with BusScale beyond 1.25 (GreyboxVehicleBuilder)
            float[] axles = { axleArt, -axleArt };
            var mudDecal = bank.Of(MudDecalMaterial(), false);
            AddBusSkin(paint, mudDecal, axles);

            // ============================================================ lower body (hollow: walls, so the cabin is walk-in)
            foreach (float sx in new[] { -1f, 1f })
            {
                float xw = sx * 1.03f;
                // Upper strip of the lower body over the arches (full length), below it panels between the wheel arches.
                if (sx < 0f) paint.RoundBox(V(xw, 1.37f, -0.40f), V(0.10f, 0.62f, 4.64f), 0.035f);
                else
                {
                    paint.RoundBox(V(xw, 1.37f, 1.26f), V(0.10f, 0.62f, 1.32f), 0.035f);        // either side of the sliding-door opening
                    paint.RoundBox(V(xw, 1.37f, -1.71f), V(0.10f, 0.62f, 2.22f), 0.035f);
                }
                paint.RoundBox(V(xw, 0.80f, -2.50f), V(0.10f, 0.56f, 0.44f), 0.035f);             // rear quarter
                foreach (float[] sg in sx < 0f ? new[] { new[] { -2.71f, 1.91f } } : new[] { new[] { -2.71f, -0.64f }, new[] { 0.64f, 1.91f } })   // waist stripe (not across the doorway)
                    accent.RoundBox(V(sx * 1.085f, 1.56f, (sg[0] + sg[1]) * 0.5f), V(0.02f, 0.06f, sg[1] - sg[0]), 0.008f);
                if (sx < 0f) paint.RoundBox(V(xw, 0.80f, 0f), V(0.10f, 0.56f, 2.06f), 0.035f);
                else
                {
                    // right side: sill under the sliding-door opening, solid panel to the front arch
                    paint.RoundBox(V(xw, 0.62f, 0f), V(0.10f, 0.20f, 2.06f), 0.035f);
                    paint.RoundBox(V(xw, 0.80f, 0.80f), V(0.10f, 0.56f, 0.46f), 0.035f);          // lower panels beside the opening
                    paint.RoundBox(V(xw, 0.80f, -0.82f), V(0.10f, 0.56f, 0.46f), 0.035f);
                }
                // Fender over the front wheel and the bonnet sides.
                paint.RoundBox(V(sx * 0.93f, 1.22f, 1.95f), V(0.30f, 0.14f, 1.70f), 0.05f);
                foreach (float wz in axles)
                {
                    // Black flares round each arch and the black well behind the wheel.
                    plasticDark.Arc(V(sx * 1.03f, 0.52f, wz), 0.63f, 0.34f, -100f, 100f, 18, 0.045f);
                    dark.Box(V(sx * 0.86f, 0.80f, wz), V(0.03f, 0.55f, 1.10f));
                    // Wheel arch: a deep dark tunnel up into the body, a body-colour lip above it, and a splash of mud thrown up the panel behind the wheel.
                    dark.Arc(V(sx * 0.95f, 0.52f, wz), 0.58f, 0.22f, -95f, 95f, 20, 0.05f);
                    // Inner liner (mid-grey plastic, so the well reads as a shaped cavity rather than a black hole), plus a visible axle, leaf spring, shock and brake drum inside it.
                    plasticDark.Arc(V(sx * 0.90f, 0.52f, wz), 0.60f, 0.30f, -92f, 92f, 20, 0.04f);
                    blackSteel.Tube(0.055f, 8, V(sx * 0.45f, 0.50f, wz), V(sx * 0.95f, 0.50f, wz));
                    blackSteel.RoundBox(V(sx * 0.80f, 0.66f, wz), V(0.07f, 0.035f, 0.85f), 0.01f);            // leaf spring
                    blackSteel.RoundBox(V(sx * 0.80f, 0.70f, wz), V(0.07f, 0.03f, 0.60f), 0.01f);
                    steel.Tube(0.022f, 6, V(sx * 0.78f, 0.52f, wz + 0.16f), V(sx * 0.80f, 0.92f, wz + 0.10f)); // shock absorber
                    rust.Tube(0.040f, 6, V(sx * 0.80f, 0.52f, wz + 0.16f), V(sx * 0.80f, 0.60f, wz + 0.15f));
                    paint.Arc(V(sx * 1.16f, 0.52f, wz), 0.80f, 0.14f, -98f, 98f, 24, 0.05f);                  // bold bolt-on flare
                    plasticDark.Arc(V(sx * 1.185f, 0.52f, wz), 0.81f, 0.03f, -98f, 98f, 24, 0.03f);
                    paint.Arc(V(sx * 1.08f, 0.52f, wz), 0.74f, 0.05f, -92f, 92f, 20, 0.03f);                  // fender flare lip
                    paint.Arc(V(sx * 1.075f, 0.52f, wz), 0.67f, 0.07f, -100f, 100f, 20, 0.035f);
                    for (int m = 0; m < 5; m++)
                    {
                        float mh = ArtShapes.Hash01(m, (int)sx, 410 + (int)(wz * 10f)), mh2 = ArtShapes.Hash01(m, (int)sx, 430 + (int)(wz * 10f));
                        float ang = Mathf.Lerp(-95f, 95f, mh) * Mathf.Deg2Rad;
                        mud.Blob(V(sx * 1.088f, 0.52f + Mathf.Cos(ang) * 0.72f, wz + Mathf.Sin(ang) * 0.72f), V(0.006f, 0.03f + 0.05f * mh2, 0.03f + 0.07f * mh), Quaternion.identity, 6, 3, 0.3f, 20 + m);
                    }
                }
                // Rocker, running board, underbody.
                steel.RoundBox(V(sx * 1.24f, 0.34f, sx > 0f ? -0.05f : 1.15f), V(0.30f, 0.045f, sx > 0f ? 1.80f : 1.40f), 0.012f);
                foreach (float rz in sx > 0f ? new[] { -0.8f, 0f, 0.8f } : new[] { 0.65f, 1.15f, 1.65f })
                    blackSteel.Box(V(sx * 1.10f, 0.45f, rz), V(0.10f, 0.20f, 0.06f));
                // Corner posts: rounded rear corners.
                paint.RoundBox(V(sx * 0.95f, 1.53f, zTail + 0.12f), V(0.30f, 2.06f, 0.26f), 0.125f);
                tail.RoundBox(V(sx * 0.98f, 1.08f, zTail - 0.01f), V(0.15f, 0.45f, 0.06f), 0.03f);
                dark.RoundBox(V(sx * 0.98f, 1.08f, zTail + 0.01f), V(0.19f, 0.49f, 0.03f), 0.02f);
                amber.RoundBox(V(sx * 0.98f, 0.76f, zTail - 0.005f), V(0.14f, 0.08f, 0.05f), 0.02f);
            }

            // ---- door shut lines, hinges, handles and deliberate rust along the sills (follow the flank's tumblehome via FlankX) ----
            foreach (float sx in new[] { -1f, 1f })
            {
                if (sx < 0f)
                {
                    foreach (float gz in new[] { 0.60f, 1.80f })
                    {
                        float y0 = gz > 1f ? 1.00f : 0.58f;
                        var gap = new Vector3[6];
                        for (int k = 0; k < 6; k++) { float y = Mathf.Lerp(y0, 1.50f, k / 5f); gap[k] = V(-(FlankX(y) + 0.004f), y, gz); }
                        dark.Tube(0.011f, 4, gap);                                                          // door shut line
                    }
                    dark.Tube(0.010f, 4, V(-(FlankX(1.50f) + 0.004f), 1.495f, 0.60f), V(-(FlankX(1.50f) + 0.004f), 1.495f, 1.80f));                                                      // belt-line gap above the door
                    chrome.RoundBox(V(-(FlankX(1.22f) + 0.025f), 1.22f, 0.76f), V(0.045f, 0.05f, 0.24f), 0.018f);  // door handle
                    dark.Box(V(-(FlankX(1.22f) + 0.008f), 1.22f, 0.76f), V(0.014f, 0.09f, 0.30f));             // handle recess
                    foreach (float hy in new[] { 1.08f, 1.42f }) blackSteel.RoundBox(V(-(FlankX(hy) + 0.012f), hy, 1.80f), V(0.04f, 0.17f, 0.05f), 0.012f);   // hinges
                }
                // rocker rust between the arches, broken up, plus a rust lip along the door-sill edge
                foreach (float rzs in new[] { -0.55f, -0.05f, 0.42f })
                    rust.RoundBox(V(sx * (FlankX(0.56f) + 0.004f), 0.56f, rzs + 0.12f), V(0.010f, 0.06f, 0.30f + 0.12f * ArtShapes.Hash01((int)(rzs * 10f), (int)sx, 77)), 0.004f);
            }
            // Nose and bonnet: ONE lofted skin from the cowl to a rolled leading edge: shoulders rounded, bonnet sloping and domed, corners squaring up towards the front.
            {
                const int ns = 18;
                var rg = new Vector3[ns + 1][];
                for (int i = 0; i <= ns; i++)
                {
                    float t = i / (float)ns, z = Mathf.Lerp(1.90f, 2.80f, t);
                    float e = Mathf.Clamp01((t - 0.84f) / 0.16f); e *= e;                       // rolled leading edge
                    float top = 1.33f - 0.06f * t * t - 0.09f * e, bot = 0.60f + 0.07f * e;
                    float hw = 1.048f - 0.075f * t - 0.11f * e;
                    rg[i] = ProcMesh.Ring(0f, (top + bot) * 0.5f, z, hw, (top - bot) * 0.5f, 0.05f * (1f - t * 0.45f), 36, Mathf.Lerp(2.9f, 4.2f, t));
                }
                paint.Loft(rg);
            }
            // Bonnet character: two pressed ridges, louvres, a latch, and a body-colour grille surround with a bevelled chrome frame.
            foreach (float sx in new[] { -1f, 1f })
            {
                paint.Tube(0.016f, 6, V(sx * 0.34f, 1.345f, 1.99f), V(sx * 0.34f, 1.335f, 2.30f), V(sx * 0.34f, 1.310f, 2.62f), V(sx * 0.34f, 1.250f, 2.74f));
                for (int i = 0; i < 4; i++) dark.RoundBox(V(sx * 0.84f, 1.30f, 2.06f + i * 0.055f), V(0.24f, 0.008f, 0.022f), 0.004f);
            }
            chrome.RoundBox(V(0f, 1.15f, 2.765f), V(0.10f, 0.045f, 0.035f), 0.012f);
            accent.RoundBox(V(0f, 1.13f, zNose - 0.012f), V(1.90f, 0.035f, 0.03f), 0.01f);
            dark.RoundBox(V(0f, 0.90f, zNose - 0.02f), V(1.12f, 0.33f, 0.07f), 0.04f);             // recessed grille opening
            Vector3[] grilleFrame = RoundRectPath(0f, 0.90f, zNose + 0.012f, 0.58f, 0.185f, 0.07f, 4);
            chrome.Tube(0.022f, 7, grilleFrame);
            for (int i = 0; i < 6; i++) chrome.Tube(0.008f, 5, V(-0.54f, 0.76f + i * 0.057f, zNose - 0.006f), V(0.54f, 0.76f + i * 0.057f, zNose - 0.006f));
            for (int i = -4; i <= 4; i++) blackSteel.Tube(0.006f, 4, V(i * 0.12f, 0.725f, zNose - 0.012f), V(i * 0.12f, 1.075f, zNose - 0.012f));
            // Wing-top and valance shadow lines, and a satin lower valance below the grille.
            bumperMat.RoundBox(V(0f, 0.665f, 2.775f), V(2.00f, 0.09f, 0.08f), 0.035f);
            foreach (float sx in new[] { -1f, 1f })
            {
                var face = Quaternion.Euler(90f, 0f, 0f);
                Vector3 c = V(sx * 0.72f, 0.97f, zNose - 0.045f);
                // Deep chrome bezel, black reflector bowl, glowing bulb cluster, and a clear convex glass lens over it all.
                chrome.Lathe(c + V(0f, 0f, -0.01f), face, 24, new Vector2(0f, 0f), new Vector2(0.185f, 0f), new Vector2(0.185f, 0.035f), new Vector2(0.172f, 0.075f), new Vector2(0.148f, 0.095f), new Vector2(0.14f, 0.07f), new Vector2(0f, 0.05f));
                dark.Lathe(c + V(0f, 0f, 0.01f), face, 20, new Vector2(0f, 0.05f), new Vector2(0.14f, 0.05f), new Vector2(0.13f, 0.08f), new Vector2(0f, 0.01f));
                lamp.Lathe(c + V(0f, 0f, 0.018f), face, 18, new Vector2(0f, 0.05f), new Vector2(0.075f, 0.05f), new Vector2(0.07f, 0.075f), new Vector2(0f, 0.085f));
                glass.Lathe(c + V(0f, 0f, 0.012f), face, 22, new Vector2(0f, 0.095f), new Vector2(0.135f, 0.085f), new Vector2(0.15f, 0.07f), new Vector2(0.15f, 0.085f), new Vector2(0.12f, 0.115f), new Vector2(0f, 0.135f));
                chrome.Tube(0.012f, 6, RoundRectPath(sx * 0.72f, 0.97f, zNose - 0.05f, 0.215f, 0.215f, 0.215f, 4));                     // wing-top eyebrow ring
                amber.RoundBox(V(sx * 0.98f, 0.97f, zNose - 0.10f), V(0.07f, 0.12f, 0.10f), 0.02f);
                // Bonnet hinge, wiper pair.
                dark.Box(V(sx * 0.55f, 1.30f, 1.93f), V(0.30f, 0.012f, 0.012f));
                // Bull bar: uprights and hoop, plus auxiliary driving lamps.
                blackSteel.Tube(0.035f, 7, V(sx * 0.62f, 0.52f, 2.88f), V(sx * 0.62f, 0.75f, 3.00f), V(sx * 0.62f, 1.18f, 3.00f), V(sx * 0.50f, 1.30f, 2.92f), V(sx * 0.22f, 1.30f, 2.92f));
                blackSteel.Tube(0.03f, 7, V(sx * 0.62f, 1.18f, 3.00f), V(sx * 0.62f, 1.18f, 2.84f));
                var aux = Quaternion.Euler(90f, 0f, 0f);
                chrome.Lathe(V(sx * 0.36f, 1.20f, 3.00f), aux, 14, new Vector2(0f, 0f), new Vector2(0.075f, 0f), new Vector2(0.075f, 0.05f), new Vector2(0.065f, 0.07f), new Vector2(0f, 0.07f));
                lamp.Lathe(V(sx * 0.36f, 1.20f, 3.00f + 0.07f), aux, 14, new Vector2(0f, 0f), new Vector2(0.06f, 0f), new Vector2(0.055f, 0.01f), new Vector2(0f, 0.012f));
                blackSteel.Tube(0.03f, 6, V(sx * 0.36f, 1.30f, 2.92f), V(sx * 0.36f, 1.20f, 3.00f));
                // Tow shackles, red.
                jerry.Lathe(V(sx * 0.88f, 0.42f, 3.06f), Quaternion.Euler(90f, 0f, 0f), 8, new Vector2(0f, 0f), new Vector2(0.03f, 0f), new Vector2(0.03f, 0.05f), new Vector2(0f, 0.05f));
            }
            // Bumper: steel, black, chunky, with a winch.
            bumperMat.RoundBox(V(0f, 0.45f, 2.91f), V(1.84f, 0.30f, 0.34f), 0.13f);              // bevelled centre section, wrapped ends angled back
            bladeMat.RoundBox(V(0f, 0.57f, 2.925f), V(1.86f, 0.09f, 0.35f), 0.042f);               // chrome blade
            foreach (float cs in new[] { -1f, 1f })
            {
                bumperMat.RoundBox(V(cs * 1.05f, 0.45f, 2.84f), V(0.56f, 0.30f, 0.34f), 0.13f, Quaternion.Euler(0f, cs * 28f, 0f));
                bladeMat.RoundBox(V(cs * 1.05f, 0.57f, 2.855f), V(0.58f, 0.09f, 0.35f), 0.042f, Quaternion.Euler(0f, cs * 28f, 0f));
                dark.RoundBox(V(cs * 0.55f, 0.41f, 2.955f), V(0.50f, 0.07f, 0.04f), 0.015f);       // steel step pads
            }
            steel.RoundBox(V(0f, 0.62f, 2.97f), V(0.50f, 0.20f, 0.20f), 0.05f);
            dark.Lathe(V(0f, 0.62f, 3.07f), Quaternion.Euler(90f, 0f, 0f), 12, new Vector2(0f, 0f), new Vector2(0.075f, 0f), new Vector2(0.075f, 0.01f), new Vector2(0f, 0.01f));
            blackSteel.Tube(0.03f, 7, V(-0.62f, 1.30f, 2.92f), V(-0.22f, 1.30f, 2.92f), V(0.22f, 1.30f, 2.92f), V(0.62f, 1.30f, 2.92f));
            blackSteel.Tube(0.03f, 7, V(-0.22f, 1.30f, 2.92f), V(0.22f, 1.30f, 2.92f));
            // Bonnet and fender mud, rust on the front edge.
            mud.RoundBox(V(0f, 0.55f, zNose - 0.07f), V(2.0f, 0.14f, 0.012f), 0.004f);

            // ============================================================ glass house: pillars, glass, header, roof
            // Windscreen: tilted glass, frame, central rubber, A-pillars.
            float wsA = Mathf.Atan2(0.33f, 1.40f) * Mathf.Rad2Deg;
            glass.Box(V(0f, 1.90f, 1.735f), V(1.94f, 1.42f, 0.025f), Quaternion.Euler(-wsA, 0f, 0f));
            cream.Box(V(0f, 1.27f, 1.90f), V(2.12f, 0.035f, 0.07f));                          // cowl rail
            cream.Box(V(0f, 2.58f, 1.57f), V(2.00f, 0.08f, 0.10f));
            // Split screen: a body-colour centre post (with rubber beads either side) divides the glass into two flat panes.
            rubber.Box(V(0f, 1.90f, 1.728f), V(0.014f, 1.42f, 0.02f), Quaternion.Euler(-wsA, 0f, 0f));   // chunky body-colour centre post, proud of the glass so it reads from the front 3/4
            
            
            {
                // Wipers parked low along the cowl, and the grimed arc each blade sweeps over the glass.
                var wt = Quaternion.Euler(-wsA, 0f, 0f);
                Vector3 W(float u, float v, float off) => V(0f, 1.90f, 1.735f) + wt * new Vector3(u, v, -off);
                foreach (float wx in new[] { -1f, 1f })
                {
                    float px = wx * 0.30f, py = -0.665f;
                    plasticDark.Tube(0.007f, 4, W(px - 0.20f * wx, py, 0.03f), W(px + 0.20f * wx, py + 0.015f, 0.03f));
                    chrome.Lathe(W(px - 0.20f * wx, py, 0.026f), Quaternion.Euler(90f - wsA, 0f, 0f), 6, new Vector2(0f, 0f), new Vector2(0.014f, 0f), new Vector2(0.014f, 0.014f), new Vector2(0f, 0.014f));
                }
            }
            {
                // Seal bead + thin chrome trim round the glass: a rounded rectangle in the glass plane (corner radius 0.12), tilted with the screen.
                var tilt = Quaternion.Euler(-wsA, 0f, 0f);
                Vector3[] seal = RoundRectPath(0f, 0f, 0f, 0.97f, 0.71f, 0.15f, 5);
                for (int i = 0; i < seal.Length; i++) seal[i] = V(0f, 1.90f, 1.735f) + tilt * seal[i];
                rubber.Tube(0.026f, 6, seal);
                Vector3[] trimPath = RoundRectPath(0f, 0f, -0.012f, 0.975f, 0.715f, 0.15f, 5);
                for (int i = 0; i < trimPath.Length; i++) trimPath[i] = V(0f, 1.90f, 1.735f) + tilt * trimPath[i];
                chrome.Tube(0.008f, 5, trimPath);
            }
            foreach (float sx in new[] { -1f, 1f })
            {
                cream.Tube(0.026f, 7, V(sx * 1.045f, 1.20f, 1.90f), V(sx * 0.99f, 2.00f, 1.74f), V(sx * 0.965f, 2.60f, 1.57f));
                // Side pillars and glass panes (the sliding-door opening on the right has no body glass).
                float[] pillars = { 1.74f, 0.60f, -0.60f, -1.33f, -2.05f, -2.68f };
                foreach (float pz in pillars) cream.RoundBox(V(sx * 1.004f, 2.125f, pz), V(0.10f, 0.88f, pz > 1.7f ? 0.05f : 0.09f), pz > 1.7f ? 0.02f : 0.045f, Quaternion.Euler(0f, 0f, sx * 4f));   // rolled (nearly round) pillars
                // Right side: no belt rail / swage across the open doorway (z -0.60..0.60), or players walk through floating bars.
                if (sx < 0f) cream.RoundBox(V(sx * 1.04f, 1.69f, -0.50f), V(0.10f, 0.07f, 4.50f), 0.02f);    // belt rail
                else foreach (float[] sg in new[] { new[] { -2.75f, -0.60f }, new[] { 0.60f, 1.75f } }) cream.RoundBox(V(sx * 1.04f, 1.69f, (sg[0] + sg[1]) * 0.5f), V(0.10f, 0.07f, sg[1] - sg[0]), 0.02f);
                cream.RoundBox(V(sx * 0.968f, 2.55f, -0.50f), V(0.10f, 0.07f, 4.50f), 0.02f, Quaternion.Euler(0f, 0f, sx * 4f));    // header rail
                float[][] panes = sx < 0f
                    ? new[] { new[] { 0.65f, 1.69f }, new[] { -0.55f, 0.55f }, new[] { -1.28f, -0.65f }, new[] { -2.00f, -1.38f }, new[] { -2.63f, -2.10f } }
                    : new[] { new[] { 0.65f, 1.69f }, new[] { -1.28f, -0.65f }, new[] { -2.00f, -1.38f }, new[] { -2.63f, -2.10f } };
                
                foreach (float[] p in panes)
                {
                    float zc = (p[0] + p[1]) * 0.5f, zl = p[1] - p[0];
                    rubber.Box(V(sx * 0.984f, 2.12f + 0.40f, zc), V(0.05f, 0.028f, zl + 0.01f), Quaternion.Euler(0f, 0f, sx * 4f));   // rubber window seal, top
                    rubber.Box(V(sx * 1.050f, 2.12f - 0.40f, zc), V(0.05f, 0.028f, zl + 0.01f), Quaternion.Euler(0f, 0f, sx * 4f));   // bottom
                    rubber.Box(V(sx * 1.017f, 2.12f, p[0]), V(0.05f, 0.80f, 0.026f), Quaternion.Euler(0f, 0f, sx * 4f));               // sides
                    rubber.Box(V(sx * 1.017f, 2.12f, p[1]), V(0.05f, 0.80f, 0.026f), Quaternion.Euler(0f, 0f, sx * 4f));
                }
                // Swaged beltline: a pressed shoulder crease (raised bead over a shadow groove) running the full length under the windows, and a matching sill swage.
                foreach (float[] sg in sx < 0f ? new[] { new[] { -2.70f, 1.90f } } : new[] { new[] { -2.70f, -0.64f }, new[] { 0.64f, 1.90f } })   // right side leaves the doorway clear
                {
                    float sc = (sg[0] + sg[1]) * 0.5f, sl = sg[1] - sg[0];
                    cream.RoundBox(V(sx * 1.112f, 1.30f, sc), V(0.07f, 0.075f, sl), 0.035f);
                    dark.Box(V(sx * 1.100f, 1.250f, sc), V(0.02f, 0.016f, sl - 0.04f));
                    dark.Box(V(sx * 1.100f, 1.350f, sc), V(0.02f, 0.012f, sl - 0.04f));
                }
                paint.RoundBox(V(sx * 1.098f, 0.60f, -0.40f), V(0.035f, 0.04f, 4.60f), 0.016f);
                // Door seams, handles, mirrors.
                dark.Box(V(sx * 1.128f, 1.19f, 0.60f), V(0.008f, 1.00f, 0.012f));
                dark.Box(V(sx * 1.128f, 1.19f, 1.72f), V(0.008f, 1.00f, 0.012f));
                chrome.RoundBox(V(sx * 1.14f, 1.50f, 0.78f), V(0.04f, 0.03f, 0.17f), 0.012f);
                if (sx < 0f)
                {
                    foreach (float seam in new[] { -0.60f, -1.75f }) dark.Box(V(sx * 1.128f, 1.19f, seam), V(0.008f, 1.00f, 0.012f));
                    chrome.RoundBox(V(sx * 1.14f, 1.50f, -0.78f), V(0.04f, 0.03f, 0.17f), 0.012f);
                }
                // Big truck mirror on a stalk.
                chrome.Tube(0.014f, 5, V(sx * 1.08f, 1.30f, 1.80f), V(sx * 1.22f, 1.62f, 1.84f));
                AddDoorMirror(plasticDark, chrome, mirrorFace, V(sx * 1.26f, 1.72f, 1.86f), sx);   // rounded housing + glossy face (CarModels.Mirror.cs)
                chrome.Tube(0.012f, 5, V(sx * 1.10f, 1.62f, 1.82f), V(sx * 1.24f, 1.55f, 1.86f));                     // lower stay
            }
            AddDoorMirror(plasticDark, chrome, mirrorFace, V(0.80f, 1.50f, 2.12f), 1f);   // right wing mirror, visible through the screen
            chrome.Tube(0.012f, 5, V(0.84f, 1.32f, 2.10f), V(0.80f, 1.46f, 2.12f));
            // Roof: cream slab with rounded edges, drip rails, a light bar at the front.
            {
                // Crowned roof shell, rounder in plan (end power 3.4) and tapering towards the nose: 1.10 m half-width at the tail, 1.01 m over the windscreen.
                const int rs = 26;
                var rr = new Vector3[rs + 1][];
                for (int i = 0; i <= rs; i++)
                {
                    float t = i / (float)rs, z = Mathf.Lerp(-2.86f, 1.92f, t), e = Mathf.Abs(t * 2f - 1f);
                    float sc = Mathf.Max(0.05f, Mathf.Pow(Mathf.Max(0f, 1f - Mathf.Pow(e, 3.4f)), 0.5f));
                    float sh = 0.55f + 0.45f * sc, tap = 1.10f - 0.09f * Mathf.Clamp01((z + 2.4f) / 4.3f);
                    rr[i] = ProcMesh.Ring(0f, 2.70f, z, tap * sc, 0.085f * sh, 0.04f * sc, 28, 4.4f);
                }
                cream.Loft(rr);
            }
            liner.Box(V(0f, roofIn - 0.012f, -0.55f), V(2.04f, 0.02f, 4.50f));
            foreach (float sx in new[] { -1f, 1f }) liner.Box(V(sx * 0.99f, roofIn - 0.04f, -0.55f), V(0.05f, 0.07f, 4.50f), Quaternion.Euler(0f, 0f, sx * -20f));   // headliner cant rails
            {
                // Rolled roof edge: a cream gutter bead round the whole roof outline (rounded plan corners) softens the slab edge into the walls, plus a dark drip line under it.
                const float gx = 1.075f, gxf = 1.00f, gz0 = -2.84f, gz1 = 1.60f, gr = 0.40f, gy = 2.655f;
                var path = new System.Collections.Generic.List<Vector3>();
                void Arc(float cx, float cz, float a0)
                {
                    for (int i = 0; i <= 6; i++) { float a = (a0 + 90f * i / 6f) * Mathf.Deg2Rad; path.Add(V(cx + Mathf.Cos(a) * gr, gy, cz + Mathf.Sin(a) * gr)); }
                }
                Arc(gxf - gr, gz1 - gr, 0f); Arc(-gxf + gr, gz1 - gr, 90f); Arc(-gx + gr, gz0 + gr, 180f); Arc(gx - gr, gz0 + gr, 270f);
                path.Add(path[0]);
                cream.Tube(0.04f, 7, path.ToArray());
                var low = new Vector3[path.Count];
                for (int i = 0; i < low.Length; i++) low[i] = path[i] + V(0f, -0.045f, 0f);
                dark.Tube(0.012f, 5, low);
            }
            // Pressed roof ribs, and rain grime running down from the rack feet (read as weathering from above).
            foreach (float ribX in new[] { -0.52f, 0.0f, 0.52f }) cream.RoundBox(V(ribX, 2.745f, -0.55f), V(0.05f, 0.012f, 4.1f), 0.005f);
            foreach (float gx in new[] { -0.95f, -0.40f, 0.40f, 0.95f })
                for (int gz = 0; gz < 4; gz++)
                {
                    float h = ArtShapes.Hash01(gz, (int)(gx * 10f), 950);
                    mud.RoundBox(V(gx, 2.727f, -2.1f + gz * 1.15f + h * 0.3f), V(0.07f + 0.05f * h, 0.006f, 0.55f + 0.5f * h), 0.003f);
                }
            foreach (float sx in new[] { -1f, 1f }) steel.Tube(0.012f, 5, V(sx * 1.10f, 2.83f, -2.80f), V(sx * 1.10f, 2.83f, 1.75f));
            blackSteel.RoundBox(V(0f, 2.90f, 1.66f), V(1.5f, 0.10f, 0.16f), 0.03f);
            foreach (float lx in new[] { -0.45f, -0.15f, 0.15f, 0.45f })
            {
                chrome.Lathe(V(lx, 2.91f, 1.745f), Quaternion.Euler(90f, 0f, 0f), 12, new Vector2(0f, 0f), new Vector2(0.065f, 0f), new Vector2(0.065f, 0.04f), new Vector2(0.055f, 0.06f), new Vector2(0f, 0.06f));
                lamp.Lathe(V(lx, 2.91f, 1.745f + 0.06f), Quaternion.Euler(90f, 0f, 0f), 12, new Vector2(0f, 0f), new Vector2(0.05f, 0f), new Vector2(0.045f, 0.01f), new Vector2(0f, 0.012f));
            }

            // Snorkel up the right A-pillar to the roofline, and a whip antenna.
            blackSteel.Tube(0.05f, 8, V(1.02f, 1.05f, 2.05f), V(1.15f, 1.40f, 2.00f), V(1.19f, 2.00f, 1.92f), V(1.19f, 2.72f, 1.86f), V(1.19f, 2.92f, 1.92f));
            blackSteel.Lathe(V(1.19f, 2.92f, 1.92f), Quaternion.Euler(90f, 0f, 0f), 10, new Vector2(0.05f, 0f), new Vector2(0.095f, 0.10f), new Vector2(0.10f, 0.16f), new Vector2(0.06f, 0.17f));
            dark.Lathe(V(1.19f, 2.92f, 1.92f + 0.168f), Quaternion.Euler(90f, 0f, 0f), 10, new Vector2(0f, 0f), new Vector2(0.075f, 0f), new Vector2(0.075f, 0.004f), new Vector2(0f, 0.004f));
            blackSteel.Tube(0.04f, 6, V(1.19f, 1.30f, 1.95f), V(1.19f, 1.40f, 2.0f));
            dark.Tube(0.008f, 4, V(-0.85f, 2.84f, -0.1f), V(-0.85f, 3.60f, -0.2f));

            // ============================================================ rear: tailgate, window, spare wheel, step bumper, tow bar
            paint.RoundBox(V(0f, 1.10f, zTail + 0.07f), V(1.96f, 1.16f, 0.10f), 0.04f);
            glass.Box(V(0f, 2.12f, zTail + 0.07f), V(1.80f, 0.80f, 0.022f));
            cream.RoundBox(V(0f, 1.69f, zTail + 0.07f), V(1.96f, 0.07f, 0.12f), 0.02f);
            cream.RoundBox(V(0f, 2.55f, zTail + 0.07f), V(1.96f, 0.07f, 0.12f), 0.02f);
            dark.Box(V(0f, 1.0f, zTail - 0.003f), V(0.012f, 0.96f, 0.012f));                 // tailgate seam
            // Rear doors: split barn doors with a rubber centre seal over the window, outer seams, hinges and a swaged crease.
            cream.RoundBox(V(0f, 2.12f, zTail + 0.055f), V(0.07f, 0.82f, 0.06f), 0.025f);
            dark.Box(V(0f, 2.12f, zTail + 0.02f), V(0.012f, 0.80f, 0.012f));
            paint.RoundBox(V(0f, 0.62f, zTail - 0.005f), V(1.90f, 0.035f, 0.03f), 0.014f);
            foreach (float hx in new[] { -0.96f, 0.96f }) dark.Box(V(hx, 1.0f, zTail - 0.004f), V(0.010f, 0.96f, 0.012f));
            chrome.RoundBox(V(-0.06f, 1.12f, zTail - 0.02f), V(0.05f, 0.14f, 0.04f), 0.015f);
            foreach (float hy in new[] { 0.7f, 1.35f })
                foreach (float hx in new[] { -0.85f, 0.85f }) blackSteel.Box(V(hx, hy, zTail - 0.015f), V(0.12f, 0.07f, 0.03f));
            // Spare wheel on a carrier on the right half of the gate.
            var spareRot = Quaternion.Euler(-90f, 0f, 0f);
            BusWheelParts(tyreMat, rimMat, dark, chrome, V(0.38f, 1.12f, zTail - 0.06f), spareRot, BusTyreR, BusTyreW, tyreText);
            blackSteel.RoundBox(V(0.38f, 1.12f, zTail - 0.02f), V(0.30f, 0.30f, 0.05f), 0.02f);
            // License plate (a number the game invented) on the left half of the gate.
            dark.Box(V(-0.50f, 0.90f, zTail - 0.006f), V(0.56f, 0.15f, 0.012f));
            PlateQuad(plate, V(-0.50f, 0.90f, zTail - 0.016f), Quaternion.identity, -1f, 5);
            // Step bumper and tow bar with the ball the trailer hitches on (0.8 m above the ground, 3.1 m behind the middle).
            bumperMat.RoundBox(V(0f, 0.36f, zTail - 0.17f), V(2.16f, 0.14f, 0.34f), 0.05f);
            for (int i = 0; i < 6; i++) dark.Box(V(-0.80f + i * 0.32f, 0.435f, zTail - 0.17f), V(0.14f, 0.012f, 0.28f));
            float ballY = (0.29f + 0.65f) / bs; // keeps the physical tow ball height (HitchConfig.AnchorOnTow.y) whatever BusScale is
            blackSteel.RoundBox(V(0f, ballY - 0.08f, -2.95f), V(0.12f, 0.16f, 0.50f), 0.03f);
            steel.Lathe(V(0f, ballY, -3.10f), Quaternion.identity, 12, new Vector2(0.045f, 0f), new Vector2(0.045f, 0.04f), new Vector2(0.032f, 0.08f), new Vector2(0f, 0.09f));
            mud.RoundBox(V(0f, 0.55f, zTail - 0.005f), V(1.9f, 0.20f, 0.012f), 0.005f);

            // The right-hand sliding door is gone: the doorway is simply open, so anyone can step straight in (no door panel or tracks outside the body).

            // ============================================================ roof rack and luggage
            float rackY = roofTop + 0.04f;
            float rz0 = 1.05f, rz1 = -2.60f, rx = 0.98f;
            var rope = bank.Of(ArtMaterials.Textured(ArtTextures.Canvas(), new Color(0.74f, 0.62f, 0.40f), 0.05f, 0f), true);
            foreach (float sx in new[] { -1f, 1f })
            {
                steel.Tube(0.010f, 6, V(sx * rx, rackY + 0.20f, rz0), V(sx * rx, rackY + 0.20f, rz1));   // top rail: thin
                steel.Tube(0.008f, 5, V(sx * rx, rackY + 0.03f, rz0), V(sx * rx, rackY + 0.03f, rz1));
                for (int i = 0; i < 6; i++)
                {
                    float lz = Mathf.Lerp(rz0, rz1, i / 5f);
                    steel.Tube(0.007f, 5, V(sx * rx, rackY - 0.02f, lz), V(sx * rx, rackY + 0.20f, lz));  // uprights
                    if (i < 5) steel.Tube(0.005f, 4, V(sx * rx, rackY + 0.03f, lz), V(sx * rx, rackY + 0.20f, Mathf.Lerp(rz0, rz1, (i + 1) / 5f)));   // diagonal braces
                }
            }
            steel.Tube(0.010f, 6, V(-rx, rackY + 0.20f, rz0), V(rx, rackY + 0.20f, rz0));
            steel.Tube(0.010f, 6, V(-rx, rackY + 0.20f, rz1), V(rx, rackY + 0.20f, rz1));
            for (int i = 1; i < 5; i++) { float cz = Mathf.Lerp(rz0, rz1, i / 5f); steel.Tube(0.007f, 5, V(-rx, rackY + 0.20f, cz), V(rx, rackY + 0.20f, cz)); }   // cross bars on the top rail line
            for (int i = 0; i < 14; i++) steel.Tube(0.006f, 4, V(-rx, rackY + 0.05f, Mathf.Lerp(rz0, rz1, i / 13f)), V(rx, rackY + 0.05f, Mathf.Lerp(rz0, rz1, i / 13f)));   // slat bars
            for (int i = 0; i < 3; i++) steel.Tube(0.006f, 4, V(-0.5f + i * 0.5f, rackY + 0.05f, rz0), V(-0.5f + i * 0.5f, rackY + 0.05f, rz1));                              // runners
            // Kit in three bays front to back: two jerrycans and a hard case; a wooden crate with a rolled tarp; a bag and a spare tyre lying flat. All lashed with rope.
            jerry.RoundBox(V(-0.62f, rackY + 0.31f, 0.55f), V(0.50f, 0.52f, 0.20f), 0.04f, Quaternion.Euler(0f, 90f, 0f));
            jerry.RoundBox(V(-0.62f, rackY + 0.60f, 0.55f), V(0.14f, 0.07f, 0.10f), 0.02f);
            jerryGreen.RoundBox(V(-0.30f, rackY + 0.31f, 0.55f), V(0.50f, 0.52f, 0.20f), 0.04f, Quaternion.Euler(0f, 90f, 0f));
            jerryGreen.RoundBox(V(-0.30f, rackY + 0.60f, 0.55f), V(0.14f, 0.07f, 0.10f), 0.02f);
            blackSteel.RoundBox(V(0.45f, rackY + 0.26f, 0.45f), V(0.75f, 0.40f, 0.55f), 0.05f);
            steel.Box(V(0.45f, rackY + 0.465f, 0.45f), V(0.70f, 0.012f, 0.05f));
            crateWood.RoundBox(V(0f, rackY + 0.25f, -0.85f), V(1.50f, 0.38f, 0.70f), 0.02f);
            canvasTan.Lathe(V(-0.62f, rackY + 0.57f, -0.85f), Quaternion.Euler(0f, 0f, -90f), 14, new Vector2(0f, 0f), new Vector2(0.11f, 0f), new Vector2(0.115f, 0.03f), new Vector2(0.115f, 1.15f), new Vector2(0.11f, 1.18f), new Vector2(0f, 1.18f));
            canvasOlive.Blob(V(-0.42f, rackY + 0.26f, -1.95f), V(0.42f, 0.26f, 0.32f), Quaternion.identity, 12, 8, 0.03f, 3);
            BusWheelParts(tyreMat, rimMat, dark, chrome, V(0.42f, rackY + 0.04f, -1.95f), Quaternion.identity, BusTyreR, BusTyreW, tyreText);   // spare, lying flat
            // Rope lashings: loops round each load (x-y plane, at a given z), plus a long diagonal cross-lash over the crate and the tarp roll.
            foreach (float lz in new[] { 0.45f, 0.65f })
            {
                rope.Tube(0.011f, 5, V(-0.88f, rackY + 0.06f, lz), V(-0.88f, rackY + 0.62f, lz), V(-0.20f, rackY + 0.62f, lz), V(-0.20f, rackY + 0.06f, lz), V(-0.88f, rackY + 0.06f, lz));
                rope.Tube(0.011f, 5, V(0.08f, rackY + 0.04f, lz), V(0.08f, rackY + 0.48f, lz), V(0.82f, rackY + 0.48f, lz), V(0.82f, rackY + 0.04f, lz), V(0.08f, rackY + 0.04f, lz));
            }
            foreach (float lz in new[] { -0.62f, -1.08f })
                rope.Tube(0.011f, 5, V(-0.78f, rackY + 0.04f, lz), V(-0.78f, rackY + 0.45f, lz), V(0.78f, rackY + 0.45f, lz), V(0.78f, rackY + 0.04f, lz), V(-0.78f, rackY + 0.04f, lz));
            rope.Tube(0.010f, 5, V(-0.75f, rackY + 0.45f, -0.55f), V(0.0f, rackY + 0.46f, -0.85f), V(0.75f, rackY + 0.45f, -1.12f));
            rope.Tube(0.010f, 5, V(0.75f, rackY + 0.45f, -0.55f), V(0.0f, rackY + 0.46f, -0.85f), V(-0.75f, rackY + 0.45f, -1.12f));
            rope.Tube(0.011f, 5, V(-0.80f, rackY + 0.04f, -1.95f), V(-0.80f, rackY + 0.40f, -1.95f), V(-0.04f, rackY + 0.40f, -1.95f), V(-0.04f, rackY + 0.04f, -1.95f));
            rope.Tube(0.011f, 5, V(0.40f, rackY + 0.04f, -1.62f), V(0.40f, rackY + 0.30f, -1.62f), V(0.40f, rackY + 0.04f, -2.28f));
            rope.Tube(0.010f, 5, V(0.05f, rackY + 0.05f, -1.78f), V(0.42f, rackY + 0.15f, -1.78f), V(0.80f, rackY + 0.05f, -1.78f));   // lashing over the spare
            foreach (float cz in new[] { 0.35f, 0.75f, -0.60f, -1.10f }) rubber.RoundBox(V(0f, rackY + 0.47f, cz), V(0.04f, 0.014f, 0.05f), 0.007f);
            // Rear ladder up the right corner.
            foreach (float lx in new[] { 0.82f, 1.02f })
                steel.Tube(0.017f, 5, V(lx, 0.62f, zTail - 0.07f), V(lx, 1.5f, zTail - 0.07f), V(lx, 2.5f, zTail - 0.07f), V(lx, roofTop + 0.12f, zTail + 0.06f));
            for (int i = 0; i < 8; i++) steel.Tube(0.012f, 4, V(0.82f, 0.9f + i * 0.22f, zTail - 0.07f), V(1.02f, 0.9f + i * 0.22f, zTail - 0.07f));

            // ============================================================ underbody (seen between the wheels)
            dark.Box(V(0f, 0.48f, -0.1f), V(1.6f, 0.22f, 4.60f));
            blackSteel.Tube(0.04f, 7, V(-0.5f, 0.45f, 1.2f), V(-0.5f, 0.40f, -0.5f), V(-0.45f, 0.38f, -2.6f), V(-0.2f, 0.42f, -2.85f));  // exhaust
            foreach (float az in axles) blackSteel.Tube(0.05f, 7, V(-1.0f, 0.45f, az), V(1.0f, 0.45f, az));
            blackSteel.RoundBox(V(0f, 0.47f, 1.65f), V(0.35f, 0.28f, 0.30f), 0.08f);
            blackSteel.RoundBox(V(0f, 0.47f, -1.65f), V(0.35f, 0.28f, 0.30f), 0.08f);

            // ============================================================ mud (flank splash is a noise decal, see AddBusSkin)
            mud.RoundBox(V(0f, 0.38f, zTail - 0.003f), V(1.8f, 0.16f, 0.012f), 0.005f);
            // Dust/dirt gradient: bands thinning upwards from the sills (heaviest and longest low, broken up higher).
            foreach (float sx in new[] { -1f, 1f })
                for (int b = 0; b < 3; b++)
                    for (int i = 0; i < 9 - 3 * b; i++)
                    {
                        float h1 = ArtShapes.Hash01(i, (int)sx + b, 701), h2 = ArtShapes.Hash01(i, (int)sx + b, 702);
                        mud.Blob(V(sx * (half + 0.0045f + b * 0.0004f), 0.52f + b * 0.17f + h2 * 0.05f, Mathf.Lerp(-2.6f, 2.4f, (i + h1) / (9f - 3 * b))), V(0.004f, 0.025f + 0.025f * h2, 0.10f + 0.10f * h1), Quaternion.identity, 6, 3, 0.35f, 130 + b * 10 + i);
                    }
            for (int i = 0; i < 10; i++)
            {
                float h1 = ArtShapes.Hash01(i, 3, 611), h2 = ArtShapes.Hash01(i, 3, 612);
                mud.Blob(V(Mathf.Lerp(-0.95f, 0.95f, h1), 0.78f + h2 * 0.24f, zNose - 0.012f), V(0.05f + 0.07f * h2, 0.04f + 0.05f * h1, 0.006f), Quaternion.identity, 6, 3, 0.3f, 90 + i);
                mud.Blob(V(Mathf.Lerp(-0.9f, 0.9f, h2), 1.15f + h1 * 0.35f, zTail - 0.012f), V(0.04f + 0.08f * h1, 0.03f + 0.06f * h2, 0.006f), Quaternion.identity, 6, 3, 0.3f, 110 + i);
            }

            // ============================================================ interior
            floorMat.Box(V(0f, floorY - 0.02f, -0.55f), V(2.10f, 0.05f, 4.45f));
            rubberMat.RoundBox(V(-0.45f, floorY + 0.008f, 1.28f), V(0.62f, 0.014f, 0.66f), 0.006f);            // driver's rubber mat
            rubberMat.RoundBox(V(0.45f, floorY + 0.008f, 1.28f), V(0.62f, 0.014f, 0.66f), 0.006f);             // passenger mat
            rubberMat.RoundBox(V(0f, floorY + 0.008f, -0.55f), V(0.70f, 0.012f, 3.60f), 0.006f);               // aisle runner
            plasticDark.Box(V(0f, 0.97f, 1.90f), V(2.0f, 0.50f, 0.06f));                      // firewall
            foreach (float sx in new[] { -1f, 1f })
            {
                trim.Box(V(sx * 0.972f, 1.205f, sx < 0f ? -0.45f : -1.65f), V(0.012f, 0.97f, sx < 0f ? 4.4f : 1.9f));
                if (sx > 0f) trim.Box(V(sx * 0.972f, 1.205f, 1.22f), V(0.012f, 0.97f, 1.2f));
                trim.Box(V(sx * 0.972f, 1.205f, 1.82f), V(0.012f, 0.97f, 0.20f));
                trim.RoundBox(V(sx * 0.962f, 1.50f, sx < 0f ? -0.45f : -1.65f), V(0.03f, 0.035f, sx < 0f ? 4.3f : 1.8f), 0.012f); // armrest / door-card cap (same vinyl as the card, not a black bar)
                // wheel-arch covers inside (they also seat the benches)
                foreach (float az in axles)
                {
                    plasticDark.RoundBox(V(sx * 0.89f, 0.80f, az - Mathf.Sign(az) * 0.15f * 0f), V(0.18f, 0.16f, az > 0f ? 0.52f : 1.10f), 0.03f);
                    // Inboard arch dome: a ringed tunnel round the wheel so the tyre is seen turning inside its well from the cabin, trimmed in vinyl with a rubber lip.
                    trim.Arc(V(sx * 0.80f, 0.52f, az), 0.66f, 0.34f, -100f, 100f, 22, 0.03f);
                    rubber.Arc(V(sx * 0.80f, 0.52f, az), 0.70f, 0.05f, -100f, 100f, 22, 0.02f);
                }
            }
            // Dashboard.
            dashVinyl.RoundBox(V(0f, 1.090f, 1.76f), V(1.96f, 0.16f, 0.36f), 0.06f);
            plasticDark.Box(V(0f, 0.890f, 1.82f), V(1.96f, 0.30f, 0.08f));
            dashVinyl.RoundBox(V(-0.45f, 1.200f, 1.69f), V(0.74f, 0.10f, 0.20f), 0.045f);          // low binnacle brow (was a tall padded block)
            trim.RoundBox(V(0.45f, 1.145f, 1.585f), V(0.74f, 0.13f, 0.02f), 0.01f);              // glovebox lid, passenger side
            plasticDark.Box(V(0.45f, 1.095f, 1.572f), V(0.74f, 0.012f, 0.02f));                   // lid shut line
            chrome.RoundBox(V(0.45f, 1.100f, 1.565f), V(0.07f, 0.018f, 0.015f), 0.006f);            // glovebox latch
            foreach (float vx in new[] { 0.10f, 0.90f }) { plasticDark.RoundBox(V(vx, 1.190f, 1.60f), V(0.12f, 0.045f, 0.04f), 0.01f); chrome.Box(V(vx, 1.190f, 1.578f), V(0.10f, 0.004f, 0.004f)); } // vents
            // Three round dials on the binnacle face (speedometer, tachometer, fuel/temp), facing the driver; needles and tick rings are baked in the dial texture.
            foreach ((ProcMesh m, float x, float r) in new[] { (dialSpeed, -0.63f, 0.072f), (dialFuel, -0.45f, 0.052f), (dialRev, -0.27f, 0.072f) })
            {
                float zf = 1.578f;
                m.Quad(V(x - r, 1.24f - r, zf), V(x - r, 1.24f + r, zf), V(x + r, 1.24f + r, zf), V(x + r, 1.24f - r, zf), -Vector3.forward,
                    new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0f));
            }
            gauge.Box(V(-0.45f, 1.175f, 1.576f), V(0.05f, 0.008f, 0.004f));   // warning-lamp strip under the dials
            plasticDark.Box(V(0.12f, 1.100f, 1.575f), V(0.20f, 0.07f, 0.03f)); // radio
            for (int i = 0; i < 3; i++) chrome.Lathe(V(0.07f + i * 0.06f, 1.100f, 1.558f), Quaternion.Euler(-90f, 0f, 0f), 8, new Vector2(0f, 0f), new Vector2(0.012f, 0f), new Vector2(0.012f, 0.012f), new Vector2(0f, 0.012f));
            for (int i = 0; i < 4; i++) plasticDark.Box(V(0.62f + i * 0.045f, 1.175f, 1.585f), V(0.03f, 0.012f, 0.02f)); // vent slats
            chrome.RoundBox(V(0.45f, 1.110f, 1.57f), V(0.50f, 0.10f, 0.03f), 0.01f);
            // Rear-view mirror on a stalk from the header, and two sun visors (padded vinyl, flipped up against the roof lining).
            chrome.Tube(0.008f, 5, V(-0.10f, 2.575f, 1.575f), V(-0.10f, 2.50f, 1.585f), V(-0.10f, 2.46f, 1.60f));
            plasticDark.RoundBox(V(-0.10f, 2.43f, 1.60f), V(0.30f, 0.10f, 0.035f), 0.015f);
            mirrorFace.Quad(V(-0.10f - 0.13f, 2.43f - 0.038f, 1.5815f), V(-0.10f - 0.13f, 2.43f + 0.038f, 1.5815f), V(-0.10f + 0.13f, 2.43f + 0.038f, 1.5815f), V(-0.10f + 0.13f, 2.43f - 0.038f, 1.5815f), -Vector3.forward,
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f));
            foreach (float vx in new[] { -0.45f, 0.45f })
            {
                trim.RoundBox(V(vx, 2.545f, 1.56f), V(0.40f, 0.025f, 0.20f), 0.01f);
                chrome.Tube(0.006f, 4, V(vx - 0.18f, 2.57f, 1.585f), V(vx - 0.18f, 2.55f, 1.585f));
            }
            plasticDark.RoundBox(V(0f, 0.95f, 1.40f), V(0.30f, 0.45f, 0.80f), 0.05f);         // engine hump / console
            chrome.Tube(0.012f, 5, V(0f, 1.10f, 1.60f), V(0f, 1.32f, 1.52f));
            rubber.Lathe(V(0f, 1.32f, 1.52f), Quaternion.identity, 8, new Vector2(0f, 0f), new Vector2(0.032f, 0.01f), new Vector2(0.032f, 0.08f), new Vector2(0f, 0.09f));
            // Steering wheel: its own child ("SteeringWheel", pivot at the hub, axis = local up) so CarBodyArt can turn it with the steering and put the driver's hands on it.
            // Authored around the origin with the rim in the XZ plane; CarBodyArt positions it at BusWheelHub and tilts it by BusWheelTilt.
            var wheelBank = bank.Detached("SteeringWheel");
            var wRim = wheelBank.Of(ArtMaterials.Textured(ArtTextures.Leather(), new Color(0.16f, 0.14f, 0.13f), 0.4f, 0f), false);
            var wRubber = wheelBank.Of(new Color(0.06f, 0.06f, 0.065f), 0.25f, 0f, false);
            var wChrome = wheelBank.Of(new Color(0.10f, 0.085f, 0.075f), 0.18f, 0f, false);   // matte worn horn pad (was a glossy blue chrome blob)
            var rimPts = new Vector3[25];
            for (int i = 0; i <= 24; i++) { float a = i * Mathf.PI * 2f / 24f; rimPts[i] = V(Mathf.Cos(a) * 0.165f, 0f, Mathf.Sin(a) * 0.165f); }
            wRim.Tube(0.016f, 8, rimPts);
            for (int i = 0; i < 3; i++)
            {
                float a = (90f + i * 120f) * Mathf.Deg2Rad;
                wRubber.Tube(0.011f, 5, V(0f, -0.012f, 0f), V(Mathf.Cos(a) * 0.08f, -0.016f, Mathf.Sin(a) * 0.08f), V(Mathf.Cos(a) * 0.16f, 0f, Mathf.Sin(a) * 0.16f));
            }
            wChrome.Lathe(V(0f, 0f, 0f), Quaternion.identity, 14, new Vector2(0f, -0.03f), new Vector2(0.05f, -0.03f), new Vector2(0.05f, 0.012f), new Vector2(0.03f, 0.022f), new Vector2(0f, 0.022f));
            wRubber.Lathe(V(0f, -0.03f, 0f), Quaternion.identity, 10, new Vector2(0f, 0f), new Vector2(0.026f, 0f), new Vector2(0.02f, -0.12f), new Vector2(0f, -0.12f)); // column shroud (hangs down the wheel's axis)
            wheelBank.Flush();
            dark.Tube(0.019f, 5, V(-0.45f, 1.33f, 1.40f), V(-0.45f, 1.00f, 1.74f)); // steering column from the wheel's shroud down into the dash
            // Pedals on the footwell (accelerator right of the column, brake beside it): angled plates the driver's boots rest on.
            plasticDark.RoundBox(V(-0.36f, 0.86f, 1.50f), V(0.10f, 0.02f, 0.20f), 0.01f, Quaternion.Euler(-35f, 0f, 0f));
            plasticDark.RoundBox(V(-0.52f, 0.84f, 1.52f), V(0.09f, 0.02f, 0.14f), 0.01f, Quaternion.Euler(-30f, 0f, 0f));
            rubber.RoundBox(V(-0.36f, 0.875f, 1.50f), V(0.08f, 0.01f, 0.16f), 0.005f, Quaternion.Euler(-35f, 0f, 0f));
            // Placeholder driver in its own child so it can be hidden when a real player character takes the seat (CarBodyArt).
            var driverBank = bank.Detached("PlaceholderDriver");
            var dkd = driverBank.Of(new Color(0.035f, 0.035f, 0.04f), 0.3f, 0f, false);
            // The driver, seated and gripping the wheel: hips on the cushion, torso against the backrest, head and a bush hat (visible through the windscreen), arms to the rim.
            var skin = driverBank.Of(ArtMaterials.Matte(new Color(0.66f, 0.45f, 0.32f), 0.04f), false);   // SUMMITFX: matte (smooth 0.2 + env reflection read as a chrome ball)
            var hair = driverBank.Of(ArtMaterials.Matte(new Color(0.09f, 0.065f, 0.05f), 0.02f), false);
            var eyeMat = driverBank.Of(ArtMaterials.Matte(new Color(0.04f, 0.035f, 0.03f)), false);
            var scarf = driverBank.Of(ArtMaterials.Matte(new Color(0.60f, 0.16f, 0.10f), 0.02f), false);
            var shirt = driverBank.Of(ArtMaterials.Textured(ArtTextures.Canvas(), new Color(0.74f, 0.48f, 0.18f), 0.1f, 0f), false);
            var trousers = driverBank.Of(ArtMaterials.Textured(ArtTextures.Canvas(), new Color(0.24f, 0.28f, 0.34f), 0.1f, 0f), false);
            var hat = driverBank.Of(ArtMaterials.Textured(ArtTextures.Canvas(), new Color(0.58f, 0.52f, 0.34f), 0.1f, 0f), false);
            const float dx = -0.45f;
            trousers.RoundBox(V(dx, 1.12f, 1.10f), V(0.34f, 0.15f, 0.46f), 0.05f);                                // thighs along the cushion
            foreach (float lx in new[] { -0.10f, 0.10f })
            {
                trousers.Tube(0.075f, 7, V(dx + lx, 1.12f, 1.28f), V(dx + lx, 1.00f, 1.52f), V(dx + lx, 0.80f, 1.55f));  // shins down to the pedals
                dkd.RoundBox(V(dx + lx, 0.76f, 1.62f), V(0.11f, 0.08f, 0.24f), 0.03f);                           // boots
            }
            shirt.RoundBox(V(dx, 1.58f, 0.97f), V(0.46f, 0.70f, 0.24f), 0.09f, Quaternion.Euler(-8f, 0f, 0f));    // torso
            skin.Blob(V(dx, 2.02f, 0.99f), V(0.125f, 0.145f, 0.13f), Quaternion.identity, 12, 8, 0.02f, 9);     // head
            hat.Lathe(V(dx, 2.12f, 0.99f), Quaternion.identity, 14, new Vector2(0f, 0f), new Vector2(0.22f, 0f), new Vector2(0.22f, 0.015f), new Vector2(0.12f, 0.03f), new Vector2(0.115f, 0.10f), new Vector2(0f, 0.11f));
            // face (+z), hair at the back and sides under the brim, ears, neck scarf: readable from the rear seat, the windscreen and the chase camera
            hair.Blob(V(dx, 2.04f, 0.94f), V(0.135f, 0.13f, 0.12f), Quaternion.identity, 12, 8, 0.015f, 21);
            skin.Blob(V(dx - 0.125f, 2.0f, 0.99f), V(0.025f, 0.04f, 0.03f), Quaternion.identity, 6, 4, 0f, 22); skin.Blob(V(dx + 0.125f, 2.0f, 0.99f), V(0.025f, 0.04f, 0.03f), Quaternion.identity, 6, 4, 0f, 23);
            skin.Blob(V(dx, 1.99f, 1.12f), V(0.022f, 0.032f, 0.03f), Quaternion.identity, 6, 4, 0f, 24);                               // nose
            eyeMat.Box(V(dx - 0.05f, 2.04f, 1.115f), V(0.026f, 0.014f, 0.01f)); eyeMat.Box(V(dx + 0.05f, 2.04f, 1.115f), V(0.026f, 0.014f, 0.01f));   // eyes
            hair.Box(V(dx - 0.05f, 2.075f, 1.118f), V(0.045f, 0.01f, 0.01f)); hair.Box(V(dx + 0.05f, 2.075f, 1.118f), V(0.045f, 0.01f, 0.01f));      // brows
            skin.Tube(0.05f, 7, V(dx, 1.90f, 0.99f), V(dx, 1.96f, 0.99f));                                                              // neck
            scarf.Tube(0.075f, 8, V(dx, 1.88f, 0.99f), V(dx, 1.90f, 1.0f));
            foreach (float ax in new[] { -0.20f, 0.20f })
                shirt.Tube(0.05f, 6, V(dx + ax * 1.1f, 1.70f, 1.00f), V(dx + ax * 1.25f, 1.55f, 1.25f), V(dx + ax * 1.0f, 1.50f, 1.46f)); // arms to the rim
            skin.Blob(V(dx - 0.20f, 1.50f, 1.47f), V(0.04f, 0.04f, 0.04f), Quaternion.identity, 8, 5, 0f, 10);
            skin.Blob(V(dx + 0.20f, 1.50f, 1.47f), V(0.04f, 0.04f, 0.04f), Quaternion.identity, 8, 5, 0f, 11);
            driverBank.Flush();
            // Seats, side benches and the boarding steps are the Blender-built Resources/BusInterior.obj (Tools/blender/make_bus_interior.py), added by BusInteriorModel from CarBodyArt.
            // The second-row right seat that used to stand in the doorway is gone for good.
            // Cargo net and a stowed pack at the very back; grab handles.
            canvasOlive.Blob(V(0.25f, 0.95f, -2.45f), V(0.36f, 0.23f, 0.22f), Quaternion.Euler(0f, 20f, 0f), 10, 7, 0.06f, 7);
            foreach (float hz in new[] { 0.9f, -0.2f, -1.3f, -2.2f }) rubber.Tube(0.012f, 5, V(0f, 2.54f, hz), V(0f, 2.54f, hz - 0.22f));
        }

        /// <summary>A rounded-rectangle loop in the XY plane at depth z (half sizes hx, hy, corner radius r, n segments per corner), closed (first point repeated). For frames and rope.</summary>
        internal static Vector3[] RoundRectPath(float cx, float cy, float z, float hx, float hy, float r, int n)
        {
            r = Mathf.Min(r, Mathf.Min(hx, hy));
            var pts = new System.Collections.Generic.List<Vector3>();
            Vector2[] corner = { new Vector2(hx - r, hy - r), new Vector2(-hx + r, hy - r), new Vector2(-hx + r, -hy + r), new Vector2(hx - r, -hy + r) };
            for (int c = 0; c < 4; c++)
                for (int i = 0; i <= n; i++)
                {
                    float a = (c * 90f + i * 90f / n) * Mathf.Deg2Rad;
                    pts.Add(new Vector3(cx + corner[c].x + Mathf.Cos(a) * r, cy + corner[c].y + Mathf.Sin(a) * r, z));
                }
            pts.Add(pts[0]);
            return pts.ToArray();
        }

        /// <summary>
        /// Chunky all-terrain tyre (rounded shoulders, two staggered rows of tread blocks), white steel rim with slots and bolts, chrome cap.
        /// <paramref name="foot"/> is the centre of the inner face; the axis is <paramref name="wrot"/> * up.
        /// </summary>
        private static void BusWheelParts(ProcMesh tyre, ProcMesh rimMat, ProcMesh dark, ProcMesh chrome, Vector3 foot, Quaternion wrot, float r, float w, ProcMesh letters = null)
        {
            float rr = r * 0.60f;
            // Round carcass: bulging sidewalls (axial offset beyond the faces), a rolled shoulder and a slightly crowned tread.
            tyre.Lathe(foot, wrot, 40, new Vector2(rr * 0.92f, 0.05f), new Vector2(rr * 1.06f, -0.008f), new Vector2(r * 0.74f, -0.020f), new Vector2(r - 0.13f, -0.013f), new Vector2(r - 0.07f, 0.002f), new Vector2(r - 0.030f, 0.022f),
                new Vector2(r - 0.011f, 0.058f), new Vector2(r - 0.004f, 0.11f), new Vector2(r + 0.002f, w * 0.5f),
                new Vector2(r - 0.004f, w - 0.11f), new Vector2(r - 0.011f, w - 0.058f), new Vector2(r - 0.030f, w - 0.022f), new Vector2(r - 0.07f, w - 0.002f), new Vector2(r - 0.13f, w + 0.013f), new Vector2(r * 0.74f, w + 0.020f), new Vector2(rr * 1.06f, w + 0.008f), new Vector2(rr * 0.94f, w - 0.05f));
            // Sidewall detail: a raised bead ring, and moulded "lettering" (irregular raised blocks in a lighter compound) on the outer face.
            tyre.Lathe(foot, wrot, 40, new Vector2(r * 0.86f, w + 0.012f), new Vector2(r * 0.86f, w + 0.026f), new Vector2(r * 0.855f, w + 0.026f), new Vector2(r * 0.855f, w + 0.012f));
            ProcMesh txt = letters ?? tyre;
            for (int i = 0; i < 30; i++)
            {
                float h1 = ArtShapes.Hash01(i, 9, 901), h2 = ArtShapes.Hash01(i, 9, 902);
                float ang = 20f + i * 10.4f + h1 * 3f;
                if (ang > 340f) continue;
                float a = ang * Mathf.Deg2Rad, rad = r * 0.795f;
                Vector3 local = new Vector3(Mathf.Cos(a) * rad, w + 0.019f, Mathf.Sin(a) * rad);
                txt.Box(foot + wrot * local, new Vector3(0.036f + 0.02f * h2, 0.010f, 0.012f + 0.04f * h1), wrot * Quaternion.Euler(0f, -ang, 0f));
                txt.Box(foot + wrot * new Vector3(Mathf.Cos(a) * rad * 0.93f, w + 0.019f, Mathf.Sin(a) * rad * 0.93f), new Vector3(0.012f, 0.010f, 0.02f + 0.03f * h2), wrot * Quaternion.Euler(0f, -ang, 0f));
            }
            const int blocks = 32;
            for (int col = 0; col < 2; col++)
                for (int i = 0; i < blocks; i++)
                {
                    float ang = (i + col * 0.5f) * 360f / blocks;
                    float a = ang * Mathf.Deg2Rad;
                    Vector3 local = new Vector3(Mathf.Cos(a) * (r - 0.004f), w * (col == 0 ? 0.28f : 0.72f), Mathf.Sin(a) * (r - 0.004f));
                    tyre.Box(foot + wrot * local, new Vector3(0.05f, w * 0.40f, 0.075f), wrot * Quaternion.Euler(0f, -ang, 0f));
                }
            // Shoulder lugs on the sidewall.
            for (int i = 0; i < blocks; i++)
            {
                float a = (i + 0.25f) * 360f / blocks * Mathf.Deg2Rad;
                Vector3 local = new Vector3(Mathf.Cos(a) * (r - 0.06f), w - 0.004f, Mathf.Sin(a) * (r - 0.06f));
                tyre.Box(foot + wrot * local, new Vector3(0.03f, 0.014f, 0.07f), wrot * Quaternion.Euler(0f, -a * Mathf.Rad2Deg, 0f));
            }
            // Rim: dished disc with a lip, eight slots, bolt ring, chrome cap with centre dimple.
            rimMat.Lathe(foot, wrot, 24, new Vector2(0f, w + 0.0100f), new Vector2(rr, w + 0.0100f), new Vector2(rr, w + 0.0380f), new Vector2(rr * 0.85f, w + 0.0380f), new Vector2(rr * 0.85f, w + -0.0050f), new Vector2(0.10f, w + -0.0050f), new Vector2(0.10f, w + 0.0300f), new Vector2(0f, w + 0.0300f));
            for (int i = 0; i < 8; i++)
            {
                float a = (i + 0.5f) * 45f * Mathf.Deg2Rad;
                Vector3 local = new Vector3(Mathf.Cos(a) * rr * 0.62f, w + 0.0395f, Mathf.Sin(a) * rr * 0.62f);
                dark.Lathe(foot + wrot * local, wrot, 10, new Vector2(0f, 0f), new Vector2(0.055f, 0f), new Vector2(0.055f, 0.003f), new Vector2(0f, 0.003f));
            }
            dark.Lathe(foot, wrot, 14, new Vector2(rr * 0.86f, w + 0.0395f), new Vector2(rr * 0.86f, w + 0.0405f), new Vector2(rr * 0.80f, w + 0.0405f), new Vector2(rr * 0.80f, w + 0.0395f));
            chrome.Lathe(foot, wrot, 12, new Vector2(0f, w + 0.0200f), new Vector2(0.095f, w + 0.0200f), new Vector2(0.085f, w + 0.06f), new Vector2(0.05f, w + 0.08f), new Vector2(0f, w + 0.08f));
            for (int i = 0; i < 8; i++)
            {
                float a = i * 45f * Mathf.Deg2Rad;
                Vector3 local = new Vector3(Mathf.Cos(a) * 0.125f, w + 0.0360f, Mathf.Sin(a) * 0.125f);
                chrome.Lathe(foot + wrot * local, wrot, 6, new Vector2(0f, 0f), new Vector2(0.018f, 0f), new Vector2(0.018f, 0.018f), new Vector2(0f, 0.018f));
            }
        }

        /// <summary>One minibus wheel centred on the origin, axle along X, outer face towards +X (the vehicle's own spinning visual; radius 0.45 m = the physics radius).</summary>
        public static void BuildBusWheel(ProcMesh.Bank bank)
        {
            var tyre = bank.Of(ArtMaterials.Paint(new Color(0.10f, 0.085f, 0.07f), 0.28f, 0f, true), true); // dusty rubber with grain normal
            var mud = bank.Of(ArtMaterials.Textured(ArtTextures.Mud(), new Color(0.30f, 0.24f, 0.19f), 0.3f, 0f), true);
            var rim = bank.Of(ArtMaterials.Textured(ArtTextures.Paint(), new Color(0.88f, 0.86f, 0.78f), 0.35f, 0.4f), false);
            var dark = bank.Of(new Color(0.035f, 0.035f, 0.04f), 0.3f, 0f, false);
            var chrome = bank.Of(new Color(0.80f, 0.82f, 0.85f), 0.85f, 0.95f, false);
            var letters = bank.Of(new Color(0.22f, 0.20f, 0.18f), 0.12f, 0f, false);
            BusWheelParts(tyre, rim, dark, chrome, new Vector3(-BusTyreW * 0.5f, 0f, 0f), Quaternion.Euler(0f, 0f, -90f), BusTyreR, BusTyreW, letters);
            // Caked mud: clods on the tyre's outer wall and a ring of splatter round the rim, both faces.
            for (int i = 0; i < 14; i++)
            {
                float h1 = ArtShapes.Hash01(i, 5, 801), h2 = ArtShapes.Hash01(i, 5, 802);
                float a = (i + h1) / 14f * Mathf.PI * 2f, r = BusTyreR * (0.62f + 0.34f * h2);
                mud.Blob(V(BusTyreW * 0.5f + 0.004f, Mathf.Cos(a) * r, Mathf.Sin(a) * r), V(0.008f, 0.03f + 0.05f * h2, 0.03f + 0.06f * h1), Quaternion.identity, 6, 3, 0.3f, 130 + i);
                mud.Blob(V(-BusTyreW * 0.5f - 0.004f, Mathf.Cos(a + 1f) * r, Mathf.Sin(a + 1f) * r), V(0.008f, 0.03f + 0.04f * h1, 0.03f + 0.05f * h2), Quaternion.identity, 6, 3, 0.3f, 150 + i);
            }
        }
    }
}
