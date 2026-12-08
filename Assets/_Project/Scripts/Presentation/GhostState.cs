namespace MarbleCraft.Presentation
{
    /// <summary>Canonical 4-state ghost preview visual classification from GDD §6.</summary>
    public enum GhostState : byte
    {
        /// <summary>Valid placement aligned cleanly to an adjacent open track Exit Socket.</summary>
        MintValidConnected = 0,

        /// <summary>Valid standalone placement with no socket alignment.</summary>
        CyanValidStandalone = 1,

        /// <summary>Valid placement carrying a low-speed kinetic advisory (e.g. loop_360 without upstream boost).</summary>
        AmberLowSpeedWarning = 2,

        /// <summary>Invalid placement blocked by occupancy, halo, finish block, bounds, or budget.</summary>
        RedInvalid = 3
    }
}
