using MarbleCraft.Core;
using MarbleCraft.Sim;
using UnityEngine;

namespace MarbleCraft.App
{
    /// <summary>PlayerPrefs-backed persistence for AR render scale, quality tier, audio, and haptics.</summary>
    public sealed class SettingsService : ISettingsService
    {
        private const string KeyRenderScale = "mc_render_scale";
        private const string KeyQualityTier = "mc_quality_tier";
        private const string KeyHaptics = "mc_haptics_enabled";
        private const string KeyAudioMuted = "mc_audio_muted";
        private const string KeyVirtualDesk = "mc_prefer_virtual_desk";
        private const string KeyTutorialCompleted = "mc_tutorial_completed";

        /// <inheritdoc />
        public float RenderScale { get; set; }

        /// <inheritdoc />
        public QualityTier Quality { get; set; }

        /// <inheritdoc />
        public bool HapticsEnabled { get; set; }

        /// <inheritdoc />
        public bool AudioMuted { get; set; }

        /// <inheritdoc />
        public bool PreferVirtualDesk { get; set; }

        /// <inheritdoc />
        public bool TutorialCompleted { get; set; }

        /// <summary>Loads persisted settings or initializes canonical defaults.</summary>
        public SettingsService()
        {
            RenderScale = Mathf.Clamp(
                PlayerPrefs.GetFloat(KeyRenderScale, SimConstants.DefaultRenderScale),
                SimConstants.MinRenderScale,
                SimConstants.MaxRenderScale);
            Quality = (QualityTier)PlayerPrefs.GetInt(KeyQualityTier, (int)QualityTier.High);
            HapticsEnabled = PlayerPrefs.GetInt(KeyHaptics, 1) == 1;
            AudioMuted = PlayerPrefs.GetInt(KeyAudioMuted, 0) == 1;
            PreferVirtualDesk = PlayerPrefs.GetInt(KeyVirtualDesk, 0) == 1;
            TutorialCompleted = PlayerPrefs.GetInt(KeyTutorialCompleted, 0) == 1;
        }

        /// <inheritdoc />
        public void Save()
        {
            PlayerPrefs.SetFloat(KeyRenderScale, Mathf.Clamp(RenderScale, SimConstants.MinRenderScale, SimConstants.MaxRenderScale));
            PlayerPrefs.SetInt(KeyQualityTier, (int)Quality);
            PlayerPrefs.SetInt(KeyHaptics, HapticsEnabled ? 1 : 0);
            PlayerPrefs.SetInt(KeyAudioMuted, AudioMuted ? 1 : 0);
            PlayerPrefs.SetInt(KeyVirtualDesk, PreferVirtualDesk ? 1 : 0);
            PlayerPrefs.SetInt(KeyTutorialCompleted, TutorialCompleted ? 1 : 0);
            PlayerPrefs.Save();
        }
    }
}
