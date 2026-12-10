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
            // An up/down pair can happen entirely between two network ticks.
            if (!wasInteractSent || !IsSpawned || !InRound) return;
            wasInteractSent = false;
            lastReleaseSequence = ++sequence;
            player.RescueInputRpc(round.RoundId.Value, sequence, false, lastReleaseSequence);
        }

        bool WantsRescue()
        {
            if (!CanPlay || round.State.Value != Phase.Playing || !round.HasPrisoner.Value ||
                player.Police.Value || player.Captured.Value || !interact.IsPressed()) return false;

            if (!arena) arena = FindFirstObjectByType<ClassicArena>();
            // Allow for the difference between the interpolated client and server positions.
            return arena && arena.IsNearPoint(transform.position, round.Security.Value == GatePhase.Open, round.config.rescueRange + .25f);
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
            if (player.Police.Value)
            {
                if (attack.WasPressedThisFrame()) actions |= ChasePlayer.Arrest;
                if (interact.WasPressedThisFrame()) actions |= ChasePlayer.Deposit;
            }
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
                var arena = FindFirstObjectByType<ClassicArena>();
                if (!arena || !arena.chaseCamera) return;
                view = arena.chaseCamera;
            }
            var pivot = transform.position + Vector3.up * 1.45f;
            var rotation = Quaternion.Euler(pitch, yaw, 0);
            var back = rotation * Vector3.back;
            float distance = Physics.SphereCast(pivot, Mathf.Max(.18f, view.nearClipPlane * 1.8f), back, out var hit, 4.5f, 1) ? Mathf.Max(.15f, hit.distance - .08f) : 4.5f;
            view.transform.SetPositionAndRotation(pivot + back * distance, rotation);
        }

        public override void OnNetworkDespawn()
        {
            if (controls == null) return;
            if (NetworkManager.NetworkTickSystem != null) NetworkManager.NetworkTickSystem.Tick -= SendInput;
            interact.canceled -= InteractCanceled;
            controls.Dispose();
            controls = null;
            Cursor.lockState = CursorLockMode.None;
        }
    }
}
