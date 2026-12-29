using UnityEngine;

namespace FragileCargo.FieldBuilding
{
    /// <summary>Visual only: a taut chain of small links strung between two moving transforms (the drawbridge deck's far corner and the pulley on the gantry). No physics, no allocation per frame.</summary>
    public sealed class ChainVisual : MonoBehaviour
    {
        [SerializeField] private Transform _from, _to;
        [SerializeField] private Transform[] _links;

        public void Setup(Transform from, Transform to, Transform[] links) { _from = from; _to = to; _links = links; Place(); }

        private void LateUpdate() => Place();

        private void Place()
        {
            if (_from == null || _to == null || _links == null) return;
            Vector3 a = _from.position, b = _to.position, d = b - a;
            if (d.sqrMagnitude < 1e-4f) return;
            Quaternion look = Quaternion.LookRotation(d.normalized, Vector3.up);
            float n = _links.Length;
            for (int i = 0; i < _links.Length; i++)
            {
                if (_links[i] == null) continue;
                _links[i].SetPositionAndRotation(a + d * ((i + 0.5f) / n), look * Quaternion.Euler(0f, 0f, (i & 1) * 90f));
                _links[i].localScale = new Vector3(0.07f, 0.17f, Mathf.Min(0.3f, d.magnitude / n * 1.1f));
            }
        }
    }
}
