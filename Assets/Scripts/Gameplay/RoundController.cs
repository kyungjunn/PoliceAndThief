using System.Collections.Generic;
using System.Linq;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CatchMe
{
    public partial class RoundController : NetworkBehaviour
    {
        public RoundConfig config;
        public ChasePlayer policePrefab, thiefPrefab;
        public NetworkVariable<Phase> State = new();
        public NetworkVariable<bool> HasPrisoner = new();
        public NetworkVariable<int> RoundId = new(), TotalArrests = new(), TotalDeposits = new(), TotalRescues = new();
        public NetworkVariable<Outcome> Result = new();
        public NetworkVariable<double> Deadline = new();
        readonly Dictionary<ulong, int> policeTurns = new();
        readonly Queue<ChasePlayer> jail = new();
        readonly HashSet<ulong> lastPolice = new(), selectedPolice = new();
        readonly List<(ChasePlayer officer, byte action)> actions = new();
        readonly Dictionary<ChasePlayer, (ChasePlayer officer, float distance)> arrests = new();
        bool mapRequested, loadComplete, loadFailed, unloading, unloadStarted;
        ClassicArena arena;

        public ChasePlayer[] Roster() => FindObjectsByType<ChasePlayer>(FindObjectsSortMode.None)
            .Where(p => p.IsSpawned).OrderBy(p => p.OwnerClientId).ToArray();

        public bool CanRequestRescue(Vector3 position) => State.Value == Phase.Playing &&
            HasPrisoner.Value && arena && arena.IsNearPoint(position, Security.Value == GatePhase.Open, config.rescueRange);

        public override void OnNetworkSpawn()
        {
            noticeUntil = 0;
            if (!IsServer) return;
            State.Value = Phase.Waiting;
            Result.Value = Outcome.None;
            RoundId.Value = 0;
            escorts.Clear();
            lastPolice.Clear();
            selectedPolice.Clear();
            jail.Clear();
            TotalArrests.Value = TotalDeposits.Value = TotalRescues.Value = 0;
            HasPrisoner.Value = false;
            InitLobby();
            policeTurns.Clear();
            loadComplete = loadFailed = unloading = unloadStarted = false;
            NetworkManager.NetworkTickSystem.Tick += Tick;
            NetworkManager.SceneManager.OnLoadEventCompleted += Loaded;
            NetworkManager.SceneManager.OnUnloadEventCompleted += Unloaded;
            NetworkManager.OnClientDisconnectCallback += Disconnected;
        }

        public override void OnNetworkDespawn()
        {
            if (NetworkManager?.NetworkTickSystem != null) NetworkManager.NetworkTickSystem.Tick -= Tick;
            if (NetworkManager?.SceneManager != null)
            {
                NetworkManager.SceneManager.OnLoadEventCompleted -= Loaded;
                NetworkManager.SceneManager.OnUnloadEventCompleted -= Unloaded;
            }
            if (NetworkManager)
            {
                NetworkManager.OnClientConnectedCallback -= Joined;
                NetworkManager.OnClientDisconnectCallback -= Disconnected;
            }
        }

        void Loaded(string name, LoadSceneMode mode, List<ulong> complete, List<ulong> timedOut)
        {
            if (unloading || State.Value != Phase.Loading || name != (mapRequested ? ArenaName : InGame.SceneName)) return;
            loadComplete = true;
            loadFailed |= timedOut.Count != 0 || complete.Count != starters.Count || !starters.SetEquals(complete);
        }

        void Disconnected(ulong id)
        {
            RemoveLobbyMember(id);
            policeTurns.Remove(id);
            DisconnectEscort(id);
            if (arena)
                foreach (var target in arena.Targets)
                    if (target is NoiseBeacon beacon && beacon.IsSpawned) beacon.Disconnected(id);
            if (starters.Contains(id) && State.Value is Phase.Loading or Phase.Preparing)
                loadFailed = true;
        }

        void Tick()
        {
            var players = Roster();
            double now = NetworkManager.ServerTime.FixedTime;
            switch (State.Value)
            {
                case Phase.Waiting:
                    Joining.Value = !connector.FullyJoined(joinOrder.Count) || players.Length != joinOrder.Count;
                    for (int i = 0; i < players.Length; i++)
                    {
                        var slot = LobbyPosition((ulong)i);
                        if ((players[i].transform.position - slot).sqrMagnitude > .001f)
                            players[i].Relocate(slot);
                    }
                    break;
                case Phase.Loading:
                    if (unloading)
                    {
                        if (!unloadStarted) TryUnload();
                        break;
                    }
                    if (!loadComplete) break;
                    if (!StartIntact(players)) { AbortStart("입장 인원이 변경됐거나 로딩 시간이 초과됐어요."); break; }
                    if (!mapRequested)
                    {
                        loadComplete = false;
                        mapRequested = true;
                        var game = FindFirstObjectByType<InGame>();
                        if (!game || game.LoadMap(NetworkManager, Map(ResolvedMapId.Value.ToString())) != SceneEventProgressStatus.Started)
                            AbortStart("맵을 불러오지 못했어요.");
                        break;
                    }
                    Prepare(players, now);
                    break;
                case Phase.Preparing:
                    if (!StartIntact(players)) { AbortStart("준비 중 참가자가 나갔어요."); break; }
                    if (now >= Deadline.Value)
                    {
                        State.Value = Phase.Playing;
                        Deadline.Value = now + config.matchSeconds;
                        lastPolice.Clear();
                        foreach (var id in selectedPolice)
                        {
                            policeTurns[id]++;
                            lastPolice.Add(id);
                        }
                    }
                    Simulate(players, now);
                    break;
                case Phase.Playing:
                    if (!players.Any(p => p.Police.Value)) Finish(Outcome.PoliceLeft);
                    else if (players.All(p => p.Police.Value || p.Captured.Value)) Finish(Outcome.AllThievesCaughtOrLeft);
                    else if (now >= Deadline.Value) Finish(Outcome.TimeExpired);
                    else Simulate(players, now);
                    break;
            }
        }

        bool StartIntact(ChasePlayer[] players) => !loadFailed && players.Length == starters.Count &&
            starters.SetEquals(NetworkManager.ConnectedClientsIds) && starters.SetEquals(players.Select(p => p.OwnerClientId));

        void AbortStart(string reason)
        {
            NoticeRpc(reason);
            ReturnToLobby();
        }

        void Prepare(ChasePlayer[] players, double now)
        {
            arena = FindFirstObjectByType<ClassicArena>();
            string error = arena ? arena.SpawnError(startingPolice, players.Length - startingPolice) : "맵 정보를 찾지 못했어요.";
            if (error != null) { AbortStart(error); return; }
            arena.PrepareRoutes();
            ResetInteractions();
            hacking = arena.terminals.Select(_ => new RescueTerminal.Hold()).ToArray();
            ResetSecurity();
            foreach (var p in players) policeTurns.TryAdd(p.OwnerClientId, 0);
            selectedPolice.Clear();
            selectedPolice.UnionWith(starters.OrderBy(id => policeTurns[id]).ThenBy(id => lastPolice.Contains(id))
                .ThenBy(_ => Random.value).Take(startingPolice));
            int thief = 0, officer = 0;
            foreach (var p in players)
            {
                bool isPolice = selectedPolice.Contains(p.OwnerClientId);
                var start = isPolice ? arena.policeSpawns[officer++].position : arena.thiefSpawns[thief++].position;
                var avatar = ReplacePlayer(p, isPolice ? policePrefab : thiefPrefab, start);
                avatar.ResetRound(isPolice, start, config);
            }
            jail.Clear();
            HasPrisoner.Value = false;
            Result.Value = Outcome.None;
            TotalArrests.Value = TotalDeposits.Value = TotalRescues.Value = 0;
            Deadline.Value = now + config.preparationSeconds;
            State.Value = Phase.Preparing;
        }

        ChasePlayer ReplacePlayer(ChasePlayer previous, ChasePlayer prefab, Vector3 position)
        {
            ulong owner = previous.OwnerClientId;
            int costume = previous.GetComponent<PlayerWardrobe>().Selection.Value;
            var avatar = Instantiate(prefab, position, Quaternion.identity);
            SceneManager.MoveGameObjectToScene(avatar.gameObject, gameObject.scene);
            previous.NetworkObject.Despawn();
            avatar.NetworkObject.SpawnAsPlayerObject(owner);
            avatar.GetComponent<PlayerWardrobe>().Selection.Value = costume;
            return avatar;
        }

        void Simulate(ChasePlayer[] players, double now)
        {
            bool playing = State.Value == Phase.Playing;
            if (playing)
            {
                foreach (var target in arena.Targets) target.Advance(players, now);
                Physics.SyncTransforms();
            }
            actions.Clear();
            foreach (var player in players)
            {
                byte requested = player.Step(now, 1f / NetworkManager.NetworkConfig.TickRate, config, arena, playing);
                if (requested != 0) actions.Add((player, requested));
            }
            if (!playing) return;
            Physics.SyncTransforms();
            ResolvePoliceActions(players, now);
            UpdateEscort(players, now);
            UpdateRescue(players, now);
            ResolveInteractions(players, now);
            Physics.SyncTransforms();
            if (players.All(p => p.Police.Value || p.Captured.Value)) Finish(Outcome.AllThievesCaughtOrLeft);
        }

        // Roster is ordered by owner ID. Reserve cells in that order and defer all
        // attachments until every arrest has chosen its target from the same snapshot.
        void ResolvePoliceActions(ChasePlayer[] players, double now)
        {
            arrests.Clear();
            foreach (var (officer, action) in actions)
            {
                if ((action & ChasePlayer.Deposit) != 0 && DepositPrisoner(officer, players, now)) continue;
                if ((action & ChasePlayer.Arrest) != 0) RequestArrest(officer, players, now);
            }
            foreach (var entry in arrests) Arrest(entry.Value.officer, entry.Key, now);
            arrests.Clear();
            actions.Clear();
        }

        // Use the room setting for the entire match, including after a disconnect.
        public float ArrestCooldown => config.ArrestCooldownFor(PoliceCount);

        void RequestArrest(ChasePlayer officer, ChasePlayer[] players, double now)
        {
            officer.SkillReady.Value = now + ArrestCooldown;
            float closest = float.PositiveInfinity;
            ChasePlayer target = null;
            foreach (var p in players)
            {
                if (p.Police.Value || p.Captured.Value || p.Dragged.Value) continue;
                Vector3 offset = p.transform.position - officer.transform.position;
                float distance = offset.magnitude;
                offset.y = 0;
                if (distance >= closest || distance > config.arrestRange ||
                    Vector3.Angle(officer.transform.forward, offset) > config.arrestHalfAngle ||
                    !ClassicArena.Visible(officer.transform.position + Vector3.up, p.transform.position + Vector3.up * (p.Crouched.Value ? .48f : 1))) continue;
                closest = distance;
                target = p;
            }
            if (!target) return;
            if (!arrests.TryGetValue(target, out var best) || closest < best.distance ||
                (closest == best.distance && officer.OwnerClientId < best.officer.OwnerClientId))
                arrests[target] = (officer, closest);
        }

        void Arrest(ChasePlayer officer, ChasePlayer target, double now)
        {
            if (target.BoostUntil.Value > 0)
                Debug.Log($"[Classic] round={RoundId.Value} recapture={target.OwnerClientId} after={now-target.BoostUntil.Value+config.boostSeconds:F2}");
            target.BoostUntil.Value = 0;
            target.HelpNoticeUntil.Value = 0;
            if (target.Spot) target.LeaveSpot(now);
            AttachPrisoner(officer, target, now);
            officer.Arrests.Value++;
            TotalArrests.Value++;
        }

        void Finish(Outcome outcome)
        {
            ResetInteractions();
            ClearEscort();
            foreach (var p in jail)
                if (p && p.IsSpawned && p.Captured.Value)
                    Debug.Log($"[Classic] round={RoundId.Value} unrescued={p.OwnerClientId} wait={NetworkManager.ServerTime.FixedTime-p.JailedAt:F2}");
            jail.Clear();
            Result.Value = outcome;
            State.Value = Phase.Finished;
            HasPrisoner.Value = false;
            ResetSecurity();
            arena.Station.ApplyGates(0, 0);
            Debug.Log($"[Classic] Round {RoundId.Value} ended: {outcome}.");
        }

        public static Vector3 LobbyPosition(ulong owner) => new Vector3(-(float)owner * 1.65f, 0, -65);

        public void ReturnToLobby()
        {
            if (!IsServer || unloading) return;
            ResetInteractions();
            ClearEscort();
            jail.Clear();
            ResetSecurity();
            HasPrisoner.Value = false;
            var previous = State.Value;
            unloading = true;
            unloadStarted = false;
            State.Value = Phase.Loading;
            LobbyRevision.Value++;
            foreach (var p in Roster())
            {
                if (previous == Phase.Finished || previous == Phase.Preparing)
                    ReplacePlayer(p, NetworkManager.NetworkConfig.PlayerPrefab.GetComponent<ChasePlayer>(), LobbyPosition(p.OwnerClientId));
                else p.Ready.Value = false;
            }
        }

        void TryUnload()
        {
            var scene = SceneManager.GetSceneByName(ArenaName);
            if (!scene.isLoaded) scene = SceneManager.GetSceneByName(InGame.SceneName);
            if (!scene.isLoaded) { FinishReturn(); return; }
            unloadStarted = NetworkManager.SceneManager.UnloadScene(scene) == SceneEventProgressStatus.Started;
        }

        void Unloaded(string name, LoadSceneMode mode, List<ulong> complete, List<ulong> timedOut)
        {
            if (unloading && (name == ArenaName || name == InGame.SceneName)) unloadStarted = false;
        }

        void FinishReturn()
        {
            unloading = unloadStarted = false;
            starters.Clear();
            selectedPolice.Clear();
            arena = null;
            hacking = System.Array.Empty<RescueTerminal.Hold>();
            Result.Value = Outcome.None;
            TotalArrests.Value = TotalDeposits.Value = TotalRescues.Value = 0;
            Deadline.Value = 0;
            LobbyRevision.Value++;
            RecheckRoom(true);
            ResolvedMapId.Value = default;
            State.Value = Phase.Waiting;
        }
    }
}
