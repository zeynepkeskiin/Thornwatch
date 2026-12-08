using Game.Runtime.PlayerSystem;
using Unity.Cinemachine;
using UnityEngine;

namespace Game.Runtime.CameraSystem
{
  
    public sealed class PlayerCameraRig : MonoBehaviour
    {
        private const int ActivePriority = 20;
        private const int InactivePriority = 10;
        private const float ZoomDeadZone = 0.01f;

        [SerializeField, Tooltip("Camera settings (Data/Gameplay/PlayerCamera).\nKamera ayarları (Data/Gameplay/PlayerCamera).")]
        private PlayerCameraSo _settings;

        [SerializeField, Tooltip("The pivot on the player at head height; both cameras follow it.\nOyuncunun baş hizasındaki pivot; iki kamera da onu izler.")]
        private Transform _pivot;

        [SerializeField] private CinemachineBrain _brain;
        [SerializeField] private CinemachineCamera _shoulderCamera;
        [SerializeField] private CinemachineThirdPersonFollow _shoulderFollow;
        [SerializeField] private CinemachineCamera _farCamera;
        [SerializeField] private CinemachineThirdPersonFollow _farFollow;

        private PlayerInputReader _input;
        private float _yaw;
        private float _pitch;
        private float _farDistance;
        private bool _farMode;

        public bool IsFarMode => _farMode;

        /// <summary>The pivot's heading; the motor walks relative to it.</summary>
        public Transform Heading => _pivot;

        public void Init(PlayerInputReader input, float startYaw)
        {
            _input = input;
            _yaw = startYaw;
            _pitch = _settings.ShoulderStartPitch;
            _farDistance = _settings.FarStartDistance;

            _brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, _settings.ModeBlendTime);

            _shoulderCamera.Lens.FieldOfView = _settings.ShoulderFov;
            _shoulderFollow.CameraDistance = _settings.ShoulderDistance;
            _shoulderFollow.ShoulderOffset = _settings.ShoulderOffset;
            _shoulderFollow.VerticalArmLength = _settings.ShoulderVerticalArm;
            _shoulderFollow.AvoidObstacles.Enabled = true;
            _shoulderFollow.AvoidObstacles.CollisionFilter = _settings.ShoulderObstacleLayers;
            _shoulderFollow.AvoidObstacles.CameraRadius = _settings.ShoulderCollisionRadius;

            _farCamera.Lens.FieldOfView = _settings.FarFov;
            _farFollow.ShoulderOffset = Vector3.zero;
            _farFollow.VerticalArmLength = 0f;
            _farFollow.AvoidObstacles.Enabled = false;

            SetMode(false);
            LockCursor(true);
            ApplyPivot();
            enabled = true;
        }

        public void DeInit()
        {
            enabled = false;
            LockCursor(false);
            _input = null;
        }

        private void Update()
        {
            if (_input.ReleaseCursorPressed)
            {
                LockCursor(false);
            }
            else if (_input.LockCursorPressed && Cursor.lockState != CursorLockMode.Locked)
            {
                LockCursor(true);
            }

            if (_input.CameraTogglePressed)
            {
                SetMode(!_farMode);
            }

            if (Cursor.lockState == CursorLockMode.Locked)
            {
                Vector2 look = _input.LookMouse * _settings.MouseSensitivity + _input.LookStick * (_settings.StickSensitivity * Time.deltaTime);
                _yaw += look.x;
                _pitch -= look.y;
            }

            float zoom = _input.Zoom;
            if (_farMode && Mathf.Abs(zoom) > ZoomDeadZone)
            {
                _farDistance = Mathf.Clamp(_farDistance - Mathf.Sign(zoom) * _settings.FarZoomStep, _settings.FarDistanceMin, _settings.FarDistanceMax);
            }

            ApplyPivot();
        }

        private void SetMode(bool far)
        {
            _farMode = far;
            _shoulderCamera.Priority = far ? InactivePriority : ActivePriority;
            _farCamera.Priority = far ? ActivePriority : InactivePriority;
            _pitch = far ? _settings.FarStartPitch : _settings.ShoulderStartPitch;
        }

        private void ApplyPivot()
        {
            _pitch = _farMode
                ? Mathf.Clamp(_pitch, _settings.FarPitchMin, _settings.FarPitchMax)
                : Mathf.Clamp(_pitch, _settings.ShoulderPitchMin, _settings.ShoulderPitchMax);
            _pivot.rotation = Quaternion.Euler(_pitch, _yaw, 0f);
            _farFollow.CameraDistance = _farDistance;
        }

        private static void LockCursor(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }
    }
}
