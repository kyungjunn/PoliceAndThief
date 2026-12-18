using System;
using Unity.Netcode;
using UnityEngine;
using Status = CatchMe.RescueTerminal.Status;

namespace CatchMe
{
    public enum GatePhase : byte { Locked, Opening, Open, Closing, Resetting }

    public partial class RoundController
    {
        public NetworkVariable<GatePhase> Security = new();
        public NetworkVariable<double> PhaseEndsAt = new(), LastReleaseAt = new(-100), InnerReadyAt = new();
        public NetworkVariable<float> ClosingFrom = new(1);
        public NetworkVariable<bool> Rescuing = new();
        public NetworkVariable<double> LastDepositAt = new(-100);
        // Room settings stay fixed until the lobby reopens, even if an officer leaves.
        public RescueTiming RescueRules => config.RescueFor(PoliceCount);
        readonly RescueTerminal.Hold inner = new();
        RescueTerminal.Hold[] hacking = Array.Empty<RescueTerminal.Hold>();

        void ResetSecurity()
        {
            foreach (var hold in hacking) hold.Cancel();
            inner.Cancel();
            Security.Value = GatePhase.Locked;
            PhaseEndsAt.Value = InnerReadyAt.Value = 0;
            LastDepositAt.Value = LastReleaseAt.Value = -100;
            Rescuing.Value = false;
            ClosingFrom.Value = 1;
        }

        public float ShutterFraction(double now)
        {
            float left = (float)(PhaseEndsAt.Value - now) / config.gateTravel;
            return Security.Value switch
            {
                GatePhase.Opening => Mathf.Clamp01(1 - left),
                GatePhase.Open => 1,
                GatePhase.Closing => Mathf.Clamp(left, 0, ClosingFrom.Value),
                _ => 0
            };
        }

        public float GrilleFraction(double now)
        {
            double age = now - LastReleaseAt.Value;
            if (age < 0 || age >= config.grilleCycle) return 0;
            float t = (float)age / config.grilleCycle;
            return Mathf.Clamp01(Mathf.Min(t, 1 - t) * 4);
        }

        void ChangeGate(GatePhase phase, double end)
        {
            Security.Value = phase;
            PhaseEndsAt.Value = end;
            Debug.Log($"[Classic] round={RoundId.Value} gate={phase} until={end:F2}");
        }

        void CloseGate(double now)
        {
            ClosingFrom.Value = ShutterFraction(now);
            inner.Cancel();
            Rescuing.Value = false;
            ChangeGate(GatePhase.Closing, now + config.gateTravel * ClosingFrom.Value);
        }

        Status Approach(ChasePlayer player, Transform point, double now)
        {
            if (player.Sliding) return Status.Sliding;
            if (!player.Grounded) return Status.Airborne;
            return RescueTerminal.CheckApproach(point.position, player.transform.position,
                player.transform.forward, config.rescueRange);
        }

        void AdvanceHold(RescueTerminal.Hold hold, Transform[] points, int first, int count,
            ChasePlayer[] players, double now, float duration, bool allowStart)
        {
            var user = hold.User;
            if (user && (!user.IsSpawned || !user.WantsRescue || user.HoldInterrupted ||
                Approach(user, points[hold.Slot], now) != Status.Holding))
            {
                Debug.Log($"[Classic] round={RoundId.Value} hold_cancel slot={hold.Slot} player={user.OwnerClientId} reason={(!user.IsSpawned || !user.WantsRescue || user.HoldInterrupted ? "input/state" : Approach(user, points[hold.Slot], now).ToString())}");
                hold.Cancel();
            }
            if (hold.User || !allowStart) return;
            for (int slot = first; slot < first + count; slot++)
                foreach (var p in players)
                {
                    if (!p.WantsRescue || p.HoldInterrupted || p.ActionEndsAt.Value > 0 ||
                        Approach(p, points[slot], now) != Status.Holding) continue;
                    hold.Begin(p, slot, now, duration);
                    Debug.Log($"[Classic] round={RoundId.Value} hold_start gate={Security.Value} slot={slot} player={p.OwnerClientId} at={now:F2}");
                    return;
                }
        }

