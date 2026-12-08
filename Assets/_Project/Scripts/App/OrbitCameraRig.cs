using UnityEngine;
using UnityEngine.InputSystem;

namespace MarbleCraft.App
{
    /// <summary>Touch and mouse/keyboard tabletop orbit camera for Virtual Desk (Match_Flat) mode.</summary>
    public sealed class OrbitCameraRig : MonoBehaviour
    {
        [SerializeField] private Vector3 _focusPoint = new Vector3(0f, 0.08f, 0f);
        [SerializeField] private float _yawDeg = -32f;
        [SerializeField] private float _pitchDeg = 42f;
        [SerializeField] private float _distance = 0.92f;
        [SerializeField] private float _minDistance = 0.16f;
        [SerializeField] private float _maxDistance = 1.65f;
        [SerializeField] private float _orbitSensitivity = 0.28f;
        [SerializeField] private float _zoomSensitivity = 0.05f;

        private bool _dragging;
        private Vector2 _lastPointerPos;
        private float _lastPinchDist;
        private Vector2 _lastTouchMid;
        private float _multiTouchCooldownUntil = -1f;

        /// <summary>True while user is actively orbiting/zooming with mouse drag or 2+ fingers.</summary>
        public bool IsInteracting { get; private set; }

        /// <summary>True during or immediately after a multi-touch camera gesture.</summary>
        public bool IsMultiTouchActive => Time.unscaledTime < _multiTouchCooldownUntil;

        private void OnEnable()
        {
            ApplyPose();
        }

        private void OnDisable()
        {
            _dragging = false;
            _lastPinchDist = 0f;
            IsInteracting = false;
        }

        private void LateUpdate()
        {
            bool interactingThisFrame = false;
            Mouse mouse = Mouse.current;
            if (mouse != null)
            {
                if (mouse.rightButton.wasPressedThisFrame || mouse.middleButton.wasPressedThisFrame)
                {
                    _dragging = true;
                    _lastPointerPos = mouse.position.ReadValue();
                }
                else if (mouse.rightButton.wasReleasedThisFrame || mouse.middleButton.wasReleasedThisFrame)
                {
                    _dragging = false;
                }

                if (_dragging)
                {
                    interactingThisFrame = true;
                    Vector2 curr = mouse.position.ReadValue();
                    Vector2 delta = curr - _lastPointerPos;
                    _lastPointerPos = curr;
                    _yawDeg += delta.x * _orbitSensitivity;
                    _pitchDeg = Mathf.Clamp(_pitchDeg - delta.y * _orbitSensitivity, 16f, 80f);
                }

                float scrollY = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scrollY) > 0.01f)
                {
                    _distance = Mathf.Clamp(_distance - Mathf.Sign(scrollY) * _zoomSensitivity, _minDistance, _maxDistance);
                }
            }

            Touchscreen touch = Touchscreen.current;
            if (touch != null)
            {
                var touches = touch.touches;
                int firstIdx = -1;
                int secondIdx = -1;
                for (int i = 0; i < touches.Count; i++)
                {
                    if (touches[i].press.isPressed)
                    {
                        if (firstIdx < 0) firstIdx = i;
                        else if (secondIdx < 0)
                        {
                            secondIdx = i;
                            break;
                        }
                    }
                }

                if (secondIdx >= 0)
                {
                    interactingThisFrame = true;
                    _multiTouchCooldownUntil = Time.unscaledTime + 0.16f;

                    Vector2 p0 = touches[firstIdx].position.ReadValue();
                    Vector2 p1 = touches[secondIdx].position.ReadValue();
                    Vector2 mid = (p0 + p1) * 0.5f;
                    float pinchDist = Vector2.Distance(p0, p1);

                    if (_lastPinchDist > 0.01f)
                    {
                        Vector2 midDelta = mid - _lastTouchMid;
                        _yawDeg += midDelta.x * (_orbitSensitivity * 0.55f);
                        _pitchDeg = Mathf.Clamp(_pitchDeg - midDelta.y * (_orbitSensitivity * 0.55f), 16f, 80f);

                        float pinchDelta = pinchDist - _lastPinchDist;
                        _distance = Mathf.Clamp(_distance - pinchDelta * 0.0014f, _minDistance, _maxDistance);
                    }

                    _lastPinchDist = pinchDist;
                    _lastTouchMid = mid;
                }
                else
                {
                    _lastPinchDist = 0f;
                }
            }
            else
            {
                _lastPinchDist = 0f;
            }

            IsInteracting = interactingThisFrame;

            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                float dt = Time.unscaledDeltaTime;
                if (kb.leftArrowKey.isPressed) _yawDeg -= 65f * dt;
                if (kb.rightArrowKey.isPressed) _yawDeg += 65f * dt;
                if (kb.upArrowKey.isPressed) _pitchDeg = Mathf.Clamp(_pitchDeg + 45f * dt, 16f, 80f);
                if (kb.downArrowKey.isPressed) _pitchDeg = Mathf.Clamp(_pitchDeg - 45f * dt, 16f, 80f);
            }

            ApplyPose();
        }

        private void ApplyPose()
        {
            Quaternion rot = Quaternion.Euler(_pitchDeg, _yawDeg, 0f);
            Vector3 offset = rot * (Vector3.back * _distance);
            transform.SetPositionAndRotation(_focusPoint + offset, rot);
        }
    }
}
