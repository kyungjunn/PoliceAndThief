using System.Collections.Generic;
using UnityEngine;

namespace CatchMe
{
    // Classic has one officer. This ordered list contains only that officer's in-transit prisoners.
    public partial class RoundController
    {
        readonly List<ChasePlayer> escorts = new();
        ChasePlayer carrier;
        double nextEscapeCheck;

        void AttachPrisoner(ChasePlayer officer, ChasePlayer prisoner, double now)
        {
            carrier = officer;
            escorts.Add(prisoner);
            prisoner.EscortingOfficer.Value = new Unity.Netcode.NetworkObjectReference(officer.NetworkObject);
            prisoner.Dragged.Value = true;
            prisoner.Relocate(DragPosition(officer, escorts.Count - 1));
            EscortChanged(now);
        }

        void EscortChanged(double now)
        {
            if (carrier && carrier.IsSpawned) carrier.EscortedCount.Value = escorts.Count;
            if (escorts.Count < config.escapeRequiredCapturedCount) nextEscapeCheck = 0;
            else if (nextEscapeCheck == 0) nextEscapeCheck = now + config.escapeCheckInterval;
            if (escorts.Count == 0) carrier = null;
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

        void UpdateEscort(double now)
        {
            if (escorts.Count == 0) return;
            if (!carrier || !carrier.IsSpawned) { ClearEscort(); return; }
            for (int i = 0; i < escorts.Count; i++)
            {
                var prisoner = escorts[i];
                var position = DragPosition(carrier, i);
                var facing = carrier.transform.position - position;
                facing.y = 0;
                prisoner.transform.SetPositionAndRotation(position,
                    facing.sqrMagnitude > .01f ? Quaternion.LookRotation(facing) : carrier.transform.rotation);
            }
            if (nextEscapeCheck == 0 || now < nextEscapeCheck) return;
            nextEscapeCheck = now + config.escapeCheckInterval;
            if (escorts.Count < config.escapeRequiredCapturedCount || config.escapeProbability <= 0 ||
                (config.escapeProbability < 1 && Random.value >= config.escapeProbability)) return;
            carrier.EscapeNoticeRpc();
            ClearEscort(true);
        }

        static void Detach(ChasePlayer prisoner, Vector3 position)
        {
            prisoner.Dragged.Value = false;
            prisoner.EscortingOfficer.Value = ChasePlayer.NoOfficer;
            prisoner.Relocate(position);
        }

        void DepositPrisoner(ChasePlayer[] players, double now)
        {
            var prisoner = escorts[0];
            escorts.RemoveAt(0);
            prisoner.Captured.Value = true;
            Detach(prisoner, arena.PrisonerPosition(players, prisoner));
            prisoner.JailedAt = LastDepositAt.Value = now;
            jail.Enqueue(prisoner);
            EscortChanged(now);
        }

        void ClearEscort(bool escaped = false)
        {
            foreach (var prisoner in escorts)
            {
                if (!prisoner || !prisoner.IsSpawned || !prisoner.Dragged.Value || prisoner.Captured.Value) continue;
                Detach(prisoner, prisoner.transform.position);
                if (escaped) prisoner.EscapeNoticeRpc();
            }
            escorts.Clear();
            EscortChanged(NetworkManager.ServerTime.FixedTime);
        }

        void DisconnectEscort(ulong id)
        {
            if (escorts.Count == 0) return;
            if (!carrier || !carrier.IsSpawned || carrier.OwnerClientId == id) { ClearEscort(); return; }
            if (escorts.RemoveAll(p => !p || !p.IsSpawned || p.OwnerClientId == id) > 0)
                EscortChanged(NetworkManager.ServerTime.FixedTime);
        }
    }
}
