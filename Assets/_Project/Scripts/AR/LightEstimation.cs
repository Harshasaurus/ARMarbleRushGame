using UnityEngine;
using UnityEngine.XR.ARFoundation;

namespace MarbleCraft.AR
{
    /// <summary>Applies ARCameraManager ambient light intensity, color correction, and main light direction to scene shadows.</summary>
    public sealed class LightEstimation : MonoBehaviour
    {
        [SerializeField] private ARCameraManager _cameraManager;
        [SerializeField] private Light _mainLight;
        [SerializeField] private float _minIntensity = 0.55f;
        [SerializeField] private float _maxIntensity = 2.0f;
        [SerializeField] private float _smoothingRate = 8.0f;

        private float _targetIntensity = 1.15f;
        private Color _targetColor = Color.white;
        private Quaternion _targetLightRot = Quaternion.Euler(52f, -32f, 0f);

        /// <summary>Last applied main directional light color.</summary>
        public Color CurrentLightColor => _mainLight != null ? _mainLight.color : _targetColor;

        /// <summary>Last applied main directional light intensity.</summary>
        public float CurrentLightIntensity => _mainLight != null ? _mainLight.intensity : _targetIntensity;

        /// <summary>Binds camera manager and directional light cleanly.</summary>
        public void Initialize(ARCameraManager cameraManager, Light mainLight)
        {
            if (_cameraManager != null)
            {
                _cameraManager.frameReceived -= OnCameraFrameReceived;
            }

            _cameraManager = cameraManager;
            _mainLight = mainLight;
            if (_mainLight != null)
            {
                _targetIntensity = _mainLight.intensity;
                _targetColor = _mainLight.color;
                _targetLightRot = _mainLight.transform.rotation;
            }

            if (isActiveAndEnabled && _cameraManager != null)
            {
                _cameraManager.frameReceived += OnCameraFrameReceived;
            }
        }

        private void OnEnable()
        {
            if (_cameraManager != null)
            {
                _cameraManager.frameReceived += OnCameraFrameReceived;
            }
        }

        private void OnDisable()
        {
            if (_cameraManager != null)
            {
                _cameraManager.frameReceived -= OnCameraFrameReceived;
            }
        }

        private void Update()
        {
            if (_mainLight == null)
            {
                return;
            }

            float t = Mathf.Clamp01(Time.unscaledDeltaTime * _smoothingRate);
            _mainLight.intensity = Mathf.Lerp(_mainLight.intensity, _targetIntensity, t);
            _mainLight.color = Color.Lerp(_mainLight.color, _targetColor, t);
            _mainLight.transform.rotation = Quaternion.Slerp(_mainLight.transform.rotation, _targetLightRot, t);
            RenderSettings.ambientLight = _mainLight.color * (_mainLight.intensity * 0.42f);
        }

        /// <summary>Updates target lighting parameters directly (for AR frames and deterministic EditMode/PlayMode tests).</summary>
        public void ApplyLightSample(float? averageBrightness, Color? colorCorrection, Vector3? mainLightDir = null, Color? mainLightColor = null, bool immediate = false)
        {
            if (averageBrightness.HasValue)
            {
                _targetIntensity = Mathf.Clamp(averageBrightness.Value * 1.4f, _minIntensity, _maxIntensity);
            }

            if (mainLightColor.HasValue)
            {
                _targetColor = mainLightColor.Value;
            }
            else if (colorCorrection.HasValue)
            {
                _targetColor = colorCorrection.Value;
            }

            if (mainLightDir.HasValue && mainLightDir.Value.sqrMagnitude > 0.001f)
            {
                _targetLightRot = Quaternion.LookRotation(mainLightDir.Value.normalized, Vector3.up);
            }

            if (immediate && _mainLight != null)
            {
                _mainLight.intensity = _targetIntensity;
                _mainLight.color = _targetColor;
                _mainLight.transform.rotation = _targetLightRot;
                RenderSettings.ambientLight = _targetColor * (_targetIntensity * 0.42f);
            }
        }

        private void OnCameraFrameReceived(ARCameraFrameEventArgs args)
        {
            ARLightEstimationData le = args.lightEstimation;
            ApplyLightSample(le.averageBrightness, le.colorCorrection, le.mainLightDirection, le.mainLightColor);
        }
    }
}
