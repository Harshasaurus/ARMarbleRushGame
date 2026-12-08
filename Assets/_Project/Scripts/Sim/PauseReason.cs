namespace MarbleCraft.Sim
{
    /// <summary>Reason why an active match transitioned into MatchPhase.Paused.</summary>
    public enum PauseReason : byte
    {
        None = 0,
        TrackingLost = 1,
        PeerDisconnected = 2,
        Manual = 3
    }
}
