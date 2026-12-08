using System;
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
        private bool _panDragging;
        private Vector2 _lastPointerPos;
        private float _lastPinchDist;
        private Vector2 _lastTouchMid;
        private Vector2 _lastPanCentroid;
        private int _lastPanFingerCount;
        private bool _singleTouchActive;
        private int _singleTouchId = -1;
        private Vector2 _singleStartPos;
        private Vector2 _lastSinglePanPos;
        private bool _singleDragPanning;
        private bool _singleStartedOverUi;
        private float _multiTouchCooldownUntil = -1f;
        private Func<Vector2, bool> _isPointerOverUi;

        /// <summary>Current camera look-at focus point in world coordinates.</summary>
        public Vector3 FocusPoint => _focusPoint;

        /// <summary>True while user is actively orbiting, panning, or zooming.</summary>
        public bool IsInteracting { get; private set; }

        /// <summary>True during or immediately after a multi-touch camera gesture.</summary>
        public bool IsMultiTouchActive => Time.unscaledTime < _multiTouchCooldownUntil;

        /// <summary>Registers UI hit tester so 1-finger drags starting on HUD controls do not pan the map.</summary>
        public void SetUiHitTester(Func<Vector2, bool> isPointerOverUi) => _isPointerOverUi = isPointerOverUi;

        /// <summary>Pans focus point along camera screen X/Y plane (supports left/right/up/down/diagonal swipes).</summary>
        public void PanByScreenDelta(Vector2 screenDelta)
        {
            ApplyPose();
            float scale = Mathf.Max(_distance, 0.14f) * 0.00145f;
            Vector3 move = (-transform.right * screenDelta.x - transform.up * screenDelta.y) * scale;
            _focusPoint += move;
            _focusPoint.x = Mathf.Clamp(_focusPoint.x, -0.50f, 0.50f);
            _focusPoint.y = Mathf.Clamp(_focusPoint.y, -0.02f, 0.45f);
            _focusPoint.z = Mathf.Clamp(_focusPoint.z, -0.35f, 0.35f);
            ApplyPose();
        }

        private void OnEnable()
        {
            ApplyPose();
        }

        private void OnDisable()
        {
            _dragging = false;
            _panDragging = false;
            _lastPinchDist = 0f;
            _lastPanFingerCount = 0;
            _singleTouchActive = false;
            _singleDragPanning = false;
            IsInteracting = false;
        }

        private void LateUpdate()
        {
            bool interactingThisFrame = false;
            Keyboard kb = Keyboard.current;
            Mouse mouse = Mouse.current;
            if (mouse != null)
            {
                bool shiftHeld = kb != null && (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed);
                if (mouse.middleButton.wasPressedThisFrame || (shiftHeld && mouse.rightButton.wasPressedThisFrame))
                {
                    _panDragging = true;
                    _lastPointerPos = mouse.position.ReadValue();
                }
                else if (mouse.rightButton.wasPressedThisFrame)
                {
                    _dragging = true;
                    _lastPointerPos = mouse.position.ReadValue();
                }

                if (mouse.middleButton.wasReleasedThisFrame || mouse.rightButton.wasReleasedThisFrame)
                {
                    _dragging = false;
                    _panDragging = false;
                }

                if (_panDragging)
                {
                    interactingThisFrame = true;
                    Vector2 curr = mouse.position.ReadValue();
                    Vector2 delta = curr - _lastPointerPos;
                    _lastPointerPos = curr;
                    PanByScreenDelta(delta);
                }
                else if (_dragging)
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
                int pressedCount = 0;
                int firstIdx = -1;
                int secondIdx = -1;
                Vector2 centroid = Vector2.zero;

                for (int i = 0; i < touches.Count; i++)
                {
                    if (touches[i].press.isPressed)
                    {
                        if (firstIdx < 0) firstIdx = i;
                        else if (secondIdx < 0) secondIdx = i;
                        centroid += touches[i].position.ReadValue();
                        pressedCount++;
                    }
                }

                if (pressedCount >= 3)
                {
                    centroid /= pressedCount;
                    interactingThisFrame = true;
                    _multiTouchCooldownUntil = Time.unscaledTime + 0.16f;
                    _lastPinchDist = 0f;
                    _singleTouchActive = false;
                    _singleDragPanning = false;

                    if (_lastPanFingerCount == pressedCount)
                    {
                        PanByScreenDelta(centroid - _lastPanCentroid);
                    }

                    _lastPanCentroid = centroid;
                    _lastPanFingerCount = pressedCount;
                }
                else if (pressedCount == 2)
                {
                    interactingThisFrame = true;
                    _multiTouchCooldownUntil = Time.unscaledTime + 0.16f;
                    _lastPanFingerCount = 0;
                    _singleTouchActive = false;
                    _singleDragPanning = false;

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
                else if (pressedCount == 1)
                {
                    _lastPinchDist = 0f;
                    _lastPanFingerCount = 0;

                    var t = touches[firstIdx];
                    int tid = t.touchId.ReadValue();
                    Vector2 pos = t.position.ReadValue();
                    float panThresholdPx = Mathf.Max(22f, Screen.dpi * 0.14f);

                    if (Time.unscaledTime < _multiTouchCooldownUntil)
                    {
                        _singleTouchActive = false;
                        _singleDragPanning = false;
                    }
                    else if (!_singleTouchActive || _singleTouchId != tid || t.press.wasPressedThisFrame)
                    {
                        _singleTouchActive = true;
                        _singleTouchId = tid;
                        _singleStartPos = pos;
                        _lastSinglePanPos = pos;
                        _singleDragPanning = false;
                        _singleStartedOverUi = _isPointerOverUi != null && _isPointerOverUi(pos);
                    }
                    else if (!_singleStartedOverUi)
                    {
                        if (!_singleDragPanning && Vector2.Distance(pos, _singleStartPos) > panThresholdPx)
                        {
                            _singleDragPanning = true;
                            _lastSinglePanPos = pos;
                        }
                        else if (_singleDragPanning)
                        {
                            PanByScreenDelta(pos - _lastSinglePanPos);
                            _lastSinglePanPos = pos;
                            interactingThisFrame = true;
                        }
                    }
                }
                else
                {
                    _lastPinchDist = 0f;
                    _lastPanFingerCount = 0;
                    _singleTouchActive = false;
                    _singleDragPanning = false;
                }
            }
            else
            {
                _lastPinchDist = 0f;
                _lastPanFingerCount = 0;
                _singleTouchActive = false;
                _singleDragPanning = false;
            }

            IsInteracting = interactingThisFrame;

            if (kb != null)
            {
                float dt = Time.unscaledDeltaTime;
                if (kb.leftArrowKey.isPressed) _yawDeg -= 65f * dt;
                if (kb.rightArrowKey.isPressed) _yawDeg += 65f * dt;
                if (kb.upArrowKey.isPressed) _pitchDeg = Mathf.Clamp(_pitchDeg + 45f * dt, 16f, 80f);
                if (kb.downArrowKey.isPressed) _pitchDeg = Mathf.Clamp(_pitchDeg - 45f * dt, 16f, 80f);

                Vector2 kbPan = Vector2.zero;
                if (kb.aKey.isPressed) kbPan.x += 1f;
                if (kb.dKey.isPressed) kbPan.x -= 1f;
                if (kb.wKey.isPressed) kbPan.y -= 1f;
                if (kb.sKey.isPressed) kbPan.y += 1f;
                if (kbPan.sqrMagnitude > 0.01f)
                {
                    PanByScreenDelta(kbPan.normalized * (450f * dt));
                }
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
