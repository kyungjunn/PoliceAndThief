using UnityEngine;
using UnityEngine.UI;
using System;
using System.Collections;
using UnityEngine.SceneManagement;

namespace CatchMe
{
    public class MatchScreen : MonoBehaviour
    {
        public InputField address;
        public Text notice, heading, readyLabel, role, timer, hint, skill, outcome, totals, personalTotals;
        public Text[] seats, seatStates, thiefNames, thiefStates;
        public Button[] costumes;
        public GameObject hud, results, resume, leave, rematch;
        SessionConnector session;
        ClassicArena arena;
        ChasePlayer Local => session?.manager.LocalClient?.PlayerObject?.GetComponent<ChasePlayer>();
        IEnumerator Start()
        {
            session = FindFirstObjectByType<SessionConnector>();
            if (!session && address)
            {
                yield return SceneManager.LoadSceneAsync("Bootstrap", LoadSceneMode.Additive);
                session = FindFirstObjectByType<SessionConnector>();
            }
        }
        public void Host() { if (session) session.Connect(true, "127.0.0.1"); }
        public void Join() { if (session) session.Connect(false, address.text.Trim()); }
        public void Leave() => session.Leave();
        public void Ready() { var p = Local; if (p) p.ReadyRpc(!p.Ready.Value); }
        public void Costume(int index)
        {
            var player = Local;
            if (!player || player.Ready.Value) return;
            var w = player.GetComponent<PlayerWardrobe>();
            if (index == 0 || index <= w.choices.Length) w.SelectRpc(index == 0 ? 0 : w.choices[index - 1].id);
        }
        public void Resume() => Local.GetComponent<ThirdPersonControls>().ResumeInput();
        public void Rematch() => session.round.ReturnToLobby();

