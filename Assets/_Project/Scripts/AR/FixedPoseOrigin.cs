using System;
using UnityEngine;

namespace MarbleCraft.AR
{
    /// <summary>Fixed world-origin provider for Virtual Desk mode, Editor simulation, and automated tests.</summary>
    public sealed class FixedPoseOrigin : IArenaOrigin
    {
        private OriginState _state;

        /// <summary>Gets the current origin state (Locked by default).</summary>
        public OriginState State => _state;

        /// <summary>Gets the fixed origin pose.</summary>
        public Pose ArenaPose { get; }

        /// <inheritdoc />
        public event Action<OriginState> StateChanged;

        /// <summary>Creates a fixed origin at the specified world pose.</summary>
        public FixedPoseOrigin(Pose pose)
        {
            ArenaPose = pose;
            _state = OriginState.Locked;
        }

        /// <summary>Creates a fixed origin at world origin (0,0,0) with identity rotation.</summary>
        public FixedPoseOrigin() : this(new Pose(Vector3.zero, Quaternion.identity))
        {
        }

        /// <inheritdoc />
        public void BeginSearch() => SetState(OriginState.Locked);

        /// <inheritdoc />
        public void ConfirmCandidate() => SetState(OriginState.Locked);

        /// <inheritdoc />
        public void ResetOrigin()
        {
            SetState(OriginState.Searching);
            SetState(OriginState.Locked);
        }

        private void SetState(OriginState next)
        {
            if (_state == next)
            {
                return;
            }

            _state = next;
            StateChanged?.Invoke(_state);
        }
    }
}
