using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Runtime.PlayerSystem
{
    /// <summary>
    /// Wraps the Player map of GameInput.inputactions and hands out this frame's values. The only
    /// class that knows action names.
    /// </summary>
    public sealed class PlayerInputReader : MonoBehaviour
    {
        private const string MapName = "Player";

        [SerializeField, Tooltip("The project's input actions asset (GameInput).\nProjenin giriş eylemleri dosyası (GameInput).")]
        private InputActionAsset _actions;

        private InputActionMap _map;
        private InputAction _move, _lookMouse, _lookStick, _sprint, _walkToggle, _jump, _cameraToggle, _zoom;
        private InputAction _releaseCursor, _lockCursor, _dayNightToggle, _recall;

        public Vector2 Move => _move.ReadValue<Vector2>();
        public Vector2 LookMouse => _lookMouse.ReadValue<Vector2>();
        public Vector2 LookStick => _lookStick.ReadValue<Vector2>();
        public bool SprintHeld => _sprint.IsPressed();
        public bool WalkTogglePressed => _walkToggle.WasPressedThisFrame();
        public bool JumpPressed => _jump.WasPressedThisFrame();
        public bool CameraTogglePressed => _cameraToggle.WasPressedThisFrame();
        public float Zoom => _zoom.ReadValue<float>();
        public bool ReleaseCursorPressed => _releaseCursor.WasPressedThisFrame();
        public bool LockCursorPressed => _lockCursor.WasPressedThisFrame();
        public bool DayNightTogglePressed => _dayNightToggle.WasPressedThisFrame();
        public bool RecallPressed => _recall.WasPressedThisFrame();

        public void Init()
        {
            _map = _actions.FindActionMap(MapName, true);
            _move = _map.FindAction("Move", true);
            _lookMouse = _map.FindAction("LookMouse", true);
            _lookStick = _map.FindAction("LookStick", true);
            _sprint = _map.FindAction("Sprint", true);
            _walkToggle = _map.FindAction("WalkToggle", true);
            _jump = _map.FindAction("Jump", true);
            _cameraToggle = _map.FindAction("CameraToggle", true);
            _zoom = _map.FindAction("Zoom", true);
            _releaseCursor = _map.FindAction("ReleaseCursor", true);
            _lockCursor = _map.FindAction("LockCursor", true);
            _dayNightToggle = _map.FindAction("DayNightToggle", true);
            _recall = _map.FindAction("Recall", true);
            _map.Enable();
        }

        public void DeInit()
        {
            _map.Disable();
        }
    }
}
