using Unity.Netcode;
using UnityEngine;

namespace CatchMe
{
    public enum InteriorAction : byte { Use, OpenWardrobe, CloseWardrobe, OpenDoor, CloseDoor, EnterHideSpot, ExitHideSpot, OpenWindow, CloseWindow }

    public abstract class InteriorTarget : NetworkBehaviour
    {
        public Transform interactPoint;
        public AudioSource mechanism;

        public bool Reachable(ChasePlayer player, Vector3 forward, out float distance)
        {
            var from = player.transform.position + Vector3.up;
            distance = float.PositiveInfinity;
            var rules = player.Round.config;
            float range = ReachRange(rules);
            var delta = ReachPoint(from, forward, range) - from;
            if (!IsSpawned || delta.sqrMagnitude > range * range ||
                Vector3.Angle(forward, Vector3.ProjectOnPlane(delta, Vector3.up)) > rules.interactionHalfAngle)
                return false;
            distance = delta.magnitude;
            return !Physics.Raycast(from, delta, out var hit, distance, 1, QueryTriggerInteraction.Ignore) ||
                IsHandleSurface(hit.collider);
        }

        protected virtual Vector3 ReachPoint(Vector3 from, Vector3 forward, float range) => interactPoint.position;
        protected virtual float ReachRange(RoundConfig rules) => rules.interactionRange;
        protected virtual bool IsHandleSurface(Collider hit) => false;
        public virtual bool CanUse(ChasePlayer player) => true;
        public abstract string Prompt(ChasePlayer player, ChasePlayer[] players);
        internal abstract void Use(ChasePlayer player, ChasePlayer[] roster, double now, InteriorAction action);
        internal virtual void Advance(ChasePlayer[] roster, double now) { }
        internal abstract void ResetInteraction();

        [Rpc(SendTo.ClientsAndHost, InvokePermission = RpcInvokePermission.Server)]
        protected void MechanismSoundRpc()
        {
            if (!mechanism) return;
            mechanism.Play();
            SpatialOcclusion.Listen(mechanism, 1);
        }
    }
}
