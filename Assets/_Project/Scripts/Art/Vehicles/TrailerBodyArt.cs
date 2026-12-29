using UnityEngine;
using UnityEngine.Rendering;

namespace FragileCargo.Game.Art
{
    /// <summary>
    /// Dresses the greybox trailer as a sturdy expedition flatbed: weathered plank deck with side rails on steel stakes, a steel chassis, orange mudguards matching
    /// the wagon, tail lights, tie-down rings, a tarp roll, an A-frame drawbar with coupling, and the wagon's tyres on each wheel visual. Built once at runtime
    /// into the Graphics child (ground-up frame from <c>_groundY</c>); visual only. Put it on the trailer's <c>Graphics</c> child.
    /// </summary>
    public sealed class TrailerBodyArt : MonoBehaviour
    {
        [SerializeField] private Color _paint = new Color(0.21f, 0.47f, 0.43f);
        [Tooltip("Height of the ground under the rig at rest, relative to this object.")]
        [SerializeField] private float _groundY = -0.8f;
        [SerializeField] private float _physicsWheelRadius = 0.35f;
        [SerializeField] private float _trackHalfWidth = 0.8f;
        [SerializeField] private float _axleOffset = 1.0f;

        private void OnDestroy() => ArtShapes.DestroyGeneratedMeshes(transform);

        private void Awake()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            Build();
        }

