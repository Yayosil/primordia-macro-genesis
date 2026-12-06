using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using Primordia.Audio;
using Primordia.Core;
using Primordia.Economy;
using Primordia.Gameplay;
using Primordia.Visuals;

namespace Primordia.Player
{
    /// <summary>
    /// Controlador de organismo jugador 100% PC:
    /// - Movimiento simultaneo con WASD/Flechas y sostener Clic Izquierdo hacia el cursor
    /// - Avatares evolutivos diferenciados para Escala 1 y Escala 2 + anillo fisico de absorcion
    /// - Habilidad activa Pulso de Absorcion ([Espacio] o clic derecho breve sin arrastrar)
    /// - Ralentizacion en Zona 3 Toxica modulada por Resistencia Extremofila y colision suave con obstaculos
    /// </summary>
    public class PlayerOrganismController : MonoBehaviour
    {
        public static PlayerOrganismController Instance { get; private set; }

        [Header("Avatares y Anillo")]
        [SerializeField] private Transform scale1AvatarRoot;
        [SerializeField] private Transform[] scale1Flagella = new Transform[2];
        [SerializeField] private Transform scale2AvatarRoot;
        [SerializeField] private Transform[] scale2Satellites = new Transform[5];
        [SerializeField] private Transform absorptionRingTransform;
        [SerializeField] private MeshRenderer absorptionRingRenderer;

        [Header("Habilidad Pulso de Absorcion")]
        [SerializeField] private float pulseCooldownSeconds = 6.0f;

        private Camera _cam;
        private ScaleConfig _activeConfig;
        private int _activeScale = 1;
        private readonly List<Vector3> _obstacles = new List<Vector3>();

        private Vector3 _velocity;
        private float _pulseCooldownRemaining;
        private MaterialPropertyBlock _ringMpb;

        // Deteccion de clic derecho breve vs arrastre orbital de camara
        private float _rightPressStartTime;
        private Vector2 _rightPressStartPos;
        private bool _rightPressPending;

        // Soporte opcional de prueba automatizada
        private Vector3? _debugMoveTarget;

        public bool IsInToxicZone { get; private set; }
        public float CurrentSpeed { get; private set; }
        public float PulseCooldownRemaining => _pulseCooldownRemaining;
        public float PulseCooldownDuration => pulseCooldownSeconds;
        public float PulseReadyNormalized => 1f - Mathf.Clamp01(_pulseCooldownRemaining / Mathf.Max(0.1f, pulseCooldownSeconds));

        private void Awake()
        {
            Instance = this;
            _cam = Camera.main;
            _ringMpb = new MaterialPropertyBlock();
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        public void BindAvatarReferences(
            Transform s1Root,
            Transform[] s1Flagella,
            Transform s2Root,
            Transform[] s2Sats,
            Transform ringTf,
            MeshRenderer ringMr)
        {
            scale1AvatarRoot = s1Root;
            scale1Flagella = s1Flagella;
            scale2AvatarRoot = s2Root;
            scale2Satellites = s2Sats;
            absorptionRingTransform = ringTf;
            absorptionRingRenderer = ringMr;
        }

        public void ConfigureForScale(int scaleIndex, ScaleConfig cfg, IReadOnlyList<Vector3> obstacles = null)
        {
            _activeScale = Mathf.Clamp(scaleIndex, 1, 2);
            _activeConfig = cfg;
            _obstacles.Clear();
            if (obstacles != null)
                _obstacles.AddRange(obstacles);

            float y = cfg != null ? cfg.playPlaneHeight : 0.35f;
            transform.position = new Vector3(0f, y, 0f);
            _velocity = Vector3.zero;
            _debugMoveTarget = null;

            if (scale1AvatarRoot != null) scale1AvatarRoot.gameObject.SetActive(_activeScale == 1);
            if (scale2AvatarRoot != null) scale2AvatarRoot.gameObject.SetActive(_activeScale >= 2);
            UpdateAbsorptionRingVisual();
        }

        public void SetDebugMoveTarget(Vector3? target) => _debugMoveTarget = target;

        private void Update()
        {
            if (_cam == null) _cam = Camera.main;

            if (PrimordiaGameController.Instance != null && PrimordiaGameController.Instance.Mode != PrimordiaMode.Playing)
            {
                AnimateIdleAvatar(Time.unscaledDeltaTime);
                return;
            }

            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            if (_pulseCooldownRemaining > 0f)
                _pulseCooldownRemaining = Mathf.Max(0f, _pulseCooldownRemaining - dt);

            UpdateMovement(dt);
            HandleAbsorptionPulseInput();
            AnimateActiveAvatar(dt);
            UpdateAbsorptionRingVisual();
        }

        private void UpdateMovement(float dt)
        {
            Vector3 desiredDir = Vector3.zero;
            Keyboard kb = Keyboard.current;
            Mouse mouse = Mouse.current;

            if (_cam != null)
            {
                Vector3 camFwd = _cam.transform.forward;
                camFwd.y = 0f;
                if (camFwd.sqrMagnitude < 0.001f) camFwd = Vector3.forward;
                camFwd.Normalize();
                Vector3 camRight = new Vector3(camFwd.z, 0f, -camFwd.x);

                if (kb != null)
                {
                    float h = 0f;
                    float v = 0f;
                    if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) h += 1f;
                    if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) h -= 1f;
                    if (kb.wKey.isPressed || kb.upArrowKey.isPressed) v += 1f;
                    if (kb.sKey.isPressed || kb.downArrowKey.isPressed) v -= 1f;
                    desiredDir = camRight * h + camFwd * v;
                }
            }

