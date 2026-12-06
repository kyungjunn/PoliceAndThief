using UnityEngine;

namespace CatchMe
{
    public class ClassicArena : MonoBehaviour
    {
        public Camera chaseCamera;
        public Transform policeSpawn, jail, jailIntake, fallbackExit;
        public Transform[] thiefSpawns, exits, terminals;

        public bool CanDeposit(Vector3 officerPosition, float range) =>
            jailIntake && (officerPosition - jailIntake.position).sqrMagnitude <= range * range &&
            Visible(officerPosition + Vector3.up, jailIntake.position + Vector3.up);

        public bool IsNearRescueTerminal(Vector3 playerPosition, float range)
        {
            var chest = playerPosition + Vector3.up;
            float rangeSquared = range * range;
            foreach (var terminal in terminals)
                if (terminal && (terminal.position - chest).sqrMagnitude <= rangeSquared) return true;
            return false;
        }

        public Vector3 ReleasePosition(ChasePlayer[] players)
        {
            var best = fallbackExit.position;
            float bestDistance = -1;
            foreach (Transform exit in exits)
            {
                bool occupied = false;
                float policeDistance = float.MaxValue;
                foreach (var player in players)
                {
                    float distance = Vector3.Distance(exit.position, player.transform.position);
                    occupied |= distance < 1.2f;
                    if (player.Police.Value) policeDistance = distance;
                }
                if (!occupied && policeDistance > bestDistance)
                {
                    best = exit.position;
                    bestDistance = policeDistance;
                }
            }
            return best;
        }

        // Arena colliders use Default. Player capsules use Ignore Raycast.
        public static bool Visible(Vector3 from, Vector3 to)
            => !Physics.Linecast(from, to, 1, QueryTriggerInteraction.Ignore);
    }
}
