using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using Primordia.Audio;
using Primordia.Core;
using Primordia.Economy;
using Primordia.Gameplay;
using Primordia.Scales;
using Primordia.Visuals;

namespace Primordia.Player
{
    /// <summary>
    /// Controlador de organismo jugador 100% PC con 8 Formas Taxonomicas Radicales (4 por Era):
    /// - Era I (Procariota): Coacervado (0%) -> Arquea Flagelada (20%) -> Eucariota Endosimbiotico (45%) -> Diatomea Cristalina (75%)
    /// - Era II (Metazoa): Colonia Volvox (0%) -> Medusa Cnidaria (20%) -> Nudibranquio Abisal (45%) -> Anomalocaris Primordial (75%)
    /// - Era I: solo Impulso Flagelar [Shift] con estela de succion; Era II: desbloquea Vortice de Absorcion [Espacio]
    /// - Invulnerabilidad parpadeante tras golpe de depredador y halo base de contraste por especie
    /// </summary>
    public class PlayerOrganismController : MonoBehaviour
    {
        public static PlayerOrganismController Instance { get; private set; }

        [Header("Formas Taxonomicas (4 por Era, incluyendo Era III PBR Solida)")]
        [SerializeField] private Transform visualRoot;
        [SerializeField] private Transform[] era1Forms = new Transform[4]; // 0=Coacervado, 1=Arquea, 2=Eucariota, 3=Diatomea
        [SerializeField] private Transform[] era2Forms = new Transform[4]; // 0=Volvox, 1=Medusa, 2=Nudibranquio, 3=Anomalocaris
        [SerializeField] private Transform[] era3Forms = new Transform[4]; // 0=Anfipodo, 1=Isopodo, 2=Salamandra, 3=Soberano

        [Header("Sub-partes Animadas por Especie")]
        [SerializeField] private Transform coacervateCore;
        [SerializeField] private Transform[] archaeaFlagella = new Transform[6];
        [SerializeField] private Transform eukaryoteNucleus;
        [SerializeField] private Transform[] eukaryoteMitochondria = new Transform[5];
        [SerializeField] private Transform diatomCrystalMesh;
        [SerializeField] private Transform[] volvoxSubSpheres = new Transform[8];
        [SerializeField] private Transform medusaBell;
        [SerializeField] private Transform[] medusaTentacles = new Transform[8];
        [SerializeField] private Transform[] nudibranchCerata = new Transform[10];
        [SerializeField] private Transform[] anomalocarisFins = new Transform[10];
        [SerializeField] private Transform[] anomalocarisAppendages = new Transform[2];

        [Header("Sub-partes Articuladas Era III")]
        [SerializeField] private Transform[] amphipodLegs = new Transform[6];
        [SerializeField] private Transform[] isopodLegs = new Transform[8];
        [SerializeField] private Transform[] salamanderLegs = new Transform[4];
        [SerializeField] private Transform salamanderTail;
        [SerializeField] private Transform[] sovereignLegs = new Transform[4];
        [SerializeField] private Transform sovereignTail;
        [SerializeField] private Transform sovereignCrest;

        [Header("Capas Reactivas y Estelas")]
        [SerializeField] private MeshRenderer cuticleShellRenderer;
        [SerializeField] private TrailRenderer liquidTrail;
        [SerializeField] private TrailRenderer outerLiquidTrail;
        [SerializeField] private ParticleSystem flowOverchargeParticles;
        [SerializeField] private ParticleSystem dashBurstParticles;
        [Header("Proa del Impulso (Dash Prow) e Indicadores Diegeticos")]
        [SerializeField] private bool showWorldDiegeticAbilityArcs = false;
        [SerializeField] private Transform dashProwCrest;
        [SerializeField] private MeshRenderer dashProwRenderer;
        [SerializeField] private Transform dashDiegeticArcTf;
        [SerializeField] private MeshRenderer dashDiegeticArcMr;
        [SerializeField] private Transform vortexDiegeticArcTf;
        [SerializeField] private MeshRenderer vortexDiegeticArcMr;
        [SerializeField] private Transform[] vortexArcNodes = new Transform[3];
        [SerializeField] private Transform leapDiegeticArcTf;
        [SerializeField] private MeshRenderer leapDiegeticArcMr;
        [SerializeField] private Transform leapGroundShadowTf;
        [SerializeField] private MeshRenderer leapGroundShadowMr;

        [Header("Aura Organica de Absorcion")]
        [SerializeField] private Transform absorptionAuraTransform;
        [SerializeField] private MeshRenderer absorptionAuraRenderer;
        [SerializeField] private Transform[] auraSensorMotes = new Transform[8];

        [Header("Habilidades Activas")]
        [SerializeField] private float pulseCooldownSeconds = 6.0f;
        [SerializeField] private float dashCooldownSeconds = 4.5f;
        [SerializeField] private float dashDurationSeconds = 0.36f;
        [SerializeField] private float dashSpeedMultiplier = 2.65f;
        [SerializeField] private float slipstreamSeconds = 0.60f;

        [Header("Halo Base de Contraste")]
        [SerializeField] private MeshRenderer playerBaseHaloRenderer;

        private Camera _cam;
        private ScaleConfig _activeConfig;
        private int _activeScale = 1;
        private int _lastActiveStage = -1;
        private readonly List<Vector3> _obstacles = new List<Vector3>();
        private readonly List<Primordia.Scales.ScaleRig.OrientedBoxObstacle> _obbObstacles = new List<Primordia.Scales.ScaleRig.OrientedBoxObstacle>();

        private Vector3 _velocity;
        private Vector3 _lastDesiredDir = Vector3.forward;
        private Vector3 _dashDirection = Vector3.forward;
        private float _pulseCooldownRemaining;
        private float _dashCooldownRemaining;
        private float _dashChargeTimer;
        private float _dashActiveTimer;
        private float _dashReboundTimer;
        private float _squashTimer;
        private float _absorbFlashTimer;
        private float _metamorphosisTimer;
        private float _slipstreamTimer;
        private float _invulnTimer;
        private Vector3 _knockbackVelocity;
        private MaterialPropertyBlock _haloMpb;
        private MaterialPropertyBlock _prowMpb;
        private MaterialPropertyBlock _dashArcMpb;
        private MaterialPropertyBlock _vortexArcMpb;
        private MaterialPropertyBlock _leapArcMpb;
        private MaterialPropertyBlock _leapShadowMpb;
        private float _dashBowSparkTimer;
        private float _dashGlintTimer;
        private float _vortexGlintTimer;
        private float _leapGlintTimer;
        private float _dashHintTimer;
        private float _vortexHintTimer;
        private float _leapHintTimer;
        private float _prevDashReady = 1f;
        private float _prevVortexReady = 1f;
        private float _prevLeapReady = 1f;

        // Salto Anfibio / Impacto Sismico [E] (Exclusivo Era III+)
        private const float LeapDurationSeconds = 0.68f;
        private const float LeapPeakHeight = 4.60f;
        private float _leapCooldownRemaining;
        private float _leapActiveTimer;
        private Vector3 _leapStartXZ;
        private Vector3 _leapEndXZ;
        private bool _isPerchedOnCap;
        private float _perchedCapY;
        private float _prevWalkSin;
        private float _skidCooldown;

        private float GroundYAt(Vector3 pos)
        {
            float planeY = _activeConfig != null ? _activeConfig.playPlaneHeight : 0.35f;
            return planeY + TerrainRelief.GroundOffset(_activeScale, pos.x, pos.z);
        }
        private float _walkPhase;
        private float _stepDustTimer;
        private float _mossFootprintTimer;
        private readonly List<(Transform tf, MeshRenderer mr, float life)> _mossFootprints = new List<(Transform, MeshRenderer, float)>(10);
        private Transform _mossFootprintRoot;
        private MaterialPropertyBlock _footprintMpb;
        private float _lethalExposureTimer;
        private float _lethalWarnAudioTimer;
        private float _lethalDamageParticleTimer;
        private float _dashKnockbackGraceTimer;
        private float _prevFacingYaw;
        private float _smoothedAngularVel;
        private float _currentBankRoll;
        private float _currentPitch;
        private float _smoothedBodyScale = 1f;
        private float _smoothedSquashXY = 1f;
        private float _smoothedSquashZ = 1f;
        private float _smoothedForwardSurge;

        private MaterialPropertyBlock _auraMpb;
        private MaterialPropertyBlock _cuticleMpb;
        private MaterialPropertyBlock _accentMpb;

        private float _rightPressStartTime;
        private Vector2 _rightPressStartPos;
        private bool _rightPressPending;
        private Vector3? _debugMoveTarget;
        private float _silentProtectionTimer;
        private float _tutorialBoundsRadius;
        private int _showcaseStageOverride = -1;

        public event System.Action DashTriggered;

        public void SetEvolutionShowcaseStageOverride(int stageOverride)
        {
            _showcaseStageOverride = stageOverride;
            ApplyProgressiveMorphology(0.05f);
        }

        public void TriggerEvolutionClimaxVisuals(int scaleIndex, int stageIndex)
        {
            _metamorphosisTimer = 0.65f;
            Color flashTint = scaleIndex >= 2 ? PrimordiaPalette.S2AlgaeBio : PrimordiaPalette.S1BioCyan;
            if (stageIndex >= 3) flashTint = PrimordiaPalette.Hex("#FFD166");
            ShockwavePulseEffect.Instance?.SpawnMetamorphosisFlash(transform.position, flashTint);
        }

        public bool IsInToxicZone { get; private set; }
        public bool IsInLethalZone { get; private set; }
        public float LethalZoneProgress01 { get; private set; }
        public bool IsRespawning { get; private set; }
        public float CurrentSpeed { get; private set; }
        public bool IsDashing => _dashActiveTimer > 0f;
        public bool IsDashKnockbackActive => (IsDashing || _dashKnockbackGraceTimer > 0f) && DashLevel >= 7;
        public float DashKnockbackStrength => IsDashKnockbackActive ? Mathf.Lerp(14f, 22f, (DashLevel - 7) / 3f) : 0f;
        public int DashAbilityLevel => DashLevel;
        public bool IsSlipstreaming => _slipstreamTimer > 0f || _dashActiveTimer > 0f;
        public bool IsInvulnerable => _invulnTimer > 0f || _silentProtectionTimer > 0f;
        public int ActiveScale => _activeScale;

        public void GrantSilentProtection(float seconds) => _silentProtectionTimer = Mathf.Max(_silentProtectionTimer, seconds);
        public void SetTutorialBoundsRadius(float radius) => _tutorialBoundsRadius = Mathf.Max(0f, radius);

        public float DashHintAlpha => Mathf.Clamp01(_dashHintTimer * 0.45f) * 0.68f;
        public float VortexHintAlpha => IsVortexUnlocked ? Mathf.Clamp01(_vortexHintTimer * 0.45f) * 0.68f : 0f;
        public float LeapHintAlpha => IsLeapUnlocked ? Mathf.Clamp01(_leapHintTimer * 0.45f) * 0.68f : 0f;
        public Vector3 DashHintWorldPos => GetDiegeticAnchorWorldPos(222f);
        public Vector3 VortexHintWorldPos => GetDiegeticAnchorWorldPos(318f, 1.15f);
        public Vector3 LeapHintWorldPos => GetDiegeticAnchorWorldPos(90f, 1.08f);

        /// <summary>Era I solo dispone del Impulso Flagelar [Shift]; el Vortice [Espacio] se desbloquea en Era II; el Salto Anfibio [E] en Era III.</summary>
        public bool IsVortexUnlocked => _activeScale >= 2;
        public bool IsLeapUnlocked => _activeScale >= 3;
        public bool ShowWorldDiegeticAbilityArcs => showWorldDiegeticAbilityArcs;
        public bool IsLeaping => _leapActiveTimer > 0f;
        public int VortexAbilityLevel => VortexLevel;
        public int LeapAbilityLevel => LeapLevel;
        public float LeapCooldownRemaining => _leapCooldownRemaining;
        public float LeapCooldownDuration => (EconomyManager.Instance != null ? EconomyManager.Instance.LeapBaseCooldown : 9.5f) * CooldownScale;
        public float LeapReadyNormalized => 1f - Mathf.Clamp01(_leapCooldownRemaining / Mathf.Max(0.1f, LeapCooldownDuration));
        public float CurrentLeapHeightOffset { get; private set; }
        public int ActiveMossFootprintCount
        {
            get
            {
                int c = 0;
                for (int i = 0; i < _mossFootprints.Count; i++)
                    if (_mossFootprints[i].life > 0f && _mossFootprints[i].tf.gameObject.activeSelf) c++;
                return c;
            }
        }

        public event System.Action VortexLockedAttempted;
        public event System.Action PlayerLethalDeathStarted;
        public event System.Action PlayerRespawnedAtCenter;