            // Si no hay teclas activas, mantener Clic Izquierdo guia suavemente hacia el cursor
            if (desiredDir.sqrMagnitude < 0.01f && mouse != null && mouse.leftButton.isPressed && _cam != null)
            {
                bool overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
                if (!overUi)
                {
                    float yPlane = _activeConfig != null ? _activeConfig.playPlaneHeight : transform.position.y;
                    Plane plane = new Plane(Vector3.up, new Vector3(0f, yPlane, 0f));
                    Ray ray = _cam.ScreenPointToRay(mouse.position.ReadValue());
                    if (plane.Raycast(ray, out float enter))
                    {
                        Vector3 hit = ray.GetPoint(enter);
                        Vector3 delta = hit - transform.position;
                        delta.y = 0f;
                        if (delta.magnitude > 0.45f)
                            desiredDir = delta.normalized;
                    }
                }
            }

            if (desiredDir.sqrMagnitude < 0.01f && _debugMoveTarget.HasValue)
            {
                Vector3 delta = _debugMoveTarget.Value - transform.position;
                delta.y = 0f;
                if (delta.magnitude > 0.35f)
                    desiredDir = delta.normalized;
                else
                    _debugMoveTarget = null;
            }

            if (desiredDir.sqrMagnitude > 1f)
                desiredDir.Normalize();

            EconomyManager eco = EconomyManager.Instance;
            float baseSpeed = eco != null ? eco.MoveSpeed : 6.0f;

            float zone2R = _activeConfig != null ? _activeConfig.zone2Radius : 18.5f;
            float distFromCenter = new Vector2(transform.position.x, transform.position.z).magnitude;
            IsInToxicZone = distFromCenter > zone2R;

            float toxicMult = IsInToxicZone && eco != null ? eco.ToxicSpeedMultiplier : 1.0f;
            float effectiveMaxSpeed = baseSpeed * toxicMult;

            Vector3 targetVel = desiredDir * effectiveMaxSpeed;
            _velocity = Vector3.Lerp(_velocity, targetVel, 1f - Mathf.Exp(-10.5f * dt));
            CurrentSpeed = _velocity.magnitude;

            Vector3 nextPos = transform.position + _velocity * dt;

            // Deslizamiento suave contra obstaculos locales (tuberias / rocas en Escala 2)
            float playerRadius = _activeScale >= 2 ? 0.95f : 0.65f;
            for (int i = 0; i < _obstacles.Count; i++)
            {
                Vector3 obs = _obstacles[i]; // x, z, radius
                Vector2 toPlayer = new Vector2(nextPos.x - obs.x, nextPos.z - obs.z);
                float minDist = obs.z + playerRadius;
                float d = toPlayer.magnitude;
                if (d < minDist && d > 0.001f)
                {
                    Vector2 push = toPlayer / d * minDist;
                    nextPos.x = obs.x + push.x;
                    nextPos.z = obs.z + push.y;
                }
            }

            // Limite de arena navegable circular
            float maxPlayR = (_activeConfig != null ? _activeConfig.playableRadius : 26f) - 0.85f;
            Vector2 xz = new Vector2(nextPos.x, nextPos.z);
            if (xz.magnitude > maxPlayR)
            {
                xz = xz.normalized * maxPlayR;
                nextPos.x = xz.x;
                nextPos.z = xz.y;
            }

            float planeY = _activeConfig != null ? _activeConfig.playPlaneHeight : 0.35f;
            nextPos.y = planeY + Mathf.Sin(Time.time * 2.4f) * 0.05f;
            transform.position = nextPos;

