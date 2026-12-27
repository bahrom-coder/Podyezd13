using UnityEngine;
using UnityEngine.InputSystem;
using Podyezd13.MobileControls;

namespace Podyezd13.Player
{
    /// <summary>
    /// First-person horror controller supporting both PC (Keyboard + Mouse)
    /// and Android (VirtualJoystick + TouchLookPanel) via Unity Input System.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class FirstPersonHorrorController : MonoBehaviour
    {
        [Header("Movement")]
        [SerializeField] private float walkSpeed = 3.2f;
        [SerializeField] private float sprintSpeed = 4.9f;
        [SerializeField] private float gravity = -18f;

        [Header("Look")]
        [SerializeField] private Transform cameraPivot;
        [SerializeField] private float mouseSensitivity = 0.14f;
        [SerializeField] private float touchSensitivity = 0.22f;
        [SerializeField] private float minPitch = -75f;
        [SerializeField] private float maxPitch = 75f;

        [Header("Flashlight & Immersion")]
        [SerializeField] private Light flashlight;
        [SerializeField] private float bobFrequency = 9.5f;
        [SerializeField] private float bobAmplitude = 0.045f;
        [SerializeField] private AudioSource footstepAudio;
        [SerializeField] private AudioClip footstepClip;

        [Header("Mobile UI")]
        [SerializeField] private VirtualJoystick joystick;
        [SerializeField] private TouchLookPanel lookPanel;
        [SerializeField] private GameObject mobileControlsRoot;

        private CharacterController _cc;
        private float _pitch;
        private float _yaw;
        private float _verticalVelocity;
        private float _bobTimer;
        private float _stepCycle;
        private Vector3 _basePivotLocalPos;
        private float _targetTilt;
        private float _currentTilt;
        private float _shakeTimer;
        private float _shakeMagnitude;
        private bool _touchSprint;
        private bool _controlsLocked = true;
        private bool _mobileUiEnabled;

        public Transform CameraTransform => cameraPivot != null ? cameraPivot : transform;

        public void Configure(
            Transform camPivot,
            Light flashLight,
            AudioSource stepSource,
            AudioClip stepClip,
            VirtualJoystick joy,
            TouchLookPanel look,
            GameObject mobileRoot)
        {
            cameraPivot = camPivot;
            flashlight = flashLight;
            footstepAudio = stepSource;
            footstepClip = stepClip;
            joystick = joy;
            lookPanel = look;
            mobileControlsRoot = mobileRoot;
            if (cameraPivot != null)
            {
                _basePivotLocalPos = cameraPivot.localPosition;
            }
        }

        private void Awake()
        {
            _cc = GetComponent<CharacterController>();
            if (cameraPivot != null)
            {
                _basePivotLocalPos = cameraPivot.localPosition;
            }
            _yaw = transform.eulerAngles.y;

            _mobileUiEnabled = Application.isMobilePlatform;
            ApplyMobileUiVisibility();
        }

        public void SetGameplayActive(bool active)
        {
            _controlsLocked = !active;
            if (!Application.isMobilePlatform && !_mobileUiEnabled)
            {
                Cursor.lockState = active ? CursorLockMode.Locked : CursorLockMode.None;
                Cursor.visible = !active;
            }
            else
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
        }

        public void TeleportTo(Vector3 worldPos, float yawDegrees, float pitchDegrees = 0f)
        {
            bool wasEnabled = _cc.enabled;
            _cc.enabled = false;
            transform.position = worldPos;
            _yaw = yawDegrees;
            _pitch = pitchDegrees;
            _verticalVelocity = 0f;
            transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
            if (cameraPivot != null)
            {
                cameraPivot.localRotation = Quaternion.Euler(_pitch, 0f, _currentTilt);
            }
            _cc.enabled = wasEnabled;
        }

        public void ToggleFlashlight()
        {
            if (flashlight != null)
            {
                flashlight.enabled = !flashlight.enabled;
            }
        }

        public void SetTouchSprinting(bool sprinting)
        {
            _touchSprint = sprinting;
        }

        public void SetCameraTilt(float tiltDegrees)
        {
            _targetTilt = tiltDegrees;
        }

        public void TriggerShake(float duration, float magnitude)
        {
            _shakeTimer = Mathf.Max(_shakeTimer, duration);
            _shakeMagnitude = Mathf.Max(_shakeMagnitude, magnitude);
        }

        private void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.mKey.wasPressedThisFrame)
            {
                _mobileUiEnabled = !_mobileUiEnabled;
                ApplyMobileUiVisibility();
                SetGameplayActive(!_controlsLocked);
            }

            if (_controlsLocked)
            {
                return;
            }

