namespace MarbleCraft.Sim
{
    /// <summary>Zero-allocation result returned by build validation operations.</summary>
    public readonly struct PlacementResult
    {
        /// <summary>True when the command mutated the simulation board.</summary>
        public readonly bool Accepted;

        /// <summary>Failure reason code, or RejectReason.None on success.</summary>
        public readonly RejectReason Reason;

        /// <summary>Remaining KP balance of the acting player after validation.</summary>
        public readonly int RemainingKp;

        /// <summary>Assigned record slot index when Accepted is true; otherwise -1.</summary>
        public readonly int RecordIndex;

        private PlacementResult(bool accepted, RejectReason reason, int remainingKp, int recordIndex)
        {
            Accepted = accepted;
            Reason = reason;
            RemainingKp = remainingKp;
            RecordIndex = recordIndex;
        }

        /// <summary>Constructs a successful placement/removal result.</summary>
        public static PlacementResult Success(int remainingKp, int recordIndex = -1)
            => new PlacementResult(true, RejectReason.None, remainingKp, recordIndex);

        /// <summary>Constructs a rejected placement/removal result.</summary>
        public static PlacementResult Fail(RejectReason reason, int remainingKp)
            => new PlacementResult(false, reason, remainingKp, -1);
    }
}