            if (_velocity.sqrMagnitude > 0.08f)
            {
                Quaternion targetRot = Quaternion.LookRotation(_velocity.normalized, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, 1f - Mathf.Exp(-11f * dt));
            }
        }

        private void HandleAbsorptionPulseInput()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.spaceKey.wasPressedThisFrame)
            {
                TriggerAbsorptionPulse();
                return;
            }

            Mouse mouse = Mouse.current;
            if (mouse == null) return;
            bool overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();

            if (mouse.rightButton.wasPressedThisFrame && !overUi)
            {
                _rightPressPending = true;
                _rightPressStartTime = Time.unscaledTime;
                _rightPressStartPos = mouse.position.ReadValue();
            }
            else if (mouse.rightButton.wasReleasedThisFrame && _rightPressPending)
            {
                _rightPressPending = false;
                float held = Time.unscaledTime - _rightPressStartTime;
                float moved = Vector2.Distance(mouse.position.ReadValue(), _rightPressStartPos);
                if (!overUi && held <= 0.24f && moved <= 10f)
                {
                    TriggerAbsorptionPulse();
                }
            }
        }

        public bool TriggerAbsorptionPulse()
        {
            if (_pulseCooldownRemaining > 0.01f)
                return false;

            _pulseCooldownRemaining = pulseCooldownSeconds;
            float baseAbsRadius = EconomyManager.Instance != null ? EconomyManager.Instance.AbsorptionRadius : 2.4f;
            float pulseRadius = baseAbsRadius * 2.15f;

            ShockwavePulseEffect.Instance?.SpawnPulse(transform.position, pulseRadius);
            ResourceNodeManager.Instance?.TriggerAbsorptionPulse(transform.position, pulseRadius);
            PrimordiaAudio.Instance?.PlayAbsorptionPulse();
            return true;
        }

        private void AnimateActiveAvatar(float dt)
        {
            float speedFactor = Mathf.Clamp01(CurrentSpeed / 8.0f);
            float rate = Mathf.Lerp(5.5f, 16.0f, speedFactor);
            float amp = Mathf.Lerp(10f, 34f, speedFactor);

            if (_activeScale == 1 && scale1Flagella != null)
            {
                for (int i = 0; i < scale1Flagella.Length; i++)
                {
                    if (scale1Flagella[i] == null) continue;
                    float phase = i * 1.4f;
                    float yaw = Mathf.Sin(Time.time * rate + phase) * amp;
                    scale1Flagella[i].localRotation = Quaternion.Euler(0f, yaw, 0f);
                }
            }
            else if (_activeScale >= 2 && scale2Satellites != null)
            {
                for (int i = 0; i < scale2Satellites.Length; i++)
                {
                    Transform s = scale2Satellites[i];
                    if (s == null) continue;
                    float ang = Time.time * (1.4f + speedFactor * 1.5f) + (i / (float)scale2Satellites.Length) * Mathf.PI * 2f;
                    float r = 1.05f + 0.12f * Mathf.Sin(Time.time * 2.5f + i);
                    s.localPosition = new Vector3(Mathf.Cos(ang) * r, Mathf.Sin(Time.time * 3f + i) * 0.14f, Mathf.Sin(ang) * r);
                }
            }
        }

        private void AnimateIdleAvatar(float dt)
        {
            AnimateActiveAvatar(dt);
        }

        private void UpdateAbsorptionRingVisual()
        {
            if (absorptionRingTransform == null) return;

            float radius = EconomyManager.Instance != null ? EconomyManager.Instance.AbsorptionRadius : 2.4f;
            float ringY = _activeScale >= 2 ? 0.24f : 0.12f;
            absorptionRingTransform.localScale = new Vector3(radius, 1f, radius);
            absorptionRingTransform.position = new Vector3(transform.position.x, ringY, transform.position.z);

            if (absorptionRingRenderer != null && _ringMpb != null)
            {
                float resist = EconomyManager.Instance != null ? EconomyManager.Instance.ResistanceFactor : 0f;
                Color ringCol = IsInToxicZone && resist < 0.99f
                    ? Color.Lerp(PrimordiaPalette.S1ToxinAcid, PrimordiaPalette.S1BioCyan, resist)
                    : PrimordiaPalette.S1BioCyan;
                Color hdr = ringCol * 0.95f;
                hdr.a = 0.42f;
                _ringMpb.SetColor("_BaseColor", hdr);
                absorptionRingRenderer.SetPropertyBlock(_ringMpb);
            }
        }
    }
}
