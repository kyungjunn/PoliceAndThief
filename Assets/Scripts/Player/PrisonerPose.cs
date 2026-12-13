using UnityEngine;

namespace CatchMe
{
    // The Animator runs on the MINIMO model, separately from the network player root.
    public class PrisonerPose : MonoBehaviour
    {
        Animator body;
        ChasePlayer player;
        Transform left, right, leftForearm, rightForearm;
        LineRenderer leftCuff, rightCuff, chain;
        TrailRenderer boost;
        bool cuffed, handsBound, feetPlanted;

        void Awake()
        {
            body = GetComponent<Animator>();
            player = GetComponentInParent<ChasePlayer>();
            left = body.GetBoneTransform(HumanBodyBones.LeftHand);
            right = body.GetBoneTransform(HumanBodyBones.RightHand);
            leftForearm = body.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            rightForearm = body.GetBoneTransform(HumanBodyBones.RightLowerArm);
        }

        void OnAnimatorIK(int layer)
        {
            if (player.IsSpawned && player.Crouched.Value)
            {
                // Plant the feet while lowering the hips. The humanoid solver bends both knees.
                var stance = player.transform;
                bool slide = player.Sliding;
                body.bodyPosition -= stance.up * (slide ? .63f : .58f);
                if (slide) body.bodyRotation = Quaternion.AngleAxis(-48, stance.right) * body.bodyRotation;
                PlantFoot(AvatarIKGoal.LeftFoot, stance.TransformPoint(new Vector3(-.14f, .08f, slide ? .55f : .14f)));
                PlantFoot(AvatarIKGoal.RightFoot, stance.TransformPoint(new Vector3(.14f, .08f, slide ? .35f : .14f)));
                feetPlanted = true;
            }
            else if (feetPlanted)
            {
                body.SetIKPositionWeight(AvatarIKGoal.LeftFoot, 0);
                body.SetIKPositionWeight(AvatarIKGoal.RightFoot, 0);
                feetPlanted = false;
            }
            if (!player.IsSpawned || !player.Captured.Value)
            {
                if (handsBound)
                {
                    body.SetIKPositionWeight(AvatarIKGoal.LeftHand, 0);
                    body.SetIKPositionWeight(AvatarIKGoal.RightHand, 0);
                    handsBound = false;
                }
                return;
            }
            handsBound = true;
            var root = player.transform;
            var centre = root.position + root.up * 1.02f + root.forward * .32f;
            SetHand(AvatarIKGoal.LeftHand, centre - root.right * .095f);
            SetHand(AvatarIKGoal.RightHand, centre + root.right * .095f);
        }

        void PlantFoot(AvatarIKGoal foot, Vector3 position)
        {
            body.SetIKPositionWeight(foot, 1);
            body.SetIKPosition(foot, position);
        }

        void SetHand(AvatarIKGoal hand, Vector3 target)
        {
            body.SetIKPositionWeight(hand, 1);
            body.SetIKPosition(hand, target);
        }

        LineRenderer Band(string name, bool loop)
        {
            var band = new GameObject(name).AddComponent<LineRenderer>();
            band.transform.SetParent(transform, false);
            band.sharedMaterial = player.GetComponent<DragPresentation>().tetherMaterial;
            band.loop = loop;
            band.positionCount = loop ? 14 : 2;
            band.widthMultiplier = loop ? .027f : .018f;
            band.startColor = band.endColor = new Color(.76f, .82f, .85f);
            band.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return band;
        }

        Vector3 FitBand(LineRenderer band, Transform wrist, Transform forearm)
        {
            var axis = (wrist.position - forearm.position).normalized;
            var centre = wrist.position - axis * .035f;
            var basis = Vector3.Cross(axis, player.transform.up);
            if (basis.sqrMagnitude < .01f) basis = Vector3.Cross(axis, player.transform.right);
            basis.Normalize();
            var across = Vector3.Cross(axis, basis);
            for (int i = 0; i < band.positionCount; i++)
            {
                float angle = 2 * Mathf.PI * i / band.positionCount;
                band.SetPosition(i, centre + .075f * (Mathf.Cos(angle) * basis + Mathf.Sin(angle) * across));
            }
            return centre;
        }

        void LateUpdate()
        {
            if (!player.IsSpawned) return;
            bool wanted = player.Captured.Value || player.Dragged.Value;
            if (wanted && !leftCuff)
            {
                leftCuff = Band("Left cuff", true);
                rightCuff = Band("Right cuff", true);
                chain = Band("Cuff chain", false);
            }
            if (cuffed != wanted)
            {
                cuffed = wanted;
                leftCuff.enabled = rightCuff.enabled = chain.enabled = wanted;
            }
            if (wanted && left && right)
            {
                chain.SetPosition(0, FitBand(leftCuff, left, leftForearm));
                chain.SetPosition(1, FitBand(rightCuff, right, rightForearm));
            }
            bool boosted = player.BoostUntil.Value > player.NetworkManager.ServerTime.Time;
            if (boosted && !boost)
            {
                boost = new GameObject("Escape trail").AddComponent<TrailRenderer>();
                boost.transform.SetParent(player.transform, false);
                boost.transform.localPosition = new Vector3(0, .17f, -.16f);
                boost.sharedMaterial = player.GetComponent<DragPresentation>().tetherMaterial;
                boost.time = .24f;
                boost.startWidth = .18f;
                boost.endWidth = .015f;
                boost.startColor = new Color(.55f, 1, .84f);
                boost.endColor = Color.clear;
            }
            if (boost && boost.emitting != boosted)
            {
                boost.Clear();
                boost.emitting = boosted;
            }
        }
    }
}
