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
        public NetworkVariable<RoomSettings> Settings = new();
        public string SelectedMapId => Settings.Value.MapId.ToString();
        public int PoliceCount => Settings.Value.PoliceCount;
        string notice;
        float noticeUntil;
        public string LobbyNotice => Time.unscaledTime < noticeUntil ? notice : "";
        public NetworkVariable<bool> Joining = new();
        public event System.Action<string> SettingsReply;
        SessionConnector connector;
        readonly HashSet<ulong> starters = new();
        int startingPolice;
        public NetworkVariable<FixedString64Bytes> ResolvedMapId = new();
        public NetworkVariable<uint> LobbyRevision = new();
        readonly List<ulong> joinOrder = new();

        public MapData Map(string id) => System.Array.Find(config.maps, m => m && m.mapId == id);
        public string ArenaName => Map(ResolvedMapId.Value.ToString())?.sceneName ?? "";
        bool InRandomPool(MapData map, int count) => map && !map.manualSelectionOnly && map.Supports(count);

        public bool ValidSelection(string id, int count)
        {
            count = Mathf.Max(config.minPlayers, count);
            return id == RandomMap ? config.maps.Any(m => InRandomPool(m, count)) :
                Map(id) is MapData map && map.Supports(count);
        }

        bool RosterComplete(ChasePlayer[] players) => !IsServer ||
            (connector.FullyJoined(players.Length) && joinOrder.Count == players.Length &&
             NetworkManager.ConnectedClientsIds.Count == players.Length &&
             players.All(p => joinOrder.Contains(p.OwnerClientId) &&
                NetworkManager.ConnectedClients.TryGetValue(p.OwnerClientId, out var client) &&
                client.PlayerObject == p.NetworkObject));

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void NoticeRpc(string reason)
        {
            notice = reason;
            noticeUntil = Time.unscaledTime + 6;
        }

        [Rpc(SendTo.SpecifiedInParams, InvokePermission = RpcInvokePermission.Server)]
        void ReplyRpc(string error, RpcParams rpc = default) => SettingsReply?.Invoke(error);

        void ResetReady()
        {
            foreach (var p in Roster()) p.Ready.Value = false;
        }

        void RecheckRoom(bool departed)
        {
            int count = joinOrder.Count;
            int limit = ClassicRules.Limit(count);
            if (departed && PoliceCount > limit)
            {
                Settings.Value = new RoomSettings(Settings.Value.MapId, limit);
                ResetReady();
                NoticeRpc($"인원이 줄어 경찰을 {limit}명으로 조정하고 준비를 해제했어요.");
            }
            else if (!ValidSelection(SelectedMapId, count))
            {
                ResetReady();
                NoticeRpc("현재 인원을 지원하는 맵을 다시 선택해 주세요.");
            }
            else if (departed && count < config.minPlayers) ResetReady();
        }

        void InitLobby()
        {
            connector = FindFirstObjectByType<SessionConnector>();
            joinOrder.Clear();
            starters.Clear();
            Joining.Value = false;
            Settings.Value = new RoomSettings(Application.isEditor || Debug.isDebugBuild ? "expanded_city" : RandomMap, 1);
            RoomLeader.Value = ulong.MaxValue;
            foreach (ulong id in NetworkManager.ConnectedClientsIds) Joined(id);
            if (IsHost) Joined(NetworkManager.LocalClientId);
            ResolvedMapId.Value = default;
            NetworkManager.OnClientConnectedCallback += Joined;
        }

        void Joined(ulong id)
        {
            if (joinOrder.Contains(id)) return;
            joinOrder.Add(id);
            LobbyRevision.Value++;
            if (State.Value == Phase.Waiting)
            {
                Joining.Value = !connector.FullyJoined(joinOrder.Count);
                RecheckRoom(false);
            }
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
            if (!joinOrder.Remove(id)) return;
            LobbyRevision.Value++;
            if (State.Value == Phase.Waiting) RecheckRoom(true);
            if (RoomLeader.Value == id) AssignLeader(joinOrder.Count > 0 ? joinOrder[0] : ulong.MaxValue);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void TransferLeaderRpc(ulong targetId, uint revision, RpcParams rpc = default)
        {
            if (State.Value != Phase.Waiting || revision != LobbyRevision.Value ||
                rpc.Receive.SenderClientId != RoomLeader.Value || targetId == RoomLeader.Value) return;
            if (!joinOrder.Contains(targetId) || !NetworkManager.ConnectedClients.TryGetValue(targetId, out var member) ||
                !member.PlayerObject || !member.PlayerObject.IsSpawned) return;
            AssignLeader(targetId);
        }

        public bool CanStart(ulong requester, ChasePlayer[] players) =>
            State.Value == Phase.Waiting && RoomLeader.Value == requester && ClassicRules.Valid(players.Length, PoliceCount) &&
            players.Length >= config.minPlayers && players.Length <= config.maxPlayers && !Joining.Value && RosterComplete(players) &&
            players.Any(p => p.OwnerClientId == requester) && players.All(p => p.OwnerClientId == requester || p.Ready.Value) &&
            ValidSelection(SelectedMapId, players.Length);

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void ApplyRoomSettingsRpc(FixedString64Bytes mapId, int policeCount, uint expectedRevision, RpcParams rpc = default)
        {
            ulong sender = rpc.Receive.SenderClientId;
            var next = new RoomSettings(mapId, policeCount);
            string error = "";
            if (State.Value != Phase.Waiting) error = "대기 중에만 설정할 수 있어요.";
            else if (sender != RoomLeader.Value) error = "방장만 설정할 수 있어요.";
            else if (expectedRevision != LobbyRevision.Value) error = "방이 변경됐어요. 최신 설정을 확인해 주세요.";
            else if (!ClassicRules.Valid(joinOrder.Count, policeCount, true)) error = "경찰 수를 확인해 주세요.";
            else if (!ValidSelection(mapId.ToString(), joinOrder.Count)) error = "선택한 맵을 사용할 수 없어요.";
            else if (!Settings.Value.Equals(next))
            {
                Settings.Value = next;
                LobbyRevision.Value++;
                ResetReady();
                NoticeRpc("방 설정이 변경되어 준비가 해제됐어요.");
            }
            ReplyRpc(error, RpcTarget.Single(sender, RpcTargetUse.Temp));
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void StartGameRpc(uint revision, RpcParams rpc = default)
        {
            if (revision != LobbyRevision.Value || !CanStart(rpc.Receive.SenderClientId, Roster())) return;
            starters.Clear();
            starters.UnionWith(joinOrder);
            startingPolice = PoliceCount;
            NoticeRpc("");
            var id = SelectedMapId;
            var chosen = Map(id);
            if (id == RandomMap)
            {
                var candidates = config.maps.Where(m => InRandomPool(m, starters.Count)).ToArray();
                chosen = candidates[Random.Range(0, candidates.Length)];
            }
            ResolvedMapId.Value = new FixedString64Bytes(chosen.mapId);
            State.Value = Phase.Loading;
            RoundId.Value++;
            mapRequested = loadComplete = loadFailed = false;
            if (NetworkManager.SceneManager.LoadScene(InGame.SceneName, LoadSceneMode.Additive) != SceneEventProgressStatus.Started)
                AbortStart("경기 화면을 불러오지 못했어요.");
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void RematchRpc(RpcParams rpc = default)
        {
            if (rpc.Receive.SenderClientId == RoomLeader.Value && State.Value == Phase.Finished) ReturnToLobby();
        }
    }
}
