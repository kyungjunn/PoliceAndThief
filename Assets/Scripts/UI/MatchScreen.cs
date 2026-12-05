using System;
using UnityEngine;

namespace CatchMe
{
    [DefaultExecutionOrder(100)]
    public class MatchScreen : MonoBehaviour
    {
        public SessionConnector session;
        static readonly Color Ink = new Color32(21, 40, 53, 249);
        static readonly Color Slate = new Color32(58, 80, 94, 255);
        static readonly Color Mint = new Color32(123, 247, 175, 255);
        static readonly Color Cream = new Color32(255, 247, 224, 255);
        Texture2D street;
        SpriteRenderer lobbyBackdrop;
        Sprite lobbySprite;
        Font font;
        GUIStyle label, button, field;
        ClassicArena arena;
        string address = "127.0.0.1";
        float Width => Screen.width / Scale;
        float Height => Screen.height / Scale;
        static float Scale => Mathf.Min(Screen.width / 1280f, Screen.height / 720f);
        public static Rect HudArea => new(16 * Scale, Screen.height - 86 * Scale, 360 * Scale, 76 * Scale);

        void Awake()
        {
            street = Resources.Load<Texture2D>("ThiefTagStreet");
            font = Font.CreateDynamicFontFromOSFont(new[] { "Apple SD Gothic Neo", "Malgun Gothic", "Noto Sans CJK KR", "Arial" }, 24);
        }

        void OnDestroy()
        {
            if (font) Destroy(font);
            if (lobbySprite) Destroy(lobbySprite);
            if (lobbyBackdrop) Destroy(lobbyBackdrop.gameObject);
        }

        void LateUpdate()
        {
            bool waiting = session.manager.IsListening && session.round.IsSpawned && session.round.State.Value == Phase.Waiting;
            if (!waiting)
            {
                if (lobbyBackdrop) lobbyBackdrop.enabled = false;
                return;
            }
            var cam = Camera.main;
            if (!cam) return;
            if (!lobbyBackdrop)
            {
                var art = Resources.Load<Texture2D>("ThiefTagLobby");
                if (!art) return;
                lobbySprite = Sprite.Create(art, new Rect(0, 0, art.width, art.height), new Vector2(.5f, .5f), 100);
                lobbyBackdrop = new GameObject("Lobby street backdrop").AddComponent<SpriteRenderer>();
                lobbyBackdrop.sprite = lobbySprite;
                lobbyBackdrop.transform.SetParent(cam.transform, false);
                lobbyBackdrop.transform.localPosition = Vector3.forward * 30;
            }
            lobbyBackdrop.enabled = true;
            float height = 60 * Mathf.Tan(cam.fieldOfView * .5f * Mathf.Deg2Rad);
            var size = lobbySprite.bounds.size;
            float scale = Mathf.Max(height / size.y, height * cam.aspect / size.x);
            lobbyBackdrop.transform.localScale = Vector3.one * scale;
        }

        void OnGUI()
        {
            if (Screen.width < 1 || Screen.height < 1) return;
            label ??= new GUIStyle(GUI.skin.label) { font = font, padding = new RectOffset() };
            button ??= new GUIStyle(GUIStyle.none) { font = font, fontSize = 23, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            field ??= new GUIStyle(GUI.skin.textField) { font = font, fontSize = 24, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(14, 10, 4, 4) };
            var old = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(Scale, Scale, 1));
            try { Draw(); }
            finally { GUI.matrix = old; }
        }

        void Draw()
        {
            var net = session.manager;
            var round = session.round;
            if (!net.IsListening) { StartScreen(); return; }
            var local = net.LocalClient?.PlayerObject?.GetComponent<ChasePlayer>();
            if (!local || !round.IsSpawned || round.State.Value == Phase.Loading)
            {
                Panel(new Rect(Width / 2 - 160, Height / 2 - 50, 320, 100), Ink);
                Text(new Rect(Width / 2 - 160, Height / 2 - 50, 320, 50), "경기장 연결 중…", 25);
                if (Button(new Rect(Width / 2 - 65, Height / 2, 130, 40), "나가기")) session.Leave();
                return;
            }
            switch (round.State.Value)
            {
                case Phase.Waiting: Lobby(local, round); break;
                case Phase.Finished: Results(local, round); break;
                default: Match(local, round, net.ServerTime.Time); break;
            }
        }

