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
        const byte ProtocolVersion = 21;
        public NetworkManager manager;
        public RoundController round;
        public string Notice { get; private set; }
        readonly HashSet<ulong> seats = new();
        bool leaving;

        void Start()
        {
            Application.runInBackground = true;
            manager.ConnectionApprovalCallback = Approve;
            manager.OnClientDisconnectCallback += Disconnected;
            manager.OnClientStopped += Stopped;
        }

        void Approve(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse reply)
        {
            string reason = "";
            if (request.Payload.Length != 1 || request.Payload[0] != ProtocolVersion) reason = "Incompatible game version.";
            else if (round.State.Value != Phase.Waiting) reason = "Round in progress.";
            else if (seats.Count >= round.config.capacity) reason = "Room is full.";
            reply.Reason = reason;
            reply.Approved = reason.Length == 0;
            reply.CreatePlayerObject = reply.Approved;
            if (reply.Approved)
            {
                seats.Add(request.ClientNetworkId);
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
            manager.NetworkConfig.ConnectionData = new byte[] { ProtocolVersion };
            var transport = manager.GetComponent<UnityTransport>();
            transport.SetConnectionData(ip.ToString(), transport.ConnectionData.Port, "0.0.0.0");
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
            seats.Remove(id);
            if (!manager.IsServer && !string.IsNullOrEmpty(manager.DisconnectReason)) Notice = manager.DisconnectReason;
        }

        void Stopped(bool wasHost)
        {
            if (leaving || wasHost) Notice = "Room closed.";
            else if (!string.IsNullOrEmpty(manager.DisconnectReason)) Notice = manager.DisconnectReason;
            else Notice = "Host disconnected or unreachable.";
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
            manager.OnClientDisconnectCallback -= Disconnected;
            manager.OnClientStopped -= Stopped;
            manager.ConnectionApprovalCallback = null;
        }
    }
}
