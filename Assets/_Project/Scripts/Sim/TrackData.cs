namespace MarbleCraft.Sim
{
    /// <summary>Pure-C# portable representation of a saved or shareable MarbleCraft track.</summary>
    public sealed class TrackData
    {
        /// <summary>Format version written to MR1 headers.</summary>
        public byte Version { get; set; } = 1;

        /// <summary>Intended match mode for this track.</summary>
        public GameMode Mode { get; set; }

        /// <summary>KP budget per player encoded in the track header.</summary>
        public ushort BudgetKp { get; set; } = SimConstants.DefaultStartingKp;

        /// <summary>Reserved header flags bitfield.</summary>
        public byte Flags { get; set; }

        /// <summary>Ordered placed piece records forming the track.</summary>
        public PlacedPieceRecord[] Pieces { get; set; }

        /// <summary>Creates an empty TrackData instance.</summary>
        public TrackData()
        {
            Pieces = System.Array.Empty<PlacedPieceRecord>();
        }

        /// <summary>Creates a TrackData instance populated with placed piece records.</summary>
        public TrackData(GameMode mode, ushort budgetKp, PlacedPieceRecord[] pieces, byte flags = 0)
        {
            Mode = mode;
            BudgetKp = budgetKp;
            Pieces = pieces ?? System.Array.Empty<PlacedPieceRecord>();
            Flags = flags;
        }
    }
}