        private bool HasOsmosisBuff => EconomyManager.Instance != null && EconomyManager.Instance.HasMilestoneOsmosis;
        private int DashLevel => EconomyManager.Instance != null ? EconomyManager.Instance.DashAbilityLevel : 1;
        private int VortexLevel => EconomyManager.Instance != null ? EconomyManager.Instance.VortexAbilityLevel : 1;
        private int LeapLevel => EconomyManager.Instance != null ? EconomyManager.Instance.LeapAbilityLevel : 1;
        private float EffectiveDashDuration => EconomyManager.Instance != null ? EconomyManager.Instance.DashDuration : dashDurationSeconds * (HasOsmosisBuff ? 1.25f : 1.0f);
        private float EffectiveDashSpeedMultiplier => EconomyManager.Instance != null ? EconomyManager.Instance.DashSpeedMultiplier : dashSpeedMultiplier * (HasOsmosisBuff ? 1.15f : 1.0f);
        private float EffectiveSlipstreamDuration => EconomyManager.Instance != null ? EconomyManager.Instance.DashSlipstreamDuration : slipstreamSeconds;

        private float CooldownScale => EconomyManager.Instance != null ? EconomyManager.Instance.AbilityCooldownMultiplier : 1.0f;
        public float PulseCooldownRemaining => _pulseCooldownRemaining;
        public float PulseCooldownDuration => (EconomyManager.Instance != null ? EconomyManager.Instance.VortexBaseCooldown : pulseCooldownSeconds) * CooldownScale;
        public float PulseReadyNormalized => 1f - Mathf.Clamp01(_pulseCooldownRemaining / Mathf.Max(0.1f, PulseCooldownDuration));

        public float DashCooldownRemaining => _dashCooldownRemaining;
        public float DashCooldownDuration => (EconomyManager.Instance != null ? EconomyManager.Instance.DashBaseCooldown : dashCooldownSeconds) * CooldownScale;
        public float DashReadyNormalized => 1f - Mathf.Clamp01(_dashCooldownRemaining / Mathf.Max(0.1f, DashCooldownDuration));

        private void Awake()
        {
            Instance = this;
            _cam = Camera.main;
            _auraMpb = new MaterialPropertyBlock();
            _cuticleMpb = new MaterialPropertyBlock();
            _accentMpb = new MaterialPropertyBlock();
            _haloMpb = new MaterialPropertyBlock();
            _prowMpb = new MaterialPropertyBlock();
            _dashArcMpb = new MaterialPropertyBlock();
            _vortexArcMpb = new MaterialPropertyBlock();
            _leapArcMpb = new MaterialPropertyBlock();
            _leapShadowMpb = new MaterialPropertyBlock();
            _footprintMpb = new MaterialPropertyBlock();
        }

        public void BindBaseHalo(MeshRenderer haloRenderer)
        {
            playerBaseHaloRenderer = haloRenderer;
        }

        public void BindOuterTrail(TrailRenderer tr)
        {
            outerLiquidTrail = tr;
        }

        public void BindDashProw(Transform crestTf, MeshRenderer crestMr)
        {
            dashProwCrest = crestTf;
            dashProwRenderer = crestMr;
        }

        public void BindDiegeticArcs(
            Transform dashArcTf,
            MeshRenderer dashArcMr,
            Transform vortexArcTf,
            MeshRenderer vortexArcMr,
            Transform[] vortexNodes,
            Transform leapArcTf = null,
            MeshRenderer leapArcMr = null,
            Transform leapShadowTf = null,
            MeshRenderer leapShadowMr = null)
        {
            dashDiegeticArcTf = dashArcTf;
            dashDiegeticArcMr = dashArcMr;
            vortexDiegeticArcTf = vortexArcTf;
            vortexDiegeticArcMr = vortexArcMr;
            vortexArcNodes = vortexNodes;
            if (leapArcTf != null) leapDiegeticArcTf = leapArcTf;
            if (leapArcMr != null) leapDiegeticArcMr = leapArcMr;
            if (leapShadowTf != null) leapGroundShadowTf = leapShadowTf;
            if (leapShadowMr != null) leapGroundShadowMr = leapShadowMr;
        }

        public void BindEra3Forms(
            Transform[] e3Forms,
            Transform[] amphLegs,
            Transform[] isoLegs,
            Transform[] salLegs,
            Transform salTail,
            Transform[] sovLegs,
            Transform sovTail,
            Transform sovCrest)
        {
            era3Forms = e3Forms;
            amphipodLegs = amphLegs;
            isopodLegs = isoLegs;
            salamanderLegs = salLegs;
            salamanderTail = salTail;
            sovereignLegs = sovLegs;
            sovereignTail = sovTail;
            sovereignCrest = sovCrest;
        }

        /// <summary>
        /// Golpe de depredador: 2.5s de invulnerabilidad parpadeante + empuje de retroceso.
        /// </summary>
        public void TriggerHitInvulnerability(float seconds, Vector3 knockDir)
        {
            _invulnTimer = Mathf.Max(_invulnTimer, seconds);
            Vector3 k = new Vector3(knockDir.x, 0f, knockDir.z);
            if (k.sqrMagnitude < 0.0001f) k = -transform.forward;
            _knockbackVelocity = k.normalized * (_activeScale >= 2 ? 13.5f : 10.5f);
            _dashActiveTimer = 0f;
            _squashTimer = 0.24f;
        }

        private void OnEnable()
        {
            if (EconomyManager.Instance != null)
            {
                EconomyManager.Instance.TaxonomicFormUnlocked -= OnTaxonomicFormUnlocked;
                EconomyManager.Instance.TaxonomicFormUnlocked += OnTaxonomicFormUnlocked;
            }
        }

