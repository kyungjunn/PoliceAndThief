using System.Collections.Generic;
using System.Linq;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CatchMe
{
    public partial class RoundController
    {
        public const string RandomMap = "random";
        public NetworkVariable<ulong> RoomLeader = new(ulong.MaxValue);
        public NetworkVariable<FixedString64Bytes> SelectedMapId = new(new FixedString64Bytes(RandomMap));
        public NetworkVariable<FixedString64Bytes> ResolvedMapId = new();
        public NetworkVariable<uint> LobbyRevision = new();
        readonly List<ulong> joinOrder = new();

        public MapData Map(string id) => System.Array.Find(config.maps, m => m && m.mapId == id);
        public string ArenaName => Map(ResolvedMapId.Value.ToString())?.sceneName ?? "";
        bool Eligible(MapData m) => m && m.Supports(config.capacity);
        bool InRandomPool(MapData m) => Eligible(m) && !m.manualSelectionOnly;
        bool ValidSelection(string id) => id == RandomMap ? config.maps.Any(InRandomPool) : Eligible(Map(id));

        void InitLobby()
        {
            joinOrder.Clear();
            RoomLeader.Value = ulong.MaxValue;
            foreach (ulong id in NetworkManager.ConnectedClientsIds) Joined(id);
            if (IsHost) Joined(NetworkManager.LocalClientId);
            SelectedMapId.Value = new FixedString64Bytes(RandomMap);
            ResolvedMapId.Value = default;
            NetworkManager.OnClientConnectedCallback += Joined;
        }

        void Joined(ulong id)
        {
            if (!joinOrder.Contains(id)) joinOrder.Add(id);
            if (RoomLeader.Value == ulong.MaxValue) AssignLeader(id);
        }

        void AssignLeader(ulong id)
        {
            foreach (var p in Roster())
                if (p.OwnerClientId == id || p.OwnerClientId == RoomLeader.Value) p.Ready.Value = false;
            RoomLeader.Value = id;
            LobbyRevision.Value++;
        }

        void RemoveLobbyMember(ulong id)
        {
            joinOrder.Remove(id);
            if (RoomLeader.Value == id) AssignLeader(joinOrder.Count > 0 ? joinOrder[0] : ulong.MaxValue);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void TransferLeaderRpc(ulong targetId, uint revision, RpcParams rpc = default)
        {
            if (State.Value != Phase.Waiting || revision != LobbyRevision.Value ||
                rpc.Receive.SenderClientId != RoomLeader.Value || targetId == RoomLeader.Value) return;
            if (!NetworkManager.ConnectedClients.TryGetValue(targetId, out var member) ||
                !member.PlayerObject || !member.PlayerObject.IsSpawned) return;
            AssignLeader(targetId);
        }

        public bool CanStart(ulong requester, ChasePlayer[] players) =>
            State.Value == Phase.Waiting && RoomLeader.Value == requester && players.Length == config.capacity &&
            players.Length >= 2 && players.Any(p => p.OwnerClientId == requester) &&
            players.All(p => p.OwnerClientId == requester || p.Ready.Value) && ValidSelection(SelectedMapId.Value.ToString());

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void SelectMapRpc(FixedString64Bytes choice, RpcParams rpc = default)
        {
            if (rpc.Receive.SenderClientId != RoomLeader.Value || State.Value != Phase.Waiting ||
                choice == SelectedMapId.Value || !ValidSelection(choice.ToString())) return;
            SelectedMapId.Value = choice;
            LobbyRevision.Value++;
            foreach (var p in Roster()) p.Ready.Value = false;
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void StartGameRpc(uint revision, RpcParams rpc = default)
        {
            if (revision != LobbyRevision.Value || !CanStart(rpc.Receive.SenderClientId, Roster())) return;
            var id = SelectedMapId.Value.ToString();
            var chosen = Map(id);
            if (id == RandomMap)
            {
                var candidates = config.maps.Where(InRandomPool).ToArray();
                chosen = candidates[Random.Range(0, candidates.Length)];
            }
            ResolvedMapId.Value = new FixedString64Bytes(chosen.mapId);
            State.Value = Phase.Loading;
            RoundId.Value++;
            mapRequested = loadComplete = loadFailed = false;
            if (NetworkManager.SceneManager.LoadScene(InGame.SceneName, LoadSceneMode.Additive) != SceneEventProgressStatus.Started)
                ReturnToLobby();
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void RematchRpc(RpcParams rpc = default)
        {
            if (rpc.Receive.SenderClientId == RoomLeader.Value && State.Value == Phase.Finished) ReturnToLobby();
        }
    }
}
