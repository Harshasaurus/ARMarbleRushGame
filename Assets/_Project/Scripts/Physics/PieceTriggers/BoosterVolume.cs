using UnityEngine;

namespace MarbleCraft.Physics
{
    /// <summary>Electromagnetic pad applying +8.0 sim m/s impulse along piece exit (+X local) with 0.5s cooldown.</summary>
    [RequireComponent(typeof(BoxCollider))]
    public sealed class BoosterVolume : MonoBehaviour
    {
        public const float DefaultImpulseSpeed = 8.0f;
        public const float DefaultCooldownSec = 0.5f;

        [SerializeField] private float _boostImpulse = DefaultImpulseSpeed;
        [SerializeField] private float _cooldownSec = DefaultCooldownSec;

        private readonly float[] _lastBoostTimes = { -10f, -10f, -10f, -10f, -10f, -10f, -10f, -10f };
        private float _simTime;

        /// <summary>Updates deterministic simulation clock driven by HostPhysicsRunner.</summary>
        public void SetSimTime(float elapsedSimTimeSec)
        {
            _simTime = elapsedSimTimeSec;
        }

        private void OnTriggerEnter(Collider other) => TryBoost(other);

        private void OnTriggerStay(Collider other)
        {
            if (other.TryGetComponent<MarbleBody>(out MarbleBody marble) && !marble.IsFinished)
            {
                Vector3 v = marble.Body.linearVelocity;
                if (v.y > 0.25f)
                {
                    v.y = 0f;
                    marble.Body.linearVelocity = v;
                }
            }

            TryBoost(other);
        }

        private void TryBoost(Collider other)
        {
            if (!other.TryGetComponent<MarbleBody>(out MarbleBody marble) || marble.IsFinished)
            {
                return;
            }

            int slot = marble.MarbleId & 7;
            if (_simTime - _lastBoostTimes[slot] < _cooldownSec)
            {
                return;
            }

            _lastBoostTimes[slot] = _simTime;
            Vector3 exitDir = transform.right.normalized;
            Rigidbody rb = marble.Body;
            float currentForward = Vector3.Dot(rb.linearVelocity, exitDir);
            float targetForward = Mathf.Max(currentForward, 0f) + _boostImpulse;
            Vector3 lateral = rb.linearVelocity - exitDir * currentForward;
            lateral.y = Mathf.Min(lateral.y, 0f);
            rb.linearVelocity = exitDir * targetForward + lateral * 0.25f;
            marble.NotifyBoostApplied();
        }
    }
}
