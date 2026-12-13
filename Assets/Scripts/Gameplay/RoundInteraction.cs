using UnityEngine;

namespace CatchMe
{
    public partial class RoundController
    {
        void ResolveInteractions(ChasePlayer[] players, double now)
        {
            foreach (var p in players)
            {
                var target = p.PendingTarget;
                p.PendingTarget = null;
                if (!target || !target.IsSpawned || target.gameObject.scene != arena.gameObject.scene ||
                    p.Captured.Value || p.Dragged.Value || p.WantsRescue || p.ActionEndsAt.Value > now) continue;
                var action = p.PendingInteriorAction;
                var spot = p.Spot;
                if (spot)
                {
                    if (spot != target || (action == InteriorAction.ExitHideSpot && now < p.ExitReady)) continue;
                }
                else if ((!p.Police.Value && HasPrisoner.Value && arena.IsNearPoint(p.transform.position,
                    Security.Value == GatePhase.Open, config.rescueRange + .25f)) ||
                    !target.CanUse(p) || !p.Grounded || p.Sliding ||
                    (p.IsCarrying && (target is not NetworkDoor || arena.CheckIntake(p.transform.position, true,
                        config.jailIntakeRange) == ClassicArena.IntakeStatus.Ready))) continue;
                else if (!target.Reachable(p, p.transform.forward, out _))
                {
                    if (target is NetworkWindow) p.InteriorNoticeRpc("창문 가까이에서 창문을 바라보세요");
                    else if (target is NetworkDoor) p.InteriorNoticeRpc("문 가까이에서 문을 바라보세요");
                    continue;
                }
                target.Use(p, players, now, action);
                Physics.SyncTransforms();
            }
        }

        void ResetInteractions()
        {
            if (!arena) return;
            foreach (var target in arena.Targets)
                if (target && target.IsSpawned) target.ResetInteraction();
            foreach (var p in Roster()) p.PendingTarget = null;
        }
    }
}
