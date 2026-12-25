using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using Primordia.Economy;
using Primordia.Player;

namespace Primordia.Visuals
{
    /// <summary>
    /// Camara orbital de seguimiento Cinemachine 3 (100% PC):
    /// - Sigue suavemente al PlayerOrganismController en vista cenital inclinada (~52 deg)
    /// - Rotacion horizontal mediante Q / E o arrastrando Clic Derecho
    /// - Zoom fluido con la rueda del raton
    /// - Puente volumetrico de FOV/Zoom durante Scale-Space Swapping
    /// </summary>
    public class OrbitalCameraRig : MonoBehaviour
    {
        public static OrbitalCameraRig Instance { get; private set; }

        [SerializeField] private CinemachineCamera virtualCamera;
        [SerializeField] private Transform orbitTarget;

        [Header("Parametros de Seguimiento")]
        [SerializeField] private float followSmooth = 8.5f;
        [SerializeField] private float keyOrbitSpeed = 75f;
        [SerializeField] private float mouseOrbitSensitivity = 0.28f;
        [SerializeField] private float zoomSensitivity = 1.6f;
        [SerializeField] private float damping = 9.0f;

        private float _yaw = 24f;
        private float _pitch = 52f;
        private float _distance = 20.0f;

        private float _targetYaw = 24f;
        private float _targetPitch = 52f;
        private float _targetDistance = 20.0f;

        private float _minDist = 12.0f;
        private float _maxDist = 32.0f;
        private float _minPitch = 36f;
        private float _maxPitch = 68f;
        private float _baseFov = 44f;

        private float _transitionZoomMult = 1f;
        private float _transitionFovOffset;
        private float _evolutionZoomMult = 1f;
        private Vector3 _smoothedPivot = Vector3.zero;
        private float _shakeIntensity;
        private float _shakeRemaining;
        private float _shakeDuration = 0.25f;
        private float _dashFovKick;
        private float _dashFovTimer;
        private float _dashFovDuration = 0.34f;

        private float _tutorialBlend01;
        private float _tutorialCloseDist = 11.5f;
        private float _tutorialClosePitch = 46f;
        private float _flightCamBlend;
        private bool _inspectionZoomActive;
        private float _inspectionBlend01;
        private float _inspectionDist = 5.8f;
        private float _inspectionPitch = 20f;
        private bool _climaxOrbitActive;
        private Vector3 _climaxOrbitPivot;
        private float _climaxOrbitElapsed;
        private float _climaxOrbitDuration = 4.5f;
        private float _climaxStartYaw;

        private enum SpotlightCamState { Inactive, Focusing, Holding, Returning }
        private SpotlightCamState _spotState;
        private Transform _spotTarget;
        private Vector3 _spotTargetPos;
        private Vector3 _spotStartPivot;
        private float _spotStartDist;
        private float _spotStartPitch;
        private float _spotGoalDist;
        private float _spotGoalPitch;
        private float _spotElapsed;
        private float _spotDuration;
        private System.Action _spotReturnCallback;

        public bool IsSpotlightCameraActive => _spotState != SpotlightCamState.Inactive;
        public float CurrentEvolutionZoomMultiplier => _evolutionZoomMult;
        public float LastAppliedShakeIntensity { get; private set; }
        public float CurrentPitch => _pitch;
        public float CurrentEffectiveDistance => _distance * _evolutionZoomMult * _transitionZoomMult * Mathf.Lerp(1f, 1.28f, _flightCamBlend);
        public bool IsInspectionZoomActive => _inspectionZoomActive;
        public bool IsClimaxOrbitActive => _climaxOrbitActive;

        public void SetInspectionZoom(bool active, bool snap = false)
        {
            _inspectionZoomActive = active;
            if (snap)
            {
                _inspectionBlend01 = active ? 1f : 0f;
                if (active)
                {
                    _distance = _inspectionDist;
                    _pitch = _inspectionPitch;
                }
                ApplyTransform();
            }
        }

        public void BeginClimaxOrbit(Vector3 pivot, float duration = 4.5f)
        {
            _climaxOrbitActive = true;
            _climaxOrbitPivot = pivot;
            _climaxOrbitElapsed = 0f;
            _climaxOrbitDuration = Mathf.Max(0.5f, duration);
            _climaxStartYaw = _yaw;
        }

        public void EndClimaxOrbit()
        {
            _climaxOrbitActive = false;
        }

