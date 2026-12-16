using System.Collections.Generic;
using UnityEngine;

namespace CatchMe
{
    public partial class RoundController
    {
        sealed class Escort
        {
            public ChasePlayer officer;
            public readonly List<ChasePlayer> prisoners = new();
            public double nextEscapeCheck;
        }

        readonly Dictionary<ulong, Escort> escorts = new();

        void AttachPrisoner(ChasePlayer officer, ChasePlayer prisoner, double now)
        {
            if (!escorts.TryGetValue(officer.OwnerClientId, out var group))
                escorts.Add(officer.OwnerClientId, group = new Escort { officer = officer });
            group.prisoners.Add(prisoner);
            prisoner.EscortingOfficer.Value = new Unity.Netcode.NetworkObjectReference(officer.NetworkObject);
            prisoner.Dragged.Value = true;
            prisoner.Relocate(DragPosition(officer, group.prisoners.Count - 1));
            EscortChanged(group, now);
        }

        void EscortChanged(Escort group, double now)
        {
            int count = group.prisoners.Count;
            if (group.officer && group.officer.IsSpawned) group.officer.EscortedCount.Value = count;
            if (count < config.escapeRequiredCapturedCount) group.nextEscapeCheck = 0;
            else if (group.nextEscapeCheck == 0) group.nextEscapeCheck = now + config.escapeCheckInterval;
        }

        Vector3 DragPosition(ChasePlayer officer, int slot)
        {
            var root = officer.transform;
            var offset = root.TransformDirection(new Vector3(slot % 2 == 0 ? .56f : -.56f, 0, -1.04f - slot / 2 * 1.15f));
            var direction = offset.normalized;
            var origin = root.position + Vector3.up * .48f;
            float distance = offset.magnitude;
            if (Physics.SphereCast(origin, .32f, direction, out var wall, distance, 1, QueryTriggerInteraction.Ignore))
                distance = Mathf.Max(0, wall.distance - .05f);
            var position = root.position + direction * distance;
            if (Physics.Raycast(position + Vector3.up * .4f, Vector3.down, out var ground, 2.4f, 1, QueryTriggerInteraction.Ignore))
                position.y = ground.point.y + .06f;
            return position;
        }

        void UpdateEscort(ChasePlayer[] players, double now)
        {
            foreach (var group in escorts.Values)
            {
                var carrier = group.officer;
                if (group.prisoners.Count == 0) continue;
                if (!carrier || !carrier.IsSpawned) { DropGroup(group, players, false); continue; }
                for (int i = 0; i < group.prisoners.Count; i++)
                {
                    var position = DragPosition(carrier, i);
                    var facing = carrier.transform.position - position;
                    facing.y = 0;
                    group.prisoners[i].transform.SetPositionAndRotation(position,
                        facing.sqrMagnitude > .01f ? Quaternion.LookRotation(facing) : carrier.transform.rotation);
                }
                if (group.nextEscapeCheck == 0 || now < group.nextEscapeCheck) continue;
                group.nextEscapeCheck = now + config.escapeCheckInterval;
                if (config.escapeProbability <= 0 ||
                    (config.escapeProbability < 1 && Random.value >= config.escapeProbability)) continue;
                carrier.EscapeNoticeRpc();
                DropGroup(group, players, true);
            }
        }

        static void Detach(ChasePlayer prisoner, Vector3 position)
        {
            prisoner.Dragged.Value = false;
            prisoner.EscortingOfficer.Value = ChasePlayer.NoOfficer;
            prisoner.Relocate(position);
        }

        bool DepositPrisoner(ChasePlayer officer, ChasePlayer[] players, double now)
        {
            if (!escorts.TryGetValue(officer.OwnerClientId, out var group) || group.prisoners.Count == 0 ||
                arena.CheckIntake(officer.transform.position, officer.Grounded, config.jailIntakeRange) != ClassicArena.IntakeStatus.Ready)
                return false;
            var prisoner = group.prisoners[0];
            if (!arena.TryPrisonerPosition(players, prisoner, out var spot))
            {
                officer.InteriorNoticeRpc("감옥에 빈자리가 없어요. 잠시 후 다시 시도하세요.");
                return false;
            }
            group.prisoners.RemoveAt(0);
            prisoner.Captured.Value = true;
            Detach(prisoner, spot);
            prisoner.JailedAt = LastDepositAt.Value = now;
            jail.Enqueue(prisoner);
            officer.Deposits.Value++;
            TotalDeposits.Value++;
            EscortChanged(group, now);
            return true;
        }

        void DropGroup(Escort group, ChasePlayer[] players, bool escaped)
        {
            foreach (var prisoner in group.prisoners)
            {
                if (!prisoner || !prisoner.IsSpawned || !prisoner.Dragged.Value) continue;
                Detach(prisoner, arena.DropPosition(prisoner, players));
                if (escaped) prisoner.EscapeNoticeRpc();
            }
            group.prisoners.Clear();
            EscortChanged(group, 0);
        }

        void ClearEscort()
        {
            var players = Roster();
            foreach (var group in escorts.Values) DropGroup(group, players, false);
            escorts.Clear();
        }

        void DisconnectEscort(ulong id)
        {
            if (escorts.Remove(id, out var leaving)) DropGroup(leaving, Roster(), false);
            foreach (var group in escorts.Values)
                if (group.prisoners.RemoveAll(p => !p || !p.IsSpawned || p.OwnerClientId == id) > 0)
                    EscortChanged(group, NetworkManager.ServerTime.FixedTime);
        }
    }
}
