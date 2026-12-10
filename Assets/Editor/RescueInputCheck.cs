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
