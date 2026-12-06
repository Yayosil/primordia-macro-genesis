using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace MicroPlanet
{
    /// <summary>
    /// Player controller using InputSystem project-wide actions (Move, Jump/Dash, Cancel/Pause).
    /// Zero direct device polling; supports both desktop &amp; mobile OnScreenControls.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class MicrobeController : MonoBehaviour
    {
        public static MicrobeController Instance { get; private set; }

        [Header("Movement")]
        [SerializeField] private float baseMoveSpeed = 6.2f;
        [SerializeField] private float dashImpulse = 12.5f;
        [SerializeField] private float dashCooldown = 0.85f;
        [SerializeField] private float arenaRadius = 15.2f;

        [Header("References")]
        [SerializeField] private MicrobeMotion motion;
        [SerializeField] private CinemachineImpulseSource impulseSource;
        [SerializeField] private Transform cameraFollowProxy;

        private CharacterController _cc;
        private InputAction _moveAction;
        private InputAction _jumpAction;
        private InputAction _sprintAction;
        private InputAction _cancelAction;

        private Vector2 _actionMove;
        private Vector2 _overrideMove;
        private bool _hasOverrideMove;
        private Vector3 _velocity;
        private float _dashTimer;
        private float _dashBurstTimer;
        private bool _dashQueued;
        private bool _pauseQueued;

        public Vector3 CurrentVelocity => _velocity;

        private void Awake()
        {
            Instance = this;
            _cc = GetComponent<CharacterController>();
            if (motion == null) motion = GetComponent<MicrobeMotion>();
            if (impulseSource == null) impulseSource = GetComponent<CinemachineImpulseSource>();
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        public void SetReferences(MicrobeMotion microbeMotion, Transform camProxy)
        {
            motion = microbeMotion;
            cameraFollowProxy = camProxy;
        }

        private void OnEnable()
        {
            if (InputSystem.actions == null) return;

            _moveAction = InputSystem.actions.FindAction("Player/Move");
            _jumpAction = InputSystem.actions.FindAction("Player/Jump");
            _sprintAction = InputSystem.actions.FindAction("Player/Sprint");
            _cancelAction = InputSystem.actions.FindAction("UI/Cancel");

            if (_moveAction != null)
            {
                _moveAction.performed += OnMovePerformed;
                _moveAction.canceled += OnMoveCanceled;
                _moveAction.Enable();
            }

            if (_jumpAction != null)
            {
                _jumpAction.performed += OnDashAction;
                _jumpAction.Enable();
            }

            if (_sprintAction != null)
            {
                _sprintAction.performed += OnDashAction;
                _sprintAction.Enable();
            }

            if (_cancelAction != null)
            {
                _cancelAction.performed += OnCancelPerformed;
                _cancelAction.Enable();
            }
        }

        private void OnDisable()
        {
            if (_moveAction != null)
            {
                _moveAction.performed -= OnMovePerformed;
                _moveAction.canceled -= OnMoveCanceled;
            }
            if (_jumpAction != null)
                _jumpAction.performed -= OnDashAction;
            if (_sprintAction != null)
                _sprintAction.performed -= OnDashAction;
            if (_cancelAction != null)
                _cancelAction.performed -= OnCancelPerformed;
        }

        private void OnMovePerformed(InputAction.CallbackContext ctx) => _actionMove = ctx.ReadValue<Vector2>();
        private void OnMoveCanceled(InputAction.CallbackContext ctx) => _actionMove = Vector2.zero;
        private void OnDashAction(InputAction.CallbackContext ctx) => _dashQueued = true;
        private void OnCancelPerformed(InputAction.CallbackContext ctx) => _pauseQueued = true;

        public void SetMoveInput(Vector2 move)
        {
            _overrideMove = Vector2.ClampMagnitude(move, 1f);
            _hasOverrideMove = move.sqrMagnitude > 0.0001f;
        }

        public void TriggerDash()
        {
            _dashQueued = true;
        }

        private void Update()
        {
            GameLoop loop = GameLoop.Instance;
            if (loop == null) return;

            if (_pauseQueued)
            {
                _pauseQueued = false;
                if (loop.State == RunState.Running)
                    loop.Pause();
                else if (loop.State == RunState.Paused)
                    loop.Resume();
            }

            if (loop.State != RunState.Running)
            {
                _dashQueued = false;
                if (motion != null)
                    motion.UpdateMotion(Vector3.zero, baseMoveSpeed, Time.deltaTime);
                SyncCameraProxy(Time.deltaTime);
                return;
            }

            float dt = Time.deltaTime;
            _dashTimer = Mathf.Max(0f, _dashTimer - dt);
            _dashBurstTimer = Mathf.Max(0f, _dashBurstTimer - dt);

            bool pointerOverUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            if (_dashQueued)
            {
                _dashQueued = false;
                if (!pointerOverUi && _dashTimer <= 0f)
                {
                    PerformDash();
                }
            }

            Vector2 moveInput = _hasOverrideMove ? _overrideMove : _actionMove;
            float maxSpeed = baseMoveSpeed * loop.MoveSpeedMultiplier;

            // Camera-relative planar movement
            Transform camTf = Camera.main != null ? Camera.main.transform : transform;
            Vector3 fwd = camTf.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
            fwd.Normalize();
            Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);

            Vector3 desiredDir = (fwd * moveInput.y + right * moveInput.x);
            if (desiredDir.sqrMagnitude > 1f) desiredDir.Normalize();

            if (_dashBurstTimer <= 0f)
            {
                Vector3 targetVel = desiredDir * maxSpeed;
                _velocity = Vector3.Lerp(_velocity, targetVel, 1f - Mathf.Exp(-14f * dt));
            }
            else
            {
                _velocity = Vector3.Lerp(_velocity, desiredDir * maxSpeed, 1f - Mathf.Exp(-4f * dt));
            }

            Vector3 moveStep = _velocity * dt;
            if (_cc.enabled)
                _cc.Move(moveStep);

            // Clamp within circular micro-planet crater arena
            Vector3 pos = transform.position;
            Vector2 planar = new Vector2(pos.x, pos.z);
            if (planar.magnitude > arenaRadius)
            {
                planar = planar.normalized * arenaRadius;
                transform.position = new Vector3(planar.x, 0f, planar.y);
            }
            else if (Mathf.Abs(pos.y) > 0.01f)
            {
                transform.position = new Vector3(pos.x, 0f, pos.z);
            }

            if (desiredDir.sqrMagnitude > 0.002f)
            {
                Quaternion targetRot = Quaternion.LookRotation(desiredDir, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, 1f - Mathf.Exp(-12f * dt));
            }

            if (motion != null)
                motion.UpdateMotion(_velocity, maxSpeed, dt);

            SyncCameraProxy(dt);
        }

        private void PerformDash()
        {
            _dashTimer = dashCooldown;
            _dashBurstTimer = 0.22f;
            Vector3 dir = _velocity.sqrMagnitude > 0.2f ? _velocity.normalized : transform.forward;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.001f) dir = transform.forward;
            _velocity = dir.normalized * (dashImpulse * (GameLoop.Instance != null ? GameLoop.Instance.MoveSpeedMultiplier : 1f));

            if (motion != null) motion.TriggerDashSquash();
            if (AudioSynthesizer.Instance != null) AudioSynthesizer.Instance.PlayDash();
            if (impulseSource != null) impulseSource.GenerateImpulse(0.18f);
        }

        private void SyncCameraProxy(float dt)
        {
            if (cameraFollowProxy == null) return;
            cameraFollowProxy.position = transform.position + Vector3.up * 0.5f;
        }
    }
}
