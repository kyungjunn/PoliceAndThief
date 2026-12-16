#if CLASSIC_ROOM_QA
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

namespace CatchMe
{
    // Only included in ClassicRoomBuild. Drive simultaneous inputs on one server tick.
    public partial class ChasePlayer
    {
        internal void ProbePress(byte button)
        {
            SkillReady.Value = 0;
            pending = button;
        }
    }

    public partial class ClassicRoomProbe : MonoBehaviour
    {
        SessionConnector session;
        RoundController round;
        bool host;
        int count;
        string map, plan, captureFolder;
        float started;
        readonly List<float> frames = new();
        static string Ids(IEnumerable<ChasePlayer> players) => string.Join("-", players.Select(p => p.OwnerClientId));

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Launch()
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-roomQA") >= 0)
                new GameObject("Classic room probe").AddComponent<ClassicRoomProbe>();
        }

        void Update()
        {
            if (round && round.State.Value == Phase.Playing) frames.Add(Time.unscaledDeltaTime * 1000);
            if (Time.realtimeSinceStartup - started > 150) Require(false, "timeout " + round.State.Value + " " + session.Notice);
        }

        static void Require(bool ok, string what)
        {
            if (ok) return;
            Debug.LogError("[RoomQA] FAIL " + what);
            Application.Quit(2);
            throw new InvalidOperationException(what);
        }

        IEnumerator Start()
        {
            started = Time.realtimeSinceStartup;
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-roomQA");
            int port = int.Parse(args[++i]);
            host = args[++i] == "0";
            count = int.Parse(args[++i]);
            map = args[++i];
            plan = args[++i];
            int capture = Array.IndexOf(args, "-roomCapture");
            if (host && capture >= 0) captureFolder = args[capture + 1];
            Application.targetFrameRate = 60;
            QualitySettings.vSyncCount = 0;
            yield return new WaitForSecondsRealtime(.5f);
            session = FindFirstObjectByType<SessionConnector>();
            round = session.round;
            session.manager.GetComponent<UnityTransport>().SetConnectionData("127.0.0.1", (ushort)port);
            session.Connect(host, "127.0.0.1");
            if (plan == "full" || plan == "late")
            {
                yield return new WaitForSecondsRealtime(2);
                Require(!session.manager.IsConnectedClient && session.Notice.Contains(plan == "full" ? "가득" : "진행"), "rejected " + session.Notice);
                Debug.Log("[RoomQA] REJECTION PASS");
                Application.Quit();
                yield break;
            }
            yield return new WaitUntil(() => session.manager.IsConnectedClient && round.IsSpawned);
            if (!host)
            {
                int last = -1;
                while (session.manager.IsConnectedClient)
                {
                    var local = session.manager.LocalClient.PlayerObject;
                    if (round.State.Value == Phase.Waiting && local)
                    {
                        var player = local.GetComponent<ChasePlayer>();
                        if (player.OwnerClientId == round.RoomLeader.Value)
                            round.TransferLeaderRpc(0, round.LobbyRevision.Value);
                        else if (!player.Ready.Value) player.ReadyRpc(true, round.LobbyRevision.Value);
                    }
                    if (round.State.Value == Phase.Finished && last != round.RoundId.Value)
                    {
                        last = round.RoundId.Value;
                        PrintResult(round.Roster());
                    }
                    yield return new WaitForSecondsRealtime(.08f);
                }
                Application.Quit();
                yield break;
            }

            if (plan == "edges") yield return Edges();
            else if (plan == "failures") yield return Failures();
            else if (plan == "conflicts") yield return Conflicts();
            else
            {
                yield return new WaitUntil(() => round.Roster().Length == count && round.CanStart(0, round.Roster()));
                Require(round.SelectedMapId == "expanded_city", "development default");
                foreach (char step in plan) yield return RunRound(step - '0');
            }
            Debug.Log("[RoomQA] PASS");
            session.Leave();
            yield return new WaitForSecondsRealtime(.4f);
            Application.Quit();
        }

