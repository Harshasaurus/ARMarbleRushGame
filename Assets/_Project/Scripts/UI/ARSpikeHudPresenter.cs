using System;
using MarbleCraft.Sim;
using UnityEngine.UIElements;

namespace MarbleCraft.UI
{
    /// <summary>MVP presenter for the M0 AR Plane Spike overlay (shows plane count, lock, yaw, reset).</summary>
    public sealed class ARSpikeHudPresenter : IDisposable
    {
        private readonly Label _statusLabel;
        private readonly Label _planesLabel;
        private readonly Label _hintLabel;
        private readonly Button _lockButton;
        private readonly Button _resetButton;
        private readonly Button _rotLeftButton;
        private readonly Button _rotRightButton;
        private readonly Button _menuButton;

        /// <summary>Raised when Lock Table is pressed.</summary>
        public event Action LockRequested;

        /// <summary>Raised when Reset Origin is pressed.</summary>
        public event Action ResetRequested;

        /// <summary>Raised when Yaw nudge is pressed with signed degree delta.</summary>
        public event Action<float> RotateRequested;

        /// <summary>Raised when Menu navigation is pressed.</summary>
        public event Action MenuRequested;

        /// <summary>Constructs and binds the AR Spike overlay elements.</summary>
        public ARSpikeHudPresenter(VisualElement root)
        {
            if (root == null)
            {
                throw new ArgumentNullException(nameof(root));
            }

            _statusLabel = root.Q<Label>("lbl-status");
            _planesLabel = root.Q<Label>("lbl-planes");
            _hintLabel = root.Q<Label>("lbl-hint");
            _lockButton = root.Q<Button>("btn-lock");
            _resetButton = root.Q<Button>("btn-reset");
            _rotLeftButton = root.Q<Button>("btn-rot-left");
            _rotRightButton = root.Q<Button>("btn-rot-right");
            _menuButton = root.Q<Button>("btn-menu");

            if (_lockButton != null) _lockButton.clicked += OnLockClicked;
            if (_resetButton != null) _resetButton.clicked += OnResetClicked;
            if (_rotLeftButton != null) _rotLeftButton.clicked += OnRotLeftClicked;
            if (_rotRightButton != null) _rotRightButton.clicked += OnRotRightClicked;
            if (_menuButton != null) _menuButton.clicked += OnMenuClicked;

            UpdatePlaneCount(0);
            UpdateOriginStatus(false, false);
        }

        /// <summary>Updates displayed horizontal plane counter without per-frame allocations.</summary>
        public void UpdatePlaneCount(int count)
        {
            if (_planesLabel != null)
            {
                _planesLabel.text = count == 0 ? "PLANES: 0" : $"PLANES: {count}";
            }
        }

        /// <summary>Updates status text and button availability for Searching / Candidate / Locked states.</summary>
        public void UpdateOriginStatus(bool hasCandidate, bool isLocked)
        {
            if (_statusLabel != null)
            {
                _statusLabel.text = isLocked
                    ? $"ARENA LOCKED ({SimConstants.DefaultTableWidthMeters:0.00}m x {SimConstants.DefaultTableDepthMeters:0.00}m)"
                    : hasCandidate
                        ? "CANDIDATE READY · ADJUST YAW OR LOCK"
                        : "SCANNING HORIZONTAL TABLE SURFACE...";
            }

            if (_hintLabel != null)
            {
                _hintLabel.text = isLocked
                    ? "M0 AR Plane Spike verified! Wire box anchored to real table."
                    : hasCandidate
                        ? "Tap another spot to move or press LOCK TABLE to create ARAnchor."
                        : "Aim at a flat table (>= 0.6m x 0.4m) and tap to place 0.80m x 0.50m wire box.";
            }

            _lockButton?.SetEnabled(hasCandidate && !isLocked);
            _rotLeftButton?.SetEnabled(hasCandidate && !isLocked);
            _rotRightButton?.SetEnabled(hasCandidate && !isLocked);
        }

        /// <inheritdoc />
        public void Dispose()
        {
            if (_lockButton != null) _lockButton.clicked -= OnLockClicked;
            if (_resetButton != null) _resetButton.clicked -= OnResetClicked;
            if (_rotLeftButton != null) _rotLeftButton.clicked -= OnRotLeftClicked;
            if (_rotRightButton != null) _rotRightButton.clicked -= OnRotRightClicked;
            if (_menuButton != null) _menuButton.clicked -= OnMenuClicked;
        }

        private void OnLockClicked() => LockRequested?.Invoke();
        private void OnResetClicked() => ResetRequested?.Invoke();
        private void OnRotLeftClicked() => RotateRequested?.Invoke(-15f);
        private void OnRotRightClicked() => RotateRequested?.Invoke(15f);
        private void OnMenuClicked() => MenuRequested?.Invoke();
    }
}
