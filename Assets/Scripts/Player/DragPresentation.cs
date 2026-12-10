using UnityEngine;

namespace CatchMe
{
    public class DragPresentation : MonoBehaviour
    {
        public Material tetherMaterial;
        ChasePlayer player;
        Transform model, rightHand;
        Vector3 restPosition;
        Quaternion restRotation;
        LineRenderer tether;
        bool prone;

        void Awake()
        {
            player = GetComponent<ChasePlayer>();
            model = player.animator.transform;
            model.gameObject.AddComponent<PrisonerPose>();
            rightHand = player.animator.GetBoneTransform(HumanBodyBones.RightHand);
            restPosition = model.localPosition;
            restRotation = model.localRotation;
        }

        void LateUpdate()
        {
            if (!player.IsSpawned) return;

            bool isDragged = player.Dragged.Value;
            if (prone != isDragged)
            {
                prone = isDragged;
                model.localRotation = prone ? restRotation * Quaternion.Euler(72, 0, 0) : restRotation;
                model.localPosition = prone ? restPosition + Vector3.back * .55f + Vector3.up * .13f : restPosition;
            }

            if (!rightHand || !isDragged || !player.EscortingOfficer.Value.TryGet(out var target, player.NetworkManager) ||
                !target.TryGetComponent<DragPresentation>(out var officer) || !officer.rightHand)
            {
                if (tether) tether.enabled = false;
                return;
            }

            if (!tether)
            {
                tether = new GameObject("Drag tether").AddComponent<LineRenderer>();
                tether.transform.SetParent(transform, false);
                tether.sharedMaterial = tetherMaterial;
                tether.positionCount = 2;
                tether.widthMultiplier = .035f;
                tether.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                tether.receiveShadows = false;
            }
            tether.enabled = true;
            tether.SetPosition(0, rightHand.position);
            tether.SetPosition(1, officer.rightHand.position);
        }
    }
}
