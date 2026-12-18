#if CLASSIC_ROOM_QA
using System.Collections;
using System.Linq;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CatchMe
{
    public partial class ChasePlayer
    {
        internal void ProbeRescue()
        {
            yaw = 90;
            rescueInput.Apply(++lastState, 0, true, NetworkManager.ServerTime.Tick);
        }
    }

    public partial class RoundController
    {
        internal int ProbeTurns => policeTurns.Values.Sum();
    }

    public partial class ClassicRoomProbe
    {
        IEnumerator ReadyCount(int n)
        {
            count = n;
            yield return new WaitUntil(() => round.Roster().Length == n && round.CanStart(0, round.Roster()));
        }

        IEnumerator Remove(ulong id)
        {
            int after = round.Roster().Length - 1;
            session.manager.DisconnectClient(id);
            yield return new WaitUntil(() => round.Roster().Length == after);
            yield return null;
        }

        IEnumerator Reservations()
        {
            var manager = session.manager;
            NetworkManager.ConnectionApprovalResponse Approve(ulong id, byte[] payload)
            {
                var response = new NetworkManager.ConnectionApprovalResponse();
                manager.ConnectionApprovalCallback(new NetworkManager.ConnectionApprovalRequest {
                    ClientNetworkId = id, Payload = payload
                }, response);
                return response;
            }
            Require(!Approve(90, new byte[] { 27 }).Approved && session.FullyJoined(4), "old protocol");
            var timeout = manager.NetworkConfig.LoadSceneTimeOut;
            manager.NetworkConfig.LoadSceneTimeOut = 0;
            for (ulong id = 91; id <= 94; id++)
                Require(Approve(id, manager.NetworkConfig.ConnectionData).Approved, "reservation");
            manager.NetworkConfig.LoadSceneTimeOut = timeout;
            Require(!Approve(95, manager.NetworkConfig.ConnectionData).Approved &&
                !round.CanStart(0, round.Roster()), "overbook or start with pending seats");
            yield return ReadyCount(4);
            Debug.Log("[RoomQA] RESERVATIONS PASS");
        }

        IEnumerator Edges()
        {
            yield return new WaitUntil(() => round.Roster().Count(p => p.Ready.Value) == 2);
            round.StartGameRpc(round.LobbyRevision.Value);
            Require(round.State.Value == Phase.Waiting, "3 players");
            var panel = FindFirstObjectByType<RoomSettingsPanel>();
            panel.Open();
            Debug.Log("[RoomQA] JOIN 1");
            yield return new WaitUntil(() => round.Roster().Length == 4);
            yield return null;
            Require(panel.IsOpen && !panel.plus.interactable && !panel.minus.interactable, "4 player controls");
            panel.Close();
            yield return ReadyCount(4);
            yield return Reservations();
            yield return RunRound(1);
            Debug.Log("[RoomQA] JOIN 4");
            yield return ReadyCount(8);
            Debug.Log("[RoomQA] FULL");
            yield return new WaitForSeconds(4);
            var rev = round.LobbyRevision.Value;
            round.TransferLeaderRpc(1, rev);
            round.ApplyRoomSettingsRpc(map, 3, round.LobbyRevision.Value);
            Require(round.RoomLeader.Value == 1 && round.PoliceCount == 1, "previous leader");
            yield return new WaitUntil(() => round.RoomLeader.Value == 0);
            Require(round.PoliceCount == 1, "delegation");
            yield return RunRound(3);
            yield return ReadyCount(8);
            yield return Remove(round.Roster().Last().OwnerClientId);
            Require(round.PoliceCount == 3 && round.CanStart(0, round.Roster()), "8 to 7");
            rev = round.LobbyRevision.Value;
            yield return Remove(round.Roster().Last().OwnerClientId);
            round.ApplyRoomSettingsRpc(map, 1, rev);
            Require(round.PoliceCount == 2, "7 to 6");
            yield return ReadyCount(6);
            Debug.Log("[RoomQA] REJOIN");
            yield return ReadyCount(7);
            Require(round.PoliceCount == 2, "no automatic increase");
            yield return Remove(round.Roster().Last().OwnerClientId);
            yield return ReadyCount(6);
            round.StartGameRpc(round.LobbyRevision.Value);
            yield return Remove(round.Roster().Last().OwnerClientId);
            yield return ReadyCount(5);
            Require(round.Result.Value == Outcome.None && round.ArenaName == "", "load rollback");
            Debug.Log("[RoomQA] ROLLBACK");
            round.StartGameRpc(round.LobbyRevision.Value);
            yield return new WaitUntil(() => round.State.Value == Phase.Playing);
            yield return Remove(round.Roster().Last(p => !p.Police.Value && !p.IsOwner).OwnerClientId);
            Require(round.State.Value == Phase.Playing && round.Roster().Count(p => p.Police.Value) == 2, "live 2:2");
            round.Deadline.Value = 0;
            yield return new WaitUntil(() => round.State.Value == Phase.Finished);
            Require(round.Result.Value == Outcome.TimeExpired, "time");
            yield return new WaitForSeconds(.3f);
            round.RematchRpc();
            yield return ReadyCount(4);
            Require(round.PoliceCount == 1, "rematch cap");
            yield return RunRound(1);
            yield return ReadyCount(4);
            var successor = round.Roster().Last().OwnerClientId;
            round.TransferLeaderRpc(successor, round.LobbyRevision.Value);
            Require(round.RoomLeader.Value == successor, "handoff before departure");
            yield return Remove(successor);
            Require(round.RoomLeader.Value == 0 && !round.CanStart(0, round.Roster()) &&
                round.PoliceCount == 1, "leader succession and minimum");
            Debug.Log("[RoomQA] CHURN PASS");
        }

        IEnumerator Failures()
        {
            yield return ReadyCount(5);
            void LoseMarker(Scene scene, LoadSceneMode mode)
            {
                if (scene.name == round.ArenaName)
                    FindFirstObjectByType<ClassicArena>().policeSpawns[0] = null;
            }
            SceneManager.sceneLoaded += LoseMarker;
            round.StartGameRpc(round.LobbyRevision.Value);
            yield return ReadyCount(5);
            SceneManager.sceneLoaded -= LoseMarker;
            Require(round.LobbyNotice.Contains("누락") && round.ProbeTurns == 0 &&
                !SceneManager.GetSceneByName(InGame.SceneName).isLoaded, "missing marker rollback");
            Debug.Log("[RoomQA] MARKER PASS");
            round.ApplyRoomSettingsRpc(RoundController.RandomMap, 2, round.LobbyRevision.Value);
            yield return ReadyCount(5);
            round.StartGameRpc(round.LobbyRevision.Value);
            yield return new WaitUntil(() => round.State.Value == Phase.Preparing);
            Require(round.Map(round.ResolvedMapId.Value.ToString()) is MapData mapData && !mapData.manualSelectionOnly,
                "random pool");
            Debug.Log("[RoomQA] LATE");
            yield return new WaitForSeconds(4);
            yield return Remove(round.Roster().Last().OwnerClientId);
            yield return ReadyCount(4);
            Require(round.PoliceCount == 1 && round.SelectedMapId == RoundController.RandomMap &&
                round.ProbeTurns == 0, "preparation rollback");
            yield return RunRound(1);
            Require(round.ProbeTurns == 1, "one turn");
            Debug.Log("[RoomQA] PREPARATION PASS");
        }

        IEnumerator Conflicts()
        {
            yield return ReadyCount(8);
            round.ApplyRoomSettingsRpc(map, 2, round.LobbyRevision.Value);
            yield return ReadyCount(8);
            round.StartGameRpc(round.LobbyRevision.Value);
            yield return new WaitUntil(() => round.State.Value == Phase.Playing);
            var arena = FindFirstObjectByType<ClassicArena>();
            var officers = round.Roster().Where(p => p.Police.Value).ToArray();
            var thieves = round.Roster().Where(p => !p.Police.Value).ToArray();
            var centre = arena.jailIntake.position;
            for (int i = 0; i < 2; i++) officers[i].Relocate(centre + Vector3.right * (i - .5f));
            thieves[0].Relocate(centre + Vector3.forward * 1.15f);
            yield return new WaitForSeconds(.3f);
            foreach (var p in officers) p.ProbePress(ChasePlayer.Arrest);
            yield return new WaitForSeconds(.2f);
            Require(round.TotalArrests.Value == 1 && officers[0].IsCarrying && !officers[1].IsCarrying &&
                officers.All(p => p.SkillReady.Value > round.NetworkManager.ServerTime.Time), "tie");
            Require(round.ArrestCooldown == 6 && officers[0].SkillReady.Value == officers[1].SkillReady.Value,
                "same cooldown on winning and losing a contested arrest");
            officers[0].ProbePress(ChasePlayer.Deposit);
            yield return new WaitForSeconds(.2f);
            Require(thieves[0].Captured.Value, "first prisoner");
            var timing = round.RescueRules;
            Require(timing.Equals(round.config.twoOfficers), "two-officer rescue timing");
            round.Security.Value = GatePhase.Open;
            round.PhaseEndsAt.Value = round.NetworkManager.ServerTime.Time + timing.openSeconds;
            for (int i = 0; i < 2; i++)
                thieves[i+1].Relocate(arena.directRescuePoints[i].position - Vector3.up + Vector3.left * .85f);
            float until = Time.time + 3.3f;
            while (Time.time < until)
            {
                thieves[1].ProbeRescue();
                thieves[2].ProbeRescue();
                yield return null;
            }
            Require(round.TotalRescues.Value == 1 && !thieves[0].Captured.Value, "simultaneous rescue");
            Require(System.Math.Abs(round.InnerReadyAt.Value - round.LastReleaseAt.Value - timing.rescueCooldown) < .001,
                "shared rescue cooldown");
            for (int i = 0; i < 2; i++)
            {
                thieves[i+3].Relocate(officers[i].transform.position + Vector3.forward * 1.2f);
                officers[i].ProbePress(ChasePlayer.Arrest);
            }
            yield return new WaitForSeconds(.2f);
            Require(officers.All(p => p.IsCarrying), "two escorts");
            int gone = officers[0].IsOwner ? 1 : 0;
            yield return Remove(officers[gone].OwnerClientId);
            Require(round.RescueRules.Equals(timing), "officer departure changed rescue timing");
            Require(round.ArrestCooldown == 6, "officer departure changed arrest cooldown");
            Require(!thieves[gone+3].Dragged.Value && thieves[4-gone].Dragged.Value &&
                officers[1-gone].EscortedCount.Value == 1, "independent drop");
            if (!officers[1-gone].IsOwner)
            {
                yield return Remove(officers[1-gone].OwnerClientId);
                yield return new WaitForSeconds(.2f);
                Require(round.Result.Value == Outcome.PoliceLeft, "last officer");
                Debug.Log("[RoomQA] POLICE LEFT PASS");
            }
            Debug.Log("[RoomQA] CONFLICT PASS");
        }
    }
}
#endif
