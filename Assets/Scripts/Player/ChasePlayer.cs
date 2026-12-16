using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

namespace CatchMe
{
    public partial class ChasePlayer : NetworkBehaviour
    {
        public NetworkVariable<bool> Ready = new(), Police = new(), Captured = new(), Dragged = new();
        internal static readonly NetworkObjectReference NoOfficer = new((NetworkObject)null);
        public NetworkVariable<NetworkObjectReference> EscortingOfficer = new(NoOfficer);
        public NetworkVariable<int> EscortedCount = new();
        public bool IsCarrying => EscortedCount.Value > 0;
        public NetworkVariable<double> BoostUntil = new(), SkillReady = new();
        public NetworkVariable<float> Stamina = new();
        public NetworkVariable<bool> Winded = new(readPerm: NetworkVariableReadPermission.Owner);
        public NetworkVariable<int> Arrests = new(), Deposits = new(), Rescues = new();
        public NetworkVariable<Motion> Pose = new();
        public NetworkVariable<RescueTerminal.Status> RescueStatus =
            new(readPerm: NetworkVariableReadPermission.Owner);
        public enum Motion : byte { Idle, Walk, Run, Jump, Fall, Slide }
        public NetworkVariable<double> ActionEndsAt = new(readPerm: NetworkVariableReadPermission.Owner);
        internal bool HoldInterrupted;
        internal double JailedAt;
        public NetworkVariable<double> HelpReadyAt = new(readPerm: NetworkVariableReadPermission.Owner);
        public NetworkVariable<double> HelpNoticeUntil = new(readPerm: NetworkVariableReadPermission.Owner);
        public void OnReleased(double now, RoundConfig config)
        {
            ClearRescueInput();
            BoostUntil.Value = now + config.boostSeconds;
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        public void RequestHelpRpc(int id)
        {
            double now = NetworkManager.ServerTime.FixedTime;
            if (id != round.RoundId.Value || round.State.Value != Phase.Playing || now >= round.Deadline.Value ||
                !Captured.Value || now < HelpReadyAt.Value) return;
            HelpReadyAt.Value = now + round.config.helpCooldown;
            foreach (var ally in round.Roster())
                if (!ally.Police.Value && !ally.Captured.Value && !ally.Dragged.Value)
                    ally.HelpNoticeUntil.Value = now + 3;
        }
        public Animator animator;
        static readonly int[] PoseHashes = {
            Animator.StringToHash("Base Layer.MoveIdleLeft"), Animator.StringToHash("Base Layer.MoveWalk"),
            Animator.StringToHash("Base Layer.MoveRun"), Animator.StringToHash("Base Layer.JumpLeft"),
            Animator.StringToHash("Base Layer.Fall"), Animator.StringToHash("Base Layer.MoveIdleLeft")
        };

        public RoundController Round => round;
        public NetworkVariable<GroundMotion> Gait = new();
        RoundController round;
        CharacterController motor;
        Vector2 move;
        float yaw, vertical;
        bool sprint, stealth;
        RescueHoldInput rescueInput;
        int lastInputTick;
        uint lastState, lastAction;
        double regenAt, slideUntil;
        Vector3 slideDirection, preparationOrigin;
        byte pending;
        public const byte Jump = 1, Skill = 2, Arrest = 4, Deposit = 8;
        public bool Grounded => motor && (motor.enabled ? motor.isGrounded :
            Physics.Raycast(transform.position + Vector3.up * .1f, Vector3.down, .24f, 1, QueryTriggerInteraction.Ignore));

        public bool WantsRescue => rescueInput.Holding && !Spot && !Captured.Value && !Dragged.Value && !Police.Value;

        public void ClearRescueInput() => rescueInput.Stop();

        public bool Sliding => Pose.Value == Motion.Slide;

        public override void OnNetworkSpawn()
        {
            round = FindFirstObjectByType<RoundController>();
            // Presentation scenes unload independently on each peer.
            if (gameObject.scene != round.gameObject.scene)
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(gameObject, round.gameObject.scene);
            motor = GetComponent<CharacterController>();
            motor.enabled = IsServer;
            standingHeight = motor.height;
            standingStep = motor.stepOffset;
            standingCenter = motor.center;
            modelScale = animator.transform.localScale;
            if (IsOwner && !IsServer) hidingPlace.OnValueChanged += ObserveSpot;
            Crouched.OnValueChanged += ApplyCrouch;
            ApplyCrouch(false, Crouched.Value);
            Pose.OnValueChanged += Animate;
            Animate(Pose.Value, Pose.Value);
        }

        void Animate(Motion previous, Motion current)
        {
            animator.CrossFadeInFixedTime(PoseHashes[(int)current], .09f);
        }

        public override void OnNetworkDespawn()
        {
            if (IsServer && Spot) Spot.Forget(this);
            hidingPlace.OnValueChanged -= ObserveSpot;
            Crouched.OnValueChanged -= ApplyCrouch;
            Pose.OnValueChanged -= Animate;
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        public void ReadyRpc(bool value, uint revision)
        {
            if (round.State.Value == Phase.Waiting && round.LobbyRevision.Value == revision &&
                OwnerClientId != round.RoomLeader.Value) Ready.Value = value;
        }

        bool Accept(int id) => id == round.RoundId.Value && !Dragged.Value &&
            (round.State.Value == Phase.Preparing || (round.State.Value == Phase.Playing && NetworkManager.ServerTime.FixedTime < round.Deadline.Value));

        [Rpc(SendTo.Server, Delivery = RpcDelivery.Unreliable, InvokePermission = RpcInvokePermission.Owner)]
        public void InputRpc(int id, uint sequence, Vector2 direction, float angle, bool running, bool sneaking, bool usingDevice, uint releaseSequence)
        {
            if (!Accept(id) || sequence <= lastState || !float.IsFinite(direction.x) ||
                !float.IsFinite(direction.y) || !float.IsFinite(angle)) return;
            lastState = sequence;
            lastInputTick = NetworkManager.ServerTime.Tick;
            move = Vector2.ClampMagnitude(direction, 1);
            yaw = angle;
            stealth = sneaking;
            sprint = running && !stealth && !Captured.Value;
            UpdateRescueInput(sequence, usingDevice, releaseSequence);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        public void RescueInputRpc(int id, uint sequence, bool holding, uint releaseSequence)
        {
            if (Accept(id) && !Captured.Value) UpdateRescueInput(sequence, holding, holding ? releaseSequence : sequence);
        }

        void UpdateRescueInput(uint sequence, bool holding, uint releaseSequence)
        {
            bool eligible = holding && !Spot && !Captured.Value && !Police.Value && round.CanRequestRescue(transform.position);
            HoldInterrupted |= rescueInput.Apply(sequence, releaseSequence, eligible, NetworkManager.ServerTime.Tick);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        public void ActionRpc(int id, uint sequence, byte buttons)
        {
            if (!Accept(id) || Captured.Value || sequence <= lastAction) return;
            lastAction = sequence;
            pending |= round.State.Value == Phase.Playing ? buttons : (byte)(buttons & Jump);
        }

        public void ResetRound(bool police, Vector3 start, RoundConfig config)
        {
            preparationOrigin = start;
            Police.Value = police;
            Captured.Value = Dragged.Value = false;
            EscortingOfficer.Value = NoOfficer;
            EscortedCount.Value = 0;
            BoostUntil.Value = HelpReadyAt.Value = HelpNoticeUntil.Value = ActionEndsAt.Value = SkillReady.Value = regenAt = 0;
            Stamina.Value = config.staminaMax;
            Winded.Value = false;
            Arrests.Value = Deposits.Value = Rescues.Value = 0;
            lastState = lastAction = 0;
            rescueInput = default;
            HoldInterrupted = false;
            yaw = 0;
            Relocate(start);
        }

        public void Relocate(Vector3 position)
        {
            pending = 0;
            move = default;
            sprint = stealth = false;
            ClearRescueInput();
            vertical = 0;
            slideUntil = 0;
            if (Sliding) Crouched.Value = false;
            Gait.Value = GroundMotion.Idle;
            Pose.Value = Motion.Idle;
            motor.enabled = false;
            GetComponent<NetworkTransform>().Teleport(position, Quaternion.Euler(0, yaw, 0), transform.localScale);
            motor.enabled = !Dragged.Value;
        }

        public AudioSource cuffRelease;
        public float EscapeNoticeUntil { get; private set; }

        [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Server)]
        public void EscapeNoticeRpc()
        {
            EscapeNoticeUntil = Time.time + 3;
            if (cuffRelease) cuffRelease.Play();
        }

        void BeginSlide(Vector3 direction, double now, RoundConfig c)
        {
            slideDirection = direction.sqrMagnitude > .001f ? direction.normalized : transform.forward;
            var start = transform.position;
            float radius = motor.radius - .02f;
            var foot = start + Vector3.up * (motor.radius + .03f);
            var head = start + Vector3.up * (standingHeight - motor.radius);
            var end = slideDirection * c.slideDistance;

            // Never treat an arbitrary desk, closed window or gate as a slide passage.
            // The final footprint must fit the standing capsule before spending the cooldown.
            foreach (var hit in Physics.CapsuleCastAll(foot, head, radius, slideDirection, c.slideDistance,
                1, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider.TryGetComponent<SlideGate>(out _)) continue;
                InteriorNoticeRpc("슬라이딩 경로가 막혔습니다");
                return;
            }
            if (Physics.CheckCapsule(foot + end, head + end, radius, 1, QueryTriggerInteraction.Ignore) ||
                !Physics.Raycast(foot + end, Vector3.down, .72f, 1, QueryTriggerInteraction.Ignore))
            {
                InteriorNoticeRpc("슬라이딩을 시작하기엔 거리가 부족합니다");
                return;
            }
            slideUntil = now + c.slideSeconds;
            SkillReady.Value = now + c.slideCooldown;
            Gait.Value = GroundMotion.Idle;
            Pose.Value = Motion.Slide;
            Crouched.Value = true;
            vertical = -1;
        }

        bool StepSlide(Vector3 direction, double now, float dt, RoundConfig c)
        {
            if (now < slideUntil)
            {
                transform.rotation = Quaternion.LookRotation(slideDirection);
                float step = c.slideDistance * Mathf.Min(dt, (float)(slideUntil - now)) / c.slideSeconds;
                var hit = motor.Move(slideDirection * step + Vector3.down * (2 * dt));
                if ((hit & CollisionFlags.Sides) != 0) slideUntil = 0;
                return true;
            }
            // A moving player or door can stop the motor early. Allow a slow exit under
            // the bar and never grow the capsule into a solid surface.
            var centre = transform.position + Vector3.up * (motor.height - motor.radius);
            if (Physics.SphereCast(centre, motor.radius, Vector3.up, out _, standingHeight - motor.height,
                1, QueryTriggerInteraction.Ignore))
            {
                motor.Move((direction * (c.thiefSpeed * c.stealthWalkMultiplier) + Vector3.down * 2) * dt);
                return true;
            }
            Crouched.Value = false;
            return false;
        }

        bool MovedHorizontally(Vector3 before, float dt)
        {
            var moved = transform.position - before;
            moved.y = 0;
            return move.sqrMagnitude > .001f && moved.sqrMagnitude > .01f * dt * dt;
        }

        void UpdateGait(Vector3 before, bool running, float dt)
        {
            bool walking = motor.isGrounded && MovedHorizontally(before, dt);
            Gait.Value = !walking ? GroundMotion.Idle : stealth ? GroundMotion.StealthWalk :
                running ? GroundMotion.Sprint : GroundMotion.Walk;
        }

        public byte Step(double now, float dt, RoundConfig c, ClassicArena arena, bool playing)
        {
            byte actions = pending;
            pending = 0;
            if ((actions & (Jump | Skill)) != 0) HoldInterrupted = true;
            if (Dragged.Value) return 0;
            if (Spot)
            {
                move = default;
                if (now >= regenAt) Stamina.Value = Mathf.Min(c.staminaMax, Stamina.Value + dt * c.staminaRegen);
                return 0;
            }
            int tick = NetworkManager.ServerTime.Tick;
            if (tick - lastInputTick >= 3)
            {
                move = default;
                sprint = false;
            }
            // Reliable edges cancel promptly. Allow brief gaps between unreliable heartbeats.
            int rescueTimeout = Mathf.CeilToInt(NetworkManager.NetworkConfig.TickRate * .4f);
            if (tick - rescueInput.LastTick >= rescueTimeout)
                ClearRescueInput();
            transform.rotation = Quaternion.Euler(0, yaw, 0);
            var direction = transform.rotation * new Vector3(move.x, 0, move.y);
            if (Captured.Value)
            {
                var at = transform.position;
                var bounded = arena.Station.LimitCellMotion(at + direction * (c.prisonerSpeed * (stealth ? c.stealthWalkMultiplier : 1f) * dt), motor.radius + motor.skinWidth);
                motor.Move(bounded - at + Vector3.down * (2 * dt));
                // A diagonal collision may slide the capsule sideways at a corner.
                var corrected = arena.Station.LimitCellMotion(transform.position, motor.radius + motor.skinWidth);
                if ((corrected - transform.position).sqrMagnitude > .000001f) motor.Move(corrected - transform.position);
                UpdateGait(at, false, dt);
                Pose.Value = direction.sqrMagnitude > .001f ? Motion.Walk : Motion.Idle;
                return 0;
            }
            if (playing && !Police.Value && !Sliding && (actions & Skill) != 0 &&
                now >= SkillReady.Value && motor.isGrounded)
                BeginSlide(direction, now, c);
            if (Sliding)
            {
                if (StepSlide(direction, now, dt, c)) return 0;
                actions = 0;
            }

            float cost = c.staminaDrain * dt;
            // After exhaustion, buffer one second of police sprint to avoid single-tick bursts.
            if (Winded.Value && Stamina.Value >= c.PoliceSprintResume) Winded.Value = false;
            bool running = sprint && move.sqrMagnitude > 0 && !Winded.Value && Stamina.Value >= cost;
            if (motor.isGrounded) vertical = (actions & Jump) != 0 ? 6 : -1;
            vertical -= 17 * dt;
            float speed = Police.Value ? (running ? c.policeSprintSpeed : c.policeSpeed) : (running ? c.sprintSpeed : c.thiefSpeed);
            var delta = direction * (speed * (stealth ? c.stealthWalkMultiplier : 1f) * dt);
            if (IsCarrying) delta *= c.EscortSpeed(EscortedCount.Value);
            if (now < BoostUntil.Value) delta *= c.escapeMultiplier;
            if (!playing && Police.Value)
            {
                var offset = transform.position + delta - preparationOrigin;
                offset.y = 0;
                delta += Vector3.ClampMagnitude(offset, 3) - offset;
            }
            var before = transform.position;
            motor.Move(delta + Vector3.up * (vertical * dt));
            // The preparation boundary and solid obstacles can cancel a requested police sprint.
            if (running && (!Police.Value || MovedHorizontally(before, dt)))
            {
                Stamina.Value = Mathf.Max(0, Stamina.Value - cost);
                regenAt = now + c.regenDelay;
                Winded.Value = Police.Value && Stamina.Value < cost;
            }
            else if (now >= regenAt) Stamina.Value = Mathf.Min(c.staminaMax, Stamina.Value + dt * c.staminaRegen);
            UpdateGait(before, running, dt);
            Pose.Value = !motor.isGrounded ? (vertical > 0 ? Motion.Jump : Motion.Fall) :
                Gait.Value == GroundMotion.Idle ? Motion.Idle : running ? Motion.Run : Motion.Walk;
            if (!playing || !Police.Value) return 0;
            byte allowed = IsCarrying ? Deposit : (byte)0;
            if (now >= SkillReady.Value) allowed |= Arrest;
            return (byte)(actions & allowed);
        }
    }
}
