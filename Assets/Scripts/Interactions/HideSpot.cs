using Unity.Netcode;
using UnityEngine;

namespace CatchMe
{
    public class HideSpot : InteriorTarget
    {
        public bool underDesk;
        public Transform hideAnchor, exitAnchor, alternateExit, cameraAnchor, hinge;
        public BoxCollider panel;
        public Transform rightHinge;
        public BoxCollider rightPanel;
        public NetworkVariable<bool> PanelOpen = new();
        ChasePlayer occupant;
        const float OpenAngle = 90;

        public override bool CanUse(ChasePlayer player) => !player.Police.Value || !underDesk;
        // Let players operate the wardrobe from beyond the outward swing.
        protected override float ReachRange(RoundConfig rules) => base.ReachRange(rules) + (underDesk ? 0 : .6f);
        protected override bool IsHandleSurface(Collider hit) => !underDesk && (hit == panel || hit == rightPanel);

        internal InteriorAction PanelAction => PanelOpen.Value ? InteriorAction.CloseWardrobe : InteriorAction.OpenWardrobe;

        internal InteriorAction? HideAction(ChasePlayer player)
        {
            if (player.Police.Value) return null;
            if (player.Spot == this) return InteriorAction.ExitHideSpot;
            return underDesk || PanelOpen.Value ? InteriorAction.EnterHideSpot : null;
        }

        public override string Prompt(ChasePlayer player, ChasePlayer[] players)
        {
            var hide = HideAction(player);
            bool ready = hide.HasValue && player.HideReady(hide == InteriorAction.ExitHideSpot);
            if (underDesk)
            {
                if (!ready) return hide == InteriorAction.ExitHideSpot ? "숨는 중" : "은신 대기";
                return hide == InteriorAction.ExitHideSpot ? "T 나오기" : "T 숨기";
            }
            if (!ready) hide = null;
            if (SwingBlocked(players, !PanelOpen.Value))
            {
                if (!PanelOpen.Value || hide == null) return "옷장 문이 막혔습니다";
                return hide == InteriorAction.ExitHideSpot ? "옷장 문이 막혔습니다 · T 나오기" : "옷장 문이 막혔습니다 · T 숨기";
            }
            if (!PanelOpen.Value) return hide == null ? "E 옷장 열기" : "E 옷장 열기 · T 나오기";
            if (!ready && !player.Police.Value && player.Spot != this) return "E 옷장 닫기 · 은신 대기";
            return hide switch
            {
                InteriorAction.ExitHideSpot => "E 옷장 닫기 · T 나오기",
                InteriorAction.EnterHideSpot => "E 옷장 닫기 · T 숨기",
                _ => "E 옷장 닫기"
            };
        }

        public override void OnNetworkSpawn()
        {
            PanelOpen.OnValueChanged += SetPanel;
            SetPanel(false, PanelOpen.Value);
        }
        public override void OnNetworkDespawn() => PanelOpen.OnValueChanged -= SetPanel;
        void SetPanel(bool before, bool open)
        {
            if (hinge) hinge.localRotation = Quaternion.Euler(0, open ? OpenAngle : 0, 0);
            if (rightHinge) rightHinge.localRotation = Quaternion.Euler(0, open ? -OpenAngle : 0, 0);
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
            if (!CanUse(p)) return;
            if (!underDesk && action == PanelAction)
            {
                TrySetPanel(p, players, action == InteriorAction.OpenWardrobe);
                return;
            }
            if (action != HideAction(p)) return;
            if (action == InteriorAction.ExitHideSpot)
            {
                if (p == occupant) TryExit(p, players, now);
                return;
            }
            if (occupant) { p.InteriorNoticeRpc("사용 중"); return; }
            if (now < p.NextHide) { p.InteriorNoticeRpc("잠시 후 다시 숨을 수 있습니다"); return; }
            if (!Clear(p, hideAnchor, players, underDesk) || !Exit(p, players) ||
                !PathClear(p.transform.position, hideAnchor.position, p, players))
            {
                p.InteriorNoticeRpc("은신처 입구가 막혔습니다");
                return;
            }
            occupant = p;
            p.EnterSpot(this, now);
        }

        bool SwingBlocked(ChasePlayer[] players, bool open)
        {
            // The right leaf starts along -X. Both free ends swing toward local -Z.
            bool Blocked(Transform pivot, BoxCollider leaf, Quaternion closed, float angle) =>
                NetworkDoor.SwingBlocked(players, pivot, closed, leaf.size.x * leaf.transform.lossyScale.x,
                    leaf.bounds.max.y - pivot.position.y, open ? 0 : angle, open ? angle : 0);

            return Blocked(hinge, panel, transform.rotation, OpenAngle) ||
                (rightHinge && Blocked(rightHinge, rightPanel, transform.rotation * Quaternion.Euler(0, 180, 0), -OpenAngle));
        }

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