        private void OnDisable()
        {
            if (EconomyManager.Instance != null)
                EconomyManager.Instance.TaxonomicFormUnlocked -= OnTaxonomicFormUnlocked;
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        public void BindTaxonomicForms(
            Transform vRoot,
            Transform[] e1Forms,
            Transform[] e2Forms,
            Transform coacCore,
            Transform[] archFlagella,
            Transform eukNucleus,
            Transform[] eukMito,
            Transform diatomMesh,
            Transform[] volvoxSubs,
            Transform jellyBell,
            Transform[] jellyTentacles,
            Transform[] nudiCerata,
            Transform[] anomFins,
            Transform[] anomApps,
            MeshRenderer cuticleMr,
            TrailRenderer trail,
            Transform auraTf,
            MeshRenderer auraMr,
            Transform[] sensorMotes,
            ParticleSystem overchargePs,
            ParticleSystem dashPs)
        {
            visualRoot = vRoot;
            era1Forms = e1Forms;
            era2Forms = e2Forms;
            coacervateCore = coacCore;
            archaeaFlagella = archFlagella;
            eukaryoteNucleus = eukNucleus;
            eukaryoteMitochondria = eukMito;
            diatomCrystalMesh = diatomMesh;
            volvoxSubSpheres = volvoxSubs;
            medusaBell = jellyBell;
            medusaTentacles = jellyTentacles;
            nudibranchCerata = nudiCerata;
            anomalocarisFins = anomFins;
            anomalocarisAppendages = anomApps;
            cuticleShellRenderer = cuticleMr;
            liquidTrail = trail;
            absorptionAuraTransform = auraTf;
            absorptionAuraRenderer = auraMr;
            auraSensorMotes = sensorMotes;
            flowOverchargeParticles = overchargePs;
            dashBurstParticles = dashPs;
        }

        public void ConfigureForScale(
            int scaleIndex,
            ScaleConfig cfg,
            IReadOnlyList<Vector3> obstacles = null,
            IReadOnlyList<Primordia.Scales.ScaleRig.OrientedBoxObstacle> obbObstacles = null)
        {
            _activeScale = Mathf.Max(1, scaleIndex);
            _activeConfig = cfg;
            _lastActiveStage = -1;
            _obstacles.Clear();
            if (obstacles != null)
                _obstacles.AddRange(obstacles);
            _obbObstacles.Clear();
            if (obbObstacles != null)
                _obbObstacles.AddRange(obbObstacles);

            float y = cfg != null ? cfg.playPlaneHeight : 0.35f;
            transform.position = new Vector3(0f, y, 0f);
            _velocity = Vector3.zero;
            _dashChargeTimer = 0f;
            _dashActiveTimer = 0f;
            _dashReboundTimer = 0f;
            _dashKnockbackGraceTimer = 0f;
            _leapActiveTimer = 0f;
            _leapCooldownRemaining = 0f;
            _isPerchedOnCap = false;
            _perchedCapY = 0f;
            _prevWalkSin = 0f;
            _skidCooldown = 0f;
            CurrentLeapHeightOffset = 0f;
            if (leapGroundShadowTf != null) leapGroundShadowTf.gameObject.SetActive(false);
            for (int f = 0; f < _mossFootprints.Count; f++)
                if (_mossFootprints[f].tf != null) _mossFootprints[f].tf.gameObject.SetActive(false);
            _currentBankRoll = 0f;
            _currentPitch = 0f;
            _smoothedAngularVel = 0f;
            _prevFacingYaw = transform.eulerAngles.y;
            _smoothedBodyScale = _activeScale >= 3 ? 1.25f : (_activeScale == 2 ? 1.18f : 1.0f);
            _smoothedSquashXY = 1f;
            _smoothedSquashZ = 1f;
            _smoothedForwardSurge = 0f;
            _slipstreamTimer = 0f;
            _invulnTimer = 0f;
            _silentProtectionTimer = 0f;
            _knockbackVelocity = Vector3.zero;
            _debugMoveTarget = null;
            IsInLethalZone = false;
            LethalZoneProgress01 = 0f;
            IsRespawning = false;
            _lethalExposureTimer = 0f;
            _dashHintTimer = _activeScale == 1 ? 5.5f : 0f;
            _vortexHintTimer = _activeScale == 2 ? 6.0f : 0f;
            _leapHintTimer = _activeScale >= 3 ? 6.5f : 0f;
            _prevDashReady = DashReadyNormalized;
            _prevVortexReady = PulseReadyNormalized;
            _prevLeapReady = LeapReadyNormalized;
            if (visualRoot != null) visualRoot.gameObject.SetActive(true);

            if (liquidTrail != null)
                liquidTrail.Clear();
            if (outerLiquidTrail != null)
                outerLiquidTrail.Clear();

            if (EconomyManager.Instance != null)
            {
                EconomyManager.Instance.TaxonomicFormUnlocked -= OnTaxonomicFormUnlocked;
                EconomyManager.Instance.TaxonomicFormUnlocked += OnTaxonomicFormUnlocked;
            }

            ApplyProgressiveMorphology(0.05f);
            UpdateAbsorptionAuraVisual();
        }

        private void OnTaxonomicFormUnlocked(int scaleIndex, int stageIndex, string speciesName, string fact)
        {
            if (stageIndex >= 1 && Primordia.Core.EvolutionShowcaseController.Instance != null)
                return;

            TriggerEvolutionClimaxVisuals(scaleIndex, stageIndex);
            PrimordiaAudio.Instance?.PlayMetamorphosisFanfare();
        }

        public void SetDebugMoveTarget(Vector3? target) => _debugMoveTarget = target;

        public void NotifyNodeAbsorbed(int tier)
        {
            _squashTimer = 0.24f;
            _absorbFlashTimer = tier >= 3 ? 0.44f : 0.24f;
        }

        private void Update()
        {
            if (_cam == null) _cam = Camera.main;

            if (PrimordiaGameController.Instance != null && PrimordiaGameController.Instance.Mode != PrimordiaMode.Playing)
            {
                float uDt = Time.unscaledDeltaTime;
                if (_metamorphosisTimer > 0f)
                    _metamorphosisTimer = Mathf.Max(0f, _metamorphosisTimer - uDt);
                ApplyProgressiveMorphology(uDt);
                AnimateActiveSpecies(uDt);
                UpdateAbsorptionAuraVisual();
                UpdateDiegeticArcs(uDt);
                return;
            }

            if (IsRespawning)
                return;

            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            if (_pulseCooldownRemaining > 0f)
                _pulseCooldownRemaining = Mathf.Max(0f, _pulseCooldownRemaining - dt);
            if (_dashCooldownRemaining > 0f)
                _dashCooldownRemaining = Mathf.Max(0f, _dashCooldownRemaining - dt);
            if (_leapCooldownRemaining > 0f)
                _leapCooldownRemaining = Mathf.Max(0f, _leapCooldownRemaining - dt);
            if (_leapGlintTimer > 0f)
                _leapGlintTimer = Mathf.Max(0f, _leapGlintTimer - dt);
            if (_leapHintTimer > 0f)
                _leapHintTimer = Mathf.Max(0f, _leapHintTimer - dt);
            if (_dashChargeTimer > 0f)
                _dashChargeTimer = Mathf.Max(0f, _dashChargeTimer - dt);
            if (_dashActiveTimer > 0f)
            {
                _dashActiveTimer = Mathf.Max(0f, _dashActiveTimer - dt);
                EmitDashBowSparks(dt);
                if (_dashActiveTimer <= 0f)
                {
                    _dashReboundTimer = 0.18f;
                    _dashKnockbackGraceTimer = 0.10f;
                }
            }
            if (_dashKnockbackGraceTimer > 0f)
                _dashKnockbackGraceTimer = Mathf.Max(0f, _dashKnockbackGraceTimer - dt);
            if (_dashReboundTimer > 0f)
                _dashReboundTimer = Mathf.Max(0f, _dashReboundTimer - dt);
            if (_squashTimer > 0f)
                _squashTimer = Mathf.Max(0f, _squashTimer - dt);
            if (_absorbFlashTimer > 0f)
                _absorbFlashTimer = Mathf.Max(0f, _absorbFlashTimer - dt);
            if (_metamorphosisTimer > 0f)
                _metamorphosisTimer = Mathf.Max(0f, _metamorphosisTimer - dt);
            if (_slipstreamTimer > 0f)
                _slipstreamTimer = Mathf.Max(0f, _slipstreamTimer - dt);
            if (_invulnTimer > 0f)
                _invulnTimer = Mathf.Max(0f, _invulnTimer - dt);
            if (_silentProtectionTimer > 0f)
                _silentProtectionTimer = Mathf.Max(0f, _silentProtectionTimer - dt);
            if (_skidCooldown > 0f)
                _skidCooldown = Mathf.Max(0f, _skidCooldown - dt);
            if (_dashGlintTimer > 0f)
                _dashGlintTimer = Mathf.Max(0f, _dashGlintTimer - dt);
            if (_vortexGlintTimer > 0f)
                _vortexGlintTimer = Mathf.Max(0f, _vortexGlintTimer - dt);
            if (_dashHintTimer > 0f)
                _dashHintTimer = Mathf.Max(0f, _dashHintTimer - dt);
            if (_vortexHintTimer > 0f)
                _vortexHintTimer = Mathf.Max(0f, _vortexHintTimer - dt);

            UpdateMovement(dt);
            if (_tutorialBoundsRadius <= 0.01f)
                UpdateLethalOuterZone(dt);
            UpdateSovereignMossFootprints(dt);
            if (IsRespawning) return;
            HandleDashInput();
            HandleAbsorptionPulseInput();
            HandleLeapInput();
            ApplyProgressiveMorphology(dt);
            AnimateActiveSpecies(dt);
            UpdateAbsorptionAuraVisual();
            UpdateDiegeticArcs(dt);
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
            float planeY = _activeConfig != null ? _activeConfig.playPlaneHeight : 0.35f;
            float zone2R = _activeConfig != null ? _activeConfig.zone2Radius : 18.5f;
            float lethalRadius = _activeConfig != null ? _activeConfig.playableRadius : 26f;

            // Bono de Red Micorrizica (+22%) y penalizacion de telarana pegajosa (-45% si toca suelo en Era III)
            float extMult = 1.0f;
            if (_activeScale >= 3 && !IsLeaping)
            {
                if (Scale3MycorrhizalRig.Instance != null && Scale3MycorrhizalRig.Instance.IsPlayerOnLitVeinNow)
                    extMult *= (1.0f + Scale3MycorrhizalRig.VeinSpeedBonusRatio);
                if (PredatorManager.Instance != null && PredatorManager.Instance.IsPlayerInStickyWeb(transform.position))
                    extMult *= 0.55f;
            }
            if (eco != null)
                eco.SetExternalSpeedMultiplier(extMult);

            if (_leapActiveTimer > 0f)
            {
                _leapActiveTimer = Mathf.Max(0f, _leapActiveTimer - dt);
                float u = 1f - Mathf.Clamp01(_leapActiveTimer / LeapDurationSeconds);

                // Control aereo tactico ligero durante el salto [E]
                if (desiredDir.sqrMagnitude > 0.01f)
                {
                    _leapEndXZ += desiredDir * (4.4f * dt);
                    float maxR = lethalRadius + 16.0f;
                    Vector2 endXZ = new Vector2(_leapEndXZ.x, _leapEndXZ.z);
                    if (endXZ.magnitude > maxR)
                    {
                        endXZ = endXZ.normalized * maxR;
                        _leapEndXZ.x = endXZ.x;
                        _leapEndXZ.z = endXZ.y;
                    }
                }

                Vector3 pos = Vector3.Lerp(_leapStartXZ, _leapEndXZ, u);
                float endGroundY = GroundYAt(_leapEndXZ);
                float baseGroundY = Mathf.Lerp(_leapStartXZ.y, endGroundY, u);
                float h = 4.0f * LeapPeakHeight * u * (1f - u);
                CurrentLeapHeightOffset = h;
                pos.y = baseGroundY + h;

                float dCenter = new Vector2(pos.x, pos.z).magnitude;
                IsInToxicZone = dCenter > zone2R;
                IsInLethalZone = dCenter > lethalRadius;
                CurrentSpeed = Vector3.Distance(_leapStartXZ, _leapEndXZ) / LeapDurationSeconds;

                if (leapGroundShadowTf != null)
                {
                    if (!leapGroundShadowTf.gameObject.activeSelf) leapGroundShadowTf.gameObject.SetActive(true);
                    Vector3 markerXZ = Vector3.Lerp(pos, _leapEndXZ, 0.35f);
                    float markerGroundY = GroundYAt(markerXZ);
                    leapGroundShadowTf.position = new Vector3(markerXZ.x, markerGroundY + 0.06f, markerXZ.z);
                    float s = Mathf.Lerp(1.65f, 0.92f, Mathf.Clamp01(h / LeapPeakHeight));
                    leapGroundShadowTf.localScale = new Vector3(s, 1f, s);
                    if (leapGroundShadowMr != null && _leapShadowMpb != null)
                    {
                        Color shadowCol = Color.Lerp(new Color(0.02f, 0.04f, 0.03f, 0.58f), new Color(0.68f, 0.52f, 0.16f, 0.42f), u * 0.45f);
                        shadowCol.a = Mathf.Lerp(0.60f, 0.28f, Mathf.Clamp01(h / LeapPeakHeight));
                        _leapShadowMpb.SetColor("_BaseColor", shadowCol);
                        leapGroundShadowMr.SetPropertyBlock(_leapShadowMpb);
                    }
                }

                Vector3 leapFwd = _leapEndXZ - _leapStartXZ;
                leapFwd.y = 0f;
                if (leapFwd.sqrMagnitude > 0.001f)
                    transform.rotation = Quaternion.LookRotation(leapFwd.normalized, Vector3.up);

                transform.position = pos;
                _currentPitch = Mathf.Lerp(-26f, 20f, u);
                _currentBankRoll = 0f;
                if (visualRoot != null)
                    visualRoot.localRotation = Quaternion.Euler(_currentPitch, 0f, 0f);

                if (_leapActiveTimer <= 0f)
                {
                    CurrentLeapHeightOffset = 0f;
                    if (leapGroundShadowTf != null) leapGroundShadowTf.gameObject.SetActive(false);
                    TriggerSeismicLanding(pos);
                }
                return;
            }

            if (leapGroundShadowTf != null && leapGroundShadowTf.gameObject.activeSelf)
                leapGroundShadowTf.gameObject.SetActive(false);
            CurrentLeapHeightOffset = 0f;

            float baseSpeed = eco != null ? eco.MoveSpeed : 6.0f;
            float distFromCenter = new Vector2(transform.position.x, transform.position.z).magnitude;
            IsInToxicZone = distFromCenter > zone2R;
            IsInLethalZone = distFromCenter > lethalRadius;

            if (_dashActiveTimer > 0f && _dashChargeTimer <= 0f)
            {
                _velocity = _dashDirection * (baseSpeed * EffectiveDashSpeedMultiplier);
                CurrentSpeed = _velocity.magnitude;
            }
            else if (_activeScale >= 3)
            {
                // Fisica terrestre con traccion real: aceleracion rapida, frenado seco y derrape breve al invertir giro
                float toxicMult = IsInToxicZone && eco != null ? eco.ToxicSpeedMultiplier : 1.0f;
                float lethalDrag = IsInLethalZone ? 0.86f : 1.0f;
                float effectiveMaxSpeed = baseSpeed * toxicMult * lethalDrag;
                Vector3 targetVel = desiredDir * effectiveMaxSpeed;

                float curSpd = _velocity.magnitude;
                bool reversing = desiredDir.sqrMagnitude > 0.05f && curSpd > 4.2f && Vector3.Dot(_velocity / curSpd, desiredDir) < -0.25f;
                if (reversing && _skidCooldown <= 0f)
                {
                    _skidCooldown = 0.34f;
                    EmitTerrestrialDustPuff(transform.position, -_velocity.normalized, 6, 0.26f);
                    PrimordiaAudio.Instance?.PlayTerrestrialSkid();
                }

                float responseRate = desiredDir.sqrMagnitude < 0.01f
                    ? 24.0f
                    : (reversing ? 32.0f : 26.0f);
                _velocity = Vector3.Lerp(_velocity, targetVel, 1f - Mathf.Exp(-responseRate * dt));
                if (desiredDir.sqrMagnitude < 0.01f && _velocity.sqrMagnitude < 0.04f)
                    _velocity = Vector3.zero;
                CurrentSpeed = _velocity.magnitude;
            }
            else
            {
                float toxicMult = IsInToxicZone && eco != null ? eco.ToxicSpeedMultiplier : 1.0f;
                float lethalDrag = IsInLethalZone ? 0.86f : 1.0f;
                float effectiveMaxSpeed = baseSpeed * toxicMult * lethalDrag;
                Vector3 targetVel = desiredDir * effectiveMaxSpeed;
                _velocity = Vector3.Lerp(_velocity, targetVel, 1f - Mathf.Exp(-10.5f * dt));
                CurrentSpeed = _velocity.magnitude;
            }

            Vector3 nextPos = transform.position + (_velocity + _knockbackVelocity) * dt;
            _knockbackVelocity *= Mathf.Exp(-7.5f * dt);
            if (_knockbackVelocity.sqrMagnitude < 0.01f) _knockbackVelocity = Vector3.zero;

            float playerRadius = _activeScale == 1 ? 0.55f : (_activeScale == 2 ? 0.48f : 0.62f);
            if (_activeScale >= 3 && _isPerchedOnCap)
            {
                if (Scale3MycorrhizalRig.Instance != null
                    && Scale3MycorrhizalRig.Instance.TryGetMushroomCapAt(new Vector2(nextPos.x, nextPos.z), out float capY, out _))
                {
                    _perchedCapY = capY;
                }
                else
                {
                    _isPerchedOnCap = false;
                }
            }
            if (!_isPerchedOnCap)
                ResolveSolidObstacles(ref nextPos, playerRadius);

            // Sin muros invisibles: el jugador cruza libremente a la Zona Letal Exterior (solo tope lejano de seguridad)
            float hardHorizon = _tutorialBoundsRadius > 0.01f ? _tutorialBoundsRadius : (lethalRadius + 18.0f);
            Vector2 xz = new Vector2(nextPos.x, nextPos.z);
            if (xz.magnitude > hardHorizon)
            {
                xz = xz.normalized * hardHorizon;
                nextPos.x = xz.x;
                nextPos.z = xz.y;
            }

            float groundY = GroundYAt(nextPos);
            float walkBob = _activeScale >= 3 && !_isPerchedOnCap
                ? Mathf.Abs(Mathf.Sin(_walkPhase)) * 0.085f * Mathf.Clamp01(CurrentSpeed / 6.5f)
                : (_activeScale >= 3 ? 0.012f : Mathf.Sin(Time.time * 2.4f) * 0.05f);

            if (_activeScale >= 3 && _isPerchedOnCap)
                nextPos.y = Mathf.MoveTowards(transform.position.y, _perchedCapY + 0.18f, 12f * dt);
            else if (_activeScale >= 3 && transform.position.y > groundY + 0.25f)
                nextPos.y = Mathf.MoveTowards(transform.position.y, groundY + walkBob, 11.5f * dt);
            else
                nextPos.y = groundY + walkBob;

            if (IsInLethalZone && visualRoot != null)
            {
                float shudder = Mathf.Lerp(0.03f, 0.14f, LethalZoneProgress01);
                nextPos.x += Mathf.Sin(Time.time * 54f) * shudder * dt * 12f;
                nextPos.z += Mathf.Cos(Time.time * 47f) * shudder * dt * 12f;
            }
            transform.position = nextPos;

            if (_velocity.sqrMagnitude > 0.08f)
            {
                Quaternion targetRot = Quaternion.LookRotation(_velocity.normalized, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, 1f - Mathf.Exp((_activeScale >= 3 ? -14f : -11f) * dt));
            }

            float curYaw = transform.eulerAngles.y;
            float yawRate = Mathf.DeltaAngle(_prevFacingYaw, curYaw) / Mathf.Max(0.004f, dt);
            _prevFacingYaw = curYaw;
            _smoothedAngularVel = Mathf.Lerp(_smoothedAngularVel, yawRate, 1f - Mathf.Exp(-9f * dt));

            float speedNorm = Mathf.Clamp01(CurrentSpeed / 9.5f);
            float idleWeight = 1f - Mathf.Clamp01(CurrentSpeed / 1.2f);
            float idleRoll = Mathf.Sin(Time.time * 2.1f) * (_activeScale >= 3 ? 1.0f : 3.8f) * idleWeight;
            float idlePitch = Mathf.Cos(Time.time * 1.7f) * (_activeScale >= 3 ? 1.0f : 2.2f) * idleWeight;
            float stepRock = _activeScale >= 3 ? Mathf.Sin(_walkPhase) * 3.8f * speedNorm : 0f;

            float slopePitch = 0f;
            float slopeRoll = 0f;
            if (_activeScale >= 3 && !_isPerchedOnCap)
            {
                Vector3 gNorm = TerrainRelief.SampleNormal(nextPos.x, nextPos.z);
                slopePitch = Mathf.Clamp(-Vector3.Dot(gNorm, transform.forward) * 42f, -18f, 18f);
                slopeRoll = Mathf.Clamp(-Vector3.Dot(gNorm, transform.right) * 42f, -18f, 18f);
            }

            float targetRoll = Mathf.Clamp(-_smoothedAngularVel * 0.11f * (0.25f + 0.75f * speedNorm), -22f, 22f) + idleRoll + stepRock + slopeRoll;
            float targetPitch = (IsDashing ? 7.5f : Mathf.Clamp(speedNorm * 4.5f, 0f, 5.5f)) + idlePitch + slopePitch;
            _currentBankRoll = Mathf.Lerp(_currentBankRoll, targetRoll, 1f - Mathf.Exp(-9.5f * dt));
            _currentPitch = Mathf.Lerp(_currentPitch, targetPitch, 1f - Mathf.Exp(-9.5f * dt));
            if (visualRoot != null)
                visualRoot.localRotation = Quaternion.Euler(_currentPitch, 0f, _currentBankRoll);
        }

        private void ResolveSolidObstacles(ref Vector3 pos, float playerRadius)
        {
            for (int i = 0; i < _obstacles.Count; i++)
            {
                Vector3 obs = _obstacles[i];
                Vector2 toPlayer = new Vector2(pos.x - obs.x, pos.z - obs.z);
                float minDist = obs.z + playerRadius;
                float d = toPlayer.magnitude;
                if (d < minDist && d > 0.001f)
                {
                    Vector2 push = toPlayer / d * minDist;
                    pos.x = obs.x + push.x;
                    pos.z = obs.z + push.y;
                }
            }

            for (int i = 0; i < _obbObstacles.Count; i++)
            {
                var box = _obbObstacles[i];
                Vector2 axisX = box.axisXZ.sqrMagnitude > 0.0001f ? box.axisXZ.normalized : Vector2.right;
                Vector2 axisZ = new Vector2(-axisX.y, axisX.x);
                Vector2 d = new Vector2(pos.x - box.centerXZ.x, pos.z - box.centerXZ.y);
                float lx = Vector2.Dot(d, axisX);
                float lz = Vector2.Dot(d, axisZ);
                float cx = Mathf.Clamp(lx, -box.halfLength, box.halfLength);
                float cz = Mathf.Clamp(lz, -box.halfWidth, box.halfWidth);

                if (Mathf.Abs(lx) < box.halfLength && Mathf.Abs(lz) < box.halfWidth)
                {
                    float penX = box.halfLength - Mathf.Abs(lx);
                    float penZ = box.halfWidth - Mathf.Abs(lz);
                    if (penX < penZ)
                        lx = (lx >= 0f ? 1f : -1f) * (box.halfLength + playerRadius);
                    else
                        lz = (lz >= 0f ? 1f : -1f) * (box.halfWidth + playerRadius);
                    Vector2 outPos = box.centerXZ + axisX * lx + axisZ * lz;
                    pos.x = outPos.x;
                    pos.z = outPos.y;
                }
                else
                {
                    Vector2 closest = box.centerXZ + axisX * cx + axisZ * cz;
                    Vector2 toP = new Vector2(pos.x - closest.x, pos.z - closest.y);
                    float dist = toP.magnitude;
                    if (dist < playerRadius)
                    {
                        Vector2 pushDir = dist > 0.0005f ? toP / dist : (d.sqrMagnitude > 0.0005f ? d.normalized : axisZ);
                        Vector2 outPos = closest + pushDir * playerRadius;
                        pos.x = outPos.x;
                        pos.z = outPos.y;
                    }
                }
            }
        }

        private Vector3 GetDiegeticAnchorWorldPos(float arcCenterDeg, float radScale = 1f)
        {
            float baseGround = _activeScale >= 3 ? transform.position.y : (_activeConfig != null ? _activeConfig.playPlaneHeight : transform.position.y);
            float auraOuter = absorptionAuraTransform != null ? absorptionAuraTransform.localScale.x : (_activeScale >= 2 ? 2.8f : 2.1f);
            float baseScale = (radScale > 1.05f
                ? Mathf.Max(auraOuter * 1.48f, 4.55f)
                : Mathf.Max(auraOuter * 1.44f, _activeScale >= 2 ? 4.35f : 3.35f));
            float camYawRad = GetCameraHorizontalYawDeg() * Mathf.Deg2Rad;
            // En CreateDiscMesh: local X = cos(ang), Z = sin(ang). Rotacion Y(camYaw) rota X->fwd/right
            float angRad = arcCenterDeg * Mathf.Deg2Rad;
            Vector3 localDir = new Vector3(Mathf.Cos(angRad), 0f, Mathf.Sin(angRad)) * (baseScale * 0.96f);
            Vector3 worldOff = Quaternion.Euler(0f, camYawRad * Mathf.Rad2Deg, 0f) * localDir;
            return new Vector3(transform.position.x + worldOff.x, baseGround + 0.18f, transform.position.z + worldOff.z);
        }

        private float GetCameraHorizontalYawDeg()
        {
            if (_cam == null) return 0f;
            Vector3 fwd = _cam.transform.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.001f) return 0f;
            fwd.Normalize();
            return Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg;
        }

