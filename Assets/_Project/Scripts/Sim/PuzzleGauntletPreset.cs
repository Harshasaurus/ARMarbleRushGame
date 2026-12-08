namespace MarbleCraft.Sim
{
    /// <summary>Built-in Puzzle Gauntlet challenge descriptor with shareable MR1- Track Code.</summary>
    public sealed class PuzzleGauntletPreset
    {
        public readonly string Id;
        public readonly string Title;
        public readonly string Subtitle;
        public readonly ushort BudgetKp;
        public readonly string TrackCode;
        public readonly int PieceCount;

        /// <summary>Creates an immutable Puzzle Gauntlet preset entry.</summary>
        public PuzzleGauntletPreset(
            string id,
            string title,
            string subtitle,
            ushort budgetKp,
            string trackCode,
            int pieceCount)
        {
            Id = id;
            Title = title;
            Subtitle = subtitle;
            BudgetKp = budgetKp;
            TrackCode = trackCode;
            PieceCount = pieceCount;
        }
    }
}
