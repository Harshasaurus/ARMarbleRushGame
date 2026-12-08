using UnityEngine;

namespace MarbleCraft.Physics
{
    /// <summary>Canonical sim-space rigidbody marble with stuck/fall failsafe and state telemetry.</summary>
    [RequireComponent(typeof(Rigidbody), typeof(SphereCollider))]
    public sealed class MarbleBody : MonoBehaviour
    {
        public const float CanonicalRadius = 0.26f;
        public const float StallSpeedThreshold = 0.08f;
        public const float StallDurationBeforeRespawnSec = 2.5f;
        public const float RespawnFlashDurationSec = 1.5f;
        public const float OutOfBoundsFloorY = -0.25f;

        private Rigidbody _rb;
        private SphereCollider _collider;
        private Vector3 _spawnPos;
        private Vector3 _spawnVel;
        private Vector3 _checkpointPos;
        private Vector3 _checkpointVel;
        private float _stallTimer;
        private float _boostFlashTimer;
        private float _respawnTimer;

        /// <summary>Unique marble index [0..3].</summary>
        public byte MarbleId { get; private set; }

        /// <summary>Owning player slot (1 = Player A, 2 = Player B).</summary>
        public byte OwnerSlot { get; private set; }

        /// <summary>Current checkpoint index [0..15].</summary>
        public byte CheckpointIdx { get; private set; }

        /// <summary>Position captured immediately prior to the current physics step for finish interpolation.</summary>
        public Vector3 PrevPosition { get; private set; }

        /// <summary>True once marble crosses Finish.</summary>
        public bool IsFinished { get; private set; }

        /// <summary>Interpolated finish time in seconds.</summary>
        public float FinishTimeSec { get; private set; }

        /// <summary>Total number of failsafe respawns triggered during the race.</summary>
        public int RespawnCount { get; private set; }

        /// <summary>Exposes cached Rigidbody cleanly inside MarbleCraft.Physics.</summary>
        public Rigidbody Body => _rb;

        /// <summary>Initializes physics parameters matching GDD Section 4 calibration.</summary>
        public void Configure(
            byte marbleId,
            byte ownerSlot,
            Vector3 spawnPos,
            Vector3 initialVel,
            PhysicsMaterial acrylicMat)
        {
            MarbleId = marbleId;
            OwnerSlot = ownerSlot;
            _spawnPos = spawnPos;
            _spawnVel = initialVel;
            _checkpointPos = spawnPos;
            _checkpointVel = initialVel;
            CheckpointIdx = 0;
            _stallTimer = 0f;
            _boostFlashTimer = 0f;
            _respawnTimer = 0f;
            IsFinished = false;
            FinishTimeSec = 0f;
            RespawnCount = 0;

            if (_rb == null)
            {
                _rb = GetComponent<Rigidbody>();
            }

            if (_collider == null)
            {
                _collider = GetComponent<SphereCollider>();
            }

            _collider.radius = CanonicalRadius;
            _collider.sharedMaterial = acrylicMat;
            _collider.isTrigger = false;
            _collider.hasModifiableContacts = true;

            _rb.mass = 1.0f;
            _rb.linearDamping = 0.04f;
            _rb.angularDamping = 0.05f;
            _rb.useGravity = true;
            _rb.isKinematic = false;
            _rb.interpolation = RigidbodyInterpolation.None;
            _rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

            transform.SetPositionAndRotation(spawnPos, Quaternion.identity);
            PrevPosition = spawnPos;
            _rb.position = spawnPos;
            _rb.rotation = Quaternion.identity;
            _rb.linearVelocity = initialVel;
            _rb.angularVelocity = Vector3.zero;
        }

        /// <summary>Captures pre-step position prior to PhysicsScene.Simulate.</summary>
        public void CapturePreStep()
        {
            PrevPosition = _rb.position;
        }

        /// <summary>Marks temporary electromagnetic boost feedback.</summary>
        public void NotifyBoostApplied()
        {
            _boostFlashTimer = 0.35f;
        }