        public float CurrentFocusDistance => Vector3.Distance(
            virtualCamera != null ? virtualCamera.transform.position : transform.position,
            _smoothedPivot);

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
            float eraPitchOffset = cfg.scaleIndex >= 3 ? -4.0f : 0f;
            _targetPitch = Mathf.Clamp(cfg.defaultPitch + eraPitchOffset, _minPitch, _maxPitch);
            _targetYaw = cfg.defaultYaw;

            if (snapImmediately)
            {
                _distance = _targetDistance;
                _pitch = _targetPitch;
                _yaw = _targetYaw;
                _evolutionZoomMult = ComputeTargetEvolutionZoom();
                _smoothedPivot = ResolveFollowTarget();
                ApplyTransform();
            }
        }

        public void SetTransitionOverride(float zoomMultiplier, float fovDelta)
        {
            _transitionZoomMult = Mathf.Max(0.25f, zoomMultiplier);
            _transitionFovOffset = fovDelta;
        }

        public void SetTutorialCameraBlend(float blend01, float closeDistance = 11.5f, float closePitch = 46f, bool snapImmediately = false)
        {
            _tutorialBlend01 = Mathf.Clamp01(blend01);
            _tutorialCloseDist = closeDistance;
            _tutorialClosePitch = closePitch;
            if (snapImmediately)
            {
                _distance = Mathf.Lerp(_targetDistance, _tutorialCloseDist, _tutorialBlend01);
                _pitch = Mathf.Lerp(Mathf.Clamp(_targetPitch, _minPitch, _maxPitch), _tutorialClosePitch, _tutorialBlend01);
                _smoothedPivot = ResolveFollowTarget();
                if (orbitTarget != null)
                    orbitTarget.position = _smoothedPivot;
                ApplyTransform();
            }
        }

        public void BeginSpotlightFocus(Transform target, Vector3 fallbackWorldPos, float focusDistance, float duration = 0.45f)
        {
            _spotStartPivot = _smoothedPivot;
            _spotStartDist = _distance;
            _spotStartPitch = _pitch;
            _spotTarget = target;
            _spotTargetPos = target != null ? target.position : fallbackWorldPos;
            _spotGoalDist = Mathf.Clamp(focusDistance, 8.5f, 28f);
            _spotGoalPitch = Mathf.Clamp(_pitch, 42f, 54f);
            _spotElapsed = 0f;
            _spotDuration = Mathf.Max(0.05f, duration);
            _spotReturnCallback = null;
            _spotState = SpotlightCamState.Focusing;
        }

        public void EndSpotlightFocus(float returnDuration = 0.35f, System.Action onReturned = null)
        {
            if (_spotState == SpotlightCamState.Inactive)
            {
                onReturned?.Invoke();
                return;
            }
            _spotStartPivot = _smoothedPivot;
            _spotStartDist = _distance;
            _spotStartPitch = _pitch;
            _spotElapsed = 0f;
            _spotDuration = Mathf.Max(0.05f, returnDuration);
            _spotReturnCallback = onReturned;
            _spotState = SpotlightCamState.Returning;
        }

        public void CancelSpotlightImmediate()
        {
            _spotState = SpotlightCamState.Inactive;
            _spotTarget = null;
            _spotReturnCallback = null;
        }

        public void AddCameraShake(float intensity, float duration = 0.24f)
        {
            if (intensity <= 0.001f) return;
            _shakeIntensity = Mathf.Max(_shakeIntensity, intensity);
            _shakeDuration = Mathf.Max(0.05f, duration);
            _shakeRemaining = Mathf.Max(_shakeRemaining, _shakeDuration);
            LastAppliedShakeIntensity = Mathf.Max(LastAppliedShakeIntensity, intensity);
        }

        public void TriggerDashFovKick(float deltaFov = 4.2f, float duration = 0.34f)
        {
            _dashFovKick = Mathf.Clamp(deltaFov, 0f, 10f);
            _dashFovDuration = Mathf.Max(0.10f, duration);
            _dashFovTimer = _dashFovDuration;
        }

        private Vector3 ResolveFollowTarget()
        {
            if (PlayerOrganismController.Instance != null)
                return PlayerOrganismController.Instance.transform.position;
            return orbitTarget != null ? orbitTarget.position : Vector3.zero;
        }