        static void Panel(Rect rect, Color color)
        {
            GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, color, 0, 8);
        }

        void Text(Rect rect, string value, int size, bool left = false, Color? color = null)
        {
            label.fontSize = size;
            label.fontStyle = FontStyle.Bold;
            label.alignment = left ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter;
            label.normal.textColor = color ?? Cream;
            GUI.Label(rect, value, label);
        }

        bool Button(Rect rect, string value, bool primary = false)
        {
            Color bg = primary ? Mint : Slate;
            if (rect.Contains(Event.current.mousePosition) && GUI.enabled) bg = Color.Lerp(bg, Color.white, .13f);
            Panel(rect, bg);
            button.normal.textColor = button.hover.textColor = button.active.textColor = primary ? Ink : Cream;
            return GUI.Button(rect, value, button);
        }

        void StartScreen()
        {
            if (street) GUI.DrawTexture(new Rect(0, 0, Width, Height), street, ScaleMode.ScaleAndCrop);
            float w = Mathf.Clamp(Width * .31f, 380, 500);
            Panel(new Rect(-8, -8, w + 8, Height + 16), Ink);
            float x = 32, y = Height / 2 - 275, inner = w - 64;
            Text(new Rect(x, y, inner, 104), "ThiefTag", 72, true);
            Panel(new Rect(x, y + 106, 66, 7), Mint);
            Text(new Rect(x, y + 130, inner, 48), "클래식  ·  4인", 26, true);
            if (Button(new Rect(x, y + 220, inner, 65), "방 만들기", true)) session.Connect(true, "127.0.0.1");
            Text(new Rect(x, y + 310, inner, 35), "호스트 IP", 20, true);
            address = GUI.TextField(new Rect(x, y + 350, inner, 54), address, 45, field);
            if (Button(new Rect(x, y + 422, inner, 60), "방 참가")) session.Connect(false, address.Trim());
            Text(new Rect(x, y + 494, inner, 64), session.Notice ?? "", 16, true);
        }

        void Lobby(ChasePlayer local, RoundController round)
        {
            var roster = round.Roster();
            Badge(new Rect(20, 20, 166, 54), "ThiefTag", 30);
            Badge(new Rect(Width / 2 - 152, 20, 304, 64), $"팀 대기실   {roster.Length} / {round.config.capacity}", 32);
            var cam = Camera.main;
            foreach (var p in roster)
            {
                if (!cam) break;
                var point = cam.WorldToViewportPoint(p.transform.position);
                float x = Mathf.Clamp(point.x * Width - 83, 8, Width - 174);
                float y = Mathf.Clamp((1 - point.y) * Height + 6, 110, Height - 176);
                Panel(new Rect(x, y, 166, 72), Ink);
                Text(new Rect(x, y, 166, 37), $"플레이어 {p.OwnerClientId + 1}{(p == local ? " · 나" : "")}", 19);
                Text(new Rect(x, y + 35, 166, 32), p.Ready.Value ? "준비 완료" : "대기", 19, false, p.Ready.Value ? Mint : Cream);
            }
            float bar = Height - 88;
            Panel(new Rect(-8, bar, Width + 16, 98), Ink);
            if (Button(new Rect(24, bar + 18, 123, 52), "나가기")) session.Leave();
            var wardrobe = local.GetComponent<PlayerWardrobe>();
            int count = wardrobe.choices.Length + 1;
            float item = Mathf.Min(165, (Width - 460) / count);
            GUI.enabled = !local.Ready.Value;
            for (int i = 0; i < count; i++)
            {
                var preset = i == 0 ? null : wardrobe.choices[i - 1];
                int id = preset ? preset.id : 0;
                string name = preset ? preset.displayName : "역할 기본 의상";
                if (Button(new Rect((Width - item * count) / 2 + i * item, bar + 18, item - 5, 52), name, wardrobe.Selection.Value == id))
                    wardrobe.SelectRpc(id);
            }
            GUI.enabled = true;
            if (Button(new Rect(Width - 225, bar + 18, 200, 52), local.Ready.Value ? "준비 취소" : "준비하기", true))
                local.ReadyRpc(!local.Ready.Value);
        }

