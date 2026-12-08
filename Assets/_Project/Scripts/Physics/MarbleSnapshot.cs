using UnityEngine;

namespace MarbleCraft.Physics
{
    /// <summary>Bit-packed per-marble state flags matching GDD Section 7 snapshot format.</summary>
    public readonly struct MarbleSnapshot
    {
        public const byte FlagGrounded = 1 << 0;
        public const byte FlagBoosting = 1 << 1;
        public const byte FlagRespawning = 1 << 2;
        public const byte FlagFinished = 1 << 3;

        /// <summary>Unique marble slot ID (0..3).</summary>
        public readonly byte MarbleId;

        /// <summary>Owning player slot (1 = A, 2 = B).</summary>
        public readonly byte OwnerSlot;

        /// <summary>Canonical simulation-space marble center position.</summary>
        public readonly Vector3 Position;

        /// <summary>Canonical simulation-space rotation.</summary>
        public readonly Quaternion Rotation;

        /// <summary>Canonical linear velocity in sim m/s.</summary>
        public readonly Vector3 Velocity;

        /// <summary>Bit flags: grounded, boosting, respawning, finished, plus checkpoint bits [4..7].</summary>
        public readonly byte StateFlags;

        /// <summary>Total race time when Finished flag is set.</summary>
        public readonly float FinishTimeSec;

        /// <summary>Creates an immutable marble snapshot frame entry.</summary>
        public MarbleSnapshot(
            byte marbleId,
            byte ownerSlot,
            Vector3 position,
            Quaternion rotation,
            Vector3 velocity,
            byte stateFlags,
            float finishTimeSec)
        {
            MarbleId = marbleId;
            OwnerSlot = ownerSlot;
            Position = position;
            Rotation = rotation;
            Velocity = velocity;
            StateFlags = stateFlags;
            FinishTimeSec = finishTimeSec;
        }
    }
}
