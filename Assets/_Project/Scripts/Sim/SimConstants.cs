namespace MarbleCraft.Sim
{
    /// <summary>Canonical simulation dimensions, match rules, and track codec constants.</summary>
    public static class SimConstants
    {
        /// <summary>Canonical grid width in sim meters along race direction.</summary>
        public const int GridX = 16;

        /// <summary>Canonical grid height in sim meters.</summary>
        public const int GridY = 8;

        /// <summary>Canonical grid depth in sim meters across lanes.</summary>
        public const int GridZ = 10;

        /// <summary>Total number of voxel cells in the 16 x 8 x 10 grid.</summary>
        public const int TotalCells = GridX * GridY * GridZ;

        /// <summary>Size of a single voxel cell in canonical simulation meters.</summary>
        public const float CellSize = 1.0f;

        /// <summary>Default AR visual render scale (1 sim meter = 5 cm on real table).</summary>
        public const float DefaultRenderScale = 0.05f;

        /// <summary>Minimum allowed AR render scale in Settings.</summary>
        public const float MinRenderScale = 0.035f;

        /// <summary>Maximum allowed AR render scale in Settings.</summary>
        public const float MaxRenderScale = 0.065f;

        /// <summary>Real-world table arena width in meters at default 0.05 scale (0.80 m).</summary>
        public const float DefaultTableWidthMeters = GridX * DefaultRenderScale;

        /// <summary>Real-world table arena height in meters at default 0.05 scale (0.40 m).</summary>
        public const float DefaultTableHeightMeters = GridY * DefaultRenderScale;

        /// <summary>Real-world table arena depth in meters at default 0.05 scale (0.50 m).</summary>
        public const float DefaultTableDepthMeters = GridZ * DefaultRenderScale;

        /// <summary>Maximum placed pieces permitted per player slot.</summary>
        public const int MaxPiecesPerPlayer = 32;

        /// <summary>Maximum total placed pieces permitted on the board.</summary>
        public const int MaxBoardPieces = 64;

        /// <summary>Default starting Kinetic Points per player.</summary>
        public const int DefaultStartingKp = 100;

        /// <summary>Kinetic Points granted before Best-of-3 upgrade build rounds.</summary>
        public const int DefaultUpgradeBonusKp = 50;

        /// <summary>Maximum build/remove commands accepted per player per 1-second window.</summary>
        public const int MaxCommandsPerSecond = 5;

        /// <summary>Default build phase duration in seconds.</summary>
        public const float DefaultBuildDurationSec = 75.0f;

        /// <summary>Default upgrade build phase duration in seconds.</summary>
        public const float DefaultUpgradeBuildDurationSec = 35.0f;

        /// <summary>Countdown phase duration in seconds.</summary>
        public const float CountdownDurationSec = 3.0f;

        /// <summary>Default race timeout in seconds.</summary>
        public const float DefaultRaceTimeoutSec = 45.0f;

        /// <summary>Pause forfeit timeout in seconds.</summary>
        public const float PauseForfeitTimeoutSec = 20.0f;

        /// <summary>Maximum allowed decompressed Track Code payload size (16 KB zip-bomb cap).</summary>
        public const int MaxTrackCodeDecompressedBytes = 16 * 1024;

        /// <summary>Prefix identifying compressed MarbleCraft MR1 Track Codes.</summary>
        public const string TrackCodePrefix = "MR1-";

        /// <summary>Split lane depth boundary: Player A owns Z in [0..4].</summary>
        public const int DuelLaneAMaxZ = 4;

        /// <summary>Split lane depth boundary: Player B owns Z in [5..9].</summary>
        public const int DuelLaneBMinZ = 5;
    }
}
