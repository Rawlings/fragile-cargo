using System;
using System.Collections.Generic;
using System.Text;

namespace FragileCargo.Core.Campaign
{
    /// <summary>What one delivered level contributed to the campaign totals. Plain data (saved as JSON).</summary>
    [Serializable]
    public sealed class LevelRecord
    {
        public string LevelId;
        /// <summary>Crate condition at delivery, 0..1.</summary>
        public float IntegrityFraction;
        public float Seconds;
        public int Payout;
        /// <summary>Recoveries because the rig drove off the edge (a subset of <see cref="Recoveries"/>).</summary>
        public int Falls;
        /// <summary>Every time the host put the rig back on the road (falls, flips, stuck, manual unstick).</summary>
        public int Recoveries;
    }

    /// <summary>
    /// Run statistics accumulated over a campaign: one record per delivered level plus the counters of the level in progress.
    /// Pure data so the host can save it and broadcast it as JSON, and the end screen needs nothing but this.
    /// </summary>
    [Serializable]
    public sealed class CampaignStats
    {
        public List<LevelRecord> Levels = new List<LevelRecord>();
        public int PendingFalls;
        public int PendingRecoveries;

        public int LevelsDelivered => Levels?.Count ?? 0;

        public float TotalSeconds { get { float t = 0f; for (int i = 0; i < LevelsDelivered; i++) t += Levels[i].Seconds; return t; } }
        public int TotalFalls { get { int t = 0; for (int i = 0; i < LevelsDelivered; i++) t += Levels[i].Falls; return t; } }
        public int TotalRecoveries { get { int t = 0; for (int i = 0; i < LevelsDelivered; i++) t += Levels[i].Recoveries; return t; } }
        public int TotalPayout { get { int t = 0; for (int i = 0; i < LevelsDelivered; i++) t += Levels[i].Payout; return t; } }

        /// <summary>Mean crate condition over the delivered levels (1 when nothing was delivered yet).</summary>
        public float AverageIntegrity
        {
            get
            {
                if (LevelsDelivered == 0) return 1f;
                float t = 0f;
                for (int i = 0; i < LevelsDelivered; i++) t += Levels[i].IntegrityFraction;
                return t / LevelsDelivered;
            }
        }

        /// <summary>The host put a rig back on the road. <paramref name="fell"/> = it had driven off the edge.</summary>
        public void NoteRecovery(bool fell)
        {
            PendingRecoveries++;
            if (fell) PendingFalls++;
        }

        /// <summary>Closes the level in progress: its counters move into a record and the pending counters restart for the next level.</summary>
        public LevelRecord CloseLevel(string levelId, float integrityFraction, float seconds, int payout)
        {
            if (Levels == null) Levels = new List<LevelRecord>();
            var r = new LevelRecord
            {
                LevelId = levelId,
                IntegrityFraction = float.IsNaN(integrityFraction) ? 0f : Math.Max(0f, Math.Min(1f, integrityFraction)),
                Seconds = float.IsNaN(seconds) ? 0f : Math.Max(0f, seconds),
                Payout = Math.Max(0, payout),
                Falls = PendingFalls,
                Recoveries = PendingRecoveries,
            };
            Levels.Add(r);
            PendingFalls = PendingRecoveries = 0;
            return r;
        }

        public void Clear()
        {
            Levels = new List<LevelRecord>();
            PendingFalls = PendingRecoveries = 0;
        }

        public CampaignStats Clone()
        {
            var c = new CampaignStats { PendingFalls = PendingFalls, PendingRecoveries = PendingRecoveries };
            for (int i = 0; i < LevelsDelivered; i++)
            {
                LevelRecord r = Levels[i];
                if (r != null) c.Levels.Add(new LevelRecord { LevelId = r.LevelId, IntegrityFraction = r.IntegrityFraction, Seconds = r.Seconds, Payout = r.Payout, Falls = r.Falls, Recoveries = r.Recoveries });
            }

            return c;
        }

