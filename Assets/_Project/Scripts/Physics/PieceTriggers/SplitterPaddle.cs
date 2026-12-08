using UnityEngine;

namespace MarbleCraft.Physics
{
    /// <summary>Mechanical flip-flop diverter toggling between +Z and -Z branches after each marble passes.</summary>
    [RequireComponent(typeof(BoxCollider))]
    public sealed class SplitterPaddle : MonoBehaviour
    {
        public const float PaddleDeflectAngleDeg = 34f;
        public const float FlipDelaySec = 0.08f;
        public const float CooldownSec = 0.30f;

        [SerializeField] private Transform _paddleTransform;
        [SerializeField] private bool _sendPosZNext = true;

        private readonly MarbleTriggerCooldown _cooldown = new MarbleTriggerCooldown();
        private bool _flipPending;
        private float _flipDueTime;

        /// <summary>Current branch selection (true = +Z local branch, false = -Z local branch).</summary>
        public bool SendPosZNext => _sendPosZNext;

        /// <summary>Updates simulation time and executes deferred paddle flip after marble clears throat.</summary>
        public void SetSimTime(float elapsedSimTimeSec)
        {
            _cooldown.SetSimTime(elapsedSimTimeSec);
            if (_flipPending && elapsedSimTimeSec >= _flipDueTime)
            {
                _flipPending = false;
                _sendPosZNext = !_sendPosZNext;
                ApplyPaddleRotation();
            }
        }

        /// <summary>Resets mechanical state cleanly before each race drop.</summary>
        public void ResetState()
        {
            _cooldown.Reset();
            _flipPending = false;
            _sendPosZNext = true;
            ApplyPaddleRotation();
        }

        private void Awake() => ApplyPaddleRotation();

        private void OnTriggerEnter(Collider other)
        {
            if (!other.TryGetComponent<MarbleBody>(out MarbleBody marble) || marble.IsFinished)
            {
                return;
            }

            if (!_cooldown.TryConsume(marble.MarbleId, CooldownSec))
            {
                return;
            }

            // Steer cleanly into selected fork (+Z local = transform.forward, -Z local = -transform.forward)
            Vector3 forwardTrack = transform.right.normalized;
            Vector3 branchSide = _sendPosZNext ? transform.forward.normalized : -transform.forward.normalized;
            Rigidbody rb = marble.Body;
            float speed = Mathf.Max(rb.linearVelocity.magnitude, 3.6f);
            Vector3 redirected = (forwardTrack * 0.72f + branchSide * 0.70f).normalized * speed;
            redirected.y = rb.linearVelocity.y;
            rb.linearVelocity = redirected;

            _flipPending = true;
            _flipDueTime = _cooldown.SimTime + FlipDelaySec;
        }

        private void ApplyPaddleRotation()
        {
            if (_paddleTransform != null)
            {
                // Positive Y tilt directs -X incoming toward +Z (-angle deflects toward +Z); invert cleanly visually
                float yaw = _sendPosZNext ? -PaddleDeflectAngleDeg : PaddleDeflectAngleDeg;
                _paddleTransform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            }
        }
    }
}
