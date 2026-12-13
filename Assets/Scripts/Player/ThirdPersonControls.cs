using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CatchMe
{
    public class ThirdPersonControls : NetworkBehaviour
    {
        public InputActionAsset bindings;
        InputActionMap controls;
        InputAction move, look, jump, sprint, stealth, dash, interact, hide, attack;
        RoundController round;
        ClassicArena arena;
        ChasePlayer player;
        Camera view;
        float yaw, pitch = 18;
        HideSpot cameraSpot;
        float hiddenYaw, hiddenPitch, normalNearClip, cameraFade;
        Renderer[] hiddenBody;
        const float FadeSeconds = .12f;
        uint sequence, actionSequence, lastReleaseSequence;
        Transform heldDevice;
        bool engaged, cursorReleased, wasInteractSent;

        public bool NeedsCursor => engaged && Application.isFocused && Cursor.lockState != CursorLockMode.Locked;

        public override void OnNetworkSpawn()
        {
            if (!IsOwner) return;
            round = FindFirstObjectByType<RoundController>();
            player = GetComponent<ChasePlayer>();

            controls = bindings.FindActionMap("Player", true).Clone();
            move = controls["Move"];
            look = controls["Look"];
            jump = controls["Jump"];
            sprint = controls["Sprint"];
            interact = controls["Interact"];
            hide = controls["Hide"];
            attack = controls["Attack"];
            stealth = controls["Crouch"];
            dash = controls.AddAction("Dash", InputActionType.Button, "<Keyboard>/q");
            hide.performed += HidePressed;
            interact.performed += InteractPressed;
            interact.canceled += InteractCanceled;
            controls.Enable();
            NetworkManager.NetworkTickSystem.Tick += SendInput;
        }

        bool InRound => round && (round.State.Value == Phase.Preparing || round.State.Value == Phase.Playing);
        bool CanPlay => InRound && Application.isFocused && !cursorReleased && !player.Dragged.Value;
        bool CanInput => CanPlay && Cursor.lockState == CursorLockMode.Locked;

        public void ResumeInput()
        {
            cursorReleased = false;
            Cursor.lockState = CursorLockMode.Locked;
        }

        void SendInput()
        {
            if (!IsSpawned || !IsOwner || !InRound) return;
            bool active = CanInput;
            bool sendingRescue = WantsRescue();
            int roundId = round.RoundId.Value;
            ++sequence;
            if (wasInteractSent && !sendingRescue) lastReleaseSequence = sequence;
            player.InputRpc(roundId, sequence, active ? move.ReadValue<Vector2>() : Vector2.zero,
                yaw, active && sprint.IsPressed(), active && stealth.IsPressed(), sendingRescue, lastReleaseSequence);
            if (sendingRescue != wasInteractSent)
                player.RescueInputRpc(roundId, sequence, sendingRescue, lastReleaseSequence);
            wasInteractSent = sendingRescue;
        }

        void InteractCanceled(InputAction.CallbackContext context)
        {
            heldDevice = null;
            // An up/down pair can happen entirely between two network ticks.
            if (!wasInteractSent || !IsSpawned || !InRound) return;
            wasInteractSent = false;
            lastReleaseSequence = ++sequence;
            player.RescueInputRpc(round.RoundId.Value, sequence, false, lastReleaseSequence);
        }

        bool NearDevice(out Transform point)
        {
            point = null;
            if (player.Police.Value || !round.HasPrisoner.Value || !arena || player.Spot) return false;
            arena.NearestPoint(transform.position, round.Security.Value == GatePhase.Open, out point);
            return Vector3.Distance(transform.position + Vector3.up, point.position) <= round.config.rescueRange + .25f;
        }

        bool WantsRescue() => heldDevice && CanPlay && interact.IsPressed() &&
            NearDevice(out var point) && point == heldDevice;

        InteriorTarget Candidate()
        {
            if (!arena) arena = FindFirstObjectByType<ClassicArena>();
            if (!arena || round.State.Value != Phase.Playing || player.Captured.Value || player.Dragged.Value) return null;
            if (player.Spot) return player.Spot;
            if (player.Pose.Value == ChasePlayer.Motion.Dash || player.ActionEndsAt.Value > NetworkManager.ServerTime.Time ||
                !player.Grounded || NearDevice(out _) || (player.IsCarrying &&
                arena.CheckIntake(transform.position, true, round.config.jailIntakeRange) != ClassicArena.IntakeStatus.Outside)) return null;
            float best = float.PositiveInfinity;
            InteriorTarget found = null;
            foreach (var target in arena.Targets)
                if (target.CanUse(player) && (!player.IsCarrying || target is NetworkDoor) && target.Reachable(player, AimForward, out float distance) && distance < best)
                { best = distance; found = target; }
            return found;
        }

        public string InteriorPrompt(ChasePlayer[] roster)
        {
            if (!CanInput) return null;
            if (Time.unscaledTime < player.NoticeUntil) return player.InteriorNotice;
            var target = Candidate();
            return target ? target.Prompt(player, roster) : null;
        }

        void HidePressed(InputAction.CallbackContext context)
        {
            if (!CanInput || Candidate() is not HideSpot spot || spot.HideAction(player) is not InteriorAction action) return;
            player.RequestInteractRpc(round.RoundId.Value, ++actionSequence, spot.NetworkObject, action);
        }

        void InteractPressed(InputAction.CallbackContext context)
        {
            if (!CanPlay || player.Captured.Value || round.State.Value != Phase.Playing) return;
            if (!arena) arena = FindFirstObjectByType<ClassicArena>();
            if (NearDevice(out var point)) { heldDevice = point; return; }
            if (!CanInput || !arena) return;
            if (player.IsCarrying && arena.CheckIntake(transform.position, player.Grounded,
                round.config.jailIntakeRange) != ClassicArena.IntakeStatus.Outside)
            {
                player.ActionRpc(round.RoundId.Value, ++actionSequence, ChasePlayer.Deposit);
                return;
            }
            var target = Candidate();
            if (!target || target is HideSpot { underDesk: true }) return;
            var action = target switch
            {
                HideSpot hideSpot => hideSpot.PanelAction,
                NetworkDoor door => door.Action,
                _ => InteriorAction.Use
            };
            player.RequestInteractRpc(round.RoundId.Value, ++actionSequence, target.NetworkObject, action);
        }

        void Update()
        {
            if (!IsSpawned || !IsOwner) return;
            if (engaged != InRound)
            {
                engaged = InRound;
                cursorReleased = false;
                Cursor.lockState = engaged && Application.isFocused ? CursorLockMode.Locked : CursorLockMode.None;
            }
            if (!engaged) return;
            if (!Application.isFocused) return;
            if (Keyboard.current?.escapeKey.wasPressedThisFrame == true)
            {
                cursorReleased = Cursor.lockState == CursorLockMode.Locked;
                Cursor.lockState = cursorReleased ? CursorLockMode.None : CursorLockMode.Locked;
                return;
            }
            if (NeedsCursor)
            {
                var mouse = Mouse.current;
                // Leave the HUD buttons usable while the cursor is released.
                if (mouse != null && mouse.leftButton.wasPressedThisFrame &&
                    !(UnityEngine.EventSystems.EventSystem.current && UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject()))
                {
                    ResumeInput();
                }
                return;
            }
            Vector2 delta = look.ReadValue<Vector2>() * .12f;
            if (player.Spot)
            {
                if (cameraSpot) LookFromCover(delta);
            }
            else
            {
                yaw = Mathf.Repeat(yaw + delta.x, 360);
                pitch = Mathf.Clamp(pitch - delta.y, -18, 68);
            }
            if (!CanInput) return;
            if (player.Captured.Value)
            {
                if (Keyboard.current?.gKey.wasPressedThisFrame == true) player.RequestHelpRpc(round.RoundId.Value);
                return;
            }
            byte actions = 0;
            if (jump.WasPressedThisFrame()) actions |= ChasePlayer.Jump;
            if (dash.WasPressedThisFrame()) actions |= ChasePlayer.Skill;
            if (player.Police.Value && attack.WasPressedThisFrame()) actions |= ChasePlayer.Arrest;
            if (actions != 0) player.ActionRpc(round.RoundId.Value, ++actionSequence, actions);
        }

        public Vector3 AimForward => Quaternion.Euler(0, yaw, 0) * Vector3.forward;

        void OnApplicationFocus(bool focused)
        {
            if (focused && IsSpawned && IsOwner && InRound && !cursorReleased)
                Cursor.lockState = CursorLockMode.Locked;
        }

        void LateUpdate()
        {
            if (!IsSpawned || !IsOwner) return;
            if (!InRound)
            {
                ResetCamera();
                return;
            }
            if (!view)
            {
                var game = FindFirstObjectByType<InGame>();
                if (!game) return;
                view = game.chaseCamera;
                normalNearClip = view.nearClipPlane;
            }
            if (!arena) arena = FindFirstObjectByType<ClassicArena>();
            UpdateView(player.Spot, Time.unscaledDeltaTime);
        }

        void LookFromCover(Vector2 delta)
        {
            hiddenYaw = Mathf.Clamp(hiddenYaw + delta.x, -65, 65);
            hiddenPitch = Mathf.Clamp(hiddenPitch - delta.y, -15, 30);
        }

        void UpdateView(HideSpot spot, float dt)
        {
            // During relocation keep the last pose until the cut is fully covered.
            bool changing = cameraSpot != spot;
            cameraFade = Mathf.MoveTowards(cameraFade, changing ? 1 : 0, dt / FadeSeconds);
            if (changing)
            {
                if (cameraFade < 1) return;
                RestoreBody();
                cameraSpot = spot;
                view.nearClipPlane = spot ? Mathf.Min(.05f, normalNearClip) : normalNearClip;
                if (spot)
                {
                    hiddenYaw = 0;
                    hiddenPitch = 0;
                    hiddenBody = System.Array.FindAll(GetComponentsInChildren<Renderer>(true),
                        r => (r is MeshRenderer || r is SkinnedMeshRenderer) && !r.forceRenderingOff);
                    foreach (var renderer in hiddenBody) renderer.forceRenderingOff = true;
                }
            }
            if (spot)
            {
                var facing = Quaternion.Euler(hiddenPitch, spot.transform.eulerAngles.y + 180 + hiddenYaw, 0);
                view.transform.SetPositionAndRotation(spot.cameraAnchor.position, facing);
                return;
            }

            var pivot = transform.position + Vector3.up * 1.45f;
            bool inside = arena && arena.Inside(transform.position);
            view.nearClipPlane = inside ? Mathf.Min(.09f, normalNearClip) : normalNearClip;
            float range = inside ? 2.65f : 4.5f;
            var rotation = Quaternion.Euler(pitch, yaw, 0);
            var back = rotation * Vector3.back;
            float distance = Physics.SphereCast(pivot, Mathf.Max(.18f, view.nearClipPlane * 1.8f), back, out var hit, range, 1, QueryTriggerInteraction.Ignore) ? Mathf.Max(0, hit.distance - .08f) : range;
            view.transform.SetPositionAndRotation(pivot + back * distance, rotation);
        }

        void OnGUI()
        {
            if (!IsOwner || cameraFade <= 0 || Event.current.type != EventType.Repaint) return;
            var previous = GUI.color;
            int depth = GUI.depth;
            GUI.depth = -1000;
            GUI.color = new Color(0, 0, 0, Mathf.SmoothStep(0, 1, cameraFade));
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = previous;
            GUI.depth = depth;
        }

        void RestoreBody()
        {
            if (hiddenBody == null) return;
            foreach (var renderer in hiddenBody)
                if (renderer) renderer.forceRenderingOff = false;
            hiddenBody = null;
        }

        void ResetCamera()
        {
            if (view) view.nearClipPlane = normalNearClip;
            RestoreBody();
            cameraSpot = null;
            cameraFade = 0;
        }

        public override void OnNetworkDespawn()
        {
            if (controls == null) return;
            ResetCamera();
            if (NetworkManager.NetworkTickSystem != null) NetworkManager.NetworkTickSystem.Tick -= SendInput;
            hide.performed -= HidePressed;
            interact.performed -= InteractPressed;
            interact.canceled -= InteractCanceled;
            controls.Dispose();
            controls = null;
            Cursor.lockState = CursorLockMode.None;
        }
    }
}
