using FragileCargo.Core.UI;
using UnityEngine;

namespace FragileCargo.Networking
{
    /// <summary>Client side of the mount pickups: the contextual "[E] Fit Roof Box" prompt for the pickup in reach of the on-foot local player, and the take request. One plain MonoBehaviour on the loot object.</summary>
    public sealed class MountPickupUse : MonoBehaviour, IInteractionPrompt
    {
        private const string FitVerb = "Fit";
        private MountPickup _target;
        private float _nextScan, _nextTake;

        public bool PromptActive => _target != null && _target.IsSpawned;
        public Vector3 PromptPosition => _target != null ? _target.transform.position + Vector3.up * 2.1f : Vector3.zero;
        public string PromptKey => PlayerBridge.InteractLabel;
        public string PromptVerb => FitVerb;
        public string PromptTarget => _target != null ? _target.Label : null;

        private void OnEnable() => InteractionPrompts.Register(this);

        private void OnDisable() => InteractionPrompts.Unregister(this);

        private void Update()
        {
            NetworkedPlayer me = NetworkedPlayer.Local;
            if (me == null || me.Driving) { _target = null; return; }
            if (Time.time >= _nextScan)
            {
                _nextScan = Time.time + 0.1f;
                _target = Nearest(me.transform.position);
            }

            if (_target == null) return;
            ContextHints.Offer(PlayerBridge.InteractLabel, FitVerb);
            if (PlayerBridge.Intent.Interact && Time.time >= _nextTake)
            {
                _nextTake = Time.time + 0.5f;
                _target.ServerTake();
            }
        }

        private static MountPickup Nearest(Vector3 p)
        {
            MountPickup best = null;
            float bestD = float.MaxValue;
            var all = MountPickup.All;
            for (int i = 0; i < all.Count; i++)
            {
                MountPickup m = all[i];
                if (m == null || !m.IsSpawned) continue;
                Vector3 d = m.transform.position - p;
                float flat = Mathf.Sqrt(d.x * d.x + d.z * d.z);
                if (flat < m.Reach && Mathf.Abs(d.y) < 3f && flat < bestD) { bestD = flat; best = m; }
            }

            return best;
        }
    }
}
