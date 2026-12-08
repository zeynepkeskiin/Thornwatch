using UnityEngine;

namespace Game.Runtime.PlayerSystem
{
    /// <summary>
    /// Camera-relative movement on a CharacterController: run / walk / sprint, turn smoothing,
    /// gravity and jump. The heading comes from the camera rig's yaw, not from the camera itself,
    /// so a blending camera never bends the walk direction.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class PlayerMotor : MonoBehaviour
    {
        [SerializeField, Tooltip("Movement settings (Data/Gameplay/PlayerMotor).\nHareket ayarları (Data/Gameplay/PlayerMotor).")]
        private PlayerMotorSo _settings;

        [SerializeField] private CharacterController _controller;
        [SerializeField, Tooltip("The visual that turns toward the move direction.\nHareket yönüne dönen görsel.")]
        private Transform _model;

        private PlayerInputReader _input;
        private Transform _heading;
        private Vector3 _planarVelocity;
        private Vector3 _acceleration;
        private float _verticalSpeed;
        private float _turnVelocity;
        private bool _walking;

        public bool IsGrounded => _controller.isGrounded;
        public Vector3 Velocity => _planarVelocity + Vector3.up * _verticalSpeed;

        public void Init(PlayerInputReader input, Transform heading)
        {
            _input = input;
            _heading = heading;
            enabled = true;
        }

        public void DeInit()
        {
            enabled = false;
            _input = null;
            _heading = null;
        }

        private void Update()
        {
            if (_input.WalkTogglePressed)
            {
                _walking = !_walking;
            }

            Vector2 move = Vector2.ClampMagnitude(_input.Move, 1f);
            Vector3 forward = Vector3.ProjectOnPlane(_heading.forward, Vector3.up).normalized;
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            Vector3 direction = forward * move.y + right * move.x;

            float speed = _walking ? _settings.WalkSpeed : _input.SprintHeld ? _settings.SprintSpeed : _settings.RunSpeed;
            _planarVelocity = Vector3.SmoothDamp(_planarVelocity, direction * speed, ref _acceleration, _settings.AccelerationTime);

            if (direction.sqrMagnitude > 0f)
            {
                float targetYaw = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
                float yaw = Mathf.SmoothDampAngle(_model.eulerAngles.y, targetYaw, ref _turnVelocity, _settings.TurnSmoothTime);
                _model.rotation = Quaternion.Euler(0f, yaw, 0f);
            }

            if (_controller.isGrounded)
            {
                _verticalSpeed = _settings.GroundStickSpeed;
                if (_input.JumpPressed)
                {
                    _verticalSpeed = Mathf.Sqrt(2f * -_settings.Gravity * _settings.JumpHeight);
                }
            }
            else
            {
                _verticalSpeed += _settings.Gravity * Time.deltaTime;
            }

            _controller.Move((_planarVelocity + Vector3.up * _verticalSpeed) * Time.deltaTime);
        }
    }
}
