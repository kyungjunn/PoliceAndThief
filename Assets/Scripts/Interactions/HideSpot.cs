using Unity.Netcode;
using UnityEngine;

namespace CatchMe
{
    public class HideSpot : InteriorTarget
    {
        public bool underDesk;
        public Transform hideAnchor, exitAnchor, alternateExit, cameraAnchor, hinge;
        public BoxCollider panel;
        public NetworkVariable<bool> PanelOpen = new();
        ChasePlayer occupant;
        const float OpenAngle = 90;

        public override bool CanUse(ChasePlayer player) => !player.Police.Value || !underDesk;
        // Let players operate the wardrobe from beyond the outward swing.
        protected override float ReachRange(RoundConfig rules) => base.ReachRange(rules) + (underDesk ? 0 : .6f);
        protected override bool IsHandleSurface(Collider hit) => !underDesk && hit == panel;

        internal InteriorAction ActionFor(ChasePlayer player)
        {
            if (underDesk) return InteriorAction.Use;
            if (player.Spot == this)
                return PanelOpen.Value ? InteriorAction.CloseWardrobe : InteriorAction.Use;
            if (!PanelOpen.Value) return InteriorAction.OpenWardrobe;
            return player.Police.Value ? InteriorAction.CloseWardrobe : InteriorAction.Use;
        }

        public override string Prompt(ChasePlayer player, ChasePlayer[] players) => ActionFor(player) switch
        {
            InteriorAction.OpenWardrobe => "E 옷장 열기",
            InteriorAction.CloseWardrobe => "E 옷장 닫기",
            _ when player.Spot != this => "E 숨기",
            _ => underDesk ? "E 나오기" : "E 옷장 나가기"
        };

        public override void OnNetworkSpawn()
        {
            PanelOpen.OnValueChanged += SetPanel;
            SetPanel(false, PanelOpen.Value);
        }
        public override void OnNetworkDespawn() => PanelOpen.OnValueChanged -= SetPanel;
        void SetPanel(bool before, bool open)
        {
            if (hinge) hinge.localRotation = Quaternion.Euler(0, open ? OpenAngle : 0, 0);
        }

        bool Clear(ChasePlayer player, Transform marker, ChasePlayer[] players, bool crouch)
        {
            var pos = marker.position;
            const float radius = .36f;
            var bottom = pos + Vector3.up * (radius + .015f);
            var top = pos + Vector3.up * ((crouch ? .88f : 1.8f) - radius);
            if (Physics.CheckCapsule(bottom, top, radius, 1, QueryTriggerInteraction.Ignore) ||
                !Physics.Raycast(bottom, Vector3.down, .51f, 1, QueryTriggerInteraction.Ignore)) return false;
            foreach (var other in players)
            {
                if (other == player) continue;
                var diff = other.transform.position - pos;
                if (Mathf.Abs(diff.y) < 1.8f && diff.x * diff.x + diff.z * diff.z < .78f * .78f) return false;
            }
            return true;
        }

        bool PathClear(Vector3 from, Vector3 to, ChasePlayer player, ChasePlayer[] players)
        {
            var offset = to - from;
            var origin = from + Vector3.up * .47f;
            if (Physics.SphereCast(origin, .34f, offset, out _, offset.magnitude, 1,
                QueryTriggerInteraction.Ignore)) return false;
            foreach (var other in players)
            {
                if (other == player || Mathf.Abs(other.transform.position.y - from.y) > 1.8f) continue;
                var delta = other.transform.position - from;
                var near = offset.normalized * Mathf.Clamp(Vector3.Dot(delta, offset.normalized), 0, offset.magnitude);
                if (Vector3.ProjectOnPlane(delta - near, Vector3.up).sqrMagnitude < .72f * .72f) return false;
            }
            return true;
        }

        Transform Exit(ChasePlayer p, ChasePlayer[] players)
        {
            if (Clear(p, exitAnchor, players, false) && PathClear(hideAnchor.position, exitAnchor.position, p, players)) return exitAnchor;
            if (Clear(p, alternateExit, players, false) && PathClear(hideAnchor.position, alternateExit.position, p, players)) return alternateExit;
            return null;
        }

        internal override void Use(ChasePlayer p, ChasePlayer[] players, double now, InteriorAction action)
        {
            // Keep a delayed press from performing a different action after the panel changes.
            if (!CanUse(p) || action != ActionFor(p)) return;
            if (action != InteriorAction.Use)
            {
                TrySetPanel(p, players, action == InteriorAction.OpenWardrobe);
                return;
            }
            if (p == occupant) { TryExit(p, players, now); return; }
            if (occupant) { p.InteriorNoticeRpc("사용 중"); return; }
            if (now < p.NextHide || !Clear(p, hideAnchor, players, underDesk) ||
                !Exit(p, players) || !PathClear(p.transform.position, hideAnchor.position, p, players)) return;
            occupant = p;
            p.EnterSpot(this, now);
        }

        bool SwingBlocked(ChasePlayer[] players, bool open) =>
            NetworkDoor.SwingBlocked(players, hinge, transform.rotation,
                panel.size.x * panel.transform.lossyScale.x, panel.bounds.max.y - hinge.position.y,
                open ? 0 : OpenAngle, open ? OpenAngle : 0);

        void TrySetPanel(ChasePlayer p, ChasePlayer[] players, bool open)
        {
            if (SwingBlocked(players, open))
            {
                p.InteriorNoticeRpc("옷장 문이 막혔습니다");
                return;
            }
            PanelOpen.Value = open;
            MechanismSoundRpc();
        }

        void TryExit(ChasePlayer player, ChasePlayer[] players, double now)
        {
            bool mustOpen = !underDesk && !PanelOpen.Value;
            if (mustOpen && SwingBlocked(players, true))
            {
                player.InteriorNoticeRpc("옷장 문이 막혔습니다");
                return;
            }
            if (mustOpen)
            {
                // Test the exit against the open panel before committing either change.
                SetPanel(false, true);
                Physics.SyncTransforms();
            }
            var marker = Exit(player, players);
            if (!marker)
            {
                if (mustOpen) SetPanel(true, false);
                player.InteriorNoticeRpc("출구가 막혔습니다");
                return;
            }
            if (mustOpen)
            {
                PanelOpen.Value = true;
                MechanismSoundRpc();
            }
            player.LeaveSpot(now);
            player.Relocate(marker.position);
        }

        internal void Forget(ChasePlayer p)
        {
            if (occupant == p) occupant = null;
        }

        internal override void ResetInteraction()
        {
            if (occupant && occupant.IsSpawned) occupant.LeaveSpot(0);
            occupant = null;
            PanelOpen.Value = false;
        }
    }
}
