using System;

namespace MarbleCraft.Net
{
    /// <summary>Transport-agnostic match contract shared by LocalMatchLink (M2) and NetcodeMatchLink (M5).</summary>
    public interface IMatchLink
    {
        void SendPlacePiece(in PlacePieceCommand cmd);
        void SendRemovePiece(byte x, byte y, byte z, byte ownerSlot);
        void SendRotatePiece(byte x, byte y, byte z, byte newRotStepsY, byte ownerSlot);
        void SendReadyToggle(byte ownerSlot, bool isReady);

        event Action<MatchEvent> EventReceived;
        event Action<RaceSnapshotFrame> SnapshotReceived;
        event Action<BuildStateSync> BuildStateReceived;
    }
}
