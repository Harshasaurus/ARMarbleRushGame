namespace MarbleCraft.Physics
{
    /// <summary>High-precision Finish crossing record supporting Photo-Finish Draw tie-breaking.</summary>
    public readonly struct FinishCrossEvent
    {
        /// <summary>Marble ID that crossed the finish plane.</summary>
        public readonly byte MarbleId;

        /// <summary>Owning player slot.</summary>
        public readonly byte OwnerSlot;

        /// <summary>Interpolated race completion timestamp in seconds.</summary>
        public readonly float FinishTimeSec;

        /// <summary>Creates a finish event payload.</summary>
        public FinishCrossEvent(byte marbleId, byte ownerSlot, float finishTimeSec)
        {
            MarbleId = marbleId;
            OwnerSlot = ownerSlot;
            FinishTimeSec = finishTimeSec;
        }
    }
}
