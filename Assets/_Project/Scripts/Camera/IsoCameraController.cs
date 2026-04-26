using Sky.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Sky.Camera
{
    [RequireComponent(typeof(UnityEngine.Camera))]
    public sealed class IsoCameraController : MonoBehaviour
    {
        [Header("Map")]
        [SerializeField] private int mapWidth = 1024;
        [SerializeField] private int mapHeight = 1024;
        [SerializeField] private float tileSize = 1f;

        [Header("Pan")]
        [SerializeField] private float keyboardPanSpeed = 80f;
        [SerializeField] private float mouseDragPanSpeed = 1f;

        [Header("Zoom")]
        [SerializeField] private float zoomSpeed = 8f;
        [SerializeField] private float minOrthographicSize = 12f;
        [SerializeField] private float maxOrthographicSize = 220f;

        [Header("View")]
        [SerializeField] private Vector3 fixedEulerAngles = new(45f, 45f, 0f);

        private UnityEngine.Camera _camera;
        private Vector2 _previousMousePosition;
        private bool _wasDragging;

        private void Awake()
        {
            _camera = GetComponent<UnityEngine.Camera>();
            _camera.orthographic = true;

            transform.rotation = Quaternion.Euler(fixedEulerAngles);
            ClampToMapBounds();
        }

        private void Update()
        {
            HandleKeyboardPan();
            HandleMouseDragPan();
            HandleZoom();

            ClampToMapBounds();
        }

        private void HandleKeyboardPan()
        {
            Keyboard keyboard = Keyboard.current;

            if (keyboard == null)
            {
                return;
            }

            Vector2 input = Vector2.zero;

            if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed)
            {
                input.y += 1f;
            }

            if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed)
            {
                input.y -= 1f;
            }

            if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed)
            {
                input.x += 1f;
            }

            if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed)
            {
                input.x -= 1f;
            }

            if (input.sqrMagnitude <= 0f)
            {
                return;
            }

            input.Normalize();

            Vector3 right = GetPlanarCameraRight();
            Vector3 forward = GetPlanarCameraForward();

            Vector3 movement = (right * input.x + forward * input.y) *
                               keyboardPanSpeed *
                               Time.deltaTime;

            transform.position += movement;
        }

        private void HandleMouseDragPan()
        {
            Mouse mouse = Mouse.current;

            if (mouse == null)
            {
                return;
            }

            bool isDragging = mouse.middleButton.isPressed || mouse.rightButton.isPressed;
            Vector2 currentMousePosition = mouse.position.ReadValue();

            if (!isDragging)
            {
                _wasDragging = false;
                _previousMousePosition = currentMousePosition;
                return;
            }

            if (!_wasDragging)
            {
                _wasDragging = true;
                _previousMousePosition = currentMousePosition;
                return;
            }

            Vector2 delta = currentMousePosition - _previousMousePosition;
            _previousMousePosition = currentMousePosition;

            Vector3 right = GetPlanarCameraRight();
            Vector3 forward = GetPlanarCameraForward();

            float worldUnitsPerPixel = _camera.orthographicSize * 2f / Mathf.Max(1, Screen.height);

            Vector3 movement = (-right * delta.x - forward * delta.y) *
                               worldUnitsPerPixel *
                               mouseDragPanSpeed;

            transform.position += movement;
        }

        private void HandleZoom()
        {
            Mouse mouse = Mouse.current;

            if (mouse == null)
            {
                return;
            }

            Vector2 scroll = mouse.scroll.ReadValue();

            if (Mathf.Abs(scroll.y) <= 0.01f)
            {
                return;
            }

            float zoomDelta = -scroll.y * zoomSpeed * Time.deltaTime;
            _camera.orthographicSize = Mathf.Clamp(
                _camera.orthographicSize + zoomDelta,
                minOrthographicSize,
                maxOrthographicSize);
        }

        private Vector3 GetPlanarCameraRight()
        {
            Vector3 right = transform.right;
            right.y = 0f;
            return right.normalized;
        }

        private Vector3 GetPlanarCameraForward()
        {
            Vector3 forward = transform.forward;
            forward.y = 0f;
            return forward.normalized;
        }

        private void ClampToMapBounds()
        {
            float maxX = mapWidth * tileSize;
            float maxZ = mapHeight * tileSize;

            Vector3 position = transform.position;

            position.x = Mathf.Clamp(position.x, 0f, maxX);
            position.z = Mathf.Clamp(position.z, 0f, maxZ);

            transform.position = position;
        }

        private void OnValidate()
        {
            if (mapWidth <= 0)
            {
                mapWidth = 1024;
            }

            if (mapHeight <= 0)
            {
                mapHeight = 1024;
            }

            if (tileSize <= 0f)
            {
                tileSize = 1f;
            }

            if (keyboardPanSpeed < 0f)
            {
                keyboardPanSpeed = 0f;
            }

            if (mouseDragPanSpeed < 0f)
            {
                mouseDragPanSpeed = 0f;
            }

            if (zoomSpeed < 0f)
            {
                zoomSpeed = 0f;
            }

            if (minOrthographicSize < 1f)
            {
                minOrthographicSize = 1f;
            }

            if (maxOrthographicSize < minOrthographicSize)
            {
                maxOrthographicSize = minOrthographicSize;
            }
        }
    }
}