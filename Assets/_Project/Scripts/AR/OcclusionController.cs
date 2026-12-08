using System;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace MarbleCraft.AR
{
    /// <summary>Manages optional AROcclusionManager depth mode with automatic low-FPS fallback per GDD §6.</summary>
    public sealed class OcclusionController : MonoBehaviour
    {
        public const float LowFpsThreshold = 28.0f;
        public const float LowFpsSustainDurationSec = 2.0f;

        [SerializeField] private AROcclusionManager _occlusionManager;
        [SerializeField] private bool _occlusionEnabled;

        private float _smoothedFps = 60f;
        private float _lowFpsTimer;

        /// <summary>True while depth occlusion is requested on.</summary>
        public bool IsOcclusionEnabled => _occlusionEnabled;

        /// <summary>Raised when occlusion state toggles or auto-disables on low FPS.</summary>
        public event Action<bool> OcclusionStateChanged;

        /// <summary>Raised specifically when auto-disabled due to sustained low frame rate.</summary>
        public event Action AutoDisabledOnLowFps;

        /// <summary>Binds AROcclusionManager and applies initial depth state cleanly.</summary>
        public void Initialize(AROcclusionManager occlusionManager, bool startEnabled = false)
        {
            _occlusionManager = occlusionManager;
            SetOcclusionEnabled(startEnabled, raiseEvent: false);
        }

        /// <summary>Enables (EnvironmentDepthMode.Fastest) or disables (Disabled) hand/table depth occlusion.</summary>
        public void SetOcclusionEnabled(bool enabled, bool raiseEvent = true)
        {
            _occlusionEnabled = enabled;
            _lowFpsTimer = 0f;
            if (_occlusionManager != null)
            {
                _occlusionManager.enabled = enabled;
                _occlusionManager.requestedEnvironmentDepthMode = enabled
                    ? EnvironmentDepthMode.Fastest
                    : EnvironmentDepthMode.Disabled;
            }

            if (raiseEvent)
            {
                OcclusionStateChanged?.Invoke(_occlusionEnabled);
            }
        }

        /// <summary>Advances FPS health monitor; returns true if occlusion had to auto-disable.</summary>
        public bool StepPerformanceGuard(float unscaledDeltaTime)
        {
            if (!_occlusionEnabled || unscaledDeltaTime <= 0.0001f)
            {
                _lowFpsTimer = 0f;
                return false;
            }

            float instFps = 1.0f / unscaledDeltaTime;
            _smoothedFps = Mathf.Lerp(_smoothedFps, instFps, 0.1f);
            if (_smoothedFps < LowFpsThreshold)
            {
                _lowFpsTimer += unscaledDeltaTime;
                if (_lowFpsTimer >= LowFpsSustainDurationSec)
                {
                    SetOcclusionEnabled(false);
                    AutoDisabledOnLowFps?.Invoke();
                    return true;
                }
            }
            else
            {
                _lowFpsTimer = 0f;
            }

            return false;
        }

        private void Update()
        {
            StepPerformanceGuard(Time.unscaledDeltaTime);
        }
    }
}
