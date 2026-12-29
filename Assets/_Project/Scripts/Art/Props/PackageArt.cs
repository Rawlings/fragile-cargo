using UnityEngine;
using UnityEngine.Rendering;

namespace FragileCargo.Game.Art
{
    /// <summary>Code-built cargo: the hand-over <b>package</b> (wooden box, rope, shipping label) and the <b>fragile crate</b> (plywood, battens, canvas straps, red labels). Visual only; textured with baked procedural textures.</summary>
    public static class PackageArt
    {
        /// <summary>The accent colour of each checkpoint's package pile (orange village, cyan sawmill, pink river camp), used on the label stripe.</summary>
        public static readonly Color[] Accents = { new Color(1f, 0.45f, 0.05f), new Color(0.1f, 0.85f, 1f), new Color(1f, 0.1f, 0.65f) };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register()
        {
            FragileCargo.Networking.PackageVisuals.BuildBox = BuildPackage;
            FragileCargo.Networking.PackageVisuals.DestroyMeshes = ArtShapes.DestroyGeneratedMeshes;
        }

        public static readonly Vector3 PackageSize = FragileCargo.Core.Level.PickupTuning.BoxSize;

        /// <summary>Painted body colour of each camp's boxes: saturated so a pile reads from far away against jungle green and mud brown.</summary>
        public static readonly Color[] Paints = { new Color(1f, 0.5f, 0.05f), new Color(0.1f, 0.75f, 1f), new Color(1f, 0.2f, 0.65f) };

