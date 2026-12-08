using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace MarbleCraft.UI
{
    /// <summary>MVP presenter for M4 CalibrationOverlay: step dots, scale slider [0.035..0.065], yaw controls, marker toggle, and Lock Table.</summary>
    public sealed class CalibrationOverlayPresenter : IDisposable
    {
        private readonly VisualElement _root;
        private readonly Label _step1;
        private readonly Label _step2;
        private readonly Label _step3;
        private readonly Label _planesLabel;
        private readonly Label _coachingLabel;
        private readonly Label _scaleLabel;
        private readonly Slider _scaleSlider;
        private readonly Button _originModeBtn;
        private readonly Button _yawLeftBtn;
        private readonly Button _yawRightBtn;
        private readonly Button _resetBtn;
        private readonly Button _lockBtn;
        private readonly Button _menuBtn;
        private readonly Button _virtualDeskBtn;

        public event Action LockRequested;
        public event Action ResetRequested;
        public event Action MenuRequested;
        public event Action VirtualDeskRequested;
        public event Action OriginModeToggled;
        public event Action<float> RotateRequested;
        public event Action<float> ScaleChanged;

        /// <summary>Binds CalibrationOverlay.uxml controls and registers zero-alloc UI callbacks.</summary>
        public CalibrationOverlayPresenter(VisualElement root)
        {
            _root = root ?? throw new ArgumentNullException(nameof(root));
            _step1 = _root.Q<Label>("step-1");
            _step2 = _root.Q<Label>("step-2");
            _step3 = _root.Q<Label>("step-3");
            _planesLabel = _root.Q<Label>("lbl-calib-planes");
            _coachingLabel = _root.Q<Label>("lbl-calib-coaching");
            _scaleLabel = _root.Q<Label>("lbl-calib-scale");
            _scaleSlider = _root.Q<Slider>("slider-calib-scale");
            _originModeBtn = _root.Q<Button>("btn-origin-mode");
            _yawLeftBtn = _root.Q<Button>("btn-calib-yaw-left");
            _yawRightBtn = _root.Q<Button>("btn-calib-yaw-right");
            _resetBtn = _root.Q<Button>("btn-calib-reset");
            _lockBtn = _root.Q<Button>("btn-calib-lock");
            _menuBtn = _root.Q<Button>("btn-calib-menu");
            _virtualDeskBtn = _root.Q<Button>("btn-virtual-desk");

            if (_lockBtn != null) _lockBtn.clicked += OnLockClicked;
            if (_resetBtn != null) _resetBtn.clicked += OnResetClicked;
            if (_menuBtn != null) _menuBtn.clicked += OnMenuClicked;
            if (_virtualDeskBtn != null) _virtualDeskBtn.clicked += OnVirtualDeskClicked;
            if (_originModeBtn != null) _originModeBtn.clicked += OnOriginModeClicked;
            if (_yawLeftBtn != null) _yawLeftBtn.clicked += OnYawLeftClicked;
            if (_yawRightBtn != null) _yawRightBtn.clicked += OnYawRightClicked;
            if (_scaleSlider != null) _scaleSlider.RegisterValueChangedCallback(OnScaleSliderChanged);

            UpdateOriginStatus(hasCandidate: false, isLocked: false);
            UpdatePlaneCount(0);
            SetScaleReadout(0.05f);
        }

        /// <summary>Shows or hides the Calibration overlay without destroying layout elements.</summary>
        public void SetVisible(bool visible)
        {
            _root.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
        }

        /// <summary>Updates detected horizontal surface count pill.</summary>
        public void UpdatePlaneCount(int count)
        {
            if (_planesLabel != null)
            {
                _planesLabel.text = count == 0 ? "PLANES: 0" : $"PLANES: {count}";
            }
        }

        /// <summary>Updates step dots, lock/yaw availability, and coaching guidance for Searching / Candidate / Locked states.</summary>
        public void UpdateOriginStatus(bool hasCandidate, bool isLocked)
        {
            _step1?.EnableInClassList("calib-step--active", !hasCandidate && !isLocked);
            _step2?.EnableInClassList("calib-step--active", hasCandidate && !isLocked);
            _step3?.EnableInClassList("calib-step--active", isLocked);

            _lockBtn?.SetEnabled(hasCandidate && !isLocked);
            _yawLeftBtn?.SetEnabled(hasCandidate && !isLocked);
            _yawRightBtn?.SetEnabled(hasCandidate && !isLocked);

            if (_coachingLabel != null)
            {
                _coachingLabel.text = isLocked
                    ? "Table locked! Start building on your AR tabletop."
                    : hasCandidate
                        ? "Adjust scale or yaw, then press LOCK TABLE to begin!"
                        : "Aim at a flat table (>= 0.6m x 0.4m) and tap to preview 0.80m x 0.50m box.";
            }
        }

        /// <summary>Displays AR unsupported or 15s no-plane coaching text cleanly.</summary>
        public void ShowCoachingMessage(string message)
        {
            if (_coachingLabel != null && !string.IsNullOrEmpty(message))
            {
                _coachingLabel.text = message;
            }
        }

        /// <summary>Updates active origin mode pill text ("MODE: PLANE" / "MODE: MARKER").</summary>
        public void SetOriginModeLabel(bool useSharedMarker)
        {
            if (_originModeBtn != null)
            {
                _originModeBtn.text = useSharedMarker ? "MODE: MARKER" : "MODE: PLANE";
            }
        }

        /// <summary>Updates scale readout showing current meter cell scale and resulting tabletop width x depth.</summary>
        public void SetScaleReadout(float scaleMeters)
        {
            float clamped = Mathf.Clamp(scaleMeters, 0.035f, 0.065f);
            if (_scaleSlider != null && !Mathf.Approximately(_scaleSlider.value, clamped))
            {
                _scaleSlider.SetValueWithoutNotify(clamped);
            }

            if (_scaleLabel != null)
            {
                _scaleLabel.text = $"SCALE: {clamped:0.000}m ({16f * clamped:0.00}m x {10f * clamped:0.00}m)";
            }
        }

        /// <inheritdoc />
        public void Dispose()
        {
            if (_lockBtn != null) _lockBtn.clicked -= OnLockClicked;
            if (_resetBtn != null) _resetBtn.clicked -= OnResetClicked;
            if (_menuBtn != null) _menuBtn.clicked -= OnMenuClicked;
            if (_virtualDeskBtn != null) _virtualDeskBtn.clicked -= OnVirtualDeskClicked;
            if (_originModeBtn != null) _originModeBtn.clicked -= OnOriginModeClicked;
            if (_yawLeftBtn != null) _yawLeftBtn.clicked -= OnYawLeftClicked;
            if (_yawRightBtn != null) _yawRightBtn.clicked -= OnYawRightClicked;
            if (_scaleSlider != null) _scaleSlider.UnregisterValueChangedCallback(OnScaleSliderChanged);
        }

        private void OnLockClicked() => LockRequested?.Invoke();
        private void OnResetClicked() => ResetRequested?.Invoke();
        private void OnMenuClicked() => MenuRequested?.Invoke();
        private void OnVirtualDeskClicked() => VirtualDeskRequested?.Invoke();
        private void OnOriginModeClicked() => OriginModeToggled?.Invoke();
        private void OnYawLeftClicked() => RotateRequested?.Invoke(-15f);
        private void OnYawRightClicked() => RotateRequested?.Invoke(15f);
        private void OnScaleSliderChanged(ChangeEvent<float> evt) => ScaleChanged?.Invoke(evt.newValue);
    }
}
