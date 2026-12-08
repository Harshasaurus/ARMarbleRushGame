using System;

namespace MarbleCraft.Sim
{
    /// <summary>Zero-allocation per-player sliding 1-second command rate limiter.</summary>
    public sealed class CommandRateLimiter
    {
        private const int MaxSlots = 4;
        private readonly double[,] _timestamps = new double[MaxSlots, SimConstants.MaxCommandsPerSecond];
        private readonly int[] _counts = new int[MaxSlots];
        private readonly int[] _heads = new int[MaxSlots];

        /// <summary>Clears recorded command timestamps across all player slots.</summary>
        public void Reset()
        {
            Array.Clear(_timestamps, 0, _timestamps.Length);
            Array.Clear(_counts, 0, _counts.Length);
            Array.Clear(_heads, 0, _heads.Length);
        }

        /// <summary>Checks whether ownerSlot stays within MaxCommandsPerSecond at nowSec and records the attempt if allowed.</summary>
        public bool TryConsume(byte ownerSlot, double nowSec)
        {
            if (ownerSlot == 0 || ownerSlot >= MaxSlots)
            {
                return true;
            }

            const double windowSec = 1.0;
            int cap = SimConstants.MaxCommandsPerSecond;

            if (_counts[ownerSlot] < cap)
            {
                int tail = (_heads[ownerSlot] + _counts[ownerSlot]) % cap;
                _timestamps[ownerSlot, tail] = nowSec;
                _counts[ownerSlot]++;
                return true;
            }

            int oldestIdx = _heads[ownerSlot];
            double oldestTime = _timestamps[ownerSlot, oldestIdx];
            if (nowSec - oldestTime < windowSec)
            {
                return false;
            }

            _timestamps[ownerSlot, oldestIdx] = nowSec;
            _heads[ownerSlot] = (oldestIdx + 1) % cap;
            return true;
        }
    }
}
