using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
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
        private ParticleSystem _e3MotionLinesPs;
        private Material _e3MotionLineMat;
        private float _e3MotionLinesTimer;
        public int Era3MotionLinesMaxParticlesDebug => _e3MotionLinesPs != null ? _e3MotionLinesPs.main.maxParticles : 0;
        public bool IsEra3MotionLinesActiveDebug => _e3MotionLinesPs != null && _e3MotionLinesPs.particleCount > 0;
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
        private float _activeLeapDuration = 0.62f;
        private float _activeLeapPeakHeight = 3.20f;
        private float _activeLeapAirControl = 4.2f;
        private float _leapCooldownRemaining;
        private float _leapActiveTimer;
        private Vector3 _leapStartXZ;
        private Vector3 _leapEndXZ;

        public static float GetLeapPeakHeightForLevel(int level)
        {
            int lvl = Mathf.Clamp(level, 1, EconomyManager.MaxAbilityLevel);
            return lvl switch
            {
                1 => 3.20f,
                2 => 4.25f,
                3 => 5.35f,
                4 => 7.90f,
                5 => 8.95f,
                _ => 8.95f + (lvl - 5) * 0.30f
            };
        }

        public static float GetLeapDurationForLevel(int level)
        {
            int lvl = Mathf.Clamp(level, 1, EconomyManager.MaxAbilityLevel);
            if (lvl <= 5)
                return Mathf.Lerp(0.62f, 0.84f, (lvl - 1) / 4f);
            return Mathf.Lerp(0.84f, 0.92f, (lvl - 5) / 5f);
        }

        public static float GetLeapAirControlForLevel(int level)
        {
            int lvl = Mathf.Clamp(level, 1, EconomyManager.MaxAbilityLevel);
            if (lvl <= 5)
                return Mathf.Lerp(4.2f, 6.4f, (lvl - 1) / 4f);
            return Mathf.Lerp(6.4f, 7.2f, (lvl - 5) / 5f);
        }

        public float CurrentLeapPeakHeightForLevel
        {
            get
            {
                float h = GetLeapPeakHeightForLevel(LeapLevel);
                EconomyManager eco = EconomyManager.Instance;
                if (eco != null)
                {
                    if (eco.Era2Mastery100) h += 0.8f;
                    if (eco.ApexFlightUnlocked) h += 1.8f;
                }
                return h;
            }
        }
        private bool _isPerchedOnCap;
        private float _perchedCapY;
        private float _prevWalkSin;

        private bool _era3PbrFormsInstalled;
        private readonly bool[] _era3FormIsPbr = new bool[4];
        private readonly ProceduralRigLocomotion[] _era3PbrLocomotions = new ProceduralRigLocomotion[4];
        private bool _era12FallbacksCached;
        private Transform _coacervateMembraneTf;
        private Transform _eukaryoteMembraneTf;
        private Transform _diatomSecondaryTf;
        private Transform _volvoxOuterTf;
        private Transform _nudibranchBodyTf;
        private Transform[] _anomalocarisBodyParts;

        public bool IsEra3FormPbr(int stage) => stage >= 0 && stage < _era3FormIsPbr.Length && _era3FormIsPbr[stage];
        public ProceduralRigLocomotion GetEra3PbrLocomotion(int stage) => (stage >= 0 && stage < _era3PbrLocomotions.Length) ? _era3PbrLocomotions[stage] : null;
        public bool IsCuticleShellActiveDebug => cuticleShellRenderer != null && cuticleShellRenderer.gameObject.activeInHierarchy;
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

        private sealed class VenomCloudInstance
        {
            public bool active;
            public Vector3 center;
            public float targetRadius;
            public float duration;
            public float elapsed;
            public float tickTimer;
            public float emitTimer;
            public GameObject rootGo;
            public Transform rootTf;
            public MeshFilter mistFilterA;
            public MeshFilter mistFilterB;
            public MeshRenderer mistMrA;
            public MeshRenderer mistMrB;
            public Mesh mistMeshA;
            public Mesh mistMeshB;
            public Material mistMatA;
            public Material mistMatB;
        }

        private readonly List<VenomCloudInstance> _venomClouds = new List<VenomCloudInstance>(2);
        private Transform _venomCloudRoot;
        private ParticleSystem _venomSprayParticles;
        private ParticleSystem _venomSmokeParticles;
        private Material _venomParticleMat;
        private Material _venomSmokeMat;
        private Texture2D _venomCloudTex;
        private Texture2D _venomSmokeTex;
        private float _lethalExposureTimer;
        private float _lethalWarnAudioTimer;
        private float _lethalDamageParticleTimer;
        private float _dashKnockbackGraceTimer;
        private float _prevFacingYaw;
        private float _smoothedAngularVel;
        private float _currentBankRoll;
        private float _currentPitch;
        private float _actualHorizontalSpeedXZ;
        private float _actualForwardSpeedXZ;
        private Transform _era3ContactShadowTf;
        private MeshRenderer _era3ContactShadowMr;
        private Material _era3ContactShadowMat;
        private Texture2D _era3ContactShadowTex;
        private MaterialPropertyBlock _era3ShadowMpb;
        private float _smoothedBodyScale = 1f;
        private float _smoothedSquashXY = 1f;
        private float _smoothedSquashZ = 1f;
        private float _smoothedForwardSurge;

        private MaterialPropertyBlock _auraMpb;
        private MaterialPropertyBlock _cuticleMpb;
        private MaterialPropertyBlock _accentMpb;
        private MaterialPropertyBlock _branchEmissionMpb;
        private EvolutionBranch _lastAppliedBranch = (EvolutionBranch)(-1);
        private bool _lastAppliedHasSeal;
        public Color LastAppliedEra3BranchEmissionDebug { get; private set; }

        // Eco somático y espiral de ADN al asimilar una mutación permanente
        private float _dnaEchoTimer;
        private Color _dnaEchoColor = Color.white;
        private ParticleSystem _dnaEchoParticles;
        private Material _dnaEchoMat;
        public bool IsDnaEchoActiveDebug => _dnaEchoTimer > 0f;
        public int DnaEchoParticleCountDebug => _dnaEchoParticles != null ? _dnaEchoParticles.particleCount : 0;

        private sealed class CorrosivePocket
        {
            public bool active;
            public Vector3 pos;
            public float life;
            public float maxLife;
            public float tickTimer;
            public float radius;
            public GameObject go;
            public Material mat;
        }
        private readonly List<CorrosivePocket> _corrosivePockets = new List<CorrosivePocket>(6);
        private Transform _corrosivePocketRoot;
        private readonly Queue<float> _pendingCorrosiveDropTimers = new Queue<float>(4);
        private float _corrosiveDropElapsed;
        public int ActiveCorrosivePocketCountDebug
        {
            get
            {
                int c = 0;
                for (int i = 0; i < _corrosivePockets.Count; i++)
                    if (_corrosivePockets[i].active) c++;
                return c;
            }
        }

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
        public bool IsDashKnockbackActive => (IsDashing || _dashKnockbackGraceTimer > 0f) && DashLevel >= 4;
        public float DashKnockbackStrength => IsDashKnockbackActive ? Mathf.Lerp(14f, 22f, Mathf.Clamp01((DashLevel - 4) / 1f)) : 0f;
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
        public bool IsVenomCloudMode => _activeScale >= 3;
        public bool IsLeapUnlocked => _activeScale >= 3;
        public int ActiveVenomCloudCount { get; private set; }
        public float LastVenomCloudRadius { get; private set; }
        public float LastVenomCloudDuration { get; private set; }
        public float ActiveVenomCloudRemaining { get; private set; }
        public int VenomSmokeParticleCountDebug => _venomSmokeParticles != null ? _venomSmokeParticles.particleCount : 0;
        public bool VenomCloudGroundDiscsEnabledDebug
        {
            get
            {
                for (int i = 0; i < _venomClouds.Count; i++)
                {
                    if ((_venomClouds[i].mistMrA != null && _venomClouds[i].mistMrA.enabled)
                        || (_venomClouds[i].mistMrB != null && _venomClouds[i].mistMrB.enabled))
                        return true;
                }
                return false;
            }
        }
        private bool _trailsSuppressed;
        public bool AreTrailsEmittingDebug => (liquidTrail != null && liquidTrail.enabled && liquidTrail.emitting) || (outerLiquidTrail != null && outerLiquidTrail.enabled && outerLiquidTrail.emitting);

        public void SetTrailsSuppressed(bool suppressed)
        {
            _trailsSuppressed = suppressed;
            if (suppressed)
            {
                if (liquidTrail != null) { liquidTrail.emitting = false; liquidTrail.Clear(); }
                if (outerLiquidTrail != null) { outerLiquidTrail.emitting = false; outerLiquidTrail.Clear(); }
                if (_e3MotionLinesPs != null)
                {
                    _e3MotionLinesPs.Clear();
                }
            }
        }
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
            _branchEmissionMpb = new MaterialPropertyBlock();
            _haloMpb = new MaterialPropertyBlock();
            _prowMpb = new MaterialPropertyBlock();
            _dashArcMpb = new MaterialPropertyBlock();
            _vortexArcMpb = new MaterialPropertyBlock();
            _leapArcMpb = new MaterialPropertyBlock();
            _leapShadowMpb = new MaterialPropertyBlock();
            _footprintMpb = new MaterialPropertyBlock();
            CacheEra1And2FormFallbacks();
            EnsureEra3PbrFormsInstalled();
        }

        private void CacheEra1And2FormFallbacks()
        {
            if (_era12FallbacksCached) return;
            _era12FallbacksCached = true;

            if (era1Forms != null)
            {
                if (era1Forms.Length > 0 && era1Forms[0] != null)
                {
                    for (int i = 0; i < era1Forms[0].childCount; i++)
                    {
                        Transform c = era1Forms[0].GetChild(i);
                        if (c != coacervateCore) { _coacervateMembraneTf = c; break; }
                    }
                }
                if (era1Forms.Length > 2 && era1Forms[2] != null)
                {
                    for (int i = 0; i < era1Forms[2].childCount; i++)
                    {
                        Transform c = era1Forms[2].GetChild(i);
                        if (c != eukaryoteNucleus && (eukaryoteMitochondria == null || System.Array.IndexOf(eukaryoteMitochondria, c) < 0))
                        {
                            _eukaryoteMembraneTf = c;
                            break;
                        }
                    }
                }
                if (era1Forms.Length > 3 && era1Forms[3] != null)
                {
                    for (int i = 0; i < era1Forms[3].childCount; i++)
                    {
                        Transform c = era1Forms[3].GetChild(i);
                        if (diatomCrystalMesh == null) diatomCrystalMesh = c;
                        else if (c != diatomCrystalMesh && _diatomSecondaryTf == null) _diatomSecondaryTf = c;
                    }
                }
            }

            if (era2Forms != null)
            {
                if (era2Forms.Length > 0 && era2Forms[0] != null)
                {
                    for (int i = 0; i < era2Forms[0].childCount; i++)
                    {
                        Transform c = era2Forms[0].GetChild(i);
                        if (volvoxSubSpheres == null || System.Array.IndexOf(volvoxSubSpheres, c) < 0)
                        {
                            _volvoxOuterTf = c;
                            break;
                        }
                    }
                    if (_volvoxOuterTf == null) _volvoxOuterTf = era2Forms[0];
                }
                if (era2Forms.Length > 2 && era2Forms[2] != null)
                {
                    bool cerataIncomplete = nudibranchCerata == null || nudibranchCerata.Length == 0;
                    if (!cerataIncomplete)
                    {
                        for (int ci = 0; ci < nudibranchCerata.Length; ci++)
                            if (nudibranchCerata[ci] == null) { cerataIncomplete = true; break; }
                    }
                    if (cerataIncomplete)
                    {
                        var foundCerata = new List<Transform>(10);
                        for (int i = 0; i < era2Forms[2].childCount; i++)
                        {
                            Transform c = era2Forms[2].GetChild(i);
                            if (c != null && c.name.StartsWith("Cerata_"))
                                foundCerata.Add(c);
                        }
                        if (foundCerata.Count > 0)
                            nudibranchCerata = foundCerata.ToArray();
                    }

                    for (int i = 0; i < era2Forms[2].childCount; i++)
                    {
                        Transform c = era2Forms[2].GetChild(i);
                        if (nudibranchCerata == null || System.Array.IndexOf(nudibranchCerata, c) < 0)
                        {
                            _nudibranchBodyTf = c;
                            break;
                        }
                    }
                }
                if (era2Forms.Length > 3 && era2Forms[3] != null)
                {
                    var bodyParts = new List<Transform>(4);
                    for (int i = 0; i < era2Forms[3].childCount; i++)
                    {
                        Transform c = era2Forms[3].GetChild(i);
                        bool isFin = anomalocarisFins != null && System.Array.IndexOf(anomalocarisFins, c) >= 0;
                        bool isApp = anomalocarisAppendages != null && System.Array.IndexOf(anomalocarisAppendages, c) >= 0;
                        if (!isFin && !isApp)
                            bodyParts.Add(c);
                    }
                    _anomalocarisBodyParts = bodyParts.ToArray();
                }
            }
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
                EconomyManager.Instance.GenomeUpdated -= OnGenomeUpdatedForVisuals;
                EconomyManager.Instance.GenomeUpdated += OnGenomeUpdatedForVisuals;
            }
        }

        private void OnDisable()
        {
            if (EconomyManager.Instance != null)
            {
                EconomyManager.Instance.TaxonomicFormUnlocked -= OnTaxonomicFormUnlocked;
                EconomyManager.Instance.GenomeUpdated -= OnGenomeUpdatedForVisuals;
            }
        }

        private void OnGenomeUpdatedForVisuals()
        {
            _lastAppliedBranch = (EvolutionBranch)(-1);
            int stage = _showcaseStageOverride >= 0
                ? _showcaseStageOverride
                : (EconomyManager.Instance != null ? EconomyManager.Instance.CurrentTaxonomicStage : 0);
            ApplyActiveFormRuntimeTints(stage);
        }

        private void OnDestroy()
        {
            for (int i = 0; i < _venomClouds.Count; i++)
            {
                VenomCloudInstance c = _venomClouds[i];
                if (c.mistMeshA != null) Destroy(c.mistMeshA);
                if (c.mistMeshB != null) Destroy(c.mistMeshB);
                if (c.mistMatA != null) Destroy(c.mistMatA);
                if (c.mistMatB != null) Destroy(c.mistMatB);
            }
            for (int i = 0; i < _corrosivePockets.Count; i++)
            {
                if (_corrosivePockets[i].mat != null) Destroy(_corrosivePockets[i].mat);
            }
            if (_dnaEchoMat != null) Destroy(_dnaEchoMat);
            if (_venomParticleMat != null) Destroy(_venomParticleMat);
            if (_venomSmokeMat != null) Destroy(_venomSmokeMat);
            if (_venomCloudTex != null) Destroy(_venomCloudTex);
            if (_venomSmokeTex != null) Destroy(_venomSmokeTex);
            if (_era3ContactShadowMat != null) Destroy(_era3ContactShadowMat);
            if (_era3ContactShadowTex != null) Destroy(_era3ContactShadowTex);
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
            if (_activeScale > 1)
                _tutorialBoundsRadius = 0f;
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
            _dashCooldownRemaining = 0f;
            _pulseCooldownRemaining = 0f;
            _dashReboundTimer = 0f;
            _dashKnockbackGraceTimer = 0f;
            _leapActiveTimer = 0f;
            _leapCooldownRemaining = 0f;
            _isPerchedOnCap = false;
            _perchedCapY = 0f;
            _prevWalkSin = 0f;
            _actualHorizontalSpeedXZ = 0f;
            _actualForwardSpeedXZ = 0f;
            _skidCooldown = 0f;
            CurrentLeapHeightOffset = 0f;
            if (leapGroundShadowTf != null) leapGroundShadowTf.gameObject.SetActive(false);
            if (_era3ContactShadowTf != null) _era3ContactShadowTf.gameObject.SetActive(_activeScale >= 3);
            for (int f = 0; f < _mossFootprints.Count; f++)
                if (_mossFootprints[f].tf != null) _mossFootprints[f].tf.gameObject.SetActive(false);
            DeactivateAllVenomClouds();
            ClearAllCorrosivePockets();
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
                EconomyManager.Instance.GenomeUpdated -= OnGenomeUpdatedForVisuals;
                EconomyManager.Instance.GenomeUpdated += OnGenomeUpdatedForVisuals;
            }
            _lastAppliedBranch = (EvolutionBranch)(-1);

            if (_activeScale >= 3)
                EnsureEra3PbrFormsInstalled();

            ApplyProgressiveMorphology(0.05f);
            UpdateAbsorptionAuraVisual();
        }

        public void EnsureEra3PbrFormsInstalled()
        {
            if (_era3PbrFormsInstalled) return;
            Era3AssetRegistry reg = Era3AssetRegistry.Load();
            if (reg == null) return;

            _era3PbrFormsInstalled = true;
            InstallEra3PbrForm(0, reg.charJumpingAmphipod, 1.56f, ProceduralRigLocomotion.LocomotionStyle.Isopod);
            InstallEra3PbrForm(1, reg.charArmoredIsopod, 1.56f, ProceduralRigLocomotion.LocomotionStyle.Isopod);
            InstallEra3PbrForm(2, reg.charFungalSalamander, 1.72f, ProceduralRigLocomotion.LocomotionStyle.Quadruped);
            InstallEra3PbrForm(3, reg.charSovereign, 2.15f, ProceduralRigLocomotion.LocomotionStyle.Quadruped);
        }

        private void InstallEra3PbrForm(
            int stage,
            GameObject prefab,
            float targetLengthZ,
            ProceduralRigLocomotion.LocomotionStyle locoStyle)
        {
            if (prefab == null || era3Forms == null || stage < 0 || stage >= era3Forms.Length) return;
            Transform formRoot = era3Forms[stage];
            if (formRoot == null) return;

            for (int i = 0; i < formRoot.childCount; i++)
                formRoot.GetChild(i).gameObject.SetActive(false);

            formRoot.localPosition = Vector3.zero;
            formRoot.localRotation = Quaternion.identity;
            formRoot.localScale = Vector3.one;

            GameObject pbrGo = Instantiate(prefab, formRoot);
            pbrGo.name = "PbrModel";
            pbrGo.transform.localPosition = Vector3.zero;
            pbrGo.transform.localRotation = Quaternion.identity;
            pbrGo.transform.localScale = Vector3.one;

            Collider[] cols = pbrGo.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++)
            {
                if (cols[i] != null) Destroy(cols[i]);
            }

            float lengthZ = MeasurePrefabLengthZ(pbrGo);
            float calibratedScale = targetLengthZ / Mathf.Max(0.25f, lengthZ);
            pbrGo.transform.localScale = Vector3.one * calibratedScale;

            Renderer[] rends = pbrGo.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < rends.Length; i++)
            {
                if (rends[i] == null) continue;
                rends[i].shadowCastingMode = ShadowCastingMode.On;
                rends[i].receiveShadows = true;
                if (rends[i] is SkinnedMeshRenderer smr)
                {
                    Bounds padded = smr.localBounds;
                    padded.Expand(Mathf.Max(0.45f, padded.size.magnitude * 0.45f));
                    smr.localBounds = padded;
                    smr.updateWhenOffscreen = false;
                }
            }

            ProceduralRigLocomotion loco = pbrGo.GetComponent<ProceduralRigLocomotion>();
            if (loco == null) loco = pbrGo.AddComponent<ProceduralRigLocomotion>();
            loco.ConfigureStyle(locoStyle);
            loco.EnsureInitialized();
            loco.OnFootPlant -= OnEra3PlayerFootPlant;
            loco.OnFootPlant += OnEra3PlayerFootPlant;

            _era3FormIsPbr[stage] = true;
            _era3PbrLocomotions[stage] = loco;
        }

        private void OnEra3PlayerFootPlant(Vector3 footPos, int legIdx)
        {
            if (_activeScale < 3 || IsLeaping || IsRespawning) return;
            Scale3MycorrhizalRig.Instance?.EmitFootstepDust(footPos, heavy: false);
            PrimordiaAudio.Instance?.PlayTerrestrialFootstep(Mathf.Clamp01(_actualForwardSpeedXZ / 8.0f));
            if (EconomyManager.Instance != null && EconomyManager.Instance.CurrentTaxonomicStage >= 3)
                SpawnSovereignMossFootprint(footPos);
        }

        public ProceduralRigLocomotion GetActiveEra3PbrLocomotion()
        {
            if (_activeScale < 3) return null;
            int stage = _showcaseStageOverride >= 0
                ? _showcaseStageOverride
                : (EconomyManager.Instance != null ? EconomyManager.Instance.CurrentTaxonomicStage : 0);
            if (stage >= 0 && stage < _era3PbrLocomotions.Length && _era3FormIsPbr[stage])
                return _era3PbrLocomotions[stage];
            return null;
        }

        private static float MeasurePrefabLengthZ(GameObject root)
        {
            Renderer[] rends = root.GetComponentsInChildren<Renderer>(true);
            if (rends == null || rends.Length == 0) return 1f;
            Bounds b = default;
            bool has = false;
            for (int i = 0; i < rends.Length; i++)
            {
                if (rends[i] == null) continue;
                if (rends[i] is SkinnedMeshRenderer smr && smr.sharedMesh != null)
                {
                    Mesh baked = new Mesh();
                    smr.BakeMesh(baked, true);
                    Vector3[] verts = baked.vertices;
                    Matrix4x4 trs = Matrix4x4.TRS(smr.transform.position - root.transform.position, smr.transform.rotation, Vector3.one);
                    for (int v = 0; v < verts.Length; v++)
                    {
                        Vector3 p = trs.MultiplyPoint3x4(verts[v]);
                        if (!has) { b = new Bounds(p, Vector3.zero); has = true; }
                        else b.Encapsulate(p);
                    }
                    DestroyImmediate(baked);
                }
                else
                {
                    Bounds rb = rends[i].bounds;
                    rb.center -= root.transform.position;
                    if (!has) { b = rb; has = true; }
                    else b.Encapsulate(rb);
                }
            }
            return has ? Mathf.Max(0.25f, b.size.z) : 1f;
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
            if (_activeScale >= 3)
                GetActiveEra3PbrLocomotion()?.TriggerEatBite();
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
            UpdateVenomClouds(dt);
            UpdateCorrosivePockets(dt);
            if (_dnaEchoTimer > 0f)
            {
                _dnaEchoTimer = Mathf.Max(0f, _dnaEchoTimer - dt);
                int echoStage = _showcaseStageOverride >= 0
                    ? _showcaseStageOverride
                    : (EconomyManager.Instance != null ? EconomyManager.Instance.CurrentTaxonomicStage : 0);
                ApplyActiveFormRuntimeTints(echoStage);
            }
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
                float leapDur = Mathf.Max(0.10f, _activeLeapDuration);
                float leapPeak = Mathf.Max(1.0f, _activeLeapPeakHeight);
                float u = 1f - Mathf.Clamp01(_leapActiveTimer / leapDur);

                // Control aereo tactico escalado por nivel durante el salto [E]
                if (desiredDir.sqrMagnitude > 0.01f)
                {
                    _leapEndXZ += desiredDir * (_activeLeapAirControl * dt);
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
                float h = 4.0f * leapPeak * u * (1f - u);
                CurrentLeapHeightOffset = h;
                pos.y = baseGroundY + h;

                float dCenter = new Vector2(pos.x, pos.z).magnitude;
                IsInToxicZone = dCenter > zone2R;
                IsInLethalZone = dCenter > lethalRadius;
                CurrentSpeed = Vector3.Distance(_leapStartXZ, _leapEndXZ) / leapDur;
                _actualHorizontalSpeedXZ = 0f;
                _actualForwardSpeedXZ = 0f;
                float vy = 4.0f * leapPeak * (1f - 2f * u) / leapDur;
                GetActiveEra3PbrLocomotion()?.SetAirborneVerticalVelocity(vy);
                UpdateEra3ContactShadow(pos, h);

                if (leapGroundShadowTf != null)
                {
                    if (!leapGroundShadowTf.gameObject.activeSelf) leapGroundShadowTf.gameObject.SetActive(true);
                    Vector3 markerXZ = Vector3.Lerp(pos, _leapEndXZ, 0.35f);
                    float markerGroundY = GroundYAt(markerXZ);
                    leapGroundShadowTf.position = new Vector3(markerXZ.x, markerGroundY + 0.06f, markerXZ.z);
                    float s = Mathf.Lerp(1.65f, 0.92f, Mathf.Clamp01(h / leapPeak));
                    leapGroundShadowTf.localScale = new Vector3(s, 1f, s);
                    if (leapGroundShadowMr != null && _leapShadowMpb != null)
                    {
                        Color shadowCol = Color.Lerp(new Color(0.02f, 0.04f, 0.03f, 0.58f), new Color(0.68f, 0.52f, 0.16f, 0.42f), u * 0.45f);
                        shadowCol.a = Mathf.Lerp(0.60f, 0.28f, Mathf.Clamp01(h / leapPeak));
                        _leapShadowMpb.SetColor("_BaseColor", shadowCol);
                        leapGroundShadowMr.SetPropertyBlock(_leapShadowMpb);
                    }
                }

                Vector3 leapFwd = _leapEndXZ - _leapStartXZ;
                leapFwd.y = 0f;
                if (leapFwd.sqrMagnitude > 0.001f)
                    transform.rotation = Quaternion.LookRotation(leapFwd.normalized, Vector3.up);

                transform.position = pos;
                bool isPbrNow = IsEra3FormPbr(_showcaseStageOverride >= 0 ? _showcaseStageOverride : (eco != null ? eco.CurrentTaxonomicStage : 0));
                _currentPitch = isPbrNow ? 0f : Mathf.Lerp(-26f, 20f, u);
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

            Vector3 preMovePos = transform.position;
            Vector3 nextPos = preMovePos + (_velocity + _knockbackVelocity) * dt;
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
            float movedDx = nextPos.x - preMovePos.x;
            float movedDz = nextPos.z - preMovePos.z;
            _actualHorizontalSpeedXZ = dt > 0.0001f ? Mathf.Sqrt(movedDx * movedDx + movedDz * movedDz) / dt : 0f;

            if (_velocity.sqrMagnitude > 0.08f)
            {
                Quaternion targetRot = Quaternion.LookRotation(_velocity.normalized, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, 1f - Mathf.Exp((_activeScale >= 3 ? -18f : -11f) * dt));
            }

            Vector3 fwdXZ = new Vector3(transform.forward.x, 0f, transform.forward.z);
            if (fwdXZ.sqrMagnitude > 0.0001f) fwdXZ.Normalize();
            float rawFwd = dt > 0.0001f ? (movedDx * fwdXZ.x + movedDz * fwdXZ.z) / dt : 0f;
            _actualForwardSpeedXZ = Mathf.Max(0f, rawFwd);

            float curYaw = transform.eulerAngles.y;
            float yawRate = Mathf.DeltaAngle(_prevFacingYaw, curYaw) / Mathf.Max(0.004f, dt);
            _prevFacingYaw = curYaw;
            _smoothedAngularVel = Mathf.Lerp(_smoothedAngularVel, yawRate, 1f - Mathf.Exp(-9f * dt));

            float speedNorm = Mathf.Clamp01(CurrentSpeed / 9.5f);
            float idleWeight = 1f - Mathf.Clamp01(CurrentSpeed / 1.2f);
            float idleRoll = Mathf.Sin(Time.time * 2.1f) * (_activeScale >= 3 ? 1.0f : 3.8f) * idleWeight;
            float idlePitch = Mathf.Cos(Time.time * 1.7f) * (_activeScale >= 3 ? 1.0f : 2.2f) * idleWeight;
            int currentStage = EconomyManager.Instance != null ? EconomyManager.Instance.CurrentTaxonomicStage : 0;
            bool isEra3Pbr = _activeScale >= 3 && IsEra3FormPbr(_showcaseStageOverride >= 0 ? _showcaseStageOverride : currentStage);
            float stepRock = _activeScale >= 3 ? Mathf.Sin(_walkPhase) * (isEra3Pbr ? 0.6f : 3.8f) * speedNorm : 0f;

            float slopePitch = 0f;
            float slopeRoll = 0f;
            if (_activeScale >= 3 && !_isPerchedOnCap)
            {
                Vector3 gNorm = TerrainRelief.SampleNormal(nextPos.x, nextPos.z);
                slopePitch = Mathf.Clamp(-Vector3.Dot(gNorm, transform.forward) * 42f, -14f, 14f);
                slopeRoll = Mathf.Clamp(-Vector3.Dot(gNorm, transform.right) * 42f, -12f, 12f);
            }

            float curveBank = isEra3Pbr
                ? Mathf.Clamp(-_smoothedAngularVel * 0.065f * (0.2f + 0.8f * speedNorm), -10f, 10f)
                : Mathf.Clamp(-_smoothedAngularVel * 0.11f * (0.25f + 0.75f * speedNorm), -22f, 22f);
            float targetRoll = curveBank + (isEra3Pbr ? 0f : idleRoll) + stepRock + slopeRoll;
            float targetPitch = (isEra3Pbr ? 0f : (IsDashing ? 7.5f : Mathf.Clamp(speedNorm * 4.5f, 0f, 5.5f)) + idlePitch) + slopePitch;
            _currentBankRoll = Mathf.Lerp(_currentBankRoll, targetRoll, 1f - Mathf.Exp(-9.5f * dt));
            _currentPitch = Mathf.Lerp(_currentPitch, targetPitch, 1f - Mathf.Exp(-9.5f * dt));
            if (visualRoot != null)
                visualRoot.localRotation = Quaternion.Euler(_currentPitch, 0f, _currentBankRoll);

            if (_activeScale >= 3)
                UpdateEra3ContactShadow(nextPos, _isPerchedOnCap ? Mathf.Max(0f, nextPos.y - groundY) : 0f);
            else if (_era3ContactShadowTf != null && _era3ContactShadowTf.gameObject.activeSelf)
                _era3ContactShadowTf.gameObject.SetActive(false);
        }

        private void UpdateEra3ContactShadow(Vector3 worldPos, float heightAboveGround)
        {
            if (_era3ContactShadowTf == null)
            {
                var go = new GameObject("Era3PlayerContactShadow");
                go.transform.SetParent(transform.parent, false);
                Mesh disc = CreateSoftDiscMesh(24);
                go.AddComponent<MeshFilter>().sharedMesh = disc;
                _era3ContactShadowMr = go.AddComponent<MeshRenderer>();
                _era3ContactShadowMr.shadowCastingMode = ShadowCastingMode.Off;
                _era3ContactShadowMr.receiveShadows = false;
                _era3ShadowMpb = new MaterialPropertyBlock();

                _era3ContactShadowTex = CreateSoftContactShadowTexture(64);
                Shader sh = Shader.Find("Universal Render Pipeline/Unlit");
                if (sh != null)
                {
                    _era3ContactShadowMat = new Material(sh);
                    _era3ContactShadowMat.SetTexture("_BaseMap", _era3ContactShadowTex);
                    _era3ContactShadowMat.SetColor("_BaseColor", new Color(0.02f, 0.03f, 0.02f, 0.56f));
                    _era3ContactShadowMat.SetFloat("_Surface", 1f);
                    _era3ContactShadowMat.SetOverrideTag("RenderType", "Transparent");
                    _era3ContactShadowMat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                    _era3ContactShadowMat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                    _era3ContactShadowMat.SetInt("_ZWrite", 0);
                    _era3ContactShadowMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    _era3ContactShadowMat.renderQueue = 2990;
                    _era3ContactShadowMr.sharedMaterial = _era3ContactShadowMat;
                }
                _era3ContactShadowTf = go.transform;
            }

            if (!_era3ContactShadowTf.gameObject.activeSelf)
                _era3ContactShadowTf.gameObject.SetActive(true);

            float gy = GroundYAt(worldPos) + 0.03f;
            Vector3 gNorm = TerrainRelief.SampleNormal(worldPos.x, worldPos.z);
            _era3ContactShadowTf.position = new Vector3(worldPos.x, gy, worldPos.z);
            _era3ContactShadowTf.rotation = Quaternion.FromToRotation(Vector3.up, gNorm);

            float h01 = Mathf.Clamp01(heightAboveGround / Mathf.Max(0.5f, _activeLeapPeakHeight));
            float baseSize = 1.45f * Mathf.Lerp(1.0f, 0.58f, h01);
            _era3ContactShadowTf.localScale = new Vector3(baseSize, 1f, baseSize * 1.25f);
            if (_era3ContactShadowMr != null && _era3ShadowMpb != null)
            {
                _era3ShadowMpb.SetColor("_BaseColor", new Color(0.02f, 0.03f, 0.02f, Mathf.Lerp(0.56f, 0.18f, h01)));
                _era3ContactShadowMr.SetPropertyBlock(_era3ShadowMpb);
            }
        }

        private static Texture2D CreateSoftContactShadowTexture(int sz)
        {
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            float half = (sz - 1) * 0.5f;
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float nx = (x - half) / half;
                    float ny = (y - half) / half;
                    float r2 = nx * nx + ny * ny;
                    float a = r2 < 1f ? Mathf.Exp(-r2 * 3.4f) * (1f - r2) : 0f;
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply(false, true);
            return tex;
        }

        private static Mesh CreateSoftDiscMesh(int segs)
        {
            var m = new Mesh { name = "Era3ContactShadowQuad" };
            m.vertices = new[]
            {
                new Vector3(-0.5f, 0f, -0.5f),
                new Vector3( 0.5f, 0f, -0.5f),
                new Vector3( 0.5f, 0f,  0.5f),
                new Vector3(-0.5f, 0f,  0.5f)
            };
            m.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0f, 1f)
            };
            m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            m.RecalculateNormals();
            return m;
        }

        private void ResolveSolidObstacles(ref Vector3 pos, float playerRadius)
        {
            IReadOnlyList<Vector3> obsList = (_activeScale >= 3 && Scale3MycorrhizalRig.Instance != null)
                ? Scale3MycorrhizalRig.Instance.Obstacles
                : _obstacles;
            IReadOnlyList<ScaleRig.OrientedBoxObstacle> obbList = (_activeScale >= 3 && Scale3MycorrhizalRig.Instance != null)
                ? Scale3MycorrhizalRig.Instance.ObbObstacles
                : _obbObstacles;

            if (obsList != null)
            {
                for (int i = 0; i < obsList.Count; i++)
                {
                    Vector3 obs = obsList[i];
                    Vector2 toPlayer = new Vector2(pos.x - obs.x, pos.z - obs.y);
                    float minDist = obs.z + playerRadius;
                    float d = toPlayer.magnitude;
                    if (d < minDist)
                    {
                        Vector2 dir = d > 0.001f ? toPlayer / d : Vector2.right;
                        pos.x = obs.x + dir.x * minDist;
                        pos.z = obs.y + dir.y * minDist;
                    }
                }
            }

            if (obbList != null)
            {
                for (int i = 0; i < obbList.Count; i++)
                {
                    var box = obbList[i];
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
                        Color vc = _activeScale >= 3 ? PrimordiaPalette.Hex("#6BFF3B") : PrimordiaPalette.MedusaMagenta;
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

        private float _abilityInputBlockUntilUnscaled;
        private bool _venomHiddenForShowcase;

        public void BlockAbilityInputsForSeconds(float seconds = 0.22f)
        {
            _abilityInputBlockUntilUnscaled = Mathf.Max(_abilityInputBlockUntilUnscaled, Time.unscaledTime + Mathf.Max(0.05f, seconds));
        }

        public void SetVenomCloudsHiddenForShowcase(bool hidden)
        {
            if (_venomHiddenForShowcase == hidden) return;
            _venomHiddenForShowcase = hidden;
            if (_venomCloudRoot != null)
                _venomCloudRoot.gameObject.SetActive(!hidden);
            if (_venomSmokeParticles != null && _venomSmokeParticles.TryGetComponent<ParticleSystemRenderer>(out var smPr))
                smPr.enabled = !hidden;
            if (_venomSprayParticles != null && _venomSprayParticles.TryGetComponent<ParticleSystemRenderer>(out var spPr))
                spPr.enabled = !hidden;
        }

        private void HandleDashInput()
        {
            if (Time.unscaledTime < _abilityInputBlockUntilUnscaled) return;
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
            if (EconomyManager.Instance != null && EconomyManager.Instance.HasKeystone("ks_rad_corrosive_trail"))
            {
                _pendingCorrosiveDropTimers.Clear();
                _corrosiveDropElapsed = 0f;
                _pendingCorrosiveDropTimers.Enqueue(0.02f);
                _pendingCorrosiveDropTimers.Enqueue(0.12f);
                _pendingCorrosiveDropTimers.Enqueue(0.24f);
            }
            DashTriggered?.Invoke();
            return true;
        }

        private void HandleAbsorptionPulseInput()
        {
            if (Time.unscaledTime < _abilityInputBlockUntilUnscaled) return;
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

            if (_activeScale >= 3)
            {
                float lvlT = (Mathf.Clamp(vortexLvl, 1, EconomyManager.MaxAbilityLevel) - 1) / (float)(EconomyManager.MaxAbilityLevel - 1);
                float cloudRadius = Mathf.Lerp(6.0f, 12.5f, lvlT);
                float cloudDuration = Mathf.Lerp(3.8f, 4.8f, lvlT);
                SpawnVenomCloud(transform.position, cloudRadius, cloudDuration);
                PrimordiaAudio.Instance?.PlayVenomSpray();
                GetActiveEra3PbrLocomotion()?.TriggerVenomPulse();
                _squashTimer = 0.24f;
                return true;
            }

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

        private void EnsureVenomSystemInitialized()
        {
            if (_venomCloudRoot == null)
            {
                var rootGo = new GameObject("VenomCloudsRoot");
                _venomCloudRoot = rootGo.transform;
            }

            if (_venomCloudTex == null)
                _venomCloudTex = CreateVenomCloudSoftTexture(256);

            if (_venomSmokeTex == null)
                _venomSmokeTex = CreateVenomSmokePuffTexture(128);

            if (_venomSmokeParticles == null)
            {
                var smGo = new GameObject("VenomVolumetricSmoke");
                smGo.transform.SetParent(_venomCloudRoot, false);
                _venomSmokeParticles = smGo.AddComponent<ParticleSystem>();
                _venomSmokeParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

                var main = _venomSmokeParticles.main;
                main.playOnAwake = false;
                main.loop = false;
                main.startLifetime = new ParticleSystem.MinMaxCurve(2.2f, 3.4f);
                main.startSpeed = 0f;
                main.startSize = new ParticleSystem.MinMaxCurve(3.0f, 5.2f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.maxParticles = 45;
                main.simulationSpace = ParticleSystemSimulationSpace.World;

                var em = _venomSmokeParticles.emission;
                em.enabled = false;

                var rotLife = _venomSmokeParticles.rotationOverLifetime;
                rotLife.enabled = true;
                rotLife.z = new ParticleSystem.MinMaxCurve(-0.32f, 0.32f);

                var noise = _venomSmokeParticles.noise;
                noise.enabled = true;
                noise.strength = 0.55f;
                noise.frequency = 0.32f;

                var szLife = _venomSmokeParticles.sizeOverLifetime;
                szLife.enabled = true;
                szLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                    new Keyframe(0f, 0.85f),
                    new Keyframe(0.22f, 1.18f),
                    new Keyframe(1f, 1.42f)));

                var colLife = _venomSmokeParticles.colorOverLifetime;
                colLife.enabled = true;
                var sg = new Gradient();
                sg.SetKeys(
                    new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                    new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1.0f, 0.06f), new GradientAlphaKey(0.68f, 0.45f), new GradientAlphaKey(0f, 1f) });
                colLife.color = sg;

                var smPr = smGo.GetComponent<ParticleSystemRenderer>();
                smPr.shadowCastingMode = ShadowCastingMode.Off;
                smPr.receiveShadows = false;
                Shader pUnlit = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                if (pUnlit == null) pUnlit = Shader.Find("Universal Render Pipeline/Unlit");
                if (pUnlit != null)
                {
                    _venomSmokeMat = new Material(pUnlit);
                    _venomSmokeMat.SetTexture("_BaseMap", _venomSmokeTex);
                    _venomSmokeMat.SetColor("_BaseColor", Color.white);
                    _venomSmokeMat.SetFloat("_Surface", 1f);
                    _venomSmokeMat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                    _venomSmokeMat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                    _venomSmokeMat.SetInt("_ZWrite", 0);
                    _venomSmokeMat.SetFloat("_SoftParticlesEnabled", 1f);
                    _venomSmokeMat.SetFloat("_SoftParticlesNearFadeDistance", 0.25f);
                    _venomSmokeMat.SetFloat("_SoftParticlesFarFadeDistance", 1.85f);
                    _venomSmokeMat.EnableKeyword("_SOFTPARTICLES_ON");
                    _venomSmokeMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    _venomSmokeMat.renderQueue = 3016;
                    smPr.sharedMaterial = _venomSmokeMat;
                }
            }

            if (_venomSprayParticles == null)
            {
                var psGo = new GameObject("VenomSprayParticles");
                psGo.transform.SetParent(_venomCloudRoot, false);
                _venomSprayParticles = psGo.AddComponent<ParticleSystem>();
                _venomSprayParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

                var main = _venomSprayParticles.main;
                main.playOnAwake = false;
                main.loop = false;
                main.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.4f);
                main.startSpeed = 0f;
                main.startSize = new ParticleSystem.MinMaxCurve(0.42f, 0.92f);
                main.maxParticles = 30;
                main.simulationSpace = ParticleSystemSimulationSpace.World;

                var em = _venomSprayParticles.emission;
                em.enabled = false;

                var limitVel = _venomSprayParticles.limitVelocityOverLifetime;
                limitVel.enabled = true;
                limitVel.limit = 1.05f;
                limitVel.dampen = 0.16f;

                var sizeLife = _venomSprayParticles.sizeOverLifetime;
                sizeLife.enabled = true;
                AnimationCurve szCurve = new AnimationCurve(
                    new Keyframe(0f, 0.55f),
                    new Keyframe(0.30f, 1.15f),
                    new Keyframe(1f, 1.35f));
                sizeLife.size = new ParticleSystem.MinMaxCurve(1f, szCurve);

                var colLife = _venomSprayParticles.colorOverLifetime;
                colLife.enabled = true;
                Gradient g = new Gradient();
                g.SetKeys(
                    new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                    new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.95f, 0.12f), new GradientAlphaKey(0.70f, 0.56f), new GradientAlphaKey(0f, 1f) }
                );
                colLife.color = g;

                var pr = psGo.GetComponent<ParticleSystemRenderer>();
                pr.shadowCastingMode = ShadowCastingMode.Off;
                pr.receiveShadows = false;
                Shader sp = Shader.Find("Primordia/SoftParticle");
                if (sp != null)
                {
                    _venomParticleMat = new Material(sp);
                    _venomParticleMat.SetTexture("_BaseMap", ProceduralTextureFactory.CreateSoftGlowCircleTexture(128));
                    _venomParticleMat.SetColor("_BaseColor", Color.white);
                    _venomParticleMat.SetFloat("_HdrScale", 1.18f);
                    _venomParticleMat.SetFloat("_MaxHdr", 1.48f);
                    pr.sharedMaterial = _venomParticleMat;
                }
            }
        }

        private static Texture2D CreateVenomSmokePuffTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            var cols = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float ny = (y / (float)(size - 1)) * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x / (float)(size - 1)) * 2f - 1f;
                    float r2 = nx * nx + ny * ny;
                    if (r2 >= 1f)
                    {
                        cols[y * size + x] = new Color(0f, 0f, 0f, 0f);
                        continue;
                    }
                    float gauss = Mathf.Exp(-2.6f * r2) * (1f - r2);
                    float wisp = 0.82f + 0.12f * Mathf.Sin(nx * 3.8f + ny * 2.9f) + 0.06f * Mathf.Cos(ny * 5.8f - nx * 4.4f);
                    cols[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(gauss * wisp));
                }
            }
            tex.SetPixels(cols);
            tex.Apply(false, true);
            return tex;
        }

        private static Texture2D CreateVenomCloudSoftTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            var cols = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float ny = (y / (float)(size - 1)) * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x / (float)(size - 1)) * 2f - 1f;
                    float r2 = nx * nx + ny * ny;
                    if (r2 >= 0.96f)
                    {
                        cols[y * size + x] = new Color(0f, 0f, 0f, 0f);
                        continue;
                    }
                    float gauss = Mathf.Exp(-4.4f * r2) * Mathf.Clamp01(1f - r2 / 0.96f);
                    float ang = Mathf.Atan2(ny, nx);
                    float r = Mathf.Sqrt(r2);
                    float fbm = 0.56f
                        + 0.22f * Mathf.Sin(ang * 3f + r * 5.2f)
                        + 0.14f * Mathf.Cos(nx * 6.4f - ny * 5.3f)
                        + 0.08f * Mathf.Sin(nx * 11.2f + ny * 9.7f);
                    float a = Mathf.Clamp01(gauss * fbm);
                    cols[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(cols);
            tex.Apply(false, true);
            return tex;
        }

        private VenomCloudInstance AcquireVenomCloudInstance()
        {
            for (int i = 0; i < _venomClouds.Count; i++)
            {
                if (!_venomClouds[i].active)
                    return _venomClouds[i];
            }
            if (_venomClouds.Count >= 2)
                return _venomClouds[0];

            int idx = _venomClouds.Count;
            var rootGo = new GameObject($"VenomCloud_{idx}");
            rootGo.transform.SetParent(_venomCloudRoot, false);

            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
            Material CreateMistMat()
            {
                var m = new Material(unlit);
                m.SetTexture("_BaseMap", _venomCloudTex);
                m.SetColor("_BaseColor", new Color(0.36f, 1.0f, 0.23f, 0f));
                m.SetFloat("_Surface", 1f);
                m.SetOverrideTag("RenderType", "Transparent");
                m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                m.SetInt("_ZWrite", 0);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = 3015;
                return m;
            }

            Mesh meshA = CreateReliefDiscMesh();
            Mesh meshB = CreateReliefDiscMesh();
            Material matA = CreateMistMat();
            Material matB = CreateMistMat();

            var layerA = new GameObject("MistLayerA");
            layerA.transform.SetParent(rootGo.transform, false);
            var mfA = layerA.AddComponent<MeshFilter>();
            mfA.sharedMesh = meshA;
            var mrA = layerA.AddComponent<MeshRenderer>();
            mrA.sharedMaterial = matA;
            mrA.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mrA.receiveShadows = false;
            mrA.enabled = false;

            var layerB = new GameObject("MistLayerB");
            layerB.transform.SetParent(rootGo.transform, false);
            layerB.transform.localPosition = new Vector3(0f, 0.10f, 0f);
            var mfB = layerB.AddComponent<MeshFilter>();
            mfB.sharedMesh = meshB;
            var mrB = layerB.AddComponent<MeshRenderer>();
            mrB.sharedMaterial = matB;
            mrB.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mrB.receiveShadows = false;
            mrB.enabled = false;

            var inst = new VenomCloudInstance
            {
                rootGo = rootGo,
                rootTf = rootGo.transform,
                mistFilterA = mfA,
                mistFilterB = mfB,
                mistMrA = mrA,
                mistMrB = mrB,
                mistMeshA = meshA,
                mistMeshB = meshB,
                mistMatA = matA,
                mistMatB = matB
            };
            _venomClouds.Add(inst);
            return inst;
        }

        private static Mesh CreateReliefDiscMesh()
        {
            const int rings = 5;
            const int sectors = 24;
            int vertCount = 1 + rings * sectors;
            var verts = new Vector3[vertCount];
            var uvs = new Vector2[vertCount];
            var tris = new int[sectors * 3 + (rings - 1) * sectors * 6];

            verts[0] = Vector3.zero;
            uvs[0] = new Vector2(0.5f, 0.5f);
            int vi = 1;
            for (int r = 1; r <= rings; r++)
            {
                float rf = r / (float)rings;
                for (int s = 0; s < sectors; s++)
                {
                    float ang = (s / (float)sectors) * Mathf.PI * 2f;
                    float x = Mathf.Cos(ang) * rf;
                    float z = Mathf.Sin(ang) * rf;
                    verts[vi] = new Vector3(x, 0f, z);
                    uvs[vi] = new Vector2(0.5f + x * 0.5f, 0.5f + z * 0.5f);
                    vi++;
                }
            }

            int ti = 0;
            for (int s = 0; s < sectors; s++)
            {
                int next = (s + 1) % sectors;
                tris[ti++] = 0;
                tris[ti++] = 1 + next;
                tris[ti++] = 1 + s;
            }
            for (int r = 1; r < rings; r++)
            {
                int rowA = 1 + (r - 1) * sectors;
                int rowB = 1 + r * sectors;
                for (int s = 0; s < sectors; s++)
                {
                    int next = (s + 1) % sectors;
                    int a0 = rowA + s;
                    int a1 = rowA + next;
                    int b0 = rowB + s;
                    int b1 = rowB + next;
                    tris[ti++] = a0; tris[ti++] = b1; tris[ti++] = b0;
                    tris[ti++] = a0; tris[ti++] = a1; tris[ti++] = b1;
                }
            }

            var mesh = new Mesh { name = "VenomReliefDisc" };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            return mesh;
        }

        private void ConformVenomDiscMeshToRelief(Mesh mesh, Vector3 centerXZ, float radius, float yLift)
        {
            if (mesh == null) return;
            const int rings = 5;
            const int sectors = 24;
            Vector3[] verts = mesh.vertices;
            float baseGround = GroundYAt(centerXZ);
            verts[0] = new Vector3(0f, yLift, 0f);
            int vi = 1;
            for (int r = 1; r <= rings; r++)
            {
                float rf = r / (float)rings;
                for (int s = 0; s < sectors; s++)
                {
                    float ang = (s / (float)sectors) * Mathf.PI * 2f;
                    float lx = Mathf.Cos(ang) * rf;
                    float lz = Mathf.Sin(ang) * rf;
                    float wx = centerXZ.x + lx * radius;
                    float wz = centerXZ.z + lz * radius;
                    float gy = GroundYAt(new Vector3(wx, 0f, wz)) - baseGround + yLift;
                    verts[vi++] = new Vector3(lx * radius, gy, lz * radius);
                }
            }
            mesh.vertices = verts;
            mesh.RecalculateBounds();
        }

        private void SpawnVenomCloud(Vector3 origin, float radius, float duration)
        {
            EnsureVenomSystemInitialized();

            LastVenomCloudRadius = radius;
            LastVenomCloudDuration = duration;

            Vector3 groundOrigin = new Vector3(origin.x, GroundYAt(origin), origin.z);
            VenomCloudInstance inst = AcquireVenomCloudInstance();
            inst.active = true;
            inst.center = groundOrigin;
            inst.targetRadius = radius;
            inst.duration = duration;
            inst.elapsed = 0f;
            inst.tickTimer = 0.12f;
            inst.emitTimer = 0f;
            inst.rootTf.position = groundOrigin;
            inst.rootTf.localScale = Vector3.one * 0.12f;
            if (inst.mistMrA != null) inst.mistMrA.enabled = false;
            if (inst.mistMrB != null) inst.mistMrB.enabled = false;
            inst.rootGo.SetActive(true);

            int cnt = 0;
            for (int c = 0; c < _venomClouds.Count; c++)
                if (_venomClouds[c].active) cnt++;
            ActiveVenomCloudCount = cnt;
            ActiveVenomCloudRemaining = Mathf.Max(ActiveVenomCloudRemaining, duration);

            // Nube toxica volumetrica grande, espesa y suave escalada por nivel (<= 75 particulas simultaneas, cero discos planos ni cortes contra el suelo)
            float radScale = Mathf.Lerp(1.0f, 1.95f, Mathf.InverseLerp(6.0f, 12.5f, radius));
            float smokeScale = Mathf.Lerp(1.0f, 1.48f, Mathf.InverseLerp(6.0f, 12.5f, radius));
            if (_venomSmokeParticles != null)
            {
                _venomSmokeParticles.Clear();
                for (int i = 0; i < 32; i++)
                {
                    float ang = (i / 32f) * Mathf.PI * 2f + Random.Range(-0.20f, 0.20f);
                    float radial = radius * Mathf.Sqrt(Random.Range(0.04f, 0.88f));
                    Vector3 dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                    float size = Random.Range(3.2f, 4.7f) * smokeScale;
                    float yOff = size * 0.42f + Random.Range(0.25f, 1.15f);
                    float roll = Random.value;
                    Color smokeCol = roll < 0.32f
                        ? PrimordiaPalette.Hex("#1ED760")
                        : (roll < 0.62f ? PrimordiaPalette.Hex("#24B84D") : (roll < 0.86f ? PrimordiaPalette.Hex("#58E62E") : PrimordiaPalette.Hex("#145932")));
                    smokeCol.a = Random.Range(0.58f, 0.78f);

                    var ep = new ParticleSystem.EmitParams
                    {
                        position = groundOrigin + dir * radial + Vector3.up * yOff,
                        velocity = dir * Random.Range(0.28f, 0.90f) + Vector3.up * Random.Range(0.16f, 0.46f),
                        startSize = size,
                        startLifetime = Random.Range(duration * 0.55f, duration * 0.80f),
                        startColor = smokeCol
                    };
                    _venomSmokeParticles.Emit(ep, 1);
                }
            }

            if (_venomSprayParticles != null)
            {
                _venomSprayParticles.Clear();
                Color acidBright = PrimordiaPalette.Hex("#6BFF38");
                Color acidEmerald = PrimordiaPalette.Hex("#22E58B");

                for (int i = 0; i < 20; i++)
                {
                    float ang = (i / 20f) * Mathf.PI * 2f + Random.Range(-0.22f, 0.22f);
                    float dist = radius * Mathf.Sqrt(Random.Range(0.02f, 0.78f));
                    Vector3 dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                    Color c = Random.value < 0.58f ? acidBright : acidEmerald;
                    c.a = 0.78f;

                    var ep = new ParticleSystem.EmitParams
                    {
                        position = groundOrigin + Vector3.up * Random.Range(0.35f, 1.25f) + dir * dist,
                        velocity = dir * Random.Range(0.25f, 0.85f) + Vector3.up * Random.Range(0.55f, 1.35f),
                        startSize = Random.Range(0.42f, 0.88f) * radScale,
                        startLifetime = Random.Range(duration * 0.45f, duration * 0.72f),
                        startColor = c
                    };
                    _venomSprayParticles.Emit(ep, 1);
                }
            }
        }

        private void DeactivateAllVenomClouds()
        {
            for (int i = 0; i < _venomClouds.Count; i++)
            {
                _venomClouds[i].active = false;
                if (_venomClouds[i].rootGo != null)
                    _venomClouds[i].rootGo.SetActive(false);
            }
            if (_venomSprayParticles != null)
                _venomSprayParticles.Clear();
            if (_venomSmokeParticles != null)
                _venomSmokeParticles.Clear();
            ActiveVenomCloudCount = 0;
            ActiveVenomCloudRemaining = 0f;
        }

        private void UpdateVenomClouds(float dt)
        {
            int activeCount = 0;
            float maxRem = 0f;

            for (int i = 0; i < _venomClouds.Count; i++)
            {
                VenomCloudInstance c = _venomClouds[i];
                if (!c.active) continue;

                c.elapsed += dt;
                float remaining = c.duration - c.elapsed;
                if (remaining <= 0f)
                {
                    c.active = false;
                    if (c.rootGo != null) c.rootGo.SetActive(false);
                    continue;
                }

                activeCount++;
                if (remaining > maxRem) maxRem = remaining;

                float expandU = Mathf.Clamp01(c.elapsed / 0.60f);
                float expand01 = 1f - Mathf.Pow(1f - expandU, 3f);
                float curR = Mathf.Lerp(0.8f, c.targetRadius, expand01);

                float fadeIn = Mathf.Clamp01(c.elapsed / 0.22f);
                float fadeOut = Mathf.Clamp01(remaining / 1.20f);
                float fade = fadeIn * fadeOut;

                float s = Mathf.Lerp(0.14f, 1.0f, expand01);
                c.rootTf.localScale = new Vector3(s, 1f, s);
                if (c.mistFilterA != null) c.mistFilterA.transform.Rotate(Vector3.up, 14f * dt, Space.Self);
                if (c.mistFilterB != null) c.mistFilterB.transform.Rotate(Vector3.up, -10f * dt, Space.Self);

                if (c.mistMatA != null)
                {
                    Color colA = Color.Lerp(PrimordiaPalette.Hex("#1E6B3A"), PrimordiaPalette.Hex("#3B7A28"), 0.40f);
                    colA.a = 0.14f * fade;
                    c.mistMatA.SetColor("_BaseColor", colA);
                }
                if (c.mistMatB != null)
                {
                    Color colB = Color.Lerp(PrimordiaPalette.Hex("#206342"), PrimordiaPalette.Hex("#4A2D5E"), 0.35f);
                    colB.a = 0.09f * fade;
                    c.mistMatB.SetColor("_BaseColor", colB);
                }

                float life01 = Mathf.Clamp01(c.elapsed / Mathf.Max(0.1f, c.duration));
                float density = Mathf.Pow(1f - life01, 2.0f);
                float radScale = Mathf.Lerp(1.0f, 1.95f, Mathf.InverseLerp(6.0f, 12.5f, c.targetRadius));
                if (life01 < 0.48f && remaining > 1.2f)
                {
                    c.emitTimer -= dt;
                    if (c.emitTimer <= 0f)
                    {
                        c.emitTimer = Mathf.Lerp(0.18f, 0.34f, life01 / 0.48f);
                        float ang = Random.Range(0f, Mathf.PI * 2f);
                        float dist = curR * Mathf.Sqrt(Random.Range(0.04f, 0.88f));
                        Vector3 p = new Vector3(c.center.x + Mathf.Cos(ang) * dist, 0f, c.center.z + Mathf.Sin(ang) * dist);
                        float baseG = GroundYAt(p);
                        float maxLife = Mathf.Min(remaining * 0.85f, Random.Range(0.95f, 1.45f));

                        if (_venomSmokeParticles != null && _venomSmokeParticles.particleCount < 45)
                        {
                            float rollS = Random.value;
                            Color sc = rollS < 0.36f
                                ? PrimordiaPalette.Hex("#1ED760")
                                : (rollS < 0.68f ? PrimordiaPalette.Hex("#24B84D") : (rollS < 0.90f ? PrimordiaPalette.Hex("#58E62E") : PrimordiaPalette.Hex("#145932")));
                            sc.a = Random.Range(0.42f, 0.62f) * density;
                            float cSize = Random.Range(2.8f, 4.1f) * Mathf.Lerp(1.0f, 1.48f, Mathf.InverseLerp(6.0f, 12.5f, c.targetRadius));
                            var epS = new ParticleSystem.EmitParams
                            {
                                position = new Vector3(p.x, baseG + cSize * 0.42f + Random.Range(0.20f, 1.05f), p.z),
                                velocity = new Vector3(Random.Range(-0.30f, 0.30f), Random.Range(0.12f, 0.38f), Random.Range(-0.30f, 0.30f)),
                                startSize = cSize,
                                startLifetime = maxLife,
                                startColor = sc
                            };
                            _venomSmokeParticles.Emit(epS, 1);
                        }

                        if (_venomSprayParticles != null && _venomSprayParticles.particleCount < 30)
                        {
                            Color pc = Random.value < 0.58f
                                ? PrimordiaPalette.Hex("#6BFF38")
                                : PrimordiaPalette.Hex("#22E58B");
                            pc.a = 0.72f * density;
                            var ep = new ParticleSystem.EmitParams
                            {
                                position = new Vector3(p.x, baseG + Random.Range(0.32f, 1.20f), p.z),
                                velocity = new Vector3(Random.Range(-0.28f, 0.28f), Random.Range(0.42f, 1.05f), Random.Range(-0.28f, 0.28f)),
                                startSize = Random.Range(0.38f, 0.80f) * radScale,
                                startLifetime = maxLife * 0.85f,
                                startColor = pc
                            };
                            _venomSprayParticles.Emit(ep, 1);
                        }
                    }
                }

                c.tickTimer -= dt;
                if (c.tickTimer <= 0f && remaining > 0.20f)
                {
                    c.tickTimer = 0.35f;
                    PredatorManager.Instance?.ApplyVenomCloudTick(c.center, curR, VortexLevel);
                }
            }

            ActiveVenomCloudCount = activeCount;
            ActiveVenomCloudRemaining = maxRem;
        }

        public void GetActiveVenomClouds(List<Vector4> buffer)
        {
            if (buffer == null) return;
            buffer.Clear();
            for (int i = 0; i < _venomClouds.Count; i++)
            {
                VenomCloudInstance c = _venomClouds[i];
                if (!c.active) continue;
                float expandU = Mathf.Clamp01(c.elapsed / 0.60f);
                float expand01 = 1f - Mathf.Pow(1f - expandU, 3f);
                float curR = Mathf.Lerp(0.8f, c.targetRadius, expand01);
                buffer.Add(new Vector4(c.center.x, c.center.y, c.center.z, curR));
            }
        }

        private void HandleLeapInput()
        {
            if (!IsLeapUnlocked) return;
            if (Time.unscaledTime < _abilityInputBlockUntilUnscaled) return;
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

            int leapLvl = LeapLevel;
            float peakH = GetLeapPeakHeightForLevel(leapLvl);
            float leapDur = GetLeapDurationForLevel(leapLvl);
            float airCtrl = GetLeapAirControlForLevel(leapLvl);
            if (eco != null)
            {
                if (eco.Era2Mastery100)
                {
                    peakH += 0.8f;
                    airCtrl *= 1.15f;
                }
                if (eco.ApexFlightUnlocked)
                {
                    peakH += 1.8f;
                    leapDur += 0.45f;
                    airCtrl *= 1.35f;
                }
            }
            _activeLeapPeakHeight = peakH;
            _activeLeapDuration = leapDur;
            _activeLeapAirControl = airCtrl;
            _leapStartXZ = new Vector3(transform.position.x, startY, transform.position.z);
            _leapEndXZ = endPos;
            _leapActiveTimer = _activeLeapDuration;
            _leapCooldownRemaining = LeapCooldownDuration;
            _dashActiveTimer = 0f;
            _dashChargeTimer = 0f;

            BiologicalCodex.Discover("g_amphibious_leap");
            PrimordiaAudio.Instance?.PlaySeismicLeapLaunch();
            GetActiveEra3PbrLocomotion()?.TriggerLeapLaunch();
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
            _activeLeapPeakHeight = 3.0f;
            _activeLeapDuration = 0.42f;
            _activeLeapAirControl = 2.0f;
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
            Scale3MycorrhizalRig.Instance?.CrushFlexiblePropsAt(impactGround, impactRadius);
            ResourceNodeManager.Instance?.TriggerVortexPulse(rawLandPos, impactRadius * 0.85f, 1.35f);
            GetActiveEra3PbrLocomotion()?.TriggerLeapLand();
            _squashTimer = 0.24f;
        }

        private void EnsureEra3MotionLines()
        {
            if (_e3MotionLinesPs != null) return;
            var mlGo = new GameObject("__Era3MotionLines");
            mlGo.transform.SetParent(transform, false);
            mlGo.transform.localPosition = new Vector3(0f, 0.36f, 0f);

            _e3MotionLinesPs = mlGo.AddComponent<ParticleSystem>();
            var main = _e3MotionLinesPs.main;
            main.loop = true;
            main.playOnAwake = true;
            main.prewarm = true;
            main.maxParticles = 20;
            main.startLifetime = 0.24f;
            main.startSpeed = 0f;
            main.startSize = 0.068f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.76f, 0.94f, 1.00f, 0.56f),
                new Color(0.45f, 0.84f, 1.00f, 0.40f));

            var em = _e3MotionLinesPs.emission;
            em.rateOverTime = 0f;

            var colOverLife = _e3MotionLinesPs.colorOverLifetime;
            colOverLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.95f, 0.25f), new GradientAlphaKey(0f, 1f) });
            colOverLife.color = new ParticleSystem.MinMaxGradient(grad);

            var psr = mlGo.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Stretch;
            psr.velocityScale = 0.20f;
            psr.lengthScale = 4.8f;
            psr.cameraVelocityScale = 0f;
            psr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            psr.receiveShadows = false;
            if (_e3MotionLineMat == null)
            {
                Shader sp = Shader.Find("Primordia/SoftParticle");
                if (sp != null)
                {
                    _e3MotionLineMat = new Material(sp);
                    _e3MotionLineMat.SetTexture("_BaseMap", ProceduralTextureFactory.CreateSoftGlowCircleTexture(64));
                    _e3MotionLineMat.SetColor("_BaseColor", Color.white);
                    _e3MotionLineMat.SetFloat("_HdrScale", 1.05f);
                    _e3MotionLineMat.SetFloat("_MaxHdr", 1.22f);
                }
            }
            if (_e3MotionLineMat != null) psr.sharedMaterial = _e3MotionLineMat;
            _e3MotionLinesPs.Play();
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
            else if (eco != null)
            {
                EvolutionBranch curBr = eco.DominantBranch;
                bool hasSeal = eco.Era1Mastery100 || eco.Era2Mastery100 || eco.Era3Mastery100;
                if (curBr != _lastAppliedBranch || hasSeal != _lastAppliedHasSeal || curBr == EvolutionBranch.ApexAerial)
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
            float dashLvlT = (Mathf.Clamp(DashLevel, 1, EconomyManager.MaxAbilityLevel) - 1) / (float)(EconomyManager.MaxAbilityLevel - 1);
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
                        Color prowCol = DashLevel >= 4
                            ? Color.Lerp(speciesAccent, PrimordiaPalette.Hex("#FFD166"), 0.55f)
                            : Color.Lerp(speciesPrimary, speciesAccent, 0.65f);
                        prowCol.a = Mathf.Lerp(0.45f, 0.85f, dashLvlT) * Mathf.Clamp01(activeFrac * 1.45f);
                        _prowMpb.SetColor("_BaseColor", prowCol);
                        dashProwRenderer.SetPropertyBlock(_prowMpb);
                    }
                }
            }

            // Halo base de contraste bajo el protagonista (en Era III desactivado sobre formas PBR para no ensuciar el humus)
            if (playerBaseHaloRenderer != null && _haloMpb != null)
            {
                if (_activeScale >= 3)
                {
                    if (IsEra3FormPbr(stage))
                    {
                        if (playerBaseHaloRenderer.gameObject.activeSelf)
                            playerBaseHaloRenderer.gameObject.SetActive(false);
                    }
                    else
                    {
                        if (!playerBaseHaloRenderer.gameObject.activeSelf)
                            playerBaseHaloRenderer.gameObject.SetActive(true);
                        float absPulse = _absorbFlashTimer > 0f ? Mathf.Clamp01(_absorbFlashTimer / 0.35f) : 0f;
                        float haloAlpha = Mathf.Lerp(0.03f, 0.08f, absPulse);
                        if (_invulnTimer > 0f) haloAlpha = 0.03f;
                        Color haloCol = Color.Lerp(PrimordiaPalette.Hex("#3C4B24"), PrimordiaPalette.Hex("#B88424"), 0.25f + absPulse * 0.45f);
                        haloCol.a = haloAlpha;
                        _haloMpb.SetColor("_BaseColor", haloCol);
                        playerBaseHaloRenderer.SetPropertyBlock(_haloMpb);
                    }
                }
                else
                {
                    if (!playerBaseHaloRenderer.gameObject.activeSelf)
                        playerBaseHaloRenderer.gameObject.SetActive(true);
                    float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 2.2f);
                    float haloAlpha = 0.30f + pulse * 0.08f + (IsSlipstreaming ? 0.12f : 0f);
                    if (_invulnTimer > 0f) haloAlpha = 0.20f;
                    Color haloCol = Color.Lerp(speciesPrimary, speciesAccent, 0.25f);
                    haloCol.a = haloAlpha;
                    _haloMpb.SetColor("_BaseColor", haloCol);
                    playerBaseHaloRenderer.SetPropertyBlock(_haloMpb);
                }
            }

            // Cuticula Fresnel externa (Resistencia Nvl 1+): oculta sobre formas PBR Era III para no tapar sus texturas
            if (cuticleShellRenderer != null)
            {
                bool suppressCuticleForEra3Pbr = _activeScale >= 3 && IsEra3FormPbr(stage);
                bool hasCuticle = resistance >= 1 && !suppressCuticleForEra3Pbr;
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

            // Estelas fluidas en Eras I-II; en Era III se desactiva TrailRenderer y se usan lineas cineticas ligeras (<= 20 particulas)
            if (_trailsSuppressed)
            {
                if (liquidTrail != null) { liquidTrail.emitting = false; liquidTrail.enabled = false; }
                if (outerLiquidTrail != null) { outerLiquidTrail.emitting = false; outerLiquidTrail.enabled = false; }
            }
            else if (_activeScale >= 3)
            {
                if (liquidTrail != null)
                {
                    if (liquidTrail.emitting || liquidTrail.enabled)
                    {
                        liquidTrail.emitting = false;
                        liquidTrail.Clear();
                        liquidTrail.enabled = false;
                    }
                }
                if (outerLiquidTrail != null)
                {
                    if (outerLiquidTrail.emitting || outerLiquidTrail.enabled)
                    {
                        outerLiquidTrail.emitting = false;
                        outerLiquidTrail.Clear();
                        outerLiquidTrail.enabled = false;
                    }
                }

                if (dt > 0f)
                {
                    if (_trailsSuppressed || _showcaseStageOverride >= 0)
                    {
                        if (_e3MotionLinesPs != null && _e3MotionLinesPs.particleCount > 0)
                            _e3MotionLinesPs.Clear();
                    }
                    else
                    {
                        EnsureEra3MotionLines();
                        float spd = new Vector2(_velocity.x, _velocity.z).magnitude;
                        float baseMove = eco != null ? eco.MoveSpeed : 6f;
                        bool emitFast = IsDashing || IsLeaping || spd >= baseMove * 0.72f;
                        if (emitFast && _e3MotionLinesPs != null)
                        {
                            _e3MotionLinesTimer -= dt;
                            if (_e3MotionLinesTimer <= 0f)
                            {
                                _e3MotionLinesTimer = (IsDashing || IsLeaping) ? 0.024f : 0.045f;
                                Vector3 fwd = _velocity.sqrMagnitude > 0.05f ? _velocity.normalized : transform.forward;
                                Vector3 side = new Vector3(-fwd.z, 0f, fwd.x);
                                float lateral = Random.Range(-0.72f, 0.72f);
                                float vert = Random.Range(0.10f, 0.55f);
                                float alpha = IsDashing ? 0.62f : (IsLeaping ? 0.54f : 0.42f);
                                Color lineCol = IsDashing
                                    ? new Color(0.68f, 0.94f, 1.00f, alpha)
                                    : (IsLeaping ? new Color(0.76f, 0.96f, 1.00f, alpha) : new Color(0.58f, 0.88f, 1.00f, alpha));
                                var ep = new ParticleSystem.EmitParams
                                {
                                    position = transform.position + side * lateral + Vector3.up * vert + fwd * 0.15f,
                                    velocity = -fwd * Mathf.Clamp(spd * 0.68f, 4.2f, 10.2f),
                                    startSize = (IsDashing || IsLeaping) ? 0.082f : 0.058f,
                                    startLifetime = (IsDashing || IsLeaping) ? 0.26f : 0.20f,
                                    startColor = lineCol
                                };
                                _e3MotionLinesPs.Emit(ep, 1);
                            }
                        }
                    }
                }
            }
            else
            {
                if (liquidTrail != null)
                {
                    if (!liquidTrail.enabled) liquidTrail.enabled = true;
                    liquidTrail.emitting = true;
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
                    if (!outerLiquidTrail.enabled) outerLiquidTrail.enabled = true;
                    outerLiquidTrail.emitting = true;
                    float mRatio = Mathf.Clamp01(motility / (float)EconomyManager.MaxPassiveBranchLevel);
                    float outerWidth = IsSlipstreaming ? Mathf.Lerp(1.1f, 2.2f, dashLvlT) : (highFlow ? 1.05f : 0.65f);
                    outerLiquidTrail.time = Mathf.Lerp(0.65f, 1.55f, mRatio) * (IsSlipstreaming ? 1.35f : 1f);
                    outerLiquidTrail.widthMultiplier = (_activeScale >= 2 ? 1.05f : 0.78f) * outerWidth;
                    outerLiquidTrail.startColor = IsSlipstreaming
                        ? new Color(speciesAccent.r, speciesAccent.g, speciesAccent.b, 0.56f)
                        : new Color(speciesAccent.r, speciesAccent.g, speciesAccent.b, highFlow ? 0.34f : 0.18f);
                    outerLiquidTrail.endColor = new Color(speciesAccent.r, speciesAccent.g, speciesAccent.b, 0f);
                }
            }

            if (flowOverchargeParticles != null)
            {
                var em = flowOverchargeParticles.emission;
                em.rateOverTime = IsSlipstreaming ? 34f : (highFlow ? 22f : 0f);
            }
        }

        public static Color GetBranchBaseColor(EvolutionBranch branch, float time)
        {
            return branch switch
            {
                EvolutionBranch.Symbiotic => PrimordiaPalette.Hex("#1FE0D4"),
                EvolutionBranch.Seismic => PrimordiaPalette.Hex("#E88B28"),
                EvolutionBranch.TechRadioactive => PrimordiaPalette.Hex("#6BFF38"),
                EvolutionBranch.ApexAerial => Color.Lerp(
                    PrimordiaPalette.Hex("#38F2E6"),
                    Color.Lerp(PrimordiaPalette.Hex("#FFD166"), PrimordiaPalette.Hex("#B47CFF"), 0.5f + 0.5f * Mathf.Sin(time * 2.1f)),
                    0.5f + 0.5f * Mathf.Cos(time * 1.4f)),
                _ => Color.white
            };
        }

        private void ClearAllCorrosivePockets()
        {
            _pendingCorrosiveDropTimers.Clear();
            _corrosiveDropElapsed = 0f;
            for (int i = 0; i < _corrosivePockets.Count; i++)
            {
                _corrosivePockets[i].active = false;
                if (_corrosivePockets[i].go != null) _corrosivePockets[i].go.SetActive(false);
            }
        }

        private void EnsureCorrosivePocketPool()
        {
            if (_corrosivePocketRoot != null) return;
            var rootGo = new GameObject("__CorrosivePocketsRoot");
            _corrosivePocketRoot = rootGo.transform;

            Shader pUnlit = Shader.Find("Universal Render Pipeline/Unlit");
            Texture2D tex = CreateVenomCloudSoftTexture(128);
            var quadTmp = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Mesh qMesh = quadTmp.GetComponent<MeshFilter>().sharedMesh;
            DestroyImmediate(quadTmp);

            for (int i = 0; i < 6; i++)
            {
                var go = new GameObject($"CorrosivePocket_{i}");
                go.transform.SetParent(_corrosivePocketRoot, false);
                go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                go.AddComponent<MeshFilter>().sharedMesh = qMesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                Material mat = null;
                if (pUnlit != null)
                {
                    mat = new Material(pUnlit) { enableInstancing = true };
                    mat.SetTexture("_BaseMap", tex);
                    mat.SetColor("_BaseColor", new Color(0.42f, 1.0f, 0.22f, 0.52f));
                    mat.SetFloat("_Surface", 1f);
                    mat.SetOverrideTag("RenderType", "Transparent");
                    mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                    mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                    mat.SetInt("_ZWrite", 0);
                    mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    mat.renderQueue = 3008;
                    mr.sharedMaterial = mat;
                }
                go.SetActive(false);
                _corrosivePockets.Add(new CorrosivePocket { go = go, mat = mat, radius = 2.1f });
            }
        }

        private void SpawnCorrosivePocket(Vector3 worldPos)
        {
            EnsureCorrosivePocketPool();
            CorrosivePocket free = null;
            for (int i = 0; i < _corrosivePockets.Count; i++)
            {
                if (!_corrosivePockets[i].active) { free = _corrosivePockets[i]; break; }
            }
            if (free == null) free = _corrosivePockets[0];

            free.active = true;
            free.radius = 2.1f;
            free.maxLife = 2.5f;
            free.life = 2.5f;
            free.tickTimer = 0.05f;
            free.pos = new Vector3(worldPos.x, GroundYAt(worldPos) + 0.09f, worldPos.z);
            free.go.transform.position = free.pos;
            free.go.transform.localScale = Vector3.one * (free.radius * 2.0f);
            free.go.SetActive(true);
        }

        private void UpdateCorrosivePockets(float dt)
        {
            if (_pendingCorrosiveDropTimers.Count > 0)
            {
                _corrosiveDropElapsed += dt;
                while (_pendingCorrosiveDropTimers.Count > 0 && _corrosiveDropElapsed >= _pendingCorrosiveDropTimers.Peek())
                {
                    _pendingCorrosiveDropTimers.Dequeue();
                    SpawnCorrosivePocket(transform.position);
                }
            }

            for (int i = 0; i < _corrosivePockets.Count; i++)
            {
                CorrosivePocket cp = _corrosivePockets[i];
                if (!cp.active) continue;
                cp.life -= dt;
                if (cp.life <= 0f)
                {
                    cp.active = false;
                    if (cp.go != null) cp.go.SetActive(false);
                    continue;
                }
                float fade = Mathf.Clamp01(cp.life / 0.8f);
                if (cp.mat != null)
                    cp.mat.SetColor("_BaseColor", new Color(0.42f, 1.0f, 0.22f, 0.46f * fade));
                cp.tickTimer -= dt;
                if (cp.tickTimer <= 0f)
                {
                    cp.tickTimer = 0.35f;
                    PredatorManager.Instance?.ApplyCorrosivePocketTick(cp.pos, cp.radius);
                }
            }
        }

        private void EnsureDnaEchoParticles()
        {
            if (_dnaEchoParticles != null) return;
            var go = new GameObject("__DnaEchoSpiral");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = Vector3.zero;
            _dnaEchoParticles = go.AddComponent<ParticleSystem>();
            _dnaEchoParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = _dnaEchoParticles.main;
            main.playOnAwake = false;
            main.loop = false;
            main.maxParticles = 24;
            main.startLifetime = 0.80f;
            main.startSpeed = 0f;
            main.startSize = 0.24f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var em = _dnaEchoParticles.emission;
            em.enabled = false;

            var colLife = _dnaEchoParticles.colorOverLifetime;
            colLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.14f), new GradientAlphaKey(0.75f, 0.55f), new GradientAlphaKey(0f, 1f) });
            colLife.color = new ParticleSystem.MinMaxGradient(grad);

            var szLife = _dnaEchoParticles.sizeOverLifetime;
            szLife.enabled = true;
            szLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.65f),
                new Keyframe(0.28f, 1.15f),
                new Keyframe(1f, 0.10f)));

            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.shadowCastingMode = ShadowCastingMode.Off;
            psr.receiveShadows = false;
            Shader sp = Shader.Find("Primordia/SoftParticle");
            if (sp == null) sp = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (sp != null)
            {
                _dnaEchoMat = new Material(sp);
                _dnaEchoMat.SetTexture("_BaseMap", ProceduralTextureFactory.CreateSoftGlowCircleTexture(64));
                _dnaEchoMat.SetColor("_BaseColor", Color.white);
                if (_dnaEchoMat.HasProperty("_HdrScale")) _dnaEchoMat.SetFloat("_HdrScale", 1.35f);
                if (_dnaEchoMat.HasProperty("_MaxHdr")) _dnaEchoMat.SetFloat("_MaxHdr", 1.65f);
                psr.sharedMaterial = _dnaEchoMat;
            }
        }

        public void TriggerDnaMutationEcho(Color branchColor)
        {
            _dnaEchoTimer = 0.75f;
            _dnaEchoColor = branchColor;
            EnsureDnaEchoParticles();

            if (_dnaEchoParticles != null)
            {
                Vector3 center = transform.position;
                for (int strand = 0; strand < 2; strand++)
                {
                    float phaseOffset = strand * Mathf.PI;
                    for (int k = 0; k < 7; k++)
                    {
                        float u = k / 6f;
                        float ang = u * Mathf.PI * 2.2f + phaseOffset;
                        float r = Mathf.Lerp(0.75f, 1.15f, u);
                        Vector3 pos = center + new Vector3(Mathf.Cos(ang) * r, 0.18f + u * 1.15f, Mathf.Sin(ang) * r);
                        Vector3 vel = new Vector3(Mathf.Cos(ang) * 0.35f, Mathf.Lerp(1.4f, 2.2f, u), Mathf.Sin(ang) * 0.35f);
                        Color c = Color.Lerp(branchColor, Color.white, strand == 0 ? 0.28f : 0.08f);
                        var ep = new ParticleSystem.EmitParams
                        {
                            position = pos,
                            velocity = vel,
                            startSize = Mathf.Lerp(0.28f, 0.16f, u),
                            startLifetime = 0.80f,
                            startColor = c
                        };
                        _dnaEchoParticles.Emit(ep, 1);
                    }
                }
            }

            int stage = _showcaseStageOverride >= 0
                ? _showcaseStageOverride
                : (EconomyManager.Instance != null ? EconomyManager.Instance.CurrentTaxonomicStage : 0);
            ApplyActiveFormRuntimeTints(stage);
        }

        /// <summary>
        /// Aplica en runtime la paleta de alto contraste de la forma activa mediante MaterialPropertyBlock
        /// (los MPB creados en modo Edicion no se serializan en escenas de Unity) + divergencia visual por DominantBranch.
        /// </summary>
        private void ApplyActiveFormRuntimeTints(int stage)
        {
            Transform activeForm = _activeScale >= 3
                ? (era3Forms != null && stage < era3Forms.Length ? era3Forms[stage] : null)
                : (_activeScale == 2
                    ? (era2Forms != null && stage < era2Forms.Length ? era2Forms[stage] : null)
                    : (era1Forms != null && stage < era1Forms.Length ? era1Forms[stage] : null));
            if (activeForm == null || _accentMpb == null) return;

            EconomyManager eco = EconomyManager.Instance;
            EvolutionBranch branch = eco != null ? eco.DominantBranch : EvolutionBranch.None;
            bool hasSeal = eco != null && (eco.Era1Mastery100 || eco.Era2Mastery100 || eco.Era3Mastery100);
            _lastAppliedBranch = branch;
            _lastAppliedHasSeal = hasSeal;
            Color branchCol = GetBranchBaseColor(branch, Time.unscaledTime);
            float echoWave = _dnaEchoTimer > 0f ? Mathf.Sin((_dnaEchoTimer / 0.75f) * Mathf.PI) : 0f;

            // Era III PBR: modular exclusivamente _EmissionColor por MaterialPropertyBlock (sin .material ni romper GPU Instancing)
            if (_activeScale >= 3 && IsEra3FormPbr(stage))
            {
                if (_branchEmissionMpb == null) _branchEmissionMpb = new MaterialPropertyBlock();
                Renderer[] pbrRends = activeForm.GetComponentsInChildren<Renderer>(true);
                if (branch != EvolutionBranch.None || echoWave > 0.001f)
                {
                    Color targetCol = branch != EvolutionBranch.None
                        ? Color.Lerp(branchCol, _dnaEchoColor, echoWave * 0.65f)
                        : _dnaEchoColor;
                    // HDR limpio en [1.9, 2.9] sin quemar la quitina PBR
                    float hdrGain = Mathf.Min(2.88f, 2.40f + 0.45f * echoWave);
                    Color hdrEmission = new Color(targetCol.r * hdrGain, targetCol.g * hdrGain, targetCol.b * hdrGain, 1f);
                    LastAppliedEra3BranchEmissionDebug = hdrEmission;
                    for (int i = 0; i < pbrRends.Length; i++)
                    {
                        Renderer r = pbrRends[i];
                        if (r == null || r.sharedMaterial == null || !r.sharedMaterial.HasProperty("_EmissionColor")) continue;
                        _branchEmissionMpb.Clear();
                        _branchEmissionMpb.SetColor("_EmissionColor", hdrEmission);
                        r.SetPropertyBlock(_branchEmissionMpb);
                    }
                }
                else
                {
                    LastAppliedEra3BranchEmissionDebug = Color.black;
                    for (int i = 0; i < pbrRends.Length; i++)
                    {
                        if (pbrRends[i] != null) pbrRends[i].SetPropertyBlock(null);
                    }
                }
                return;
            }

            MeshRenderer[] renderers = activeForm.GetComponentsInChildren<MeshRenderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                MeshRenderer r = renderers[i];
                if (r == null || r.sharedMaterial == null) continue;
                bool isMicrobe = r.sharedMaterial.HasProperty("_MembraneColor");
                bool isSolid = r.sharedMaterial.HasProperty("_SSSStrength");
                if (!isMicrobe && !isSolid) continue;

                ResolveChildTint(_activeScale, stage, r.gameObject.name, i, out Color tint, out float boost);
                if (branch != EvolutionBranch.None)
                {
                    tint = Color.Lerp(tint, branchCol, 0.38f);
                    boost += 0.06f;
                }
                if (hasSeal)
                {
                    Color irid = Color.Lerp(PrimordiaPalette.Hex("#38F2E6"), PrimordiaPalette.Hex("#FFD166"), 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 2.2f + i));
                    tint = Color.Lerp(tint, irid, 0.22f);
                    boost += 0.08f;
                }
                if (echoWave > 0.001f)
                {
                    tint = Color.Lerp(tint, _dnaEchoColor, 0.55f * echoWave);
                    boost += 0.28f * echoWave;
                }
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
                CacheEra1And2FormFallbacks();
                switch (stage)
                {
                    case 0: // Coacervado: pulso respiratorio del nucleo + oscilacion viscoelastica de la membrana
                        float coacWave = Mathf.Sin(t * (3.4f + combinedFactor * 2.4f));
                        if (coacervateCore != null)
                        {
                            float s = 1.0f + coacWave * 0.14f;
                            coacervateCore.localScale = Vector3.one * (0.48f * s);
                        }
                        if (_coacervateMembraneTf != null)
                        {
                            float stretchZ = 1.0f + combinedFactor * 0.08f - coacWave * 0.055f;
                            float stretchX = 1.0f - combinedFactor * 0.04f + coacWave * 0.055f;
                            _coacervateMembraneTf.localScale = new Vector3(stretchX, 1.0f + coacWave * 0.04f, stretchZ);
                            _coacervateMembraneTf.localRotation = Quaternion.Euler(0f, Mathf.Sin(t * 2.2f) * (5f + combinedFactor * 7f) - turnBias, 0f);
                        }
                        break;

                    case 1: // Arquea Flagelada: 6 flagelos largos tipo latigo ondulante + cabeceo natatorio del cuerpo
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
                        if (era1Forms != null && era1Forms.Length > 1 && era1Forms[1] != null)
                        {
                            float swimYaw = Mathf.Sin(t * Mathf.Lerp(5.5f, 12f, combinedFactor)) * (4f + combinedFactor * 6f);
                            era1Forms[1].localRotation = Quaternion.Euler(0f, swimYaw, 0f);
                        }
                        break;

                    case 2: // Eucariota Endosimbiotico: nucleo rotando + 5 mitocondrias orbitales + pulso membranoso
                        if (eukaryoteNucleus != null)
                            eukaryoteNucleus.Rotate(new Vector3(14f, 44f, 12f) * dt, Space.Self);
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
                        if (_eukaryoteMembraneTf != null)
                        {
                            float eukPulse = Mathf.Sin(t * (2.8f + combinedFactor * 1.8f)) * 0.05f;
                            _eukaryoteMembraneTf.localScale = new Vector3(1f + eukPulse, 1f - eukPulse * 0.6f, 1f + eukPulse);
                        }
                        break;

                    case 3: // Diatomea Cristalina: giro prismatico multi-eje, precesion axial, pulso radial y contragiro de nucleo
                        float diatomRate = Mathf.Lerp(62f, 138f, combinedFactor) * (highFlow ? 1.35f : 1.0f) * (IsDashing ? 1.6f : 1.0f);
                        if (diatomCrystalMesh != null)
                        {
                            diatomCrystalMesh.Rotate(new Vector3(12f * dt, diatomRate * dt, 8f * dt), Space.Self);
                            float crystalPulse = 1.0f + Mathf.Sin(t * (3.6f + combinedFactor * 3.0f)) * 0.055f;
                            diatomCrystalMesh.localScale = Vector3.one * crystalPulse;
                        }
                        if (_diatomSecondaryTf != null)
                        {
                            _diatomSecondaryTf.Rotate(Vector3.up, -dt * diatomRate * 1.25f, Space.Self);
                            float innerPulse = 1.0f + Mathf.Cos(t * (4.4f + combinedFactor * 2.5f)) * 0.09f;
                            _diatomSecondaryTf.localScale = Vector3.one * innerPulse;
                        }
                        if (era1Forms != null && era1Forms.Length > 3 && era1Forms[3] != null)
                        {
                            float tiltPitch = Mathf.Sin(t * 2.3f) * (5f + combinedFactor * 6f);
                            float tiltRoll = Mathf.Cos(t * 1.9f) * (4f + combinedFactor * 5f) - turnBias * 0.7f;
                            era1Forms[3].localRotation = Quaternion.Euler(tiltPitch, 0f, tiltRoll);
                        }
                        break;
                }
            }
            else
            {
                CacheEra1And2FormFallbacks();
                switch (stage)
                {
                    case 0: // Colonia Volvox: rotacion colonial rodante + micro-esferas hijas orbitando en contrafase
                        if (_volvoxOuterTf != null)
                        {
                            float rollRate = Mathf.Lerp(26f, 84f, combinedFactor) * (IsDashing ? 1.6f : 1.0f);
                            _volvoxOuterTf.Rotate(new Vector3(rollRate * 0.65f, rollRate * 0.90f, rollRate * 0.35f) * dt, Space.Self);
                            float vPulse = 1.0f + Mathf.Sin(t * 2.8f) * 0.04f;
                            if (_volvoxOuterTf != era2Forms[0])
                                _volvoxOuterTf.localScale = Vector3.one * vPulse;
                        }
                        if (volvoxSubSpheres != null)
                        {
                            float subRate = Mathf.Lerp(1.5f, 3.2f, combinedFactor);
                            for (int i = 0; i < volvoxSubSpheres.Length; i++)
                            {
                                Transform s = volvoxSubSpheres[i];
                                if (s == null) continue;
                                float ang = t * subRate + (i / 8f) * Mathf.PI * 2f;
                                float phi = (i % 3 - 1) * 0.55f + Mathf.Sin(t * 1.4f + i) * 0.25f;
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

                    case 2: // Nudibranquio Abisal: 10 cerata desplegadas en onda viajera + ondulacion peristaltica visible desde arriba
                        float nudiRate = IsDashing ? 16.5f : (5.8f + combinedFactor * 4.8f);
                        float bodyRate = IsDashing ? 13.5f : (4.8f + combinedFactor * 4.2f);
                        if (nudibranchCerata != null)
                        {
                            float baseOutwardZ = IsDashing ? -62f : -48f;
                            for (int i = 0; i < nudibranchCerata.Length; i++)
                            {
                                Transform c = nudibranchCerata[i];
                                if (c == null) continue;
                                float side = (i % 2 == 0) ? 1f : -1f;
                                int pair = i / 2;
                                float phase = t * nudiRate - pair * 0.85f;
                                float pitchWave = (IsDashing ? -28f : -8f) + Mathf.Sin(phase) * (IsDashing ? 28f : (24f + combinedFactor * 12f));
                                float rollWave = side * (baseOutwardZ + Mathf.Cos(phase) * (IsDashing ? 22f : (22f + combinedFactor * 10f)));
                                float yawWave = side * (22f + Mathf.Sin(phase + 0.5f) * 18f) - turnBias * 0.75f;
                                c.localRotation = Quaternion.Euler(pitchWave, yawWave, rollWave);
                                float sPulse = 1.05f * (1f + Mathf.Sin(phase) * 0.10f);
                                c.localScale = new Vector3(sPulse, sPulse, sPulse);
                            }
                        }
                        if (_nudibranchBodyTf != null)
                        {
                            float yawFlex = Mathf.Sin(t * bodyRate) * (11.5f + combinedFactor * 10.5f) - turnBias * 0.85f;
                            float pitchFlex = Mathf.Sin(t * bodyRate * 1.15f + 0.6f) * (5.5f + combinedFactor * 4.5f);
                            float rollFlex = Mathf.Cos(t * bodyRate) * (9.0f + combinedFactor * 6.5f);
                            _nudibranchBodyTf.localRotation = Quaternion.Euler(pitchFlex, yawFlex, rollFlex);
                            float swimPulse = Mathf.Sin(t * bodyRate);
                            _nudibranchBodyTf.localScale = new Vector3(
                                1.05f * (1f - swimPulse * 0.065f),
                                1.05f * (1f + swimPulse * 0.055f),
                                1.05f * (1f + swimPulse * 0.085f));
                        }
                        if (era2Forms != null && era2Forms.Length > 2 && era2Forms[2] != null)
                        {
                            era2Forms[2].localRotation = Quaternion.Euler(
                                Mathf.Sin(t * bodyRate * 0.85f) * 4.0f,
                                Mathf.Sin(t * bodyRate) * (5.5f + combinedFactor * 4.5f),
                                Mathf.Cos(t * bodyRate) * 4.5f);
                        }
                        break;

                    case 3: // Anomalocaris Primordial: onda viajera 3D en 5 pares de lobulos + apendices prensiles + ondulacion de tronco y cola
                        float anomRate = IsDashing ? 19f : (7.2f + combinedFactor * 6.2f);
                        if (anomalocarisFins != null)
                        {
                            float finAmp = IsDashing ? 38f : (24f + combinedFactor * 10f);
                            for (int i = 0; i < anomalocarisFins.Length; i++)
                            {
                                Transform fin = anomalocarisFins[i];
                                if (fin == null) continue;
                                float side = (i % 2 == 0) ? -1f : 1f;
                                int pair = i / 2;
                                float wave = Mathf.Sin(t * anomRate - pair * 0.85f);
                                float yawSweep = side * ((IsDashing ? 26f : 12f) + wave * (11f + combinedFactor * 7f)) - turnBias * 0.8f;
                                float flapZ = wave * finAmp + side * turnBias * 0.8f;
                                fin.localRotation = Quaternion.Euler(wave * 8f, yawSweep, side * flapZ);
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
                                float oscYaw = Mathf.Sin(t * 7.5f * snapMult + i * 0.9f) * (14f + combinedFactor * 8f) * snapMult;
                                float oscPitch = Mathf.Cos(t * 6.0f * snapMult + i) * 10f;
                                arm.localRotation = Quaternion.Euler(oscPitch, side * ((IsDashing ? 4f : 16f) + oscYaw), 0f);
                            }
                        }
                        if (_anomalocarisBodyParts != null)
                        {
                            for (int b = 0; b < _anomalocarisBodyParts.Length; b++)
                            {
                                Transform bp = _anomalocarisBodyParts[b];
                                if (bp == null) continue;
                                float pitchWave = Mathf.Sin(t * anomRate - b * 0.9f) * (6.5f + combinedFactor * 5.5f);
                                float yawWave = Mathf.Cos(t * (anomRate * 0.5f) + b * 0.7f) * (4.5f + combinedFactor * 4.5f) - turnBias * 0.5f;
                                bp.localRotation = Quaternion.Euler(pitchWave, yawWave, 0f);
                            }
                        }
                        if (era2Forms != null && era2Forms.Length > 3 && era2Forms[3] != null)
                        {
                            float trunkYaw = Mathf.Sin(t * anomRate * 0.5f) * (4.0f + combinedFactor * 4.0f);
                            float trunkPitch = Mathf.Cos(t * anomRate * 0.5f) * (3.0f + combinedFactor * 3.0f);
                            era2Forms[3].localRotation = Quaternion.Euler(trunkPitch, trunkYaw, 0f);
                        }
                        break;
                }
            }
        }

        private void AnimateEra3ArticulatedSpecies(float dt, int stage, float speedFactor, float combinedFactor, float turnBias, float t)
        {
            float realFwdSpeed = IsLeaping ? 0f : _actualForwardSpeedXZ;
            if (!IsLeaping && realFwdSpeed >= 0.08f)
                _walkPhase += (realFwdSpeed * dt / 1.85f) * Mathf.PI * 2f;

            bool currentIsPbr = IsEra3FormPbr(stage);
            float sinStep = Mathf.Sin(_walkPhase);
            if (!currentIsPbr && !IsLeaping && realFwdSpeed > 0.65f && Mathf.Sign(sinStep) != Mathf.Sign(_prevWalkSin) && Mathf.Abs(sinStep) < 0.75f)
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
                    if (_era3FormIsPbr[0] && _era3PbrLocomotions[0] != null)
                    {
                        _era3PbrLocomotions[0].SetDashing(IsDashing && _dashChargeTimer <= 0f);
                        _era3PbrLocomotions[0].TickLocomotion(dt, speedFactor, turnBias / 8f, IsLeaping, _dashChargeTimer > 0f, 0f, realFwdSpeed);
                    }
                    else
                        AnimateLegSet(amphipodLegs, 8f);
                    break;
                case 1:
                    if (_era3FormIsPbr[1] && _era3PbrLocomotions[1] != null)
                    {
                        _era3PbrLocomotions[1].SetDashing(IsDashing && _dashChargeTimer <= 0f);
                        _era3PbrLocomotions[1].TickLocomotion(dt, speedFactor, turnBias / 8f, IsLeaping, _dashChargeTimer > 0f, 0f, realFwdSpeed);
                    }
                    else
                        AnimateLegSet(isopodLegs, 6f);
                    break;
                case 2:
                    if (_era3FormIsPbr[2] && _era3PbrLocomotions[2] != null)
                    {
                        _era3PbrLocomotions[2].SetDashing(IsDashing && _dashChargeTimer <= 0f);
                        _era3PbrLocomotions[2].TickLocomotion(dt, speedFactor, turnBias / 8f, IsLeaping, _dashChargeTimer > 0f, 0f, realFwdSpeed);
                    }
                    else
                    {
                        AnimateLegSet(salamanderLegs, 10f);
                        if (salamanderTail != null)
                        {
                            float tailYaw = Mathf.Sin(_walkPhase * 0.85f) * (12f + 16f * combinedFactor) - turnBias * 1.4f;
                            salamanderTail.localRotation = Quaternion.Euler(0f, tailYaw, 0f);
                        }
                    }
                    break;
                default:
                    if (_era3FormIsPbr[3] && _era3PbrLocomotions[3] != null)
                    {
                        _era3PbrLocomotions[3].SetDashing(IsDashing && _dashChargeTimer <= 0f);
                        _era3PbrLocomotions[3].TickLocomotion(dt, speedFactor, turnBias / 8f, IsLeaping, _dashChargeTimer > 0f, 0f, realFwdSpeed);
                    }
                    else
                    {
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
                bool era3 = _activeScale >= 3;
                _auraMpb.SetFloat("_ToxicPulse", toxicPulse);
                _auraMpb.SetFloat("_FlowBoost", era3 ? flowBoost * 0.16f : flowBoost);
                _auraMpb.SetFloat("_AscensionGlow", era3 ? 0f : ascensionGlow);
                if (era3)
                {
                    float absPulse = _absorbFlashTimer > 0f ? Mathf.Clamp01(_absorbFlashTimer / 0.35f) : 0f;
                    Color auraCol = Color.Lerp(PrimordiaPalette.Hex("#4A5D28"), PrimordiaPalette.Hex("#B88424"), 0.25f + absPulse * 0.45f);
                    _auraMpb.SetColor("_BaseColor", auraCol);
                    _auraMpb.SetFloat("_AlphaScale", Mathf.Lerp(0.06f, 0.15f, Mathf.Max(absPulse, flowBoost * 0.25f)));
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
                bool showMotes = _activeScale < 3;
                float t = Time.time * (flowBoost > 0.5f ? 1.45f : 0.75f);
                for (int i = 0; i < auraSensorMotes.Length; i++)
                {
                    Transform m = auraSensorMotes[i];
                    if (m == null) continue;
                    if (m.gameObject.activeSelf != showMotes)
                        m.gameObject.SetActive(showMotes);
                    if (!showMotes) continue;
                    float ang = t + (i / (float)auraSensorMotes.Length) * Mathf.PI * 2f;
                    float r = radius * (0.94f + 0.04f * Mathf.Sin(Time.time * 3f + i));
                    m.position = new Vector3(transform.position.x + Mathf.Cos(ang) * r, auraY + 0.04f, transform.position.z + Mathf.Sin(ang) * r);
                }
            }
        }
    }
}
