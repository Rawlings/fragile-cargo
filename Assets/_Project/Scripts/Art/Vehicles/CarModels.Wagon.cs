using UnityEngine;

namespace FragileCargo.Game.Art
{
    /// <summary>The hero expedition station wagon (see Docs/design/ART_BASELINE.md): lofted body and glass house from <see cref="CarModels"/>, plus everything that makes it a wagon.</summary>
    internal static partial class CarModels
    {
        private static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        /// <summary>Tyre with tread blocks, cream steel rim, chrome hub cap and lug nuts. <paramref name="foot"/> is the centre of the inner face; axis is <paramref name="wrot"/> * up.</summary>
        private static void WagonWheelParts(ProcMesh tyre, ProcMesh rimMat, ProcMesh dark, ProcMesh chrome, Vector3 foot, Quaternion wrot, float r, float w)
        {
            float rr = r * 0.66f;
            tyre.Lathe(foot, wrot, 18, new Vector2(rr * 0.9f, 0.045f), new Vector2(r - 0.10f, 0f), new Vector2(r - 0.03f, 0.015f), new Vector2(r - 0.01f, 0.05f), new Vector2(r - 0.03f, 0.10f), new Vector2(r - 0.03f, w - 0.10f),
                new Vector2(r - 0.01f, w - 0.05f), new Vector2(r - 0.03f, w - 0.015f), new Vector2(r - 0.10f, w), new Vector2(rr * 0.92f, w - 0.045f));
            // Chunky tread: two staggered columns of blocks round the crown.
            const int blocks = 22;
            for (int col = 0; col < 2; col++)
                for (int i = 0; i < blocks; i++)
                {
                    float ang = (i + col * 0.5f) * 360f / blocks;
                    float a = ang * Mathf.Deg2Rad;
                    Vector3 local = new Vector3(Mathf.Cos(a) * (r - 0.012f), w * (col == 0 ? 0.30f : 0.70f), Mathf.Sin(a) * (r - 0.012f));
                    tyre.Box(foot + wrot * local, new Vector3(0.05f, w * 0.40f, 0.085f), wrot * Quaternion.Euler(0f, -ang, 0f));
                }
            // Steel rim: a dished disc in front of the sidewall, a bolt ring and a chrome hub cap.
            rimMat.Lathe(foot, wrot, 16, new Vector2(0f, w - 0.035f), new Vector2(rr, w - 0.035f), new Vector2(rr, w - 0.015f), new Vector2(rr * 0.82f, w - 0.015f), new Vector2(rr * 0.82f, w - 0.045f), new Vector2(0.1f, w - 0.045f), new Vector2(0.1f, w - 0.02f), new Vector2(0f, w - 0.02f));
            dark.Lathe(foot, wrot, 12, new Vector2(0f, w - 0.0185f), new Vector2(rr * 0.80f, w - 0.0185f), new Vector2(rr * 0.80f, w - 0.0175f), new Vector2(rr * 0.62f, w - 0.0175f), new Vector2(0f, w - 0.0175f));
            chrome.Lathe(foot, wrot, 10, new Vector2(0f, w - 0.03f), new Vector2(0.085f, w - 0.03f), new Vector2(0.075f, w + 0.005f), new Vector2(0.04f, w + 0.02f), new Vector2(0f, w + 0.02f));
            for (int i = 0; i < 6; i++)
            {
                float a = i * 60f * Mathf.Deg2Rad;
                Vector3 local = new Vector3(Mathf.Cos(a) * rr * 0.55f, w - 0.018f, Mathf.Sin(a) * rr * 0.55f);
                chrome.Lathe(foot + wrot * local, wrot, 6, new Vector2(0f, 0f), new Vector2(0.018f, 0f), new Vector2(0.018f, 0.014f), new Vector2(0f, 0.014f));
            }
        }

        /// <summary>One wagon wheel centred on the origin, axle along X, face towards +X (the vehicle's own spinning visual).</summary>
        public static void BuildWagonWheel(ProcMesh.Bank bank)
        {
            Spec s = Specs[(int)Model.Wagon];
            var tyre = bank.Of(new Color(0.045f, 0.045f, 0.05f), 0.15f, 0f, true);
            var rim = bank.Of(ArtMaterials.Textured(ArtTextures.Paint(), new Color(0.88f, 0.84f, 0.72f), 0.35f, 0.4f), false);
            var dark = bank.Of(new Color(0.035f, 0.035f, 0.04f), 0.3f, 0f, false);
            var chrome = bank.Of(new Color(0.80f, 0.82f, 0.85f), 0.85f, 0.95f, false);
            WagonWheelParts(tyre, rim, dark, chrome, new Vector3(-s.TyreW * 0.5f, 0f, 0f), Quaternion.Euler(0f, 0f, -90f), s.TyreR, s.TyreW);
        }
    }
}
