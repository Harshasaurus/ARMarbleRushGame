using System;
using MarbleCraft.Core;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace MarbleCraft.AR
{
    /// <summary>Optional co-located AR origin locking the 0.80m x 0.50m arena onto a shared printed table marker.</summary>
    public sealed class MarkerSharedOrigin : MonoBehaviour, IArenaOrigin
    {
        [SerializeField] private ARTrackedImageManager _trackedImageManager;
        [SerializeField] private ARAnchorManager _anchorManager;
        [SerializeField] private Transform _arenaRoot;
        [SerializeField] private string _targetMarkerName = string.Empty;

        private OriginState _state = OriginState.Searching;
        private Pose _arenaPose = Pose.identity;
        private ARAnchor _lockedAnchor;
        private float _renderScale = 0.05f;
        private bool _hasManualYawOffset;
        private float _yawOffsetDeg;

        /// <inheritdoc />
        public OriginState State => _state;

        /// <inheritdoc />
        public Pose ArenaPose => _arenaPose;

        /// <inheritdoc />
        public event Action<OriginState> StateChanged;

        /// <summary>Binds AR Foundation image/anchor managers and target arena transform cleanly.</summary>
        public void Initialize(ARTrackedImageManager trackedImageManager, ARAnchorManager anchorManager, Transform arenaRoot)
        {
            _trackedImageManager = trackedImageManager;
            _anchorManager = anchorManager;
            _arenaRoot = arenaRoot;
        }

        private void OnEnable()
        {
            if (_trackedImageManager != null)
            {
                _trackedImageManager.trackablesChanged.AddListener(OnTrackedImagesChanged);
            }
        }

        private void OnDisable()
        {
            if (_trackedImageManager != null)
            {
                _trackedImageManager.trackablesChanged.RemoveListener(OnTrackedImagesChanged);
            }
        }

        /// <inheritdoc />
        public void BeginSearch()
        {
            ClearAnchor();
            if (_trackedImageManager != null)
            {
                _trackedImageManager.enabled = true;
            }

            SetState(OriginState.Searching);
        }

        /// <inheritdoc />
        public void ConfirmCandidate()
        {
            if (_state != OriginState.Candidate)
            {
                return;
            }

            ClearAnchor();
            ApplyPoseToRoot();
            if (_anchorManager != null && _arenaRoot != null)
            {
                _lockedAnchor = _arenaRoot.gameObject.AddComponent<ARAnchor>();
            }

            if (_trackedImageManager != null)
            {
                _trackedImageManager.enabled = false;
            }

            SetState(OriginState.Locked);
            Log.Info("AR", $"Shared marker arena locked at {_arenaPose.position}");
        }

        /// <inheritdoc />
        public void ResetOrigin()
        {
            _hasManualYawOffset = false;
            _yawOffsetDeg = 0f;
            BeginSearch();
        }

        /// <summary>Adjusts candidate yaw around vertical axis prior to confirmation.</summary>
        public void RotateCandidateYaw(float deltaDegrees)
        {
            if (_state != OriginState.Candidate)
            {
                return;
            }

            _hasManualYawOffset = true;
            _yawOffsetDeg += deltaDegrees;
            _arenaPose = new Pose(_arenaPose.position, _arenaPose.rotation * Quaternion.Euler(0f, deltaDegrees, 0f));
            ApplyPoseToRoot();
        }

        /// <summary>Updates arena physical meter scale within [0.035..0.065].</summary>
        public void SetScale(float renderScale)
        {
            _renderScale = Mathf.Clamp(renderScale, 0.035f, 0.065f);
            if (_arenaRoot != null)
            {
                _arenaRoot.localScale = Vector3.one * _renderScale;
            }
        }

        /// <summary>Deterministic marker observation handler usable directly by tests and XR events.</summary>
        public void ProcessTrackedImageObservation(string imageName, Pose pose, TrackingState trackingState)
        {
            if (_state == OriginState.Locked || trackingState != TrackingState.Tracking)
            {
                return;
            }

            if (!string.IsNullOrEmpty(_targetMarkerName) &&
                !string.Equals(_targetMarkerName, imageName, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            Quaternion rot = _hasManualYawOffset
                ? pose.rotation * Quaternion.Euler(0f, _yawOffsetDeg, 0f)
                : pose.rotation;

            _arenaPose = new Pose(pose.position, rot);
            ApplyPoseToRoot();
            SetState(OriginState.Candidate);
        }

        private void OnTrackedImagesChanged(ARTrackablesChangedEventArgs<ARTrackedImage> args)
        {
            if (_trackedImageManager == null || _state == OriginState.Locked)
            {
                return;
            }

            foreach (ARTrackedImage img in _trackedImageManager.trackables)
            {
                if (img.trackingState == TrackingState.Tracking)
                {
                    ProcessTrackedImageObservation(
                        img.referenceImage.name,
                        new Pose(img.transform.position, img.transform.rotation),
                        img.trackingState);
                    break;
                }
            }
        }

        private void ApplyPoseToRoot()
        {
            if (_arenaRoot != null)
            {
                _arenaRoot.SetPositionAndRotation(_arenaPose.position, _arenaPose.rotation);
            }
        }

        private void ClearAnchor()
        {
            if (_lockedAnchor != null)
            {
                Destroy(_lockedAnchor);
                _lockedAnchor = null;
            }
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
