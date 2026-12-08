namespace MarbleCraft.Sim
{
    /// <summary>Outcome codes returned by TrackCodeCodec.Decode without throwing exceptions.</summary>
    public enum TrackDecodeStatus : byte
    {
        Ok = 0,
        InvalidPrefix = 1,
        InvalidBase64 = 2,
        ZipBombExceeded = 3,
        DecompressFailed = 4,
        InvalidLength = 5,
        CorruptCrc = 6,
        InvalidHeader = 7,
        PieceCapExceeded = 8,
        UnknownPiece = 9,
        ValidationFailed = 10
    }
}
