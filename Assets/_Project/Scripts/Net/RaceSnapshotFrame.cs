using MarbleCraft.Physics;

namespace MarbleCraft.Net
{
    /// <summary>Zero-allocation container delivering active canonical marble snapshots per physics tick.</summary>
    public readonly struct RaceSnapshotFrame
    {
        public readonly float ElapsedRaceTimeSec;
        public readonly int ActiveCount;
        public readonly MarbleSnapshot[] Marbles;

        /// <summary>Wraps a pre-allocated snapshot buffer for consumers.</summary>
        public RaceSnapshotFrame(float elapsedRaceTimeSec, int activeCount, MarbleSnapshot[] marbles)
        {
            ElapsedRaceTimeSec = elapsedRaceTimeSec;
            ActiveCount = activeCount;
            Marbles = marbles;
        }
    }
}
