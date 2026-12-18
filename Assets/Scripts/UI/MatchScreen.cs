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
        public Button readyButton, startButton, mapButton;
        public Text mapLabel;
        public GameObject hud, results, resume, leave, rematch;
        SessionConnector session;
        ClassicArena arena;
        InGame game;
        Text jailMarker;
        LobbySeat[] lobbySeats;
        Camera lobbyCamera;
        RoomSettingsPanel settings;
        bool? expanded;
        ChasePlayer Local => session?.manager.LocalClient?.PlayerObject?.GetComponent<ChasePlayer>();
        IEnumerator Start()
        {
            if (heading)
            {
                settings = GetComponent<RoomSettingsPanel>();
                lobbyCamera = Array.Find(FindObjectsByType<Camera>(FindObjectsSortMode.None), c => c.gameObject.scene == gameObject.scene);
                lobbySeats = Array.ConvertAll(seats, label => label.GetComponentInParent<LobbySeat>(true));
            }
            session = FindFirstObjectByType<SessionConnector>();
            if (!session && address)
            {
                yield return SceneManager.LoadSceneAsync("Bootstrap", LoadSceneMode.Additive);
                session = FindFirstObjectByType<SessionConnector>();
            }
        }
        public void Host() { if (session) session.Connect(true, "127.0.0.1"); }
        public void Join() { if (session) session.Connect(false, address.text.Trim()); }
        public void Leave() { if (!settings || !settings.IsOpen) session.Leave(); }
        public void Ready() { var p = Local; if (p) p.ReadyRpc(!p.Ready.Value, session.round.LobbyRevision.Value); }
        public void StartGame()
        {
            if (!settings.IsOpen) session.round.StartGameRpc(session.round.LobbyRevision.Value);
        }
        public void OpenSettings() => settings.Open();
        public void Costume(int index)
        {
            var player = Local;
            if (settings.IsOpen || !player || player.Ready.Value) return;
            var w = player.GetComponent<PlayerWardrobe>();
            if (index == 0 || index <= w.choices.Length) w.SelectRpc(index == 0 ? 0 : w.choices[index - 1].id);
        }
        public void Resume() => Local.GetComponent<ThirdPersonControls>().ResumeInput();
        public void Rematch() => session.round.RematchRpc();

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
                bool leader = p.OwnerClientId == round.RoomLeader.Value;
                bool waiting = round.State.Value == Phase.Waiting;
                settings.Refresh(round, roster.Length);
                bool twoRows = roster.Length > 4;
                if (expanded != twoRows)
                {
                    expanded = twoRows;
                    for (int i = 0; i < lobbySeats.Length; i++)
                        lobbySeats[i].Layout(i, twoRows);
                }
                readyButton.gameObject.SetActive(!leader);
                readyButton.interactable = waiting;
                startButton.gameObject.SetActive(leader);
                startButton.interactable = !settings.IsOpen && round.CanStart(p.OwnerClientId, roster);
                mapButton.gameObject.SetActive(leader);
                mapButton.interactable = waiting && !settings.IsOpen;
                int readyMembers = 0;
                for (int i = 0; i < seats.Length; i++)
                    lobbySeats[i].VacateIfChanged(i < roster.Length ? roster[i] : null);
                for (int i = 0; i < seats.Length; i++)
                {
                    var occupant = i < roster.Length ? roster[i] : null;
                    bool seatLeader = occupant && occupant.OwnerClientId == round.RoomLeader.Value;
                    if (occupant && !seatLeader && occupant.Ready.Value) readyMembers++;
                    lobbySeats[i].Bind(occupant, seatLeader, lobbyCamera);
                    seats[i].text = occupant ? $"플레이어 {occupant.OwnerClientId + 1}{(occupant == p ? " · 나" : "")}" : "빈 자리";
                    seatStates[i].text = !occupant ? "" : seatLeader ? "방장" : occupant.Ready.Value ? "준비 완료" : "대기";
                }
                heading.text = $"팀 대기실  {roster.Length}/{round.config.maxPlayers}    준비  {readyMembers}/{Mathf.Max(0, roster.Length - 1)}";
                readyLabel.text = p.Ready.Value ? "준비 취소" : "준비하기";
                var w = p.GetComponent<PlayerWardrobe>();
                for (int i = 0; i < costumes.Length; i++)
                    costumes[i].interactable = waiting && !settings.IsOpen && !p.Ready.Value && (i == 0 || i <= w.choices.Length) &&
                        w.Selection.Value != (i == 0 ? 0 : w.choices[i-1].id);
                return;
            }
            bool done = round.State.Value == Phase.Finished;
            hud.SetActive(!done); results.SetActive(done);
            if (done)
            {
                outcome.text = round.Result.Value switch { Outcome.TimeExpired => "도둑 승리 · 시간 만료", Outcome.AllThievesCaughtOrLeft => "경찰 승리 · 전원 수감 또는 이탈", _ => "무효 경기 · 경찰 이탈" };
                totals.text = $"팀 체포 {round.TotalArrests.Value} · 수감 {round.TotalDeposits.Value} · 구출 {round.TotalRescues.Value}";
                personalTotals.text = $"내 체포 {p.Arrests.Value} · 수감 {p.Deposits.Value} · 구출 {p.Rescues.Value}";
                rematch.SetActive(p.OwnerClientId == round.RoomLeader.Value);
                return;
            }
            double now = session.manager.ServerTime.Time;
            var controls = p.GetComponent<ThirdPersonControls>();
            int sec = Mathf.Max(0, Mathf.CeilToInt((float)(round.Deadline.Value - now)));
            timer.text = $"{(round.State.Value == Phase.Preparing ? "준비 " : "")}{sec/60:00}:{sec%60:00}";
            role.text = (p.Police.Value ? "경찰" : "도둑") + (p.IsCarrying ? $" · 호송 {p.EscortedCount.Value}명" : p.Dragged.Value ? " · 호송 중" : p.Captured.Value ? " · 수감 중" : "");
            int row = 0;
            foreach (var thief in roster)
            {
                if (thief.Police.Value || row >= thiefNames.Length) continue;
                thiefNames[row].transform.parent.gameObject.SetActive(true);
                thiefNames[row].text = $"도둑 {thief.OwnerClientId + 1}";
                thiefStates[row].text = thief.Captured.Value ? "수감" : thief.Dragged.Value ? "호송 중" : "자유";
                row++;
            }
            var team = (RectTransform)thiefNames[0].transform.parent.parent;
            team.gameObject.SetActive(row > 0);
            team.anchorMin = new Vector2(team.anchorMin.x, team.anchorMax.y - row * (.155f / 3));
            for (int i = 0; i < row; i++)
            {
                var line = (RectTransform)thiefNames[i].transform.parent;
                line.anchorMin = new Vector2(0, 1 - (i + 1f) / row);
                line.anchorMax = new Vector2(1, 1 - (float)i / row);
            }
            for (; row < thiefNames.Length; row++)
            {
                thiefNames[row].transform.parent.gameObject.SetActive(false);
                thiefNames[row].text = "";
                thiefStates[row].text = "";
            }
            if (p.Police.Value)
                skill.text = p.Winded.Value
                    ? $"회복 {Mathf.FloorToInt(p.Stamina.Value)}/{round.config.PoliceSprintResume:0} · 좌클릭 체포"
                    : $"체력 {p.Stamina.Value:0} · 좌클릭 체포";
            else if (p.Captured.Value)
                skill.text = p.HelpReadyAt.Value > now ? $"구조 요청 대기 {Math.Ceiling(p.HelpReadyAt.Value-now)}초" : "G  구조 요청";
            else skill.text = $"체력 {p.Stamina.Value:0} · Q 슬라이딩";
            if (!p.Captured.Value && p.SkillReady.Value > now) skill.text += $"   {Math.Ceiling(p.SkillReady.Value-now)}초";
            if (!arena) arena = FindFirstObjectByType<ClassicArena>();
            string message = "";
            bool marker = false;
            if (arena && round.State.Value == Phase.Playing)
            {
                bool ping = round.HasPrisoner.Value && !p.Police.Value && !p.Dragged.Value && !p.Captured.Value && p.HelpNoticeUntil.Value > now;
                marker = p.IsCarrying || ping;
                if (p.IsCarrying)
                    message = arena.CheckIntake(p.transform.position, p.Grounded, round.config.jailIntakeRange) switch
                    {
                        ClassicArena.IntakeStatus.Ready => "[ E ] 도둑 수감",
                        ClassicArena.IntakeStatus.Land => "수감 원 바닥에 착지하세요",
                        ClassicArena.IntakeStatus.Blocked => "감옥 입구가 보이는 위치로 이동하세요",
                        _ => "감옥 앞 노란 원으로 호송하세요"
                    };
                else if (p.Police.Value && now - round.LastDepositAt.Value < 1.2) message = "도둑 수감 완료";
                else if (p.Police.Value && now - round.LastReleaseAt.Value < 2) message = "도둑 1명 탈옥";
                else if (p.Police.Value && round.Security.Value is GatePhase.Opening or GatePhase.Open) message = "외부 보안문 해제";
                else if (p.Captured.Value)
                {
                    message = round.Rescuing.Value ? "팀원이 철창 잠금을 해제하고 있습니다" : "유치장 안에서 WASD 이동";
                    if (!round.Rescuing.Value && round.Security.Value == GatePhase.Open &&
                        Array.Exists(roster, ally => ally != p && !ally.Police.Value && !ally.Captured.Value &&
                            !ally.Dragged.Value && arena.IsNearPoint(ally.transform.position, true, 3)))
                        message = "팀원이 철창 조작 지점에 접근했습니다";
                }
                else if (p.Dragged.Value) message = "경찰에게 호송되는 중";
                else if (p.BoostUntil.Value > now) message = $"탈출 가속 +{(round.config.escapeMultiplier-1):P0} · {Math.Ceiling(p.BoostUntil.Value-now)}초";
                else if (!p.Police.Value && round.HasPrisoner.Value) message = RescuePrompt(p, controls, round.config, now);
                if (!p.Police.Value && (round.HasPrisoner.Value || round.Security.Value != GatePhase.Locked))
                    role.text += " · " + SecurityLabel(round, now);
            }
            if (round.State.Value == Phase.Playing && controls.InteriorPrompt(roster) is string prompt) message = prompt;
            if (marker) UpdateMarker(p, p.IsCarrying ? "감옥" : "구조 요청");
            else if (jailMarker) jailMarker.gameObject.SetActive(false);
            if (p.EscapeNoticeUntil > Time.time)
                message = p.Police.Value ? "집단 탈출 발생! 호송 중인 도둑들이 벗어났습니다." : "탈출 성공! 수갑이 풀렸습니다.";
            hint.text = message;
            hint.transform.parent.gameObject.SetActive(message.Length > 0);
            resume.SetActive(controls.NeedsCursor); leave.SetActive(controls.NeedsCursor);
        }
        static string SecurityLabel(RoundController round, double now)
        {
            int seconds = Mathf.Max(0, Mathf.CeilToInt((float)(round.PhaseEndsAt.Value - now)));
            return round.Security.Value switch
            {
                GatePhase.Opening => "철문 상승",
                GatePhase.Open => $"철문 개방 {seconds}초 · " + (round.GrilleFraction(now) > 0 ? "철창 개방" : "철창 잠김"),
                GatePhase.Closing => "철문 폐쇄 중",
                GatePhase.Resetting => $"재설정 {seconds}초",
                _ => "이중문 잠김"
            };
        }

        void UpdateMarker(ChasePlayer player, string label)
        {
            if (!jailMarker)
            {
                var go = new GameObject("Jail direction", typeof(RectTransform), typeof(Text), typeof(Outline));
                go.transform.SetParent(hud.transform, false);
                jailMarker = go.GetComponent<Text>();
                jailMarker.font = hint.font;
                jailMarker.fontSize = 29;
                jailMarker.alignment = TextAnchor.MiddleCenter;
                jailMarker.raycastTarget = false;
                jailMarker.color = new Color(1, .86f, .39f);
                jailMarker.rectTransform.sizeDelta = new Vector2(230, 52);
            }
            var pos = arena.jailIntake.position;
            if (!game) game = FindFirstObjectByType<InGame>();
            if (!game) return;
            Vector3 vp = game.chaseCamera.WorldToViewportPoint(pos + Vector3.up * 2);
            var d = new Vector2(vp.x-.5f, vp.y-.5f);
            if (vp.z < 0) { d = -d; if (d.sqrMagnitude < .0001f) d = Vector2.down; }
            if (vp.z < 0 || Mathf.Abs(d.x) > .41f || Mathf.Abs(d.y) > .31f)
                d /= Mathf.Max(Mathf.Abs(d.x)/.41f, Mathf.Abs(d.y)/.31f, .001f);
            jailMarker.rectTransform.anchorMin = jailMarker.rectTransform.anchorMax = Vector2.one * .5f + d;
            jailMarker.rectTransform.anchoredPosition = Vector2.zero;
            jailMarker.text = $"{label}  {Vector3.Distance(player.transform.position,pos):0} m";
            jailMarker.gameObject.SetActive(true);
        }

        string RescuePrompt(ChasePlayer local, ThirdPersonControls controls, RoundConfig config, double now)
        {
            var round = session.round;
            bool direct = round.Security.Value == GatePhase.Open;
            string action = direct ? "직접 구출" : "외곽 해킹";
            var timing = round.RescueRules;
            float duration = direct ? timing.rescueTime : timing.hackTime;
            arena.NearestPoint(local.transform.position, direct, out var point);
            float distance = Vector3.Distance(point.position, local.transform.position + Vector3.up);
            if (local.ActionEndsAt.Value > now)
            {
                float progress = Mathf.Clamp01(1 - (float)(local.ActionEndsAt.Value - now) / duration);
                return $"[ E ] {action} {progress:P0}";
            }
            if (round.Security.Value == GatePhase.Opening) return "외부 보안 해제 · 경찰서로 이동";
            if (round.Security.Value == GatePhase.Resetting || round.Security.Value == GatePhase.Closing)
                return $"보안 재설정 중 · {Math.Ceiling(round.PhaseEndsAt.Value-now):0}초";
            if (distance > config.rescueRange) return $"{action} 지점까지 {distance:0}m";
            var status = local.RescueStatus.Value;
            if (status == RescueTerminal.Status.None)
                status = RescueTerminal.CheckApproach(point.position, local.transform.position, controls.AimForward, config.rescueRange);
            return status switch
            {
                RescueTerminal.Status.Blocked => "장치가 보이는 위치로 이동하세요",
                RescueTerminal.Status.TurnToward => "장치를 바라보세요",
                RescueTerminal.Status.Sliding => "슬라이딩 종료 후 조작하세요",
                RescueTerminal.Status.Airborne => "착지 후 조작하세요",
                RescueTerminal.Status.Busy => "팀원이 조작 중",
                RescueTerminal.Status.CoolingDown => "잠금장치 재설정 중",
                RescueTerminal.Status.TooLate => "개방 시간이 부족합니다",
                _ => $"[ E ] {duration:0.#}초 눌러 {action}"
            };
        }
    }
}
