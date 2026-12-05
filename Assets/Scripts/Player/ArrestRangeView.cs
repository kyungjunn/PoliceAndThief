using Unity.Netcode;
using UnityEngine;

namespace CatchMe
{
    // Attached to the police variant. This outline is a horizontal distance guide.
    [RequireComponent(typeof(LineRenderer))]
    public class ArrestRangeView : MonoBehaviour
    {
        LineRenderer outline;
        ChasePlayer officer;
        RoundController round;

        void Start()
        {
            officer = GetComponentInParent<ChasePlayer>();
            round = FindFirstObjectByType<RoundController>();
            outline = GetComponent<LineRenderer>();
            outline.enabled = false;
            if (!round) return;

            const int segments = 24;
            var rules = round.config;
            var points = new Vector3[segments + 2];
            for (int i = 0; i <= segments; ++i)
            {
                float angle = Mathf.Lerp(-rules.arrestHalfAngle, rules.arrestHalfAngle, i / (float)segments);
                points[i + 1] = Quaternion.Euler(0, angle, 0) * Vector3.forward * rules.arrestRange;
            }
            outline.positionCount = points.Length;
            outline.SetPositions(points);
        }

        void LateUpdate()
        {
            outline.enabled = round && officer.IsSpawned && officer.IsOwner && officer.Police.Value && !officer.IsCarrying &&
                round.State.Value == Phase.Playing && officer.SkillReady.Value <= NetworkManager.Singleton.ServerTime.Time;
        }
    }
}
