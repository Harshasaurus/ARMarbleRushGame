using UnityEngine;

namespace MarbleCraft.Physics
{
    /// <summary>Utility checkpoint updating respawn anchor and granting +1.5 u/s micro-surge to first passer.</summary>
    [RequireComponent(typeof(BoxCollider))]
    public sealed class CheckpointGateVolume : MonoBehaviour
    {
        public const float FirstPasserSurgeSpeed = 1.5f;

        [SerializeField] private byte _checkpointIndex = 1;
        [SerializeField] private float _surgeImpulse = FirstPasserSurgeSpeed;

        private bool _firstClaimed;

        /// <summary>Assigns deterministic sequential checkpoint index [1..15] during HostPhysicsRunner.BakeTrack.</summary>
        public void ConfigureCheckpoint(byte index)
        {
            _checkpointIndex = index < 1 ? (byte)1 : index;
            _firstClaimed = false;
        }

        /// <summary>Resets first-passer micro-surge ownership cleanly between races.</summary>
        public void ResetClaimState() => _firstClaimed = false;

        private void OnTriggerEnter(Collider other)
        {
            if (!other.TryGetComponent<MarbleBody>(out MarbleBody marble) || marble.IsFinished)
            {
                return;
            }

            Vector3 forwardDir = transform.right.normalized;
            Vector3 respawnOrigin = transform.position + Vector3.up * 0.34f;
            marble.SetCheckpoint(_checkpointIndex, respawnOrigin, forwardDir * 3.0f);

            if (!_firstClaimed)
            {
                _firstClaimed = true;
                Rigidbody rb = marble.Body;
                rb.linearVelocity += forwardDir * _surgeImpulse;
                marble.NotifyBoostApplied();
            }
        }
    }
}
