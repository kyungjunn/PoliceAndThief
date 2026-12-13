using Unity.Netcode;
using UnityEngine;

namespace CatchMe
{
    public class NetworkDoor : InteriorTarget
    {
        public enum DoorState : byte { Closed, Opening, Open, Closing, Paused }
        public Transform hinge;
        public BoxCollider leaf;
        public float openAngle = -90, travelSeconds = .35f, toggleInterval = .5f;
        public NetworkVariable<DoorState> State = new();
        readonly NetworkVariable<double> started = new(-1);
        readonly NetworkVariable<float> initial = new(), swing = new();
        bool Moving => State.Value is DoorState.Opening or DoorState.Closing or DoorState.Paused;
        float Width => leaf.size.x * leaf.transform.lossyScale.x;
        internal InteriorAction Action => State.Value == DoorState.Closed ? InteriorAction.OpenDoor : InteriorAction.CloseDoor;

        // Use the full doorway from either side. Keep the interaction plane fixed when the leaf moves.
        protected override Vector3 ReachPoint(Vector3 from, Vector3 forward, float range)
        {
            var origin = hinge.position;
            origin.y = interactPoint.position.y;
            var offset = from - origin;
            if (offset.sqrMagnitude > (Width + range) * (Width + range)) return origin;
            float depth = Vector3.Dot(offset, transform.forward);
            float along = Vector3.Dot(offset, transform.right);
            float facing = Vector3.Dot(forward, transform.forward);
            float x = along;
            if (depth * facing < 0)
            {
                // Aim at the part of the opening within reach, even from a sharp angle.
                float span = Mathf.Sqrt(Mathf.Max(0, range * range - depth * depth - offset.y * offset.y - .0001f));
                x += Mathf.Clamp(-depth * Vector3.Dot(forward, transform.right) / facing, -span, span);
            }
            return origin + transform.right * Mathf.Clamp(x, .08f, Width - .08f);
        }

        protected override bool IsHandleSurface(Collider hit) => hit == leaf;

        // One decision for the local hint and the authoritative server. Positive yaw swings toward -Z.
        internal string BlockReason(ChasePlayer player, ChasePlayer[] players, double now, out float angle)
        {
            angle = swing.Value;
            if (State.Value == DoorState.Paused) return "문이 막혔습니다";
            if (Moving || now < started.Value + toggleInterval) return "사용 중";
            bool opening = State.Value == DoorState.Closed;
            if (opening)
            {
                float side = Vector3.Dot(player.transform.position - hinge.position, transform.forward);
                angle = side > 0 ? Mathf.Abs(openAngle) : -Mathf.Abs(openAngle);
            }
            return Obstructed(players, opening ? 0 : angle, opening ? angle : 0) ? "문이 막혔습니다" : null;
        }

        public override string Prompt(ChasePlayer player, ChasePlayer[] players) =>
            BlockReason(player, players, NetworkManager.ServerTime.Time, out _) ??
            (State.Value == DoorState.Open ? "E 문 닫기" : "E 문 열기");

        float Fraction(double now)
        {
            if (State.Value == DoorState.Paused) return initial.Value;
            if (!Moving) return State.Value == DoorState.Open ? 1 : 0;
            return Mathf.MoveTowards(initial.Value, State.Value == DoorState.Opening ? 1 : 0,
                Mathf.Max(0, (float)(now - started.Value)) / travelSeconds);
        }

        void Apply(float fraction) => hinge.localRotation = Quaternion.Euler(0, fraction * swing.Value, 0);
        public override void OnNetworkSpawn() => Apply(Fraction(NetworkManager.ServerTime.Time));
        void Update()
        {
            if (IsSpawned && !IsServer) Apply(Fraction(NetworkManager.ServerTime.Time));
        }

        // Sweep the leaf centreline in short arcs, inflated for capsule radius and leaf thickness.
        internal static bool SwingBlocked(ChasePlayer[] players, Transform hinge, Quaternion closedRotation,
            float width, float height, float from, float to, bool allowSeparation = false)
        {
            int steps = Mathf.Max(1, Mathf.CeilToInt(Mathf.Abs(to - from) / 5f));
            const float clearance = .49f;
            foreach (var p in players)
            {
                var offset = p.transform.position - hinge.position;
                if (offset.y > height || offset.y < -1.8f) continue;
                offset.y = 0;
                if (offset.sqrMagnitude > (width + clearance) * (width + clearance)) continue;
                float limit = clearance * clearance;
                for (int i = 0; i <= steps; i++)
                {
                    var axis = closedRotation * Quaternion.Euler(0, Mathf.Lerp(from, to, (float)i / steps), 0) * Vector3.right;
                    var nearest = axis * Mathf.Clamp(Vector3.Dot(axis, offset), 0, width);
                    float gap = (offset - nearest).sqrMagnitude;
                    // A capsule pressed against the leaf can be inside the safety margin.
                    // Only allow that contact if the leaf never moves closer. Wardrobes stay strict.
                    if (i == 0 && allowSeparation && gap > .25f * .25f) limit = Mathf.Min(limit, gap);
                    if (gap + .000001f < limit) return true;
                }
            }
            return false;
        }

        bool Obstructed(ChasePlayer[] players, float from, float to) =>
            SwingBlocked(players, hinge, transform.rotation, Width,
                leaf.bounds.max.y - hinge.position.y, from, to, true);

        void StartTravel(bool opening, float from, double now)
        {
            initial.Value = from;
            started.Value = now;
            State.Value = opening ? DoorState.Opening : DoorState.Closing;
            MechanismSoundRpc();
        }

        internal override void Use(ChasePlayer p, ChasePlayer[] players, double now, InteriorAction action)
        {
            var reason = BlockReason(p, players, now, out var angle);
            if (reason != null || action != Action)
            {
                p.InteriorNoticeRpc(reason ?? "문 상태가 바뀌었습니다");
                return;
            }
            swing.Value = angle;
            bool opening = State.Value == DoorState.Closed;
            StartTravel(opening, opening ? 0 : 1, now);
        }

        internal override void Advance(ChasePlayer[] players, double now)
        {
            if (!Moving) return;
            if (State.Value == DoorState.Paused)
            {
                if (Obstructed(players, initial.Value * swing.Value, swing.Value)) return;
                started.Value = now;
                State.Value = DoorState.Opening;
                return;
            }
            float previous = Mathf.Abs(Mathf.DeltaAngle(0, hinge.localEulerAngles.y) / swing.Value);
            float fraction = Fraction(now);
            if (Obstructed(players, previous * swing.Value, fraction * swing.Value))
            {
                if (State.Value == DoorState.Closing) StartTravel(true, previous, now);
                else { initial.Value = previous; State.Value = DoorState.Paused; }
                return;
            }
            Apply(fraction);
            if (fraction == 0 || fraction == 1)
                State.Value = fraction == 1 ? DoorState.Open : DoorState.Closed;
        }

        internal override void ResetInteraction()
        {
            State.Value = DoorState.Closed;
            started.Value = -1;
            initial.Value = swing.Value = 0;
            Apply(0);
        }
    }
}
