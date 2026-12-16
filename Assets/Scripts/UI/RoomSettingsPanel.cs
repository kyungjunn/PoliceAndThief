using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CatchMe
{
    public class RoomSettingsPanel : MonoBehaviour
    {
        public GameObject overlay;
        public Button[] maps;
        public GameObject[] checks;
        public Button minus, plus, apply, cancel, close;
        public Text limit, value, teams, status, summary, message;
        readonly string[] ids = { "expanded_city", "city", RoundController.RandomMap };
        static readonly Color Mint = new Color32(105, 240, 192, 255);
        RoundController round;
        RoomSettings draft;
        uint revision;
        bool sending;
        string error;
        int count;
        Text[] mapLabels;
        public bool IsOpen => overlay.activeSelf;

        void Awake()
        {
            mapLabels = System.Array.ConvertAll(maps, b => b.GetComponentInChildren<Text>(true));
            for (int i = 0; i < maps.Length; i++)
            {
                int index = i;
                maps[i].onClick.AddListener(() =>
                {
                    if (sending || !maps[index].interactable) return;
                    draft.MapId = ids[index];
                    error = "";
                    Render();
                });
            }
            minus.onClick.AddListener(() => Step(-1));
            plus.onClick.AddListener(() => Step(1));
            cancel.onClick.AddListener(Close);
            close.onClick.AddListener(Close);
            apply.onClick.AddListener(Apply);
        }

        void Step(int delta)
        {
            if (sending) return;
            draft.PoliceCount = Mathf.Clamp(draft.PoliceCount + delta, 1, ClassicRules.Limit(count));
            error = "";
            Render();
        }

        void ResetDraft(string reason)
        {
            revision = round.LobbyRevision.Value;
            draft = round.Settings.Value;
            error = reason;
        }

        public void Open()
        {
            if (!round || !round.IsSpawned || IsOpen || !CanEdit) return;
            GetComponent<LobbyMemberMenu>().Close();
            ResetDraft("");
            round.SettingsReply += Reply;
            overlay.SetActive(true);
            Render();
            cancel.Select();
        }

        void OnDisable() => Close();

        public void Close()
        {
            if (round) round.SettingsReply -= Reply;
            sending = false;
            overlay.SetActive(false);
        }

        void Apply()
        {
            if (!IsOpen || sending || !CanEdit || !apply.interactable) return;
            sending = true;
            Render();
            round.ApplyRoomSettingsRpc(draft.MapId, draft.PoliceCount, revision);
        }

        void Reply(string reason)
        {
            sending = false;
            if (string.IsNullOrEmpty(reason)) Close();
            else
            {
                ResetDraft(reason);
                Render();
            }
        }

        bool CanEdit => round.State.Value == Phase.Waiting && round.RoomLeader.Value == round.NetworkManager.LocalClientId;

        public void Refresh(RoundController controller, int players)
        {
            round = controller;
            bool changed = count != players;
            count = players;
            bool waiting = round.State.Value == Phase.Waiting;
            string mapId = waiting ? round.SelectedMapId : round.ResolvedMapId.Value.ToString();
            string name = mapId == RoundController.RandomMap ? "랜덤" : round.Map(mapId)?.displayName ?? "맵 확인 필요";
            int police = round.PoliceCount;
            summary.text = !waiting ? $"{name} · 불러오는 중" : count < ClassicRules.Minimum ?
                $"{name} · 경찰 1명 예약" : $"{name} · 경찰 {police}명 · 도둑 {count - police}명";
            message.text = !waiting ? "" : round.Joining.Value ? "참가자가 입장 중이에요." : !round.ValidSelection(mapId, count) ? "현재 인원을 지원하는 맵을 선택해 주세요." :
                count < ClassicRules.Minimum ? $"4명부터 시작할 수 있어요. {ClassicRules.Minimum - count}명 더 필요해요." : round.LobbyNotice;
            if (!IsOpen) return;
            if (!CanEdit || (!sending && Keyboard.current?.escapeKey.wasPressedThisFrame == true)) { Close(); return; }
            if (!sending && (changed || revision != round.LobbyRevision.Value))
            {
                ResetDraft("방이 변경됐어요. 최신 설정을 다시 확인해 주세요.");
                Render();
            }
        }

        void Render()
        {
            int p = draft.PoliceCount, max = ClassicRules.Limit(count);
            string choice = draft.MapId.ToString();
            for (int i = 0; i < maps.Length; i++)
            {
                bool selected = choice == ids[i];
                bool available = round.ValidSelection(ids[i], count);
                maps[i].interactable = !sending && available;
                maps[i].image.color = selected ? Mint : new Color32(64, 83, 110, 255);
                checks[i].SetActive(selected);
                mapLabels[i].color = selected ? Mint : Color.white;
                mapLabels[i].text = available ?
                    (i == 2 ? "랜덤" : round.Map(ids[i]).displayName) : i == 2 ? "후보 없음" :
                    round.Map(ids[i]) is MapData data ? $"{data.displayName} · 사용 불가" : "맵 정보 없음";
            }
            cancel.interactable = close.interactable = !sending;
            minus.interactable = !sending && p > 1;
            plus.interactable = !sending && p < max;
            value.text = $"{p}명";
            limit.text = $"현재 {count}명 · 경찰 최대 {max}명";
            teams.text = count < ClassicRules.Minimum ? $"시작하려면 {ClassicRules.Minimum - count}명 더 필요해요" :
                $"<color=#7BBEFF>경찰 {p}명  {new string('●', p)}</color>     <color=#FFBD75>도둑 {count-p}명  {new string('●', count-p)}</color>";
            bool valid = round.ValidSelection(choice, count) && ClassicRules.Valid(count, p, true);
            status.text = sending ? "설정을 적용하고 있어요." : !string.IsNullOrEmpty(error) ? error :
                !valid ? "현재 인원을 지원하는 맵을 선택해 주세요." : count < ClassicRules.Minimum ? "4명부터 시작할 수 있어요." :
                count == 4 ? "경찰을 2명으로 늘리려면 5명이 필요해요." : "경찰은 전체 인원의 절반보다 적어야 해요.";
            apply.interactable = !sending && valid && !draft.Equals(round.Settings.Value);
        }
    }
}
