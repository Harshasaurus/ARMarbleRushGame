using System;

namespace MarbleCraft.AR
{
    /// <summary>Monitors ARSession tracking state and emits actionable player recovery hints.</summary>
    public interface ITrackingMonitor
    {
        /// <summary>Current AR tracking quality.</summary>
        TrackingQuality Quality { get; }

        /// <summary>Current coaching hint if tracking is limited or lost.</summary>
        TrackingHint Hint { get; }

        /// <summary>Raised when Quality changes.</summary>
        event Action<TrackingQuality> QualityChanged;
    }
}
