using System;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace MarbleCraft.AR
{
    /// <summary>Monitors ARSession state & notTrackingReason, triggers 5s lost-tracking pause and recovery, and emits UX hints.</summary>
    public sealed class TrackingMonitor : MonoBehaviour, ITrackingMonitor
    {
        public const float LostPauseThresholdSec = 5.0f;
        public const float NoPlaneCoachingThresholdSec = 15.0f;

        private TrackingQuality _quality = TrackingQuality.Good;
        private TrackingHint _hint = TrackingHint.None;
        private float _lostElapsedSec;
        private float _noPlaneElapsedSec;
        private bool _pauseSignaled;
        private bool _noPlaneCoachingFired;
        private bool _unsupportedFired;
        private bool _manualSimulationOverride;
        private ARSessionState _simulatedState = ARSessionState.SessionTracking;
        private NotTrackingReason _simulatedReason = NotTrackingReason.None;
        private Func<int> _getPlaneCount;
        private Func<bool> _isCalibrating;

        /// <inheritdoc />
        public TrackingQuality Quality => _quality;

        /// <inheritdoc />
        public TrackingHint Hint => _hint;

        /// <summary>Continuous seconds spent in Lost tracking state.</summary>
        public float LostDurationSec => _lostElapsedSec;

        /// <summary>True when ARSession reports Unsupported device capability.</summary>
        public bool IsArUnsupported { get; private set; }

        /// <summary>True when 5s tracking loss threshold paused the active match.</summary>
        public bool IsPausedForTrackingLoss => _pauseSignaled;

        /// <inheritdoc />
        public event Action<TrackingQuality> QualityChanged;

        /// <summary>Raised when coaching hint transitions.</summary>
        public event Action<TrackingHint> HintChanged;

        /// <summary>Raised once continuous tracking loss reaches 5.0 seconds.</summary>
        public event Action PauseThresholdReached;

        /// <summary>Raised when tracking recovers back to Good after loss.</summary>
        public event Action TrackingRecovered;

        /// <summary>Raised when device reports ARSessionState.Unsupported.</summary>
        public event Action UnsupportedDetected;

        /// <summary>Raised when calibration finds 0 horizontal planes for over 15 seconds.</summary>
        public event Action NoPlaneCoachingTriggered;

        /// <summary>Configures delegates for plane count & calibration phase without scene coupling.</summary>
        public void Initialize(Func<int> getPlaneCount, Func<bool> isCalibrating)
        {
            _getPlaneCount = getPlaneCount;
            _isCalibrating = isCalibrating;
        }

        /// <summary>Overrides ARSession native queries for deterministic automated testing or camera-cover simulation.</summary>
        public void SetSimulationOverride(bool enabled, ARSessionState state, NotTrackingReason reason)
        {
            _manualSimulationOverride = enabled;
            _simulatedState = state;
            _simulatedReason = reason;
        }

        private void Update()
        {
            ARSessionState sessionState = _manualSimulationOverride ? _simulatedState : ARSession.state;
            NotTrackingReason reason = _manualSimulationOverride ? _simulatedReason : ARSession.notTrackingReason;
            int planes = _getPlaneCount != null ? _getPlaneCount() : 0;
            bool calibrating = _isCalibrating != null && _isCalibrating();
            StepEvaluation(sessionState, reason, planes, calibrating, Time.unscaledDeltaTime);
        }

        /// <summary>Pure deterministic state machine evaluation advancing lost-tracking and coaching timers.</summary>
        public void StepEvaluation(
            ARSessionState sessionState,
            NotTrackingReason reason,
            int detectedPlaneCount,
            bool isCalibrating,
            float dt)
        {
            if (sessionState == ARSessionState.Unsupported)
            {
                IsArUnsupported = true;
                if (!_unsupportedFired)
                {
                    _unsupportedFired = true;
                    UnsupportedDetected?.Invoke();
                }

                SetQualityAndHint(TrackingQuality.Lost, TrackingHint.None);
                return;
            }

            if (isCalibrating && detectedPlaneCount == 0 && sessionState == ARSessionState.SessionTracking)
            {
                _noPlaneElapsedSec += Mathf.Max(0f, dt);
                if (_noPlaneElapsedSec >= NoPlaneCoachingThresholdSec && !_noPlaneCoachingFired)
                {
                    _noPlaneCoachingFired = true;
                    NoPlaneCoachingTriggered?.Invoke();
                }
            }
            else
            {
                _noPlaneElapsedSec = 0f;
                _noPlaneCoachingFired = false;
            }

            TrackingQuality nextQuality;
            TrackingHint nextHint;

            if (_manualSimulationOverride && sessionState == ARSessionState.None)
            {
                nextQuality = TrackingQuality.Lost;
                nextHint = MapReasonToHint(reason, defaultLostHint: TrackingHint.Relocalizing);
            }
            else if (sessionState == ARSessionState.SessionTracking && reason == NotTrackingReason.None)
            {
                nextQuality = TrackingQuality.Good;
                nextHint = TrackingHint.None;
            }
            else if (reason == NotTrackingReason.InsufficientLight ||
                     reason == NotTrackingReason.ExcessiveMotion ||
                     reason == NotTrackingReason.InsufficientFeatures)
            {
                // Covered camera reports InsufficientFeatures / InsufficientLight -> Lost when SessionInitializing or Relocalizing
                bool severe = sessionState != ARSessionState.SessionTracking || reason == NotTrackingReason.InsufficientLight || reason == NotTrackingReason.InsufficientFeatures;
                nextQuality = severe ? TrackingQuality.Lost : TrackingQuality.Limited;
                nextHint = MapReasonToHint(reason, TrackingHint.Relocalizing);
            }
            else if (sessionState == ARSessionState.SessionInitializing || reason == NotTrackingReason.Relocalizing)
            {
                nextQuality = TrackingQuality.Lost;
                nextHint = TrackingHint.Relocalizing;
            }
            else
            {
                nextQuality = TrackingQuality.Limited;
                nextHint = MapReasonToHint(reason, TrackingHint.Relocalizing);
            }

            if (nextQuality == TrackingQuality.Lost)
            {
                _lostElapsedSec += Mathf.Max(0f, dt);
                if (_lostElapsedSec >= LostPauseThresholdSec && !_pauseSignaled)
                {
                    _pauseSignaled = true;
                    PauseThresholdReached?.Invoke();
                }
            }
            else if (nextQuality == TrackingQuality.Good)
            {
                bool wasPaused = _pauseSignaled || _lostElapsedSec > 0f;
                _lostElapsedSec = 0f;
                if (wasPaused)
                {
                    _pauseSignaled = false;
                    TrackingRecovered?.Invoke();
                }
            }

            SetQualityAndHint(nextQuality, nextHint);
        }

        private static TrackingHint MapReasonToHint(NotTrackingReason reason, TrackingHint defaultLostHint)
        {
            return reason switch
            {
                NotTrackingReason.InsufficientLight => TrackingHint.TooDark,
                NotTrackingReason.ExcessiveMotion => TrackingHint.MoveSlower,
                NotTrackingReason.InsufficientFeatures => TrackingHint.NeedTexture,
                NotTrackingReason.Relocalizing => TrackingHint.Relocalizing,
                _ => defaultLostHint
            };
        }

        private void SetQualityAndHint(TrackingQuality nextQuality, TrackingHint nextHint)
        {
            if (_quality != nextQuality)
            {
                _quality = nextQuality;
                QualityChanged?.Invoke(_quality);
            }

            if (_hint != nextHint)
            {
                _hint = nextHint;
                HintChanged?.Invoke(_hint);
            }
        }
    }
}
