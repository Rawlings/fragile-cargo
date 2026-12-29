using System;

namespace FragileCargo.Core.UI
{
    /// <summary>Priorities and groups for contextual prompts. Higher priority wins the headline slot.</summary>
    public static class PromptPriority
    {
        public const int Ambient = 10, Tip = 30, Onboarding = 40, Beat = 50, Safety = 90, Objective = 100, Modal = 1000;
    }

    /// <summary>Group ids: rows of one group belong to one prompt. 0 = ungrouped ambient key rows (Stand up, Brace, Take...).</summary>
    public static class PromptGroup
    {
        public const int None = 0, Objective = 1, Onboarding = 2, Tip = 3, Safety = 4, Beat = 5;
    }

    public struct PromptRow
    {
        public string Keys, Verb;
        public int Priority, Group;
    }

    /// <summary>
    /// Arbitration policy for the bottom prompt bar (pure, engine-free). Per frame it receives every offer and returns the rows to draw:
    /// modal rows (build mode) all; otherwise ONE headline group (highest priority, ties to the group that appeared most recently) with at most
    /// <see cref="MaxRows"/> rows of that same group; with no grouped prompt, the best <see cref="MaxRows"/> ambient rows. Prompts of different groups never share the bar.
    /// </summary>
    public sealed class PromptArbiter
    {
        public const int MaxRows = 2;
        private const int Slots = 8;
        private readonly int[] _seenGroup = new int[Slots];
        private readonly float[] _seenSince = new float[Slots];
        private readonly int[] _liveGroup = new int[Slots];
        private int _seenCount;

        /// <summary>Fills <paramref name="picks"/> with indices into <paramref name="rows"/> and returns how many.</summary>
        public int Resolve(PromptRow[] rows, int count, float now, int[] picks)
        {
            int n = 0;
            for (int i = 0; i < count && n < picks.Length; i++)
                if (rows[i].Priority >= PromptPriority.Modal) picks[n++] = i;
            if (n > 0) { _seenCount = 0; return n; }

            int liveCount = 0;
            for (int i = 0; i < count; i++)
            {
                int g = rows[i].Group;
                if (g == PromptGroup.None) continue;
                bool dup = false;
                for (int k = 0; k < liveCount; k++) if (_liveGroup[k] == g) { dup = true; break; }
                if (!dup && liveCount < Slots) _liveGroup[liveCount++] = g;
            }

            // forget groups that vanished (so they count as "new" when they come back), remember first-seen time of the rest
            int keep = 0;
            for (int s = 0; s < _seenCount; s++)
            {
                bool live = false;
                for (int k = 0; k < liveCount; k++) if (_liveGroup[k] == _seenGroup[s]) { live = true; break; }
                if (!live) continue;
                _seenGroup[keep] = _seenGroup[s];
                _seenSince[keep++] = _seenSince[s];
            }

            _seenCount = keep;
            for (int k = 0; k < liveCount; k++)
            {
                bool known = false;
                for (int s = 0; s < _seenCount; s++) if (_seenGroup[s] == _liveGroup[k]) { known = true; break; }
                if (!known && _seenCount < Slots) { _seenGroup[_seenCount] = _liveGroup[k]; _seenSince[_seenCount++] = now; }
            }

            int best = PromptGroup.None, bestPrio = int.MinValue;
            float bestSince = float.MinValue;
            for (int i = 0; i < count; i++)
            {
                int g = rows[i].Group;
                if (g == PromptGroup.None) continue;
                float since = SeenSince(g);
                if (rows[i].Priority > bestPrio || (rows[i].Priority == bestPrio && since > bestSince && g != best))
                {
                    best = g; bestPrio = rows[i].Priority; bestSince = since;
                }
            }

            if (best != PromptGroup.None)
            {
                for (int i = 0; i < count && n < MaxRows; i++) if (rows[i].Group == best) picks[n++] = i;
                return n;
            }

            // ambient: best priority first, offer order among equals
            for (int round = 0; round < MaxRows; round++)
            {
                int pick = -1;
                for (int i = 0; i < count; i++)
                {
                    bool taken = false;
                    for (int k = 0; k < n; k++) if (picks[k] == i) { taken = true; break; }
                    if (taken) continue;
                    if (pick < 0 || rows[i].Priority > rows[pick].Priority) pick = i;
                }

                if (pick < 0) break;
                picks[n++] = pick;
            }

            return n;
        }

        private float SeenSince(int g)
        {
            for (int s = 0; s < _seenCount; s++) if (_seenGroup[s] == g) return _seenSince[s];
            return 0f;
        }
    }

    /// <summary>One-shot tips: each id shows at most once per session, only while its condition holds.</summary>
    public sealed class TipLedger
    {
        private readonly bool[] _done;
        public TipLedger(int tips) => _done = new bool[tips];

        /// <summary>True when the tip may show now: condition holds and it was not retired. Retire it with <see cref="Retire"/> once shown long enough or obsolete.</summary>
        public bool May(int id, bool condition) => condition && !_done[id];

        public void Retire(int id) => _done[id] = true;

        public bool Retired(int id) => _done[id];
    }

    /// <summary>State of the "bridge the gap" objective prompt for one crossing: pure geometry along the track direction (0 = gap centre).</summary>
    public enum GapPhase { Far, Approach, Crossed }

    public static class GapObjective
    {
        public const float Radius = 45f, ClearMargin = 4f;

        /// <summary>
        /// Crossed once the TRAILER (the rig's rear) is beyond the far lip; the prompt never returns for this crossing (latch). Approach while the
        /// rig is within <see cref="Radius"/> of the gap. <paramref name="trailerAlong"/> / <paramref name="busAlong"/> are signed metres along the track from the gap centre.
        /// </summary>
        public static GapPhase Evaluate(bool broken, float busAlong, float trailerAlong, float lipHalf, float distance, GapPhase previous)
        {
            if (!broken || previous == GapPhase.Crossed) return GapPhase.Crossed;
            if (trailerAlong > lipHalf + ClearMargin && busAlong > lipHalf) return GapPhase.Crossed;
            return distance <= Radius ? GapPhase.Approach : GapPhase.Far;
        }

        /// <summary>Driver waits only until the bus is over the middle.</summary>
        public static bool DriverShouldWait(GapPhase phase, float busAlong) => phase == GapPhase.Approach && busAlong <= 0f;
    }
}
