using MarbleCraft.Sim;

namespace MarbleCraft.Net
{
    /// <summary>Discrete reliable match event delivered to HUD and presentation layers.</summary>
    public readonly struct MatchEvent
    {
        public readonly MatchEventKind Kind;
        public readonly MatchPhase Phase;
        public readonly RejectReason Reason;
        public readonly byte OwnerSlot;
        public readonly byte WinnerSlot;
        public readonly bool IsPhotoFinishDraw;
        public readonly float ElapsedTimeSec;

        /// <summary>Creates a discrete match event.</summary>
        public MatchEvent(
            MatchEventKind kind,
            MatchPhase phase,
            RejectReason reason = RejectReason.None,
            byte ownerSlot = 0,
            byte winnerSlot = 0,
            bool isPhotoFinishDraw = false,
            float elapsedTimeSec = 0f)
        {
            Kind = kind;
            Phase = phase;
            Reason = reason;
            OwnerSlot = ownerSlot;
            WinnerSlot = winnerSlot;
            IsPhotoFinishDraw = isPhotoFinishDraw;
            ElapsedTimeSec = elapsedTimeSec;
        }
    }
}
