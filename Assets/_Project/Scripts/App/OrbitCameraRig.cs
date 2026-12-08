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
        [SerializeField] private float _minDistance = 0.45f;
        [SerializeField] private float _maxDistance = 1.65f;
        [SerializeField] private float _orbitSensitivity = 0.28f;
        [SerializeField] private float _zoomSensitivity = 0.06f;

        private bool _dragging;
        private Vector2 _lastPointerPos;

        private void OnEnable()
        {
            ApplyPose();
        }

        private void LateUpdate()
        {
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

            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                float dt = Time.unscaledDeltaTime;
                if (kb.qKey.isPressed || kb.leftArrowKey.isPressed) _yawDeg -= 65f * dt;
                if (kb.eKey.isPressed || kb.rightArrowKey.isPressed) _yawDeg += 65f * dt;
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