            HandleEscapeAndFocus(kb);
            HandleLook(kb);
            HandleMovement(kb);
            HandleFlashlightInput(kb);
            UpdateCameraEffects();
        }

        private void ApplyMobileUiVisibility()
        {
            if (mobileControlsRoot != null)
            {
                mobileControlsRoot.SetActive(_mobileUiEnabled);
            }
        }

        private void HandleEscapeAndFocus(Keyboard kb)
        {
            if (Application.isMobilePlatform || _mobileUiEnabled) return;

            if (kb != null && kb.escapeKey.wasPressedThisFrame)
            {
                bool locked = Cursor.lockState == CursorLockMode.Locked;
                Cursor.lockState = locked ? CursorLockMode.None : CursorLockMode.Locked;
                Cursor.visible = locked;
            }
            else if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }

        private void HandleLook(Keyboard kb)
        {
            Vector2 lookDelta = Vector2.zero;

            if (!_mobileUiEnabled && Mouse.current != null && Cursor.lockState == CursorLockMode.Locked)
            {
                lookDelta += Mouse.current.delta.ReadValue() * mouseSensitivity;
            }

            if (lookPanel != null)
            {
                lookDelta += lookPanel.ConsumeDelta() * touchSensitivity;
            }

            // Optional keyboard arrow look fallback
            if (kb != null)
            {
                if (kb.leftArrowKey.isPressed) lookDelta.x -= 95f * Time.deltaTime;
                if (kb.rightArrowKey.isPressed) lookDelta.x += 95f * Time.deltaTime;
            }

            _yaw += lookDelta.x;
            _pitch = Mathf.Clamp(_pitch - lookDelta.y, minPitch, maxPitch);
            transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
        }

        private void HandleMovement(Keyboard kb)
        {
            Vector2 moveInput = Vector2.zero;
            bool sprint = _touchSprint;

            if (kb != null)
            {
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) moveInput.y += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) moveInput.y -= 1f;
                if (kb.dKey.isPressed) moveInput.x += 1f;
                if (kb.aKey.isPressed) moveInput.x -= 1f;
                if (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed) sprint = true;
            }

            if (joystick != null && joystick.Direction.sqrMagnitude > 0.01f)
            {
                moveInput += joystick.Direction;
            }

            if (moveInput.sqrMagnitude > 1f)
            {
                moveInput.Normalize();
            }

            float speed = sprint ? sprintSpeed : walkSpeed;
            Vector3 moveDir = transform.right * moveInput.x + transform.forward * moveInput.y;

            if (_cc.isGrounded && _verticalVelocity < 0f)
            {
                _verticalVelocity = -2.5f;
            }
            _verticalVelocity += gravity * Time.deltaTime;

            Vector3 velocity = moveDir * speed + Vector3.up * _verticalVelocity;
            _cc.Move(velocity * Time.deltaTime);

            // Headbob & concrete footsteps
            float horizontalSpeed = new Vector3(_cc.velocity.x, 0f, _cc.velocity.z).magnitude;
            if (_cc.isGrounded && horizontalSpeed > 0.35f)
            {
                float rate = bobFrequency * (sprint ? 1.32f : 1f);
                _bobTimer += Time.deltaTime * rate;
                _stepCycle += Time.deltaTime * rate;

                if (_stepCycle >= Mathf.PI * 2f)
                {
                    _stepCycle -= Mathf.PI * 2f;
                    PlayFootstep();
                }
            }
            else
            {
                _bobTimer = Mathf.Lerp(_bobTimer, 0f, Time.deltaTime * 6f);
            }
        }

        private void PlayFootstep()
        {
            if (footstepAudio == null || footstepClip == null) return;
            footstepAudio.pitch = Random.Range(0.90f, 1.12f);
            footstepAudio.PlayOneShot(footstepClip, Random.Range(0.45f, 0.70f));
        }

        private void HandleFlashlightInput(Keyboard kb)
        {
            if (kb != null && kb.fKey.wasPressedThisFrame)
            {
                ToggleFlashlight();
            }
            else if (!_mobileUiEnabled && Mouse.current != null &&
                     Cursor.lockState == CursorLockMode.Locked &&
                     Mouse.current.rightButton.wasPressedThisFrame)
            {
                ToggleFlashlight();
            }
        }

        private void UpdateCameraEffects()
        {
            if (cameraPivot == null) return;

            _currentTilt = Mathf.Lerp(_currentTilt, _targetTilt, Time.deltaTime * 4f);

            float bobOffsetY = Mathf.Sin(_bobTimer) * bobAmplitude;
            float bobOffsetX = Mathf.Cos(_bobTimer * 0.5f) * (bobAmplitude * 0.45f);
            Vector3 shakeOffset = Vector3.zero;

            if (_shakeTimer > 0f)
            {
                _shakeTimer -= Time.deltaTime;
                shakeOffset = Random.insideUnitSphere * _shakeMagnitude;
                if (_shakeTimer <= 0f) _shakeMagnitude = 0f;
            }

            cameraPivot.localPosition = _basePivotLocalPos + new Vector3(bobOffsetX, bobOffsetY, 0f) + shakeOffset;
            cameraPivot.localRotation = Quaternion.Euler(_pitch, 0f, _currentTilt);
        }
    }
}