        private void UpdateDiegeticArcs(float dt)
        {
            float planeY = _activeScale >= 3
                ? (IsLeaping ? GroundYAt(transform.position) : transform.position.y)
                : (_activeConfig != null ? _activeConfig.playPlaneHeight : transform.position.y);
            float camYaw = GetCameraHorizontalYawDeg();
            int stage = EconomyManager.Instance != null ? EconomyManager.Instance.CurrentTaxonomicStage : 0;
            Color spPrim = PrimordiaPalette.GetSpeciesPrimary(_activeScale, stage);
            Color spAcc = PrimordiaPalette.GetSpeciesAccent(_activeScale, stage);

            float dashReady = DashReadyNormalized;
            if (_prevDashReady < 0.99f && dashReady >= 0.99f)
            {
                _dashGlintTimer = 0.70f;
                _dashHintTimer = 2.6f;
                PrimordiaAudio.Instance?.PlayAbilityReadyGlint();
            }
            _prevDashReady = dashReady;

            float vortexReady = PulseReadyNormalized;
            if (IsVortexUnlocked && _prevVortexReady < 0.99f && vortexReady >= 0.99f)
            {
                _vortexGlintTimer = 0.70f;
                _vortexHintTimer = 2.6f;
                PrimordiaAudio.Instance?.PlayAbilityReadyGlint();
            }
            _prevVortexReady = vortexReady;

            float leapReady = LeapReadyNormalized;
            if (IsLeapUnlocked && _prevLeapReady < 0.99f && leapReady >= 0.99f)
            {
                _leapGlintTimer = 0.70f;
                _leapHintTimer = 2.6f;
                PrimordiaAudio.Instance?.PlayAbilityReadyGlint();
            }
            _prevLeapReady = leapReady;

            if (!showWorldDiegeticAbilityArcs)
            {
                if (dashDiegeticArcTf != null && dashDiegeticArcTf.gameObject.activeSelf)
                    dashDiegeticArcTf.gameObject.SetActive(false);
                if (vortexDiegeticArcTf != null && vortexDiegeticArcTf.gameObject.activeSelf)
                    vortexDiegeticArcTf.gameObject.SetActive(false);
                if (leapDiegeticArcTf != null && leapDiegeticArcTf.gameObject.activeSelf)
                    leapDiegeticArcTf.gameObject.SetActive(false);
                return;
            }

            if (dashDiegeticArcTf != null)
            {
                bool showDash = !IsRespawning && (PrimordiaGameController.Instance == null || PrimordiaGameController.Instance.Mode != PrimordiaMode.Title);
                if (dashDiegeticArcTf.gameObject.activeSelf != showDash)
                    dashDiegeticArcTf.gameObject.SetActive(showDash);

                if (showDash)
                {
                    float auraOuter = absorptionAuraTransform != null ? absorptionAuraTransform.localScale.x : (_activeScale >= 2 ? 2.8f : 2.1f);
                    float arcScale = Mathf.Max(auraOuter * 1.44f, _activeScale >= 2 ? 4.35f : 3.35f);
                    dashDiegeticArcTf.position = new Vector3(transform.position.x, planeY + 0.16f, transform.position.z);
                    dashDiegeticArcTf.rotation = Quaternion.Euler(0f, camYaw, 0f);
                    dashDiegeticArcTf.localScale = new Vector3(arcScale, 1f, arcScale);

                    if (dashDiegeticArcMr != null && _dashArcMpb != null)
                    {
                        float glint01 = Mathf.Clamp01(_dashGlintTimer / 0.70f);
                        float alpha = (dashReady < 0.99f || IsDashing)
                            ? 0.95f
                            : Mathf.Lerp(0.48f, 0.96f, glint01);
                        Color c = DashLevel >= 7
                            ? Color.Lerp(spAcc, PrimordiaPalette.Hex("#FFD166"), 0.45f)
                            : Color.Lerp(spPrim, spAcc, 0.55f);
                        _dashArcMpb.SetColor("_Color", c);
                        _dashArcMpb.SetColor("_TrackColor", new Color(c.r * 0.25f, c.g * 0.25f, c.b * 0.25f, 0.45f));
                        _dashArcMpb.SetFloat("_FillAmount", dashReady);
                        _dashArcMpb.SetFloat("_ArcCenterDeg", 222f);
                        _dashArcMpb.SetFloat("_ArcHalfSpanDeg", 40f);
                        _dashArcMpb.SetFloat("_InnerRadius", 0.78f);
                        _dashArcMpb.SetFloat("_OuterRadius", 0.90f);
                        _dashArcMpb.SetFloat("_ReadyGlint", glint01);
                        _dashArcMpb.SetFloat("_Alpha", alpha);
                        dashDiegeticArcMr.SetPropertyBlock(_dashArcMpb);
                    }
                }
            }

            if (vortexDiegeticArcTf != null)
            {
                bool showVortex = IsVortexUnlocked && !IsRespawning && (PrimordiaGameController.Instance == null || PrimordiaGameController.Instance.Mode != PrimordiaMode.Title);
                if (vortexDiegeticArcTf.gameObject.activeSelf != showVortex)
                    vortexDiegeticArcTf.gameObject.SetActive(showVortex);

                if (showVortex)
                {
                    float auraOuter = absorptionAuraTransform != null ? absorptionAuraTransform.localScale.x : 2.8f;
                    float vScale = Mathf.Max(auraOuter * 1.48f, 4.55f);
                    vortexDiegeticArcTf.position = new Vector3(transform.position.x, planeY + 0.17f, transform.position.z);
                    vortexDiegeticArcTf.rotation = Quaternion.Euler(0f, camYaw, 0f);
                    vortexDiegeticArcTf.localScale = new Vector3(vScale, 1f, vScale);

                    if (vortexDiegeticArcMr != null && _vortexArcMpb != null)
                    {
                        float glint01 = Mathf.Clamp01(_vortexGlintTimer / 0.70f);
                        float alpha = vortexReady < 0.99f ? 0.95f : Mathf.Lerp(0.48f, 0.96f, glint01);
                        Color vc = PrimordiaPalette.MedusaMagenta;
                        _vortexArcMpb.SetColor("_Color", vc);
                        _vortexArcMpb.SetColor("_TrackColor", new Color(vc.r * 0.25f, vc.g * 0.25f, vc.b * 0.25f, 0.45f));
                        _vortexArcMpb.SetFloat("_FillAmount", vortexReady);
                        _vortexArcMpb.SetFloat("_ArcCenterDeg", 318f);
                        _vortexArcMpb.SetFloat("_ArcHalfSpanDeg", 40f);
                        _vortexArcMpb.SetFloat("_InnerRadius", 0.79f);
                        _vortexArcMpb.SetFloat("_OuterRadius", 0.90f);
                        _vortexArcMpb.SetFloat("_ReadyGlint", glint01);
                        _vortexArcMpb.SetFloat("_Alpha", alpha);
                        vortexDiegeticArcMr.SetPropertyBlock(_vortexArcMpb);
                    }

                    if (vortexArcNodes != null)
                    {
                        for (int n = 0; n < vortexArcNodes.Length; n++)
                        {
                            Transform node = vortexArcNodes[n];
                            if (node == null) continue;
                            float nodeU = Mathf.Repeat(Time.unscaledTime * 0.22f + n / (float)vortexArcNodes.Length, 1f);
                            float deg = Mathf.Lerp(318f - 34f, 318f + 34f, nodeU);
                            float rad = deg * Mathf.Deg2Rad;
                            node.localPosition = new Vector3(Mathf.Cos(rad) * 0.845f, 0.01f, Mathf.Sin(rad) * 0.845f);
                            float ns = vortexReady >= 0.99f ? (0.042f + 0.01f * Mathf.Sin(Time.unscaledTime * 4f + n)) : 0.024f;
                            node.localScale = Vector3.one * ns;
                        }
                    }
                }
            }

            if (leapDiegeticArcTf != null)
            {
                bool showLeap = IsLeapUnlocked && !IsRespawning && (PrimordiaGameController.Instance == null || PrimordiaGameController.Instance.Mode != PrimordiaMode.Title);
                if (leapDiegeticArcTf.gameObject.activeSelf != showLeap)
                    leapDiegeticArcTf.gameObject.SetActive(showLeap);

                if (showLeap)
                {
                    float auraOuter = absorptionAuraTransform != null ? absorptionAuraTransform.localScale.x : 3.6f;
                    float lScale = Mathf.Max(auraOuter * 1.46f, 4.70f);
                    leapDiegeticArcTf.position = new Vector3(transform.position.x, planeY + 0.17f, transform.position.z);
                    leapDiegeticArcTf.rotation = Quaternion.Euler(0f, camYaw, 0f);
                    leapDiegeticArcTf.localScale = new Vector3(lScale, 1f, lScale);

                    if (leapDiegeticArcMr != null && _leapArcMpb != null)
                    {
                        float glint01 = Mathf.Clamp01(_leapGlintTimer / 0.70f);
                        float alpha = (leapReady < 0.99f || IsLeaping) ? 0.95f : Mathf.Lerp(0.48f, 0.96f, glint01);
                        Color lc = PrimordiaPalette.Hex("#84CC16");
                        _leapArcMpb.SetColor("_Color", lc);
                        _leapArcMpb.SetColor("_TrackColor", new Color(lc.r * 0.25f, lc.g * 0.25f, lc.b * 0.25f, 0.45f));
                        _leapArcMpb.SetFloat("_FillAmount", leapReady);
                        _leapArcMpb.SetFloat("_ArcCenterDeg", 90f);
                        _leapArcMpb.SetFloat("_ArcHalfSpanDeg", 34f);
                        _leapArcMpb.SetFloat("_InnerRadius", 0.79f);
                        _leapArcMpb.SetFloat("_OuterRadius", 0.90f);
                        _leapArcMpb.SetFloat("_ReadyGlint", glint01);
                        _leapArcMpb.SetFloat("_Alpha", alpha);
                        leapDiegeticArcMr.SetPropertyBlock(_leapArcMpb);
                    }
                }
            }
        }

