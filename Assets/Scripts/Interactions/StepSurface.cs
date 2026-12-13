using UnityEngine;

namespace CatchMe
{
    // The walkable BoxCollider defines both the contact surface and the room footprint.
    [RequireComponent(typeof(BoxCollider))]
    public sealed class StepSurface : MonoBehaviour
    {
        public AudioClip step;
        [Min(0)] public float roomHeight;
        BoxCollider floor;

        public bool Contains(Vector3 feet)
        {
            if (roomHeight <= 0) return false;
            if (!floor) floor = GetComponent<BoxCollider>();
            var b = floor.bounds;
            if (feet.y < b.max.y - .12f || feet.y > b.max.y + roomHeight || feet.x < b.min.x ||
                feet.x > b.max.x || feet.z < b.min.z || feet.z > b.max.z) return false;
            var p = transform.InverseTransformPoint(feet) - floor.center;
            return Mathf.Abs(p.x) <= floor.size.x * .5f && Mathf.Abs(p.z) <= floor.size.z * .5f;
        }
    }
}
