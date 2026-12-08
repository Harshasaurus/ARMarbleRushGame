namespace MarbleCraft.Sim
{
    /// <summary>Structured result from decoding an MR1- Track Code string.</summary>
    public readonly struct TrackDecodeResult
    {
        /// <summary>Decode status indicating Ok or exact failure reason.</summary>
        public readonly TrackDecodeStatus Status;

        /// <summary>Placement rejection reason when Status is ValidationFailed; otherwise RejectReason.None.</summary>
        public readonly RejectReason PlacementReason;

        /// <summary>Decoded track data when Status is Ok; otherwise null.</summary>
        public readonly TrackData Track;

        /// <summary>Human-readable diagnostic summary.</summary>
        public readonly string Message;

        /// <summary>True when Status equals TrackDecodeStatus.Ok.</summary>
        public bool IsSuccess => Status == TrackDecodeStatus.Ok;

        private TrackDecodeResult(TrackDecodeStatus status, RejectReason placementReason, TrackData track, string message)
        {
            Status = status;
            PlacementReason = placementReason;
            Track = track;
            Message = message;
        }

        /// <summary>Creates a successful decode result.</summary>
        public static TrackDecodeResult Success(TrackData track)
            => new TrackDecodeResult(TrackDecodeStatus.Ok, RejectReason.None, track, "Decoded successfully.");

        /// <summary>Creates a failure decode result with optional placement rejection detail.</summary>
        public static TrackDecodeResult Fail(TrackDecodeStatus status, string message, RejectReason reason = RejectReason.None)
            => new TrackDecodeResult(status, reason, null, message);
    }
}
