using FragileCargo.Core.Level;
using FragileCargo.Core.UI;
using UnityEngine;

namespace FragileCargo.Networking
{
    /// <summary>
    /// Client side of the loot piles: finds the pile in reach of the local on-foot player, shows the "[E] Take 12 Planks" prompt/hint and sends the take
    /// request when Interact is pressed. Also hosts the <c>-autoloot</c> test bot (the on-foot player walks to the nearest pile and takes it).
    /// A plain MonoBehaviour on the loot object (no per-pile components poll anything).
    /// </summary>
    public sealed class WorldItemUse : MonoBehaviour, IInteractionPrompt
    {
        [global::UnityEngine.RuntimeInitializeOnLoadMethod(global::UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            AutoLoot = default;
        }

        private const string TakeVerb = "Take";
        private WorldItem _target;
        private float _nextScan, _nextTake, _botStart = -1f, _botNext;
        private CharacterController _botCc;
        private bool _autoLoot;

        public static bool AutoLoot { get; private set; }

        // ---- IInteractionPrompt (one prompt, pointed at the current target) ----
        public bool PromptActive => _target != null && _target.IsSpawned;
        public Vector3 PromptPosition => _target != null ? _target.transform.position + Vector3.up * 1.7f : Vector3.zero;
        public string PromptKey => PlayerBridge.InteractLabel;
        public string PromptVerb => TakeVerb;
        public string PromptTarget => _target != null ? _target.Label : null;

        private void Awake()
        {
            foreach (string a in System.Environment.GetCommandLineArgs())
            {
                if (a.ToLowerInvariant() == "-autoloot") _autoLoot = true;
            }

            AutoLoot = _autoLoot;
        }

        private void OnEnable() => InteractionPrompts.Register(this);

        private void OnDisable() => InteractionPrompts.Unregister(this);

        private void Update()
        {
            NetworkedPlayer me = NetworkedPlayer.Local;
            if (me == null || me.Driving) { _target = null; return; }
            Vector3 p = me.transform.position;
            if (Time.time >= _nextScan)
            {
                _nextScan = Time.time + 0.1f;
                _target = Nearest(p, out _);
            }

            if (_autoLoot && _botStart < 0f) _botStart = Time.time;
            if (_target == null) return;
            ContextHints.Offer(PlayerBridge.InteractLabel, TakeVerb);
            bool press = PlayerBridge.Intent.Interact;
            if (_autoLoot) press |= RunBot(me, p);
            if (press && Time.time >= _nextTake)
            {
                _nextTake = Time.time + 0.4f;
                _target.ServerTake();
            }
        }

        private static WorldItem Nearest(Vector3 p, out float distance)
        {
            WorldItem best = null;
            float bestD = float.MaxValue;
            var all = WorldItem.All;
            for (int i = 0; i < all.Count; i++)
            {
                WorldItem w = all[i];
                if (w == null || !w.IsSpawned) continue;
                Vector3 d = w.transform.position - p;
                float flat = Mathf.Sqrt(d.x * d.x + d.z * d.z);
                if (flat < w.Reach && Mathf.Abs(d.y) < 3f && flat < bestD) { bestD = flat; best = w; }
            }

            distance = bestD;
            return best;
        }

        /// <summary>Scripted test player: walk to the nearest pile (anywhere the host has streamed in), take it, repeat. Returns true on the frame it wants to press E.</summary>
        private bool RunBot(NetworkedPlayer me, Vector3 p)
        {
            if (Time.time - _botStart < 3f || Time.time < _botNext) return false;
            _botNext = Time.time + 2f; // re-press at most every 2 s so a taken pile has time to vanish
            return true;
        }

        /// <summary>Test bot movement: walks the local player toward the nearest pile (called before the take check, from LateUpdate so it never races NetworkedPlayer's own move).</summary>
        private void LateUpdate()
        {
            if (!_autoLoot) return;
            NetworkedPlayer me = NetworkedPlayer.Local;
            if (me == null || me.Driving || _botStart < 0f || Time.time - _botStart < 3f) return;
            if (_botCc == null) _botCc = me.GetComponent<CharacterController>();
            if (_botCc == null || !_botCc.enabled) return;
            Vector3 p = me.transform.position;
            WorldItem goal = null;
            float best = float.MaxValue;
            var all = WorldItem.All;
            for (int i = 0; i < all.Count; i++)
            {
                WorldItem w = all[i];
                if (w == null || !w.IsSpawned) continue;
                float d = (w.transform.position - p).sqrMagnitude;
                if (d < best) { best = d; goal = w; }
            }

            if (goal == null) return;
            Vector3 to = goal.transform.position - p;
            to.y = 0f;
            if (to.magnitude < goal.Reach * 0.6f) return;
            _botCc.Move(to.normalized * (3.2f * Time.deltaTime));
        }
    }
}
