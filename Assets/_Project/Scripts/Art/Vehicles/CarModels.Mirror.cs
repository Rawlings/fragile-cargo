using UnityEngine;

namespace FragileCargo.Game.Art
{
    internal static partial class CarModels
    {
        /// <summary>
        /// A truck door mirror head at <paramref name="c"/> (car-art coordinates, <paramref name="sx"/> = side): a rounded-rectangle dark shell that tapers into a
        /// smooth nose towards the windscreen, a chrome pivot knob where the stalk meets it, a chrome bezel rim and a glossy face on its rear (-Z), turned a few
        /// degrees in towards the driver. About 1.1k vertices, visual only.
        /// </summary>
        private static void AddDoorMirror(ProcMesh housing, ProcMesh bezel, ProcMesh face, Vector3 c, float sx)
        {
            Quaternion turn = Quaternion.Euler(0f, sx * 10f, 0f);
            Vector3 At(float x, float y, float z) => c + turn * new Vector3(x, y, z);
            housing.RoundBox(At(0f, 0f, -0.012f), new Vector3(0.115f, 0.235f, 0.060f), 0.028f, turn);          // rounded-rectangle shell
            housing.Blob(At(0f, 0.004f, 0.034f), new Vector3(0.046f, 0.100f, 0.048f), turn, 14, 9);             // tapered nose: the back is not a flat slab
            bezel.Blob(At(-sx * 0.036f, 0.060f, 0.052f), new Vector3(0.016f, 0.016f, 0.016f), turn, 10, 7);     // pivot knob where the stalk arrives
            bezel.RoundBox(At(0f, 0f, -0.044f), new Vector3(0.124f, 0.244f, 0.014f), 0.006f, turn);              // chrome rim, a hair bigger than the shell
            face.Quad(At(-0.049f, -0.106f, -0.0575f), At(-0.049f, 0.106f, -0.0575f), At(0.049f, 0.106f, -0.0575f), At(0.049f, -0.106f, -0.0575f), turn * -Vector3.forward,
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f));   // glass with a smooth baked sky/horizon gradient (no probe blocks)
        }
    }
}
