using Unity.Netcode;
using UnityEngine;

namespace CatchMe
{
    // The sill and header remain solid. Only the sash retracts into the wall.
    public sealed class NetworkWindow : InteriorTarget
    {
        public BoxCollider sash;
        public NetworkVariable<bool> Open = new();
        internal InteriorAction Action => Open.Value ? InteriorAction.CloseWindow : InteriorAction.OpenWindow;

        protected override bool IsHandleSurface(Collider hit) => hit == sash;

        protected override Vector3 ReachPoint(Vector3 from, Vector3 forward, float range)
        {
            var centre = interactPoint.position;
            float half = sash.size.x * .5f - .08f;
            return centre + transform.right * Mathf.Clamp(Vector3.Dot(from - centre, transform.right), -half, half);
        }

        bool Occupied(ChasePlayer[] players)
        {
            // Check even when the open sash has no active collider. Include jumping and escorted players.
            foreach (var p in players)
            {
                var local = sash.transform.InverseTransformPoint(p.transform.position) - sash.center;
                var half = sash.size * .5f;
                if (Mathf.Abs(local.x) < half.x + .4f && Mathf.Abs(local.z) < half.z + .45f &&
                    local.y < half.y && local.y + (p.Crouched.Value ? .88f : 1.8f) > -half.y) return true;
            }
            return false;
        }

        public override string Prompt(ChasePlayer player, ChasePlayer[] players) =>
            !Open.Value ? "E 창문 열기" : Occupied(players) ? "창문 통과 중" : "E 창문 닫기 · 이동 + Space 넘기";

        public override void OnNetworkSpawn()
        {
            Open.OnValueChanged += Apply;
            Apply(false, Open.Value);
        }

        public override void OnNetworkDespawn() => Open.OnValueChanged -= Apply;
        void Apply(bool previous, bool open) => sash.gameObject.SetActive(!open);

        internal override void Use(ChasePlayer player, ChasePlayer[] players, double now, InteriorAction action)
        {
            if (action != Action || player.IsCarrying) return;
            if (Open.Value && Occupied(players))
            {
                player.InteriorNoticeRpc("창문 통과 중");
                return;
            }
            Open.Value = !Open.Value;
            MechanismSoundRpc();
        }

        internal override void ResetInteraction() => Open.Value = false;
    }
}
