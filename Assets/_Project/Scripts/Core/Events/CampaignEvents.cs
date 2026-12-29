using FragileCargo.Core.Campaign;

namespace FragileCargo.Core.Events
{
    public enum EndChoice { PlayAgain, Title }

    /// <summary>The group delivered the last level. <see cref="IsHost"/> = this machine may start a new campaign (clients can only wait or leave).</summary>
    public readonly struct CampaignSummary
    {
        public readonly CampaignStats Stats;
        public readonly bool IsHost;
        public CampaignSummary(CampaignStats stats, bool isHost) { Stats = stats; IsHost = isHost; }
    }

    /// <summary>Campaign-flow channels. Raised by Networking from the host's decision on every machine; UI listens, Game/Networking act on <see cref="EndChosen"/>.</summary>
    public static class CampaignEvents
    {
        [global::UnityEngine.RuntimeInitializeOnLoadMethod(global::UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            LevelDelivered.Clear();
            Completed.Clear();
            EndChosen.Clear();
        }

        /// <summary>A non-final level was delivered; shown as one line on the loading curtain while the next level loads.</summary>
        public static readonly EventChannel<LevelRecord> LevelDelivered = new EventChannel<LevelRecord>();

        /// <summary>The last level was delivered: the end screen opens.</summary>
        public static readonly EventChannel<CampaignSummary> Completed = new EventChannel<CampaignSummary>();

        /// <summary>The end screen's pick.</summary>
        public static readonly EventChannel<EndChoice> EndChosen = new EventChannel<EndChoice>();
    }
}
