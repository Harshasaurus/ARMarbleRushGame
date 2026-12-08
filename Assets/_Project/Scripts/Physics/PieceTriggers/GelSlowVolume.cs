using UnityEngine;

namespace MarbleCraft.Physics
{
    /// <summary>Tactical high-friction gel pad draining 45% of kinetic speed per pass (GDD Section 4).</summary>
    [RequireComponent(typeof(BoxCollider))]
    public sealed class GelSlowVolume : MonoBehaviour
    {
        public const float RetainedSpeedFactor = 0.55f;
        public const float DefaultCooldownSec = 0.5f;

        [SerializeField] private float _retainedSpeedFactor = RetainedSpeedFactor;
        [SerializeField] private float _cooldownSec = DefaultCooldownSec;

        private readonly MarbleTriggerCooldown _cooldown = new MarbleTriggerCooldown();

        /// <summary>Updates deterministic simulation clock driven by HostPhysicsRunner.</summary>
        public void SetSimTime(float elapsedSimTimeSec) => _cooldown.SetSimTime(elapsedSimTimeSec);

        private void OnTriggerEnter(Collider other) => ApplyViscousDrag(other);

        private void OnTriggerStay(Collider other) => ApplyViscousDrag(other);

        private void ApplyViscousDrag(Collider other)
        {
            if (!other.TryGetComponent<MarbleBody>(out MarbleBody marble) || marble.IsFinished)
            {
                return;
            }

            if (!_cooldown.TryConsume(marble.MarbleId, _cooldownSec))
            {
                return;
            }

            Rigidbody rb = marble.Body;
            Vector3 vel = rb.linearVelocity;
            if (vel.sqrMagnitude > 0.25f)
            {
                rb.linearVelocity = vel * Mathf.Clamp(_retainedSpeedFactor, 0.25f, 0.95f);
            }
        }
    }
}