        /// <summary>A copy that survives hand-edited or damaged data: no nulls, no negatives or NaN, at most <paramref name="maxLevels"/> records.</summary>
        public CampaignStats Sanitized(int maxLevels)
        {
            var c = new CampaignStats { PendingFalls = Math.Max(0, PendingFalls), PendingRecoveries = Math.Max(0, PendingRecoveries) };
            for (int i = 0; i < LevelsDelivered && c.Levels.Count < maxLevels; i++)
            {
                LevelRecord r = Levels[i];
                if (r == null) continue;
                c.Levels.Add(new LevelRecord
                {
                    LevelId = r.LevelId ?? "",
                    IntegrityFraction = float.IsNaN(r.IntegrityFraction) ? 0f : Math.Max(0f, Math.Min(1f, r.IntegrityFraction)),
                    Seconds = float.IsNaN(r.Seconds) ? 0f : Math.Max(0f, r.Seconds),
                    Payout = Math.Max(0, r.Payout),
                    Falls = Math.Max(0, r.Falls),
                    Recoveries = Math.Max(Math.Max(0, r.Falls), Math.Max(0, r.Recoveries)),
                });
            }

            return c;
        }
    }

    /// <summary>All wording of the ending in one pure place (tested; the UI only lays it out).</summary>
    public static class EndingText
    {
        public static string FormatTime(float seconds)
        {
            if (float.IsNaN(seconds) || seconds < 0f) seconds = 0f;
            int total = (int)seconds;
            return total >= 3600 ? string.Format("{0}:{1:00}:{2:00}", total / 3600, total / 60 % 60, total % 60) : string.Format("{0}:{1:00}", total / 60, total % 60);
        }

        public static string Percent(float fraction) => string.Format("{0:0}%", Math.Max(0f, Math.Min(1f, fraction)) * 100f);

        /// <summary>One neutral line for the loading curtain between levels ("Amazonas delivered: cargo 82%, 4:12").</summary>
        public static string LevelLine(LevelRecord r)
        {
            if (r == null) return "";
            var sb = new StringBuilder();
            sb.Append(r.LevelId).Append(" delivered: cargo ").Append(Percent(r.IntegrityFraction)).Append(", ").Append(FormatTime(r.Seconds));
            if (r.Falls > 0) sb.Append(", ").Append(r.Falls).Append(r.Falls == 1 ? " fall" : " falls");
            return sb.ToString();
        }

        public static string Headline(CampaignStats s) => "Delivered";

        /// <summary>One-line sub-heading under the headline.</summary>
        public static string Subline(CampaignStats s)
        {
            int n = s?.LevelsDelivered ?? 0;
            return n <= 1 ? "The crate made it." : "The crate made it across " + n + " levels.";
        }

        /// <summary>Per-level rows: label = level id, value = "82% · 4:12".</summary>
        public static List<string[]> LevelRows(CampaignStats s)
        {
            var rows = new List<string[]>();
            for (int i = 0; s != null && i < s.LevelsDelivered; i++)
                rows.Add(new[] { s.Levels[i].LevelId, Percent(s.Levels[i].IntegrityFraction) + "  -  " + FormatTime(s.Levels[i].Seconds) });
            return rows;
        }

        /// <summary>Total rows, label/value. The edge row is always present (the joke needs the zero too).</summary>
        public static List<string[]> TotalRows(CampaignStats s)
        {
            s = s ?? new CampaignStats();
            int put = Math.Max(0, s.TotalRecoveries - s.TotalFalls);
            return new List<string[]>
            {
                new[] { "Total time", FormatTime(s.TotalSeconds) },
                new[] { "Average cargo condition", Percent(s.AverageIntegrity) },
                new[] { "Times you drove off the edge", s.TotalFalls.ToString() },
                new[] { "Times the rig was put back", put.ToString() },
            };
        }

        /// <summary>A dry closing remark chosen from the numbers (never a judgement: no fail state).</summary>
        public static string Remark(CampaignStats s)
        {
            if (s == null || s.LevelsDelivered == 0) return "";
            if (s.TotalFalls == 0 && s.TotalRecoveries == 0) return "Not a single detour. Suspiciously smooth.";
            if (s.TotalFalls == 0) return "Never over the edge. The rig was put back a few times anyway.";
            if (s.TotalFalls == 1) return "One trip over the edge. It happens.";
            if (s.TotalFalls >= 8) return "The edge was thoroughly explored.";
            return "The edge was visited more than once.";
        }
    }
}
