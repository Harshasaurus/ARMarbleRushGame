using UnityEngine;

namespace MarbleCraft.Physics
{
    /// <summary>Linked portal endpoint warping incoming marbles to paired exit while preserving speed magnitude.</summary>
    [RequireComponent(typeof(BoxCollider))]
    public sealed class PortalLinkVolume : MonoBehaviour
    {
        public const float DefaultCooldownSec = 0.75f;

        private readonly MarbleTriggerCooldown _cooldown = new MarbleTriggerCooldown();
        private PortalLinkVolume _linkedExit;

        /// <summary>Portal channel ID carried via PlacedPieceRecord.Flags.</summary>
        public byte ChannelId { get; private set; }

        /// <summary>Owner slot of this placed portal piece.</summary>
        public byte OwnerSlot { get; private set; }

        /// <summary>Paired exit portal (null when unpaired).</summary>
        public PortalLinkVolume LinkedExit => _linkedExit;

        /// <summary>Configures channel, owner, and paired destination during HostPhysicsRunner.BakeTrack.</summary>
        public void ConfigureLink(byte ownerSlot, byte channelId, PortalLinkVolume linkedExit)
        {
            OwnerSlot = ownerSlot;
            ChannelId = channelId;
            _linkedExit = linkedExit;
            _cooldown.Reset();
        }

        /// <summary>Updates deterministic simulation clock driven by HostPhysicsRunner.</summary>
        public void SetSimTime(float elapsedSimTimeSec) => _cooldown.SetSimTime(elapsedSimTimeSec);

        private void MarkArrived(byte marbleId) => _cooldown.MarkTriggered(marbleId);

        private void OnTriggerEnter(Collider other)
        {
            if (_linkedExit == null || !other.TryGetComponent<MarbleBody>(out MarbleBody marble) || marble.IsFinished)
            {
                return;
            }

            if (!_cooldown.TryConsume(marble.MarbleId, DefaultCooldownSec))
            {
                return;
            }

            float preservedSpeed = Mathf.Max(marble.Body.linearVelocity.magnitude, 2.2f);
            Vector3 exitForward = _linkedExit.transform.right.normalized;
            Vector3 destPos = _linkedExit.transform.position + exitForward * 0.34f + Vector3.up * 0.31f;

            _linkedExit.MarkArrived(marble.MarbleId);
            marble.TeleportTo(destPos, exitForward * preservedSpeed);
            marble.NotifyBoostApplied();
        }
    }
}
