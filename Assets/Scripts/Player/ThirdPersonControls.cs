using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CatchMe
{
    public class ThirdPersonControls : NetworkBehaviour
    {
        public InputActionAsset bindings;
        InputActionMap controls;
        InputAction move, look, jump, sprint, stealth, dash, interact, attack;
        RoundController round;
        ClassicArena arena;
        ChasePlayer player;
        Camera view;
        float yaw, pitch = 18;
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
            attack = controls["Attack"];
            stealth = controls["Crouch"];
            dash = controls.AddAction("Dash", InputActionType.Button, "<Keyboard>/q");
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
            if (!player.Grounded || NearDevice(out _) || (player.IsCarrying &&
                arena.CheckIntake(transform.position, true, round.config.jailIntakeRange) != ClassicArena.IntakeStatus.Outside)) return null;
            float best = float.PositiveInfinity;
            InteriorTarget found = null;
            foreach (var target in arena.Targets)
                if (target.CanUse(player) && (!player.IsCarrying || target is NetworkDoor) && target.Reachable(player, AimForward, out float distance) && distance < best)
                { best = distance; found = target; }
            return found;
        }

        public string InteriorPrompt
        {
            get
            {
                if (Time.unscaledTime < player.NoticeUntil) return player.InteriorNotice;
                var target = Candidate();
                if (!target) return null;
                return target.Prompt(player);
            }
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
            if (!target) return;
            var action = target is HideSpot hideSpot ? hideSpot.ActionFor(player) : InteriorAction.Use;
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
            yaw = Mathf.Repeat(yaw + delta.x, 360);
            pitch = Mathf.Clamp(pitch - delta.y, -18, 68);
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
            if (!IsSpawned || !IsOwner || !InRound) return;
            if (!view)
            {
                var game = FindFirstObjectByType<InGame>();
                if (!game) return;
                view = game.chaseCamera;
            }
            var pivot = transform.position + Vector3.up * 1.45f;
            if (!arena) arena = FindFirstObjectByType<ClassicArena>();
            var spot = player.Spot;
            float range = arena && arena.Inside(transform.position) ? 2.2f : 4.5f;
            float angle = yaw;
            if (spot)
            {
                pivot = spot.cameraAnchor.position;
                range = spot.underDesk ? .23f : .08f;
                float centre = spot.transform.eulerAngles.y + 180;
                angle = centre + Mathf.Clamp(Mathf.DeltaAngle(centre, yaw), -65, 65);
            }
            var rotation = Quaternion.Euler(spot ? Mathf.Clamp(pitch, -15, 30) : pitch, angle, 0);
            var back = rotation * Vector3.back;
            float distance = Physics.SphereCast(pivot, Mathf.Max(.18f, view.nearClipPlane * 1.8f), back, out var hit, range, 1, QueryTriggerInteraction.Ignore) ? Mathf.Max(0, hit.distance - .08f) : range;
            view.transform.SetPositionAndRotation(pivot + back * distance, rotation);
        }

        public override void OnNetworkDespawn()
        {
            if (controls == null) return;
            if (NetworkManager.NetworkTickSystem != null) NetworkManager.NetworkTickSystem.Tick -= SendInput;
            interact.performed -= InteractPressed;
            interact.canceled -= InteractCanceled;
            controls.Dispose();
            controls = null;
            Cursor.lockState = CursorLockMode.None;
        }
    }
}
