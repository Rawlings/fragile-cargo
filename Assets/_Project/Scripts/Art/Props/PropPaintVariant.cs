using UnityEngine;

namespace FragileCargo.Game.Art
{
    /// <summary>
    /// Barrel paint variants: every loose steel drum is the same Blender model, so the slalom read as a row of identical dark slabs. The model's paint material is white
    /// (<c>VC_DrumPaint</c>, FragileCargo/PropVC); each instance picks one of a few weathered paint colours from its spawn position and sets it through a MaterialPropertyBlock
    /// (<c>_PaintTint</c>). Visual only, no state to sync: a client that picks differently from the host only sees another colour.
    /// </summary>
    public sealed class PropPaintVariant : MonoBehaviour
    {
        private static readonly int PaintTint = Shader.PropertyToID("_PaintTint");

        // faded expedition orange, rust red, weathered teal, olive drab (desaturated: 0.20,0.22,0.11 read as lime on the slalom), sun-bleached cream-grey
        private static readonly Color[] Paints =
        {
            new Color(0.50f, 0.21f, 0.08f), new Color(0.36f, 0.11f, 0.08f), new Color(0.13f, 0.28f, 0.26f), new Color(0.26f, 0.27f, 0.20f), new Color(0.42f, 0.38f, 0.30f),
        };

        private void Awake()
        {
            Vector3 p = transform.position;
            int h = Mathf.FloorToInt(p.x * 7.13f) * 73856093 ^ Mathf.FloorToInt(p.z * 5.71f) * 19349663;
            Color c = Paints[(h & 0x7fffffff) % Paints.Length];
            var block = new MaterialPropertyBlock();
            foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
            {
                Material[] mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null || mats[i].name != "VC_DrumPaint") continue;
                    r.GetPropertyBlock(block, i);
                    block.SetColor(PaintTint, c);
                    r.SetPropertyBlock(block, i);
                }
            }
        }
    }
}
