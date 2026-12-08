namespace MarbleCraft.Net
{
    /// <summary>Discrete match event categories emitted by IMatchLink.</summary>
    public enum MatchEventKind : byte
    {
        PhaseChanged = 0,
        PiecePlaced = 1,
        PieceRemoved = 2,
        PieceRotated = 3,
        CommandRejected = 4,
        MarbleFinished = 5,
        MatchCompleted = 6,
        BoardSynchronized = 7
    }
}
