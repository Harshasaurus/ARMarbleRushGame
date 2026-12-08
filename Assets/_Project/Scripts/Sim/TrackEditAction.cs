namespace MarbleCraft.Sim
{
    /// <summary>Compact value-type undo/redo entry storing exact PlacedPieceRecord transitions.</summary>
    public readonly struct TrackEditAction
    {
        public readonly TrackEditActionKind Kind;
        public readonly PlacedPieceRecord Record;
        public readonly byte PreviousRotStepsY;

        /// <summary>Constructs an immutable Undo/Redo record entry.</summary>
        public TrackEditAction(TrackEditActionKind kind, PlacedPieceRecord record, byte previousRotStepsY = 0)
        {
            Kind = kind;
            Record = record;
            PreviousRotStepsY = previousRotStepsY;
        }
    }
}