        /// <summary>Updates the active respawn checkpoint position cleanly.</summary>
        public void SetCheckpoint(byte checkpointIdx, Vector3 pos, Vector3 launchVel)
        {
            if (checkpointIdx > CheckpointIdx)
            {
                CheckpointIdx = checkpointIdx;
                _checkpointPos = pos;
                _checkpointVel = launchVel;
            }
        }

        /// <summary>Warps marble instantaneously without tripping Finish interpolation across intermediate space.</summary>
        public void TeleportTo(Vector3 simPos, Vector3 newVelocity)
        {
            transform.position = simPos;
            PrevPosition = simPos;
            _rb.position = simPos;
            _rb.linearVelocity = newVelocity;
            _rb.angularVelocity = Vector3.zero;
        }

        /// <summary>Records official race completion and freezes physics body.</summary>
        public void MarkFinished(float finishTimeSec)
        {
            if (IsFinished)
            {
                return;
            }

            IsFinished = true;
            FinishTimeSec = finishTimeSec;
            _rb.linearVelocity = Vector3.zero;
            _rb.angularVelocity = Vector3.zero;
            _rb.isKinematic = true;
        }

        /// <summary>Evaluates stall and floor drop failsafes per GDD Section 3 rules.</summary>
        public void StepFailsafe(float dt)
        {
            if (IsFinished)
            {
                return;
            }

            if (_boostFlashTimer > 0f)
            {
                _boostFlashTimer -= dt;
                if (_boostFlashTimer < 0f)
                {
                    _boostFlashTimer = 0f;
                }
            }

            if (_respawnTimer > 0f)
            {
                _respawnTimer -= dt;
                if (_respawnTimer <= 0f)
                {
                    CompleteRespawn();
                }

                return;
            }

            Vector3 pos = _rb.position;
            if (pos.y < OutOfBoundsFloorY)
            {
                BeginRespawn();
                return;
            }

            float speed = _rb.linearVelocity.magnitude;
            if (speed < StallSpeedThreshold)
            {
                _stallTimer += dt;
                if (_stallTimer >= StallDurationBeforeRespawnSec)
                {
                    BeginRespawn();
                }
            }
            else
            {
                _stallTimer = 0f;
            }
        }

        /// <summary>Immediately begins the 1.5s failsafe flash hold prior to re-dropping at Checkpoint/Start.</summary>
        public void BeginRespawn()
        {
            if (_respawnTimer > 0f || IsFinished)
            {
                return;
            }

            RespawnCount++;
            _stallTimer = 0f;
            _respawnTimer = RespawnFlashDurationSec;
            _rb.linearVelocity = Vector3.zero;
            _rb.angularVelocity = Vector3.zero;
            _rb.isKinematic = true;
        }

        private void CompleteRespawn()
        {
            _respawnTimer = 0f;
            _rb.isKinematic = false;
            transform.position = _checkpointPos;
            _rb.position = _checkpointPos;
            _rb.rotation = Quaternion.identity;
            _rb.linearVelocity = _checkpointVel;
            _rb.angularVelocity = Vector3.zero;
            PrevPosition = _checkpointPos;
        }

        /// <summary>Captures a zero-alloc MarbleSnapshot for Presentation / networking.</summary>
        public MarbleSnapshot ToSnapshot()
        {
            byte flags = 0;
            if (_rb.linearVelocity.magnitude > 0.01f && Mathf.Abs(_rb.linearVelocity.y) < 1.5f)
            {
                flags |= MarbleSnapshot.FlagGrounded;
            }

            if (_boostFlashTimer > 0f)
            {
                flags |= MarbleSnapshot.FlagBoosting;
            }

            if (_respawnTimer > 0f)
            {
                flags |= MarbleSnapshot.FlagRespawning;
            }

            if (IsFinished)
            {
                flags |= MarbleSnapshot.FlagFinished;
            }

            flags |= (byte)((CheckpointIdx & 0xF) << 4);
            return new MarbleSnapshot(
                MarbleId,
                OwnerSlot,
                _rb.position,
                _rb.rotation,
                _rb.linearVelocity,
                flags,
                FinishTimeSec);
        }
    }
}