        private void UpdateLethalOuterZone(float dt)
        {
            if (IsRespawning) return;
            float lethalRadius = _activeConfig != null ? _activeConfig.playableRadius : 26f;
            float dist = new Vector2(transform.position.x, transform.position.z).magnitude;

            if (dist <= lethalRadius)
            {
                _lethalExposureTimer = Mathf.Max(0f, _lethalExposureTimer - dt * 2.4f);
                LethalZoneProgress01 = Mathf.Clamp01(_lethalExposureTimer / 2.2f);
                return;
            }

            float extraDist = dist - lethalRadius;
            _lethalExposureTimer += dt * (1.0f + extraDist * 0.14f);
            LethalZoneProgress01 = Mathf.Clamp01(Mathf.Max(_lethalExposureTimer / 2.2f, extraDist / 11.5f));

            _lethalWarnAudioTimer -= dt;
            if (_lethalWarnAudioTimer <= 0f)
            {
                _lethalWarnAudioTimer = Mathf.Lerp(0.42f, 0.20f, LethalZoneProgress01);
                PrimordiaAudio.Instance?.PlayLethalWarningTick(LethalZoneProgress01);
            }

            _lethalDamageParticleTimer -= dt;
            if (_lethalDamageParticleTimer <= 0f && dashBurstParticles != null)
            {
                _lethalDamageParticleTimer = 0.07f;
                Color dmgCol = _activeScale >= 2 ? PrimordiaPalette.Hex("#D92672") : PrimordiaPalette.Hex("#FF3B30");
                var ep = new ParticleSystem.EmitParams
                {
                    position = transform.position + Random.insideUnitSphere * 0.45f,
                    velocity = Vector3.up * Random.Range(0.8f, 2.2f) + Random.insideUnitSphere * 1.4f,
                    startSize = Random.Range(0.16f, 0.34f),
                    startLifetime = 0.42f,
                    startColor = dmgCol
                };
                dashBurstParticles.Emit(ep, 2);
            }

            if (_lethalExposureTimer >= 2.2f || extraDist >= 11.5f)
            {
                StartCoroutine(LethalRespawnRoutine());
            }
        }

        private System.Collections.IEnumerator LethalRespawnRoutine()
        {
            if (IsRespawning) yield break;
            IsRespawning = true;
            IsInLethalZone = false;
            LethalZoneProgress01 = 1f;
            _dashActiveTimer = 0f;
            _dashChargeTimer = 0f;
            _velocity = Vector3.zero;
            _knockbackVelocity = Vector3.zero;
            PlayerLethalDeathStarted?.Invoke();

            Color burstCol = _activeScale >= 2 ? PrimordiaPalette.Hex("#D92672") : PrimordiaPalette.Hex("#FF3B30");
            ShockwavePulseEffect.Instance?.SpawnLethalLysisBurst(transform.position, burstCol);
            PrimordiaAudio.Instance?.PlayLethalLysis();
            EconomyManager.Instance?.ResetFlowOnly();

            if (visualRoot != null) visualRoot.gameObject.SetActive(false);
            if (dashDiegeticArcTf != null) dashDiegeticArcTf.gameObject.SetActive(false);
            if (vortexDiegeticArcTf != null) vortexDiegeticArcTf.gameObject.SetActive(false);
            if (leapDiegeticArcTf != null) leapDiegeticArcTf.gameObject.SetActive(false);
            if (leapGroundShadowTf != null) leapGroundShadowTf.gameObject.SetActive(false);
            if (absorptionAuraTransform != null) absorptionAuraTransform.gameObject.SetActive(false);
            if (playerBaseHaloRenderer != null) playerBaseHaloRenderer.gameObject.SetActive(false);

            yield return new WaitForSeconds(0.16f);

            float planeY = _activeConfig != null ? _activeConfig.playPlaneHeight : 0.35f;
            Vector3 fromPos = transform.position;
            Vector3 centerPos = new Vector3(0f, planeY, 0f);
            const float returnDur = 0.56f;
            float elapsed = 0f;
            while (elapsed < returnDur)
            {
                elapsed += Time.deltaTime;
                float u = Mathf.Clamp01(elapsed / returnDur);
                float smooth = u * u * (3f - 2f * u);
                transform.position = Vector3.Lerp(fromPos, centerPos, smooth);
                LethalZoneProgress01 = 1f - smooth;
                yield return null;
            }

            transform.position = centerPos;
            if (liquidTrail != null) liquidTrail.Clear();
            if (outerLiquidTrail != null) outerLiquidTrail.Clear();

            if (visualRoot != null) visualRoot.gameObject.SetActive(true);
            if (absorptionAuraTransform != null) absorptionAuraTransform.gameObject.SetActive(true);
            if (playerBaseHaloRenderer != null) playerBaseHaloRenderer.gameObject.SetActive(true);

            int stage = EconomyManager.Instance != null ? EconomyManager.Instance.CurrentTaxonomicStage : 0;
            Color spCol = PrimordiaPalette.GetSpeciesPrimary(_activeScale, stage);
            ShockwavePulseEffect.Instance?.SpawnRespawnBloom(centerPos, spCol);

            _invulnTimer = 2.5f;
            _lethalExposureTimer = 0f;
            LethalZoneProgress01 = 0f;
            IsRespawning = false;
            PlayerRespawnedAtCenter?.Invoke();
        }

        private void EmitTerrestrialDustPuff(Vector3 center, Vector3 dir, int count, float sizeScale = 0.28f)
        {
            if (dashBurstParticles == null) return;
            for (int i = 0; i < count; i++)
            {
                Color c = (i % 3 == 0) ? PrimordiaPalette.Hex("#4E7A38") : PrimordiaPalette.Hex("#785535");
                c.a = 0.85f;
                var ep = new ParticleSystem.EmitParams
                {
                    position = center + Vector3.up * 0.14f + Random.insideUnitSphere * 0.32f,
                    velocity = dir * Random.Range(2.2f, 5.2f) + Vector3.up * Random.Range(0.7f, 2.2f) + Random.insideUnitSphere * 0.65f,
                    startSize = Random.Range(sizeScale * 0.7f, sizeScale * 1.3f),
                    startLifetime = Random.Range(0.32f, 0.56f),
                    startColor = c
                };
                dashBurstParticles.Emit(ep, 1);
            }
        }

        private void EmitDashBowSparks(float dt)
        {
            if (dashBurstParticles == null || _dashChargeTimer > 0f) return;
            _dashBowSparkTimer -= dt;
            if (_dashBowSparkTimer > 0f) return;
            _dashBowSparkTimer = DashLevel >= 7 ? 0.032f : 0.055f;

            Vector3 fwd = _dashDirection.sqrMagnitude > 0.001f ? _dashDirection : transform.forward;
            if (_activeScale >= 3)
            {
                EmitTerrestrialDustPuff(transform.position - fwd * 0.45f, -fwd, 2, DashLevel >= 7 ? 0.30f : 0.22f);
                return;
            }
            Vector3 side = new Vector3(-fwd.z, 0f, fwd.x);
            int stage = EconomyManager.Instance != null ? EconomyManager.Instance.CurrentTaxonomicStage : 0;
            Color accent = DashLevel >= 7
                ? PrimordiaPalette.Hex("#FFD166")
                : PrimordiaPalette.GetSpeciesAccent(_activeScale, stage);

            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 spawnPos = transform.position + fwd * 0.65f + side * (s * 0.34f) + Vector3.up * 0.14f;
                Vector3 vel = (-fwd * 2.4f) + (side * (s * 3.1f)) + Vector3.up * Random.Range(0.2f, 0.9f);
                var ep = new ParticleSystem.EmitParams
                {
                    position = spawnPos,
                    velocity = vel,
                    startSize = DashLevel >= 7 ? 0.22f : 0.15f,
                    startLifetime = 0.28f,
                    startColor = new Color(accent.r, accent.g, accent.b, 0.85f)
                };
                dashBurstParticles.Emit(ep, 1);
            }
        }

