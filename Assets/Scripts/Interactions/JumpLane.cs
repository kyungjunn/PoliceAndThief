using UnityEngine;

namespace CatchMe
{
    // The trim spans the clear part of a low obstacle. Jumping uses normal movement physics.
    public sealed class JumpLane : MonoBehaviour
    {
        public Transform trim;

        public bool Approaching(Vector3 origin, Vector3 direction)
        {
            float toward = Vector3.Dot(direction, trim.forward);
            if (Mathf.Abs(toward) < .8f) return false;
            float distance = Vector3.Dot(trim.position - origin, trim.forward) / toward;
            if (distance < 0) return false;
            float offset = Vector3.Dot(origin + direction * distance - trim.position, trim.right);
            return Mathf.Abs(offset) <= trim.lossyScale.x * .5f;
        }
    }
}
