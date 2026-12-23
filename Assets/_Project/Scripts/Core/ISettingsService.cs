namespace MarbleCraft.Core
{
    /// <summary>User-configurable AR scale, audio, haptic, and quality settings.</summary>
    public interface ISettingsService
    {
        /// <summary>Arena visual scale relative to canonical 1.0 sim units (0.035 to 0.065).</summary>
        float RenderScale { get; set; }

        /// <summary>Current URP quality tier.</summary>
        QualityTier Quality { get; set; }

        /// <summary>Whether mobile haptic ticks are enabled.</summary>
        bool HapticsEnabled { get; set; }

        /// <summary>Whether audio output is muted.</summary>
        bool AudioMuted { get; set; }

        /// <summary>Whether Virtual Desk (non-AR flat mode) is preferred.</summary>
        bool PreferVirtualDesk { get; set; }

        /// <summary>Whether the 5-step interactive tutorial has been completed or skipped.</summary>
        bool TutorialCompleted { get; set; }

        /// <summary>Persists settings to local device storage.</summary>
        void Save();
    }
}