        void UpdateRescue(ChasePlayer[] players, double now)
        {
            var timing = RescueRules;
            while (jail.Count > 0 && (!jail.Peek() || !jail.Peek().IsSpawned || !jail.Peek().Captured.Value)) jail.Dequeue();
            HasPrisoner.Value = jail.Count > 0;
            switch (Security.Value)
            {
                case GatePhase.Locked:
                    for (int i = 0; i < hacking.Length; i++)
                    {
                        if (!HasPrisoner.Value) { hacking[i].Cancel(); continue; }
                        AdvanceHold(hacking[i], arena.terminals, i, 1, players, now, timing.hackTime, true);
                        if (!hacking[i].Complete(now)) continue;
                        foreach (var hold in hacking) hold.Cancel();
                        ChangeGate(GatePhase.Opening, now + config.gateTravel);
                        break;
                    }
                    break;
                case GatePhase.Opening:
                    if (!HasPrisoner.Value) CloseGate(now);
                    else if (now >= PhaseEndsAt.Value) ChangeGate(GatePhase.Open, now + timing.openSeconds);
                    break;
                case GatePhase.Open:
                    if (now >= PhaseEndsAt.Value || (!HasPrisoner.Value && now >= LastReleaseAt.Value + config.grilleCycle))
                    {
                        CloseGate(now);
                        break;
                    }
                    if (!HasPrisoner.Value || now < InnerReadyAt.Value) break;
                    AdvanceHold(inner, arena.directRescuePoints, 0, arena.directRescuePoints.Length, players, now,
                        timing.rescueTime, timing.CanStartRescue(PhaseEndsAt.Value - now));
                    Rescuing.Value = inner.User;
                    if (inner.Complete(now))
                    {
                        var freed = jail.Dequeue();
                        freed.Captured.Value = false;
                        freed.Relocate(arena.ReleasePosition(players));
                        freed.OnReleased(now, config);
                        inner.User.Rescues.Value++;
                        TotalRescues.Value++;
                        Debug.Log($"[Classic] round={RoundId.Value} release={freed.OwnerClientId} at={now:F2} wait={now-freed.JailedAt:F2}");
                        LastReleaseAt.Value = now;
                        InnerReadyAt.Value = now + timing.rescueCooldown;
                        HasPrisoner.Value = jail.Count > 0;
                        inner.Cancel();
                        Rescuing.Value = false;
                    }
                    break;
                case GatePhase.Closing:
                    if (now >= PhaseEndsAt.Value) ChangeGate(GatePhase.Resetting, now + config.resetSeconds);
                    break;
                case GatePhase.Resetting:
                    if (now >= PhaseEndsAt.Value) ChangeGate(GatePhase.Locked, 0);
                    break;
            }
            foreach (var p in players)
            {
                var status = Status.None;
                if (p.WantsRescue && HasPrisoner.Value)
                {
                    bool direct = Security.Value == GatePhase.Open;
                    int slot = arena.NearestPoint(p.transform.position, direct, out var point);
                    status = Approach(p, point, now);
                    if (status == Status.Holding)
                    {
                        if (direct && inner.User != p && !timing.CanStartRescue(PhaseEndsAt.Value - now)) status = Status.TooLate;
                        else if (direct && now < InnerReadyAt.Value || !direct && Security.Value != GatePhase.Locked) status = Status.CoolingDown;
                        else if ((direct ? inner : hacking[slot]).User is ChasePlayer other && other != p) status = Status.Busy;
                    }
                }
                p.RescueStatus.Value = status;
                p.HoldInterrupted = false;
            }
            arena.Station.ApplyGates(ShutterFraction(now), GrilleFraction(now));
            // Clear both door sweep volumes before a closing leaf can trap an active capsule.
            if (Security.Value == GatePhase.Closing || (now > LastReleaseAt.Value + config.grilleCycle * .65f &&
                now <= LastReleaseAt.Value + config.grilleCycle + .1f))
                foreach (var p in players)
                    if (!p.Captured.Value && !p.Dragged.Value && arena.Station.InDoorway(p.transform.position))
                        p.Relocate(arena.ReleasePosition(players));
        }
    }
}