        /// <summary>
        /// Builds one package under <paramref name="parent"/> centred on its origin (size <see cref="PackageSize"/>): a painted plywood box in its camp's colour
        /// (orange / blue / magenta) with a cream band round the middle and over the lid, dark corner posts, a big label and a top stencil. Label faces -Z (towards the chase camera).
        /// </summary>
        public static void BuildPackage(Transform parent, int index)
        {
            if (OwnCargoModels.TryPackage(parent, Mathf.Abs(index) % Paints.Length, Paints[Mathf.Abs(index) % Paints.Length])) return;   // Blender model; code below is the fallback
            var bank = new ProcMesh.Bank(parent, "PackageArt");
            Vector3 sz = PackageSize;
            ProcMesh.Bank b = bank;
            int camp = Mathf.Abs(index) % Paints.Length;
            Color paint = Paints[camp];
            var body = b.Of(paint, 0.35f, 0f, true); // flat bright paint: the wood texture read as brown in the jungle shade
            var post = b.Of(new Color(paint.r * 0.35f, paint.g * 0.35f, paint.b * 0.35f), 0.3f, 0f, true);
            var band = b.Of(new Color(0.96f, 0.92f, 0.78f), 0.2f, 0f, true);
            var label = b.Of(ArtMaterials.Textured(ArtTextures.Label("pkg" + camp, "PACKAGE", new Color(0.96f, 0.92f, 0.78f), new Color(0.1f, 0.07f, 0.05f)), Color.white, 0.1f, 0f), false);
            var stencil = b.Of(ArtMaterials.Textured(ArtTextures.Label("pkgup" + camp, "THIS WAY UP", paint, new Color(0.1f, 0.07f, 0.05f)), Color.white, 0.1f, 0f), false);

            float hx = sz.x * 0.5f, hy = sz.y * 0.5f, hz = sz.z * 0.5f;
            body.RoundBox(Vector3.zero, sz * 0.97f, 0.025f);
            // Dark corner posts and lid / base rims (a crate silhouette from any angle).
            foreach (float sx in new[] { -1f, 1f })
                foreach (float sz2 in new[] { -1f, 1f })
                    post.RoundBox(new Vector3(sx * (hx - 0.03f), 0f, sz2 * (hz - 0.03f)), new Vector3(0.07f, sz.y + 0.01f, 0.07f), 0.012f);
            post.RoundBox(new Vector3(0f, hy - 0.016f, 0f), new Vector3(sz.x + 0.01f, 0.04f, sz.z + 0.01f), 0.01f);
            post.RoundBox(new Vector3(0f, -hy + 0.016f, 0f), new Vector3(sz.x + 0.01f, 0.04f, sz.z + 0.01f), 0.01f);
            // Cream band: a ring round the middle (both axes of the lid cross) so the box reads even when it tumbles.
            band.RoundBox(new Vector3(0f, 0f, 0f), new Vector3(sz.x + 0.02f, 0.11f, sz.z + 0.02f), 0.012f);
            band.RoundBox(new Vector3(0f, hy + 0.004f, 0f), new Vector3(0.12f, 0.02f, sz.z + 0.02f), 0.006f);
            band.RoundBox(new Vector3(0f, hy + 0.004f, 0f), new Vector3(sz.x + 0.02f, 0.02f, 0.12f), 0.006f);
            // Label on the -Z face over the band, a stencil on the lid.
            float lw = 0.23f, lh = 0.05f, zf = -hz - 0.012f;
            label.Quad(new Vector3(-lw, -lh, zf), new Vector3(-lw, lh, zf), new Vector3(lw, lh, zf), new Vector3(lw, -lh, zf), Vector3.back,
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f));
            float yt = hy + 0.016f, sw = 0.12f;
            stencil.Quad(new Vector3(-sw * 0.6f, yt, -sw * 1.5f), new Vector3(-sw * 0.6f, yt, -sw * 0.5f), new Vector3(sw * 0.6f, yt, -sw * 0.5f), new Vector3(sw * 0.6f, yt, -sw * 1.5f), Vector3.up,
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f));
            bank.Flush();
        }

        /// <summary>Builds the fragile crate (centred on the origin, <paramref name="size"/> metres) under <paramref name="parent"/>.</summary>
        public static void BuildCrate(Transform parent, Vector3 size)
        {
            if (OwnCargoModels.TryCrate(parent, size)) return;   // Blender model; code below is the fallback
            var b = new ProcMesh.Bank(parent, "CrateArt");
            // Painted white with red framing: the one object on the rig that is neither wood-brown nor jungle-green, so it reads from the chase camera.
            var ply = b.Of(ArtMaterials.Textured(ArtTextures.CrateSlats(), Color.white, 0.2f, 0f), true);   // painted wooden slats with seams, nails and chipped paint
            var batten = b.Of(new Color(0.80f, 0.09f, 0.06f), 0.3f, 0f, true);
            var strap = b.Of(ArtMaterials.Textured(ArtTextures.Canvas(), new Color(1.3f, 0.75f, 0.35f), 0.15f, 0f), true);
            var steel = b.Of(new Color(0.75f, 0.77f, 0.80f), 0.75f, 0.9f, false);
            var cap = b.Of(new Color(0.85f, 0.10f, 0.07f), 0.4f, 0.1f, true);   // red corner protectors read as fragile cargo
            var fragile = b.Of(ArtMaterials.Textured(ArtTextures.Label("fragile", "FRAGILE", new Color(0.85f, 0.08f, 0.06f), new Color(0.75f, 0.05f, 0.04f)), Color.white, 0.1f, 0f), false);
            var upside = b.Of(ArtMaterials.Textured(ArtTextures.Label("up", "THIS UP", new Color(0.12f, 0.12f, 0.14f), new Color(0.1f, 0.1f, 0.12f)), Color.white, 0.1f, 0f), false);

            float hx = size.x * 0.5f, hy = size.y * 0.5f, hz = size.z * 0.5f;
            ply.RoundBox(Vector3.zero, size * 0.97f, 0.02f);
            // Frame battens: corner posts, top and bottom rails, one diagonal brace per side.
            foreach (float sx in new[] { -1f, 1f })
                foreach (float sz in new[] { -1f, 1f })
                {
                    batten.RoundBox(new Vector3(sx * (hx - 0.035f), 0f, sz * (hz - 0.035f)), new Vector3(0.07f, size.y, 0.07f), 0.012f);
                    cap.RoundBox(new Vector3(sx * (hx - 0.03f), hy - 0.02f, sz * (hz - 0.03f)), new Vector3(0.10f, 0.05f, 0.10f), 0.01f);
                    cap.RoundBox(new Vector3(sx * (hx - 0.03f), -hy + 0.02f, sz * (hz - 0.03f)), new Vector3(0.10f, 0.05f, 0.10f), 0.01f);
                }
            foreach (float sy in new[] { -1f, 1f })
            {
                batten.RoundBox(new Vector3(0f, sy * (hy - 0.025f), hz - 0.02f), new Vector3(size.x, 0.05f, 0.05f), 0.01f);
                batten.RoundBox(new Vector3(0f, sy * (hy - 0.025f), -hz + 0.02f), new Vector3(size.x, 0.05f, 0.05f), 0.01f);
                batten.RoundBox(new Vector3(hx - 0.02f, sy * (hy - 0.025f), 0f), new Vector3(0.05f, 0.05f, size.z), 0.01f);
                batten.RoundBox(new Vector3(-hx + 0.02f, sy * (hy - 0.025f), 0f), new Vector3(0.05f, 0.05f, size.z), 0.01f);
            }
            float diag = Mathf.Atan2(size.y - 0.1f, size.z - 0.14f) * Mathf.Rad2Deg;
            batten.RoundBox(new Vector3(hx + 0.002f, 0f, 0f), new Vector3(0.025f, 0.04f, Mathf.Sqrt((size.y - 0.1f) * (size.y - 0.1f) + (size.z - 0.14f) * (size.z - 0.14f))), 0.008f, Quaternion.Euler(-diag, 0f, 0f));
            batten.RoundBox(new Vector3(-hx - 0.002f, 0f, 0f), new Vector3(0.025f, 0.04f, Mathf.Sqrt((size.y - 0.1f) * (size.y - 0.1f) + (size.z - 0.14f) * (size.z - 0.14f))), 0.008f, Quaternion.Euler(diag, 0f, 0f));
            // Two canvas straps over the lid and down both sides, with buckles and ratchets.
            foreach (float zs in new[] { -0.22f, 0.22f })
            {
                float z = zs * size.z / 0.9f;
                strap.RoundBox(new Vector3(0f, hy + 0.006f, z), new Vector3(size.x + 0.02f, 0.014f, 0.07f), 0.004f);
                foreach (float sx in new[] { -1f, 1f })
                {
                    strap.RoundBox(new Vector3(sx * (hx + 0.006f), 0f, z), new Vector3(0.014f, size.y + 0.02f, 0.07f), 0.004f);
                    steel.RoundBox(new Vector3(sx * (hx + 0.016f), -0.06f, z), new Vector3(0.025f, 0.09f, 0.075f), 0.008f);
                    steel.RoundBox(new Vector3(sx * (hx + 0.02f), -0.06f, z), new Vector3(0.012f, 0.03f, 0.05f), 0.005f);
                }
                steel.RoundBox(new Vector3(0.12f, hy + 0.018f, z), new Vector3(0.09f, 0.012f, 0.075f), 0.004f);
            }
            // Labels: FRAGILE on four sides and the lid, THIS UP on two sides.
            Label(fragile, new Vector3(0f, 0.04f, -hz - 0.003f), Vector3.back, 0.78f, 0.39f);
            Label(fragile, new Vector3(0f, 0.04f, hz + 0.003f), Vector3.forward, 0.78f, 0.39f);
            Label(fragile, new Vector3(hx + 0.003f, 0.04f, 0f), Vector3.right, 0.78f, 0.39f);
            Label(fragile, new Vector3(-hx - 0.003f, 0.04f, 0f), Vector3.left, 0.78f, 0.39f);
            Label(upside, new Vector3(0.0f, -0.18f, -hz - 0.003f), Vector3.back, 0.22f, 0.08f);
            Label(fragile, new Vector3(-0.1f, hy + 0.003f, 0.0f), Vector3.up, 0.60f, 0.30f);
            b.Flush();
        }

        // A label quad on a face with this outward normal, upright from the viewer's point of view.
        private static void Label(ProcMesh m, Vector3 centre, Vector3 normal, float w, float h)
        {
            Vector3 up = Mathf.Abs(normal.y) > 0.9f ? Vector3.forward : Vector3.up;
            Vector3 right = Vector3.Cross(up, -normal).normalized;   // viewer's right when looking against the normal
            if (Mathf.Abs(normal.y) > 0.9f) right = Vector3.right;
            Vector3 hr = right * w * 0.5f, hu = up * h * 0.5f;
            m.Quad(centre - hr - hu, centre - hr + hu, centre + hr + hu, centre + hr - hu, normal, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f));
        }
    }
}
