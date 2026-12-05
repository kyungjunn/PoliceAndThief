using UnityEngine;

namespace CatchMe
{
    public enum Phase : byte { Waiting, Loading, Preparing, Playing, Finished }
    public enum Outcome : byte { None, AllThievesCaughtOrLeft, TimeExpired, PoliceLeft }

    [CreateAssetMenu(menuName = "Catch Me/Classic rules")]
    public class RoundConfig : ScriptableObject
    {
        public int capacity = 4, preparationSeconds = 10, matchSeconds = 180;
        public float policeSpeed = 6.2f, thiefSpeed = 5.5f, sprintSpeed = 7.5f;
        public float staminaMax = 100, staminaDrain = 25, staminaRegen = 20, regenDelay = 1;
        public float dashDistance = 3, dashSeconds = .25f, dashCooldown = 12;
        public float arrestRange = 1.6f, arrestHalfAngle = 50, arrestCooldown = 2.5f;
        public float jailIntakeRange = 2.25f;
        public float rescueRange = 1.5f, rescueTime = 3, rescueCooldown = 20, protection = 5;
    }
}