        /// <summary>Builds the art now (Awake does not run for objects created in Edit mode, e.g. the look harness).</summary>
        public void Build()
        {
            if (transform.Find("TrailerArt") != null) return;
            var root = new GameObject("TrailerArt").transform;
            root.SetParent(transform, false);
            root.localPosition = new Vector3(0f, _groundY, 0f);
            float K = FragileCargo.VehiclePhysics.Greybox.GreyboxVehicleBuilder.TrailerScale;
            root.localScale = Vector3.one * K; // authored as the 2.2 x 3.6 m flatbed; the physics rig (layout, wheels, hitch, crate) is scaled by K to sit right behind the big minibus
            GetComponent<OwnCargoModels>()?.Register();
            if (OwnCargoModels.TryTrailer(root, _paint))   // Blender model (Tools/blender/props_trailer_cargo.py, Art/Own/Vehicles/Trailer); the code below is the fallback
            {
                CarBodyArt.DressChildren(transform, root, CarModels.Model.Wagon, _physicsWheelRadius * 1.4f);
                return;
            }
            var bank = new ProcMesh.Bank(root, "TrailerArt");

            Texture2D paintTex = ArtTextures.Paint();
            var paint = bank.Of(ArtMaterials.Enamel(new Color(_paint.r * 0.78f, _paint.g * 0.80f, _paint.b * 0.80f), 0.66f, 0.06f), true);   // the bus's own enamel, so the rig matches
            var planks = bank.Of(ArtMaterials.Textured(ArtTextures.Planks(false), new Color(2.0f, 1.75f, 1.5f), 0.18f, 0f), true);
            var boards = bank.Of(ArtMaterials.Textured(ArtTextures.Planks(true), new Color(1.9f, 1.6f, 1.3f), 0.18f, 0f), true);
            var steel = bank.Of(ArtMaterials.Textured(ArtTextures.Steel(), Color.white, 0.42f, 0.7f), true);
            var dark = bank.Of(new Color(0.035f, 0.035f, 0.04f), 0.3f, 0f, false);
            var rubber = bank.Of(new Color(0.07f, 0.07f, 0.075f), 0.25f, 0f, true);
            var chrome = bank.Of(new Color(0.86f, 0.88f, 0.92f), 0.95f, 1f, false);
            var canvas = bank.Of(ArtMaterials.Textured(ArtTextures.Canvas(), Color.white, 0.1f, 0f), true);
            var mud = bank.Of(ArtMaterials.Textured(ArtTextures.Mud(), new Color(0.30f, 0.24f, 0.19f), 0.3f, 0f), true);
            var tail = bank.Of(ArtMaterials.Glow("Car tail lamp", new Color(0.9f, 0.05f, 0.04f), 1.2f), false);
            var amber = bank.Of(ArtMaterials.Glow("Car indicator", new Color(1f, 0.55f, 0.05f), 1.0f), false);
            var rust = bank.Of(new Color(0.40f, 0.19f, 0.08f), 0.08f, 0.1f, false);
            var jerry = bank.Of(new Color(0.34f, 0.40f, 0.20f), 0.35f, 0.1f, true);

            const float SideH = 0.55f; // side and tail boards match the invisible rails (0.55 m)
            const float deckTop = 0.9f, hx = 1.3f, hz = 1.8f; // 2.2 x 3.6 m deck, 0.9 m above the ground (matches GreyboxVehicleBuilder.TrailerLayout and the LoadDeck on NetworkedTrailer)
            const float tailZ = 2.7f; // visual deck runs 0.9 m past the physical rear edge so the rig reads as a real flatbed (physics deck is 3.6 m; visual only)
            float L = hz + tailZ, zc = (hz - tailZ) * 0.5f;
            float r = _physicsWheelRadius / K, track = _trackHalfWidth / K, axle = _axleOffset / K; // physics values are real metres; the art below is authored unscaled

            // --- Deck, chassis ---
            // Plank bed: a dark underlay and 13 individual boards with hairline gaps and a hair of height variation.
            dark.Box(new Vector3(0f, deckTop - 0.06f, zc), new Vector3(hx * 2f - 0.02f, 0.03f, L - 0.02f));
            const int nPlank = 13;
            float pw = hx * 2f / nPlank;
            for (int i = 0; i < nPlank; i++)
            {
                float h = ArtShapes.Hash01(i, 4, 311);
                float len = L - (i % 3 == 1 ? 0.012f : 0f) - h * 0.01f;
                planks.RoundBox(new Vector3(-hx + pw * (i + 0.5f), deckTop - 0.035f + (h - 0.5f) * 0.004f, zc), new Vector3(pw - 0.012f, 0.07f, len), 0.008f);
            }
            foreach (float sx in new[] { -1f, 1f })   // rust along the channel's bottom lip and each mudguard's front edge
            {
                rust.RoundBox(new Vector3(sx * (hx - 0.02f), deckTop - 0.128f, zc), new Vector3(0.052f, 0.014f, L * 0.55f), 0.005f);
                foreach (float az in new[] { axle, -axle }) rust.RoundBox(new Vector3(sx * track, r + 0.40f + 0.008f, az + 0.19f), new Vector3(0.30f, 0.012f, 0.02f), 0.004f);
            }
            foreach (float sx in new[] { -1f, 1f })
            {
                steel.RoundBox(new Vector3(sx * 0.65f, deckTop - 0.115f, zc), new Vector3(0.09f, 0.10f, L - 0.06f), 0.015f);    // main beams
                steel.RoundBox(new Vector3(sx * (hx - 0.02f), deckTop - 0.09f, zc), new Vector3(0.05f, 0.07f, L), 0.012f);       // edge channel
            }
            for (int i = 0; i < 7; i++) steel.RoundBox(new Vector3(0f, deckTop - 0.115f, -tailZ + 0.1f + i * (L - 0.2f) / 6f), new Vector3(hx * 2f - 0.1f, 0.06f, 0.07f), 0.01f);   // cross members
            foreach (float az in new[] { axle, -axle })
            {
                steel.Tube(0.04f, 6, new Vector3(-track, r, az), new Vector3(track, r, az));
                foreach (float sx in new[] { -1f, 1f }) steel.RoundBox(new Vector3(sx * (track - 0.2f), r + 0.1f, az), new Vector3(0.07f, 0.14f, 0.16f), 0.02f);
            }

            // --- Mudguards over the four wheels ---
            foreach (float sx in new[] { -1f, 1f })
                foreach (float az in new[] { axle, -axle })
                {
                    paint.Arc(new Vector3(sx * track, r, az), r + 0.05f, 0.28f, -100f, 100f, 12, 0.035f);
                    paint.RoundBox(new Vector3(sx * track, r + 0.40f + 0.02f, az), new Vector3(0.30f, 0.035f, 0.34f), 0.01f);
                }

            // --- Rails, headboard, tail board ---
            for (int i = 0; i < 7; i++)
            {
                float z = -tailZ + 0.05f + i * (L - 0.1f) / 6f;
                foreach (float sx in new[] { -1f, 1f })
                {
                    paint.RoundBox(new Vector3(sx * (hx + 0.015f), deckTop + SideH * 0.5f, z), new Vector3(0.05f, SideH, 0.06f), 0.012f);
                    for (int b = 0; b < 2; b++) steel.Box(new Vector3(sx * (hx + 0.045f), deckTop + 0.09f + 0.22f * b, z), new Vector3(0.012f, 0.018f, 0.018f));   // stake bolts
                }
            }
            foreach (float sx in new[] { -1f, 1f })
            {
                for (int bd = 0; bd < 4; bd++) boards.RoundBox(new Vector3(sx * (hx + 0.05f), deckTop + 0.065f + bd * 0.13f, zc), new Vector3(0.03f, 0.12f, L - 0.1f), 0.008f);   // four side boards up to SideH
                steel.RoundBox(new Vector3(sx * (hx + 0.03f), deckTop + SideH - 0.015f, zc), new Vector3(0.07f, 0.03f, L - 0.04f), 0.008f);   // top cap rail
                // Tie-down rings along the deck edge.
                foreach (float rz in new[] { -2.4f, -1.2f, 0f, 1.2f })
                {
                    var ring = new Vector3[11];
                    for (int k = 0; k <= 10; k++)
                    {
                        float a = k * Mathf.PI * 2f / 10f;
                        ring[k] = new Vector3(sx * (hx + 0.105f), deckTop - 0.065f + Mathf.Cos(a) * 0.035f, rz + Mathf.Sin(a) * 0.035f);
                    }
                    chrome.Tube(0.008f, 4, ring);
                    steel.Box(new Vector3(sx * (hx + 0.07f), deckTop - 0.03f, rz), new Vector3(0.07f, 0.03f, 0.04f));
                }
            }
            // Headboard (front) with slats, tail board.
            for (int i = 0; i < 4; i++) boards.RoundBox(new Vector3(0f, deckTop + 0.08f + i * 0.125f, hz - 0.04f), new Vector3(hx * 2f + 0.06f, 0.11f, 0.04f), 0.008f);
            foreach (float sx in new[] { -1f, 1f }) paint.RoundBox(new Vector3(sx * (hx - 0.02f), deckTop + 0.30f, hz - 0.06f), new Vector3(0.06f, 0.62f, 0.07f), 0.012f);
            steel.RoundBox(new Vector3(0f, deckTop + 0.60f, hz - 0.06f), new Vector3(hx * 2f, 0.04f, 0.05f), 0.01f);
            for (int bd = 0; bd < 4; bd++) boards.RoundBox(new Vector3(0f, deckTop + 0.065f + bd * 0.13f, -tailZ - 0.03f), new Vector3(hx * 2f + 0.06f, 0.12f, 0.03f), 0.008f);
            steel.RoundBox(new Vector3(0f, deckTop + SideH - 0.015f, -tailZ - 0.03f), new Vector3(hx * 2f + 0.08f, 0.03f, 0.05f), 0.008f);   // tail cap rail
            foreach (float sx in new[] { -1f, 1f })
            {
                steel.RoundBox(new Vector3(sx * 0.45f, deckTop + 0.15f, -tailZ - 0.05f), new Vector3(0.05f, 0.04f, 0.05f), 0.01f);   // tail board latches
                // Tail lamps, reflectors and indicators on the rear cross member.
                dark.RoundBox(new Vector3(sx * 0.90f, deckTop - 0.03f, -tailZ - 0.08f), new Vector3(0.20f, 0.15f, 0.05f), 0.02f);
                tail.RoundBox(new Vector3(sx * 0.90f, deckTop - 0.03f, -tailZ - 0.105f), new Vector3(0.16f, 0.11f, 0.03f), 0.02f);
                chrome.Tube(0.007f, 5, CarModels.RoundRectPath(sx * 0.90f, deckTop - 0.03f, -tailZ - 0.125f, 0.095f, 0.07f, 0.03f, 3));   // tail-lamp bezel
                amber.RoundBox(new Vector3(sx * (hx + 0.07f), deckTop - 0.02f, -tailZ + 0.2f), new Vector3(0.03f, 0.05f, 0.10f), 0.01f);
            }
            dark.Box(new Vector3(0f, deckTop - 0.065f, -tailZ - 0.06f), new Vector3(0.36f, 0.12f, 0.01f));

            // --- Tarp roll strapped behind the headboard ---
            canvas.Lathe(new Vector3(-0.75f, deckTop + 0.17f, hz - 0.30f), Quaternion.Euler(0f, 0f, -90f), 14, new Vector2(0f, 0f), new Vector2(0.15f, 0f), new Vector2(0.16f, 0.03f), new Vector2(0.16f, 1.47f), new Vector2(0.15f, 1.50f), new Vector2(0f, 1.50f));
            foreach (float bx in new[] { -0.5f, 0.5f })
            {
                var loop = new Vector3[13];
                for (int k = 0; k <= 12; k++)
                {
                    float a = k * Mathf.PI * 2f / 12f;
                    loop[k] = new Vector3(bx, deckTop + 0.17f + Mathf.Cos(a) * 0.175f, hz - 0.30f + Mathf.Sin(a) * 0.175f);
                }
                rubber.Tube(0.014f, 5, loop);
            }

            // --- A-frame drawbar, coupling, jerrycan, chains, jack ---
            float hitchZ = hz + 0.85f, drawY = deckTop - 0.24f; // coupling sits on the hitch anchor (HitchConfig.AnchorOnTrailer.z)
            foreach (float sx in new[] { -1f, 1f })
                steel.Tube(0.036f, 6, new Vector3(sx * 0.65f, drawY, hz - 0.1f), new Vector3(sx * 0.06f, drawY, hitchZ - 0.15f));
            steel.RoundBox(new Vector3(0f, drawY, hz + 0.2f), new Vector3(1.2f, 0.05f, 0.05f), 0.01f);
            steel.RoundBox(new Vector3(0f, drawY, hitchZ - 0.08f), new Vector3(0.16f, 0.10f, 0.20f), 0.03f);
            chrome.Lathe(new Vector3(0f, drawY + 0.05f, hitchZ - 0.02f), Quaternion.identity, 10, new Vector2(0f, 0f), new Vector2(0.04f, 0f), new Vector2(0.04f, 0.04f), new Vector2(0.02f, 0.05f), new Vector2(0f, 0.05f));
            jerry.RoundBox(new Vector3(0.0f, deckTop - 0.02f, hz + 0.30f), new Vector3(0.34f, 0.36f, 0.14f), 0.035f);
            steel.RoundBox(new Vector3(0f, drawY + 0.046f, hz + 0.30f), new Vector3(0.78f, 0.02f, 0.26f), 0.006f);   // cradle plate bridging both drawbar arms under the can (it read as a loose can sitting on the plaza)
            dark.RoundBox(new Vector3(0f, deckTop - 0.02f, hz + 0.30f), new Vector3(0.355f, 0.38f, 0.035f), 0.01f);   // lashing strap round the can
            foreach (float sx in new[] { -1f, 1f })
            {
                dark.Tube(0.008f, 4, new Vector3(sx * 0.05f, drawY - 0.01f, hz + 0.45f), new Vector3(sx * 0.12f, drawY - 0.10f, hz + 0.58f), new Vector3(sx * 0.03f, drawY - 0.05f, hitchZ - 0.12f));
            }
            steel.Tube(0.025f, 6, new Vector3(0.35f, drawY + 0.02f, hz + 0.28f), new Vector3(0.35f, drawY - 0.40f, hz + 0.28f));   // jack leg
            rubber.Lathe(new Vector3(0.35f - 0.04f, drawY - 0.40f, hz + 0.28f), Quaternion.Euler(0f, 0f, -90f), 10, new Vector2(0f, 0f), new Vector2(0.07f, 0f), new Vector2(0.07f, 0.08f), new Vector2(0f, 0.08f));

            // --- Mud ---
            foreach (float sx in new[] { -1f, 1f })
            {
                mud.RoundBox(new Vector3(sx * (hx + 0.005f), deckTop - 0.13f, zc), new Vector3(0.012f, 0.12f, L - 0.3f), 0.005f);
                for (int i = 0; i < 24; i++)
                {
                    float h1 = ArtShapes.Hash01(i, (int)sx, 201), h2 = ArtShapes.Hash01(i, (int)sx, 202), h3 = ArtShapes.Hash01(i, (int)sx, 203);
                    float zz = Mathf.Lerp(-1.65f, 1.65f, h1), rr = 0.02f + 0.06f * h3 * h3;
                    mud.Blob(new Vector3(sx * (track + 0.145f), r + 0.15f + 0.35f * h2, (h1 > 0.5f ? axle : -axle) + (h3 - 0.5f) * 0.8f), new Vector3(0.012f, rr, rr * (0.7f + h1)), Quaternion.identity, 7, 4, 0.2f, i);
                    mud.Blob(new Vector3(0f, deckTop - 0.065f, -tailZ - 0.04f), new Vector3(0.05f + 0.1f * h3, rr, 0.012f), Quaternion.identity, 7, 4, 0.2f, i + 50);
                }
            }
            bank.Flush();

            CarBodyArt.DressChildren(transform, root, CarModels.Model.Wagon, _physicsWheelRadius * 1.4f); // bigger tyres (visual only; they sink ~0.1 m into the dirt)
        }
    }
}
