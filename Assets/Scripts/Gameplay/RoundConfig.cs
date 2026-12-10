using UnityEngine;

namespace CatchMe
{
    public enum Phase : byte { Waiting, Loading, Preparing, Playing, Finished }
    public enum Outcome : byte { None, AllThievesCaughtOrLeft, TimeExpired, PoliceLeft }

    [CreateAssetMenu(menuName = "ThiefTag/Classic rules")]
    public class RoundConfig : ScriptableObject
    {
        public MapData[] maps = System.Array.Empty<MapData>();
        public int capacity = 4, preparationSeconds = 10, matchSeconds = 180;
        public float policeSpeed = 6.2f, thiefSpeed = 5.5f, sprintSpeed = 7.5f;
        public float staminaMax = 100, staminaDrain = 25, staminaRegen = 20, regenDelay = 1;
        public float dashDistance = 3, dashSeconds = .25f, dashCooldown = 12;
        public float arrestRange = 1.6f, arrestHalfAngle = 50, arrestCooldown = 2.5f;
        public float prisonerSpeed = 3, helpCooldown = 10, boostSeconds = 3, escapeMultiplier = 1.15f;
        public float jailIntakeRange = 2.25f;
        public float rescueRange = 1.5f, hackTime = 3, gateTravel = .8f, openSeconds = 25, resetSeconds = 5;
        public float rescueTime = 2.5f, rescueCooldown = 2, grilleCycle = 1.2f;
    }
}