        void Badge(Rect rect, string value, int size)
        {
            Panel(rect, Ink);
            Text(rect, value, size);
        }

        void Match(ChasePlayer local, RoundController round, double now)
        {
            bool police = local.Police.Value;
            string status = local.Captured.Value ? "수감 중" : local.Dragged.Value ? "호송당하는 중" : local.IsCarrying ? "호송 중" : "추격 중";
            Badge(new Rect(18, 18, 228, 54), $"{(police ? "경찰" : "도둑")}   ·   {status}", 23);
            int sec = Mathf.Max(0, Mathf.CeilToInt((float)(round.Deadline.Value - now)));
            Badge(new Rect(Width / 2 - 93, 16, 186, 56), $"{(round.State.Value == Phase.Preparing ? "준비  " : "")}{sec / 60:00}:{sec % 60:00}", 33);
            float y = 16;
            foreach (var p in round.Roster())
            {
                if (p.Police.Value) continue;
                Badge(new Rect(Width - 205, y, 188, 34), $"도둑 {p.OwnerClientId + 1}     {(p.Captured.Value ? "수감" : p.Dragged.Value ? "호송 중" : "자유")}", 18);
                y += 36;
            }
            var controls = local.GetComponent<ThirdPersonControls>();
            string prompt = "";
            if (round.State.Value == Phase.Playing)
            {
                if (!arena) arena = FindFirstObjectByType<ClassicArena>();
                if (local.IsCarrying && arena && arena.jailIntake)
                    prompt = arena.CanDeposit(local.transform.position, round.config.jailIntakeRange) ? "[ E ]   도둑 수감" :
                        $"노란 감옥 입구로 호송   {Vector3.Distance(local.transform.position, arena.jailIntake.position):0} m";
                else if (local.Captured.Value) prompt = "수감 중   ·   팀원의 구출을 기다리세요";
                else if (local.Dragged.Value) prompt = "경찰에게 호송되는 중";
                else if (local.ProtectedUntil.Value > now) prompt = $"석방 보호   {Math.Ceiling(local.ProtectedUntil.Value - now)}초";
                else if (!police && round.HasPrisoner.Value && arena) prompt = RescuePrompt(local, controls, round.config, now);
            }
            if (prompt.Length > 0) Badge(new Rect(Width / 2 - 207, Height - 88, 414, 54), prompt, 21);
            if (controls.NeedsCursor)
            {
                if (Button(new Rect(16, Height - 80, 175, 52), "조작 재개")) controls.ResumeInput();
                if (Button(new Rect(200, Height - 80, 120, 52), "나가기")) session.Leave();
            }
            else
            {
                int cd = Mathf.Max(0, Mathf.CeilToInt((float)(local.SkillReady.Value - now)));
                string skill = police ? "좌클릭  체포" : $"체력 {local.Stamina.Value:0}   ·   Q  대시";
                Badge(new Rect(16, Height - 65, 296, 43), cd > 0 ? $"{skill}   {cd}초" : skill, 17);
            }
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

        void Results(ChasePlayer local, RoundController round)
        {
            float x = Width / 2 - 230, y = Height / 2 - 150;
            Panel(new Rect(x, y, 460, 300), Ink);
            string title = round.Result.Value switch {
                Outcome.TimeExpired => "도둑 승리 · 시간 만료", Outcome.AllThievesCaughtOrLeft => "경찰 승리 · 전원 수감 또는 이탈", _ => "무효 경기 · 경찰 이탈" };
            Text(new Rect(x, y + 20, 460, 60), title, 25);
            Text(new Rect(x, y + 92, 460, 36), $"팀 체포 {round.TotalArrests.Value}   ·   구출 {round.TotalRescues.Value}", 22);
            Text(new Rect(x, y + 134, 460, 36), $"내 체포 {local.Arrests.Value}   ·   구출 {local.Rescues.Value}", 19);
            if (session.manager.IsHost && Button(new Rect(x + 30, y + 208, 240, 54), "대기실로 돌아가기", true)) round.ReturnToLobby();
            if (Button(new Rect(x + 290, y + 208, 140, 54), "나가기")) session.Leave();
        }
    }
}