        private void LateUpdate()
        {
            float dt = Time.unscaledDeltaTime;

            if (IsSpotlightCameraActive)
            {
                UpdateSpotlightCamera(dt);
                return;
            }

            if (_climaxOrbitActive)
            {
                _climaxOrbitElapsed += dt;
                float u = Mathf.Clamp01(_climaxOrbitElapsed / Mathf.Max(0.5f, _climaxOrbitDuration));
                float ease = u * u * (3f - 2f * u);
                _smoothedPivot = Vector3.Lerp(_smoothedPivot, _climaxOrbitPivot + Vector3.up * 2.0f, 1f - Mathf.Exp(-3.5f * dt));
                _yaw = _climaxStartYaw + ease * 58f;
                _pitch = Mathf.Lerp(_pitch, 32f, 1f - Mathf.Exp(-2.5f * dt));
                _distance = Mathf.Lerp(_distance, _targetDistance * 1.48f, 1f - Mathf.Exp(-2.2f * dt));
                if (orbitTarget != null)
                    orbitTarget.position = _smoothedPivot;
                ApplyTransform();
                return;
            }

            HandleRotationAndZoom(dt);

            bool isFlying = PlayerOrganismController.Instance != null && PlayerOrganismController.Instance.IsAirborneFlight;
            _flightCamBlend = Mathf.Lerp(_flightCamBlend, isFlying ? 1f : 0f, 1f - Mathf.Exp((isFlying ? -3.4f : -2.8f) * dt));
            _inspectionBlend01 = Mathf.Lerp(_inspectionBlend01, _inspectionZoomActive ? 1f : 0f, 1f - Mathf.Exp(-7.5f * dt));

            Vector3 desiredPivot = ResolveFollowTarget() + Vector3.up * (0.65f * _inspectionBlend01);
            _smoothedPivot = Vector3.Lerp(_smoothedPivot, desiredPivot, 1f - Mathf.Exp(-followSmooth * dt));
            if (orbitTarget != null)
                orbitTarget.position = _smoothedPivot;

            float k = 1f - Mathf.Exp(-damping * dt);
            _yaw = Mathf.LerpAngle(_yaw, _targetYaw, k);
            float basePitch = Mathf.Lerp(Mathf.Clamp(_targetPitch, _minPitch, _maxPitch), _tutorialClosePitch, _tutorialBlend01);
            float gamePitch = Mathf.Max(_minPitch, basePitch - 5.5f * _flightCamBlend);
            float desiredPitch = Mathf.Lerp(gamePitch, _inspectionPitch, _inspectionBlend01);
            float gameDist = Mathf.Lerp(_targetDistance, _tutorialCloseDist, _tutorialBlend01);
            float desiredDistance = Mathf.Lerp(gameDist, _inspectionDist, _inspectionBlend01);
            _pitch = Mathf.Lerp(_pitch, desiredPitch, k);
            _distance = Mathf.Lerp(_distance, desiredDistance, k);

            float targetEvoZoom = ComputeTargetEvolutionZoom();
            _evolutionZoomMult = Mathf.Lerp(_evolutionZoomMult, targetEvoZoom, 1f - Mathf.Exp(-2.2f * dt));

            if (_shakeRemaining > 0f)
            {
                _shakeRemaining = Mathf.Max(0f, _shakeRemaining - dt);
                if (_shakeRemaining <= 0f)
                    _shakeIntensity = 0f;
            }
            if (_dashFovTimer > 0f)
                _dashFovTimer = Mathf.Max(0f, _dashFovTimer - dt);

            ApplyTransform();
        }

