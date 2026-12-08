using System;
using System.Collections.Generic;
using MarbleCraft.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace MarbleCraft.AR
{
    /// <summary>M0 AR Plane Spike origin: detects horizontal planes and locks a 0.80m x 0.50m table anchor on tap.</summary>
    public sealed class PlaneTapOrigin : MonoBehaviour, IArenaOrigin
    {
        [SerializeField] private ARPlaneManager _planeManager;
        [SerializeField] private ARRaycastManager _raycastManager;
        [SerializeField] private ARAnchorManager _anchorManager;
        [SerializeField] private Transform _arenaRoot;
        [SerializeField] private float _minPlaneWidthMeters = 0.60f;
        [SerializeField] private float _minPlaneDepthMeters = 0.40f;

        private readonly List<ARRaycastHit> _rayHits = new List<ARRaycastHit>(8);
        private ARAnchor _lockedAnchor;
        private OriginState _state = OriginState.Searching;
        private Pose _arenaPose = Pose.identity;
        private int _detectedPlaneCount;
        private float _renderScale = 0.05f;
        private Func<Vector2, bool> _isPointerOverUi;

        private const float MaxAnchorSmoothStepMeters = 0.02f;

        /// <inheritdoc />
        public OriginState State => _state;

        /// <inheritdoc />
        public Pose ArenaPose => _arenaPose;

        /// <summary>Gets the count of currently tracked horizontal planes meeting minimum size.</summary>
        public int DetectedPlaneCount => _detectedPlaneCount;

        /// <summary>Gets the currently selected physical meter scale [0.035..0.065] per grid cell.</summary>
        public float RenderScale => _renderScale;

        /// <inheritdoc />
        public event Action<OriginState> StateChanged;

        /// <summary>Raised when tracked horizontal plane count updates.</summary>
        public event Action<int> PlaneCountChanged;

        /// <summary>Raised when player adjusts physical calibration scale slider.</summary>
        public event Action<float> ScaleChanged;

        /// <summary>Binds scene AR Foundation managers when constructed via installer.</summary>
        public void Initialize(
            ARPlaneManager planeManager,
            ARRaycastManager raycastManager,
            ARAnchorManager anchorManager,
            Transform arenaRoot,
            Func<Vector2, bool> isPointerOverUi = null)
        {
            _planeManager = planeManager;
            _raycastManager = raycastManager;
            _anchorManager = anchorManager;
            _arenaRoot = arenaRoot;
            _isPointerOverUi = isPointerOverUi;
        }

        /// <summary>Updates arena physical scale within canonical M4 bounds [0.035..0.065] m/cell.</summary>
        public void SetScale(float renderScale)
        {
            float clamped = Mathf.Clamp(renderScale, 0.035f, 0.065f);
            if (Mathf.Approximately(clamped, _renderScale))
            {
                return;
            }

            _renderScale = clamped;
            if (_arenaRoot != null)
            {
                _arenaRoot.localScale = Vector3.one * _renderScale;
            }

            ScaleChanged?.Invoke(_renderScale);
        }

        private void OnEnable()
        {
            if (_planeManager != null)
            {
                _planeManager.trackablesChanged.AddListener(OnPlanesChanged);
            }
        }

        private void OnDisable()
        {
            if (_planeManager != null)
            {
                _planeManager.trackablesChanged.RemoveListener(OnPlanesChanged);
            }
        }

        private void Update()
        {
            if (_state == OriginState.Locked)
            {
                SmoothAnchorAlignment();
                return;
            }

            if (_raycastManager == null)
            {
                return;
            }

            if (TryGetScreenTap(out Vector2 screenPos) && (_isPointerOverUi == null || !_isPointerOverUi(screenPos)))
            {
                TryPlaceCandidateAt(screenPos);
            }
        }

        private void SmoothAnchorAlignment()
        {
            if (_lockedAnchor == null || _arenaRoot == null)
            {
                return;
            }

            // Cap per-frame AR anchor drift smoothing cleanly to <= 2cm/frame per GDD §13 without touching physics.
            Vector3 targetPos = _lockedAnchor.transform.position;
            Quaternion targetRot = _lockedAnchor.transform.rotation;
            _arenaPose = new Pose(
                Vector3.MoveTowards(_arenaPose.position, targetPos, MaxAnchorSmoothStepMeters),
                Quaternion.Slerp(_arenaPose.rotation, targetRot, 0.35f));
            _arenaRoot.SetPositionAndRotation(_arenaPose.position, _arenaPose.rotation);
        }

        /// <summary>Places a candidate directly at an explicit world pose (for Calibration reticle fallback or tests).</summary>
        public void SetCandidatePose(Pose pose)
        {
            _arenaPose = pose;
            ApplyPoseToRoot();
            SetState(OriginState.Candidate);
        }

        /// <inheritdoc />
        public void BeginSearch()
        {
            ClearAnchor();
            SetPlanesVisible(true);
            SetState(OriginState.Searching);
        }

        /// <inheritdoc />
        public void ConfirmCandidate()
        {
            if (_state != OriginState.Candidate)
            {
                return;
            }

            CreateAnchorAtCandidate();
            SetPlanesVisible(false);
            SetState(OriginState.Locked);
            Log.Info("AR", $"Arena origin locked at {_arenaPose.position}");
        }

        /// <inheritdoc />
        public void ResetOrigin()
        {
            BeginSearch();
        }

        /// <summary>Rotates candidate arena pose around vertical Y axis before locking.</summary>
        public void RotateCandidateYaw(float deltaDegrees)
        {
            if (_state != OriginState.Candidate)
            {
                return;
            }

            _arenaPose = new Pose(_arenaPose.position, _arenaPose.rotation * Quaternion.Euler(0f, deltaDegrees, 0f));
            ApplyPoseToRoot();
        }

        private void OnPlanesChanged(ARTrackablesChangedEventArgs<ARPlane> args)
        {
            if (_planeManager == null)
            {
                return;
            }

            int validCount = 0;
            foreach (ARPlane plane in _planeManager.trackables)
            {
                if (plane.trackingState == TrackingState.Tracking &&
                    plane.size.x >= _minPlaneWidthMeters &&
                    plane.size.y >= _minPlaneDepthMeters)
                {
                    validCount++;
                }
            }

            if (validCount != _detectedPlaneCount)
            {
                _detectedPlaneCount = validCount;
                PlaneCountChanged?.Invoke(_detectedPlaneCount);
            }
        }

        private void TryPlaceCandidateAt(Vector2 screenPosition)
        {
            _rayHits.Clear();
            if (!_raycastManager.Raycast(screenPosition, _rayHits, TrackableType.PlaneWithinPolygon) || _rayHits.Count == 0)
            {
                return;
            }

            Pose hitPose = _rayHits[0].pose;
            Vector3 flatForward = Vector3.ProjectOnPlane(Camera.main != null ? Camera.main.transform.forward : Vector3.forward, Vector3.up);
            Quaternion yaw = flatForward.sqrMagnitude > 0.001f
                ? Quaternion.LookRotation(flatForward.normalized, Vector3.up)
                : Quaternion.identity;

            _arenaPose = new Pose(hitPose.position, yaw);
            ApplyPoseToRoot();
            SetState(OriginState.Candidate);
        }

        private void CreateAnchorAtCandidate()
        {
            ClearAnchor();
            if (_arenaRoot == null)
            {
                return;
            }

            ApplyPoseToRoot();
            if (_anchorManager != null)
            {
                _lockedAnchor = _arenaRoot.gameObject.AddComponent<ARAnchor>();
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

        private void ApplyPoseToRoot()
        {
            if (_arenaRoot != null)
            {
                _arenaRoot.SetPositionAndRotation(_arenaPose.position, _arenaPose.rotation);
            }
        }

        private void SetPlanesVisible(bool visible)
        {
            if (_planeManager == null)
            {
                return;
            }

            _planeManager.enabled = visible;
            foreach (ARPlane plane in _planeManager.trackables)
            {
                plane.gameObject.SetActive(visible);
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

        private static bool TryGetScreenTap(out Vector2 position)
        {
            Touchscreen touch = Touchscreen.current;
            if (touch != null && touch.primaryTouch.press.wasPressedThisFrame)
            {
                position = touch.primaryTouch.position.ReadValue();
                return true;
            }

            Mouse mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame)
            {
                position = mouse.position.ReadValue();
                return true;
            }

            position = default;
            return false;
        }
    }
}
