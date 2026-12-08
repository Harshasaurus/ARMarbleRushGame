namespace MarbleCraft.Net
{
    /// <summary>Synchronized build phase state summary published after board mutations.</summary>
    public readonly struct BuildStateSync
    {
        public readonly int KpPlayerA;
        public readonly int KpPlayerB;
        public readonly int TotalPieces;
        public readonly bool ReadyPlayerA;
        public readonly bool ReadyPlayerB;

        /// <summary>Creates a build state sync snapshot.</summary>
        public BuildStateSync(int kpPlayerA, int kpPlayerB, int totalPieces, bool readyPlayerA, bool readyPlayerB)
        {
            KpPlayerA = kpPlayerA;
            KpPlayerB = kpPlayerB;
            TotalPieces = totalPieces;
            ReadyPlayerA = readyPlayerA;
            ReadyPlayerB = readyPlayerB;
        }
    }
}
