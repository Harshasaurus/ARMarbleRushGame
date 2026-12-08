namespace MarbleCraft.Sim
{
    /// <summary>Pure-C# immutable match configuration baked from MatchConfigSO.</summary>
    public readonly struct MatchRulesConfig
    {
        /// <summary>Default match mode.</summary>
        public readonly GameMode DefaultMode;

        /// <summary>Build phase timer duration in seconds.</summary>
        public readonly float BuildDurationSec;

        /// <summary>Best-of-3 upgrade round timer duration in seconds.</summary>
        public readonly float UpgradeBuildDurationSec;

        /// <summary>Race timeout in seconds.</summary>
        public readonly float RaceTimeoutSec;

        /// <summary>Starting Kinetic Points per player.</summary>
        public readonly int StartingKp;

        /// <summary>Additional KP granted per upgrade round.</summary>
        public readonly int UpgradeBonusKp;

        /// <summary>Canonical physics gravity Y in sim m/s^2.</summary>
        public readonly float CanonicalGravity;

        /// <summary>Default render scale converting canonical sim units into table meters.</summary>
        public readonly float DefaultRenderScale;

        /// <summary>Creates a baked match rules config.</summary>
        public MatchRulesConfig(
            GameMode defaultMode,
            float buildDurationSec,
            float upgradeBuildDurationSec,
            float raceTimeoutSec,
            int startingKp,
            int upgradeBonusKp,
            float canonicalGravity,
            float defaultRenderScale)
        {
            DefaultMode = defaultMode;
            BuildDurationSec = buildDurationSec;
            UpgradeBuildDurationSec = upgradeBuildDurationSec;
            RaceTimeoutSec = raceTimeoutSec;
            StartingKp = startingKp;
            UpgradeBonusKp = upgradeBonusKp;
            CanonicalGravity = canonicalGravity;
            DefaultRenderScale = defaultRenderScale;
        }
    }
}
