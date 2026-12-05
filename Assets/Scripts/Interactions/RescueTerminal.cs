using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace CatchMe
{
    public class RescueTerminal : NetworkBehaviour
    {
        public const ulong Free = ulong.MaxValue;
        public NetworkVariable<ulong> Operator = new(Free);
        public NetworkVariable<double> CompletesAt = new(), ReadyAt = new();

        public enum Status : byte
        {
            None, TooFar, TurnToward, Blocked, Protected, Dashing, CoolingDown, Busy, Holding
        }

        public float DistanceFrom(ChasePlayer player) =>
            Vector3.Distance(player.transform.position + Vector3.up, transform.position);

        public Status CheckApproach(Vector3 playerPosition, Vector3 forward, float range)
        {
            Vector3 chest = playerPosition + Vector3.up;
            Vector3 to = transform.position - chest;
            if (to.sqrMagnitude > range * range) return Status.TooFar;
            if (!ClassicArena.Visible(chest, transform.position)) return Status.Blocked;
            to.y = 0;
            if (to.sqrMagnitude > .01f && Vector3.Dot(forward, to) <= 0) return Status.TurnToward;
            return Status.Holding;
        }

        public Status Evaluate(ChasePlayer player, double now, RoundConfig config)
        {
            if (now < player.ProtectedUntil.Value) return Status.Protected;
            if (player.Dashing(now)) return Status.Dashing;
            if (now < ReadyAt.Value) return Status.CoolingDown;
            if (Operator.Value != Free && Operator.Value != player.OwnerClientId) return Status.Busy;
            return CheckApproach(player.transform.position, player.transform.forward, config.rescueRange);
        }

        bool Eligible(ChasePlayer player, double now, RoundConfig config) =>
            player.WantsRescue && Evaluate(player, now, config) == Status.Holding;

        public void Step(ChasePlayer[] players, Queue<ChasePlayer> jail, ClassicArena arena, double now, RoundConfig c)
        {
            while (jail.Count > 0 && (!jail.Peek() || !jail.Peek().IsSpawned)) jail.Dequeue();
            if (now < ReadyAt.Value || jail.Count == 0) { Cancel(); return; }

            var user = System.Array.Find(players, p => p.OwnerClientId == Operator.Value);
            if (user == null || !Eligible(user, now, c))
            {
                Cancel();
                user = System.Array.Find(players, p => Eligible(p, now, c));
                if (!user) return;
                Operator.Value = user.OwnerClientId;
                CompletesAt.Value = now + c.rescueTime;
            }
            if (now < CompletesAt.Value) return;
            var freed = jail.Dequeue();
            freed.Captured.Value = false;
            freed.ProtectedUntil.Value = now + c.protection;
            freed.Relocate(arena.ReleasePosition(players));
            user.Rescues.Value++;
            ReadyAt.Value = now + c.rescueCooldown;
            Cancel();
        }

        public void Cancel()
        {
            Operator.Value = Free;
            CompletesAt.Value = 0;
        }
    }
}
