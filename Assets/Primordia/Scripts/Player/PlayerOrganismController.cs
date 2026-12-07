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
    /// Controlador de organismo jugador 100% PC con evolucion morfologica impactante:
    /// - Movimiento con WASD/Flechas y mantener Clic Izquierdo
    /// - Impulso Hidrodinamico / Dash ([Shift]) para cruzar zonas toxicas y alcanzar micro-eventos
    /// - Pulso de Absorcion ([Espacio] / clic derecho breve), afectado por Hito 25% Osmosis Acelerada
    /// - Evolucion clara en camara: 6 organulos orbitales luminosos, 4 pares de flagelos largos o 8 aletas,
    ///   cuticula Fresnel rica y sobrealimentacion visual al superar Flujo Metabolico x2.0
    /// </summary>
    public class PlayerOrganismController : MonoBehaviour
    {
        public static PlayerOrganismController Instance { get; private set; }

        [Header("Avatares y Evolucion Fisica")]
        [SerializeField] private Transform visualRoot;
        [SerializeField] private Transform scale1AvatarRoot;
        [SerializeField] private Transform[] scale1Flagella = new Transform[8]; // 4 pares
        [SerializeField] private Transform scale2AvatarRoot;
        [SerializeField] private Transform[] scale2Satellites = new Transform[8];
        [SerializeField] private Transform[] organelleNodes = new Transform[6];
        [SerializeField] private MeshRenderer cuticleShellRenderer;
        [SerializeField] private MeshRenderer bodyPrimaryRenderer;
        [SerializeField] private TrailRenderer liquidTrail;
        [SerializeField] private ParticleSystem flowOverchargeParticles;
        [SerializeField] private ParticleSystem dashBurstParticles;

        [Header("Aura Organica de Absorcion")]
        [SerializeField] private Transform absorptionAuraTransform;
        [SerializeField] private MeshRenderer absorptionAuraRenderer;
        [SerializeField] private Transform[] auraSensorMotes = new Transform[8];

        [Header("Habilidades Activas")]
        [SerializeField] private float pulseCooldownSeconds = 6.0f;
        [SerializeField] private float dashCooldownSeconds = 4.5f;
        [SerializeField] private float dashDurationSeconds = 0.36f;
        [SerializeField] private float dashSpeedMultiplier = 2.65f;

        private Camera _cam;
        private ScaleConfig _activeConfig;
        private int _activeScale = 1;
        private readonly List<Vector3> _obstacles = new List<Vector3>();

        private Vector3 _velocity;
        private Vector3 _lastDesiredDir = Vector3.forward;
        private Vector3 _dashDirection = Vector3.forward;
        private float _pulseCooldownRemaining;
        private float _dashCooldownRemaining;
        private float _dashActiveTimer;
        private float _squashTimer;
        private float _absorbFlashTimer;

        private MaterialPropertyBlock _auraMpb;
        private MaterialPropertyBlock _bodyMpb;
        private MaterialPropertyBlock _cuticleMpb;
        private MaterialPropertyBlock _organelleMpb;

        // Clic derecho breve vs arrastre orbital
        private float _rightPressStartTime;
        private Vector2 _rightPressStartPos;
        private bool _rightPressPending;

        // Soporte opcional de prueba automatizada
        private Vector3? _debugMoveTarget;

        public bool IsInToxicZone { get; private set; }
        public float CurrentSpeed { get; private set; }
        public bool IsDashing => _dashActiveTimer > 0f;

        private float CooldownScale => EconomyManager.Instance != null ? EconomyManager.Instance.AbilityCooldownMultiplier : 1.0f;
        public float PulseCooldownRemaining => _pulseCooldownRemaining;
        public float PulseCooldownDuration => pulseCooldownSeconds * CooldownScale;
        public float PulseReadyNormalized => 1f - Mathf.Clamp01(_pulseCooldownRemaining / Mathf.Max(0.1f, PulseCooldownDuration));

        public float DashCooldownRemaining => _dashCooldownRemaining;
        public float DashCooldownDuration => dashCooldownSeconds * CooldownScale;
        public float DashReadyNormalized => 1f - Mathf.Clamp01(_dashCooldownRemaining / Mathf.Max(0.1f, DashCooldownDuration));

        private void Awake()
        {
            Instance = this;
            _cam = Camera.main;
            _auraMpb = new MaterialPropertyBlock();
            _bodyMpb = new MaterialPropertyBlock();
            _cuticleMpb = new MaterialPropertyBlock();
            _organelleMpb = new MaterialPropertyBlock();
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        public void BindAvatarReferences(
            Transform vRoot,
            Transform s1Root,
            Transform[] s1Flagella,
            Transform s2Root,
            Transform[] s2Sats,
            Transform[] organelles,
            MeshRenderer cuticleMr,
            MeshRenderer bodyMr,
            TrailRenderer trail,
            Transform auraTf,
            MeshRenderer auraMr,
            Transform[] sensorMotes,
            ParticleSystem overchargePs = null,
            ParticleSystem dashPs = null)
        {
            visualRoot = vRoot;
            scale1AvatarRoot = s1Root;
            scale1Flagella = s1Flagella;
            scale2AvatarRoot = s2Root;
            scale2Satellites = s2Sats;
            organelleNodes = organelles;
            cuticleShellRenderer = cuticleMr;
            bodyPrimaryRenderer = bodyMr;
            liquidTrail = trail;
            absorptionAuraTransform = auraTf;
            absorptionAuraRenderer = auraMr;
            auraSensorMotes = sensorMotes;
            flowOverchargeParticles = overchargePs;
            dashBurstParticles = dashPs;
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
            _dashActiveTimer = 0f;
            _debugMoveTarget = null;

            if (liquidTrail != null)
                liquidTrail.Clear();

            if (scale1AvatarRoot != null) scale1AvatarRoot.gameObject.SetActive(_activeScale == 1);
            if (scale2AvatarRoot != null) scale2AvatarRoot.gameObject.SetActive(_activeScale >= 2);
            ApplyProgressiveMorphology();
            UpdateAbsorptionAuraVisual();
        }

        public void SetDebugMoveTarget(Vector3? target) => _debugMoveTarget = target;

        public void NotifyNodeAbsorbed(int tier)
        {
            _squashTimer = 0.24f;
            _absorbFlashTimer = tier >= 3 ? 0.42f : 0.24f;
        }

        private void Update()
        {
            if (_cam == null) _cam = Camera.main;

            if (PrimordiaGameController.Instance != null && PrimordiaGameController.Instance.Mode != PrimordiaMode.Playing)
            {
                AnimateActiveAvatar(Time.unscaledDeltaTime);
                UpdateAbsorptionAuraVisual();
                return;
            }

            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            if (_pulseCooldownRemaining > 0f)
                _pulseCooldownRemaining = Mathf.Max(0f, _pulseCooldownRemaining - dt);
            if (_dashCooldownRemaining > 0f)
                _dashCooldownRemaining = Mathf.Max(0f, _dashCooldownRemaining - dt);
            if (_dashActiveTimer > 0f)
                _dashActiveTimer = Mathf.Max(0f, _dashActiveTimer - dt);
            if (_squashTimer > 0f)
                _squashTimer = Mathf.Max(0f, _squashTimer - dt);
            if (_absorbFlashTimer > 0f)
                _absorbFlashTimer = Mathf.Max(0f, _absorbFlashTimer - dt);

            UpdateMovement(dt);
            HandleDashInput();
            HandleAbsorptionPulseInput();
            ApplyProgressiveMorphology();
            AnimateActiveAvatar(dt);
            UpdateAbsorptionAuraVisual();
        }

        private Vector3 SampleDesiredDirection()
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

            if (desiredDir.sqrMagnitude > 0.01f)
                _lastDesiredDir = desiredDir.normalized;

            return desiredDir;
        }

        private void UpdateMovement(float dt)
        {
            Vector3 desiredDir = SampleDesiredDirection();

            EconomyManager eco = EconomyManager.Instance;
            float baseSpeed = eco != null ? eco.MoveSpeed : 6.0f;

            float zone2R = _activeConfig != null ? _activeConfig.zone2Radius : 18.5f;
            float distFromCenter = new Vector2(transform.position.x, transform.position.z).magnitude;
            IsInToxicZone = distFromCenter > zone2R;

            if (_dashActiveTimer > 0f)
            {
                // El Impulso Hidrodinamico atraviesa zona toxica sin penalizacion
                _velocity = _dashDirection * (baseSpeed * dashSpeedMultiplier);
                CurrentSpeed = _velocity.magnitude;
            }
            else
            {
                float toxicMult = IsInToxicZone && eco != null ? eco.ToxicSpeedMultiplier : 1.0f;
                float effectiveMaxSpeed = baseSpeed * toxicMult;
                Vector3 targetVel = desiredDir * effectiveMaxSpeed;
                _velocity = Vector3.Lerp(_velocity, targetVel, 1f - Mathf.Exp(-10.5f * dt));
                CurrentSpeed = _velocity.magnitude;
            }

            Vector3 nextPos = transform.position + _velocity * dt;

            float playerRadius = _activeScale >= 2 ? 0.95f : 0.65f;
            for (int i = 0; i < _obstacles.Count; i++)
            {
                Vector3 obs = _obstacles[i];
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
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, 1f - Mathf.Exp(-12f * dt));
            }
        }

        private void HandleDashInput()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null && (kb.leftShiftKey.wasPressedThisFrame || kb.rightShiftKey.wasPressedThisFrame))
            {
                TriggerDash();
            }
        }

        public bool TriggerDash()
        {
            if (_dashCooldownRemaining > 0.01f)
                return false;

            _dashCooldownRemaining = DashCooldownDuration;
            _dashActiveTimer = dashDurationSeconds;

            Vector3 dir = SampleDesiredDirection();
            if (dir.sqrMagnitude < 0.01f)
                dir = new Vector3(transform.forward.x, 0f, transform.forward.z);
            if (dir.sqrMagnitude < 0.01f)
                dir = _lastDesiredDir;
            _dashDirection = dir.normalized;

            if (dashBurstParticles != null)
            {
                dashBurstParticles.transform.position = transform.position;
                dashBurstParticles.Emit(16);
            }

            ShockwavePulseEffect.Instance?.SpawnCollectPop(transform.position, PrimordiaPalette.S1BioEmerald);
            PrimordiaAudio.Instance?.PlayDashWhoosh();
            return true;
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

            _pulseCooldownRemaining = PulseCooldownDuration;
            float baseAbsRadius = EconomyManager.Instance != null ? EconomyManager.Instance.AbsorptionRadius : 2.4f;
            float pulseRadius = baseAbsRadius * 2.15f;

            ShockwavePulseEffect.Instance?.SpawnPulse(transform.position, pulseRadius);
            ResourceNodeManager.Instance?.TriggerAbsorptionPulse(transform.position, pulseRadius);
            PrimordiaAudio.Instance?.PlayAbsorptionPulse();
            return true;
        }

        private void ApplyProgressiveMorphology()
        {
            EconomyManager eco = EconomyManager.Instance;
            int motility = eco != null ? eco.MotilityLevel : 0;
            int metabolism = eco != null ? eco.MetabolismLevel : 0;
            int resistance = eco != null ? eco.ResistanceLevel : 0;
            bool highFlow = eco != null && eco.IsHighFlow;

            // 1. Metabolismo: crecimiento visible notorio del cuerpo (1.0 -> 1.58x) + squash & stretch
            float bodyScale = 1.0f + (metabolism / 14f) * 0.58f;
            float squashZ = 1f;
            float squashXY = 1f;
            if (_dashActiveTimer > 0f)
            {
                squashZ = 1.28f;
                squashXY = 0.86f;
            }
            else if (_squashTimer > 0f)
            {
                float u = _squashTimer / 0.24f;
                float wave = Mathf.Sin(u * Mathf.PI);
                squashZ = 1f + wave * 0.24f;
                squashXY = 1f - wave * 0.11f;
            }
            if (visualRoot != null)
            {
                visualRoot.localScale = new Vector3(bodyScale * squashXY, bodyScale * squashXY, bodyScale * squashZ);
            }

            // 6 organulos orbitales internos luminosos (Nvl 1, 3, 6, 9, 12, 14)
            if (organelleNodes != null)
            {
                int[] thresholds = { 1, 3, 6, 9, 12, 14 };
                if (_organelleMpb != null)
                {
                    Color orgCol = highFlow ? PrimordiaPalette.Hex("#FFD166") : PrimordiaPalette.S1BioEmerald;
                    _organelleMpb.SetColor("_InstanceTint", orgCol);
                    _organelleMpb.SetFloat("_InstanceBoost", highFlow ? 0.95f : 0.72f);
                }
                for (int i = 0; i < organelleNodes.Length && i < thresholds.Length; i++)
                {
                    Transform org = organelleNodes[i];
                    if (org == null) continue;
                    bool on = metabolism >= thresholds[i];
                    if (org.gameObject.activeSelf != on)
                        org.gameObject.SetActive(on);
                    if (on && _organelleMpb != null && org.TryGetComponent<MeshRenderer>(out var omr))
                        omr.SetPropertyBlock(_organelleMpb);
                }
            }

            // 2. Resistencia: cuticula externa protectora Fresnel rica (Nvl 1+)
            if (cuticleShellRenderer != null)
            {
                bool hasCuticle = resistance >= 1;
                if (cuticleShellRenderer.gameObject.activeSelf != hasCuticle)
                    cuticleShellRenderer.gameObject.SetActive(hasCuticle);

                if (hasCuticle)
                {
                    float rRatio = resistance / 14f;
                    cuticleShellRenderer.transform.localScale = Vector3.one * Mathf.Lerp(1.72f, 1.98f, rRatio);
                    if (_cuticleMpb != null)
                    {
                        Color tint = Color.Lerp(PrimordiaPalette.S1BioCyan, PrimordiaPalette.Hex("#7DD3FC"), rRatio);
                        if (highFlow) tint = Color.Lerp(tint, PrimordiaPalette.Hex("#FFD166"), 0.35f);
                        _cuticleMpb.SetColor("_InstanceTint", tint);
                        _cuticleMpb.SetFloat("_InstanceBoost", 0.40f + rRatio * 0.70f);
                        cuticleShellRenderer.SetPropertyBlock(_cuticleMpb);
                    }
                }
            }

            // Destello y sobrealimentacion visual en Flujo Metabolico x2.0+
            if (bodyPrimaryRenderer != null && _bodyMpb != null)
            {
                float flowGain = highFlow ? 0.55f : 0f;
                float flashGain = (_absorbFlashTimer / 0.42f) * 0.60f;
                Color bodyTint = highFlow ? PrimordiaPalette.S1BioEmerald : PrimordiaPalette.S1BioCyan;
                _bodyMpb.SetColor("_InstanceTint", bodyTint);
                _bodyMpb.SetFloat("_InstanceBoost", flowGain + flashGain);
                bodyPrimaryRenderer.SetPropertyBlock(_bodyMpb);
            }

            // 3. Motilidad: 4 pares de flagelos mas largos y gruesos o 8 aletas coloniales
            if (_activeScale == 1 && scale1Flagella != null)
            {
                int unlockedPairs = 1 + (motility >= 1 ? 1 : 0) + (motility >= 4 ? 1 : 0) + (motility >= 8 ? 1 : 0);
                float lenMult = Mathf.Lerp(1.0f, 1.48f, motility / 14f);
                float widMult = Mathf.Lerp(1.0f, 1.32f, motility / 14f);
                for (int i = 0; i < scale1Flagella.Length; i++)
                {
                    if (scale1Flagella[i] == null) continue;
                    int pairIdx = i / 2;
                    bool active = pairIdx < unlockedPairs;
                    if (scale1Flagella[i].gameObject.activeSelf != active)
                        scale1Flagella[i].gameObject.SetActive(active);
                    scale1Flagella[i].localScale = new Vector3(widMult, widMult, lenMult);
                }
            }
            else if (_activeScale >= 2 && scale2Satellites != null)
            {
                int activeFins = Mathf.Clamp(2 + motility / 2, 2, scale2Satellites.Length);
                for (int i = 0; i < scale2Satellites.Length; i++)
                {
                    if (scale2Satellites[i] != null)
                        scale2Satellites[i].gameObject.SetActive(i < activeFins);
                }
            }

            // 4. Estela liquida y particulas de sobrealimentacion en Flujo x2.0+ / Dash
            if (liquidTrail != null)
            {
                float mRatio = motility / 14f;
                float widthBonus = IsDashing ? 2.1f : (highFlow ? 1.55f : 1.0f);
                liquidTrail.time = Mathf.Lerp(0.50f, 1.35f, mRatio) * (highFlow ? 1.25f : 1f);
                liquidTrail.widthMultiplier = (_activeScale >= 2 ? 0.62f : 0.45f) * widthBonus;
                Color trailStart = IsDashing
                    ? new Color(PrimordiaPalette.Hex("#FFD166").r, PrimordiaPalette.Hex("#FFD166").g, PrimordiaPalette.Hex("#FFD166").b, 0.72f)
                    : (highFlow
                        ? new Color(PrimordiaPalette.S1BioEmerald.r, PrimordiaPalette.S1BioEmerald.g, PrimordiaPalette.S1BioEmerald.b, 0.68f)
                        : new Color(PrimordiaPalette.S1BioCyan.r, PrimordiaPalette.S1BioCyan.g, PrimordiaPalette.S1BioCyan.b, 0.38f));
                liquidTrail.startColor = trailStart;
            }

            if (flowOverchargeParticles != null)
            {
                var em = flowOverchargeParticles.emission;
                em.rateOverTime = (highFlow || IsDashing) ? 22f : 0f;
            }
        }

        private void AnimateActiveAvatar(float dt)
        {
            float speedFactor = Mathf.Clamp01(CurrentSpeed / 10.0f);
            float rate = Mathf.Lerp(6.0f, 18.0f, speedFactor);
            float amp = Mathf.Lerp(12f, 36f, speedFactor);

            // Organulos orbitales luminosos dentro/alrededor del nucleo
            if (organelleNodes != null)
            {
                int activeOrgs = 0;
                for (int i = 0; i < organelleNodes.Length; i++)
                    if (organelleNodes[i] != null && organelleNodes[i].gameObject.activeSelf) activeOrgs++;

                if (activeOrgs > 0)
                {
                    int idx = 0;
                    for (int i = 0; i < organelleNodes.Length; i++)
                    {
                        Transform org = organelleNodes[i];
                        if (org == null || !org.gameObject.activeSelf) continue;
                        float ang = Time.time * (1.8f + i * 0.2f) + (idx / (float)activeOrgs) * Mathf.PI * 2f;
                        float r = 0.24f + (idx % 2) * 0.14f;
                        float y = 0.14f + 0.08f * Mathf.Sin(Time.time * 3.1f + idx);
                        org.localPosition = new Vector3(Mathf.Cos(ang) * r, y, Mathf.Sin(ang) * r);
                        idx++;
                    }
                }
            }

            if (_activeScale == 1 && scale1Flagella != null)
            {
                for (int i = 0; i < scale1Flagella.Length; i++)
                {
                    if (scale1Flagella[i] == null || !scale1Flagella[i].gameObject.activeSelf) continue;
                    int pair = i / 2;
                    float side = (i % 2 == 0) ? -1f : 1f;
                    float baseSpread = side * (8f + pair * 9f);
                    float phase = (i % 2 == 0 ? 0f : 1.4f) + pair * 0.65f;
                    float yaw = baseSpread + Mathf.Sin(Time.time * rate + phase) * amp;
                    scale1Flagella[i].localRotation = Quaternion.Euler(0f, yaw, 0f);
                }
            }
            else if (_activeScale >= 2 && scale2Satellites != null)
            {
                EconomyManager eco = EconomyManager.Instance;
                float mRatio = eco != null ? eco.MotilityLevel / 14f : 0f;

                int activeCount = 0;
                for (int i = 0; i < scale2Satellites.Length; i++)
                    if (scale2Satellites[i] != null && scale2Satellites[i].gameObject.activeSelf) activeCount++;
                activeCount = Mathf.Max(1, activeCount);

                int idx = 0;
                for (int i = 0; i < scale2Satellites.Length; i++)
                {
                    Transform s = scale2Satellites[i];
                    if (s == null || !s.gameObject.activeSelf) continue;
                    float ang = Time.time * (1.5f + speedFactor * 1.6f) + (idx / (float)activeCount) * Mathf.PI * 2f;
                    float r = Mathf.Lerp(1.05f, 1.55f, mRatio) + 0.14f * Mathf.Sin(Time.time * 2.5f + idx);
                    s.localPosition = new Vector3(Mathf.Cos(ang) * r, Mathf.Sin(Time.time * 3f + idx) * 0.16f, Mathf.Sin(ang) * r);
                    s.LookAt(s.position + new Vector3(-Mathf.Sin(ang), 0f, Mathf.Cos(ang)));
                    idx++;
                }
            }
        }

        private void UpdateAbsorptionAuraVisual()
        {
            if (absorptionAuraTransform == null) return;

            EconomyManager eco = EconomyManager.Instance;
            float radius = eco != null ? eco.AbsorptionRadius : 2.4f;
            float auraY = _activeScale >= 2 ? 0.24f : 0.12f;

            // El disco procedural tiene radio 1.0 (diametro 2.0), asi que localScale = radius
            absorptionAuraTransform.localScale = new Vector3(radius * 1.06f, 1f, radius * 1.06f);
            absorptionAuraTransform.position = new Vector3(transform.position.x, auraY, transform.position.z);

            float resist = eco != null ? eco.ResistanceFactor : 0f;
            float toxicPulse = IsInToxicZone && resist < 0.99f ? (1f - resist * 0.7f) : 0f;
            float flowBoost = eco != null && eco.IsHighFlow ? 1f : 0f;
            float ascensionGlow = eco != null && eco.HasMilestonePrimordialResonance ? 1f : 0f;

            if (absorptionAuraRenderer != null && _auraMpb != null)
            {
                _auraMpb.SetFloat("_ToxicPulse", toxicPulse);
                _auraMpb.SetFloat("_FlowBoost", flowBoost);
                _auraMpb.SetFloat("_AscensionGlow", ascensionGlow);
                absorptionAuraRenderer.SetPropertyBlock(_auraMpb);
            }

            if (auraSensorMotes != null)
            {
                float t = Time.time * (flowBoost > 0.5f ? 1.45f : 0.75f);
                for (int i = 0; i < auraSensorMotes.Length; i++)
                {
                    Transform m = auraSensorMotes[i];
                    if (m == null) continue;
                    float ang = t + (i / (float)auraSensorMotes.Length) * Mathf.PI * 2f;
                    float r = radius * (0.94f + 0.04f * Mathf.Sin(Time.time * 3f + i));
                    m.position = new Vector3(transform.position.x + Mathf.Cos(ang) * r, auraY + 0.04f, transform.position.z + Mathf.Sin(ang) * r);
                }
            }
        }
    }
}
