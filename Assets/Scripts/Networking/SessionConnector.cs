using System.Collections.Generic;
using System.Net;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CatchMe
{
    public class SessionConnector : MonoBehaviour
    {
        const byte ProtocolVersion = 27;
        public NetworkManager manager;
        public RoundController round;
        public string Notice { get; private set; }
        readonly HashSet<ulong> seats = new();
        readonly Dictionary<ulong, float> pending = new();
        bool leaving;

        public bool FullyJoined(int count) => seats.Count == count && pending.Count == 0 && manager.PendingClients.Count == 0;

        void Connected(ulong id) => pending.Remove(id);

        void Update()
        {
            if (!manager.IsServer || pending.Count == 0) return;
            foreach (var pair in pending)
            {
                if (Time.realtimeSinceStartup < pair.Value) continue;
                pending.Remove(pair.Key);
                seats.Remove(pair.Key);
                if (manager.ConnectedClients.ContainsKey(pair.Key))
                    manager.DisconnectClient(pair.Key, "입장 시간이 초과됐어요");
                break;
            }
        }

        void Start()
        {
            Application.runInBackground = true;
            manager.ConnectionApprovalCallback = Approve;
            manager.OnClientConnectedCallback += Connected;
            manager.OnClientDisconnectCallback += Disconnected;
            manager.OnClientStopped += Stopped;
        }

        void Approve(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse reply)
        {
            string reason = "";
            if (request.Payload.Length != 1 || request.Payload[0] != ProtocolVersion) reason = "Incompatible game version.";
            else if (round.State.Value != Phase.Waiting) reason = "경기가 진행 중이에요";
            else if (seats.Count >= round.config.maxPlayers) reason = "방이 가득 찼어요";
            reply.Reason = reason;
            reply.Approved = reason.Length == 0;
            reply.CreatePlayerObject = reply.Approved;
            if (reply.Approved)
            {
                seats.Add(request.ClientNetworkId);
                if (request.ClientNetworkId != NetworkManager.ServerClientId)
                    pending[request.ClientNetworkId] = Time.realtimeSinceStartup + manager.NetworkConfig.LoadSceneTimeOut;
                reply.Position = RoundController.LobbyPosition(request.ClientNetworkId);
            }
        }

        public void Connect(bool host, string address)
        {
            if (manager.IsListening || manager.ShutdownInProgress) return;
            if (!IPAddress.TryParse(address, out var ip) || ip.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork)
            {
                Notice = "Enter an IPv4 address.";
                return;
            }
            leaving = false;
            seats.Clear();
            pending.Clear();
            if (host) seats.Add(NetworkManager.ServerClientId);
            manager.NetworkConfig.ConnectionData = new byte[] { ProtocolVersion };
            var transport = manager.GetComponent<UnityTransport>();
#if CLASSIC_ROOM_QA
            transport.SetConnectionData(ip.ToString(), transport.ConnectionData.Port, "127.0.0.1");
#else
            transport.SetConnectionData(ip.ToString(), transport.ConnectionData.Port, "0.0.0.0");
#endif
            Notice = host ? "Opening room..." : "Connecting...";
            if (!(host ? manager.StartHost() : manager.StartClient())) Notice = "Could not start transport.";
        }

        public void Leave()
        {
            leaving = true;
            manager.Shutdown();
        }

        void Disconnected(ulong id)
        {
            pending.Remove(id);
            seats.Remove(id);
            if (!manager.IsServer && !string.IsNullOrEmpty(manager.DisconnectReason)) Notice = manager.DisconnectReason;
        }

        void Stopped(bool wasHost)
        {
            if (leaving || wasHost) Notice = "Room closed.";
            else if (!string.IsNullOrEmpty(manager.DisconnectReason)) Notice = manager.DisconnectReason;
            else Notice = "호스트와 연결이 끊겼어요";
            Debug.Log($"[Classic] {(wasHost ? "Host" : "Client")} session stopped: {Notice}");
            var game = SceneManager.GetSceneByName(InGame.SceneName);
            if (game.isLoaded) SceneManager.UnloadSceneAsync(game);
            foreach (var map in round.config.maps)
            {
                if (!map) continue;
                var scene = SceneManager.GetSceneByName(map.sceneName);
                if (scene.isLoaded) SceneManager.UnloadSceneAsync(scene);
            }
            Cursor.lockState = CursorLockMode.None;
        }

        void OnApplicationQuit()
        {
            if (manager.IsListening)
                Debug.Log($"[Classic] {(Application.isEditor ? "Editor Play Mode exiting" : "Player exiting")} with a room open.");
        }

        void OnDestroy()
        {
            if (!manager) return;
            manager.OnClientConnectedCallback -= Connected;
            manager.OnClientDisconnectCallback -= Disconnected;
            manager.OnClientStopped -= Stopped;
            manager.ConnectionApprovalCallback = null;
        }
    }
}
