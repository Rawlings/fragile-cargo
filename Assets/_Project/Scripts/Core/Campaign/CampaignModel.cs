using System;
using System.Collections.Generic;

namespace FragileCargo.Core.Campaign
{
    /// <summary>One level of the campaign: a stable id (also what the save stores) and the Unity scene that hosts it.</summary>
    public readonly struct CampaignLevel
    {
        public readonly string Id;
        public readonly string Scene;
        public CampaignLevel(string id, string scene) { Id = id; Scene = scene; }
    }

    /// <summary>One player the host knows about, keyed by a stable id (generated GUID, or the Steam id when running over Steam) so a reconnect gets the same slot back.</summary>
    [Serializable]
    public sealed class CampaignPlayer
    {
        public string Id;
        /// <summary>0 = first seat (the driver unless somebody else already drives), 1.. = support seats. Never reused while the player is reserved.</summary>
        public int Slot;
        public bool Driver;
        public bool Connected;
        /// <summary>Monotonic join order, used to evict the longest-gone player when every slot is reserved.</summary>
        public int Seen;
    }

    /// <summary>The save file contents (JSON through JsonUtility). Plain data.</summary>
    [Serializable]
    public sealed class CampaignSave
    {
        public int Version = 2;
        public int LevelIndex;
        public string LevelId;
        public int Checkpoint = -1;
        /// <summary>Crate integrity at the time of saving; negative = "not known, use a fresh crate".</summary>
        public float CrateIntegrity = -1f;
        public int Balance;
        public int RunsCompleted;
        /// <summary>The last level was delivered: the campaign is over (Continue shows a new campaign, not a finished one).</summary>
        public bool Complete;
        public CampaignStats Stats = new CampaignStats();
        public List<CampaignPlayer> Players = new List<CampaignPlayer>();
    }

    /// <summary>
    /// The campaign: an ordered list of levels (Amazonas, then the Desert, ...), how far the group has got, and which stable player owns which slot.
    /// Pure data and rules (no engine objects), so it is tested without Unity. The host owns the only authoritative copy
    /// (<see cref="CampaignState"/>); everybody else just learns the scene name to load.
    /// </summary>
    public sealed class CampaignModel
    {
        public const int MaxSlots = 4;

        /// <summary>The campaign order. Appending a level here is all it takes to extend the campaign.</summary>
        public static readonly CampaignLevel[] DefaultLevels =
        {
            new CampaignLevel("Amazonas", "Game_Amazon"),
            new CampaignLevel("Desert", "Game_Desert"),
        };

        private readonly CampaignLevel[] _levels;
        private readonly List<CampaignPlayer> _players = new List<CampaignPlayer>();
        private int _seen;

        public CampaignModel() : this(DefaultLevels) { }

        public CampaignModel(CampaignLevel[] levels)
        {
            if (levels == null || levels.Length == 0) throw new ArgumentException("a campaign needs at least one level");
            _levels = levels;
            Checkpoint = -1;
            CrateIntegrity = -1f;
        }

        public int LevelIndex { get; private set; }
        public int Checkpoint { get; set; }
        public float CrateIntegrity { get; set; }
        public int Balance { get; set; }
        public int RunsCompleted { get; private set; }
        /// <summary>True once the last level has been delivered. Stays true until <see cref="Restart"/>.</summary>
        public bool Complete { get; private set; }
        public CampaignStats Stats { get; private set; } = new CampaignStats();
        public int LevelCount => _levels.Length;
        public CampaignLevel Current => _levels[LevelIndex];
        public bool IsLastLevel => LevelIndex >= _levels.Length - 1;
        public IReadOnlyList<CampaignPlayer> Players => _players;
        public CampaignLevel LevelAt(int index) => _levels[Math.Max(0, Math.Min(_levels.Length - 1, index))];

        /// <summary>A delivery was made: the next level becomes current with a fresh checkpoint and crate. Returns false (and only counts the run) on the last level.</summary>
        public bool CompleteLevel()
        {
            RunsCompleted++;
            if (IsLastLevel) { Complete = true; return false; }
            LevelIndex++;
            Checkpoint = -1;
            CrateIntegrity = -1f;
            return true;
        }

        /// <summary>A delivery with its numbers: they are filed in <see cref="Stats"/> first, then the level advances (or the campaign completes). Returns false when it was the last level.</summary>
        public bool CompleteLevel(float integrityFraction, float seconds, int payout, out LevelRecord record)
        {
            record = Stats.CloseLevel(Current.Id, integrityFraction, seconds, payout);
            return CompleteLevel();
        }

        /// <summary>The rig was put back on the road (counts toward the level in progress).</summary>
        public void NoteRecovery(bool fell) => Stats.NoteRecovery(fell);

        /// <summary>Play again: a new campaign at level 0 with the same players seated (slots kept), stats and money cleared.</summary>
        public void Restart()
        {
            LevelIndex = 0;
            Checkpoint = -1;
            CrateIntegrity = -1f;
            Balance = 0;
            RunsCompleted = 0;
            Complete = false;
            Stats = new CampaignStats();
        }

        /// <summary>Dev launch straight into a later level: it is the start of this campaign, not a continuation.</summary>
        public void ResetRuns() => RunsCompleted = 0;

        public CampaignPlayer Find(string id)
        {
            for (int i = 0; i < _players.Count; i++) if (_players[i].Id == id) return _players[i];
            return null;
        }

