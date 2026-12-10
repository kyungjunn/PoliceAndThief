namespace CatchMe
{
    // Held-state heartbeats and reliable button edges travel on different channels.
    // Each new sample repeats the most recent release so a gap between holds survives reordering.
    public struct RescueHoldInput
    {
        uint lastSample, lastRelease;
        public bool Holding { get; private set; }
        public int LastTick { get; private set; }

        public bool Apply(uint sequence, uint releaseSequence, bool held, int tick)
        {
            if (sequence <= lastSample || releaseSequence > sequence) return false;
            bool interrupted = Holding && (!held || releaseSequence > lastRelease);
            lastSample = sequence;
            if (releaseSequence > lastRelease) lastRelease = releaseSequence;
            Holding = held;
            LastTick = tick;
            return interrupted;
        }

        public void Stop() => Holding = false;
    }
}
