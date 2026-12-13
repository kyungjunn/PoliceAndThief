using UnityEngine;

namespace CatchMe
{
    // Only marked crossbars are shortcuts, so sliding cannot bypass desks or jail geometry.
    [RequireComponent(typeof(BoxCollider))]
    public sealed class SlideGate : MonoBehaviour { }
}