        private void UpdateSpotlightCamera(float dt)
        {
            if (_spotTarget != null)
                _spotTargetPos = _spotTarget.position;

            if (_spotState == SpotlightCamState.Focusing)
            {
                _spotElapsed += dt;
                float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_spotElapsed / _spotDuration));
                _smoothedPivot = Vector3.Lerp(_spotStartPivot, _spotTargetPos, u);
                _distance = Mathf.Lerp(_spotStartDist, _spotGoalDist, u);
                _pitch = Mathf.Lerp(_spotStartPitch, _spotGoalPitch, u);
                if (_spotElapsed >= _spotDuration)
                    _spotState = SpotlightCamState.Holding;
            }
            else if (_spotState == SpotlightCamState.Holding)
            {
                _smoothedPivot = Vector3.Lerp(_smoothedPivot, _spotTargetPos, 1f - Mathf.Exp(-10f * dt));
                _distance = _spotGoalDist;
            }
            else if (_spotState == SpotlightCamState.Returning)
            {
                _spotElapsed += dt;
                float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_spotElapsed / _spotDuration));
                Vector3 playerPivot = ResolveFollowTarget();
                float targetEvoZoom = ComputeTargetEvolutionZoom();
                _evolutionZoomMult = Mathf.Lerp(_evolutionZoomMult, targetEvoZoom, 1f - Mathf.Exp(-6.0f * dt));
                float returnDist = Mathf.Lerp(_targetDistance, _tutorialCloseDist, _tutorialBlend01);
                float returnPitch = Mathf.Lerp(Mathf.Clamp(_targetPitch, _minPitch, _maxPitch), _tutorialClosePitch, _tutorialBlend01);
                _smoothedPivot = Vector3.Lerp(_spotStartPivot, playerPivot, u);
                _distance = Mathf.Lerp(_spotStartDist, returnDist, u);
                _pitch = Mathf.Lerp(_spotStartPitch, returnPitch, u);

                if (_spotElapsed >= _spotDuration)
                {
                    _spotState = SpotlightCamState.Inactive;
                    _spotTarget = null;
                    System.Action cb = _spotReturnCallback;
                    _spotReturnCallback = null;
                    cb?.Invoke();
                }
            }

            if (orbitTarget != null)
                orbitTarget.position = _smoothedPivot;

            ApplyTransform();
        }

        private static float ComputeTargetEvolutionZoom()
        {
            int stage = EconomyManager.Instance != null ? EconomyManager.Instance.CurrentTaxonomicStage : 0;
            return stage switch
            {
                1 => 1.055f,
                2 => 1.110f,
                >= 3 => 1.165f,
                _ => 1.000f
            };
        }

        private void HandleRotationAndZoom(float dt)
        {
            Keyboard kb = Keyboard.current;
            bool lockEKeyForLeap = Primordia.Scales.ScaleSpaceManager.Instance != null
                && Primordia.Scales.ScaleSpaceManager.Instance.ActiveScaleIndex >= 3;
            if (kb != null)
            {
                if (kb.qKey.isPressed) _targetYaw -= keyOrbitSpeed * dt;
                if (!lockEKeyForLeap && kb.eKey.isPressed) _targetYaw += keyOrbitSpeed * dt;
            }

            Mouse mouse = Mouse.current;
            if (mouse == null) return;

            bool pointerOverUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();

            if (mouse.rightButton.isPressed && !pointerOverUi)
            {
                Vector2 delta = mouse.delta.ReadValue();
                if (delta.sqrMagnitude > 0.002f)
                {
                    _targetYaw += delta.x * mouseOrbitSensitivity;
                    _targetPitch = Mathf.Clamp(_targetPitch - delta.y * mouseOrbitSensitivity * 0.65f, _minPitch, _maxPitch);
                }
            }

            float scrollY = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(scrollY) > 0.01f && !pointerOverUi)
            {
                float step = Mathf.Sign(scrollY) * zoomSensitivity;
                _targetDistance = Mathf.Clamp(_targetDistance - step, _minDist, _maxDist);
            }
        }

        private void ApplyTransform()
        {
            if (virtualCamera == null) return;

            Quaternion rot = Quaternion.Euler(_pitch, _yaw, 0f);
            float gameDistMult = _evolutionZoomMult * _transitionZoomMult * Mathf.Lerp(1f, 1.28f, _flightCamBlend);
            float effectiveDist = _distance * Mathf.Lerp(gameDistMult, 1.0f, _inspectionBlend01);
            Vector3 desiredPos = _smoothedPivot + rot * (Vector3.back * effectiveDist);
            Vector3 lookTarget = _smoothedPivot;

            if (_shakeRemaining > 0f && _shakeIntensity > 0.001f)
            {
                float frac = Mathf.Clamp01(_shakeRemaining / Mathf.Max(0.01f, _shakeDuration));
                float amp = _shakeIntensity * frac * frac;
                float sT = Time.unscaledTime * 54f;
                Vector3 jolt = new Vector3(
                    Mathf.Sin(sT) * amp,
                    Mathf.Cos(sT * 1.37f) * amp * 0.72f,
                    Mathf.Sin(sT * 0.83f + 1.2f) * amp);
                desiredPos += jolt;
                lookTarget += jolt * 0.45f;
            }

            virtualCamera.transform.position = desiredPos;
            virtualCamera.transform.LookAt(lookTarget, Vector3.up);

            var lens = virtualCamera.Lens;
            float fovKick = _dashFovTimer > 0f
                ? _dashFovKick * Mathf.Sin((_dashFovTimer / Mathf.Max(0.05f, _dashFovDuration)) * Mathf.PI)
                : 0f;
            lens.FieldOfView = Mathf.Clamp(_baseFov + _transitionFovOffset + fovKick, 26f, 82f);
            virtualCamera.Lens = lens;
        }
    }
}
