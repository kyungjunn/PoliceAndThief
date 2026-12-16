using UnityEngine;

namespace CatchMe
{
    public enum Phase : byte { Waiting, Loading, Preparing, Playing, Finished }
    public enum Outcome : byte { None, AllThievesCaughtOrLeft, TimeExpired, PoliceLeft }

    [CreateAssetMenu(menuName = "ThiefTag/Classic rules")]
    public class RoundConfig : ScriptableObject
    {
        public MapData[] maps = System.Array.Empty<MapData>();
        public int minPlayers = ClassicRules.Minimum, maxPlayers = ClassicRules.Maximum;
        public int preparationSeconds = 10, matchSeconds = 300;
        public float policeSpeed = 5.8f, thiefSpeed = 5.5f, sprintSpeed = 7.5f;
        [Header("Movement and footsteps")]
        [Range(.05f, 1)] public float stealthWalkMultiplier = .5f;
        public float policeSprintSpeed = 6.6f;
        [Min(.05f)] public float walkFootstepInterval = .5f, sprintFootstepInterval = .3f;
        [Min(1.5f)] public float walkFootstepDistance = 12, sprintFootstepDistance = 22;
        public float staminaMax = 100, staminaDrain = 25, staminaRegen = 20, regenDelay = 1;
        public float PoliceSprintResume => Mathf.Min(staminaMax, staminaDrain);
        [Header("Thief slide")]
        [Min(.1f)] public float slideDistance = 3, slideSeconds = .35f, slideCooldown = 12;
        public float arrestRange = 1.6f, arrestHalfAngle = 50, arrestCooldown = 4f;
        public float prisonerSpeed = 3, helpCooldown = 10, boostSeconds = 3, escapeMultiplier = 1.15f;
        [Header("Escort")]
        [Min(2)] public int escortPenaltyStartCount = 2, escapeRequiredCapturedCount = 2;
        [Range(0, 1)] public float escortPenaltyPerPlayer = .15f, minimumEscortSpeedMultiplier = .4f;
        [Min(.1f)] public float escapeCheckInterval = 15;
        [Range(0, 1)] public float escapeProbability = .005f;

        public float EscortSpeed(int count) => Mathf.Max(minimumEscortSpeedMultiplier,
            1 - escortPenaltyPerPlayer * Mathf.Max(0, count - escortPenaltyStartCount + 1));

        [Header("Interior interactions")]
        public float interactionRange = 1.6f, interactionHalfAngle = 60, hideCooldown = 1.5f;

        public float jailIntakeRange = 2.25f;
        public float rescueRange = 1.5f, hackTime = 3, gateTravel = .8f, openSeconds = 25, resetSeconds = 5;
        public float rescueTime = 2.5f, rescueCooldown = 2, grilleCycle = 1.2f;
    }
}
