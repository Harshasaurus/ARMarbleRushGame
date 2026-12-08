namespace MarbleCraft.Sim
{
    /// <summary>Fixed-size undo/redo command kind recorded on TrackUndoHistory.</summary>
    public enum TrackEditActionKind : byte
    {
        None = 0,
        Placed = 1,
        Removed = 2,
        Rotated = 3
    }
}