        private void HandleDashInput()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null && (kb.leftShiftKey.wasPressedThisFrame || kb.rightShiftKey.wasPressedThisFrame))
                TriggerDash();
        }

        public bool TriggerDash()
        {
            if (_dashCooldownRemaining > 0.01f)
                return false;

            _dashCooldownRemaining = DashCooldownDuration;
            _dashChargeTimer = _activeScale >= 3 ? 0.07f : 0.06f;
            float activeDur = EffectiveDashDuration;
            _dashActiveTimer = activeDur + _dashChargeTimer;
            _dashReboundTimer = 0f;
            _slipstreamTimer = _dashActiveTimer + EffectiveSlipstreamDuration;

            Vector3 dir = SampleDesiredDirection();
            if (dir.sqrMagnitude < 0.01f) dir = new Vector3(transform.forward.x, 0f, transform.forward.z);
            if (dir.sqrMagnitude < 0.01f) dir = _lastDesiredDir;
            _dashDirection = dir.normalized;

            int dashLvl = DashLevel;
            if (_activeScale >= 3)
            {
                EmitTerrestrialDustPuff(transform.position - _dashDirection * 0.35f, -_dashDirection, 14, 0.32f);
                OrbitalCameraRig.Instance?.TriggerDashFovKick(4.2f, 0.34f);
                PrimordiaAudio.Instance?.PlayTerrestrialDash(dashLvl);
            }
            else
            {
                if (dashBurstParticles != null)
                {
                    dashBurstParticles.transform.position = transform.position;
                    dashBurstParticles.Emit(Mathf.RoundToInt(Mathf.Lerp(10f, 34f, (dashLvl - 1) / 9f)));
                }
                int stage = EconomyManager.Instance != null ? EconomyManager.Instance.CurrentTaxonomicStage : 0;
                Color primary = PrimordiaPalette.GetSpeciesPrimary(_activeScale, stage);
                Color accent = PrimordiaPalette.GetSpeciesAccent(_activeScale, stage);
                ShockwavePulseEffect.Instance?.SpawnDashFlash(transform.position, _dashDirection, primary, accent, dashLvl);
                PrimordiaAudio.Instance?.PlayDashWhoosh(dashLvl);
            }
            DashTriggered?.Invoke();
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
                    TriggerAbsorptionPulse();
            }
        }

        public bool TriggerAbsorptionPulse()
        {
            // Era I: el Vortice esta bloqueado (solo Impulso Flagelar [Shift])
            if (!IsVortexUnlocked)
            {
                VortexLockedAttempted?.Invoke();
                return false;
            }

            if (_pulseCooldownRemaining > 0.01f)
                return false;

            _pulseCooldownRemaining = PulseCooldownDuration;
            EconomyManager eco = EconomyManager.Instance;
            int vortexLvl = VortexLevel;
            float vortexRadius = eco != null ? eco.VortexRadius : 6.0f;
            float pullPower = eco != null ? eco.VortexPullPower : 1.0f;

            int stage = eco != null ? eco.CurrentTaxonomicStage : 0;
            Color primary = PrimordiaPalette.GetSpeciesPrimary(_activeScale, stage);
            Color secondary = PrimordiaPalette.GetSpeciesAccent(_activeScale, stage);

            ShockwavePulseEffect.Instance?.SpawnVortexImplosion(transform, transform.position, vortexRadius, primary, secondary, vortexLvl);
            ResourceNodeManager.Instance?.TriggerVortexPulse(transform.position, vortexRadius, pullPower);
            PredatorManager.Instance?.TriggerVortexVulnerability(transform.position, vortexRadius);
            PrimordiaAudio.Instance?.PlayVortexImplosion();
            _squashTimer = 0.24f;
            return true;
        }

        private void HandleLeapInput()
        {
            if (!IsLeapUnlocked) return;
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.eKey.wasPressedThisFrame)
                TriggerAmphibiousLeap();
        }

        public bool TriggerAmphibiousLeap()
        {
            if (!IsLeapUnlocked || _leapCooldownRemaining > 0.01f || IsLeaping || IsRespawning)
                return false;

            EconomyManager eco = EconomyManager.Instance;
            float startY = _isPerchedOnCap ? (_perchedCapY + 0.16f) : GroundYAt(transform.position);
            _isPerchedOnCap = false;
            float lethalRadius = _activeConfig != null ? _activeConfig.playableRadius : 39.0f;
            float dist = eco != null ? eco.LeapDistance : 8.5f;

            Vector3 dir = SampleDesiredDirection();
            if (dir.sqrMagnitude < 0.01f) dir = new Vector3(transform.forward.x, 0f, transform.forward.z);
            if (dir.sqrMagnitude < 0.01f) dir = _lastDesiredDir;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.001f) dir = Vector3.forward;
            dir.Normalize();

            Vector3 endPos = transform.position + dir * dist;
            float hardHorizon = lethalRadius + 16.0f;
            Vector2 xz = new Vector2(endPos.x, endPos.z);
            if (xz.magnitude > hardHorizon)
            {
                xz = xz.normalized * hardHorizon;
                endPos.x = xz.x;
                endPos.z = xz.y;
            }
            endPos.y = GroundYAt(endPos);

            _leapStartXZ = new Vector3(transform.position.x, startY, transform.position.z);
            _leapEndXZ = endPos;
            _leapActiveTimer = LeapDurationSeconds;
            _leapCooldownRemaining = LeapCooldownDuration;
            _dashActiveTimer = 0f;
            _dashChargeTimer = 0f;

            BiologicalCodex.Discover("g_amphibious_leap");
            PrimordiaAudio.Instance?.PlaySeismicLeapLaunch();
            EmitTerrestrialDustPuff(_leapStartXZ, -dir, 10, 0.26f);
            return true;
        }

        public void TriggerAerialBounceAway(Vector3 awayDir)
        {
            _invulnTimer = Mathf.Max(_invulnTimer, 0.85f);
            awayDir.y = 0f;
            if (awayDir.sqrMagnitude < 0.01f) awayDir = -transform.forward;
            awayDir.Normalize();
            float lethalRadius = _activeConfig != null ? _activeConfig.playableRadius : 39.0f;
            Vector3 target = transform.position + awayDir * 6.5f;
            Vector2 xz = new Vector2(target.x, target.z);
            if (xz.magnitude > lethalRadius + 10f)
            {
                xz = xz.normalized * (lethalRadius + 10f);
                target.x = xz.x;
                target.z = xz.y;
            }
            target.y = GroundYAt(target);
            _isPerchedOnCap = false;
            _leapStartXZ = transform.position;
            _leapEndXZ = target;
            _leapActiveTimer = 0.42f;
        }

        private void TriggerSeismicLanding(Vector3 rawLandPos)
        {
            float playerRadius = _activeScale == 1 ? 0.55f : (_activeScale == 2 ? 0.48f : 0.62f);
            float capTopY = 0f;
            bool landedOnCap = _activeScale >= 3 && Scale3MycorrhizalRig.Instance != null
                && Scale3MycorrhizalRig.Instance.TryGetMushroomCapAt(new Vector2(rawLandPos.x, rawLandPos.z), out capTopY, out _);

            if (landedOnCap)
            {
                _isPerchedOnCap = true;
                _perchedCapY = capTopY;
                rawLandPos.y = capTopY + 0.16f;
            }
            else
            {
                _isPerchedOnCap = false;
                ResolveSolidObstacles(ref rawLandPos, playerRadius);
                rawLandPos.y = GroundYAt(rawLandPos);
            }
            transform.position = rawLandPos;

            Vector3 impactGround = new Vector3(rawLandPos.x, GroundYAt(rawLandPos), rawLandPos.z);
            EconomyManager eco = EconomyManager.Instance;
            float impactRadius = eco != null ? eco.LeapImpactRadius : 6.2f;
            float leapDmg = eco != null ? eco.LeapDamage : 220f;

            PrimordiaAudio.Instance?.PlaySeismicLeapLanding();
            OrbitalCameraRig.Instance?.AddCameraShake(0.32f, 0.24f);
            ShockwavePulseEffect.Instance?.SpawnPulse(impactGround, impactRadius);
            EmitTerrestrialDustPuff(rawLandPos, Vector3.up, 18, 0.34f);

            PredatorManager.Instance?.TriggerSeismicLeapImpact(impactGround, impactRadius, leapDmg);
            Scale3MycorrhizalRig.Instance?.AwakenNodesInRadius(impactGround, impactRadius);
            ResourceNodeManager.Instance?.TriggerVortexPulse(rawLandPos, impactRadius * 0.85f, 1.35f);
            _squashTimer = 0.24f;
        }

        private void ApplyProgressiveMorphology(float dt)
        {
            EconomyManager eco = EconomyManager.Instance;
            int motility = eco != null ? eco.MotilityLevel : 0;
            int metabolism = eco != null ? eco.MetabolismLevel : 0;
            int resistance = eco != null ? eco.ResistanceLevel : 0;
            bool highFlow = eco != null && eco.IsHighFlow;
            int stage = _showcaseStageOverride >= 0
                ? _showcaseStageOverride
                : (eco != null ? eco.CurrentTaxonomicStage : 0);

            // Activar exclusivamente la forma taxonomica de la Era y etapa actual
            if (_lastActiveStage != stage)
            {
                _lastActiveStage = stage;
                if (era1Forms != null)
                {
                    for (int i = 0; i < era1Forms.Length; i++)
                        if (era1Forms[i] != null) era1Forms[i].gameObject.SetActive(_activeScale == 1 && i == stage);
                }
                if (era2Forms != null)
                {
                    for (int i = 0; i < era2Forms.Length; i++)
                        if (era2Forms[i] != null) era2Forms[i].gameObject.SetActive(_activeScale == 2 && i == stage);
                }
                if (era3Forms != null)
                {
                    for (int i = 0; i < era3Forms.Length; i++)
                        if (era3Forms[i] != null) era3Forms[i].gameObject.SetActive(_activeScale >= 3 && i == stage);
                }
                ApplyActiveFormRuntimeTints(stage);
            }

            // Escala global con Metabolismo + respiracion idle sutil + rebote suave Metamorfosis / Dash / Squash
            float eraScale = _activeScale >= 3 ? 1.24f : (_activeScale == 2 ? 1.18f : 1.0f);
            float idleFactor = 1f - Mathf.Clamp01(CurrentSpeed / 1.4f);
            float idleBreath = 1f + Mathf.Sin(Time.unscaledTime * 2.6f) * 0.032f * idleFactor;
            float targetBodyScale = eraScale * (1.0f + (metabolism / (float)EconomyManager.MaxPassiveBranchLevel) * 0.42f) * idleBreath;
            if (_metamorphosisTimer > 0f)
            {
                float mWave = Mathf.Sin((_metamorphosisTimer / 0.65f) * Mathf.PI);
                targetBodyScale *= 1.0f + mWave * 0.34f;
            }

            float squashZ = 1f;
            float squashXY = 1f;
            float forwardSurgeZ = 0f;
            float dashLvlT = (DashLevel - 1) / 9f;
            if (_dashChargeTimer > 0f)
            {
                squashZ = 0.80f;
                squashXY = 1.22f;
                forwardSurgeZ = -0.14f;
            }
            else if (_dashActiveTimer > 0f)
            {
                squashZ = Mathf.Lerp(1.24f, 1.50f, dashLvlT);
                squashXY = Mathf.Lerp(0.86f, 0.74f, dashLvlT);
                float activeFrac = Mathf.Clamp01(_dashActiveTimer / Mathf.Max(0.05f, EffectiveDashDuration));
                forwardSurgeZ = Mathf.Lerp(0.18f, 0.42f, dashLvlT) * Mathf.Sin(activeFrac * Mathf.PI);
            }
            else if (_dashReboundTimer > 0f)
            {
                float u = _dashReboundTimer / 0.18f;
                float bounce = Mathf.Sin(u * Mathf.PI * 1.5f) * u;
                squashZ = 1f - bounce * 0.15f;
                squashXY = 1f + bounce * 0.11f;
            }
            else if (_squashTimer > 0f)
            {
                float u = _squashTimer / 0.24f;
                float wave = Mathf.Sin(u * Mathf.PI);
                squashZ = 1f + wave * 0.20f;
                squashXY = 1f - wave * 0.09f;
            }
            if (_invulnTimer > 0f)
            {
                bool blinkOff = Mathf.Repeat(_invulnTimer * 14f, 1f) < 0.5f;
                if (blinkOff) targetBodyScale *= 0.60f;
            }

            float morphK = 1f - Mathf.Exp(-14.0f * Mathf.Max(0.001f, dt));
            _smoothedBodyScale = Mathf.Lerp(_smoothedBodyScale, targetBodyScale, morphK);
            _smoothedSquashXY = Mathf.Lerp(_smoothedSquashXY, squashXY, morphK);
            _smoothedSquashZ = Mathf.Lerp(_smoothedSquashZ, squashZ, morphK);
            _smoothedForwardSurge = Mathf.Lerp(_smoothedForwardSurge, forwardSurgeZ, morphK);

            if (visualRoot != null)
            {
                float sy = (_activeScale >= 3 && _dashChargeTimer > 0f) ? _smoothedBodyScale * 0.74f : (_smoothedBodyScale * _smoothedSquashXY);
                visualRoot.localScale = new Vector3(_smoothedBodyScale * _smoothedSquashXY, sy, _smoothedBodyScale * _smoothedSquashZ);
                visualRoot.localPosition = new Vector3(0f, 0f, _smoothedForwardSurge);
            }

            Color speciesPrimary = PrimordiaPalette.GetSpeciesPrimary(_activeScale, stage);
            Color speciesAccent = PrimordiaPalette.GetSpeciesAccent(_activeScale, stage);

            // Arco / Proa hidrodinamica frontal iluminada durante el Dash
            if (dashProwCrest != null)
            {
                bool showProw = _dashActiveTimer > 0f && _dashChargeTimer <= 0f;
                if (dashProwCrest.gameObject.activeSelf != showProw)
                    dashProwCrest.gameObject.SetActive(showProw);

                if (showProw)
                {
                    float activeFrac = Mathf.Clamp01(_dashActiveTimer / Mathf.Max(0.05f, EffectiveDashDuration));
                    float prowScale = _smoothedBodyScale * Mathf.Lerp(0.95f, 1.48f, dashLvlT);
                    dashProwCrest.localScale = new Vector3(prowScale * (1.0f + activeFrac * 0.18f), prowScale, prowScale * 1.15f);
                    dashProwCrest.localPosition = new Vector3(0f, 0.04f, _smoothedBodyScale * 0.62f + _smoothedForwardSurge * 0.5f);

                    if (dashProwRenderer != null && _prowMpb != null)
                    {
                        Color prowCol = DashLevel >= 7
                            ? Color.Lerp(speciesAccent, PrimordiaPalette.Hex("#FFD166"), 0.55f)
                            : Color.Lerp(speciesPrimary, speciesAccent, 0.65f);
                        prowCol.a = Mathf.Lerp(0.45f, 0.85f, dashLvlT) * Mathf.Clamp01(activeFrac * 1.45f);
                        _prowMpb.SetColor("_BaseColor", prowCol);
                        dashProwRenderer.SetPropertyBlock(_prowMpb);
                    }
                }
            }

            // Halo base de contraste bajo el protagonista (en Era III halo sutil terroso/ambar en reposo)
            if (playerBaseHaloRenderer != null && _haloMpb != null)
            {
                if (_activeScale >= 3)
                {
                    float absPulse = _absorbFlashTimer > 0f ? Mathf.Clamp01(_absorbFlashTimer / 0.35f) : 0f;
                    float haloAlpha = Mathf.Lerp(0.14f, 0.38f, absPulse);
                    if (_invulnTimer > 0f) haloAlpha = 0.12f;
                    Color haloCol = Color.Lerp(PrimordiaPalette.Hex("#5B7834"), PrimordiaPalette.Hex("#EAB308"), 0.32f + absPulse * 0.55f);
                    haloCol.a = haloAlpha;
                    _haloMpb.SetColor("_BaseColor", haloCol);
                }
                else
                {
                    float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 2.2f);
                    float haloAlpha = 0.30f + pulse * 0.08f + (IsSlipstreaming ? 0.12f : 0f);
                    if (_invulnTimer > 0f) haloAlpha = 0.20f;
                    Color haloCol = Color.Lerp(speciesPrimary, speciesAccent, 0.25f);
                    haloCol.a = haloAlpha;
                    _haloMpb.SetColor("_BaseColor", haloCol);
                }
                playerBaseHaloRenderer.SetPropertyBlock(_haloMpb);
            }

            // Cuticula Fresnel externa (Resistencia Nvl 1+)
            if (cuticleShellRenderer != null)
            {
                bool hasCuticle = resistance >= 1;
                if (cuticleShellRenderer.gameObject.activeSelf != hasCuticle)
                    cuticleShellRenderer.gameObject.SetActive(hasCuticle);

                if (hasCuticle && _cuticleMpb != null)
                {
                    float rRatio = Mathf.Clamp01(resistance / (float)EconomyManager.MaxPassiveBranchLevel);
                    Color tint = Color.Lerp(PrimordiaPalette.S1BioCyan, PrimordiaPalette.Hex("#7DD3FC"), rRatio);
                    if (highFlow) tint = Color.Lerp(tint, PrimordiaPalette.Hex("#FFD166"), 0.35f);
                    _cuticleMpb.SetColor("_InstanceTint", tint);
                    _cuticleMpb.SetFloat("_InstanceBoost", 0.35f + rRatio * 0.65f);
                    cuticleShellRenderer.SetPropertyBlock(_cuticleMpb);
                }
            }

            // Doble estela cromatica reactiva (nucleo primario + velo exterior acento)
            if (liquidTrail != null)
            {
                float mRatio = Mathf.Clamp01(motility / (float)EconomyManager.MaxPassiveBranchLevel);
                float dashWidthFactor = IsDashing ? Mathf.Lerp(1.75f, 2.75f, dashLvlT) : (highFlow ? 1.55f : 1.0f);
                liquidTrail.time = Mathf.Lerp(0.55f, 1.38f, mRatio) * (IsDashing ? Mathf.Lerp(1.1f, 1.5f, dashLvlT) : (highFlow ? 1.25f : 1f));
                liquidTrail.widthMultiplier = (_activeScale >= 2 ? 0.60f : 0.44f) * dashWidthFactor;

                Color trailStart = IsSlipstreaming
                    ? new Color(speciesPrimary.r, speciesPrimary.g, speciesPrimary.b, 0.90f)
                    : (highFlow
                        ? new Color(speciesAccent.r, speciesAccent.g, speciesAccent.b, 0.64f)
                        : new Color(speciesPrimary.r, speciesPrimary.g, speciesPrimary.b, 0.48f));
                liquidTrail.startColor = trailStart;
                liquidTrail.endColor = new Color(speciesPrimary.r, speciesPrimary.g, speciesPrimary.b, 0f);
            }

            if (outerLiquidTrail != null)
            {
                float mRatio = Mathf.Clamp01(motility / (float)EconomyManager.MaxPassiveBranchLevel);
                float outerWidth = IsSlipstreaming ? Mathf.Lerp(1.1f, 2.2f, dashLvlT) : (highFlow ? 1.05f : 0.65f);
                outerLiquidTrail.time = Mathf.Lerp(0.65f, 1.55f, mRatio) * (IsSlipstreaming ? 1.35f : 1f);
                outerLiquidTrail.widthMultiplier = (_activeScale >= 2 ? 1.05f : 0.78f) * outerWidth;
                outerLiquidTrail.startColor = IsSlipstreaming
                    ? new Color(speciesAccent.r, speciesAccent.g, speciesAccent.b, 0.56f)
                    : new Color(speciesAccent.r, speciesAccent.g, speciesAccent.b, highFlow ? 0.34f : 0.18f);
                outerLiquidTrail.endColor = new Color(speciesAccent.r, speciesAccent.g, speciesAccent.b, 0f);
            }

            if (flowOverchargeParticles != null)
            {
                var em = flowOverchargeParticles.emission;
                em.rateOverTime = IsSlipstreaming ? 34f : (highFlow ? 22f : 0f);
            }
        }

        /// <summary>
        /// Aplica en runtime la paleta de alto contraste de la forma activa mediante MaterialPropertyBlock
        /// (los MPB creados en modo Edicion no se serializan en escenas de Unity).
        /// </summary>
        private void ApplyActiveFormRuntimeTints(int stage)
        {
            Transform activeForm = _activeScale >= 3
                ? (era3Forms != null && stage < era3Forms.Length ? era3Forms[stage] : null)
                : (_activeScale == 2
                    ? (era2Forms != null && stage < era2Forms.Length ? era2Forms[stage] : null)
                    : (era1Forms != null && stage < era1Forms.Length ? era1Forms[stage] : null));
            if (activeForm == null || _accentMpb == null) return;

            MeshRenderer[] renderers = activeForm.GetComponentsInChildren<MeshRenderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                MeshRenderer r = renderers[i];
                if (r == null || r.sharedMaterial == null) continue;
                bool isMicrobe = r.sharedMaterial.HasProperty("_MembraneColor");
                bool isSolid = r.sharedMaterial.HasProperty("_SSSStrength");
                if (!isMicrobe && !isSolid) continue;

                ResolveChildTint(_activeScale, stage, r.gameObject.name, i, out Color tint, out float boost);
                _accentMpb.Clear();
                _accentMpb.SetColor("_InstanceTint", tint);
                _accentMpb.SetFloat("_InstanceBoost", boost);
                r.SetPropertyBlock(_accentMpb);
            }
        }

        public static void ResolveChildTint(int scale, int stage, string childName, int idx, out Color tint, out float boost)
        {
            if (scale >= 3)
            {
                switch (stage)
                {
                    case 0: // Anfipodo Blindado
                        if (childName.StartsWith("AmphipodBody")) { tint = PrimordiaPalette.AmphipodAmber; boost = 0.14f; return; }
                        tint = PrimordiaPalette.AmphipodChitin; boost = 0.18f; return;
                    case 1: // Isopodo Micorrizico
                        if (childName.StartsWith("IsopodFungi")) { tint = PrimordiaPalette.IsopodFungi; boost = 0.72f; return; }
                        tint = PrimordiaPalette.IsopodSlate; boost = 0.12f; return;
                    case 2: // Salamandra Fungica
                        if (childName.StartsWith("SalamanderGills")) { tint = PrimordiaPalette.SalamanderGills; boost = 0.68f; return; }
                        tint = PrimordiaPalette.SalamanderTeal; boost = 0.16f; return;
                    default: // Soberano del Micelio
                        if (childName.StartsWith("SovereignCrest")) { tint = PrimordiaPalette.SovereignCrest; boost = 0.78f; return; }
                        tint = PrimordiaPalette.SovereignMoss; boost = 0.22f; return;
                }
            }
            if (scale == 2)
            {
                switch (stage)
                {
                    case 0: // Colonia Volvox
                        if (childName.StartsWith("VolvoxOuter")) { tint = PrimordiaPalette.VolvoxAqua; boost = 0.45f; return; }
                        tint = (idx % 2 == 0) ? PrimordiaPalette.VolvoxEmeraldGold : PrimordiaPalette.VolvoxGold;
                        boost = 0.88f; return;
                    case 1: // Medusa Cnidaria
                        if (childName.StartsWith("CnidarianBell")) { tint = PrimordiaPalette.MedusaMagenta; boost = 0.85f; return; }
                        tint = (idx % 2 == 0) ? PrimordiaPalette.MedusaPink : PrimordiaPalette.DiatomAqua;
                        boost = 0.88f; return;
                    case 2: // Nudibranquio Abisal
                        if (childName.StartsWith("NudibranchBody")) { tint = PrimordiaPalette.NudibranchBlue; boost = 0.82f; return; }
                        Color[] cPal = { PrimordiaPalette.NudibranchCoral, PrimordiaPalette.NudibranchFuchsia, PrimordiaPalette.AnomalocarisGold };
                        tint = cPal[(idx / 2) % cPal.Length];
                        boost = 0.95f; return;
                    default: // Anomalocaris Primordial
                        if (childName.StartsWith("AnomalocarisCarapace")) { tint = PrimordiaPalette.AnomalocarisPurple; boost = 0.86f; return; }
                        if (childName.StartsWith("CompoundEye")) { tint = PrimordiaPalette.AnomalocarisEye; boost = 1.0f; return; }
                        if (childName.StartsWith("FrontalAppendage")) { tint = PrimordiaPalette.AnomalocarisGold; boost = 0.95f; return; }
                        tint = ((idx / 2) % 2 == 0) ? PrimordiaPalette.AnomalocarisGold : PrimordiaPalette.MedusaMagenta;
                        boost = 0.88f; return;
                }
            }

            switch (stage)
            {
                case 0: // Coacervado
                    if (childName.StartsWith("OuterDroplet")) { tint = PrimordiaPalette.CoacervatePearl; boost = 0.55f; return; }
                    tint = PrimordiaPalette.ArchaeaTurquoise; boost = 0.95f; return;
                case 1: // Arquea Flagelada
                    if (childName.StartsWith("ArchaeaBody")) { tint = PrimordiaPalette.ArchaeaTurquoise; boost = 0.78f; return; }
                    tint = (idx % 2 == 0) ? PrimordiaPalette.ArchaeaLime : PrimordiaPalette.CoacervatePearl;
                    boost = 0.88f; return;
                case 2: // Eucariota Endosimbiotico
                    if (childName.StartsWith("EukMembrane") || childName.StartsWith("FacetedNucleus"))
                    {
                        tint = PrimordiaPalette.EukaryoteIndigo;
                        boost = childName.StartsWith("FacetedNucleus") ? 0.95f : 0.45f;
                        return;
                    }
                    tint = PrimordiaPalette.EukaryoteGold; boost = 0.95f; return;
                default: // Diatomea Cristalina
                    tint = PrimordiaPalette.DiatomGold; boost = 0.95f; return;
            }
        }

        private void AnimateActiveSpecies(float dt)
        {
            EconomyManager eco = EconomyManager.Instance;
            int stage = _showcaseStageOverride >= 0
                ? _showcaseStageOverride
                : (eco != null ? eco.CurrentTaxonomicStage : 0);
            bool highFlow = eco != null && eco.IsHighFlow;
            float speedFactor = Mathf.Clamp01(CurrentSpeed / 10.0f);
            float turnEnergy = Mathf.Clamp01(Mathf.Abs(_smoothedAngularVel) / 140f);
            float turnBias = Mathf.Clamp(_smoothedAngularVel / 140f, -1f, 1f) * 8f;
            float combinedFactor = Mathf.Clamp01(speedFactor + turnEnergy * 0.45f);
            float t = Time.unscaledTime;

            if (_activeScale >= 3)
            {
                AnimateEra3ArticulatedSpecies(dt, stage, speedFactor, combinedFactor, turnBias, t);
            }
            else if (_activeScale == 1)
            {
                switch (stage)
                {
                    case 0: // Coacervado: pulso respiratorio del nucleo
                        if (coacervateCore != null)
                        {
                            float s = 1.0f + Mathf.Sin(t * (3.2f + combinedFactor * 2.0f)) * 0.12f;
                            coacervateCore.localScale = Vector3.one * (0.48f * s);
                        }
                        break;

                    case 1: // Arquea Flagelada: 6 flagelos largos tipo latigo ondulante (se pliegan y azotan en Dash)
                        if (archaeaFlagella != null)
                        {
                            float fold = IsDashing ? 0.25f : 1.0f;
                            float rate = IsDashing ? 28f : Mathf.Lerp(7.5f, 22f, combinedFactor);
                            float amp = IsDashing ? 48f : Mathf.Lerp(14f, 38f, combinedFactor);
                            for (int i = 0; i < archaeaFlagella.Length; i++)
                            {
                                Transform f = archaeaFlagella[i];
                                if (f == null) continue;
                                float side = (i % 2 == 0) ? -1f : 1f;
                                float spread = side * (6f + (i / 2) * 10f) * fold;
                                float yaw = spread - turnBias * 1.2f + Mathf.Sin(t * rate + i * 0.9f) * amp;
                                f.localRotation = Quaternion.Euler(0f, yaw, 0f);
                            }
                        }
                        break;

                    case 2: // Eucariota Endosimbiotico: nucleo rotando + 5 mitocondrias orbitales
                        if (eukaryoteNucleus != null)
                            eukaryoteNucleus.Rotate(new Vector3(14f, 38f, 10f) * dt, Space.Self);
                        if (eukaryoteMitochondria != null)
                        {
                            for (int i = 0; i < eukaryoteMitochondria.Length; i++)
                            {
                                Transform m = eukaryoteMitochondria[i];
                                if (m == null) continue;
                                float ang = t * (2.2f + i * 0.18f) + (i / 5f) * Mathf.PI * 2f;
                                float r = 0.56f + (i % 2) * 0.14f;
                                float y = Mathf.Sin(ang * 2f + i) * 0.18f;
                                m.localPosition = new Vector3(Mathf.Cos(ang) * r, y, Mathf.Sin(ang) * r);
                                m.LookAt(m.position + new Vector3(-Mathf.Sin(ang), 0f, Mathf.Cos(ang)));
                            }
                        }
                        break;

                    case 3: // Diatomea Cristalina: coraza estrellada girando majestuosamente
                        if (diatomCrystalMesh != null)
                            diatomCrystalMesh.Rotate(Vector3.up, dt * (highFlow ? 58f : 28f), Space.Self);
                        break;
                }
            }
            else
            {
                switch (stage)
                {
                    case 0: // Colonia Volvox: micro-esferas hijas rotando dentro de la esfera colonial
                        if (volvoxSubSpheres != null)
                        {
                            for (int i = 0; i < volvoxSubSpheres.Length; i++)
                            {
                                Transform s = volvoxSubSpheres[i];
                                if (s == null) continue;
                                float ang = t * 1.4f + (i / 8f) * Mathf.PI * 2f;
                                float phi = (i % 3 - 1) * 0.55f + Mathf.Sin(t * 1.1f + i) * 0.25f;
                                float r = 0.46f * Mathf.Cos(phi);
                                s.localPosition = new Vector3(Mathf.Cos(ang) * r, Mathf.Sin(phi) * 0.36f, Mathf.Sin(ang) * r);
                            }
                        }
                        break;

                    case 1: // Medusa Cnidaria: contraccion ritmica de campana + 8 tentaculos sinuosos (plegados en Dash)
                        float contract = Mathf.Sin(t * (IsDashing ? 11f : 3.8f + combinedFactor * 2.8f));
                        if (medusaBell != null)
                        {
                            float bellXZ = IsDashing ? 0.80f + contract * 0.08f : 1f + contract * 0.14f;
                            float bellY = IsDashing ? 1.24f - contract * 0.08f : 1f - contract * 0.16f;
                            medusaBell.localScale = new Vector3(bellXZ, bellY, bellXZ);
                        }
                        if (medusaTentacles != null)
                        {
                            float whipAmp = IsDashing ? 34f : (16f + combinedFactor * 16f);
                            float whipRate = IsDashing ? 14f : (5.2f + combinedFactor * 2.4f);
                            for (int i = 0; i < medusaTentacles.Length; i++)
                            {
                                Transform tent = medusaTentacles[i];
                                if (tent == null) continue;
                                float swayYaw = Mathf.Sin(t * whipRate + i * 0.8f) * whipAmp * (IsDashing ? 0.55f : 1f) - turnBias;
                                float swayPitch = Mathf.Cos(t * 4.1f + i * 0.6f) * 10f - (IsDashing ? 28f : 10f);
                                tent.localRotation = Quaternion.Euler(swayPitch, swayYaw, 0f);
                            }
                        }
                        break;

                    case 2: // Nudibranquio Abisal: 10 cerata laterales bioluminiscentes ondeando (plegados hidrodinamicos en Dash)
                        if (nudibranchCerata != null)
                        {
                            float rate = IsDashing ? 16f : (5.5f + combinedFactor * 4.5f);
                            float swept = IsDashing ? 12f : 32f;
                            for (int i = 0; i < nudibranchCerata.Length; i++)
                            {
                                Transform c = nudibranchCerata[i];
                                if (c == null) continue;
                                float side = (i % 2 == 0) ? 1f : -1f;
                                int pair = i / 2;
                                float flap = Mathf.Sin(t * rate - pair * 0.7f) * (IsDashing ? 26f : 18f);
                                c.localRotation = Quaternion.Euler(IsDashing ? -18f : 14f, side * (swept + flap) - turnBias * 0.6f, side * (-28f + flap * 0.6f));
                            }
                        }
                        break;

                    case 3: // Anomalocaris Primordial: onda viajera por 5 pares de aletas + apendices frontales
                        if (anomalocarisFins != null)
                        {
                            float finRate = IsDashing ? 19f : (7.5f + combinedFactor * 5.8f);
                            float finAmp = IsDashing ? 36f : (24f + turnEnergy * 6f);
                            for (int i = 0; i < anomalocarisFins.Length; i++)
                            {
                                Transform fin = anomalocarisFins[i];
                                if (fin == null) continue;
                                float side = (i % 2 == 0) ? -1f : 1f;
                                int pair = i / 2;
                                float asym = side * turnBias * 0.8f;
                                float flapZ = Mathf.Sin(t * finRate - pair * 0.85f) * finAmp + asym;
                                fin.localRotation = Quaternion.Euler(0f, side * (IsDashing ? 24f : 8f), side * flapZ);
                            }
                        }
                        if (anomalocarisAppendages != null)
                        {
                            float snapMult = _absorbFlashTimer > 0f ? 2.4f : 1.0f;
                            for (int i = 0; i < anomalocarisAppendages.Length; i++)
                            {
                                Transform arm = anomalocarisAppendages[i];
                                if (arm == null) continue;
                                float side = i == 0 ? -1f : 1f;
                                float osc = Mathf.Sin(t * 8f * snapMult + i) * 14f * snapMult;
                                arm.localRotation = Quaternion.Euler(0f, side * ((IsDashing ? 4f : 16f) + osc), 0f);
                            }
                        }
                        break;
                }
            }
        }

        private void AnimateEra3ArticulatedSpecies(float dt, int stage, float speedFactor, float combinedFactor, float turnBias, float t)
        {
            if (!IsLeaping)
                _walkPhase += dt * (2.5f + CurrentSpeed * 1.15f);

            float sinStep = Mathf.Sin(_walkPhase);
            if (!IsLeaping && CurrentSpeed > 0.85f && Mathf.Sign(sinStep) != Mathf.Sign(_prevWalkSin) && Mathf.Abs(sinStep) < 0.75f)
            {
                PrimordiaAudio.Instance?.PlayTerrestrialFootstep(speedFactor);
                if (dashBurstParticles != null)
                    EmitTerrestrialDustPuff(transform.position - transform.forward * 0.22f, Vector3.up - _velocity * 0.08f, 2, 0.20f);
                if (stage >= 3)
                    SpawnSovereignMossFootprint(transform.position);
            }
            _prevWalkSin = sinStep;

            float swingAmp = IsLeaping ? 8f : Mathf.Lerp(5f, 34f, speedFactor);
            float liftAmp = IsLeaping ? 4f : Mathf.Lerp(2f, 18f, speedFactor);

            void AnimateLegSet(Transform[] legs, float baseOutRoll)
            {
                if (legs == null) return;
                for (int i = 0; i < legs.Length; i++)
                {
                    Transform leg = legs[i];
                    if (leg == null) continue;
                    float side = (i % 2 == 0) ? -1f : 1f;
                    int pair = i / 2;
                    float phase = _walkPhase + pair * 1.55f + (side > 0f ? 0f : Mathf.PI);
                    float strideYaw = Mathf.Sin(phase) * swingAmp;
                    float liftRoll = Mathf.Max(0f, Mathf.Cos(phase)) * liftAmp;
                    leg.localRotation = Quaternion.Euler(0f, side * (10f + strideYaw), side * (baseOutRoll - liftRoll));
                }
            }

            switch (stage)
            {
                case 0:
                    AnimateLegSet(amphipodLegs, 8f);
                    break;
                case 1:
                    AnimateLegSet(isopodLegs, 6f);
                    break;
                case 2:
                    AnimateLegSet(salamanderLegs, 10f);
                    if (salamanderTail != null)
                    {
                        float tailYaw = Mathf.Sin(_walkPhase * 0.85f) * (12f + 16f * combinedFactor) - turnBias * 1.4f;
                        salamanderTail.localRotation = Quaternion.Euler(0f, tailYaw, 0f);
                    }
                    break;
                default:
                    AnimateLegSet(sovereignLegs, 12f);
                    if (sovereignTail != null)
                    {
                        float tailYaw = Mathf.Sin(_walkPhase * 0.85f) * (14f + 18f * combinedFactor) - turnBias * 1.5f;
                        sovereignTail.localRotation = Quaternion.Euler(0f, tailYaw, 0f);
                    }
                    if (sovereignCrest != null)
                    {
                        float s = 1f + Mathf.Sin(t * 4.5f) * 0.08f;
                        sovereignCrest.localScale = Vector3.one * s;
                    }
                    break;
            }

            if (!IsLeaping && CurrentSpeed > 1.8f && dashBurstParticles != null)
            {
                _stepDustTimer -= dt;
                if (_stepDustTimer <= 0f)
                {
                    _stepDustTimer = Mathf.Lerp(0.24f, 0.11f, speedFactor);
                    var ep = new ParticleSystem.EmitParams
                    {
                        position = transform.position + Vector3.up * 0.12f - transform.forward * 0.35f,
                        velocity = Vector3.up * 0.85f - _velocity * 0.18f + Random.insideUnitSphere * 0.35f,
                        startSize = 0.22f,
                        startLifetime = 0.38f,
                        startColor = stage >= 3 ? PrimordiaPalette.MycelialVein : PrimordiaPalette.Hex("#A8A29E", 0.72f)
                    };
                    dashBurstParticles.Emit(ep, 2);
                }

                if (stage >= 3)
                {
                    _mossFootprintTimer -= dt;
                    if (_mossFootprintTimer <= 0f)
                    {
                        _mossFootprintTimer = 0.34f;
                        SpawnSovereignMossFootprint(transform.position);
                    }
                }
            }
        }

        private void SpawnSovereignMossFootprint(Vector3 worldPos)
        {
            if (_mossFootprintRoot == null)
            {
                var r = new GameObject("SovereignMossFootprints");
                _mossFootprintRoot = r.transform;
                Material mat = playerBaseHaloRenderer != null ? playerBaseHaloRenderer.sharedMaterial : null;
                Mesh disc = leapGroundShadowTf != null && leapGroundShadowTf.TryGetComponent<MeshFilter>(out var mf)
                    ? mf.sharedMesh
                    : ProceduralMeshFactory.CreateDiscMesh(1f, 24);
                for (int i = 0; i < 10; i++)
                {
                    var fp = new GameObject($"MossStep_{i}");
                    fp.transform.SetParent(_mossFootprintRoot, false);
                    fp.AddComponent<MeshFilter>().sharedMesh = disc;
                    var mr = fp.AddComponent<MeshRenderer>();
                    if (mat != null) mr.sharedMaterial = mat;
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                    fp.SetActive(false);
                    _mossFootprints.Add((fp.transform, mr, 0f));
                }
            }

            int bestIdx = 0;
            float lowestLife = float.MaxValue;
            for (int i = 0; i < _mossFootprints.Count; i++)
            {
                if (_mossFootprints[i].life <= 0f) { bestIdx = i; break; }
                if (_mossFootprints[i].life < lowestLife) { lowestLife = _mossFootprints[i].life; bestIdx = i; }
            }

            var item = _mossFootprints[bestIdx];
            item.tf.position = new Vector3(worldPos.x, GroundYAt(worldPos) + 0.04f, worldPos.z);
            item.tf.localScale = new Vector3(1.55f, 1f, 1.55f);
            item.tf.gameObject.SetActive(true);
            item.life = 2.8f;
            _mossFootprints[bestIdx] = item;
        }

        private void UpdateSovereignMossFootprints(float dt)
        {
            for (int i = 0; i < _mossFootprints.Count; i++)
            {
                var item = _mossFootprints[i];
                if (item.life <= 0f) continue;
                item.life -= dt;
                if (item.life <= 0f)
                {
                    item.tf.gameObject.SetActive(false);
                    item.life = 0f;
                }
                else if (item.mr != null && _footprintMpb != null)
                {
                    Color col = Color.Lerp(PrimordiaPalette.SovereignMoss, PrimordiaPalette.MycelialVein, 0.55f);
                    col.a = Mathf.Clamp01(item.life / 2.8f) * 0.55f;
                    _footprintMpb.SetColor("_BaseColor", col);
                    item.mr.SetPropertyBlock(_footprintMpb);
                }
                _mossFootprints[i] = item;
            }
        }

        private void UpdateAbsorptionAuraVisual()
        {
            if (absorptionAuraTransform == null) return;

            EconomyManager eco = EconomyManager.Instance;
            float radius = eco != null ? eco.AbsorptionRadius : 2.4f;
            float auraY = _activeScale >= 3
                ? (IsLeaping ? GroundYAt(transform.position) + 0.05f : transform.position.y + 0.03f)
                : (_activeScale == 2 ? 0.24f : 0.12f);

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
                if (_activeScale >= 3)
                {
                    float absPulse = _absorbFlashTimer > 0f ? Mathf.Clamp01(_absorbFlashTimer / 0.35f) : 0f;
                    Color auraCol = Color.Lerp(PrimordiaPalette.Hex("#6B8E23"), PrimordiaPalette.Hex("#F59E0B"), 0.35f + absPulse * 0.55f);
                    _auraMpb.SetColor("_BaseColor", auraCol);
                    _auraMpb.SetFloat("_AlphaScale", Mathf.Lerp(0.22f, 0.62f, Mathf.Max(absPulse, flowBoost * 0.35f)));
                }
                else
                {
                    _auraMpb.SetColor("_BaseColor", PrimordiaPalette.S1BioCyan);
                    _auraMpb.SetFloat("_AlphaScale", 1.0f);
                }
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
