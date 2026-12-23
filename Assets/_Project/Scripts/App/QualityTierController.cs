using MarbleCraft.AR;
using MarbleCraft.Core;
using UnityEngine;

namespace MarbleCraft.App
{
    /// <summary>Applies GDD M7 quality tiers at runtime: High (occlusion + soft shadows), Medium (shadows), Low (no shadows).</summary>
    public static class QualityTierController
    {
        public static bool Apply(
            QualityTier tier,
            Light mainLight = null,
            OcclusionController occlusion = null,
            bool enableOcclusionInHigh = false)
        {
            switch (tier)
            {
                case QualityTier.High:
                    QualitySettings.shadows = ShadowQuality.All;
                    QualitySettings.shadowResolution = ShadowResolution.Medium;
                    QualitySettings.shadowDistance = 8f;
                    QualitySettings.vSyncCount = 0;
                    if (mainLight != null) mainLight.shadows = LightShadows.Soft;
                    if (occlusion != null) occlusion.SetOcclusionEnabled(enableOcclusionInHigh);
                    return enableOcclusionInHigh;

                case QualityTier.Medium:
                    QualitySettings.shadows = ShadowQuality.All;
                    QualitySettings.shadowResolution = ShadowResolution.Low;
                    QualitySettings.shadowDistance = 6f;
                    QualitySettings.vSyncCount = 0;
                    if (mainLight != null) mainLight.shadows = LightShadows.Hard;
                    if (occlusion != null) occlusion.SetOcclusionEnabled(false);
                    return false;

                default: // QualityTier.Low
                    QualitySettings.shadows = ShadowQuality.Disable;
                    QualitySettings.shadowDistance = 0f;
                    QualitySettings.vSyncCount = 0;
                    if (mainLight != null) mainLight.shadows = LightShadows.None;
                    if (occlusion != null) occlusion.SetOcclusionEnabled(false);
                    return false;
            }
        }
    }
}
