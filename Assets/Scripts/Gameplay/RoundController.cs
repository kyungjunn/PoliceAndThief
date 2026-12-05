using System.Collections.Generic;
using System.Linq;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CatchMe
{
    public class RoundController : NetworkBehaviour
    {
        public const string ArenaName = "Classic_Blockout";
        public RoundConfig config;
        public ChasePlayer policePrefab, thiefPrefab;
        public NetworkVariable<Phase> State = new();
        public NetworkVariable<bool> HasPrisoner = new();
        public NetworkVariable<int> RoundId = new(), TotalArrests = new(), TotalRescues = new();
        public NetworkVariable<Outcome> Result = new();
        public NetworkVariable<double> Deadline = new();
        readonly Dictionary<ulong, int> policeTurns = new();
        readonly Queue<ChasePlayer> jail = new();
        ulong lastPolice;
        bool loadComplete, loadFailed, unloading;
        ClassicArena arena;
        ChasePlayer carrier, dragged;
        RescueTerminal[] terminals;

        public ChasePlayer[] Roster() => FindObjectsByType<ChasePlayer>(FindObjectsSortMode.None)
            .Where(p => p.IsSpawned).OrderBy(p => p.OwnerClientId).ToArray();

        public bool CanRequestRescue(Vector3 position) => State.Value == Phase.Playing &&
            HasPrisoner.Value && arena && arena.IsNearRescueTerminal(position, config.rescueRange);

        public override void OnNetworkSpawn()
        {
            if (!IsServer) return;
            State.Value = Phase.Waiting;
            Result.Value = Outcome.None;
            RoundId.Value = 0;
            carrier = dragged = null;
            HasPrisoner.Value = false;
            policeTurns.Clear();
            loadComplete = loadFailed = unloading = false;
            NetworkManager.NetworkTickSystem.Tick += Tick;
            NetworkManager.SceneManager.OnLoadEventCompleted += Loaded;
            NetworkManager.OnClientDisconnectCallback += Disconnected;
        }

        public override void OnNetworkDespawn()
        {
            if (NetworkManager?.NetworkTickSystem != null) NetworkManager.NetworkTickSystem.Tick -= Tick;
            if (NetworkManager?.SceneManager != null) NetworkManager.SceneManager.OnLoadEventCompleted -= Loaded;
            if (NetworkManager) NetworkManager.OnClientDisconnectCallback -= Disconnected;
        }

        void Loaded(string name, LoadSceneMode mode, List<ulong> complete, List<ulong> timedOut)
        {
            if (name != ArenaName) return;
            loadComplete = true;
            loadFailed |= timedOut.Count != 0 || complete.Count != config.capacity;
        }

        void Disconnected(ulong id)
        {
            policeTurns.Remove(id);
            if ((carrier && carrier.OwnerClientId == id) || (dragged && dragged.OwnerClientId == id))
                ClearEscort();
            if (State.Value == Phase.Loading) loadFailed = true;
            if (State.Value == Phase.Preparing) ReturnToLobby();
        }

        void Tick()
        {
            var players = Roster();
            double now = NetworkManager.ServerTime.FixedTime;
            switch (State.Value)
            {
                case Phase.Waiting:
                    for (int i = 0; i < players.Length; i++)
                    {
                        var slot = LobbyPosition((ulong)i);
                        if ((players[i].transform.position - slot).sqrMagnitude > .001f)
                            players[i].Relocate(slot);
                    }
                    if (players.Length == config.capacity && players.All(p => p.Ready.Value))
                    {
                        State.Value = Phase.Loading;
                        RoundId.Value++;
                        loadComplete = loadFailed = false;
                        if (NetworkManager.SceneManager.LoadScene(ArenaName, LoadSceneMode.Additive) != SceneEventProgressStatus.Started)
                            ReturnToLobby();
                    }
                    break;
                case Phase.Loading:
                    if (unloading)
                    {
                        if (!SceneManager.GetSceneByName(ArenaName).isLoaded)
                        {
                            unloading = false;
                            State.Value = Phase.Waiting;
                        }
                        break;
                    }
                    if (!loadComplete) break;
                    if (loadFailed || players.Length != config.capacity) { ReturnToLobby(); break; }
                    Prepare(players, now);
                    break;
                case Phase.Preparing:
                    if (players.Length != config.capacity) { ReturnToLobby(); break; }
                    if (now >= Deadline.Value)
                    {
                        State.Value = Phase.Playing;
                        Deadline.Value = now + config.matchSeconds;
                        policeTurns[lastPolice]++;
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

        void Prepare(ChasePlayer[] players, double now)
        {
            arena = FindFirstObjectByType<ClassicArena>();
            terminals = arena.terminals.Select(t => t.GetComponent<RescueTerminal>()).ToArray();
            foreach (var p in players) policeTurns.TryAdd(p.OwnerClientId, 0);
            var police = policeTurns.Values.All(n => n == 0) ? players[Random.Range(0, players.Length)] :
                players.OrderBy(p => policeTurns[p.OwnerClientId]).ThenBy(p => p.OwnerClientId <= lastPolice).First();
            lastPolice = police.OwnerClientId;
            int thief = 0;
            foreach (var p in players)
            {
                bool isPolice = p == police;
                var start = isPolice ? arena.policeSpawn.position : arena.thiefSpawns[thief++].position;
                var avatar = ReplacePlayer(p, isPolice ? policePrefab : thiefPrefab, start);
                avatar.ResetRound(isPolice, start, config);
            }
            jail.Clear();
            HasPrisoner.Value = false;
            Result.Value = Outcome.None;
            TotalArrests.Value = TotalRescues.Value = 0;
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
            ChasePlayer officer = null;
            byte action = 0;
            foreach (var player in players)
            {
                byte requested = player.Step(now, 1f / NetworkManager.NetworkConfig.TickRate, config, arena, playing);
                if (requested == 0) continue;
                officer = player;
                action = requested;
            }
            if (!playing) return;
            Physics.SyncTransforms();
            if ((carrier && (!dragged || !dragged.IsSpawned)) || (dragged && (!carrier || !carrier.IsSpawned)))
                ClearEscort();
            if (carrier && dragged)
            {
                FollowOfficer();
                if (officer == carrier && (action & ChasePlayer.Deposit) != 0 &&
                    arena.CanDeposit(carrier.transform.position, config.jailIntakeRange))
                    DepositPrisoner();
            }
            else if (officer && (action & ChasePlayer.Arrest) != 0)
                TryArrest(officer, players, now);
            UpdateRescue(players, now);
            if (players.All(p => p.Police.Value || p.Captured.Value)) Finish(Outcome.AllThievesCaughtOrLeft);
        }

        void UpdateRescue(ChasePlayer[] players, double now)
        {
            foreach (var terminal in terminals)
            {
                double before = terminal.ReadyAt.Value;
                terminal.Step(players, jail, arena, now, config);
                if (terminal.ReadyAt.Value > before) TotalRescues.Value++;
            }
            HasPrisoner.Value = jail.Count > 0;
            foreach (var player in players)
            {
                if (!HasPrisoner.Value) player.ClearRescueInput();
                var status = RescueTerminal.Status.None;
                if (player.WantsRescue)
                {
                    RescueTerminal nearest = null;
                    float closest = float.PositiveInfinity;
                    foreach (var terminal in terminals)
                    {
                        float distance = terminal.DistanceFrom(player);
                        if (distance >= closest) continue;
                        nearest = terminal;
                        closest = distance;
                    }
                    if (nearest)
                        status = nearest.Evaluate(player, now, config);
                }
                player.RescueStatus.Value = status;
            }
        }

        void TryArrest(ChasePlayer officer, ChasePlayer[] players, double now)
        {
            officer.SkillReady.Value = now + config.arrestCooldown;
            float closest = float.PositiveInfinity;
            ChasePlayer target = null;
            foreach (var p in players)
            {
                if (p.Police.Value || p.Captured.Value || p.Dragged.Value || now < p.ProtectedUntil.Value) continue;
                Vector3 offset = p.transform.position - officer.transform.position;
                float distance = offset.magnitude;
                offset.y = 0;
                if (distance >= closest || distance > config.arrestRange ||
                    Vector3.Angle(officer.transform.forward, offset) > config.arrestHalfAngle ||
                    !ClassicArena.Visible(officer.transform.position + Vector3.up, p.transform.position + Vector3.up)) continue;
                closest = distance;
                target = p;
            }
            if (!target) return;
            carrier = officer;
            dragged = target;
            officer.SetCarriedPlayer(target);
            target.Dragged.Value = true;
            target.Relocate(DragPosition(officer));
            FollowOfficer();
            officer.Arrests.Value++;
            TotalArrests.Value++;
        }

        Vector3 DragPosition(ChasePlayer officer)
        {
            var root = officer.transform;
            var offset = root.TransformDirection(new Vector3(.56f, 0, -1.04f));
            var direction = offset.normalized;
            var origin = root.position + Vector3.up * .48f;
            float distance = offset.magnitude;
            if (Physics.SphereCast(origin, .32f, direction, out var wall, distance, 1, QueryTriggerInteraction.Ignore))
                distance = Mathf.Max(0, wall.distance - .05f);
            var position = root.position + direction * distance;
            if (Physics.Raycast(position + Vector3.up * .4f, Vector3.down, out var ground, 2.4f, 1, QueryTriggerInteraction.Ignore))
                position.y = ground.point.y + .06f;
            return position;
        }

        void FollowOfficer()
        {
            var position = DragPosition(carrier);
            var facing = carrier.transform.position - position;
            facing.y = 0;
            var rotation = facing.sqrMagnitude > .01f ? Quaternion.LookRotation(facing) : carrier.transform.rotation;
            dragged.transform.SetPositionAndRotation(position, rotation);
        }

        void DepositPrisoner()
        {
            var prisoner = dragged;
            prisoner.Captured.Value = true;
            prisoner.Dragged.Value = false;
            carrier.SetCarriedPlayer(null);
            carrier = dragged = null;
            prisoner.Relocate(arena.jail.position + Vector3.right * ((int)(prisoner.OwnerClientId % 3) - 1));
            jail.Enqueue(prisoner);
        }

        void ClearEscort()
        {
            if (carrier && carrier.IsSpawned) carrier.SetCarriedPlayer(null);
            if (dragged && dragged.IsSpawned)
            {
                dragged.Dragged.Value = false;
                dragged.Relocate(dragged.transform.position);
            }
            carrier = dragged = null;
        }

        void Finish(Outcome outcome)
        {
            ClearEscort();
            Result.Value = outcome;
            State.Value = Phase.Finished;
            HasPrisoner.Value = false;
            foreach (var terminal in terminals) terminal.Cancel();
            Debug.Log($"[Classic] Round {RoundId.Value} ended: {outcome}.");
        }

        public static Vector3 LobbyPosition(ulong owner) => new Vector3(-(float)owner * 1.65f, 0, -65);

        public void ReturnToLobby()
        {
            if (!IsServer || unloading) return;
            foreach (var p in Roster())
            {
                if (State.Value == Phase.Finished || State.Value == Phase.Preparing)
                    ReplacePlayer(p, NetworkManager.NetworkConfig.PlayerPrefab.GetComponent<ChasePlayer>(), LobbyPosition(p.OwnerClientId));
                else p.Ready.Value = false;
            }
            var scene = SceneManager.GetSceneByName(ArenaName);
            if (scene.isLoaded)
            {
                if (NetworkManager.SceneManager.UnloadScene(scene) != SceneEventProgressStatus.Started) return;
                unloading = true;
                State.Value = Phase.Loading;
            }
            else State.Value = Phase.Waiting;
        }
    }
}
