using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace InvestigationGame
{
    [RequireComponent(typeof(CharacterController))]
    public sealed class FirstPersonController : MonoBehaviour
    {
        [SerializeField] private Camera viewCamera;
        [Min(0.1f)] [SerializeField] private float movementSpeed = 3.5f;
        [Min(0.001f)] [SerializeField] private float mouseSensitivity = 0.12f;
        [Range(30f, 89f)] [SerializeField] private float pitchLimit = 80f;
        [Min(0.1f)] [SerializeField] private float gravity = 20f;

        private CharacterController _controller;
        private InputModeRouter _input;
        private float _pitch;
        private float _verticalSpeed;
        private bool _wasExploring;

        public Camera ViewCamera => viewCamera;

        public void Initialize(InputModeRouter input)
        {
            _input = input ?? throw new ArgumentNullException(nameof(input));
            _controller = GetComponent<CharacterController>();
            if (viewCamera == null || !viewCamera.transform.IsChildOf(transform))
                throw new InvalidOperationException("FirstPersonController needs a child camera.");
            _pitch = Mathf.DeltaAngle(0f, viewCamera.transform.localEulerAngles.x);
        }

        private void Update()
        {
            if (_input == null || _input.Mode != InputMode.Exploration)
            {
                _verticalSpeed = 0f;
                _wasExploring = false;
                return;
            }

            // Ignore the first frame after resuming: the mouse may still contain
            // the last inspection drag or cursor-lock change.
            if (!_wasExploring)
            {
                _wasExploring = true;
                return;
            }

            // Mouse delta is already a per-frame displacement; no deltaTime multiplier.
            Vector2 look = _input.FindGameplayAction("Look")?.ReadValue<Vector2>() ?? Vector2.zero;
            if (look.sqrMagnitude > 0f)
            {
                transform.Rotate(Vector3.up, look.x * mouseSensitivity, Space.Self);
                _pitch = Mathf.Clamp(_pitch - look.y * mouseSensitivity, -pitchLimit, pitchLimit);
                viewCamera.transform.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
            }

            Vector2 move = _input.FindGameplayAction("Move")?.ReadValue<Vector2>() ?? Vector2.zero;
            move = Vector2.ClampMagnitude(move, 1f);

            float localMovementSpeed = ((_input.FindGameplayAction("Sprint")?.IsPressed()) == true) ? 
                (movementSpeed * 1.5f) : movementSpeed;
            
            Vector3 horizontal = (transform.right * move.x + transform.forward * move.y) * localMovementSpeed;
            
            if (_controller.isGrounded && _verticalSpeed <= 0f)
            {
                if (_input.FindGameplayAction("Jump")?.WasPressedThisFrame() == true)
                {
                    _verticalSpeed = 5f;
                }
                else
                {
                    _verticalSpeed = -2f;
                }
            }

            
            else
                _verticalSpeed -= gravity * Time.deltaTime;

            _controller.Move((horizontal + Vector3.up * _verticalSpeed) * Time.deltaTime);
        }
    }
}