        IEnumerator Capture(string view)
        {
            yield return new WaitForSeconds(.4f);
            string name = $"{view}-{Screen.width}x{Screen.height}-{count}.png";
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(captureFolder, name));
            yield return new WaitForSeconds(.4f);
        }

        void PrintResult(ChasePlayer[] roster)
        {
            float average = frames.Count > 0 ? frames.Average() : 0;
            Debug.Log($"[RoomQA] RESULT,{round.ResolvedMapId.Value},{roster.Length},{round.PoliceCount}," +
                $"{Ids(roster.Where(p => p.Police.Value))},{Ids(roster.Where(p => !p.Police.Value))}," +
                $"{round.Result.Value},{round.TotalArrests.Value},{round.TotalDeposits.Value},{round.TotalRescues.Value},{average:F3}");
            frames.Clear();
        }

        IEnumerator RunRound(int police)
        {
            yield return new WaitUntil(() => round.CanStart(0, round.Roster()));
            var revision = round.LobbyRevision.Value;
            var before = round.Settings.Value;
            round.ApplyRoomSettingsRpc(map, 0, revision);
            round.ApplyRoomSettingsRpc(map, (count + 1) / 2, revision);
            round.ApplyRoomSettingsRpc("missing", 1, revision);
            round.ApplyRoomSettingsRpc(map, police, revision - 1);
            Require(round.Settings.Value.Equals(before) && round.LobbyRevision.Value == revision, "invalid settings");
            var panel = FindFirstObjectByType<RoomSettingsPanel>();
            Require(panel, "lobby");
            if (captureFolder != null) yield return Capture("lobby");
            panel.Open();
            if (count == 8 && police == 3)
            {
                panel.plus.onClick.Invoke();
                yield return null;
                panel.plus.onClick.Invoke();
                yield return null;
            }
            if (captureFolder != null) yield return Capture("panel");
            panel.cancel.onClick.Invoke();
            Require(round.Settings.Value.Equals(before) && round.CanStart(0, round.Roster()), "cancel");
            if (before.MapId.ToString() != map || before.PoliceCount != police)
            {
                panel.Open();
                panel.maps[map == "expanded_city" ? 0 : 1].onClick.Invoke();
                for (int i = before.PoliceCount; i < police; i++) panel.plus.onClick.Invoke();
                for (int i = before.PoliceCount; i > police; i--) panel.minus.onClick.Invoke();
                Require(panel.apply.interactable, "apply button");
                panel.apply.onClick.Invoke();
                Require(!panel.IsOpen, "apply reply");
            }
            Require(round.SelectedMapId == map && round.PoliceCount == police, "settings");
            if (!before.Equals(round.Settings.Value))
            {
                Require(round.Roster().All(p => !p.Ready.Value), "ready reset");
                round.StartGameRpc(revision);
                Require(round.State.Value == Phase.Waiting, "stale start");
            }
            yield return new WaitUntil(() => round.CanStart(0, round.Roster()));
            round.StartGameRpc(round.LobbyRevision.Value - 1);
            Require(round.State.Value == Phase.Waiting, "stale start when ready");
            round.ApplyRoomSettingsRpc(map, police, round.LobbyRevision.Value);
            Require(round.CanStart(0, round.Roster()), "duplicate");
            round.StartGameRpc(round.LobbyRevision.Value);
            Require(round.State.Value == Phase.Loading, "start");
            yield return new WaitUntil(() => round.State.Value != Phase.Loading);
            Require(round.State.Value == Phase.Preparing && round.ResolvedMapId.Value.ToString() == map, "load " + round.LobbyNotice);
            var roster = round.Roster();
            var officers = roster.Where(p => p.Police.Value).ToArray();
            var thieves = roster.Where(p => !p.Police.Value).ToArray();
            Require(officers.Length == police && thieves.Length == count - police &&
                roster.Select(p => p.OwnerClientId).Distinct().Count() == count, "assignment");
            Debug.Log($"[RoomQA] START {map} {count} {police} {Ids(officers)}");
            yield return new WaitUntil(() => round.State.Value == Phase.Playing);
            if (captureFolder != null) yield return Capture("hud");
            var arena = FindFirstObjectByType<ClassicArena>();
            var centre = arena.jailIntake.position;
            for (int j = 0; j < officers.Length; j++)
                officers[j].Relocate(centre + Vector3.right * (j - (police - 1) * .5f) * 1.25f);
            yield return new WaitForSeconds(.25f);
            var hud = FindObjectsByType<MatchScreen>(FindObjectsSortMode.None).Single(m => m.hud);
            Require(hud.thiefNames.Count(t => t.gameObject.activeInHierarchy) == thieves.Length, "HUD");
            int next = 0;
            while (next < thieves.Length)
            {
                int batch = Math.Min(police, thieves.Length - next);
                for (int j = 0; j < batch; j++)
                {
                    var officer = officers[j];
                    thieves[next++].Relocate(officer.transform.position + Vector3.forward * 1.15f);
                    officer.ProbePress(ChasePlayer.Arrest);
                }
                yield return new WaitForSeconds(.13f);
                Require(round.TotalArrests.Value == next, "capture " + next + " actual " + round.TotalArrests.Value);
            }
            Require(officers.Sum(p => p.EscortedCount.Value) == thieves.Length, "escort");
            while (officers.Any(p => p.IsCarrying))
            {
                int was = round.TotalDeposits.Value;
                int batch = officers.Count(p => p.IsCarrying);
                foreach (var officer in officers)
                    if (officer.IsCarrying) officer.ProbePress(ChasePlayer.Deposit | ChasePlayer.Arrest);
                yield return new WaitForSeconds(.15f);
                Require(round.TotalDeposits.Value == was + batch, "deposit " + was);
            }
            Require(round.State.Value == Phase.Finished && round.Result.Value == Outcome.AllThievesCaughtOrLeft, "outcome");
            Require(thieves.All(p => p.Captured.Value && !p.Dragged.Value &&
                thieves.All(t => t == p || Vector3.Distance(p.transform.position, t.transform.position) > .7f)), "jail overlap");
            PrintResult(roster);
            yield return new WaitForSeconds(.5f);
            round.RematchRpc();
            yield return new WaitUntil(() => round.State.Value == Phase.Waiting);
            Require(round.SelectedMapId == map && round.PoliceCount == police && round.Result.Value == Outcome.None &&
                round.TotalArrests.Value == 0 && !round.HasPrisoner.Value &&
                round.Roster().All(p => !p.Police.Value && !p.IsCarrying && !p.Dragged.Value && !p.Captured.Value), "rematch");
        }
    }
}
#endif
