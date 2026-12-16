using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CatchMe
{
    public class LobbyMemberMenu : MonoBehaviour
    {
        public RectTransform overlay, transferButton;
        public Text transferLabel;
        ChasePlayer target;
        uint revision;

        bool CanTransfer(ChasePlayer member)
        {
            if (!member || !member.IsSpawned || GetComponent<RoomSettingsPanel>().IsOpen) return false;
            var round = member.Round;
            return round && round.IsSpawned && round.State.Value == Phase.Waiting &&
                round.RoomLeader.Value == round.NetworkManager.LocalClientId &&
                member.OwnerClientId != round.RoomLeader.Value;
        }

        public void Open(ChasePlayer member, Vector2 screenPosition)
        {
            if (!CanTransfer(member)) return;
            target = member;
            revision = member.Round.LobbyRevision.Value;
            transferLabel.text = $"플레이어 {member.OwnerClientId + 1}에게 방장 위임";
            overlay.gameObject.SetActive(true);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(overlay, screenPosition, null, out var at);
            var bounds = overlay.rect;
            var size = transferButton.rect.size;
            // The menu button is anchored at the overlay pivot with a top-left pivot of its own.
            transferButton.anchoredPosition = new Vector2(
                Mathf.Clamp(at.x, bounds.xMin, bounds.xMax - size.x),
                Mathf.Clamp(at.y, bounds.yMin + size.y, bounds.yMax));
        }

        public void Transfer()
        {
            if (CanTransfer(target) && target.Round.LobbyRevision.Value == revision)
                target.Round.TransferLeaderRpc(target.OwnerClientId, revision);
            Close();
        }

        public void Close()
        {
            target = null;
            overlay.gameObject.SetActive(false);
        }

        void Update()
        {
            if (overlay.gameObject.activeSelf && (!CanTransfer(target) ||
                target.Round.LobbyRevision.Value != revision || Keyboard.current?.escapeKey.wasPressedThisFrame == true))
                Close();
        }
    }
}
