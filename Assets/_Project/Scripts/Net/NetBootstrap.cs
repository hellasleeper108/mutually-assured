using System.Reflection;
using FishNet.Connection;
using FishNet.Managing;
using FishNet.Managing.Transporting;
using FishNet.Object;
using FishNet.Transporting;
using FishNet.Transporting.Tugboat;
using UnityEngine;

namespace MutuallyAssured
{
    /// <summary>
    /// Owns the connect flow. The scene holds an inactive NetworkManager object carrying Tugboat
    /// (direct IP / LAN). When you pick Host/Join we keep the transport you chose (adding
    /// FishySteamworks for Steam lobbies when MA_STEAM is defined), remove the other, and only
    /// then activate the NetworkManager, so its TransportManager picks the right one.
    /// The host spawns one GameState and one Player per connection.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public class NetBootstrap : MonoBehaviour
    {
        public static NetBootstrap Instance { get; private set; }

        [Tooltip("Inactive GameObject with NetworkManager + TransportManager + Tugboat.")]
        public GameObject NetworkManagerObject;
        public NetworkObject GameStatePrefab;
        public NetworkObject PlayerPrefab;

        public string Status { get; private set; } = "Pick Host or Join.";
        public bool IsHost => _nm != null && _nm.IsServerStarted;
        public bool IsConnected => _nm != null && _nm.IsClientStarted && _connected;
        public bool IsBusy => _starting && !_connected;

        private NetworkManager _nm;
        private bool _starting, _connected, _spawnedGameState;
        private enum Mode { None, Lan, Steam }
        private Mode _mode = Mode.None;

        private void Awake()
        {
            Instance = this;
            Application.runInBackground = true; // two windows on one PC keep simulating
            // Search the scene, not MapBuilder.Instance: the scene's MapBuilder may not have run Awake yet.
            if (FindAnyObjectByType<MapBuilder>() == null) new GameObject("Sunnyvale Circle").AddComponent<MapBuilder>();
            if (FindAnyObjectByType<Hud>() == null) gameObject.AddComponent<Hud>();
#if MA_STEAM
            if (FindAnyObjectByType<SteamLobby>() == null) gameObject.AddComponent<SteamLobby>();
#endif
#if MA_VIVOX
            gameObject.AddComponent<VoiceUpdater>();
#endif
        }

        // ------------------------------------------------------------------ menu actions

        public void HostLan()
        {
            if (!Activate(Mode.Lan)) return;
            Status = "Hosting on port 7770...";
            _starting = true;
            _nm.ServerManager.StartConnection();
            _nm.ClientManager.StartConnection();
        }

        public void JoinLan(string address)
        {
            if (!Activate(Mode.Lan)) return;
            Status = $"Joining {address}...";
            _starting = true;
            _nm.TransportManager.Transport.SetClientAddress(string.IsNullOrWhiteSpace(address) ? "127.0.0.1" : address.Trim());
            _nm.ClientManager.StartConnection();
        }

#if MA_STEAM
        public void HostSteam()
        {
            SteamLobby lobby = SteamLobby.Instance;
            if (lobby == null || !lobby.Ready) { Status = "Steam isn't running (or steam_appid.txt is missing)."; return; }
            Status = "Creating Steam lobby...";
            _starting = true;
            lobby.CreateLobby(); // calls StartSteamHost() once the lobby exists
        }

        public void StartSteamHost()
        {
            if (!Activate(Mode.Steam)) return;
            Status = "Hosting over Steam...";
            _nm.ServerManager.StartConnection();
            _nm.ClientManager.StartConnection();
        }

        /// <summary>Called when we enter a friend's lobby from a Steam invite.</summary>
        public void StartSteamClient(string hostSteamId)
        {
            if (!Activate(Mode.Steam)) return;
            Status = "Joining friend over Steam...";
            _starting = true;
            _nm.TransportManager.Transport.SetClientAddress(hostSteamId);
            _nm.ClientManager.StartConnection();
        }

        public void InviteSteamFriends() => SteamLobby.Instance?.OpenInviteOverlay();
#endif

        // ------------------------------------------------------------------ transport selection

        private bool Activate(Mode mode)
        {
            if (_nm != null)
            {
                if (_mode == mode) return true;
                Status = "Restart the game to switch between LAN and Steam.";
                return false;
            }
            if (NetworkManagerObject == null)
            {
                Status = "No NetworkManager in the scene. Run Mutually Assured > Set Up Project.";
                return false;
            }

            GameObject go = NetworkManagerObject;
            Transport chosen;
            if (mode == Mode.Steam)
            {
#if MA_STEAM
                Tugboat tug = go.GetComponent<Tugboat>();
                if (tug != null) DestroyImmediate(tug);
                chosen = go.GetComponent<FishySteamworks.FishySteamworks>();
                if (chosen == null) chosen = go.AddComponent<FishySteamworks.FishySteamworks>();
#else
                Status = "Steam support is off (add MA_STEAM, see README).";
                return false;
#endif
            }
            else
            {
                chosen = go.GetComponent<Tugboat>();
                if (chosen == null) chosen = go.AddComponent<Tugboat>();
                foreach (Transport t in go.GetComponents<Transport>())
                    if (t != chosen) DestroyImmediate(t);
            }

            TransportManager tm = go.GetComponent<TransportManager>();
            if (tm != null) AssignTransport(tm, chosen);

            go.SetActive(true);
            _nm = go.GetComponent<NetworkManager>();
            _mode = mode;
            if (tm == null) AssignTransport(_nm.TransportManager, chosen);

            _nm.ServerManager.OnServerConnectionState += OnServerState;
            _nm.ClientManager.OnClientConnectionState += OnClientState;
            _nm.SceneManager.OnClientLoadedStartScenes += OnClientLoadedStartScenes;
            return true;
        }

        /// <summary>TransportManager.Transport is a serialized field; set it so the chosen one is used.</summary>
        private static void AssignTransport(TransportManager tm, Transport chosen)
        {
            if (tm == null || chosen == null) return;
            const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
            FieldInfo f = typeof(TransportManager).GetField("Transport", flags) ?? typeof(TransportManager).GetField("_transport", flags);
            if (f != null && typeof(Transport).IsAssignableFrom(f.FieldType)) { f.SetValue(tm, chosen); return; }
            PropertyInfo p = typeof(TransportManager).GetProperty("Transport", flags);
            if (p != null && p.CanWrite) p.SetValue(tm, chosen);
        }

        // ------------------------------------------------------------------ network events

        private void OnServerState(ServerConnectionStateArgs args)
        {
            if (args.ConnectionState == LocalConnectionState.Started && !_spawnedGameState)
            {
                _spawnedGameState = true;
                NetworkObject gs = Instantiate(GameStatePrefab);
                _nm.ServerManager.Spawn(gs);
            }
            if (args.ConnectionState == LocalConnectionState.Stopped)
            {
                _spawnedGameState = false;
            }
        }

        private void OnClientState(ClientConnectionStateArgs args)
        {
            switch (args.ConnectionState)
            {
                case LocalConnectionState.Started:
                    _connected = true;
                    _starting = false;
                    Status = "Connected.";
                    NetClock.Reset();
                    break;
                case LocalConnectionState.Stopped:
                    bool wasConnected = _connected;
                    _connected = false;
                    _starting = false;
                    Status = wasConnected ? "Disconnected from the host." : "Couldn't connect. Check the address, and that the host allowed the game through Windows Firewall.";
                    Cursor.lockState = CursorLockMode.None;
                    Cursor.visible = true;
                    break;
            }
        }

        private void OnClientLoadedStartScenes(NetworkConnection conn, bool asServer)
        {
            if (!asServer) return;
            NetworkObject player = Instantiate(PlayerPrefab);
            _nm.ServerManager.Spawn(player, conn);
        }

        private void OnDestroy()
        {
            if (_nm == null) return;
            _nm.ServerManager.OnServerConnectionState -= OnServerState;
            _nm.ClientManager.OnClientConnectionState -= OnClientState;
            _nm.SceneManager.OnClientLoadedStartScenes -= OnClientLoadedStartScenes;
        }
    }
}
