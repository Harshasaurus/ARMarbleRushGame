using MarbleCraft.Sim;
using UnityEngine;

namespace MarbleCraft.Data
{
    /// <summary>Global canonical match rule and physics tuning configuration asset.</summary>
    [CreateAssetMenu(menuName = "MarbleCraft/Match Config")]
    public sealed class MatchConfigSO : ScriptableObject
    {
        /// <summary>Default match rule variant.</summary>
        public GameMode DefaultMode = GameMode.SharedChaos;

        /// <summary>Initial build phase timer in seconds (60-90s).</summary>
        [Range(60f, 90f)]
        public float BuildDurationSec = SimConstants.DefaultBuildDurationSec;

        /// <summary>Best-of-3 upgrade round timer in seconds.</summary>
        [Min(10f)]
        public float UpgradeBuildDurationSec = SimConstants.DefaultUpgradeBuildDurationSec;

        /// <summary>Maximum race timeout in seconds.</summary>
        [Min(15f)]
        public float RaceTimeoutSec = SimConstants.DefaultRaceTimeoutSec;

        /// <summary>Starting KP budget granted to each player.</summary>
        [Min(20)]
        public int StartingKp = SimConstants.DefaultStartingKp;

        /// <summary>Bonus KP granted between Best-of-3 rounds.</summary>
        [Min(10)]
        public int UpgradeBonusKp = SimConstants.DefaultUpgradeBonusKp;

        /// <summary>Canonical vertical gravity in simulation meters per second squared.</summary>
        public float CanonicalGravity = -14.0f;

        /// <summary>Default table render scale (0.05 = 80cm x 50cm footprint).</summary>
        [Range(SimConstants.MinRenderScale, SimConstants.MaxRenderScale)]
        public float DefaultRenderScale = SimConstants.DefaultRenderScale;
    }
}
