namespace MarbleCraft.Sim
{
    /// <summary>Result of evaluating socket auto-snap and speed advisories at an aimed grid coordinate.</summary>
    public readonly struct SocketSnapResult
    {
        public readonly GridCoord Origin;
        public readonly byte RotStepsY;
        public readonly bool SnappedToSocket;
        public readonly bool LowSpeedWarning;
        public readonly RejectReason ValidationError;

        /// <summary>True when placement at Origin and RotStepsY passes validator bounds, occupancy, halo, and budget checks.</summary>
        public bool IsValid => ValidationError == RejectReason.None;

        /// <summary>Constructs a snap evaluation outcome.</summary>
        public SocketSnapResult(
            GridCoord origin,
            byte rotStepsY,
            bool snappedToSocket,
            bool lowSpeedWarning,
            RejectReason validationError)
        {
            Origin = origin;
            RotStepsY = GridRotation.NormalizeSteps(rotStepsY);
            SnappedToSocket = snappedToSocket;
            LowSpeedWarning = lowSpeedWarning;
            ValidationError = validationError;
        }
    }
}
