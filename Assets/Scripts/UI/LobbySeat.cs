using UnityEngine;
using UnityEngine.EventSystems;

namespace CatchMe
{
    // Only the visual moves. The server-owned capsule stays at its lobby slot.
    public class LobbySeat : MonoBehaviour, IPointerClickHandler
    {
        public RectTransform characterAnchor, crown;
        [Min(0)] public float crownHeight = 1.9f;
        ChasePlayer occupant;
        Camera view;
        Vector3 originalOffset, lastRoot, lastAnchor;
        int width, height;
        bool dirty;

        void OnEnable() => Canvas.willRenderCanvases += Align;
        void OnDisable()
        {
            Canvas.willRenderCanvases -= Align;
            Bind(null, false, null);
        }

        public void OnPointerClick(PointerEventData pointer)
        {
            if (pointer.button == PointerEventData.InputButton.Right && occupant)
                GetComponentInParent<LobbyMemberMenu>().Open(occupant, pointer.position);
        }

        public void VacateIfChanged(ChasePlayer next)
        {
            if (occupant != next) Bind(null, false, null);
        }

        public void Bind(ChasePlayer player, bool leader, Camera lobbyCamera)
        {
            if (occupant != player)
            {
                if (occupant) occupant.animator.transform.localPosition = originalOffset;
                occupant = player;
                if (player) originalOffset = player.animator.transform.localPosition;
                dirty = true;
            }
            if (view != lobbyCamera) dirty = true;
            view = lobbyCamera;
            if (crown && crown.gameObject.activeSelf != leader) crown.gameObject.SetActive(leader);
        }

        void OnRectTransformDimensionsChange() => dirty = true;

        void Align()
        {
            if (!occupant || !view) return;
            var root = occupant.transform;
            var anchor = characterAnchor.position;
            if (!dirty && lastRoot == root.position && lastAnchor == anchor &&
                width == view.pixelWidth && height == view.pixelHeight) return;
            dirty = false;
            lastRoot = root.position;
            lastAnchor = anchor;
            width = view.pixelWidth;
            height = view.pixelHeight;
            // TeamLobby uses a Screen Space Overlay canvas and an orthographic world camera.
            var pixel = RectTransformUtility.WorldToScreenPoint(null, anchor);
            var feet = view.ScreenToWorldPoint(new Vector3(pixel.x, pixel.y, view.WorldToScreenPoint(root.position).z));
            occupant.animator.transform.position = feet + root.TransformVector(originalOffset);
            var head = view.WorldToScreenPoint(feet + Vector3.up * crownHeight);
            RectTransformUtility.ScreenPointToWorldPointInRectangle((RectTransform)crown.parent, head, null, out var crownPosition);
            crown.position = crownPosition;
        }
    }
}
