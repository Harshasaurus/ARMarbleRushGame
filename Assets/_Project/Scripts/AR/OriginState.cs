namespace MarbleCraft.AR
{
    /// <summary>Lifecycle state of the local AR table origin lock.</summary>
    public enum OriginState : byte
    {
        Searching = 0,
        Candidate = 1,
        Locked = 2,
        Lost = 3
    }
}
