namespace MarbleCraft.Sim
{
    /// <summary>Canonical command rejection reason codes returned by PlacementValidator.</summary>
    public enum RejectReason : byte
    {
        None = 0,
        WrongPhase = 1,
        InsufficientKP = 2,
        OutOfBounds = 3,
        CellOccupied = 4,
        ProtectedHalo = 5,
        NotOwner = 6,
        PieceCap = 7,
        BlocksFinish = 8,
        RateLimited = 9,
        InvalidPiece = 10
    }
}
