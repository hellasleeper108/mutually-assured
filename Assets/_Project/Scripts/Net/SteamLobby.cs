#if MA_STEAM
using Steamworks;
using UnityEngine;

namespace MutuallyAssured
{
    /// <summary>
    /// Friends-only Steam lobby for invites. The host creates a lobby and stores its SteamID in
    /// lobby data; friends accept the invite from the Steam overlay or friends list (with the game
    /// already running), we enter the lobby, read the host's SteamID and connect FishySteamworks to it.
    /// Uses Spacewar (app id 480) until we have our own Steam app id: put 480 in steam_appid.txt.
    /// </summary>
    public class SteamLobby : MonoBehaviour
    {
        public static SteamLobby Instance { get; private set; }
        public bool Ready { get; private set; }

        private const string HostKey = "ma_host";
        private CSteamID _lobby;
        private bool _isHost;
        private Callback<LobbyCreated_t> _created;
        private Callback<GameLobbyJoinRequested_t> _joinRequested;
        private Callback<LobbyEnter_t> _entered;

        private void Awake()
        {
            Instance = this;
            try
            {
                Ready = SteamAPI.Init();
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[Steam] Init failed: " + e.Message);
                Ready = false;
            }
            if (!Ready)
            {
                Debug.LogWarning("[Steam] Not available. Is Steam running and steam_appid.txt next to the project/exe?");
                return;
            }
            _created = Callback<LobbyCreated_t>.Create(OnLobbyCreated);
            _joinRequested = Callback<GameLobbyJoinRequested_t>.Create(OnJoinRequested);
            _entered = Callback<LobbyEnter_t>.Create(OnLobbyEntered);
        }

        private void Update()
        {
            if (Ready) SteamAPI.RunCallbacks();
        }

        private void OnApplicationQuit()
        {
            if (!Ready) return;
            if (_lobby.IsValid()) SteamMatchmaking.LeaveLobby(_lobby);
            SteamAPI.Shutdown();
        }

        public void CreateLobby()
        {
            _isHost = true;
            SteamMatchmaking.CreateLobby(ELobbyType.k_ELobbyTypeFriendsOnly, 4);
        }

        public void OpenInviteOverlay()
        {
            if (Ready && _lobby.IsValid()) SteamFriends.ActivateGameOverlayInviteDialog(_lobby);
        }

        private void OnLobbyCreated(LobbyCreated_t cb)
        {
            if (cb.m_eResult != EResult.k_EResultOK)
            {
                Debug.LogWarning("[Steam] Lobby creation failed: " + cb.m_eResult);
                _isHost = false;
                return;
            }
            _lobby = new CSteamID(cb.m_ulSteamIDLobby);
            SteamMatchmaking.SetLobbyData(_lobby, HostKey, SteamUser.GetSteamID().ToString());
            NetBootstrap.Instance.StartSteamHost();
            OpenInviteOverlay();
        }

        private void OnJoinRequested(GameLobbyJoinRequested_t cb)
        {
            SteamMatchmaking.JoinLobby(cb.m_steamIDLobby);
        }

        private void OnLobbyEntered(LobbyEnter_t cb)
        {
            _lobby = new CSteamID(cb.m_ulSteamIDLobby);
            if (_isHost) return;
            string host = SteamMatchmaking.GetLobbyData(_lobby, HostKey);
            if (string.IsNullOrEmpty(host)) { Debug.LogWarning("[Steam] Lobby has no host id."); return; }
            NetBootstrap.Instance.StartSteamClient(host);
        }
    }
}
#endif
