namespace MarbleCraft.AR
{
    /// <summary>User-facing AR tracking recovery guidance hint.</summary>
    public enum TrackingHint : byte
    {
        None = 0,
        TooDark = 1,
        MoveSlower = 2,
        NeedTexture = 3,
        Relocalizing = 4
    }
}
