using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using Primordia.Economy;

namespace Primordia.Visuals
{
    /// <summary>
    /// Camara orbital Cinemachine 3 (100% PC):
    /// - Orbitacion suave manteniendo clic derecho arrastrado
    /// - Zoom de inspeccion con la rueda del raton
    /// - Respiracion organica muy sutil en reposo
    /// - Control dinamico de FOV y distancia focal para Scale-Space Swapping
    /// </summary>
    public class OrbitalCameraRig : MonoBehaviour
    {
        public static OrbitalCameraRig Instance { get; private set; }

        [SerializeField] private CinemachineCamera virtualCamera;
        [SerializeField] private Transform orbitTarget;

        [Header("Parametros Orbitales")]
        [SerializeField] private float orbitSensitivity = 0.28f;
        [SerializeField] private float zoomSensitivity = 1.25f;
        [SerializeField] private float damping = 8.5f;

        private float _yaw = 28f;
        private float _pitch = 32f;
        private float _distance = 12.5f;

        private float _targetYaw = 28f;
        private float _targetPitch = 32f;
        private float _targetDistance = 12.5f;

        private float _minDist = 6.5f;
        private float _maxDist = 20.0f;
        private float _minPitch = 16f;
        private float _maxPitch = 72f;
        private float _baseFov = 40f;

        private float _idleTimer;
        private float _transitionZoomMult = 1f;
        private float _transitionFovOffset;

        public float CurrentFocusDistance => Vector3.Distance(
            virtualCamera != null ? virtualCamera.transform.position : transform.position,
            orbitTarget != null ? orbitTarget.position : Vector3.zero);

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        public void BindReferences(CinemachineCamera vcam, Transform target)
        {
            virtualCamera = vcam;
            orbitTarget = target;
        }

        public void ConfigureForScale(ScaleConfig cfg, bool snapImmediately)
        {
            if (cfg == null) return;
            _minDist = cfg.minDistance;
            _maxDist = cfg.maxDistance;
            _minPitch = cfg.pitchMin;
            _maxPitch = cfg.pitchMax;
            _baseFov = cfg.baseFov;

            _targetDistance = cfg.defaultDistance;
            _targetPitch = cfg.defaultPitch;
            _targetYaw = cfg.defaultYaw;

            if (snapImmediately)
            {
                _distance = _targetDistance;
                _pitch = _targetPitch;
                _yaw = _targetYaw;
                ApplyTransform(0f);
            }
        }

        public void SetTransitionOverride(float zoomMultiplier, float fovDelta)
        {
            _transitionZoomMult = Mathf.Max(0.25f, zoomMultiplier);
            _transitionFovOffset = fovDelta;
        }

        private void LateUpdate()
        {
            HandleMouseInput();

            float dt = Time.unscaledDeltaTime;
            _idleTimer += dt;

            // Respiracion organica sutil cuando no hay manipulacion directa del usuario
            float breathYaw = _idleTimer > 1.2f ? Mathf.Sin(Time.unscaledTime * 0.24f) * 2.4f * dt : 0f;
            float breathPitch = _idleTimer > 1.2f ? Mathf.Cos(Time.unscaledTime * 0.35f) * 0.65f : 0f;

            _targetYaw += breathYaw;
            float k = 1f - Mathf.Exp(-damping * dt);
            _yaw = Mathf.LerpAngle(_yaw, _targetYaw, k);
            _pitch = Mathf.Lerp(_pitch, Mathf.Clamp(_targetPitch + breathPitch, _minPitch, _maxPitch), k);
            _distance = Mathf.Lerp(_distance, _targetDistance, k);

            ApplyTransform(dt);
        }

        private void HandleMouseInput()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null) return;

            bool pointerOverUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();

            if (mouse.rightButton.isPressed && !pointerOverUi)
            {
                Vector2 delta = mouse.delta.ReadValue();
                if (delta.sqrMagnitude > 0.001f)
                {
                    _targetYaw += delta.x * orbitSensitivity;
                    _targetPitch = Mathf.Clamp(_targetPitch - delta.y * orbitSensitivity * 0.75f, _minPitch, _maxPitch);
                    _idleTimer = 0f;
                }
            }

            float scrollY = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(scrollY) > 0.01f && !pointerOverUi)
            {
                // Scroll positivo acerca; negativo aleja
                float step = Mathf.Sign(scrollY) * zoomSensitivity;
                _targetDistance = Mathf.Clamp(_targetDistance - step, _minDist, _maxDist);
                _idleTimer = 0f;
            }
        }

        private void ApplyTransform(float dt)
        {
            if (virtualCamera == null) return;

            Vector3 pivot = orbitTarget != null ? orbitTarget.position : Vector3.zero;
            Quaternion rot = Quaternion.Euler(_pitch, _yaw, 0f);
            float effectiveDist = _distance * _transitionZoomMult;
            Vector3 desiredPos = pivot + rot * (Vector3.back * effectiveDist);

            virtualCamera.transform.position = desiredPos;
            virtualCamera.transform.LookAt(pivot, Vector3.up);

            var lens = virtualCamera.Lens;
            lens.FieldOfView = Mathf.Clamp(_baseFov + _transitionFovOffset, 24f, 82f);
            virtualCamera.Lens = lens;
        }
    }
}
