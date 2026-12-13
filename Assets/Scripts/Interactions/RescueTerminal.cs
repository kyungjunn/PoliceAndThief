using Unity.Netcode;
using UnityEngine;

namespace CatchMe
{
    public class RescueTerminal : NetworkBehaviour
    {
        public Renderer statusLamp;
        RoundController round;
        MaterialPropertyBlock tint;
        public override void OnNetworkSpawn()
        {
            round = FindFirstObjectByType<RoundController>();
            tint = new MaterialPropertyBlock();
        }

        void Update()
        {
            if (!round || !round.IsSpawned || !statusLamp) return;
            var color = round.Security.Value == GatePhase.Open ? PoliceStation.OpenColor :
                round.Security.Value == GatePhase.Resetting ? PoliceStation.LockedColor : new Color(.18f, .85f, .7f);
            tint.SetColor("_BaseColor", color);
            statusLamp.SetPropertyBlock(tint);
        }

        public enum Status : byte { None, TooFar, TurnToward, Blocked, Airborne, Sliding, CoolingDown, Busy, Holding, TooLate }

        public static Status CheckApproach(Vector3 target, Vector3 feet, Vector3 forward, float range)
        {
            Vector3 chest = feet + Vector3.up;
            var delta = target - chest;
            if (delta.sqrMagnitude > range * range) return Status.TooFar;
            if (!ClassicArena.Visible(chest, target)) return Status.Blocked;
            delta.y = 0;
            if (delta.sqrMagnitude > .01f && Vector3.Dot(forward, delta.normalized) < .5f) return Status.TurnToward;
            return Status.Holding;
        }

        // Each outside station owns its server-side hold. Both inner keypads share one hold.
        internal sealed class Hold
        {
            public ChasePlayer User { get; private set; }
            public int Slot { get; private set; }
            double ends;

            public void Begin(ChasePlayer player, int slot, double now, float seconds)
            {
                User = player;
                Slot = slot;
                ends = now + seconds;
                player.ActionEndsAt.Value = ends;
            }

            public bool Complete(double now) => User && now >= ends;

            public void Cancel()
            {
                if (User && User.IsSpawned) User.ActionEndsAt.Value = 0;
                User = null;
                ends = 0;
            }
        }
    }
}
