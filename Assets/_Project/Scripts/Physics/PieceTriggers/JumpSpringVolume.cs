using UnityEngine;

namespace MarbleCraft.Physics
{
    /// <summary>Kinetic spring launching marbles at 35 deg upward (+5.5 u/s impulse) to clear 2-3 cell gaps.</summary>
    [RequireComponent(typeof(BoxCollider))]
    public sealed class JumpSpringVolume : MonoBehaviour
    {
        public const float DefaultImpulseSpeed = 5.5f;
        public const float DefaultLaunchAngleDeg = 35f;
        public const float DefaultCooldownSec = 0.45f;

        [SerializeField] private float _impulseSpeed = DefaultImpulseSpeed;
        [SerializeField] private float _launchAngleDeg = DefaultLaunchAngleDeg;
        [SerializeField] private float _cooldownSec = DefaultCooldownSec;

        private readonly MarbleTriggerCooldown _cooldown = new MarbleTriggerCooldown();

        /// <summary>Updates deterministic simulation clock driven by HostPhysicsRunner.</summary>
        public void SetSimTime(float elapsedSimTimeSec) => _cooldown.SetSimTime(elapsedSimTimeSec);

        private void OnTriggerEnter(Collider other) => TryLaunch(other);

        private void OnTriggerStay(Collider other) => TryLaunch(other);

        private void TryLaunch(Collider other)
        {
            if (!other.TryGetComponent<MarbleBody>(out MarbleBody marble) || marble.IsFinished)
            {
                return;
            }

            if (!_cooldown.TryConsume(marble.MarbleId, _cooldownSec))
            {
                return;
            }

            float rad = _launchAngleDeg * Mathf.Deg2Rad;
            Vector3 forwardDir = transform.right.normalized;
            Vector3 launchDir = (forwardDir * Mathf.Cos(rad) + Vector3.up * Mathf.Sin(rad)).normalized;

            Rigidbody rb = marble.Body;
            float forwardSpeed = Mathf.Max(Vector3.Dot(rb.linearVelocity, forwardDir), 2.5f);
            Vector3 newVel = forwardDir * (forwardSpeed + launchDir.x * _impulseSpeed * 0.45f)
                + Vector3.up * Mathf.Max(rb.linearVelocity.y + launchDir.y * _impulseSpeed * 1.45f, 4.6f);

            // Preserve clean world XZ orientation along rotated jump pad
            Vector3 planarDir = new Vector3(forwardDir.x, 0f, forwardDir.z).normalized;
            float planarImpulse = Mathf.Cos(rad) * _impulseSpeed;
            newVel = planarDir * (forwardSpeed + planarImpulse * 0.55f)
                + Vector3.up * Mathf.Max(Mathf.Sin(rad) * _impulseSpeed + 1.2f, 4.4f);

            rb.linearVelocity = newVel;
            marble.NotifyBoostApplied();
        }
    }
}
