using Unity.Netcode;
using UnityEngine;

namespace CatchMe
{
    public class NetworkDoor : InteriorTarget
    {
        public enum DoorState : byte { Closed, Opening, Open, Closing }
        public Transform hinge;
        public BoxCollider leaf;
        public float openAngle = -90, travelSeconds = .35f, toggleInterval = .5f;
        public NetworkVariable<DoorState> State = new();
        readonly NetworkVariable<double> started = new();
        readonly NetworkVariable<float> initial = new();
        double nextToggle;
        bool Moving => State.Value == DoorState.Opening || State.Value == DoorState.Closing;
        public override string Prompt(ChasePlayer player, ChasePlayer[] players) => Moving ? "사용 중" :
            State.Value == DoorState.Open ? "E 문 닫기" : "E 문 열기";
        protected override bool IsHandleSurface(Collider hit) => hit == leaf;

        float Fraction(double now)
        {
            if (!Moving) return State.Value == DoorState.Open ? 1 : 0;
            return Mathf.MoveTowards(initial.Value, State.Value == DoorState.Opening ? 1 : 0,
                Mathf.Max(0, (float)(now - started.Value)) / travelSeconds);
        }

        void Apply(float fraction) => hinge.localRotation = Quaternion.Euler(0, fraction * openAngle, 0);
        public override void OnNetworkSpawn() => Apply(Fraction(NetworkManager.ServerTime.Time));
        void Update()
        {
            if (IsSpawned && !IsServer) Apply(Fraction(NetworkManager.ServerTime.Time));
        }

        // Sweep the leaf centreline in short arcs, inflated for capsule radius and leaf thickness.
        internal static bool SwingBlocked(ChasePlayer[] players, Transform hinge, Quaternion closedRotation,
            float width, float height, float from, float to)
        {
            int steps = Mathf.Max(1, Mathf.CeilToInt(Mathf.Abs(to - from) / 5f));
            const float clearance = .49f;
            for (int i = 0; i <= steps; i++)
            {
                var axis = closedRotation * Quaternion.Euler(0, Mathf.Lerp(from, to, (float)i / steps), 0) * Vector3.right;
                foreach (var p in players)
                {
                    var offset = p.transform.position - hinge.position;
                    if (offset.y > height || offset.y < -1.8f) continue;
                    offset.y = 0;
                    var nearest = axis * Mathf.Clamp(Vector3.Dot(axis, offset), 0, width);
                    if ((offset - nearest).sqrMagnitude < clearance * clearance) return true;
                }
            }
            return false;
        }

        bool Obstructed(ChasePlayer[] players, float from, float to) =>
            SwingBlocked(players, hinge, transform.rotation, leaf.size.x * leaf.transform.lossyScale.x,
                leaf.bounds.max.y - hinge.position.y, from * openAngle, to * openAngle);

        void StartTravel(bool opening, float from, double now)
        {
            initial.Value = from;
            started.Value = now;
            State.Value = opening ? DoorState.Opening : DoorState.Closing;
            nextToggle = now + toggleInterval;
            MechanismSoundRpc();
        }

        internal override void Use(ChasePlayer p, ChasePlayer[] players, double now, InteriorAction action)
        {
            if (action != InteriorAction.Use || Moving || now < nextToggle) return;
            bool opening = State.Value == DoorState.Closed;
            if (!Obstructed(players, opening ? 0 : 1, opening ? 1 : 0))
                StartTravel(opening, opening ? 0 : 1, now);
        }

        internal override void Advance(ChasePlayer[] players, double now)
        {
            if (!Moving) return;
            float previous = Mathf.Abs(Mathf.DeltaAngle(0, hinge.localEulerAngles.y) / openAngle);
            float fraction = Fraction(now);
            if (Obstructed(players, previous, fraction))
            {
                if (State.Value == DoorState.Closing) StartTravel(true, previous, now);
                else { initial.Value = previous; started.Value = now; }
                return;
            }
            Apply(fraction);
            if (fraction == 0 || fraction == 1)
                State.Value = fraction == 1 ? DoorState.Open : DoorState.Closed;
        }

        internal override void ResetInteraction()
        {
            State.Value = DoorState.Closed;
            nextToggle = 0;
            Apply(0);
        }
    }
}
