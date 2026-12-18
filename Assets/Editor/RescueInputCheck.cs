using System;
using UnityEditor;
using UnityEngine;

namespace CatchMe.Editor
{
    public static class RescueInputCheck
    {
        [MenuItem("Tools/ThiefTag/Check rescue input ordering")]
        public static void Verify()
        {
            var config = AssetDatabase.LoadAssetAtPath<RoundConfig>("Assets/Data/Classic.asset");
            var previous = config.RescueFor(1);
            for (int police = 1; police <= ClassicRules.Limit(config.maxPlayers); police++)
            {
                var timing = config.RescueFor(police);
                Check(timing.hackTime > 0 && timing.rescueTime > 0 && timing.openSeconds > timing.rescueTime &&
                      timing.rescueCooldown >= config.grilleCycle, $"valid timing for {police} police");
                Check(!timing.CanStartRescue(timing.rescueTime) &&
                      timing.CanStartRescue(timing.rescueTime + 1.0 / 30), "last available tick");
                if (police > 1)
                    Check(timing.hackTime < previous.hackTime && timing.rescueTime < previous.rescueTime &&
                          timing.openSeconds > previous.openSeconds && timing.rescueCooldown < previous.rescueCooldown,
                          $"easier rescue with {police} police");
                previous = timing;
            }
            Check(previous.Equals(config.threeOfficers) && config.RescueFor(1).Equals(config.oneOfficer),
                  "switching rooms preserves timing");
            var input = new RescueHoldInput();
            Check(!input.Apply(1, 0, true, 10) && input.Holding, "first press");
            Check(!input.Apply(2, 0, true, 11), "uninterrupted hold");
            Check(input.Apply(4, 3, true, 12) && input.Holding, "release followed by a newer press");
            Check(!input.Apply(3, 3, false, 13) && input.Holding && input.LastTick == 12, "late release");
            Check(!input.Apply(5, 3, true, 14), "repeated release stamp");
            Check(!input.Apply(6, 7, false, 15) && input.Holding && input.LastTick == 14, "invalid release stamp");
            Check(input.Apply(6, 6, false, 16) && !input.Holding, "ordered release");
            Check(!input.Apply(6, 6, false, 17) && input.LastTick == 16, "duplicate release");
            Check(!input.Apply(7, 6, true, 18) && input.Holding, "fresh hold");
            input.Stop();
            Check(!input.Apply(7, 6, true, 19) && !input.Holding, "stale sample after timeout");
            Debug.Log("Rescue input ordering checks passed.");
        }

        static void Check(bool passed, string scenario)
        {
            if (!passed) throw new InvalidOperationException("Rescue input check failed at " + scenario);
        }
    }
}
