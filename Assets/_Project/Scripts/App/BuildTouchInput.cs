using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace MarbleCraft.App
{
    /// <summary>Distinguishes clean single-finger build taps from multi-finger camera gestures and drags.</summary>
    public sealed class BuildTouchInput
    {
        private bool _touchCandidateActive;
        private int _candidateTouchId = -1;
        private Vector2 _startPos;
        private Vector2 _lastPos;
        private bool _disqualified;
        private float _multiTouchCooldownUntil = -1f;
        private float _lastTouchActivityUntil = -1f;

        /// <summary>True when a 2+ finger gesture is currently active or inside post-release debounce.</summary>
        public bool IsMultiTouchBlocked(float unscaledTime)
            => _disqualified && unscaledTime < _multiTouchCooldownUntil;

        /// <summary>Evaluates live hardware InputSystem state into pointer aim + commit tap signals.</summary>
        public bool ReadPointer(
            OrbitCameraRig orbitRig,
            Func<Vector2, bool> isPointerOverUi,
            out Vector2 aimScreenPos,
            out bool commitTapThisFrame)
        {
            float now = Time.unscaledTime;
            float tapSlopPx = Mathf.Max(22f, Screen.dpi * 0.14f);

            Touchscreen touch = Touchscreen.current;
            int pressedCount = 0;
            bool anyTouchActivity = false;
            TouchControl firstPressed = null;

            if (touch != null)
            {
                var touches = touch.touches;
                for (int i = 0; i < touches.Count; i++)
                {
                    TouchControl tc = touches[i];
                    if (tc.press.isPressed)
                    {
                        if (pressedCount == 0)
                        {
                            firstPressed = tc;
                        }

                        pressedCount++;
                        anyTouchActivity = true;
                    }
                    else if (tc.press.wasReleasedThisFrame)
                    {
                        anyTouchActivity = true;
                    }
                }
            }

            if (anyTouchActivity || _touchCandidateActive)
            {
                if (anyTouchActivity)
                {
                    _lastTouchActivityUntil = now + 0.40f;
                }

                return StepTouchState(
                    now,
                    tapSlopPx,
                    pressedCount,
                    firstPressed != null ? firstPressed.touchId.ReadValue() : -1,
                    firstPressed != null ? firstPressed.position.ReadValue() : Vector2.zero,
                    firstPressed != null && firstPressed.press.wasPressedThisFrame,
                    orbitRig != null && orbitRig.IsInteracting,
                    isPointerOverUi,
                    out aimScreenPos,
                    out commitTapThisFrame);
            }

            // Suppress emulated Mouse events shortly after touchscreen activity on mobile devices
            if (now < _lastTouchActivityUntil)
            {
                aimScreenPos = default;
                commitTapThisFrame = false;
                return false;
            }

            Mouse mouse = Mouse.current;
            if (mouse != null)
            {
                bool cameraBlocking = (orbitRig != null && orbitRig.IsInteracting)
                    || mouse.rightButton.isPressed
                    || mouse.middleButton.isPressed;
                if (cameraBlocking)
                {
                    aimScreenPos = default;
                    commitTapThisFrame = false;
                    return false;
                }

                aimScreenPos = mouse.position.ReadValue();
                commitTapThisFrame = mouse.leftButton.wasPressedThisFrame;
                return true;
            }

            aimScreenPos = default;
            commitTapThisFrame = false;
            return false;
        }

        /// <summary>Pure deterministic touch state evaluation helper (unit-testable without live devices).</summary>
        public bool StepTouchState(
            float now,
            float tapSlopPx,
            int pressedCount,
            int primaryTouchId,
            Vector2 primaryPos,
            bool primaryPressedThisFrame,
            bool orbitInteracting,
            Func<Vector2, bool> isPointerOverUi,
            out Vector2 aimScreenPos,
            out bool commitTapThisFrame)
        {
            if (pressedCount >= 2 || orbitInteracting)
            {
                _disqualified = true;
                _touchCandidateActive = true;
                _multiTouchCooldownUntil = now + 0.16f;
                aimScreenPos = default;
                commitTapThisFrame = false;
                return false;
            }

            if (pressedCount == 1)
            {
                if (now < _multiTouchCooldownUntil)
                {
                    _disqualified = true;
                    _touchCandidateActive = true;
                    aimScreenPos = default;
                    commitTapThisFrame = false;
                    return false;
                }

                if (!_touchCandidateActive || primaryPressedThisFrame)
                {
                    _touchCandidateActive = true;
                    _candidateTouchId = primaryTouchId;
                    _startPos = primaryPos;
                    _lastPos = primaryPos;
                    _disqualified = isPointerOverUi != null && isPointerOverUi(primaryPos);
                }
                else
                {
                    if (_candidateTouchId != primaryTouchId || Vector2.Distance(primaryPos, _startPos) > tapSlopPx)
                    {
                        _disqualified = true;
                    }

                    _lastPos = primaryPos;
                }

                if (_disqualified)
                {
                    aimScreenPos = default;
                    commitTapThisFrame = false;
                    return false;
                }

                aimScreenPos = primaryPos;
                commitTapThisFrame = false;
                return true;
            }

            // pressedCount == 0
            if (_touchCandidateActive)
            {
                bool allowCommit = !_disqualified
                    && now >= _multiTouchCooldownUntil
                    && !(isPointerOverUi != null && isPointerOverUi(_lastPos));
                Vector2 releasePos = _lastPos;
                _touchCandidateActive = false;
                _candidateTouchId = -1;
                _disqualified = false;

                if (allowCommit)
                {
                    aimScreenPos = releasePos;
                    commitTapThisFrame = true;
                    return true;
                }
            }

            aimScreenPos = default;
            commitTapThisFrame = false;
            return false;
        }
    }
}
