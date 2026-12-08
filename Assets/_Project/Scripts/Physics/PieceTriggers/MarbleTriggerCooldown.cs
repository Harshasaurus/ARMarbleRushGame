namespace MarbleCraft.Physics
{
    /// <summary>Reusable 8-marble deterministic simulation timestamp cooldown tracker (0 B runtime alloc).</summary>
    public sealed class MarbleTriggerCooldown
    {
        private readonly float[] _lastTimes = { -10f, -10f, -10f, -10f, -10f, -10f, -10f, -10f };

        /// <summary>Current deterministic simulation time in seconds.</summary>
        public float SimTime { get; private set; }

        /// <summary>Advances tracked simulation time from HostPhysicsRunner.</summary>
        public void SetSimTime(float elapsedSimTimeSec) => SimTime = elapsedSimTimeSec;

        /// <summary>Resets all cooldown stamps cleanly between races or teleports.</summary>
        public void Reset()
        {
            for (int i = 0; i < _lastTimes.Length; i++)
            {
                _lastTimes[i] = -10f;
            }
        }

        /// <summary>Marks a cooldown stamp manually (e.g. destination portal arrival lockout).</summary>
        public void MarkTriggered(byte marbleId)
        {
            _lastTimes[marbleId & 7] = SimTime;
        }

        /// <summary>Returns true and updates timestamp when cooldownSec has elapsed for marbleId.</summary>
        public bool TryConsume(byte marbleId, float cooldownSec)
        {
            int slot = marbleId & 7;
            if (SimTime - _lastTimes[slot] < cooldownSec)
            {
                return false;
            }

            _lastTimes[slot] = SimTime;
            return true;
        }
    }
}
