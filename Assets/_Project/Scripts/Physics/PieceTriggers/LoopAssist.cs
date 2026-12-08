using UnityEngine;

namespace MarbleCraft.Physics
{
    /// <summary>360 vertical loop trigger gating clear vs stall at canonical 7.5 u/s threshold (GDD Section 4).</summary>
    [RequireComponent(typeof(BoxCollider))]
    public sealed class LoopAssist : MonoBehaviour
    {
        public const float CanonicalMinEntrySpeed = 7.5f;
        public const float AssistRatio = 0.10f;

        [SerializeField] private float _minEntrySpeed = CanonicalMinEntrySpeed;
        [SerializeField] private Vector3 _localLoopCenter = new Vector3(0.16f, 0.63f, 0f);
        [SerializeField] private float _loopRadius = 0.32f;

        private readonly bool[] _qualified = new bool[8];

        private void OnTriggerEnter(Collider other)
        {
            if (!other.TryGetComponent<MarbleBody>(out MarbleBody marble))
            {
                return;
            }

            Vector3 localPos = transform.InverseTransformPoint(marble.Body.position);
            int slot = marble.MarbleId & 7;
            if (localPos.y < 0.65f && localPos.z < 0.25f)
            {
                _qualified[slot] = marble.Body.linearVelocity.magnitude >= _minEntrySpeed;
            }
        }

        private void OnTriggerStay(Collider other)
        {
            if (!other.TryGetComponent<MarbleBody>(out MarbleBody marble) || marble.IsFinished)
            {
                return;
            }

            int slot = marble.MarbleId & 7;
            Rigidbody rb = marble.Body;
            Vector3 localPos = transform.InverseTransformPoint(rb.position);
            if (!_qualified[slot] && localPos.x < 0.24f && localPos.y < 0.50f && localPos.z < 0.25f && rb.linearVelocity.magnitude >= _minEntrySpeed)
            {
                _qualified[slot] = true;
            }

            if (!_qualified[slot])
            {
                return;
            }

            // Once marble completes the descending arc onto the +Z exit straight/S-curve, stop radial loop assist
            // so LoopAssist never pulls the exiting marble backward into the loop.
            if (localPos.z > 0.30f && localPos.x >= _localLoopCenter.x - 0.02f && localPos.y < 0.42f)
            {
                _qualified[slot] = false;
                return;
            }

            // Wait until marble reaches the curved loop arc rather than pulling downward on the flat entry deck
            if (localPos.x < 0.10f && localPos.y < 0.36f)
            {
                return;
            }

            Vector3 worldCenter = transform.TransformPoint(_localLoopCenter);

            // Compute loop plane normal perpendicular to XY loop arc (piece local Z axis)
            Vector3 planeNormal = transform.forward;
            Vector3 radial = Vector3.ProjectOnPlane(rb.position - worldCenter, planeNormal);
            if (radial.sqrMagnitude < 0.0001f)
            {
                return;
            }

            Vector3 radialDir = radial.normalized;
            // Clockwise loop traversal from bottom (-Y) forward (+X) -> up -> top (+Y) -> back (-X) -> exit (+X)
            Vector3 tangentDir = Vector3.Cross(planeNormal, radialDir).normalized;
            if (Vector3.Dot(tangentDir, rb.linearVelocity) < 0f)
            {
                tangentDir = -tangentDir;
            }

            // Apply centripetal rail assist (compensating corkscrew Z-wall drag) only for qualified >= 7.5 u/s entries
            float currentSpeed = Mathf.Max(rb.linearVelocity.magnitude, _minEntrySpeed);
            Vector3 assistAccel = tangentDir * (currentSpeed * AssistRatio * 15.0f)
                + radialDir * ((_loopRadius - radial.magnitude) * 18.0f);
            rb.AddForce(assistAccel, ForceMode.Acceleration);
        }

        private void OnTriggerExit(Collider other)
        {
            if (other.TryGetComponent<MarbleBody>(out MarbleBody marble))
            {
                _qualified[marble.MarbleId & 7] = false;
            }
        }
    }
}