        void Update()
        {
            if (!session) return;
            if (notice) { notice.text = session.Notice ?? ""; return; }
            var round = session.round;
            if (!round.IsSpawned || !session.manager.IsConnectedClient) return;
            var p = Local;
            if (!p) return;
            var roster = round.Roster();
            if (heading)
            {
                heading.text = $"팀 대기실   {roster.Length} / {round.config.capacity}";
                for (int i = 0; i < seats.Length; i++)
                {
                    var occupant = i < roster.Length ? roster[i] : null;
                    seats[i].text = occupant ? $"플레이어 {occupant.OwnerClientId + 1}{(occupant == p ? " · 나" : "")}" : "빈 자리";
                    seatStates[i].text = occupant ? (occupant.Ready.Value ? "준비 완료" : "대기") : "";
                }
                readyLabel.text = p.Ready.Value ? "준비 취소" : "준비하기";
                var w = p.GetComponent<PlayerWardrobe>();
                for (int i = 0; i < costumes.Length; i++)
                    costumes[i].interactable = !p.Ready.Value && (i == 0 || i <= w.choices.Length) &&
                        w.Selection.Value != (i == 0 ? 0 : w.choices[i-1].id);
                return;
            }
            bool done = round.State.Value == Phase.Finished;
            hud.SetActive(!done); results.SetActive(done);
            if (done)
            {
                outcome.text = round.Result.Value switch { Outcome.TimeExpired => "도둑 승리 · 시간 만료", Outcome.AllThievesCaughtOrLeft => "경찰 승리 · 전원 수감 또는 이탈", _ => "무효 경기 · 경찰 이탈" };
                totals.text = $"팀 체포 {round.TotalArrests.Value} · 구출 {round.TotalRescues.Value}";
                personalTotals.text = $"내 체포 {p.Arrests.Value} · 구출 {p.Rescues.Value}";
                rematch.SetActive(session.manager.IsHost);
                return;
            }
            double now = session.manager.ServerTime.Time;
            var controls = p.GetComponent<ThirdPersonControls>();
            int sec = Mathf.Max(0, Mathf.CeilToInt((float)(round.Deadline.Value - now)));
            timer.text = $"{(round.State.Value == Phase.Preparing ? "준비 " : "")}{sec/60:00}:{sec%60:00}";
            role.text = (p.Police.Value ? "경찰" : "도둑") + (p.IsCarrying || p.Dragged.Value ? " · 호송 중" : p.Captured.Value ? " · 수감 중" : "");
            int row = 0;
            foreach (var thief in roster)
            {
                if (thief.Police.Value || row >= thiefNames.Length) continue;
                thiefNames[row].text = $"도둑 {thief.OwnerClientId + 1}";
                thiefStates[row].text = thief.Captured.Value ? "수감" : thief.Dragged.Value ? "호송 중" : "자유";
                row++;
            }
            for (; row < thiefNames.Length; row++)
            {
                thiefNames[row].text = "";
                thiefStates[row].text = "";
            }
            skill.text = p.Police.Value ? "좌클릭  체포" : $"체력 {p.Stamina.Value:0} · Q 대시";
            if (p.SkillReady.Value > now) skill.text += $"   {Math.Ceiling(p.SkillReady.Value-now)}초";
            if (!arena) arena = FindFirstObjectByType<ClassicArena>();
            string message = "";
            if (arena && round.State.Value == Phase.Playing)
            {
                if (p.IsCarrying) message = arena.CanDeposit(p.transform.position, round.config.jailIntakeRange) ? "[ E ] 도둑 수감" : $"감옥 입구로 호송   {Vector3.Distance(p.transform.position,arena.jailIntake.position):0} m";
                else if (p.Captured.Value) message = "수감 중 · 팀원의 구출을 기다리세요";
                else if (p.Dragged.Value) message = "경찰에게 호송되는 중";
                else if (now < p.ProtectedUntil.Value) message = $"석방 보호   {Math.Ceiling(p.ProtectedUntil.Value-now)}초";
                else if (!p.Police.Value && round.HasPrisoner.Value) message = RescuePrompt(p, controls, round.config, now);
            }
            hint.text = message;
            hint.transform.parent.gameObject.SetActive(message.Length > 0);
            resume.SetActive(controls.NeedsCursor); leave.SetActive(controls.NeedsCursor);
        }
        string RescuePrompt(ChasePlayer local, ThirdPersonControls controls, RoundConfig config, double now)
        {
            RescueTerminal nearest = null;
            float distance = float.MaxValue;
            foreach (var anchor in arena.terminals)
            {
                var terminal = anchor.GetComponent<RescueTerminal>();
                float d = terminal.DistanceFrom(local);
                if (d >= distance) continue;
                nearest = terminal;
                distance = d;
            }
            if (!nearest) return "";
            if (nearest.Operator.Value == local.OwnerClientId)
            {
                float progress = Mathf.Clamp01(1 - (float)(nearest.CompletesAt.Value - now) / config.rescueTime);
                return $"[ E ]   구출 중   {progress:P0}";
            }
            if (distance > config.rescueRange) return $"가까운 구출 장치   {distance:0} m";
            if (nearest.ReadyAt.Value > now) return $"장치 재사용   {Math.Ceiling(nearest.ReadyAt.Value - now)}초";
            if (nearest.Operator.Value != RescueTerminal.Free) return "팀원이 구출 중";
            var status = local.RescueStatus.Value;
            if (status == RescueTerminal.Status.None)
                status = nearest.CheckApproach(local.transform.position, controls.AimForward, config.rescueRange);
            return status switch
            {
                RescueTerminal.Status.Blocked => "장치가 보이는 위치로 이동하세요",
                RescueTerminal.Status.TurnToward => "구출 장치를 바라보세요",
                RescueTerminal.Status.Dashing => "대시가 끝나면 구출할 수 있어요",
                RescueTerminal.Status.TooFar => "구출 장치에 더 가까이 가세요",
                _ => "[ E ]   길게 눌러 구출"
            };
        }

    }
}
