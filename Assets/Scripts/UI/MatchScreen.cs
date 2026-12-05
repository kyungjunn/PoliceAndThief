using UnityEngine;

namespace CatchMe
{
    public class MatchScreen : MonoBehaviour
    {
        ClassicArena arena;
        public SessionConnector session;
        string address = "127.0.0.1";
        public static Rect HudArea => new(16, 16, 350, Mathf.Min(Screen.height - 24, 490));
        void OnGUI()
        {
            var net = session.manager;
            var round = session.round;
            GUILayout.BeginArea(HudArea, GUI.skin.box);
            GUILayout.Label("CATCH ME!   /   CLASSIC");
            if (!net.IsListening)
            {
                GUILayout.Label("Direct connection   ·   UDP 7777");
                address = GUILayout.TextField(address, 45);
                if (GUILayout.Button("Create room")) session.Connect(true, "127.0.0.1");
                if (GUILayout.Button("Join by IP")) session.Connect(false, address);
                GUILayout.Label(session.Notice ?? "");
            }
            else
            {
                var local = net.LocalClient?.PlayerObject?.GetComponent<ChasePlayer>();
                double now = net.ServerTime.Time;
                if (!local || !round.IsSpawned) GUILayout.Label("Connecting...");
                else switch (round.State.Value)
                {
                    case Phase.Waiting:
                        var roster = round.Roster();
                        GUILayout.Label($"Lobby   {roster.Length} / {round.config.capacity}");
                        foreach (var p in roster)
                            GUILayout.Label($"Player {p.OwnerClientId + 1}{(p == local ? " (you)" : "")}   {(p.Ready.Value ? "Ready" : "Waiting")}");
                        var wardrobe = local.GetComponent<PlayerWardrobe>();
                        GUI.enabled = !local.Ready.Value;
                        GUILayout.BeginHorizontal();
                        if (GUILayout.Toggle(wardrobe.Selection.Value == 0, "Role outfit", GUI.skin.button) && wardrobe.Selection.Value != 0)
                            wardrobe.SelectRpc(0);
                        foreach (var costume in wardrobe.choices)
                            if (GUILayout.Toggle(wardrobe.Selection.Value == costume.id, costume.displayName, GUI.skin.button) && wardrobe.Selection.Value != costume.id)
                                wardrobe.SelectRpc(costume.id);
                        GUILayout.EndHorizontal();
                        GUI.enabled = true;
                        if (GUILayout.Button(local.Ready.Value ? "Cancel ready" : "Ready")) local.ReadyRpc(!local.Ready.Value);
                        break;
                    case Phase.Loading:
                        GUILayout.Label("Synchronizing arena...");
                        break;
                    case Phase.Preparing:
                    case Phase.Playing:
                        GUILayout.Label($"{round.State.Value}   {Seconds(round.Deadline.Value - now)} s");
                        GUILayout.Label(local.Police.Value ? "POLICE   ·   Left click to arrest (1.6 m)" : "THIEF   ·   Shift sprint   /   Q dash   /   Hold E to rescue");
                        GUILayout.Label("WASD move   ·   Mouse look   ·   Space jump   ·   Esc cursor");
                        var controls = local.GetComponent<ThirdPersonControls>();
                        if (controls.NeedsCursor && GUILayout.Button("Resume mouse and movement"))
                            controls.ResumeInput();
                        GUILayout.Label($"Skill cooldown   {Seconds(local.SkillReady.Value - now)} s");
                        if (!local.Police.Value) GUILayout.Label($"Stamina   {Mathf.RoundToInt(local.Stamina.Value)}");
                        if (local.Captured.Value) GUILayout.Label("In jail   ·   Waiting for a rescue");
                        if (local.Dragged.Value) GUILayout.Label("Arrested   ·   Police is taking you to jail");
                        if (local.IsCarrying)
                        {
                            if (!arena) arena = FindFirstObjectByType<ClassicArena>();
                            if (arena && arena.CanDeposit(local.transform.position, round.config.jailIntakeRange))
                                GUILayout.Label("Press E to put the thief in jail");
                            else if (arena && arena.jailIntake)
                                GUILayout.Label($"Take the thief to the yellow jail ring   {Vector3.Distance(local.transform.position, arena.jailIntake.position):0.0} m");
                        }
                        if (now < local.ProtectedUntil.Value) GUILayout.Label($"Release protection   {Seconds(local.ProtectedUntil.Value - now)} s");
                        foreach (var p in round.Roster())
                            if (!p.Police.Value)
                                GUILayout.Label($"Thief {p.OwnerClientId + 1}   {(p.Captured.Value ? "Jailed" : p.Dragged.Value ? "Being escorted" : "Free")}");
                        if (!local.Police.Value && !local.Captured.Value && !local.Dragged.Value && round.State.Value == Phase.Playing)
                        {
                            if (round.HasPrisoner.Value)
                            {
                                var status = local.RescueStatus.Value;
                                GUILayout.Label(status == RescueTerminal.Status.None ? "" : "Server · " + RescueMessage(status, round.config));
                                DrawRescueStatus(local, controls.AimForward, round.config, now);
                            }
                            else GUILayout.Label("No teammate in jail");
                        }
                        break;
                    case Phase.Finished:
                        GUILayout.Label(round.Result.Value switch
                        {
                            Outcome.AllThievesCaughtOrLeft => "Police win · All thieves jailed or disconnected",
                            Outcome.TimeExpired => "Thieves win · Time expired",
                            _ => "No contest · Police disconnected"
                        });
                        GUILayout.Label($"Team arrests {round.TotalArrests.Value}   /   rescues {round.TotalRescues.Value}");
                        GUILayout.Label($"Your arrests {local.Arrests.Value}   /   rescues {local.Rescues.Value}");
                        if (net.IsHost && GUILayout.Button("Return everyone to lobby")) round.ReturnToLobby();
                        break;
                }
                if (Cursor.lockState != CursorLockMode.Locked && GUILayout.Button("Leave room")) session.Leave();
            }
            GUILayout.EndArea();
        }
        static void DrawRescueStatus(ChasePlayer local, Vector3 aim, RoundConfig config, double now)
        {
            foreach (var terminal in FindObjectsByType<RescueTerminal>(FindObjectsSortMode.None))
            {
                float distance = terminal.DistanceFrom(local);
                string status;
                if (terminal.Operator.Value == local.OwnerClientId)
                {
                    float progress = 1 - Mathf.Clamp01((float)(terminal.CompletesAt.Value - now) / config.rescueTime);
                    status = $"Keep holding E   {Mathf.FloorToInt(progress * 100)}%";
                }
                else if (now < terminal.ReadyAt.Value) status = $"Cooldown {Seconds(terminal.ReadyAt.Value - now)} s";
                else if (now < local.ProtectedUntil.Value) status = "Wait for release protection to end";
                else if (terminal.Operator.Value != RescueTerminal.Free) status = "Teammate rescuing";
                else status = RescueMessage(terminal.CheckApproach(local.transform.position, aim, config.rescueRange), config);
                GUILayout.Label($"{terminal.name}   {distance:0.0} m");
                GUILayout.Label(status);
            }
        }

        static string RescueMessage(RescueTerminal.Status status, RoundConfig config) => status switch
        {
            RescueTerminal.Status.TooFar => $"Move within {config.rescueRange:g} m of the mint terminal",
            RescueTerminal.Status.TurnToward => "Turn toward terminal while holding E",
            RescueTerminal.Status.Blocked => "Clear the blocked line of sight",
            RescueTerminal.Status.Protected => "Wait for release protection to end",
            RescueTerminal.Status.Dashing => "Wait for the dash to end",
            RescueTerminal.Status.CoolingDown => "Terminal on cooldown",
            RescueTerminal.Status.Busy => "Teammate rescuing",
            _ => $"Hold E for {config.rescueTime:g} s"
        };

        static int Seconds(double time) => Mathf.Max(0, Mathf.CeilToInt((float)time));
    }
}