        /// <summary>A player connected (first join, late join or reconnect). Known ids get their old slot back; new ids take the lowest free slot, evicting the longest-gone reserved player when full.</summary>
        public CampaignPlayer Join(string id)
        {
            if (string.IsNullOrEmpty(id)) throw new ArgumentException("player id");
            CampaignPlayer p = Find(id);
            if (p != null) { p.Connected = true; p.Seen = ++_seen; return p; }

            int slot = LowestFreeSlot();
            if (slot < 0)
            {
                CampaignPlayer gone = null;
                for (int i = 0; i < _players.Count; i++) if (!_players[i].Connected && (gone == null || _players[i].Seen < gone.Seen)) gone = _players[i];
                if (gone != null) { _players.Remove(gone); slot = gone.Slot; }
                else slot = _players.Count; // more than MaxSlots connected at once: still a unique slot
            }

            p = new CampaignPlayer { Id = id, Slot = slot, Connected = true, Seen = ++_seen };
            _players.Add(p);
            return p;
        }

        /// <summary>The connection dropped. The slot stays reserved for the same id.</summary>
        public void Leave(string id)
        {
            CampaignPlayer p = Find(id);
            if (p != null) { p.Connected = false; p.Driver = false; }
        }

        /// <summary>Everybody is leaving (level change): all slots are kept but nobody counts as connected until they come back.</summary>
        public void DisconnectAll()
        {
            for (int i = 0; i < _players.Count; i++) { _players[i].Connected = false; _players[i].Driver = false; }
        }

        private int LowestFreeSlot()
        {
            for (int s = 0; s < MaxSlots; s++)
            {
                bool taken = false;
                for (int i = 0; i < _players.Count; i++) if (_players[i].Slot == s) { taken = true; break; }
                if (!taken) return s;
            }
            return -1;
        }

        public CampaignSave ToSave()
        {
            var save = new CampaignSave
            {
                LevelIndex = LevelIndex, LevelId = Current.Id, Checkpoint = Checkpoint, CrateIntegrity = CrateIntegrity,
                Balance = Balance, RunsCompleted = RunsCompleted, Complete = Complete, Stats = Stats.Clone(),
            };
            for (int i = 0; i < _players.Count; i++)
            {
                CampaignPlayer p = _players[i];
                save.Players.Add(new CampaignPlayer { Id = p.Id, Slot = p.Slot, Driver = p.Driver, Connected = false, Seen = p.Seen });
            }
            return save;
        }

        /// <summary>Rebuilds a model from a save. The level is found by id first (so reordering the campaign cannot load the wrong map), then by index; garbage clamps to a valid state.</summary>
        public static CampaignModel FromSave(CampaignSave save, CampaignLevel[] levels = null)
        {
            levels = levels ?? DefaultLevels;
            var m = new CampaignModel(levels);
            if (save == null) return m;
            int index = Math.Max(0, Math.Min(levels.Length - 1, save.LevelIndex));
            for (int i = 0; i < levels.Length; i++) if (levels[i].Id == save.LevelId) { index = i; break; }
            m.LevelIndex = index;
            m.Checkpoint = Math.Max(-1, save.Checkpoint);
            m.CrateIntegrity = save.CrateIntegrity;
            m.Balance = Math.Max(0, save.Balance);
            m.RunsCompleted = Math.Max(0, save.RunsCompleted);
            m.Complete = save.Complete && index == levels.Length - 1; // a hand-edited flag on an early level means nothing
            m.Stats = (save.Stats ?? new CampaignStats()).Sanitized(64);
            if (save.Players != null)
            {
                for (int i = 0; i < save.Players.Count && m._players.Count < 16; i++)
                {
                    CampaignPlayer p = save.Players[i];
                    if (p == null || string.IsNullOrEmpty(p.Id) || m.Find(p.Id) != null) continue;
                    int slot = Math.Max(0, p.Slot);
                    bool taken = false;
                    for (int k = 0; k < m._players.Count; k++) if (m._players[k].Slot == slot) taken = true;
                    if (taken || slot >= MaxSlots) { slot = m.LowestFreeSlot(); if (slot < 0) continue; } // a hand-edited or damaged save must never give two players one seat
                    m._players.Add(new CampaignPlayer { Id = p.Id, Slot = slot, Driver = false, Connected = false, Seen = ++m._seen });
                }
            }
            return m;
        }
    }

    /// <summary>
    /// Process-wide handoff that survives a scene load (the networking stack lives inside each level's scene, so a level change is a scene reload that reconnects
    /// everybody). Holds the host's model and what the next scene must do on start.
    /// </summary>
    public static class CampaignState
    {
        public enum Role { None, Host, Client, Server }

        public static CampaignModel Model = new CampaignModel();
        /// <summary>What the freshly loaded scene must auto-start (set right before the scene load; consumed by the session on start).</summary>
        public static Role Handoff;
        public static string HandoffAddress = "127.0.0.1";
        /// <summary>True when the scene was entered from a save: the host applies checkpoint, crate integrity and balance once.</summary>
        public static bool RestoreSaved;
        /// <summary>Title "Continue": the host that starts next loads the save instead of beginning a new campaign.</summary>
        public static bool ContinueRequested;
        /// <summary>True from the moment a level change/load begins until the new level is settled (hints stay quiet, the loading curtain is up).</summary>
        public static bool Transitioning;

        public static void Reset()
        {
            Model = new CampaignModel();
            Handoff = Role.None;
            RestoreSaved = false;
            ContinueRequested = false;
            Transitioning = false;
            HandoffAddress = "127.0.0.1";
        }

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Reset();
    }
}
