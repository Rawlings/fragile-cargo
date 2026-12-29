using System;
using System.Threading.Tasks;
using Steamworks;
using Steamworks.Data;
using UnityEngine;

namespace FragileCargo.Networking
{
    /// <summary>
    /// Steam lobby plumbing (Phase 2): create a friends-only lobby for the session, join one by id or from a friend's invite, and report who is in it.
    /// The lobby only carries the host's Steam id as lobby data; the game connection itself is the FishyFacepunch transport (<c>SetClientAddress(hostSteamId)</c>).
    /// <b>Compiled but NOT verified</b>: it needs the Steam client running and a second Steam account on a second machine, neither of which exists in the
    /// development environment. It is not wired into any scene; add it deliberately. Steam must already be initialised (FishyFacepunch does that with the
    /// configured AppID, 480 in development), otherwise every call reports failure instead of throwing.
    /// </summary>
    public sealed class SteamLobbyService : MonoBehaviour
    {
        public const string HostKey = "fc.host";
        public const int MaxPlayers = 4;

        private Lobby _lobby;
        private bool _inLobby;
        private bool _subscribed;

        /// <summary>True once this machine is in a lobby (as host or guest).</summary>
        public bool InLobby => _inLobby;

        /// <summary>The Steam id of the lobby's host as published in lobby data, or 0 if unknown.</summary>
        public ulong HostSteamId { get; private set; }

        public int MemberCount => _inLobby ? _lobby.MemberCount : 0;

        /// <summary>Raised on the main thread when this machine has entered a lobby; the argument is the host's Steam id (the transport address to connect to).</summary>
        public event Action<ulong> Entered;

        /// <summary>Raised when a friend's invite or a "join game" request arrives.</summary>
        public event Action<ulong> InviteAccepted;

        private void OnEnable() => Subscribe();

        private void OnDisable()
        {
            Unsubscribe();
            Leave();
        }

        /// <summary>Host side: create a friends-only lobby and publish our Steam id in it. Returns false if Steam is not running or Steam refused.</summary>
        public async Task<bool> CreateAsync()
        {
            if (!SteamClient.IsValid)
            {
                Debug.LogWarning("[STEAM] lobby create skipped: Steam is not initialised");
                return false;
            }

            Lobby? created = await SteamMatchmaking.CreateLobbyAsync(MaxPlayers);
            if (!created.HasValue) return false;
            _lobby = created.Value;
            _lobby.SetFriendsOnly();
            _lobby.SetJoinable(true);
            _lobby.SetData(HostKey, SteamClient.SteamId.Value.ToString());
            Enter(SteamClient.SteamId.Value);
            return true;
        }

        /// <summary>Guest side: join a lobby by its id (from an invite or a friends list entry).</summary>
        public async Task<bool> JoinAsync(ulong lobbyId)
        {
            if (!SteamClient.IsValid)
            {
                Debug.LogWarning("[STEAM] lobby join skipped: Steam is not initialised");
                return false;
            }

            Lobby? joined = await SteamMatchmaking.JoinLobbyAsync(lobbyId);
            if (!joined.HasValue) return false;
            _lobby = joined.Value;
            ulong host = 0;
            ulong.TryParse(_lobby.GetData(HostKey), out host);
            if (host == 0) host = _lobby.Owner.Id.Value;
            Enter(host);
            return true;
        }

        public void Leave()
        {
            if (!_inLobby) return;
            _lobby.Leave();
            _inLobby = false;
            HostSteamId = 0;
        }

        private void Enter(ulong host)
        {
            _inLobby = true;
            HostSteamId = host;
            Entered?.Invoke(host);
        }

        private void Subscribe()
        {
            if (_subscribed || !SteamClient.IsValid) return;
            SteamFriends.OnGameLobbyJoinRequested += OnJoinRequested;
            _subscribed = true;
        }

        private void Unsubscribe()
        {
            if (!_subscribed) return;
            SteamFriends.OnGameLobbyJoinRequested -= OnJoinRequested;
            _subscribed = false;
        }

        private async void OnJoinRequested(Lobby lobby, SteamId friend)
        {
            InviteAccepted?.Invoke(lobby.Id.Value);
            await JoinAsync(lobby.Id.Value);
        }
    }
}
