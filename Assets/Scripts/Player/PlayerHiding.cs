using Unity.Netcode;
using UnityEngine;

namespace CatchMe
{
    public partial class ChasePlayer
    {
        public NetworkVariable<bool> Crouched = new();
        readonly NetworkVariable<NetworkObjectReference> hidingPlace = new(NoOfficer, NetworkVariableReadPermission.Owner);
        public HideSpot Spot => hidingPlace.Value.TryGet(out var obj, NetworkManager) ? obj.GetComponent<HideSpot>() : null;
        internal double NextHide, ExitReady;
        internal InteriorTarget PendingTarget;
        internal InteriorAction PendingInteriorAction;
        double nextRequest;
        uint interactionSequence;
        Vector3 modelScale;
        float standingHeight, standingStep;
        Vector3 standingCenter;
        public string InteriorNotice { get; private set; }
        public float NoticeUntil { get; private set; }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        public void RequestInteractRpc(int id, uint sequence, NetworkObjectReference reference, InteriorAction action = InteriorAction.Use)
        {
            double now = NetworkManager.ServerTime.FixedTime;
            if (!Accept(id) || Captured.Value || round.State.Value != Phase.Playing ||
                action > InteriorAction.CloseWindow || sequence <= interactionSequence || now < nextRequest || PendingTarget) return;
            interactionSequence = sequence;
            nextRequest = now + .1;
            if (reference.TryGet(out var obj, NetworkManager) && obj.IsSpawned)
            {
                PendingTarget = obj.GetComponent<InteriorTarget>();
                PendingInteriorAction = action;
            }
        }

        [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Server)]
        internal void InteriorNoticeRpc(string message)
        {
            InteriorNotice = message;
            NoticeUntil = Time.unscaledTime + 1;
        }

        const double ExitDelay = .25;

        // The remote owner estimates the hint timer from the replicated transition.
        // The server still enforces its own deadlines in the interaction tick.
        void ObserveSpot(NetworkObjectReference previous, NetworkObjectReference current)
        {
            double now = NetworkManager.ServerTime.Time;
            if (current.Equals(NoOfficer)) NextHide = now + round.config.hideCooldown;
            else ExitReady = now + ExitDelay;
        }

        internal bool HideReady(bool exiting) => NetworkManager.ServerTime.Time >= (exiting ? ExitReady : NextHide);

        internal void EnterSpot(HideSpot spot, double now)
        {
            hidingPlace.Value = spot.NetworkObject;
            Crouched.Value = spot.underDesk;
            ExitReady = now + ExitDelay;
            Relocate(spot.hideAnchor.position);
        }

        internal void LeaveSpot(double now)
        {
            Spot?.Forget(this);
            hidingPlace.Value = NoOfficer;
            Crouched.Value = false;
            NextHide = now + round.config.hideCooldown;
        }

        void ApplyCrouch(bool previous, bool crouched)
        {
            // The motor's automatic step-up would lift the low capsule into the crossbar.
            motor.stepOffset = crouched ? 0 : standingStep;
            motor.height = crouched ? .88f : standingHeight;
            motor.center = crouched ? new Vector3(standingCenter.x, .44f, standingCenter.z) : standingCenter;
            animator.transform.localScale = modelScale * (crouched ? .82f : 1f);
        }
    }
}
