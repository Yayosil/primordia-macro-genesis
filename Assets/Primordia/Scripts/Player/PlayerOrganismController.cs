#pragma warning disable UAC0009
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
        private readonly Material[] _era3PathwayMats = new Material[4];
        private EvolutionBranch _lastAppliedBranch = (EvolutionBranch)(-1);
        private bool _lastAppliedHasSeal;
        public Color LastAppliedEra3BranchEmissionDebug { get; private set; }
        public int ActiveEra3StageDebug => _showcaseStageOverride >= 0
            ? _showcaseStageOverride
            : (EconomyManager.Instance != null ? EconomyManager.Instance.CurrentTaxonomicStage : 0);

        public static EvolutionBranch ResolveEffectiveVisualPathway(EconomyManager eco)
        {
            if (eco == null) return EvolutionBranch.None;
            int techPts = eco.TechAssimilationPoints;
            EvolutionBranch dom = eco.DominantBranch;
            if (dom == EvolutionBranch.ApexAerial)
            {
                int max = Mathf.Max(eco.SymbioticAffinity, Mathf.Max(eco.SeismicAffinity, eco.TechRadAffinity));
                if (max <= 0) return techPts >= 3 ? EvolutionBranch.TechRadioactive : EvolutionBranch.None;
                if (eco.TechRadAffinity == max) return EvolutionBranch.TechRadioactive;
                if (eco.SeismicAffinity == max) return EvolutionBranch.Seismic;
                return EvolutionBranch.Symbiotic;
            }
            if (dom == EvolutionBranch.None && techPts >= 3)
                return EvolutionBranch.TechRadioactive;
            return dom;
        }

        public static EvolutionBranch ResolveEra2SpacePathway(EconomyManager eco)
        {
            if (eco == null) return EvolutionBranch.Symbiotic;
            EvolutionBranch b = eco.LockedEvolutionBranch != EvolutionBranch.None
                ? eco.LockedEvolutionBranch
                : eco.DominantBranch;
            if (b == EvolutionBranch.Seismic || b == EvolutionBranch.TechRadioactive || b == EvolutionBranch.Symbiotic)
                return b;
            return EvolutionBranch.Symbiotic;
        }

        public static EvolutionBranch ResolveEra3Pathway(EconomyManager eco)
        {
            if (eco == null) return EvolutionBranch.Symbiotic;
            if (eco.LockedEvolutionBranch != EvolutionBranch.None)
                return eco.LockedEvolutionBranch;
            EvolutionBranch dom = eco.DominantBranch;
            if (dom == EvolutionBranch.Seismic || dom == EvolutionBranch.TechRadioactive || dom == EvolutionBranch.Symbiotic)
                return dom;
            return EvolutionBranch.Symbiotic;
        }

        public static bool IsSymbioticPacifistNow(EconomyManager eco, int scaleIndex)
        {
            if (scaleIndex < 2) return false;
            EvolutionBranch br = scaleIndex == 2 ? ResolveEra2SpacePathway(eco) : ResolveEra3Pathway(eco);
            return br == EvolutionBranch.Symbiotic;
        }

        private float _smoothedEra3FormGrowth = 1.0f;
        private float _radIncompatibleBannerCooldown;
        private float _biomechAuraTickTimer;
        private float _biomechAuraSmokeTimer;
        private float _biomechOverloadTimer;
        private float _biomechOverloadRadius = 9.5f;
        public float CurrentEra3FormGrowthDebug => _smoothedEra3FormGrowth;
        public float CurrentFlightBankRollDebug => _flightBankRoll;
        public Vector3 CurrentVisualLocalScaleDebug => visualRoot != null ? visualRoot.localScale : Vector3.one;
        public bool IsBloodFrenzyActiveDebug { get; private set; }
        public bool IsBiomechOverloadActiveDebug => _biomechOverloadTimer > 0f;
        public bool IsBiomechPassiveAuraActiveDebug =>
            _activeScale >= 3 && ResolveEra3Pathway(EconomyManager.Instance) == EvolutionBranch.TechRadioactive && !IsRespawning;
        public float CurrentBiomechAuraRadiusDebug =>
            _biomechOverloadTimer > 0f ? _biomechOverloadRadius : 5.4f;

        // Estados procedurales de 3 tiempos (Anticipacion -> Descarga -> Recuperacion elastica)
        private float _spineWindupTimer;
        private bool _spineWindupPending;
        private bool _spineWindupIsEra3;
        private int _spineWindupLevel;
        private float _spineWindupRadius;
        private float _abilityRecoilTimer;
        private float _suctionPulseTimer;
        private float _suctionSecondRingPendingTimer;
        private bool _suctionSecondRingPending;
        private Vector3 _suctionSecondRingOrigin;
        private float _suctionSecondRingRadius;
        private float _broodDilateTimer;
        private float _electroContractTimer;
        private float _voltaicVibeTimer;
        private float _leapTakeoffSquashTimer;
        private float _leapLandSquashTimer;
        private float _dashBankRoll;
        private float _dashMistTrailTimer;
        private Mesh _era3ContactShadowMesh;
        private Texture2D _corrosivePocketTex;
        private Texture2D _venomGlowTex;

        public void TriggerDashImpactRecoil(Vector3 awayDir)
        {
            _squashTimer = Mathf.Max(_squashTimer, 0.14f);
            _abilityRecoilTimer = Mathf.Max(_abilityRecoilTimer, 0.14f);
            OrbitalCameraRig.Instance?.AddCameraShake(0.18f, 0.14f);
        }

        public bool TryGetActiveEra3BoundsMinYDebug(out float minY, out float groundY)
        {
            minY = 0f;
            groundY = GroundYAt(transform.position);
            int stage = _showcaseStageOverride >= 0
                ? _showcaseStageOverride
                : (EconomyManager.Instance != null ? EconomyManager.Instance.CurrentTaxonomicStage : 0);
            if (_activeScale < 3 || era3Forms == null || stage < 0 || stage >= era3Forms.Length || era3Forms[stage] == null)
                return false;
            Renderer[] rends = era3Forms[stage].GetComponentsInChildren<Renderer>(true);
            bool has = false;
            float best = float.MaxValue;
            for (int i = 0; i < rends.Length; i++)
            {
                Renderer r = rends[i];
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
                if (r is SkinnedMeshRenderer smr && smr.sharedMesh != null)
                {
                    Mesh baked = new Mesh();
                    smr.BakeMesh(baked, true);
                    Vector3[] verts = baked.vertices;
                    Matrix4x4 mat = Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
                    for (int v = 0; v < verts.Length; v++)
                    {
                        float wy = mat.MultiplyPoint3x4(verts[v]).y;
                        if (wy < best) { best = wy; has = true; }
                    }
                    DestroyImmediate(baked);
                }
                else
                {
                    float wy = r.bounds.min.y;
                    if (wy < best) { best = wy; has = true; }
                }
            }
            if (!has) return false;
            minY = best;
            return true;
        }

        public float GetEra3FormGrowthMultiplier(int stage, bool apexVisual)
        {
            if (_activeScale < 3) return 1.0f;
            if (apexVisual) return 1.38f;
            return stage switch
            {
                0 => 1.00f,
                1 => 1.10f,
                2 => 1.22f,
                _ => 1.35f
            };
        }

        public void SnapEra3FormGrowthForQA(int stage)
        {
            _smoothedEra3FormGrowth = GetEra3FormGrowthMultiplier(stage, IsApexVisualActive);
            ApplyProgressiveMorphology(0.016f);
        }

        public static Color GetUnifiedPathwayColor(EvolutionBranch effectiveBranch)
        {
            return effectiveBranch switch
            {
                EvolutionBranch.Symbiotic => new Color(0.12f, 0.96f, 0.78f, 1f),
                EvolutionBranch.Seismic => new Color(0.788f, 0.290f, 0.282f, 1f),
                EvolutionBranch.TechRadioactive => new Color(0.48f, 1.00f, 0.12f, 1f),
                _ => new Color(0.18f, 0.90f, 0.82f, 1f)
            };
        }

        public static readonly Color ApexGoldColor = new Color(1.00f, 0.78f, 0.24f, 1f);
        private static readonly Color ApexChampagneColor = new Color(1.00f, 0.93f, 0.72f, 1f);

        private bool? _devApexVisualOverride;
        private bool _lastAppliedApexVisual;
        private readonly Vector3[][] _era3DorsalSpinePoints = new Vector3[4][];
        private readonly Vector3[][] _era3LeftFlankPoints = new Vector3[4][];
        private readonly Vector3[][] _era3RightFlankPoints = new Vector3[4][];
        private readonly bool[] _era3DorsalSpineValid = new bool[4];

        public bool IsApexVisualActive
        {
            get
            {
                if (_activeScale < 3) return false;
                if (_devApexVisualOverride.HasValue) return _devApexVisualOverride.Value;
                EconomyManager eco = EconomyManager.Instance;
                return eco != null && eco.SecretFlightUnlocked && (ActiveEra3StageDebug >= 3 || IsAirborneFlight);
            }
        }

        public bool IsVolcanicSeismicActiveDebug =>
            _activeScale >= 3 && !IsApexVisualActive && ResolveEffectiveVisualPathway(EconomyManager.Instance) == EvolutionBranch.Seismic;

        public void SetDevApexVisualOverride(bool? overrideState)
        {
            _devApexVisualOverride = overrideState;
            ForceRefreshAssimilationVisuals();
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        public void ForceRefreshDevFormVisuals(int stage, bool snapGroundAndScale = true)
        {
            int clamped = Mathf.Clamp(stage, 0, 3);
            _showcaseStageOverride = -1;
            _lastActiveStage = -1;
            if (_activeScale >= 3)
                EnsureEra3PbrFormsInstalled();
            if (snapGroundAndScale)
            {
                _smoothedEra3FormGrowth = _activeScale >= 3
                    ? GetEra3FormGrowthMultiplier(clamped, IsApexVisualActive)
                    : 1.0f;
                // Re-alinear suavemente la altura al suelo en Era III (incluyendo Salamandra Forma 3)
                if (_activeScale >= 3 && !IsAirborneFlight && !IsLeaping)
                {
                    Vector3 pos = transform.position;
                    pos.y = GroundYAt(pos);
                    transform.position = pos;
                }
            }
            ApplyProgressiveMorphology(0.016f);
            ForceRefreshAssimilationVisuals();
            UpdateAbsorptionAuraVisual();
        }
#endif

        public Vector3[] GetEra3DorsalSpinePointsDebug(int stage)
        {
            if (stage < 0 || stage >= _era3DorsalSpinePoints.Length) return null;
            return _era3DorsalSpinePoints[stage];
        }

        public void GetSeismicSpikeUpDotsDebug(out float minDot, out float avgDot, out int activeCount)
        {
            minDot = 1f;
            float sum = 0f;
            activeCount = 0;
            Vector3 playerUp = transform.up.normalized;
            Vector3 localTipDir = new Vector3(0f, 1f, -0.03f).normalized;
            for (int i = 0; i < _seismicSpikes.Length; i++)
            {
                Transform sp = _seismicSpikes[i];
                if (sp == null || !sp.gameObject.activeInHierarchy) continue;
                Vector3 tipDirWS = sp.TransformDirection(localTipDir).normalized;
                float d = Vector3.Dot(tipDirWS, playerUp);
                if (d < minDot) minDot = d;
                sum += d;
                activeCount++;
            }
            avgDot = activeCount > 0 ? sum / activeCount : 0f;
            if (activeCount == 0) minDot = 0f;
        }

        // Bloque 3: Acoples visuales de Asimilacion Biomecanica / Sismica / Simbiotica (siluetas cenitales inconfundibles)
        private Transform _assimRigRoot;
        private GameObject _biomechAttachRoot;
        private GameObject _seismicAttachRoot;
        private GameObject _symbioticAttachRoot;
        private readonly Transform[] _seismicSpikes = new Transform[14];
        private Transform _seismicEmberPsTf;
        private ParticleSystem _apexGoldParticles;
        private readonly List<Transform> _symbioticFilaments = new List<Transform>(8);
        private readonly List<Quaternion> _symbioticBaseRots = new List<Quaternion>(8);
        private readonly List<Mesh> _assimProceduralMeshes = new List<Mesh>(6);
        private Material _matMetalDark;
        private Material _matAcidConduit;
        private Material _matSeismicChitin;
        private Material _matSeismicObsidian;
        private Material _matSymbioticGlow;
        private Material _matSymbioticCapTop;
        private Material _assimParticleMat;
        private Texture2D _assimParticleTex;
        private MaterialPropertyBlock _assimMpb;
        public string ActiveAssimilationVisualDebug { get; private set; } = "None";

        // Bloque 4: Vuelo Secreto (alas 3D de Tripo + BioWingFlex + banking + estelas)
        private GameObject _wingsRoot;
        private Transform _leftWingPivot;
        private Transform _rightWingPivot;
        private MeshRenderer _leftWingMr;
        private MeshRenderer _rightWingMr;
        private TrailRenderer _leftWingTrail;
        private TrailRenderer _rightWingTrail;
        private Material _wingFlexMat;
        private Material _wingTrailMat;
        private MaterialPropertyBlock _wingMpb;
        private float _wingFold01 = 1f;
        private float _flightBankRoll;
        private float _flightPitch;
        private bool _usingTripoWings;
        private Mesh _wingMembraneMeshL;
        private Mesh _wingMembraneMeshR;
        private Material _wingMembraneMat;
        private Material _wingRibMat;
        private Texture2D _wingMembraneTex;
        private float _eKeyHoldTimer;
        private float _wingImpulseNormalized = 1.0f;
        private bool _isGlidingDescent;
        private float _wingFlapPhase;
        public bool IsSecretFlying { get; private set; }
        public bool IsAirborneFlight => IsSecretFlying || _isGlidingDescent;
        public float WingImpulseNormalized => _wingImpulseNormalized;
        public float CurrentFlightAltitude { get; private set; }
        public bool AreFlightWingsVisibleDebug => _wingsRoot != null && _wingsRoot.activeInHierarchy;
        public bool IsUsingTripoWingsDebug => _usingTripoWings;
        public bool DebugHoldFlightKey { get; set; }
        public bool DevInfiniteWingImpulse { get; set; }
        public bool DevGodMode { get; set; }

        // Eco somático y espiral de ADN al asimilar una mutación permanente
        private float _dnaEchoTimer;
        private Color _dnaEchoColor = Color.white;
        private ParticleSystem _dnaEchoParticles;
        private Material _dnaEchoMat;
        public bool IsDnaEchoActiveDebug => _dnaEchoTimer > 0f;
        public int DnaEchoParticleCountDebug => _dnaEchoParticles != null ? _dnaEchoParticles.particleCount : 0;

        // Radiación ambiental en núcleos de Ruinas Post-Humanas (Era III)
        public bool IsInRadioactiveZone { get; private set; }
        public float LastRadiationMitigationDebug { get; private set; }
        public double LastRadiationDrainDebug { get; private set; }
        public float RadiationDanger01 { get; private set; }
        private float _radDrainTimer;
        private float _radLethalExposureTimer;
        private float _radWarnAudioTimer;
        private float _radDamageParticleTimer;

        // Bono Simbiótico +50% velocidad hacia comida (ks_sym_venom_swarm, Era II y III)
        private float _symFoodSpeedMult = 1.0f;
        private float _symFoodGraceTimer;
        public float SymbioticFoodSpeedMultiplierDebug => _symFoodSpeedMult;
        public bool IsSymbioticFoodSpeedActive => _symFoodSpeedMult > 1.08f;
        public void NotifyPlayerNutrientConsumed()
        {
            if (EconomyManager.Instance != null && EconomyManager.Instance.HasSymbioticFoodSpeedBoost)
                _symFoodGraceTimer = 0.16f;
        }

        // Racha Depredadora (sobrecalentamiento progresivo 0..3, ventana 9.0s) + hebras carmesi de sangre
        public const float PredatoryStreakWindowSeconds = 9.0f;
        private int _predatoryKillStreak;
        private float _predatoryStreakTimer;
        private float _predatoryHeat01;
        private float _lastAppliedPredHeat01;
        private float _predatoryEmberTimer;
        private const int BloodTrailCount = 4;
        private const int BloodTrailSegments = 14;
        private Transform _bloodTrailRoot;
        private readonly LineRenderer[] _bloodTrails = new LineRenderer[BloodTrailCount];
        private readonly Vector3[] _bloodTargetBuf = new Vector3[BloodTrailCount];
        private readonly Vector3[] _bloodTrailPtsBuf = new Vector3[BloodTrailSegments];
        private Material _bloodTrailMat;

        public int PredatoryKillStreakDebug => _predatoryKillStreak;
        public float PredatoryHeat01Debug => _predatoryHeat01;
        public float PredatorySpineCooldownMultiplier => 1.0f - (Mathf.Clamp(_predatoryKillStreak, 0, 3) / 3.0f) * 0.25f;
        public float PredatoryDashPowerMultiplier => 1.0f + (Mathf.Clamp(_predatoryKillStreak, 0, 3) / 3.0f) * 0.30f;
        public int ActiveBloodTrailCountDebug
        {
            get
            {
                int c = 0;
                for (int i = 0; i < _bloodTrails.Length; i++)
                    if (_bloodTrails[i] != null && _bloodTrails[i].gameObject.activeSelf) c++;
                return c;
            }
        }
        public void NotifyPredatoryHuntKill()
        {
            if (_activeScale < 3) return;
            _predatoryKillStreak = Mathf.Min(3, _predatoryKillStreak + 1);
            _predatoryStreakTimer = PredatoryStreakWindowSeconds;
        }
        public void ResetPredatoryStreakForQADebug()
        {
            _predatoryKillStreak = 0;
            _predatoryStreakTimer = 0f;
            _predatoryHeat01 = 0f;
        }

        // Floracion Simbiotica (10s tras absorber 1.2s lluvia de un Nodo Madre) + rebote en Coloso
        public const float SymbioticBloomChargeDuration = 1.2f;
        public const float SymbioticBloomActiveDuration = 10.0f;
        private float _symBloomChargeTimer;
        private float _symBloomActiveTimer;
        private float _symBloomSporeTimer;
        private float _lastAppliedSymBloom01;
        private float _goldenLeapSporeTrailTimer;
        public bool IsSymbioticBloomActiveDebug => _symBloomActiveTimer > 0f;
        public float SymbioticBloomRemainingDebug => _symBloomActiveTimer;
        public float LastColossusReboundPeakHeightDebug { get; private set; }
        public void AdvanceSymbioticBloomForQADebug(float seconds)
        {
            if (seconds > 0f)
                _symBloomActiveTimer = Mathf.Max(0f, _symBloomActiveTimer - seconds);
        }

        // Aterrizaje electromagnetico + rastro ionizado Biomecanico
        private bool _leapLaunchedWhileBiomechCharged;
        private float _ionizedBrushTimer;
        public int TotalBiomechEmLandingsDebug { get; private set; }
        public int TotalIonizedBrushSparksDebug { get; private set; }

        // Plataformas one-way sobre hongos y trampolines
        private bool _isPerchedOnColossalCap;
        public bool IsPerchedOnMushroomCapDebug => _isPerchedOnCap;
        public bool IsPerchedOnColossalCapDebug => _isPerchedOnCap && _isPerchedOnColossalCap;
        public int TotalTrampolineBouncesDebug { get; private set; }
        public float LastTrampolineBouncePeakHeightDebug { get; private set; }

        // Absorción azul/plateada Simbiótica cerca de Nodos Madre (Era III, 100% diegético)
        private float _symNodeAbsorb01;
        private float _lastAppliedSymAbsorb01;
        private ParticleSystem _symNodeAbsorbPs;
        private Material _symNodeAbsorbMat;
        private Texture2D _symNodeAbsorbTex;
        private readonly ParticleSystem.Particle[] _symAbsorbBuf = new ParticleSystem.Particle[48];
        private float _symAbsorbEmitAccum;
        public float SymNodeAbsorptionIntensityDebug => _symNodeAbsorb01;
        public int SymNodeAbsorptionParticleCountDebug => _symNodeAbsorbPs != null ? _symNodeAbsorbPs.particleCount : 0;

        // Recargador Radiactivo Biomecánico (Era III: 10s activo / 10s CD + estelas transparentes, 100% diegético)
        public const float BiomechChargeChannelDuration = 1.0f;
        public const float BiomechEnergyActiveDuration = 10.0f;
        public const float BiomechEnergyCooldownDuration = 10.0f;
        public const float BiomechEnergySpeedMult = 1.25f;
        public const float BiomechEnergyLeapHeightMult = 1.38f;
        private const int BiomechTrailCount = 6;
        private const int BiomechTrailSegments = 14;
        private float _biomechRadApproachMult = 1.0f;
        private bool _biomechCharging;
        private float _biomechChargeProgress;
        private float _biomechEnergyActiveTimer;
        private float _biomechEnergyCooldownTimer;
        private Vector3 _biomechChargeSourceCenter;
        private float _biomechTrailFlowFade;
        private float _lastAppliedBiomechGlow01;
        private Transform _biomechEnergyTrailRoot;
        private readonly LineRenderer[] _biomechEnergyTrails = new LineRenderer[BiomechTrailCount];
        private readonly Vector3[] _biomechTrailPtsBuf = new Vector3[BiomechTrailSegments];
        private Material _biomechEnergyTrailMat;
        private Texture2D _biomechEnergyTrailTex;

        public float BiomechRadApproachSpeedMultDebug => _biomechRadApproachMult;
        public bool IsBiomechEnergyChargingDebug => _biomechCharging;
        public bool IsBiomechEnergyChargedDebug => _biomechEnergyActiveTimer > 0f;
        public float BiomechEnergyActiveRemainingDebug => _biomechEnergyActiveTimer;
        public float BiomechEnergyCooldownRemainingDebug => _biomechEnergyCooldownTimer;
        public float BiomechEnergyGlow01Debug => GetBiomechEnergyGlow01();
        public float LastLeapPeakHeightDebug { get; private set; }
        public int ActiveBiomechChargeTrailCountDebug
        {
            get
            {
                int c = 0;
                for (int i = 0; i < _biomechEnergyTrails.Length; i++)
                    if (_biomechEnergyTrails[i] != null && _biomechEnergyTrails[i].gameObject.activeSelf) c++;
                return c;
            }
        }

        private float GetBiomechEnergyGlow01()
        {
            if (_biomechEnergyActiveTimer > 0f)
                return Mathf.Clamp01(_biomechEnergyActiveTimer / BiomechEnergyActiveDuration);
            if (_biomechCharging)
                return Mathf.Lerp(0.20f, 0.85f, Mathf.Clamp01(_biomechChargeProgress));
            return 0f;
        }

        public void AdvanceBiomechEnergyTimersForQADebug(float seconds)
        {
            if (seconds <= 0f) return;
            if (_biomechEnergyActiveTimer > 0f)
            {
                float rem = _biomechEnergyActiveTimer - seconds;
                if (rem <= 0f)
                {
                    _biomechEnergyActiveTimer = 0f;
                    _biomechEnergyCooldownTimer = BiomechEnergyCooldownDuration;
                }
                else
                {
                    _biomechEnergyActiveTimer = rem;
                }
            }
            else if (_biomechEnergyCooldownTimer > 0f)
            {
                _biomechEnergyCooldownTimer = Mathf.Max(0f, _biomechEnergyCooldownTimer - seconds);
            }
        }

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
        public float Era3BorderFactor01 { get; private set; }
        public float LethalZoneProgress01 { get; private set; }
        public bool IsRespawning { get; private set; }
        public float CurrentSpeed { get; private set; }
        public bool IsDashing => _dashActiveTimer > 0f;
        public bool IsDashKnockbackActive => (IsDashing || _dashKnockbackGraceTimer > 0f) && DashLevel >= 4;
        public float DashKnockbackStrength => IsDashKnockbackActive ? Mathf.Lerp(14f, 22f, Mathf.Clamp01((DashLevel - 4) / 1f)) : 0f;
        public int DashAbilityLevel => DashLevel;
        public bool IsSlipstreaming => _slipstreamTimer > 0f || _dashActiveTimer > 0f;
        public bool IsInvulnerable => DevGodMode || _invulnTimer > 0f || _silentProtectionTimer > 0f;
        public void HealToFullDev()
        {
            _lethalExposureTimer = 0f;
            LethalZoneProgress01 = 0f;
            IsInLethalZone = false;
            _wingImpulseNormalized = 1.0f;
            _invulnTimer = Mathf.Max(_invulnTimer, 0.35f);
            _absorbFlashTimer = 0.45f;
        }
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

        public bool IsDashBlockedByToxicZone =>
            IsInToxicZone && (EconomyManager.Instance == null || EconomyManager.Instance.ResistanceLevel < 1);

        public event System.Action VortexLockedAttempted;
        public event System.Action DashBlockedByToxicAttempted;
        public event System.Action RadiationIncompatibleAttempted;
        public event System.Action PlayerLethalDeathStarted;
        public event System.Action PlayerRespawnedAtCenter;

        // Pools ligeros de VFX: Descarga de Espinas (#C94A48) y Rayos azul neon (#38E8FF) de Pulso Electrolitico / Era III Biomecanica (0 PointLights)
        private sealed class SpineProjectile
        {
            public GameObject go;
            public Transform tf;
            public TrailRenderer trail;
            public Vector3 origin;
            public Vector3 dir;
            public float speed;
            public float elapsed;
            public float duration;
            public float launchDelay;
            public bool launched;
            public float baseScale;
            public float sizeMult = 1f;
            public bool active;
        }
        private readonly List<SpineProjectile> _spinePool = new List<SpineProjectile>(18);
        private Transform _spinePoolRoot;
        private Material _spineMat;
        private Material _spineTrailMat;
        private Texture2D _spineGradTex;
        private Mesh _spineMesh;
        private const int BiomechBoltCount = 8;
        private const int BiomechForkBoltCount = 6;
        private const int BiomechAuraBoltCount = 5;
        private const int BiomechTargetArcCount = 6;
        private readonly LineRenderer[] _biomechBolts = new LineRenderer[BiomechBoltCount];
        private readonly LineRenderer[] _biomechForkBolts = new LineRenderer[BiomechForkBoltCount];
        private readonly LineRenderer[] _biomechAuraBolts = new LineRenderer[BiomechAuraBoltCount];
        private readonly float[] _biomechAuraBoltTimers = new float[BiomechAuraBoltCount];
        private readonly bool[] _biomechAuraBoltVisible = new bool[BiomechAuraBoltCount];
        private readonly LineRenderer[] _biomechTargetArcs = new LineRenderer[BiomechTargetArcCount];
        private readonly List<Vector3> _arcTargetBuffer = new List<Vector3>(16);
        private float _biomechTargetArcTimer;
        private Transform _biomechBoltRoot;
        private Material _biomechBoltMat;
        private Gradient _biomechBoltGrad;
        private float _electrolyticVfxRemaining;
        private Vector3 _electrolyticVfxCenter;
        private float _electrolyticVfxRadius;
        private float _biomechBoltJitterTimer;
        public int ActiveSpineVolleyCountDebug
        {
            get
            {
                int c = 0;
                for (int i = 0; i < _spinePool.Count; i++)
                    if (_spinePool[i].active) c++;
                return c;
            }
        }
        public int ActiveBiomechLightningBoltsDebug
        {
            get
            {
                int c = 0;
                for (int i = 0; i < _biomechBolts.Length; i++)
                    if (_biomechBolts[i] != null && _biomechBolts[i].gameObject.activeSelf) c++;
                for (int i = 0; i < _biomechAuraBolts.Length; i++)
                    if (_biomechAuraBolts[i] != null && _biomechAuraBolts[i].gameObject.activeSelf) c++;
                return c;
            }
        }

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
            for (int i = 0; i < _era3PbrLocomotions.Length; i++)
            {
                if (_era3PbrLocomotions[i] != null)
                    _era3PbrLocomotions[i].OnFootPlant -= OnEra3PlayerFootPlant;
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
            if (_era3ContactShadowMesh != null) Destroy(_era3ContactShadowMesh);
            if (_era3ContactShadowTf != null) Destroy(_era3ContactShadowTf.gameObject);
            if (_spinePoolRoot != null) Destroy(_spinePoolRoot.gameObject);
            if (_spineMat != null) Destroy(_spineMat);
            if (_spineTrailMat != null) Destroy(_spineTrailMat);
            if (_spineMesh != null) Destroy(_spineMesh);
            if (_spineGradTex != null) Destroy(_spineGradTex);
            if (_biomechBoltRoot != null) Destroy(_biomechBoltRoot.gameObject);
            if (_biomechBoltMat != null) Destroy(_biomechBoltMat);
            if (_symNodeAbsorbPs != null) Destroy(_symNodeAbsorbPs.gameObject);
            if (_symNodeAbsorbMat != null) Destroy(_symNodeAbsorbMat);
            if (_symNodeAbsorbTex != null) Destroy(_symNodeAbsorbTex);
            if (_biomechEnergyTrailRoot != null) Destroy(_biomechEnergyTrailRoot.gameObject);
            if (_biomechEnergyTrailMat != null) Destroy(_biomechEnergyTrailMat);
            if (_biomechEnergyTrailTex != null) Destroy(_biomechEnergyTrailTex);
            if (_bloodTrailRoot != null) Destroy(_bloodTrailRoot.gameObject);
            if (_bloodTrailMat != null) Destroy(_bloodTrailMat);
            if (_venomCloudRoot != null) Destroy(_venomCloudRoot.gameObject);
            if (_venomGlowTex != null) Destroy(_venomGlowTex);
            if (_e3MotionLineMat != null) Destroy(_e3MotionLineMat);
            if (_corrosivePocketRoot != null) Destroy(_corrosivePocketRoot.gameObject);
            if (_corrosivePocketTex != null) Destroy(_corrosivePocketTex);
            if (_mossFootprintRoot != null) Destroy(_mossFootprintRoot.gameObject);
            for (int i = 0; i < _era3PbrLocomotions.Length; i++)
            {
                if (_era3PbrLocomotions[i] != null)
                    _era3PbrLocomotions[i].OnFootPlant -= OnEra3PlayerFootPlant;
            }
            if (_matMetalDark != null) Destroy(_matMetalDark);
            if (_matAcidConduit != null) Destroy(_matAcidConduit);
            if (_matSeismicChitin != null) Destroy(_matSeismicChitin);
            if (_matSeismicObsidian != null) Destroy(_matSeismicObsidian);
            if (_matSymbioticGlow != null) Destroy(_matSymbioticGlow);
            if (_matSymbioticCapTop != null) Destroy(_matSymbioticCapTop);
            if (_assimParticleMat != null) Destroy(_assimParticleMat);
            if (_assimParticleTex != null) Destroy(_assimParticleTex);
            for (int i = 0; i < _assimProceduralMeshes.Count; i++)
                if (_assimProceduralMeshes[i] != null) Destroy(_assimProceduralMeshes[i]);
            _assimProceduralMeshes.Clear();
            if (_wingFlexMat != null) Destroy(_wingFlexMat);
            if (_wingTrailMat != null) Destroy(_wingTrailMat);
            if (_wingMembraneMat != null) Destroy(_wingMembraneMat);
            if (_wingRibMat != null) Destroy(_wingRibMat);
            if (_wingMembraneTex != null) Destroy(_wingMembraneTex);
            if (_wingMembraneMeshL != null) Destroy(_wingMembraneMeshL);
            if (_wingMembraneMeshR != null) Destroy(_wingMembraneMeshR);
            for (int i = 0; i < _era3PathwayMats.Length; i++)
            {
                if (_era3PathwayMats[i] != null) Destroy(_era3PathwayMats[i]);
                _era3PathwayMats[i] = null;
            }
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
            _isPerchedOnColossalCap = false;
            _perchedCapY = 0f;
            _predatoryKillStreak = 0;
            _predatoryStreakTimer = 0f;
            _predatoryHeat01 = 0f;
            _lastAppliedPredHeat01 = 0f;
            _predatoryEmberTimer = 0f;
            DeactivatePredatoryBloodTrails();
            _symBloomChargeTimer = 0f;
            _symBloomActiveTimer = 0f;
            _symBloomSporeTimer = 0f;
            _lastAppliedSymBloom01 = 0f;
            _goldenLeapSporeTrailTimer = 0f;
            _leapLaunchedWhileBiomechCharged = false;
            _ionizedBrushTimer = 0f;
            _prevWalkSin = 0f;
            _actualHorizontalSpeedXZ = 0f;
            _actualForwardSpeedXZ = 0f;
            _skidCooldown = 0f;
            CurrentLeapHeightOffset = 0f;
            IsSecretFlying = false;
            _isGlidingDescent = false;
            _eKeyHoldTimer = 0f;
            _wingImpulseNormalized = 1.0f;
            CurrentFlightAltitude = 0f;
            DebugHoldFlightKey = false;
            if (_wingsRoot != null) _wingsRoot.SetActive(false);
            if (_apexGoldParticles != null)
            {
                var emApex = _apexGoldParticles.emission;
                emApex.enabled = false;
                _apexGoldParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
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
            StopAllCoroutines();
            _lethalExposureTimer = 0f;
            _radLethalExposureTimer = 0f;
            RadiationDanger01 = 0f;
            _symFoodSpeedMult = 1.0f;
            _symFoodGraceTimer = 0f;
            _symNodeAbsorb01 = 0f;
            _lastAppliedSymAbsorb01 = 0f;
            _symAbsorbEmitAccum = 0f;
            if (_symNodeAbsorbPs != null) _symNodeAbsorbPs.Clear();
            _biomechRadApproachMult = 1.0f;
            _biomechCharging = false;
            _biomechChargeProgress = 0f;
            _biomechEnergyActiveTimer = 0f;
            _biomechEnergyCooldownTimer = 0f;
            _biomechTrailFlowFade = 0f;
            _lastAppliedBiomechGlow01 = 0f;
            DeactivateBiomechEnergyTrails();
            _spineWindupPending = false;
            _spineWindupTimer = 0f;
            if (_seismicAttachRoot != null) _seismicAttachRoot.transform.localScale = Vector3.one;
            ApplySpineWindupMpb(0f, clear: true);
            _abilityRecoilTimer = 0f;
            _suctionPulseTimer = 0f;
            _suctionSecondRingPending = false;
            _broodDilateTimer = 0f;
            _electroContractTimer = 0f;
            _voltaicVibeTimer = 0f;
            _leapTakeoffSquashTimer = 0f;
            _leapLandSquashTimer = 0f;
            _dashBankRoll = 0f;
            _biomechTargetArcTimer = 0f;
            for (int i = 0; i < _spinePool.Count; i++)
            {
                _spinePool[i].active = false;
                if (_spinePool[i].go != null) _spinePool[i].go.SetActive(false);
            }
            if (_venomSmokeParticles != null) _venomSmokeParticles.Clear();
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
            DeactivateEra2BranchVfx();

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

            // Alinear bounds.min.y sobre GroundYAt especialmente para Salamandra Primordial (Forma 3 / stage 2)
            float minYLocal = MeasurePrefabMinYInRoot(pbrGo, formRoot);
            if (!float.IsNaN(minYLocal) && !float.IsInfinity(minYLocal) && Mathf.Abs(minYLocal) < 5f)
            {
                float clearance = stage == 2 ? 0.055f : 0.015f;
                if (stage == 2 || minYLocal < 0.02f)
                    pbrGo.transform.localPosition = new Vector3(0f, -minYLocal + clearance, 0f);
            }

            Shader pathwaySh = Shader.Find("Primordia/BioCreaturePathway");
            Material pathwayMat = null;
            float creatureRefDiag = 2.0f;
            Renderer[] rends = pbrGo.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < rends.Length; i++)
            {
                if (rends[i] == null) continue;
                if (rends[i] is SkinnedMeshRenderer smrDiag && smrDiag.localBounds.size.magnitude > 0.1f)
                    creatureRefDiag = Mathf.Max(0.15f, smrDiag.localBounds.size.magnitude);
                else if (rends[i].TryGetComponent<MeshFilter>(out var mfDiag) && mfDiag.sharedMesh != null)
                    creatureRefDiag = Mathf.Max(0.15f, mfDiag.sharedMesh.bounds.size.magnitude);
            }
            for (int i = 0; i < rends.Length; i++)
            {
                if (rends[i] == null) continue;
                rends[i].shadowCastingMode = ShadowCastingMode.On;
                rends[i].receiveShadows = true;
                if (pathwaySh != null && rends[i].sharedMaterial != null)
                {
                    if (pathwayMat == null)
                    {
                        Material src = rends[i].sharedMaterial;
                        pathwayMat = new Material(pathwaySh) { name = $"PathwayMat_E3_S{stage}", enableInstancing = true };
                        if (src.HasProperty("_BaseMap")) pathwayMat.SetTexture("_BaseMap", src.GetTexture("_BaseMap"));
                        if (src.HasProperty("_BumpMap")) pathwayMat.SetTexture("_BumpMap", src.GetTexture("_BumpMap"));
                        if (src.HasProperty("_MetallicGlossMap")) pathwayMat.SetTexture("_MetallicGlossMap", src.GetTexture("_MetallicGlossMap"));
                        if (src.HasProperty("_EmissionMap")) pathwayMat.SetTexture("_EmissionMap", src.GetTexture("_EmissionMap"));
                        pathwayMat.SetColor("_PathwayGlowColor", GetUnifiedPathwayColor(EvolutionBranch.None));
                        pathwayMat.SetFloat("_PathwayGlowGain", 1.95f);
                        pathwayMat.SetFloat("_CreatureScale", 2.0f / creatureRefDiag);
                        if (_era3PathwayMats[stage] != null) Destroy(_era3PathwayMats[stage]);
                        _era3PathwayMats[stage] = pathwayMat;
                    }
                    rends[i].sharedMaterial = pathwayMat;
                }
                if (rends[i] is SkinnedMeshRenderer smr)
                {
                    Bounds padded = smr.localBounds;
                    padded.Expand(Mathf.Max(0.45f, padded.size.magnitude * 0.45f));
                    smr.localBounds = padded;
                    smr.updateWhenOffscreen = false;
                }
            }

            SampleEra3DorsalProfile(stage, pbrGo, formRoot, targetLengthZ);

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

        private static float MeasurePrefabMinYInRoot(GameObject modelGo, Transform referenceRoot)
        {
            Renderer[] rends = modelGo.GetComponentsInChildren<Renderer>(true);
            if (rends == null || rends.Length == 0) return 0f;
            float minY = float.MaxValue;
            bool has = false;
            for (int i = 0; i < rends.Length; i++)
            {
                if (rends[i] == null) continue;
                if (rends[i] is SkinnedMeshRenderer smr && smr.sharedMesh != null)
                {
                    Mesh baked = new Mesh();
                    smr.BakeMesh(baked, true);
                    Vector3[] verts = baked.vertices;
                    Matrix4x4 trs = Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
                    for (int v = 0; v < verts.Length; v++)
                    {
                        Vector3 localP = referenceRoot.InverseTransformPoint(trs.MultiplyPoint3x4(verts[v]));
                        if (localP.y < minY) { minY = localP.y; has = true; }
                    }
                    DestroyImmediate(baked);
                }
                else
                {
                    Vector3 localMin = referenceRoot.InverseTransformPoint(rends[i].bounds.min);
                    if (localMin.y < minY) { minY = localMin.y; has = true; }
                }
            }
            return has ? minY : 0f;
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

            if (IsRespawning)
                return;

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

            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            if (_spineWindupPending)
            {
                _spineWindupTimer -= dt;
                float wu = 1f - Mathf.Clamp01(_spineWindupTimer / 0.07f);
                if (_activeScale >= 3 && _seismicAttachRoot != null && _seismicAttachRoot.activeInHierarchy)
                {
                    float bristle = 1f + wu * 0.28f;
                    _seismicAttachRoot.transform.localScale = Vector3.one * bristle;
                    ApplySpineWindupMpb(wu, clear: false);
                }
                if (_spineWindupTimer <= 0f)
                {
                    _spineWindupPending = false;
                    if (_seismicAttachRoot != null) _seismicAttachRoot.transform.localScale = Vector3.one;
                    ApplySpineWindupMpb(0f, clear: true);
                    ExecutePendingSpineDischarge();
                }
            }
            if (_abilityRecoilTimer > 0f) _abilityRecoilTimer = Mathf.Max(0f, _abilityRecoilTimer - dt);
            if (_suctionPulseTimer > 0f) _suctionPulseTimer = Mathf.Max(0f, _suctionPulseTimer - dt);
            if (_suctionSecondRingPending)
            {
                _suctionSecondRingPendingTimer -= dt;
                if (_suctionSecondRingPendingTimer <= 0f)
                {
                    _suctionSecondRingPending = false;
                    ShockwavePulseEffect.Instance?.SpawnPathwayAbilityRing(_suctionSecondRingOrigin, _suctionSecondRingRadius, PrimordiaPalette.Hex("#1FE0D4"), 0.56f, inwardEaseIn: true, delay: 0f);
                }
            }
            if (_broodDilateTimer > 0f) _broodDilateTimer = Mathf.Max(0f, _broodDilateTimer - dt);
            if (_electroContractTimer > 0f) _electroContractTimer = Mathf.Max(0f, _electroContractTimer - dt);
            if (_voltaicVibeTimer > 0f) _voltaicVibeTimer = Mathf.Max(0f, _voltaicVibeTimer - dt);
            if (_leapTakeoffSquashTimer > 0f) _leapTakeoffSquashTimer = Mathf.Max(0f, _leapTakeoffSquashTimer - dt);
            if (_leapLandSquashTimer > 0f) _leapLandSquashTimer = Mathf.Max(0f, _leapLandSquashTimer - dt);
            if (_biomechTargetArcTimer > 0f) _biomechTargetArcTimer = Mathf.Max(0f, _biomechTargetArcTimer - dt);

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
                    _dashReboundTimer = 0.22f;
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
            if (_radIncompatibleBannerCooldown > 0f)
                _radIncompatibleBannerCooldown = Mathf.Max(0f, _radIncompatibleBannerCooldown - dt);
            if (_biomechOverloadTimer > 0f)
                _biomechOverloadTimer = Mathf.Max(0f, _biomechOverloadTimer - dt);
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
            UpdateSpineVolleyPool(dt);
            UpdateBiomechEra3PassiveAura(dt);
            UpdateElectrolyticAndBiomechLightning(dt);
            UpdateCorrosivePockets(dt);
            EvolutionBranch curE3Path = _activeScale >= 3 ? ResolveEra3Pathway(EconomyManager.Instance) : EvolutionBranch.None;
            UpdatePredatoryOverheatAndEmbers(dt, curE3Path);
            UpdatePredatoryBloodTrails(dt, curE3Path);
            UpdateSymbioticNodeAbsorptionVfx(dt, curE3Path);
            UpdateBiomechEnergyTrails(dt, curE3Path);
            UpdateBiomechIonizedBrushTrail(dt, curE3Path);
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
            UpdateWingsAndSilhouetteMotion(dt);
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

            // Bono de Red Micorrizica (+22%), inmunidad/penalizacion de telarana y asimetria de radiacion en Era III
            float extMult = 1.0f;
            bool useChunkWorld = _activeScale >= 3 && Scale3ChunkManager.Instance != null;
            EvolutionBranch e3Path = _activeScale >= 3 ? ResolveEra3Pathway(eco) : EvolutionBranch.None;
            IsBloodFrenzyActiveDebug = false;
            if (_activeScale >= 3 && !IsLeaping)
            {
                if (e3Path == EvolutionBranch.Symbiotic && Scale3MycorrhizalRig.Instance != null && Scale3MycorrhizalRig.Instance.IsPlayerOnLitVeinNow)
                    extMult *= (1.0f + Scale3MycorrhizalRig.VeinSpeedBonusRatio);

                if (e3Path == EvolutionBranch.Seismic && PredatorManager.Instance != null && desiredDir.sqrMagnitude > 0.04f
                    && PredatorManager.Instance.IsMovingTowardBleedingPrey(transform.position, desiredDir))
                {
                    IsBloodFrenzyActiveDebug = true;
                    extMult *= 1.15f;
                }

                if (PredatorManager.Instance != null)
                {
                    if (e3Path == EvolutionBranch.TechRadioactive)
                    {
                        int dissolved = PredatorManager.Instance.DissolveStickyWebsAt(transform.position, 2.2f);
                        if (dissolved > 0 && _biomechEnergyActiveTimer > 0f)
                        {
                            ShockwavePulseEffect.Instance?.SpawnIonizedBrushSparks(transform.position, 8);
                            TotalIonizedBrushSparksDebug++;
                        }
                    }
                    else if (e3Path == EvolutionBranch.Seismic && IsDashing)
                    {
                        PredatorManager.Instance.TearStickyWebsByPredatoryDashAt(transform.position, 2.4f);
                    }
                    else if (PredatorManager.Instance.IsPlayerInStickyWeb(transform.position))
                    {
                        extMult *= 0.55f;
                    }
                }

                if (useChunkWorld && Scale3ChunkManager.Instance.IsInRadioactiveCore(transform.position, out float rad01, out Vector3 ruinCenter, out _))
                {
                    IsInRadioactiveZone = true;
                    if (e3Path == EvolutionBranch.TechRadioactive)
                    {
                        LastRadiationMitigationDebug = 1f;
                        LastRadiationDrainDebug = 0.0;
                        _radLethalExposureTimer = 0f;
                        RadiationDanger01 = 0f;
                        _biomechChargeSourceCenter = ruinCenter;
                        eco?.SetBiomechRadiationHomeBonus(true);
                    }
                    else
                    {
                        eco?.SetBiomechRadiationHomeBonus(false);
                        // Radiación severa y letal para Depredadora y Simbiótica: repulsión fuerte desde el perímetro + drenaje rápido
                        Vector3 outward = transform.position - ruinCenter;
                        outward.y = 0f;
                        if (outward.sqrMagnitude < 0.001f) outward = Vector3.forward;
                        outward.Normalize();
                        float pushMag = Mathf.Lerp(18f, 38f, Mathf.Pow(Mathf.Clamp01(rad01), 0.65f));
                        _knockbackVelocity = Vector3.Lerp(_knockbackVelocity, outward * pushMag, 1f - Mathf.Exp(-16f * dt));
                        float inVel = Vector3.Dot(_velocity, -outward);
                        if (inVel > 0f)
                            _velocity += outward * inVel;
                        float inDot = Vector3.Dot(desiredDir, -outward);
                        if (inDot > 0f)
                            desiredDir = (desiredDir + outward * (inDot * 1.15f)).normalized;
                        if (rad01 > 0.30f)
                            transform.position += outward * (pushMag * 0.28f * dt);

                        LastRadiationMitigationDebug = 0f;
                        _radLethalExposureTimer += dt * (1.15f + rad01 * 1.45f);
                        RadiationDanger01 = Mathf.Clamp01(_radLethalExposureTimer / 2.6f);

                        _radDrainTimer -= dt;
                        if (_radDrainTimer <= 0f)
                        {
                            _radDrainTimer = 0.30f;
                            double drain = (!DevGodMode && eco != null) ? System.Math.Max(15.0, eco.Biomass * 0.085) : 0.0;
                            LastRadiationDrainDebug = drain;
                            if (drain > 0.0) eco.ApplyRadiationBiomassDrain(drain);
                        }

                        _radWarnAudioTimer -= dt;
                        if (_radWarnAudioTimer <= 0f)
                        {
                            _radWarnAudioTimer = Mathf.Lerp(0.36f, 0.16f, RadiationDanger01);
                            PrimordiaAudio.Instance?.PlayLethalWarningTick(RadiationDanger01);
                        }

                        _radDamageParticleTimer -= dt;
                        if (_radDamageParticleTimer <= 0f && dashBurstParticles != null)
                        {
                            _radDamageParticleTimer = 0.065f;
                            Color radCol = Color.Lerp(PrimordiaPalette.Hex("#6BFF38"), PrimordiaPalette.Hex("#FF3B30"), RadiationDanger01);
                            dashBurstParticles.Emit(new ParticleSystem.EmitParams
                            {
                                position = transform.position + Random.insideUnitSphere * 0.55f,
                                velocity = outward * Random.Range(1.5f, 3.8f) + Vector3.up * Random.Range(0.9f, 2.3f),
                                startSize = Random.Range(0.18f, 0.36f),
                                startLifetime = 0.42f,
                                startColor = radCol
                            }, 2);
                        }

                        if (_radIncompatibleBannerCooldown <= 0f)
                        {
                            _radIncompatibleBannerCooldown = 2.0f;
                            RadiationIncompatibleAttempted?.Invoke();
                        }

                        if (_radLethalExposureTimer >= 2.6f && !DevGodMode && !IsRespawning)
                        {
                            _radLethalExposureTimer = 0f;
                            RadiationDanger01 = 1f;
                            StartCoroutine(LethalRespawnRoutine());
                            return;
                        }
                    }
                }
                else
                {
                    IsInRadioactiveZone = false;
                    eco?.SetBiomechRadiationHomeBonus(false);
                    _radDrainTimer = 0.25f;
                    _radLethalExposureTimer = Mathf.Max(0f, _radLethalExposureTimer - dt * 2.2f);
                    RadiationDanger01 = Mathf.Clamp01(_radLethalExposureTimer / 2.6f);
                }
            }
            else
            {
                IsInRadioactiveZone = false;
                eco?.SetBiomechRadiationHomeBonus(false);
                _radLethalExposureTimer = 0f;
                RadiationDanger01 = 0f;
            }

            // Bono permanente Simbiótica (ks_sym_venom_swarm): +50% velocidad al moverse hacia comida recolectable (Era II y III)
            if (_symFoodGraceTimer > 0f)
                _symFoodGraceTimer = Mathf.Max(0f, _symFoodGraceTimer - dt);
            float targetFoodMult = 1.0f;
            if (eco != null && eco.HasSymbioticFoodSpeedBoost && _activeScale >= 2 && desiredDir.sqrMagnitude > 0.04f)
            {
                float searchR = _activeScale >= 3 ? 12.0f : 10.5f;
                bool foodAhead = ResourceNodeManager.Instance != null
                    && ResourceNodeManager.Instance.HasCollectibleFoodInForwardCone(transform.position, desiredDir, searchR, 0.65f);
                if (foodAhead || _symFoodGraceTimer > 0f)
                    targetFoodMult = 1.50f;
            }
            float foodLerpRate = targetFoodMult > _symFoodSpeedMult ? 12.0f : 7.5f;
            _symFoodSpeedMult = Mathf.Lerp(_symFoodSpeedMult, targetFoodMult, 1f - Mathf.Exp(-foodLerpRate * dt));
            extMult *= _symFoodSpeedMult;

            // Biomecánica en Era III: velocidad cerca/hacia Zonas Radiactivas (+20%) + Recargador de Energía (10s activo / 10s CD)
            if (_activeScale >= 3 && e3Path == EvolutionBranch.TechRadioactive && useChunkWorld)
            {
                bool nearPerim = false;
                bool headingToward = false;
                if (Scale3ChunkManager.Instance.TryGetNearestRadioactiveZoneInfo(
                    transform.position, desiredDir, out Vector3 nearestRuinPos, out _, out _, out _, out nearPerim, out headingToward))
                {
                    if (!IsInRadioactiveZone)
                        _biomechChargeSourceCenter = nearestRuinPos;
                }
                float targetApproach = (IsInRadioactiveZone || nearPerim || headingToward) ? 1.20f : 1.0f;
                _biomechRadApproachMult = Mathf.Lerp(_biomechRadApproachMult, targetApproach, 1f - Mathf.Exp(-6.5f * dt));
                extMult *= IsInRadioactiveZone ? Mathf.Max(1.15f, _biomechRadApproachMult) : _biomechRadApproachMult;

                if (!IsRespawning)
                {
                    if (_biomechEnergyActiveTimer > 0f)
                    {
                        _biomechEnergyActiveTimer = Mathf.Max(0f, _biomechEnergyActiveTimer - dt);
                        extMult *= BiomechEnergySpeedMult;
                        if (_biomechEnergyActiveTimer <= 0f)
                            _biomechEnergyCooldownTimer = BiomechEnergyCooldownDuration;
                    }
                    else if (_biomechEnergyCooldownTimer > 0f)
                    {
                        _biomechEnergyCooldownTimer = Mathf.Max(0f, _biomechEnergyCooldownTimer - dt);
                        _biomechCharging = false;
                        _biomechChargeProgress = 0f;
                    }
                    else if (IsInRadioactiveZone)
                    {
                        _biomechCharging = true;
                        _biomechChargeProgress += dt / BiomechChargeChannelDuration;
                        if (_biomechChargeProgress >= 1.0f)
                        {
                            _biomechCharging = false;
                            _biomechChargeProgress = 0f;
                            _biomechEnergyActiveTimer = BiomechEnergyActiveDuration;
                            ShockwavePulseEffect.Instance?.SpawnPulse(transform.position, 4.4f);
                        }
                    }
                    else
                    {
                        _biomechCharging = false;
                        _biomechChargeProgress = Mathf.Max(0f, _biomechChargeProgress - dt * 1.6f);
                    }
                }
            }
            else
            {
                _biomechRadApproachMult = Mathf.Lerp(_biomechRadApproachMult, 1.0f, 1f - Mathf.Exp(-8.0f * dt));
                _biomechCharging = false;
                _biomechChargeProgress = 0f;
                _biomechEnergyActiveTimer = 0f;
                _biomechEnergyCooldownTimer = 0f;
            }

            if (eco != null)
                eco.SetExternalSpeedMultiplier(extMult);

            // Bloque 4: Vuelo Secreto (mantener [E] >= 0.25s con Sellos I+II+III al 100% en Era III)
            if (_activeScale >= 3 && (IsSecretFlying || _isGlidingDescent))
            {
                UpdateSecretFlightMovement(dt, desiredDir, eco, useChunkWorld);
                return;
            }
            if (_activeScale >= 3 && _wingImpulseNormalized < 1.0f && !IsLeaping)
                _wingImpulseNormalized = Mathf.Min(1.0f, _wingImpulseNormalized + 0.34f * dt);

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
                    if (useChunkWorld)
                    {
                        float leapLim = Scale3ChunkManager.PlayableHalfExtent - 1.5f;
                        _leapEndXZ.x = Mathf.Clamp(_leapEndXZ.x, -leapLim, leapLim);
                        _leapEndXZ.z = Mathf.Clamp(_leapEndXZ.z, -leapLim, leapLim);
                    }
                    else
                    {
                        float maxR = lethalRadius + 16.0f;
                        Vector2 endXZ = new Vector2(_leapEndXZ.x, _leapEndXZ.z);
                        if (endXZ.magnitude > maxR)
                        {
                            endXZ = endXZ.normalized * maxR;
                            _leapEndXZ.x = endXZ.x;
                            _leapEndXZ.z = endXZ.y;
                        }
                    }
                }

                Vector3 pos = Vector3.Lerp(_leapStartXZ, _leapEndXZ, u);
                float endGroundY = GroundYAt(_leapEndXZ);
                float baseGroundY = Mathf.Lerp(_leapStartXZ.y, endGroundY, u);
                float h = 4.0f * leapPeak * u * (1f - u);
                CurrentLeapHeightOffset = h;
                pos.y = baseGroundY + h;

                float dCenter = useChunkWorld ? Mathf.Max(Mathf.Abs(pos.x), Mathf.Abs(pos.z)) : new Vector2(pos.x, pos.z).magnitude;
                float activeBorder = useChunkWorld ? Scale3ChunkManager.PlayableHalfExtent : lethalRadius;
                bool isBiomechLeapE3 = _activeScale >= 3 && ResolveEra3Pathway(eco) == EvolutionBranch.TechRadioactive;
                IsInToxicZone = useChunkWorld ? (IsInRadioactiveZone && !isBiomechLeapE3) : (dCenter > zone2R);
                IsInLethalZone = !useChunkWorld && dCenter > activeBorder;
                Era3BorderFactor01 = useChunkWorld ? Scale3MycorrhizalRig.ComputeBorderFogFactor01(pos) : 0f;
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
                if (_goldenLeapSporeTrailTimer > 0f)
                {
                    _goldenLeapSporeTrailTimer = Mathf.Max(0f, _goldenLeapSporeTrailTimer - dt);
                    if (dashBurstParticles != null)
                    {
                        dashBurstParticles.Emit(new ParticleSystem.EmitParams
                        {
                            position = pos + Random.insideUnitSphere * 0.35f,
                            velocity = Vector3.down * 0.8f + Random.insideUnitSphere * 0.6f,
                            startSize = Random.Range(0.14f, 0.24f),
                            startLifetime = 0.45f,
                            startColor = PrimordiaPalette.Hex("#FDE047")
                        }, 1);
                    }
                }

                // Aterrizaje one-way anticipado en sombreros de hongos y trampolines durante el descenso
                if (_activeScale >= 3 && vy < 0f && u > 0.45f && Scale3MycorrhizalRig.Instance != null
                    && Scale3MycorrhizalRig.Instance.TryGetWalkableCapSurfaceAt(new Vector2(pos.x, pos.z), pos.y, 0.75f, out Scale3MycorrhizalRig.GiantMushroomCapData midCap, out _)
                    && pos.y <= midCap.capTopY + 0.22f)
                {
                    CurrentLeapHeightOffset = 0f;
                    _leapActiveTimer = 0f;
                    if (leapGroundShadowTf != null) leapGroundShadowTf.gameObject.SetActive(false);
                    if (midCap.isTrampoline)
                    {
                        TriggerTrampolineBounce(new Vector3(midCap.centerXZ.x, midCap.capTopY, midCap.centerXZ.y), midCap.poolItemIndex);
                    }
                    else
                    {
                        _isPerchedOnCap = true;
                        _isPerchedOnColossalCap = midCap.isColossalCanopy;
                        _perchedCapY = midCap.capTopY;
                        pos.y = midCap.capTopY + 0.18f;
                        transform.position = pos;
                        TriggerSeismicLanding(pos);
                    }
                    return;
                }

                bool isPbrNow = IsEra3FormPbr(_showcaseStageOverride >= 0 ? _showcaseStageOverride : (eco != null ? eco.CurrentTaxonomicStage : 0));
                float leapPitch = Mathf.Clamp(-vy * 1.85f, -18f, 16f);
                _currentPitch = Mathf.Lerp(_currentPitch, isPbrNow ? leapPitch * 0.65f : Mathf.Lerp(-26f, 20f, u), 1f - Mathf.Exp(-10f * dt));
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
            float distFromCenter = useChunkWorld ? Mathf.Max(Mathf.Abs(transform.position.x), Mathf.Abs(transform.position.z)) : new Vector2(transform.position.x, transform.position.z).magnitude;
            float effBorder = useChunkWorld ? Scale3ChunkManager.PlayableHalfExtent : lethalRadius;
            bool isBiomechE3 = _activeScale >= 3 && e3Path == EvolutionBranch.TechRadioactive;
            IsInToxicZone = useChunkWorld ? (IsInRadioactiveZone && !isBiomechE3) : (distFromCenter > zone2R);
            IsInLethalZone = !useChunkWorld && distFromCenter > effBorder;
            Era3BorderFactor01 = useChunkWorld ? Scale3MycorrhizalRig.ComputeBorderFogFactor01(transform.position) : 0f;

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

            float playerRadius = _activeScale == 1 ? 0.55f : (_activeScale == 2 ? 0.48f : (0.72f * Mathf.Lerp(1.0f, 1.18f, Mathf.Clamp01((_smoothedEra3FormGrowth - 1.0f) / 0.38f))));
            if (_activeScale >= 3 && _isPerchedOnCap)
            {
                if (Scale3MycorrhizalRig.Instance != null
                    && Scale3MycorrhizalRig.Instance.TryGetWalkableCapSurfaceAt(new Vector2(nextPos.x, nextPos.z), transform.position.y, 1.05f, out Scale3MycorrhizalRig.GiantMushroomCapData walkCap, out _))
                {
                    if (walkCap.isTrampoline)
                    {
                        _isPerchedOnCap = false;
                        _isPerchedOnColossalCap = false;
                        TriggerTrampolineBounce(new Vector3(walkCap.centerXZ.x, walkCap.capTopY, walkCap.centerXZ.y), walkCap.poolItemIndex);
                        return;
                    }
                    _perchedCapY = walkCap.capTopY;
                    _isPerchedOnColossalCap = walkCap.isColossalCanopy;
                }
                else
                {
                    _isPerchedOnCap = false;
                    _isPerchedOnColossalCap = false;
                }
            }
            else if (_activeScale >= 3 && Scale3MycorrhizalRig.Instance != null
                && Scale3MycorrhizalRig.Instance.TryGetWalkableCapSurfaceAt(new Vector2(nextPos.x, nextPos.z), transform.position.y, 0.55f, out Scale3MycorrhizalRig.GiantMushroomCapData stepCap, out _)
                && stepCap.isTrampoline)
            {
                TriggerTrampolineBounce(new Vector3(stepCap.centerXZ.x, stepCap.capTopY, stepCap.centerXZ.y), stepCap.poolItemIndex);
                return;
            }
            if (!_isPerchedOnCap)
            {
                Vector3 preObsPos = nextPos;
                ResolveSolidObstacles(ref nextPos, playerRadius);
                ResolveSolidObstacles(ref nextPos, playerRadius);
                Vector2 pushXZ = new Vector2(nextPos.x - preObsPos.x, nextPos.z - preObsPos.z);
                if (pushXZ.sqrMagnitude > 0.00001f)
                {
                    Vector2 n = pushXZ.normalized;
                    float vn = _velocity.x * n.x + _velocity.z * n.y;
                    if (vn < 0f)
                    {
                        _velocity.x -= n.x * vn;
                        _velocity.z -= n.y * vn;
                    }
                }
            }

            // En Era III mundo abierto 7x7: tope elastico suave en niebla densa (sin muerte ni teleport al centro)
            if (useChunkWorld && _tutorialBoundsRadius <= 0.01f)
            {
                float pushStart = Scale3ChunkManager.BorderPushStart;
                float hardLimit = Scale3ChunkManager.PlayableHalfExtent;
                if (Mathf.Abs(nextPos.x) > pushStart)
                {
                    float sign = Mathf.Sign(nextPos.x);
                    float pen = Mathf.Clamp01((Mathf.Abs(nextPos.x) - pushStart) / Mathf.Max(0.1f, hardLimit - pushStart));
                    nextPos.x -= sign * Mathf.Lerp(0f, 18f, pen * pen) * dt;
                    if (_velocity.x * sign > 0f) _velocity.x *= (1f - pen * 0.85f);
                }
                if (Mathf.Abs(nextPos.z) > pushStart)
                {
                    float sign = Mathf.Sign(nextPos.z);
                    float pen = Mathf.Clamp01((Mathf.Abs(nextPos.z) - pushStart) / Mathf.Max(0.1f, hardLimit - pushStart));
                    nextPos.z -= sign * Mathf.Lerp(0f, 18f, pen * pen) * dt;
                    if (_velocity.z * sign > 0f) _velocity.z *= (1f - pen * 0.85f);
                }
                nextPos.x = Mathf.Clamp(nextPos.x, -hardLimit, hardLimit);
                nextPos.z = Mathf.Clamp(nextPos.z, -hardLimit, hardLimit);
                Era3BorderFactor01 = Scale3MycorrhizalRig.ComputeBorderFogFactor01(nextPos);
            }
            else
            {
                float hardHorizon = _tutorialBoundsRadius > 0.01f ? _tutorialBoundsRadius : (lethalRadius + 18.0f);
                Vector2 xz = new Vector2(nextPos.x, nextPos.z);
                if (xz.magnitude > hardHorizon)
                {
                    xz = xz.normalized * hardHorizon;
                    nextPos.x = xz.x;
                    nextPos.z = xz.y;
                }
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
            float dashTargetBank = IsDashing ? Mathf.Clamp(-_smoothedAngularVel * 0.14f, -16f, 16f) : 0f;
            _dashBankRoll = Mathf.Lerp(_dashBankRoll, dashTargetBank, 1f - Mathf.Exp(-12f * dt));
            float targetRoll = curveBank + _dashBankRoll + (isEra3Pbr ? 0f : idleRoll) + stepRock + slopeRoll;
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
                _era3ContactShadowMesh = CreateSoftDiscMesh(24);
                go.AddComponent<MeshFilter>().sharedMesh = _era3ContactShadowMesh;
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
            bool useChunkWorld = _activeScale >= 3 && Scale3ChunkManager.Instance != null;
            if (useChunkWorld)
            {
                _lethalExposureTimer = 0f;
                LethalZoneProgress01 = 0f;
                IsInLethalZone = false;
                Era3BorderFactor01 = Scale3MycorrhizalRig.ComputeBorderFogFactor01(transform.position);
                return;
            }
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
            _radLethalExposureTimer = 0f;
            RadiationDanger01 = 0f;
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

            float waitDelay = 0f;
            while (waitDelay < 0.16f)
            {
                if (PrimordiaGameController.Instance == null || PrimordiaGameController.Instance.Mode == PrimordiaMode.Playing)
                    waitDelay += Time.deltaTime;
                yield return null;
            }

            Vector3 fromPos = transform.position;
            Vector3 centerPos = new Vector3(0f, GroundYAt(Vector3.zero), 0f);
            const float returnDur = 0.56f;
            float elapsed = 0f;
            while (elapsed < returnDur)
            {
                if (PrimordiaGameController.Instance == null || PrimordiaGameController.Instance.Mode == PrimordiaMode.Playing)
                {
                    elapsed += Time.deltaTime;
                    float u = Mathf.Clamp01(elapsed / returnDur);
                    float smooth = u * u * (3f - 2f * u);
                    transform.position = Vector3.Lerp(fromPos, centerPos, smooth);
                    LethalZoneProgress01 = 1f - smooth;
                }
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
            if (hidden)
                DeactivateBiomechLightningBolts();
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
            if (IsDashBlockedByToxicZone)
            {
                _squashTimer = 0.08f;
                DashBlockedByToxicAttempted?.Invoke();
                return false;
            }

            if (_dashCooldownRemaining > 0.01f)
                return false;

            _dashCooldownRemaining = DashCooldownDuration;
            _dashChargeTimer = 0.05f;
            float activeDur = EffectiveDashDuration;
            _dashActiveTimer = activeDur + _dashChargeTimer;
            _dashReboundTimer = 0f;
            _dashMistTrailTimer = 0f;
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
                if (ResolveEra3Pathway(EconomyManager.Instance) == EvolutionBranch.Symbiotic)
                {
                    EnsureVenomSystemInitialized();
                    if (_venomSmokeParticles != null)
                    {
                        Color mistCol = PrimordiaPalette.Hex("#1FE0D4");
                        mistCol.a = 0.58f;
                        for (int m = 0; m < 10; m++)
                        {
                            Vector2 r2 = Random.insideUnitCircle * 2.1f;
                            _venomSmokeParticles.Emit(new ParticleSystem.EmitParams
                            {
                                position = transform.position + new Vector3(r2.x, Random.Range(0.25f, 0.85f), r2.y),
                                velocity = new Vector3(r2.x * 0.35f, Random.Range(0.15f, 0.45f), r2.y * 0.35f),
                                startSize = Random.Range(1.8f, 3.0f),
                                startLifetime = Random.Range(0.95f, 1.45f),
                                startColor = mistCol
                            }, 1);
                        }
                    }
                    PredatorManager.Instance?.ApplyCalmingMistSlow(transform.position, 5.4f, 1.5f);
                }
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
                EvolutionBranch e3Br = ResolveEra3Pathway(eco);
                if (e3Br == EvolutionBranch.Seismic)
                {
                    _pulseCooldownRemaining = PulseCooldownDuration * PredatorySpineCooldownMultiplier;
                    // Anticipacion rapida (0.07s): erizar puas dorsales + destello carmesi antes de disparar
                    _spineWindupPending = true;
                    _spineWindupTimer = 0.07f;
                    _spineWindupIsEra3 = true;
                    _spineWindupLevel = vortexLvl;
                    _spineWindupRadius = Mathf.Lerp(8.5f, 13.5f, lvlT);
                    return true;
                }
                if (e3Br == EvolutionBranch.Symbiotic)
                {
                    int broodCount = ResourceNodeManager.Instance != null
                        ? ResourceNodeManager.Instance.SpawnSymbioticBroodlings(transform.position, vortexLvl)
                        : 0;
                    _broodDilateTimer = 0.24f;
                    ShockwavePulseEffect.Instance?.SpawnPathwayAbilityRing(transform.position, 5.8f, PrimordiaPalette.Hex("#1FE0D4"), 0.56f, inwardEaseIn: false);
                    ShockwavePulseEffect.Instance?.EmitOrganicAreaSpores(
                        transform.position + Vector3.up * 0.45f, 2.2f,
                        PrimordiaPalette.Hex("#1FE0D4"), PrimordiaPalette.SovereignCrest, 18, 2.0f, 5.5f);
                    if (broodCount > 0 && eco != null && eco.HasKeystone("ks_sym_venom_swarm"))
                        PredatorManager.Instance?.ApplyPacifistRepelPulse(transform.position, 6.2f, 8.0f);
                    PrimordiaAudio.Instance?.PlayBroodDispatchChime();
                    GetActiveEra3PbrLocomotion()?.TriggerVenomPulse();
                    _squashTimer = 0.22f;
                    return true;
                }

                // Via Biomecanica -> Aura Electrolitica (Pasiva permanente) + Sobrecarga Voltaica [ESPACIO]
                float overloadRadius = Mathf.Lerp(9.5f, 12.5f, lvlT);
                _biomechOverloadRadius = overloadRadius;
                _biomechOverloadTimer = 2.0f;
                _electroContractTimer = 0.16f;
                _voltaicVibeTimer = 0.22f;
                _biomechTargetArcTimer = 0.22f;
                SpawnElectrolyticPulseVfx(transform.position, overloadRadius, 1.35f);
                PredatorManager.Instance?.TriggerBiomechVoltaicOverload(transform.position, overloadRadius, vortexLvl);
                ResourceNodeManager.Instance?.TriggerRadioactiveShardMagnetPulse(transform.position, overloadRadius * 1.45f);
                ResourceNodeManager.Instance?.TriggerVortexPulse(transform.position, overloadRadius * 1.15f, 1.35f, includeMicroplastics: false);
                PrimordiaAudio.Instance?.PlayElectrolyticZap(isOverload: true);
                GetActiveEra3PbrLocomotion()?.TriggerVenomPulse();
                _squashTimer = 0.20f;
                return true;
            }

            float vortexRadius = eco != null ? eco.VortexRadius : 6.0f;
            float pullPower = eco != null ? eco.VortexPullPower : 1.0f;
            EvolutionBranch e2Branch = ResolveEra2SpacePathway(eco);

            if (e2Branch == EvolutionBranch.Seismic)
            {
                // Anticipacion rapida (0.07s) -> Descarga de Espinas Era II
                _spineWindupPending = true;
                _spineWindupTimer = 0.07f;
                _spineWindupIsEra3 = false;
                _spineWindupLevel = vortexLvl;
                _spineWindupRadius = vortexRadius;
                return true;
            }

            if (e2Branch == EvolutionBranch.TechRadioactive)
            {
                // Via Biomecanica -> Pulso Electrolitico: contraccion rapida + nube verde suavizada + rayos azul neon ramificados
                _electroContractTimer = 0.16f;
                SpawnElectrolyticPulseVfx(transform.position, vortexRadius, 1.35f);
                ShockwavePulseEffect.Instance?.SpawnPathwayAbilityRing(transform.position, vortexRadius * 1.08f, PrimordiaPalette.Hex("#6BFF38"), 0.48f, inwardEaseIn: false);
                ShockwavePulseEffect.Instance?.SpawnPathwayAbilityRing(transform.position, vortexRadius * 0.85f, PrimordiaPalette.Hex("#38E8FF"), 0.38f, inwardEaseIn: false, delay: 0.05f);
                PredatorManager.Instance?.TriggerElectrolyticPulse(transform.position, vortexRadius);
                ResourceNodeManager.Instance?.TriggerMicroplasticMagnetPulse(transform.position, vortexRadius * 1.65f);
                PrimordiaAudio.Instance?.PlayElectrolyticZap(isOverload: false);
                return true;
            }

            // Via Simbiotica -> Succion Nutritiva: latido organico + anillos cian ease-in + espiral suave
            _suctionPulseTimer = 1.10f;
            _suctionSecondRingPending = true;
            _suctionSecondRingPendingTimer = 0.22f;
            _suctionSecondRingOrigin = transform.position;
            _suctionSecondRingRadius = vortexRadius * 1.14f;
            ShockwavePulseEffect.Instance?.SpawnPathwayAbilityRing(transform.position, vortexRadius * 1.18f, PrimordiaPalette.Hex("#1FE0D4"), 0.56f, inwardEaseIn: true, delay: 0f);
            ShockwavePulseEffect.Instance?.SpawnVortexImplosion(transform, transform.position, vortexRadius * 1.18f, PrimordiaPalette.Hex("#1FE0D4"), PrimordiaPalette.Hex("#34F5B2"), vortexLvl);
            ResourceNodeManager.Instance?.TriggerVortexPulse(transform.position, vortexRadius * 1.18f, pullPower * 1.15f, includeMicroplastics: false);
            if (eco != null && eco.HasKeystone("ks_sym_venom_swarm"))
                PredatorManager.Instance?.TriggerSymbioticSwarmFrenzy(transform.position, vortexRadius * 1.35f, 5.0f);
            PrimordiaAudio.Instance?.PlayVortexImplosion();
            _squashTimer = 0.24f;
            return true;
        }

        private void ApplySpineWindupMpb(float wu, bool clear)
        {
            if (_seismicSpikes == null) return;
            if (clear)
            {
                for (int i = 0; i < _seismicSpikes.Length; i++)
                {
                    Transform sp = _seismicSpikes[i];
                    if (sp == null) continue;
                    Renderer[] rs = sp.GetComponentsInChildren<Renderer>(true);
                    for (int r = 0; r < rs.Length; r++)
                        if (rs[r] != null) rs[r].SetPropertyBlock(null);
                }
                return;
            }
            if (_assimMpb == null) _assimMpb = new MaterialPropertyBlock();
            Color crimson = PrimordiaPalette.Hex("#D9534F") * Mathf.Lerp(0.8f, 3.2f, Mathf.Clamp01(wu));
            _assimMpb.Clear();
            _assimMpb.SetColor("_EmissionColor", crimson);
            for (int i = 0; i < _seismicSpikes.Length; i++)
            {
                Transform sp = _seismicSpikes[i];
                if (sp == null) continue;
                Renderer[] rs = sp.GetComponentsInChildren<Renderer>(true);
                for (int r = 0; r < rs.Length; r++)
                    if (rs[r] != null) rs[r].SetPropertyBlock(_assimMpb);
            }
        }

        private void ExecutePendingSpineDischarge()
        {
            _abilityRecoilTimer = 0.20f;
            _squashTimer = 0.22f;
            if (_spineWindupIsEra3)
            {
                SpawnFrontalSpineBarrageVfx(transform.position, transform.forward, _spineWindupRadius, 27.5f, _spineWindupLevel);
                PredatorManager.Instance?.TriggerEra3SpineBarrage(transform.position, transform.forward, _spineWindupRadius, 30f, _spineWindupLevel);
                PrimordiaAudio.Instance?.PlaySpineVolleyCrack();
                GetActiveEra3PbrLocomotion()?.TriggerVenomPulse();
            }
            else
            {
                SpawnSpineVolleyVfx(transform.position, _spineWindupRadius, _spineWindupLevel);
                ShockwavePulseEffect.Instance?.SpawnPathwayAbilityRing(transform.position, _spineWindupRadius * 1.08f, PrimordiaPalette.Hex("#D9534F"), 0.40f, inwardEaseIn: false);
                PredatorManager.Instance?.TriggerSpineVolley(transform.position, _spineWindupRadius);
                PrimordiaAudio.Instance?.PlaySpineVolleyCrack();
            }
        }

        private static Mesh CreateOrganicQuillNeedleMesh()
        {
            const int sides = 6;
            float[] ringY = { -0.10f, 0.08f, 0.34f, 0.68f, 1.00f };
            float[] ringR = { 0.09f, 0.145f, 0.105f, 0.052f, 0.008f };
            int ringCount = ringY.Length;
            var verts = new Vector3[ringCount * sides + 1];
            var uvs = new Vector2[verts.Length];
            var tris = new List<int>(ringCount * sides * 6);

            for (int r = 0; r < ringCount; r++)
            {
                float v = r / (float)(ringCount - 1);
                for (int s = 0; s < sides; s++)
                {
                    float a = (s / (float)sides) * Mathf.PI * 2f;
                    int idx = r * sides + s;
                    verts[idx] = new Vector3(Mathf.Cos(a) * ringR[r], ringY[r], Mathf.Sin(a) * ringR[r] * 0.85f);
                    uvs[idx] = new Vector2(s / (float)sides, v);
                }
            }
            int tipIdx = ringCount * sides;
            verts[tipIdx] = new Vector3(0f, 1.06f, 0f);
            uvs[tipIdx] = new Vector2(0.5f, 1f);

            for (int r = 0; r < ringCount - 1; r++)
            {
                for (int s = 0; s < sides; s++)
                {
                    int n = (s + 1) % sides;
                    int i0 = r * sides + s;
                    int i1 = r * sides + n;
                    int i2 = (r + 1) * sides + s;
                    int i3 = (r + 1) * sides + n;
                    tris.Add(i0); tris.Add(i2); tris.Add(i1);
                    tris.Add(i1); tris.Add(i2); tris.Add(i3);
                }
            }
            int topStart = (ringCount - 1) * sides;
            for (int s = 0; s < sides; s++)
            {
                int n = (s + 1) % sides;
                tris.Add(topStart + s);
                tris.Add(tipIdx);
                tris.Add(topStart + n);
            }

            var m = new Mesh { name = "Mesh_OrganicQuillNeedle" };
            m.vertices = verts;
            m.uv = uvs;
            m.triangles = tris.ToArray();
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        private static Texture2D CreateSpineGradientTexture()
        {
            var tex = new Texture2D(1, 16, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            Color darkBase = PrimordiaPalette.Hex("#8F1D24");
            Color tipCrimson = PrimordiaPalette.Hex("#FF5A52");
            for (int y = 0; y < 16; y++)
            {
                float t = y / 15f;
                tex.SetPixel(0, y, Color.Lerp(darkBase, tipCrimson, Mathf.SmoothStep(0f, 1f, t)));
            }
            tex.Apply(false, true);
            return tex;
        }

        private void EnsureSpineVolleyPool()
        {
            if (_spinePoolRoot != null) return;
            _spinePoolRoot = new GameObject("__SpineVolleyPool").transform;
            _spineMesh = CreateOrganicQuillNeedleMesh();
            _spineGradTex = CreateSpineGradientTexture();
            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Universal Render Pipeline/Unlit");
            _spineMat = new Material(lit) { enableInstancing = true };
            _spineMat.SetTexture("_BaseMap", _spineGradTex);
            _spineMat.SetColor("_BaseColor", Color.white);
            if (_spineMat.HasProperty("_Smoothness")) _spineMat.SetFloat("_Smoothness", 0.34f);
            if (_spineMat.HasProperty("_EmissionColor"))
            {
                _spineMat.EnableKeyword("_EMISSION");
                _spineMat.SetColor("_EmissionColor", PrimordiaPalette.Hex("#C82A2F") * 0.85f);
            }

            Shader streakSh = Shader.Find("Universal Render Pipeline/Unlit");
            _spineTrailMat = new Material(streakSh);
            _spineTrailMat.SetColor("_BaseColor", new Color(0.95f, 0.34f, 0.32f, 0.62f));
            _spineTrailMat.SetFloat("_Surface", 1f);
            _spineTrailMat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            _spineTrailMat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            _spineTrailMat.SetInt("_ZWrite", 0);
            _spineTrailMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            _spineTrailMat.renderQueue = 3018;

            var trailGrad = new Gradient();
            trailGrad.SetKeys(
                new[] { new GradientColorKey(PrimordiaPalette.Hex("#FF5A52"), 0f), new GradientColorKey(PrimordiaPalette.Hex("#8F1D24"), 1f) },
                new[] { new GradientAlphaKey(0.62f, 0f), new GradientAlphaKey(0f, 1f) });

            for (int i = 0; i < 18; i++)
            {
                var go = new GameObject($"SpineProj_{i}");
                go.transform.SetParent(_spinePoolRoot, false);
                go.AddComponent<MeshFilter>().sharedMesh = _spineMesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = _spineMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;

                var tr = go.AddComponent<TrailRenderer>();
                tr.sharedMaterial = _spineTrailMat;
                tr.colorGradient = trailGrad;
                tr.minVertexDistance = 0.06f;
                tr.time = 0.16f;
                tr.startWidth = 0.075f;
                tr.endWidth = 0.0f;
                tr.shadowCastingMode = ShadowCastingMode.Off;
                tr.receiveShadows = false;

                go.SetActive(false);
                _spinePool.Add(new SpineProjectile
                {
                    go = go,
                    tf = go.transform,
                    trail = tr
                });
            }
        }

        private void SpawnSpineVolleyVfx(Vector3 origin, float radius, int level)
        {
            EnsureSpineVolleyPool();
            Color darkCrimson = PrimordiaPalette.Hex("#8F1D24");
            Color tipCrimson = PrimordiaPalette.Hex("#E05252");
            float reach = Mathf.Max(5.5f, radius * 1.12f);
            const float dur = 0.42f;
            int count = _spinePool.Count;
            float baseScale = Mathf.Lerp(0.48f, 0.72f, (Mathf.Clamp(level, 1, 5) - 1) / 4f);
            for (int i = 0; i < count; i++)
            {
                float ang = (i / (float)count) * Mathf.PI * 2f + Random.Range(-5f, 5f) * Mathf.Deg2Rad;
                Vector3 dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                float spdMult = Random.Range(0.88f, 1.18f);
                float szMult = Random.Range(0.85f, 1.20f);
                float delay = Random.Range(0f, 0.05f);
                SpineProjectile sp = _spinePool[i];
                sp.active = true;
                sp.launched = delay <= 0.001f;
                sp.launchDelay = delay;
                sp.origin = origin + Vector3.up * 0.38f + dir * 0.45f;
                sp.dir = dir;
                sp.elapsed = 0f;
                sp.duration = dur / spdMult;
                sp.speed = (reach / dur) * spdMult;
                sp.baseScale = baseScale;
                sp.sizeMult = szMult;
                sp.tf.position = sp.origin;
                sp.tf.rotation = Quaternion.LookRotation(dir, Vector3.up) * Quaternion.Euler(90f, 0f, 0f);
                sp.tf.localScale = new Vector3(baseScale * szMult, baseScale * szMult * 1.75f, baseScale * szMult);
                if (sp.trail != null) sp.trail.Clear();
                sp.go.SetActive(sp.launched);
            }
            ShockwavePulseEffect.Instance?.EmitOrganicAreaSpores(origin + Vector3.up * 0.32f, radius * 0.42f, darkCrimson, tipCrimson, 16, 2.5f, 7.2f);
        }

        private void SpawnFrontalSpineBarrageVfx(Vector3 origin, Vector3 forward, float range, float coneHalfAngleDeg, int level)
        {
            EnsureSpineVolleyPool();
            Color darkCrimson = PrimordiaPalette.Hex("#8F1D24");
            Color tipCrimson = PrimordiaPalette.Hex("#E05252");
            Vector3 fwd = new Vector3(forward.x, 0f, forward.z);
            if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
            fwd.Normalize();
            const float dur = 0.42f;
            int fireCount = Mathf.Clamp(9 + (level + 1) / 2, 9, 12);
            float baseScale = Mathf.Lerp(0.85f, 1.15f, (Mathf.Clamp(level, 1, 5) - 1) / 4f);
            for (int i = 0; i < _spinePool.Count; i++)
            {
                SpineProjectile sp = _spinePool[i];
                if (i >= fireCount)
                {
                    sp.active = false;
                    sp.launched = false;
                    if (sp.trail != null) sp.trail.Clear();
                    if (sp.go != null) sp.go.SetActive(false);
                    continue;
                }
                float t = fireCount > 1 ? (i / (float)(fireCount - 1)) * 2f - 1f : 0f;
                float yawOff = Mathf.Clamp(t * (coneHalfAngleDeg * 0.82f) + Random.Range(-5.5f, 5.5f), -coneHalfAngleDeg, coneHalfAngleDeg);
                Vector3 dir = Quaternion.Euler(0f, yawOff, 0f) * fwd;
                float spdMult = Random.Range(0.88f, 1.18f);
                float szMult = Random.Range(0.85f, 1.20f);
                float stagger = (i / (float)Mathf.Max(1, fireCount - 1)) * 0.14f + Random.Range(-0.01f, 0.01f);
                stagger = Mathf.Clamp(stagger, 0f, 0.14f);
                float yOff = Random.Range(0.45f, 0.72f);

                sp.active = true;
                sp.launched = stagger <= 0.001f;
                sp.launchDelay = stagger;
                sp.origin = origin + Vector3.up * yOff + dir * 0.72f;
                sp.dir = dir;
                sp.elapsed = 0f;
                sp.duration = dur / spdMult;
                sp.speed = (range / dur) * spdMult;
                sp.baseScale = baseScale;
                sp.sizeMult = szMult;
                sp.tf.position = sp.origin;
                sp.tf.rotation = Quaternion.LookRotation(dir, Vector3.up) * Quaternion.Euler(90f, 0f, 0f);
                sp.tf.localScale = new Vector3(baseScale * szMult, baseScale * szMult * 2.45f, baseScale * szMult);
                if (sp.trail != null) sp.trail.Clear();
                sp.go.SetActive(sp.launched);
            }
            ShockwavePulseEffect.Instance?.EmitOrganicAreaSpores(origin + fwd * 1.15f + Vector3.up * 0.48f, 1.2f, darkCrimson, tipCrimson, 10, 3.2f, 7.8f);
        }

        private void UpdateBiomechEra3PassiveAura(float dt)
        {
            if (!IsBiomechPassiveAuraActiveDebug) return;
            EnsureVenomSystemInitialized();

            float auraR = CurrentBiomechAuraRadiusDebug;
            bool overload = _biomechOverloadTimer > 0f;
            _biomechAuraTickTimer -= dt;
            if (_biomechAuraTickTimer <= 0f)
            {
                _biomechAuraTickTimer = 0.35f;
                PredatorManager.Instance?.TickBiomechElectrolyticAura(transform.position, auraR, overload, VortexLevel);
            }

            // Nube verde suave y continua rodeando al organismo (0 PointLights, 100% pooled)
            _biomechAuraSmokeTimer -= dt;
            if (_biomechAuraSmokeTimer <= 0f && _venomSmokeParticles != null && !_venomHiddenForShowcase)
            {
                int currentCount = _venomSmokeParticles.particleCount;
                int maxP = overload ? 44 : 28;
                _biomechAuraSmokeTimer = overload ? 0.055f : 0.09f;
                int emitBatch = (!overload && currentCount < 10) ? 2 : 1;
                if (currentCount < maxP)
                {
                    for (int e = 0; e < emitBatch && _venomSmokeParticles.particleCount < maxP; e++)
                    {
                        float ang = Random.Range(0f, Mathf.PI * 2f);
                        float dist = overload
                            ? Random.Range(0.45f, Mathf.Min(auraR * 0.65f, 5.2f))
                            : Random.Range(0.35f, 2.35f);
                        Vector3 pPos = transform.position + new Vector3(Mathf.Cos(ang) * dist, 0f, Mathf.Sin(ang) * dist);
                        float gY = GroundYAt(pPos);
                        pPos.y = gY + Random.Range(0.58f, 0.95f);
                        Color mist = Color.Lerp(PrimordiaPalette.Hex("#3CE82A"), PrimordiaPalette.Hex("#58FF45"), Random.value);
                        mist.a = overload ? Random.Range(0.18f, 0.26f) : Random.Range(0.14f, 0.22f);
                        _venomSmokeParticles.Emit(new ParticleSystem.EmitParams
                        {
                            position = pPos,
                            velocity = new Vector3(Mathf.Cos(ang) * (overload ? 0.55f : 0.22f), Random.Range(0.05f, 0.14f), Mathf.Sin(ang) * (overload ? 0.55f : 0.22f)),
                            startSize = overload ? Random.Range(2.0f, 2.8f) : Random.Range(1.45f, 2.05f),
                            startLifetime = overload ? Random.Range(1.05f, 1.45f) : Random.Range(1.25f, 1.80f),
                            startColor = mist
                        }, 1);
                    }
                }
            }
        }

        private void UpdateSpineVolleyPool(float dt)
        {
            for (int i = 0; i < _spinePool.Count; i++)
            {
                SpineProjectile sp = _spinePool[i];
                if (!sp.active) continue;
                if (!sp.launched)
                {
                    sp.launchDelay -= dt;
                    if (sp.launchDelay > 0f) continue;
                    sp.launched = true;
                    sp.tf.position = sp.origin;
                    if (sp.trail != null) sp.trail.Clear();
                    sp.go.SetActive(true);
                }
                sp.elapsed += dt;
                float u = sp.elapsed / Mathf.Max(0.05f, sp.duration);
                if (u >= 1f)
                {
                    sp.active = false;
                    sp.launched = false;
                    if (sp.trail != null) sp.trail.Clear();
                    if (sp.go != null) sp.go.SetActive(false);
                    continue;
                }
                sp.tf.position += sp.dir * (sp.speed * dt);
                float fade = Mathf.Lerp(1f, 0.38f, u * u);
                float sXZ = sp.baseScale * sp.sizeMult * fade;
                float sY = sp.baseScale * sp.sizeMult * Mathf.Lerp(2.45f, 0.95f, u);
                sp.tf.localScale = new Vector3(sXZ, sY, sXZ);
            }
        }

        private void EnsureBiomechLightningPool()
        {
            if (_biomechBoltRoot != null) return;
            _biomechBoltRoot = new GameObject("__BiomechLightningPool").transform;
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
            _biomechBoltMat = new Material(unlit);
            // Azul electrico saturado sin HDR > 1.0 ni quemar a blanco
            _biomechBoltMat.SetColor("_BaseColor", new Color(0.08f, 0.72f, 1.00f, 0.94f));
            _biomechBoltMat.SetFloat("_Surface", 1f);
            _biomechBoltMat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            _biomechBoltMat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            _biomechBoltMat.SetInt("_ZWrite", 0);
            _biomechBoltMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            _biomechBoltMat.renderQueue = 3022;

            _biomechBoltGrad = new Gradient();
            _biomechBoltGrad.SetKeys(
                new[]
                {
                    new GradientColorKey(PrimordiaPalette.Hex("#146BFF"), 0f),
                    new GradientColorKey(PrimordiaPalette.Hex("#00B8FF"), 0.45f),
                    new GradientColorKey(PrimordiaPalette.Hex("#00B8FF"), 0.55f),
                    new GradientColorKey(PrimordiaPalette.Hex("#146BFF"), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0.28f, 0f),
                    new GradientAlphaKey(0.96f, 0.45f),
                    new GradientAlphaKey(0.96f, 0.55f),
                    new GradientAlphaKey(0.18f, 1f)
                });

            for (int i = 0; i < BiomechBoltCount; i++)
                _biomechBolts[i] = CreatePooledBolt($"BiomechCloudBolt_{i}", 0.036f, 0.010f);
            for (int i = 0; i < BiomechForkBoltCount; i++)
                _biomechForkBolts[i] = CreatePooledBolt($"BiomechForkBolt_{i}", 0.022f, 0.006f);
            for (int i = 0; i < BiomechAuraBoltCount; i++)
            {
                _biomechAuraBolts[i] = CreatePooledBolt($"BiomechAuraBolt_{i}", 0.032f, 0.008f);
                _biomechAuraBoltTimers[i] = Random.Range(0.01f, 0.08f);
                _biomechAuraBoltVisible[i] = false;
            }
            for (int i = 0; i < BiomechTargetArcCount; i++)
                _biomechTargetArcs[i] = CreatePooledBolt($"BiomechTargetArc_{i}", 0.036f, 0.010f);
        }

        private LineRenderer CreatePooledBolt(string name, float startWidth, float endWidth)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_biomechBoltRoot, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.positionCount = 6;
            lr.startWidth = startWidth;
            lr.endWidth = endWidth;
            lr.numCapVertices = 2;
            lr.colorGradient = _biomechBoltGrad;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.sharedMaterial = _biomechBoltMat;
            go.SetActive(false);
            return lr;
        }

        private void SpawnElectrolyticPulseVfx(Vector3 origin, float radius, float duration)
        {
            EnsureVenomSystemInitialized();
            EnsureBiomechLightningPool();
            _electrolyticVfxCenter = new Vector3(origin.x, GroundYAt(origin), origin.z);
            _electrolyticVfxRadius = Mathf.Max(4.0f, radius);
            _electrolyticVfxRemaining = duration;
            _biomechBoltJitterTimer = 0f;

            // Expansion suave de nube verde toxica (#3CE82A -> #58FF45) sin aro plano chillon
            if (_venomSmokeParticles != null)
            {
                for (int i = 0; i < 20; i++)
                {
                    float ang = (i / 20f) * Mathf.PI * 2f + Random.Range(-0.22f, 0.22f);
                    float dist = Mathf.Min(_electrolyticVfxRadius * 0.60f, 4.8f) * Mathf.Sqrt(Random.Range(0.08f, 0.90f));
                    Vector3 dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                    Vector3 pPos = _electrolyticVfxCenter + dir * dist;
                    pPos.y = GroundYAt(pPos) + Random.Range(0.58f, 0.96f);
                    Color c = Color.Lerp(PrimordiaPalette.Hex("#3CE82A"), PrimordiaPalette.Hex("#58FF45"), Random.value);
                    c.a = Random.Range(0.18f, 0.26f);
                    var ep = new ParticleSystem.EmitParams
                    {
                        position = pPos,
                        velocity = dir * Random.Range(0.35f, 1.05f) + Vector3.up * Random.Range(0.08f, 0.24f),
                        startSize = Random.Range(1.8f, 2.5f),
                        startLifetime = Random.Range(0.95f, Mathf.Max(1.05f, duration)),
                        startColor = c
                    };
                    _venomSmokeParticles.Emit(ep, 1);
                }
            }
            if (_venomSprayParticles != null)
            {
                Color neonBlue = PrimordiaPalette.Hex("#00B8FF");
                Color deepBlue = PrimordiaPalette.Hex("#146BFF");
                for (int i = 0; i < 10; i++)
                {
                    float ang = Random.Range(0f, Mathf.PI * 2f);
                    float dist = Random.Range(0.4f, Mathf.Min(_electrolyticVfxRadius * 0.45f, 3.2f));
                    Vector3 dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                    Color c = i % 2 == 0 ? neonBlue : deepBlue;
                    c.a = 0.65f;
                    var ep = new ParticleSystem.EmitParams
                    {
                        position = _electrolyticVfxCenter + dir * dist + Vector3.up * Random.Range(0.28f, 0.78f),
                        velocity = dir * Random.Range(0.45f, 1.35f) + Vector3.up * Random.Range(0.2f, 0.65f),
                        startSize = Random.Range(0.22f, 0.42f),
                        startLifetime = Random.Range(0.28f, 0.55f),
                        startColor = c
                    };
                    _venomSprayParticles.Emit(ep, 1);
                }
            }
            JitterCloudBolts(_electrolyticVfxCenter, _electrolyticVfxRadius, 5, 0.036f);
        }

        private void JitterCloudBolts(Vector3 center, float radius, int activeBolts, float width)
        {
            if (_biomechBoltRoot == null) return;
            float maxRad = Mathf.Clamp(radius * 0.45f, 1.4f, 3.6f);
            for (int i = 0; i < BiomechBoltCount; i++)
            {
                LineRenderer lr = _biomechBolts[i];
                if (lr == null) continue;
                bool show = i < activeBolts;
                lr.gameObject.SetActive(show);
                if (!show) continue;
                lr.startWidth = width;
                lr.endWidth = width * 0.28f;
                float a0 = Random.Range(0f, Mathf.PI * 2f);
                float r0 = Random.Range(0.30f, maxRad * 0.62f);
                float len = Random.Range(0.65f, 1.45f);
                float dirAng = Random.Range(0f, Mathf.PI * 2f);
                Vector3 p0 = new Vector3(center.x + Mathf.Cos(a0) * r0, 0f, center.z + Mathf.Sin(a0) * r0);
                float g0 = GroundYAt(p0);
                p0.y = g0 + Random.Range(0.28f, 0.75f);
                Vector3 p1 = p0 + new Vector3(Mathf.Cos(dirAng) * len, Random.Range(-0.18f, 0.22f), Mathf.Sin(dirAng) * len);
                Vector2 rel = new Vector2(p1.x - center.x, p1.z - center.z);
                if (rel.magnitude > maxRad)
                {
                    rel = rel.normalized * maxRad;
                    p1.x = center.x + rel.x;
                    p1.z = center.z + rel.y;
                }
                p1.y = Mathf.Clamp(p1.y, g0 + 0.22f, g0 + 0.88f);
                for (int k = 0; k < 6; k++)
                {
                    float t = k / 5f;
                    Vector3 pt = Vector3.Lerp(p0, p1, t);
                    if (k > 0 && k < 5)
                        pt += new Vector3(Random.Range(-0.09f, 0.09f), Random.Range(-0.06f, 0.06f), Random.Range(-0.09f, 0.09f));
                    lr.SetPosition(k, pt);
                }
                // Sub-rama corta pooled saliendo del punto medio
                if (i < BiomechForkBoltCount && _biomechForkBolts[i] != null)
                {
                    LineRenderer fk = _biomechForkBolts[i];
                    fk.gameObject.SetActive(true);
                    Vector3 mid = Vector3.Lerp(p0, p1, Random.Range(0.35f, 0.65f));
                    float fa = dirAng + (i % 2 == 0 ? 1f : -1f) * Random.Range(0.65f, 1.35f);
                    float fr = Random.Range(0.28f, 0.58f);
                    Vector3 fend = mid + new Vector3(Mathf.Cos(fa) * fr, Random.Range(-0.12f, 0.14f), Mathf.Sin(fa) * fr);
                    fend.y = Mathf.Clamp(fend.y, g0 + 0.20f, g0 + 0.86f);
                    for (int k = 0; k < 6; k++)
                    {
                        float t = k / 5f;
                        Vector3 pt = Vector3.Lerp(mid, fend, t);
                        if (k > 0 && k < 5)
                            pt += new Vector3(Random.Range(-0.055f, 0.055f), Random.Range(-0.04f, 0.04f), Random.Range(-0.055f, 0.055f));
                        fk.SetPosition(k, pt);
                    }
                }
            }
            for (int i = activeBolts; i < BiomechForkBoltCount; i++)
                if (_biomechForkBolts[i] != null && _biomechForkBolts[i].gameObject.activeSelf)
                    _biomechForkBolts[i].gameObject.SetActive(false);
        }

        private void UpdateElectrolyticAndBiomechLightning(float dt)
        {
            bool era3Biomech = _activeScale >= 3 && !IsApexVisualActive && ResolveEffectiveVisualPathway(EconomyManager.Instance) == EvolutionBranch.TechRadioactive;

            // Nube activa: Pulso Electrolitico en Era II O Nube Venenosa de Forma Biomecanica en Era III
            Vector3 cloudCenter = Vector3.zero;
            float cloudRadius = 0f;
            bool showCloudBolts = false;
            if (_electrolyticVfxRemaining > 0f)
            {
                _electrolyticVfxRemaining = Mathf.Max(0f, _electrolyticVfxRemaining - dt);
                if (_electrolyticVfxRemaining > 0f)
                {
                    cloudCenter = _electrolyticVfxCenter;
                    cloudRadius = _electrolyticVfxRadius;
                    showCloudBolts = true;
                }
            }
            else if (era3Biomech && !_venomHiddenForShowcase)
            {
                for (int i = 0; i < _venomClouds.Count; i++)
                {
                    VenomCloudInstance c = _venomClouds[i];
                    if (!c.active) continue;
                    float expandU = Mathf.Clamp01(c.elapsed / 0.60f);
                    float expand01 = 1f - Mathf.Pow(1f - expandU, 3f);
                    cloudCenter = c.center;
                    cloudRadius = Mathf.Lerp(0.8f, c.targetRadius, expand01);
                    showCloudBolts = true;
                    break;
                }
            }

            if (showCloudBolts)
            {
                EnsureBiomechLightningPool();
                _biomechBoltJitterTimer -= dt;
                if (_biomechBoltJitterTimer <= 0f)
                {
                    _biomechBoltJitterTimer = 0.08f;
                    JitterCloudBolts(_electrolyticVfxRemaining > 0f && _biomechOverloadTimer > 0f ? transform.position : cloudCenter, cloudRadius, 5, 0.036f);
                }
            }
            else if (_biomechBoltRoot != null)
            {
                for (int i = 0; i < BiomechBoltCount; i++)
                    if (_biomechBolts[i] != null && _biomechBolts[i].gameObject.activeSelf)
                        _biomechBolts[i].gameObject.SetActive(false);
                for (int i = 0; i < BiomechForkBoltCount; i++)
                    if (_biomechForkBolts[i] != null && _biomechForkBolts[i].gameObject.activeSelf)
                        _biomechForkBolts[i].gameObject.SetActive(false);
            }

            // Rafaga breve (0.22s) de rayos azul neon finos hacia fragmentos radiactivos y enemigos en rango
            if (_biomechTargetArcTimer > 0f && !_venomHiddenForShowcase)
            {
                EnsureBiomechLightningPool();
                _arcTargetBuffer.Clear();
                ResourceNodeManager.Instance?.GetActivePulledShardPositions(_arcTargetBuffer);
                PredatorManager.Instance?.GetNearbyActiveEnemyPositions(transform.position, _biomechOverloadRadius + 2.0f, _arcTargetBuffer);
                Vector3 src = transform.position + Vector3.up * 0.55f;
                for (int i = 0; i < BiomechTargetArcCount; i++)
                {
                    LineRenderer arc = _biomechTargetArcs[i];
                    if (arc == null) continue;
                    bool showArc = i < _arcTargetBuffer.Count;
                    arc.gameObject.SetActive(showArc);
                    if (!showArc) continue;
                    Vector3 dst = _arcTargetBuffer[i];
                    for (int k = 0; k < 6; k++)
                    {
                        float t = k / 5f;
                        Vector3 pt = Vector3.Lerp(src, dst, t);
                        if (k > 0 && k < 5)
                            pt += new Vector3(Random.Range(-0.14f, 0.14f), Random.Range(-0.09f, 0.12f), Random.Range(-0.14f, 0.14f));
                        arc.SetPosition(k, pt);
                    }
                }
            }
            else if (_biomechBoltRoot != null)
            {
                for (int i = 0; i < BiomechTargetArcCount; i++)
                    if (_biomechTargetArcs[i] != null && _biomechTargetArcs[i].gameObject.activeSelf)
                        _biomechTargetArcs[i].gameObject.SetActive(false);
            }

            // En Era III Biomecanica: micro-rayos azul neon cortos y finos (0.45-1.15m) contenidos dentro de la nube verde
            if (IsBiomechPassiveAuraActiveDebug && !_venomHiddenForShowcase)
            {
                EnsureBiomechLightningPool();
                float maxMistR = _biomechOverloadTimer > 0f ? 4.5f : 2.35f;
                float gPlayer = GroundYAt(transform.position);
                for (int i = 0; i < BiomechAuraBoltCount; i++)
                {
                    LineRenderer lr = _biomechAuraBolts[i];
                    if (lr == null) continue;
                    _biomechAuraBoltTimers[i] -= dt;
                    if (_biomechAuraBoltTimers[i] <= 0f)
                    {
                        _biomechAuraBoltVisible[i] = !_biomechAuraBoltVisible[i];
                        if (_biomechAuraBoltVisible[i])
                        {
                            _biomechAuraBoltTimers[i] = Random.Range(0.06f, 0.13f);
                            lr.startWidth = 0.032f;
                            lr.endWidth = 0.008f;
                            float a0 = Random.Range(0f, Mathf.PI * 2f);
                            float r0 = Random.Range(0.35f, _biomechOverloadTimer > 0f ? 2.6f : 1.35f);
                            float len = Random.Range(0.45f, 1.15f);
                            float dirAng = Random.Range(0f, Mathf.PI * 2f);
                            Vector3 p0 = new Vector3(
                                transform.position.x + Mathf.Cos(a0) * r0,
                                gPlayer + Random.Range(0.28f, 0.72f),
                                transform.position.z + Mathf.Sin(a0) * r0);
                            Vector3 p1 = p0 + new Vector3(
                                Mathf.Cos(dirAng) * len,
                                Random.Range(-0.14f, 0.16f),
                                Mathf.Sin(dirAng) * len);
                            Vector2 rel = new Vector2(p1.x - transform.position.x, p1.z - transform.position.z);
                            if (rel.magnitude > maxMistR)
                            {
                                rel = rel.normalized * maxMistR;
                                p1.x = transform.position.x + rel.x;
                                p1.z = transform.position.z + rel.y;
                            }
                            p1.y = Mathf.Clamp(p1.y, gPlayer + 0.24f, gPlayer + 0.85f);
                            for (int k = 0; k < 6; k++)
                            {
                                float t = k / 5f;
                                Vector3 pt = Vector3.Lerp(p0, p1, t);
                                if (k > 0 && k < 5)
                                    pt += new Vector3(Random.Range(-0.085f, 0.085f), Random.Range(-0.055f, 0.055f), Random.Range(-0.085f, 0.085f));
                                lr.SetPosition(k, pt);
                            }
                            lr.gameObject.SetActive(true);
                        }
                        else
                        {
                            _biomechAuraBoltTimers[i] = Random.Range(0.03f, 0.09f);
                            lr.gameObject.SetActive(false);
                        }
                    }
                }
            }
            else if (_biomechBoltRoot != null)
            {
                for (int i = 0; i < BiomechAuraBoltCount; i++)
                {
                    _biomechAuraBoltVisible[i] = false;
                    if (_biomechAuraBolts[i] != null && _biomechAuraBolts[i].gameObject.activeSelf)
                        _biomechAuraBolts[i].gameObject.SetActive(false);
                }
            }
        }

        private void DeactivateBiomechLightningBolts()
        {
            if (_biomechBoltRoot == null) return;
            for (int i = 0; i < BiomechBoltCount; i++)
                if (_biomechBolts[i] != null) _biomechBolts[i].gameObject.SetActive(false);
            for (int i = 0; i < BiomechForkBoltCount; i++)
                if (_biomechForkBolts[i] != null) _biomechForkBolts[i].gameObject.SetActive(false);
            for (int i = 0; i < BiomechAuraBoltCount; i++)
                if (_biomechAuraBolts[i] != null) _biomechAuraBolts[i].gameObject.SetActive(false);
            for (int i = 0; i < BiomechTargetArcCount; i++)
                if (_biomechTargetArcs[i] != null) _biomechTargetArcs[i].gameObject.SetActive(false);
        }

        private void DeactivateEra2BranchVfx()
        {
            _electrolyticVfxRemaining = 0f;
            for (int i = 0; i < _spinePool.Count; i++)
            {
                _spinePool[i].active = false;
                if (_spinePool[i].go != null) _spinePool[i].go.SetActive(false);
            }
            DeactivateBiomechLightningBolts();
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
                main.maxParticles = 64;
                main.simulationSpace = ParticleSystemSimulationSpace.World;

                var em = _venomSmokeParticles.emission;
                em.enabled = false;

                var rotLife = _venomSmokeParticles.rotationOverLifetime;
                rotLife.enabled = true;
                rotLife.z = new ParticleSystem.MinMaxCurve(-0.32f, 0.32f);

                var noise = _venomSmokeParticles.noise;
                noise.enabled = true;
                noise.strength = 0.45f;
                noise.frequency = 0.30f;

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
                    new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.85f, 0.22f), new GradientAlphaKey(0.55f, 0.60f), new GradientAlphaKey(0f, 1f) });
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
                    _venomSmokeMat.SetFloat("_SoftParticlesNearFadeDistance", 0.45f);
                    _venomSmokeMat.SetFloat("_SoftParticlesFarFadeDistance", 2.80f);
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
                    if (_venomGlowTex == null)
                        _venomGlowTex = ProceduralTextureFactory.CreateSoftGlowCircleTexture(128);
                    _venomParticleMat.SetTexture("_BaseMap", _venomGlowTex);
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
                    if (r2 >= 0.64f)
                    {
                        cols[y * size + x] = new Color(0f, 0f, 0f, 0f);
                        continue;
                    }
                    float normR2 = r2 / 0.64f;
                    float falloff = Mathf.Pow(Mathf.Clamp01(1f - normR2), 3.0f);
                    float gauss = Mathf.Exp(-3.0f * normR2) * falloff;
                    float wisp = 0.88f + 0.08f * Mathf.Sin(nx * 3.8f + ny * 2.9f) + 0.04f * Mathf.Cos(ny * 5.8f - nx * 4.4f);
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
            DeactivateBiomechLightningBolts();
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
                            bool isE3Biomech = _activeScale >= 3 && !IsApexVisualActive && ResolveEffectiveVisualPathway(EconomyManager.Instance) == EvolutionBranch.TechRadioactive;
                            Color pc = (isE3Biomech && Random.value < 0.36f)
                                ? PrimordiaPalette.Hex("#38E8FF")
                                : (Random.value < 0.58f ? PrimordiaPalette.Hex("#6BFF38") : PrimordiaPalette.Hex("#22E58B"));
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
            EconomyManager eco = EconomyManager.Instance;
            bool ePressedNow = kb != null && kb.eKey.wasPressedThisFrame;
            bool eHeld = (kb != null && kb.eKey.isPressed) || DebugHoldFlightKey;

            if (eHeld)
                _eKeyHoldTimer += Time.deltaTime;
            else
                _eKeyHoldTimer = 0f;

            // Desplegar Vuelo Secreto al mantener [E] >= 0.25s (en suelo o durante el salto)
            if (_activeScale >= 3 && eco != null && eco.SecretFlightUnlocked
                && !IsSecretFlying && !IsRespawning && eHeld && _eKeyHoldTimer >= 0.25f && _wingImpulseNormalized > 0.08f)
            {
                EnterSecretFlight();
                return;
            }

            if (ePressedNow && !IsAirborneFlight)
                TriggerAmphibiousLeap();
        }

        private void EnterSecretFlight()
        {
            EnsureSecretFlightWings();
            PositionWingsRootForStage();
            _isPerchedOnCap = false;
            _leapActiveTimer = 0f;
            _dashActiveTimer = 0f;
            _dashChargeTimer = 0f;
            CurrentLeapHeightOffset = 0f;
            IsSecretFlying = true;
            _isGlidingDescent = false;
            if (leapGroundShadowTf != null) leapGroundShadowTf.gameObject.SetActive(false);
            if (_wingsRoot != null) _wingsRoot.SetActive(true);
            RefreshWingColorForBranch();
            PrimordiaAudio.Instance?.PlaySeismicLeapLaunch();
            OrbitalCameraRig.Instance?.TriggerDashFovKick(3.2f, 0.42f);
        }

        private void PositionWingsRootForStage()
        {
            if (_wingsRoot == null) return;
            int stage = _showcaseStageOverride >= 0
                ? _showcaseStageOverride
                : (EconomyManager.Instance != null ? EconomyManager.Instance.CurrentTaxonomicStage : 0);
            _wingsRoot.transform.localPosition = stage >= 3
                ? new Vector3(-0.02f, 0.72f, 0.14f)
                : (stage == 2 ? new Vector3(-0.01f, 0.42f, 0.12f)
                : (stage == 1 ? new Vector3(0.00f, 0.48f, -0.02f)
                : new Vector3(0.00f, 0.64f, -0.04f)));
        }

        private void UpdateSecretFlightMovement(float dt, Vector3 desiredDir, EconomyManager eco, bool useChunkWorld)
        {
            Keyboard kb = Keyboard.current;
            bool eHeld = (kb != null && kb.eKey.isPressed) || DebugHoldFlightKey;
            bool boostHeld = kb != null && (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed);
            if (!eHeld || (!DevInfiniteWingImpulse && _wingImpulseNormalized <= 0.005f) || eco == null || !eco.SecretFlightUnlocked)
            {
                IsSecretFlying = false;
                _isGlidingDescent = true;
            }
            if (DevInfiniteWingImpulse)
                _wingImpulseNormalized = 1.0f;

            float baseSpeed = eco != null ? eco.MoveSpeed : 7.5f;
            float speedMult = boostHeld ? 1.88f : 1.48f;
            Vector3 targetVel = desiredDir * (baseSpeed * speedMult);
            _velocity = Vector3.Lerp(_velocity, targetVel, 1f - Mathf.Exp(-7.5f * dt));
            CurrentSpeed = _velocity.magnitude;

            Vector3 nextPos = transform.position + _velocity * dt;

            // Frontera de niebla (136-160m) 100% activa incluso en vuelo
            if (useChunkWorld && _tutorialBoundsRadius <= 0.01f)
            {
                float pushStart = Scale3ChunkManager.BorderPushStart;
                float hardLimit = Scale3ChunkManager.PlayableHalfExtent;
                if (Mathf.Abs(nextPos.x) > pushStart)
                {
                    float sign = Mathf.Sign(nextPos.x);
                    float pen = Mathf.Clamp01((Mathf.Abs(nextPos.x) - pushStart) / Mathf.Max(0.1f, hardLimit - pushStart));
                    nextPos.x -= sign * Mathf.Lerp(0f, 22f, pen * pen) * dt;
                    if (_velocity.x * sign > 0f) _velocity.x *= (1f - pen * 0.85f);
                }
                if (Mathf.Abs(nextPos.z) > pushStart)
                {
                    float sign = Mathf.Sign(nextPos.z);
                    float pen = Mathf.Clamp01((Mathf.Abs(nextPos.z) - pushStart) / Mathf.Max(0.1f, hardLimit - pushStart));
                    nextPos.z -= sign * Mathf.Lerp(0f, 22f, pen * pen) * dt;
                    if (_velocity.z * sign > 0f) _velocity.z *= (1f - pen * 0.85f);
                }
                nextPos.x = Mathf.Clamp(nextPos.x, -hardLimit, hardLimit);
                nextPos.z = Mathf.Clamp(nextPos.z, -hardLimit, hardLimit);
                Era3BorderFactor01 = Scale3MycorrhizalRig.ComputeBorderFogFactor01(nextPos);
            }

            float groundY = GroundYAt(nextPos);
            float curAlt = transform.position.y - groundY;

            if (IsSecretFlying)
            {
                float targetAlt = 13.0f;
                float newAlt = Mathf.MoveTowards(curAlt, targetAlt, (curAlt < targetAlt - 0.5f ? 9.5f : 4.2f) * dt);
                bool ascending = newAlt < targetAlt - 0.6f;
                if (!DevInfiniteWingImpulse)
                {
                    float drainRate = (ascending || boostHeld) ? 0.115f : 0.085f;
                    _wingImpulseNormalized = Mathf.Max(0f, _wingImpulseNormalized - drainRate * dt);
                }
                nextPos.y = groundY + newAlt;
                CurrentFlightAltitude = newAlt;
                _wingFlapPhase += dt * (ascending ? 11.2f : (boostHeld ? 8.4f : 5.2f));
            }
            else // Descenso planeado suave sin dano (aterrizable sobre hongos gigantes y trampolines)
            {
                float newAlt = Mathf.Max(0f, curAlt - 6.8f * dt);
                nextPos.y = groundY + newAlt;
                CurrentFlightAltitude = newAlt;
                _wingFlapPhase += dt * 3.0f;

                if (_activeScale >= 3 && Scale3MycorrhizalRig.Instance != null
                    && Scale3MycorrhizalRig.Instance.TryGetWalkableCapSurfaceAt(new Vector2(nextPos.x, nextPos.z), nextPos.y, 0.85f, out Scale3MycorrhizalRig.GiantMushroomCapData flyCap, out _)
                    && nextPos.y <= flyCap.capTopY + 0.24f)
                {
                    _isGlidingDescent = false;
                    IsSecretFlying = false;
                    CurrentFlightAltitude = 0f;
                    _eKeyHoldTimer = 0f;
                    if (flyCap.isTrampoline)
                    {
                        transform.position = nextPos;
                        TriggerTrampolineBounce(new Vector3(flyCap.centerXZ.x, flyCap.capTopY, flyCap.centerXZ.y), flyCap.poolItemIndex);
                        return;
                    }
                    _isPerchedOnCap = true;
                    _isPerchedOnColossalCap = flyCap.isColossalCanopy;
                    _perchedCapY = flyCap.capTopY;
                    nextPos.y = flyCap.capTopY + 0.18f;
                    transform.position = nextPos;
                    EmitTerrestrialDustPuff(nextPos, Vector3.up, 8, 0.24f);
                    return;
                }

                if (newAlt <= 0.05f)
                {
                    _isGlidingDescent = false;
                    CurrentFlightAltitude = 0f;
                    ResolveSolidObstacles(ref nextPos, 0.72f);
                    nextPos.y = GroundYAt(nextPos);
                    _eKeyHoldTimer = 0f;
                    EmitTerrestrialDustPuff(nextPos, Vector3.up, 8, 0.24f);
                }
            }

            if (CurrentFlightAltitude <= 3.2f)
                ResolveSolidObstacles(ref nextPos, 0.72f);

            transform.position = nextPos;
            float turnRate = 0f;
            if (_velocity.sqrMagnitude > 0.08f)
            {
                Quaternion targetRot = Quaternion.LookRotation(_velocity.normalized, Vector3.up);
                float prevYaw = transform.eulerAngles.y;
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, 1f - Mathf.Exp(-8.5f * dt));
                turnRate = Mathf.DeltaAngle(prevYaw, transform.eulerAngles.y) / Mathf.Max(0.004f, dt);
            }
            UpdateEra3ContactShadow(nextPos, CurrentFlightAltitude);

            // Banking organico hacia el interior del giro (16-26 deg) y cabeceo dinamico al ascender/planear
            float bankFromDir = desiredDir.sqrMagnitude > 0.05f ? -Vector3.Dot(desiredDir, transform.right) * 24f : 0f;
            float bankFromYaw = -Mathf.Clamp(turnRate * 0.18f, -24f, 24f);
            float targetBank = Mathf.Clamp(bankFromDir * 0.65f + bankFromYaw * 0.60f, -26f, 26f);
            float targetPitch = IsSecretFlying ? (CurrentFlightAltitude < 12.2f ? -14f : (boostHeld ? -7f : -3f)) : 10f;
            _flightBankRoll = Mathf.Lerp(_flightBankRoll, targetBank, 1f - Mathf.Exp(-7.5f * dt));
            _flightPitch = Mathf.Lerp(_flightPitch, targetPitch, 1f - Mathf.Exp(-6.5f * dt));

            if (visualRoot != null)
                visualRoot.localRotation = Quaternion.Slerp(visualRoot.localRotation, Quaternion.Euler(_flightPitch, 0f, _flightBankRoll), 1f - Mathf.Exp(-7.5f * dt));
        }

        private void UpdateWingsAndSilhouetteMotion(float dt)
        {
            // 1. Balanceo organico continuo de los zarcillos simbioticos
            if (_symbioticAttachRoot != null && _symbioticAttachRoot.activeInHierarchy)
            {
                float t = Time.unscaledTime;
                float spd = Mathf.Clamp01(CurrentSpeed / 9f);
                for (int i = 0; i < _symbioticFilaments.Count; i++)
                {
                    Transform tf = _symbioticFilaments[i];
                    if (tf == null || i >= _symbioticBaseRots.Count) continue;
                    float side = (i % 2 == 0) ? -1f : 1f;
                    float sway = Mathf.Sin(t * (2.6f + spd * 2.5f) + i * 0.72f) * (8f + spd * 11f);
                    float nod = Mathf.Cos(t * 2.1f + i * 0.9f) * (5f + spd * 7f);
                    tf.localRotation = _symbioticBaseRots[i] * Quaternion.Euler(nod, sway * side, sway * 0.45f);
                }
            }

            // 2. Alas 3D de Tripo: visibles y plegadas en suelo si Vuelo Secreto esta desbloqueado, desplegadas en vuelo
            EconomyManager eco = EconomyManager.Instance;
            bool apexActive = IsApexVisualActive;
            UpdateApexGoldParticles(apexActive && !IsRespawning);
            bool shouldShowWings = _activeScale >= 3 && eco != null && eco.SecretFlightUnlocked && !IsRespawning;
            if (!shouldShowWings)
            {
                if (_wingsRoot != null && _wingsRoot.activeSelf)
                {
                    _wingsRoot.SetActive(false);
                    if (_leftWingTrail != null) _leftWingTrail.emitting = false;
                    if (_rightWingTrail != null) _rightWingTrail.emitting = false;
                }
                return;
            }

            EnsureSecretFlightWings();
            if (_wingsRoot == null) return;
            if (!_wingsRoot.activeSelf) _wingsRoot.SetActive(true);
            PositionWingsRootForStage();
            RefreshWingColorForBranch();

            bool flying = IsAirborneFlight;
            _wingFold01 = Mathf.MoveTowards(_wingFold01, flying ? 0f : 1f, dt * (flying ? 5.2f : 2.6f));
            float smoothFold = _wingFold01 * _wingFold01 * (3f - 2f * _wingFold01);

            if (!flying)
            {
                _wingFlapPhase += dt * 1.4f;
                _flightBankRoll = Mathf.Lerp(_flightBankRoll, 0f, 1f - Mathf.Exp(-6f * dt));
                _flightPitch = Mathf.Lerp(_flightPitch, 0f, 1f - Mathf.Exp(-6f * dt));
            }

            if (_leftWingPivot != null && _rightWingPivot != null)
            {
                bool ascending = IsSecretFlying && CurrentFlightAltitude < 12.2f;
                float flapAmp = IsSecretFlying ? (ascending ? 28f : 14f) : (_isGlidingDescent ? 5f : 2.2f);
                float flapCenter = IsSecretFlying ? 11f : (_isGlidingDescent ? 16f : 24f);
                float flapAng = Mathf.Sin(_wingFlapPhase) * flapAmp + flapCenter;

                // Barrido organico hacia atras en mano izquierda de Unity: -yaw en izquierda, +yaw en derecha
                float foldYaw = Mathf.Lerp(16f, 62f, smoothFold);
                float foldPitch = Mathf.Lerp(flying ? 4f : 8f, 16f, smoothFold);
                float foldRoll = Mathf.Lerp(flapAng, 34f, smoothFold);
                float wingScaleFold = Mathf.Lerp(1.0f, 0.42f, smoothFold);

                _leftWingPivot.localRotation = Quaternion.Euler(foldPitch, -foldYaw, -foldRoll);
                _rightWingPivot.localRotation = Quaternion.Euler(foldPitch, foldYaw, foldRoll);
                _leftWingPivot.localScale = Vector3.one * wingScaleFold;
                _rightWingPivot.localScale = Vector3.one * wingScaleFold;
            }

            if (_leftWingTrail != null) _leftWingTrail.emitting = flying;
            if (_rightWingTrail != null) _rightWingTrail.emitting = flying;

            // Actualizar flex de vertices y color de venas en BioWingFlex.shader por MaterialPropertyBlock
            if (_usingTripoWings && _wingMpb != null && (_leftWingMr != null || _rightWingMr != null))
            {
                bool ascending = IsSecretFlying && CurrentFlightAltitude < 12.2f;
                float flexAmt = IsSecretFlying ? (ascending ? 0.16f : 0.085f) : (_isGlidingDescent ? 0.03f : 0.0f);
                float flutter = flying ? (IsSecretFlying ? 0.55f : 0.90f) : 0.05f;
                float sweep = Mathf.Lerp(flying ? 0.08f : 0.35f, 0.85f, smoothFold);
                Color branchCol = apexActive ? new Color(1.00f, 0.80f, 0.26f, 1f) : GetWingBranchColor(eco);
                bool seiNotApex = !apexActive && ResolveEffectiveVisualPathway(eco) == EvolutionBranch.Seismic;
                float pulse = apexActive
                    ? (flying ? 2.45f : 1.95f)
                    : ((flying ? (ascending ? 2.35f : 2.05f) : 1.45f) * (seiNotApex ? 0.78f : 1.0f));

                _wingMpb.Clear();
                _wingMpb.SetFloat("_FlexAmount", flexAmt);
                _wingMpb.SetFloat("_FlapPhase", _wingFlapPhase);
                _wingMpb.SetFloat("_GlideFlutter", flutter);
                _wingMpb.SetFloat("_SweepBack", sweep);
                _wingMpb.SetColor("_VeinTint", branchCol);
                _wingMpb.SetFloat("_VeinPulse", pulse);
                _wingMpb.SetFloat("_ApexAmount", apexActive ? 1.0f : 0.0f);
                if (_leftWingMr != null) _leftWingMr.SetPropertyBlock(_wingMpb);
                if (_rightWingMr != null) _rightWingMr.SetPropertyBlock(_wingMpb);
            }
        }

        private void EnsureApexGoldParticles()
        {
            if (_apexGoldParticles != null || visualRoot == null) return;
            EnsureVisualAssimilationRig();
            var psGo = new GameObject("__ApexGoldParticles");
            psGo.transform.SetParent(visualRoot, false);
            psGo.transform.localPosition = new Vector3(0f, 0.65f, 0.02f);
            _apexGoldParticles = psGo.AddComponent<ParticleSystem>();
            var main = _apexGoldParticles.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 18;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.65f, 1.15f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.22f, 0.52f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.18f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.00f, 0.84f, 0.30f, 0.90f),
                new Color(1.00f, 0.96f, 0.72f, 0.82f));
            var em = _apexGoldParticles.emission;
            em.enabled = false;
            em.rateOverTime = 10f;
            var sh = _apexGoldParticles.shape;
            sh.enabled = true;
            sh.shapeType = ParticleSystemShapeType.Sphere;
            sh.radius = 0.75f;
            var colLife = _apexGoldParticles.colorOverLifetime;
            colLife.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(ApexGoldColor, 0f), new GradientColorKey(ApexChampagneColor, 0.6f), new GradientColorKey(ApexGoldColor, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.92f, 0.20f), new GradientAlphaKey(0.55f, 0.68f), new GradientAlphaKey(0f, 1f) });
            colLife.color = g;
            var pr = psGo.GetComponent<ParticleSystemRenderer>();
            if (pr != null)
            {
                pr.shadowCastingMode = ShadowCastingMode.Off;
                pr.receiveShadows = false;
                if (_assimParticleMat != null) pr.sharedMaterial = _assimParticleMat;
            }
        }

        private void UpdateApexGoldParticles(bool active)
        {
            if (active) EnsureApexGoldParticles();
            if (_apexGoldParticles == null) return;
            var em = _apexGoldParticles.emission;
            em.enabled = active;
            if (active)
            {
                em.rateOverTime = (IsAirborneFlight || CurrentSpeed > 3.0f) ? 16f : 8f;
                if (!_apexGoldParticles.isPlaying) _apexGoldParticles.Play();
            }
        }

        private Color GetWingBranchColor(EconomyManager eco)
        {
            return GetUnifiedPathwayColor(ResolveEffectiveVisualPathway(eco));
        }

        private void EnsureSecretFlightWings()
        {
            if (_wingsRoot != null || visualRoot == null) return;
            _wingsRoot = new GameObject("__SecretFlightWings");
            _wingsRoot.transform.SetParent(visualRoot, false);
            PositionWingsRootForStage();

            _wingMpb = new MaterialPropertyBlock();
            Era3AssetRegistry reg = Era3AssetRegistry.Load();
            Mesh tripoMesh = null;
            Material tripoMat = null;
            if (reg != null && reg.propSovereignWing != null)
            {
                var srcMf = reg.propSovereignWing.GetComponentInChildren<MeshFilter>(true);
                var srcMr = reg.propSovereignWing.GetComponentInChildren<MeshRenderer>(true);
                if (srcMf != null) tripoMesh = srcMf.sharedMesh;
                if (srcMr != null) tripoMat = srcMr.sharedMaterial;
            }

            Shader flexSh = Shader.Find("Primordia/BioWingFlex");
            if (tripoMesh != null && flexSh != null)
            {
                _usingTripoWings = true;
                _wingFlexMat = new Material(flexSh) { enableInstancing = true };
                if (tripoMat != null)
                {
                    if (tripoMat.HasProperty("_BaseMap")) _wingFlexMat.SetTexture("_BaseMap", tripoMat.GetTexture("_BaseMap"));
                    if (tripoMat.HasProperty("_BumpMap")) _wingFlexMat.SetTexture("_BumpMap", tripoMat.GetTexture("_BumpMap"));
                    if (tripoMat.HasProperty("_MetallicGlossMap")) _wingFlexMat.SetTexture("_MetallicGlossMap", tripoMat.GetTexture("_MetallicGlossMap"));
                    if (tripoMat.HasProperty("_EmissionMap")) _wingFlexMat.SetTexture("_EmissionMap", tripoMat.GetTexture("_EmissionMap"));
                }
                // Coordenadas medidas en el FBX de Tripo: articulacion gruesa en (+0.48, 0, 0.27), punta fina en (-0.48, 0, 0.51)
                // Borde de ataque acorazado en +Z (cabeza), lobulo secundario en -Z (cola), cara dorsal en +Y
                _wingFlexMat.SetVector("_WingRootPosOS", new Vector4(0.48f, 0.0f, 0.267f, 1.0f / 0.96f));
                _wingFlexMat.SetVector("_WingAxisOS", new Vector4(-1f, 0f, 0f, 0f));
                _wingFlexMat.SetVector("_WingUpOS", new Vector4(0f, 1f, 0f, 0f));
                _wingFlexMat.SetVector("_WingChordOS", new Vector4(0f, 0f, -1f, 0f));
                _wingFlexMat.SetColor("_EmissionColor", Color.white);

                const float wingScale = 1.24f;
                _leftWingPivot = BuildTripoWing("LeftWing", -1f, tripoMesh, wingScale, out _leftWingMr, out _leftWingTrail);
                _rightWingPivot = BuildTripoWing("RightWing", 1f, tripoMesh, wingScale, out _rightWingMr, out _rightWingTrail);
            }
            else
            {
                _usingTripoWings = false;
                Shader litSh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Universal Render Pipeline/Unlit");
                _wingRibMat = new Material(litSh) { enableInstancing = true };
                _wingRibMat.SetColor("_BaseColor", new Color(0.14f, 0.16f, 0.18f, 1f));
                _wingMembraneTex = CreateWingMembraneTexture(64);
                Shader unlitSh = Shader.Find("Universal Render Pipeline/Unlit") ?? litSh;
                _wingMembraneMat = new Material(unlitSh) { enableInstancing = true };
                _wingMembraneMat.SetTexture("_BaseMap", _wingMembraneTex);
                _wingMembraneMat.SetColor("_BaseColor", new Color(0.24f, 0.90f, 0.86f, 0.90f));
                _wingMembraneMat.SetFloat("_Surface", 1f);
                _wingMembraneMat.SetOverrideTag("RenderType", "Transparent");
                _wingMembraneMat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                _wingMembraneMat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                _wingMembraneMat.SetInt("_ZWrite", 0);
                _wingMembraneMat.SetInt("_Cull", (int)CullMode.Off);
                _wingMembraneMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                _wingMembraneMat.renderQueue = 3015;
                _wingMembraneMeshL = BuildWingMembraneMesh(-1f);
                _wingMembraneMeshR = BuildWingMembraneMesh(1f);
                _leftWingPivot = BuildSingleWing("LeftWing", -1f, _wingMembraneMeshL);
                _rightWingPivot = BuildSingleWing("RightWing", 1f, _wingMembraneMeshR);
            }

            _wingsRoot.SetActive(false);
        }

        private Transform BuildTripoWing(string name, float side, Mesh mesh, float wingScale, out MeshRenderer mr, out TrailRenderer trail)
        {
            var pivot = new GameObject(name).transform;
            pivot.SetParent(_wingsRoot.transform, false);
            pivot.localPosition = new Vector3(side * 0.21f, 0f, 0f);

            var meshGo = new GameObject("TripoWingMesh");
            meshGo.transform.SetParent(pivot, false);
            // Sin giro Y=180: borde de ataque acorazado (+Z) apunta a la CABEZA (+Z), lobulo menor (0) a la COLA (-Z), dorsal (+Y) arriba
            meshGo.transform.localRotation = Quaternion.identity;
            meshGo.transform.localScale = new Vector3(-side * wingScale, wingScale, wingScale);
            meshGo.transform.localPosition = new Vector3(side * 0.48f * wingScale, 0f, -0.267f * wingScale);

            meshGo.AddComponent<MeshFilter>().sharedMesh = mesh;
            mr = meshGo.AddComponent<MeshRenderer>();
            mr.sharedMaterial = _wingFlexMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = true;

            // Estela fina aditiva en la punta alar sincronizada con el color de la via
            if (_wingTrailMat == null)
            {
                Shader trSh = Shader.Find("Universal Render Pipeline/Unlit");
                _wingTrailMat = new Material(trSh) { enableInstancing = true };
                _wingTrailMat.SetColor("_BaseColor", Color.white);
                _wingTrailMat.SetFloat("_Surface", 1f);
                _wingTrailMat.SetOverrideTag("RenderType", "Transparent");
                _wingTrailMat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                _wingTrailMat.SetInt("_DstBlend", (int)BlendMode.One);
                _wingTrailMat.SetInt("_ZWrite", 0);
                _wingTrailMat.SetInt("_Cull", (int)CullMode.Off);
                _wingTrailMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                _wingTrailMat.renderQueue = 3022;
            }
            var tipGo = new GameObject("WingtipTrail");
            tipGo.transform.SetParent(pivot, false);
            tipGo.transform.localPosition = new Vector3(side * 0.96f * wingScale, 0f, 0.24f * wingScale);
            trail = tipGo.AddComponent<TrailRenderer>();
            trail.sharedMaterial = _wingTrailMat;
            trail.time = 0.28f;
            trail.minVertexDistance = 0.06f;
            trail.startWidth = 0.065f;
            trail.endWidth = 0.0f;
            ApplyTrailBranchGradient(trail, GetUnifiedPathwayColor(ResolveEffectiveVisualPathway(EconomyManager.Instance)));
            trail.shadowCastingMode = ShadowCastingMode.Off;
            trail.receiveShadows = false;
            trail.emitting = false;
            return pivot;
        }

        private static void ApplyTrailBranchGradient(TrailRenderer trail, Color branchCol)
        {
            if (trail == null) return;
            var tGrad = new Gradient();
            Color silver = new Color(0.93f, 0.96f, 1.00f, 1f);
            Color gold = new Color(1.00f, 0.85f, 0.46f, 1f);
            tGrad.SetKeys(
                new[] { new GradientColorKey(silver, 0f), new GradientColorKey(gold, 0.55f), new GradientColorKey(branchCol * 0.85f, 1f) },
                new[] { new GradientAlphaKey(0.54f, 0f), new GradientAlphaKey(0.24f, 0.55f), new GradientAlphaKey(0.0f, 1f) });
            trail.colorGradient = tGrad;
        }

        private Transform BuildSingleWing(string name, float side, Mesh membraneMesh)
        {
            var pivot = new GameObject(name).transform;
            pivot.SetParent(_wingsRoot.transform, false);
            pivot.localPosition = new Vector3(side * 0.24f, 0f, 0f);

            var memGo = new GameObject("Membrane");
            memGo.transform.SetParent(pivot, false);
            memGo.AddComponent<MeshFilter>().sharedMesh = membraneMesh;
            var memMr = memGo.AddComponent<MeshRenderer>();
            memMr.sharedMaterial = _wingMembraneMat;
            memMr.shadowCastingMode = ShadowCastingMode.Off;
            memMr.receiveShadows = false;

            // 3 nervaduras bio-metalicas finas (0 colliders, 0 sombras)
            Vector3[] ribDirs = { new Vector3(side * 2.15f, 0.14f, 0.42f), new Vector3(side * 1.85f, 0.04f, -0.25f), new Vector3(side * 1.15f, -0.06f, -0.78f) };
            for (int r = 0; r < ribDirs.Length; r++)
            {
                var rib = GameObject.CreatePrimitive(PrimitiveType.Cube);
                rib.name = $"Rib_{r}";
                Destroy(rib.GetComponent<Collider>());
                rib.transform.SetParent(pivot, false);
                rib.transform.localPosition = ribDirs[r] * 0.5f;
                rib.transform.localRotation = Quaternion.FromToRotation(Vector3.right, ribDirs[r].normalized);
                rib.transform.localScale = new Vector3(ribDirs[r].magnitude, 0.038f, 0.048f);
                var rmr = rib.GetComponent<MeshRenderer>();
                rmr.sharedMaterial = _wingRibMat;
                rmr.shadowCastingMode = ShadowCastingMode.Off;
                rmr.receiveShadows = false;
            }
            return pivot;
        }

        private static Texture2D CreateWingMembraneTexture(int sz)
        {
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < sz; y++)
            {
                float v = y / (float)(sz - 1); // 0 borde trasero -> 1 borde de ataque
                for (int x = 0; x < sz; x++)
                {
                    float u = x / (float)(sz - 1); // 0 raiz -> 1 punta
                    // Interior vitreo translucido
                    float alpha = Mathf.Lerp(0.14f, 0.36f, v) * Mathf.Lerp(1.0f, 0.72f, u * u);
                    float brightness = Mathf.Lerp(0.62f, 0.98f, v);

                    // Nervaduras radiales luminosas y sutiles
                    float veinPhase = Mathf.Abs(Mathf.Sin((v * 3.8f + u * 0.85f) * Mathf.PI));
                    float vein = Mathf.SmoothStep(0.96f, 0.84f, veinPhase) * (1f - u * 0.25f);
                    alpha = Mathf.Max(alpha, vein * 0.72f);
                    brightness = Mathf.Lerp(brightness, 1.15f, vein * 0.55f);

                    // Borde de ataque y punta mas definidos
                    float leadEdge = Mathf.SmoothStep(0.84f, 0.98f, v);
                    float tipEdge = Mathf.SmoothStep(0.82f, 0.99f, u);
                    float rim = Mathf.Max(leadEdge, tipEdge * 0.88f);
                    alpha = Mathf.Max(alpha, rim * 0.82f);
                    brightness = Mathf.Lerp(brightness, 1.22f, rim * 0.6f);

                    // Borde trasero suavemente difuminado
                    alpha *= Mathf.SmoothStep(0.0f, 0.16f, v);
                    tex.SetPixel(x, y, new Color(brightness, brightness, brightness, Mathf.Clamp01(alpha)));
                }
            }
            tex.Apply(false, true);
            return tex;
        }

        private static Mesh BuildWingMembraneMesh(float side)
        {
            var verts = new Vector3[]
            {
                new Vector3(0f, 0f, 0.22f),
                new Vector3(side * 0.95f, 0.08f, 0.44f),
                new Vector3(side * 2.25f, 0.16f, 0.46f),
                new Vector3(side * 1.92f, 0.04f, -0.26f),
                new Vector3(side * 1.22f, -0.06f, -0.82f),
                new Vector3(side * 0.52f, -0.04f, -0.58f),
                new Vector3(0f, 0f, -0.34f)
            };
            var uvs = new Vector2[]
            {
                new Vector2(0.00f, 0.95f),
                new Vector2(0.42f, 0.98f),
                new Vector2(1.00f, 0.96f),
                new Vector2(0.86f, 0.42f),
                new Vector2(0.55f, 0.04f),
                new Vector2(0.24f, 0.14f),
                new Vector2(0.00f, 0.24f)
            };
            int[] tris = side > 0f
                ? new[] { 0, 1, 6, 1, 5, 6, 1, 3, 5, 1, 2, 3, 3, 4, 5 }
                : new[] { 0, 6, 1, 1, 6, 5, 1, 5, 3, 1, 3, 2, 3, 5, 4 };
            var mesh = new Mesh { name = side > 0f ? "Mesh_SecretWing_R" : "Mesh_SecretWing_L" };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private void RefreshWingColorForBranch()
        {
            EconomyManager eco = EconomyManager.Instance;
            bool apex = IsApexVisualActive;
            Color c = apex ? ApexGoldColor : GetWingBranchColor(eco);
            if (_wingTrailMat != null)
                _wingTrailMat.SetColor("_BaseColor", new Color(c.r, c.g, c.b, apex ? 0.82f : 0.65f));
            if (apex)
            {
                ApplyApexTrailGradient(_leftWingTrail);
                ApplyApexTrailGradient(_rightWingTrail);
            }
            else
            {
                ApplyTrailBranchGradient(_leftWingTrail, c);
                ApplyTrailBranchGradient(_rightWingTrail, c);
            }
            if (_wingMembraneMat != null)
                _wingMembraneMat.SetColor("_BaseColor", new Color(c.r, c.g, c.b, 0.90f));
        }

        private static void ApplyApexTrailGradient(TrailRenderer trail)
        {
            if (trail == null) return;
            var tGrad = new Gradient();
            tGrad.SetKeys(
                new[] { new GradientColorKey(ApexGoldColor, 0f), new GradientColorKey(ApexChampagneColor, 1f) },
                new[] { new GradientAlphaKey(0.88f, 0f), new GradientAlphaKey(0.0f, 1f) });
            trail.colorGradient = tGrad;
        }

        public bool TriggerAmphibiousLeap()
        {
            if (!IsLeapUnlocked || _leapCooldownRemaining > 0.01f || IsLeaping || IsRespawning)
                return false;

            EconomyManager eco = EconomyManager.Instance;
            float startY = _isPerchedOnCap ? (_perchedCapY + 0.16f) : GroundYAt(transform.position);
            _isPerchedOnCap = false;
            _isPerchedOnColossalCap = false;
            _leapLaunchedWhileBiomechCharged = false;
            float lethalRadius = _activeConfig != null ? _activeConfig.playableRadius : 39.0f;
            float dist = eco != null ? eco.LeapDistance : 8.5f;

            Vector3 dir = SampleDesiredDirection();
            if (dir.sqrMagnitude < 0.01f) dir = new Vector3(transform.forward.x, 0f, transform.forward.z);
            if (dir.sqrMagnitude < 0.01f) dir = _lastDesiredDir;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.001f) dir = Vector3.forward;
            dir.Normalize();

            Vector3 endPos = transform.position + dir * dist;
            if (_activeScale >= 3 && Scale3ChunkManager.Instance != null)
            {
                float leapLim = Scale3ChunkManager.PlayableHalfExtent - 1.5f;
                endPos.x = Mathf.Clamp(endPos.x, -leapLim, leapLim);
                endPos.z = Mathf.Clamp(endPos.z, -leapLim, leapLim);
            }
            else
            {
                float hardHorizon = lethalRadius + 16.0f;
                Vector2 xz = new Vector2(endPos.x, endPos.z);
                if (xz.magnitude > hardHorizon)
                {
                    xz = xz.normalized * hardHorizon;
                    endPos.x = xz.x;
                    endPos.z = xz.y;
                }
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
                if (_activeScale >= 3 && _biomechEnergyActiveTimer > 0f && ResolveEra3Pathway(eco) == EvolutionBranch.TechRadioactive)
                {
                    peakH *= BiomechEnergyLeapHeightMult;
                    leapDur *= 1.12f;
                    _leapLaunchedWhileBiomechCharged = true;
                }
                if (_activeScale >= 3 && ResolveEra3Pathway(eco) == EvolutionBranch.Symbiotic
                    && PredatorManager.Instance != null
                    && PredatorManager.Instance.IsPlayerOnOrAboveColossusBack(transform.position, out _))
                {
                    peakH *= 1.45f;
                    leapDur *= 1.15f;
                    _goldenLeapSporeTrailTimer = leapDur;
                    LastColossusReboundPeakHeightDebug = peakH;
                }
            }
            _activeLeapPeakHeight = peakH;
            LastLeapPeakHeightDebug = peakH;
            _activeLeapDuration = leapDur;
            _activeLeapAirControl = airCtrl;
            _leapStartXZ = new Vector3(transform.position.x, startY, transform.position.z);
            _leapEndXZ = endPos;
            _leapActiveTimer = _activeLeapDuration;
            _leapTakeoffSquashTimer = 0.08f;
            _leapCooldownRemaining = LeapCooldownDuration;
            _dashActiveTimer = 0f;
            _dashChargeTimer = 0f;

            BiologicalCodex.Discover("g_amphibious_leap");
            PrimordiaAudio.Instance?.PlaySeismicLeapLaunch();
            GetActiveEra3PbrLocomotion()?.TriggerLeapLaunch();
            EmitTerrestrialDustPuff(_leapStartXZ, -dir, 10, 0.26f);
            return true;
        }

        public void TriggerAerialBounceAway(Vector3 awayDir, bool isSymbioticColossusRebound = false)
        {
            _invulnTimer = Mathf.Max(_invulnTimer, 0.85f);
            awayDir.y = 0f;
            if (awayDir.sqrMagnitude < 0.01f) awayDir = -transform.forward;
            awayDir.Normalize();
            float lethalRadius = _activeConfig != null ? _activeConfig.playableRadius : 39.0f;
            float dist = isSymbioticColossusRebound ? 9.5f : 6.5f;
            Vector3 target = transform.position + awayDir * dist;
            if (_activeScale >= 3 && Scale3ChunkManager.Instance != null)
            {
                float leapLim = Scale3ChunkManager.PlayableHalfExtent - 1.5f;
                target.x = Mathf.Clamp(target.x, -leapLim, leapLim);
                target.z = Mathf.Clamp(target.z, -leapLim, leapLim);
            }
            else
            {
                Vector2 xz = new Vector2(target.x, target.z);
                if (xz.magnitude > lethalRadius + 10f)
                {
                    xz = xz.normalized * (lethalRadius + 10f);
                    target.x = xz.x;
                    target.z = xz.y;
                }
            }
            target.y = GroundYAt(target);
            _isPerchedOnCap = false;
            _isPerchedOnColossalCap = false;
            _activeLeapPeakHeight = isSymbioticColossusRebound ? (3.0f * 1.45f) : 3.0f;
            _activeLeapDuration = isSymbioticColossusRebound ? 0.58f : 0.42f;
            _activeLeapAirControl = 2.0f;
            if (isSymbioticColossusRebound)
            {
                _goldenLeapSporeTrailTimer = _activeLeapDuration;
                LastColossusReboundPeakHeightDebug = _activeLeapPeakHeight;
                ShockwavePulseEffect.Instance?.EmitOrganicAreaSpores(
                    transform.position + Vector3.up * 0.4f, 1.2f,
                    PrimordiaPalette.Hex("#FDE047"), PrimordiaPalette.Hex("#1FE0D4"), 14, 1.8f, 4.5f);
            }
            _leapStartXZ = transform.position;
            _leapEndXZ = target;
            _leapActiveTimer = _activeLeapDuration;
        }

        public void TriggerTrampolineBounce(Vector3 capTopPos, int poolItemIndex)
        {
            Scale3ChunkManager.Instance?.TriggerTrampolineBounceAnim(poolItemIndex);
            Vector3 dir = SampleDesiredDirection();
            if (dir.sqrMagnitude < 0.01f) dir = new Vector3(transform.forward.x, 0f, transform.forward.z);
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.001f) dir = Vector3.forward;
            dir.Normalize();

            Vector3 target = capTopPos + dir * 14.5f;
            if (_activeScale >= 3 && Scale3ChunkManager.Instance != null)
            {
                float leapLim = Scale3ChunkManager.PlayableHalfExtent - 1.5f;
                target.x = Mathf.Clamp(target.x, -leapLim, leapLim);
                target.z = Mathf.Clamp(target.z, -leapLim, leapLim);
            }
            target.y = GroundYAt(target);

            float peakH = CurrentLeapPeakHeightForLevel * 2.05f;
            _isPerchedOnCap = false;
            _isPerchedOnColossalCap = false;
            _activeLeapPeakHeight = peakH;
            _activeLeapDuration = 0.95f;
            _activeLeapAirControl = GetLeapAirControlForLevel(LeapLevel) * 1.25f;
            _leapStartXZ = new Vector3(capTopPos.x, capTopPos.y + 0.16f, capTopPos.z);
            _leapEndXZ = target;
            _leapActiveTimer = _activeLeapDuration;
            _leapTakeoffSquashTimer = 0.10f;
            TotalTrampolineBouncesDebug++;
            LastTrampolineBouncePeakHeightDebug = peakH;
            PrimordiaAudio.Instance?.PlaySeismicLeapLaunch();
            ShockwavePulseEffect.Instance?.EmitOrganicAreaSpores(
                capTopPos + Vector3.up * 0.25f, 1.4f,
                PrimordiaPalette.Hex("#D9B84A"), PrimordiaPalette.Hex("#38D98A"), 16, 2.0f, 5.2f);
        }

        private void TriggerSeismicLanding(Vector3 rawLandPos)
        {
            float playerRadius = _activeScale == 1 ? 0.55f : (_activeScale == 2 ? 0.48f : (0.72f * Mathf.Lerp(1.0f, 1.18f, Mathf.Clamp01((_smoothedEra3FormGrowth - 1.0f) / 0.38f))));
            Scale3MycorrhizalRig.GiantMushroomCapData landCap = null;
            bool landedOnCap = _activeScale >= 3 && Scale3MycorrhizalRig.Instance != null
                && Scale3MycorrhizalRig.Instance.TryGetWalkableCapSurfaceAt(
                    new Vector2(rawLandPos.x, rawLandPos.z),
                    Mathf.Max(rawLandPos.y, _leapStartXZ.y + _activeLeapPeakHeight * 0.65f),
                    0.90f, out landCap, out _);

            if (landedOnCap && landCap != null && landCap.isTrampoline)
            {
                TriggerTrampolineBounce(new Vector3(landCap.centerXZ.x, landCap.capTopY, landCap.centerXZ.y), landCap.poolItemIndex);
                return;
            }
            if (landedOnCap && landCap != null)
            {
                _isPerchedOnCap = true;
                _isPerchedOnColossalCap = landCap.isColossalCanopy;
                _perchedCapY = landCap.capTopY;
                rawLandPos.y = landCap.capTopY + 0.18f;
            }
            else
            {
                _isPerchedOnCap = false;
                _isPerchedOnColossalCap = false;
                ResolveSolidObstacles(ref rawLandPos, playerRadius);
                ResolveSolidObstacles(ref rawLandPos, playerRadius);
                rawLandPos.y = GroundYAt(rawLandPos);
            }
            transform.position = rawLandPos;

            Vector3 impactGround = new Vector3(rawLandPos.x, GroundYAt(rawLandPos), rawLandPos.z);
            EconomyManager eco = EconomyManager.Instance;
            EvolutionBranch pathNow = ResolveEra3Pathway(eco);
            float impactRadius = eco != null ? eco.LeapImpactRadius : 6.2f;
            float leapDmg = eco != null ? eco.LeapDamage : 220f;

            PrimordiaAudio.Instance?.PlaySeismicLeapLanding();
            OrbitalCameraRig.Instance?.AddCameraShake(0.32f, 0.24f);
            ShockwavePulseEffect.Instance?.SpawnPathwayLandingWave(impactGround, impactRadius, pathNow);
            EmitTerrestrialDustPuff(rawLandPos, Vector3.up, 18, 0.34f);

            bool doEmLanding = _activeScale >= 3 && pathNow == EvolutionBranch.TechRadioactive
                && (_leapLaunchedWhileBiomechCharged || _biomechEnergyActiveTimer > 0f);
            _leapLaunchedWhileBiomechCharged = false;
            if (doEmLanding)
            {
                const float emRadius = 9.0f;
                ShockwavePulseEffect.Instance?.SpawnElectromagneticLandingWave(impactGround, emRadius);
                SpawnElectrolyticPulseVfx(impactGround, 6.5f, 0.85f);
                ResourceNodeManager.Instance?.TriggerVortexPulse(rawLandPos, emRadius, 1.55f, includeMicroplastics: false);
                ResourceNodeManager.Instance?.TriggerRadioactiveShardMagnetPulse(rawLandPos, emRadius);
                PredatorManager.Instance?.ApplyElectromagneticStunInRadius(impactGround, emRadius, 1.0f);
                TotalBiomechEmLandingsDebug++;
            }
            else
            {
                ResourceNodeManager.Instance?.TriggerVortexPulse(rawLandPos, impactRadius * 0.85f, 1.35f);
            }

            PredatorManager.Instance?.TriggerSeismicLeapImpact(impactGround, impactRadius, leapDmg);
            Scale3MycorrhizalRig.Instance?.AwakenNodesInRadius(impactGround, impactRadius);
            Scale3MycorrhizalRig.Instance?.CrushFlexiblePropsAt(impactGround, impactRadius);
            GetActiveEra3PbrLocomotion()?.TriggerLeapLand();
            _leapLandSquashTimer = 0.24f;
            _squashTimer = 0.24f;
        }

        private void EnsureSymNodeAbsorptionVfx()
        {
            if (_symNodeAbsorbPs != null) return;
            var go = new GameObject("__SymNodeAbsorptionPs");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 0.45f, 0f);

            _symNodeAbsorbTex = CreateSoftContactShadowTexture(32);
            Shader psSh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Universal Render Pipeline/Unlit");
            _symNodeAbsorbMat = new Material(psSh);
            _symNodeAbsorbMat.SetTexture("_BaseMap", _symNodeAbsorbTex);
            _symNodeAbsorbMat.SetColor("_BaseColor", Color.white);
            _symNodeAbsorbMat.SetFloat("_Surface", 1f);
            _symNodeAbsorbMat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            _symNodeAbsorbMat.SetInt("_DstBlend", (int)BlendMode.One);
            _symNodeAbsorbMat.SetInt("_ZWrite", 0);
            _symNodeAbsorbMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            _symNodeAbsorbMat.renderQueue = 3025;

            _symNodeAbsorbPs = go.AddComponent<ParticleSystem>();
            var main = _symNodeAbsorbPs.main;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 48;
            main.startLifetime = 0.85f;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.24f);
            var em = _symNodeAbsorbPs.emission;
            em.enabled = false;
            var psr = go.GetComponent<ParticleSystemRenderer>();
            if (psr != null)
            {
                psr.shadowCastingMode = ShadowCastingMode.Off;
                psr.receiveShadows = false;
                psr.sharedMaterial = _symNodeAbsorbMat;
            }
        }

        private void UpdateSymbioticNodeAbsorptionVfx(float dt, EvolutionBranch e3Path)
        {
            if (_activeScale >= 3 && e3Path == EvolutionBranch.Symbiotic)
            {
                if (_symBloomActiveTimer > 0f)
                {
                    _symBloomActiveTimer = Mathf.Max(0f, _symBloomActiveTimer - dt);
                    if (CurrentSpeed > 1.2f && !IsLeaping)
                    {
                        _symBloomSporeTimer += dt;
                        if (_symBloomSporeTimer >= 1.3f)
                        {
                            _symBloomSporeTimer = 0f;
                            Vector3 back = transform.position - transform.forward * 1.4f;
                            ResourceNodeManager.Instance?.TrySpawnSymbioticBloomNutrient(back);
                        }
                    }
                }
            }
            else
            {
                _symBloomChargeTimer = 0f;
                _symBloomActiveTimer = 0f;
                _symBloomSporeTimer = 0f;
            }

            float target = 0f;
            int hitNodeIdx = -1;
            if (_activeScale >= 3 && e3Path == EvolutionBranch.Symbiotic && Scale3MycorrhizalRig.Instance != null)
            {
                if (Scale3MycorrhizalRig.Instance.TryGetNearestMotherNodeProximityForSymbiotic(
                    transform.position, Scale3MycorrhizalRig.MotherNodeRainRadius, out _, out float p01, out hitNodeIdx))
                {
                    target = p01;
                }
            }

            if (_symBloomActiveTimer <= 0f && target > 0.05f && hitNodeIdx >= 0)
            {
                _symBloomChargeTimer += dt;
                if (_symBloomChargeTimer >= SymbioticBloomChargeDuration)
                {
                    _symBloomChargeTimer = 0f;
                    _symBloomActiveTimer = SymbioticBloomActiveDuration;
                    _symBloomSporeTimer = 1.0f;
                    Scale3MycorrhizalRig.Instance?.StartMotherNodeRainCooldown(hitNodeIdx);
                    ShockwavePulseEffect.Instance?.EmitOrganicAreaSpores(
                        transform.position + Vector3.up * 0.45f, 1.8f,
                        PrimordiaPalette.Hex("#1FE0D4"), PrimordiaPalette.Hex("#E8FBFF"), 18, 1.6f, 4.5f);
                }
            }
            else if (target <= 0.05f)
            {
                _symBloomChargeTimer = Mathf.Max(0f, _symBloomChargeTimer - dt * 1.5f);
            }

            _symNodeAbsorb01 = Mathf.Lerp(_symNodeAbsorb01, target, 1f - Mathf.Exp(-4.5f * dt));
            if (_symNodeAbsorb01 > 0.02f)
            {
                EnsureSymNodeAbsorptionVfx();
                _symAbsorbEmitAccum += dt * Mathf.Lerp(8f, 34f, _symNodeAbsorb01);
                while (_symAbsorbEmitAccum >= 1f)
                {
                    _symAbsorbEmitAccum -= 1f;
                    float ang = Random.Range(0f, Mathf.PI * 2f);
                    float rad = Random.Range(1.4f, 3.6f);
                    float yOff = Random.Range(0.8f, 2.8f);
                    bool blue = Random.value < 0.55f;
                    Color col = blue ? new Color(0.302f, 0.788f, 1.0f, 0.90f) : new Color(0.894f, 0.941f, 1.0f, 0.92f);
                    var ep = new ParticleSystem.EmitParams
                    {
                        position = transform.position + new Vector3(Mathf.Cos(ang) * rad, yOff, Mathf.Sin(ang) * rad),
                        velocity = Vector3.zero,
                        startSize = Random.Range(0.14f, 0.28f),
                        startLifetime = Random.Range(0.65f, 0.95f),
                        startColor = col
                    };
                    _symNodeAbsorbPs.Emit(ep, 1);
                }
            }

            if (_symNodeAbsorbPs != null && _symNodeAbsorbPs.particleCount > 0)
            {
                int alive = _symNodeAbsorbPs.GetParticles(_symAbsorbBuf);
                Vector3 bodyCenter = transform.position + Vector3.up * 0.45f;
                for (int i = 0; i < alive; i++)
                {
                    Vector3 toBody = bodyCenter - _symAbsorbBuf[i].position;
                    float dist = toBody.magnitude;
                    if (dist <= 0.28f)
                    {
                        _symAbsorbBuf[i].remainingLifetime = 0f;
                        continue;
                    }
                    Vector3 dir = toBody / dist;
                    Vector3 swirl = Vector3.Cross(Vector3.up, dir);
                    if (swirl.sqrMagnitude > 0.001f) swirl.Normalize();
                    _symAbsorbBuf[i].position += (dir * 5.6f + swirl * 1.65f) * dt;
                    if (dist < 0.85f)
                        _symAbsorbBuf[i].startSize = Mathf.Max(0.04f, _symAbsorbBuf[i].startSize * Mathf.Lerp(1f, 0.85f, dt * 8f));
                }
                _symNodeAbsorbPs.SetParticles(_symAbsorbBuf, alive);
            }
        }

        private void EnsureBiomechEnergyTrails()
        {
            if (_biomechEnergyTrailRoot != null) return;
            var rootGo = new GameObject("__BiomechEnergyTrails");
            rootGo.transform.SetParent(transform, false);
            _biomechEnergyTrailRoot = rootGo.transform;

            const int w = 64;
            const int h = 16;
            _biomechEnergyTrailTex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear
            };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                float ny = (y / (float)(h - 1)) * 2f - 1f;
                float edgeFade = Mathf.Clamp01(1f - ny * ny);
                edgeFade *= edgeFade;
                for (int x = 0; x < w; x++)
                {
                    float u = x / (float)w;
                    float streak = 0.42f + 0.58f * Mathf.Pow(0.5f + 0.5f * Mathf.Sin(u * Mathf.PI * 4f), 2.2f);
                    byte a = (byte)Mathf.Clamp(Mathf.RoundToInt(edgeFade * streak * 255f), 0, 255);
                    px[y * w + x] = new Color32(255, 255, 255, a);
                }
            }
            _biomechEnergyTrailTex.SetPixels32(px);
            _biomechEnergyTrailTex.Apply(false, true);

            Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Universal Render Pipeline/Unlit");
            _biomechEnergyTrailMat = new Material(sh);
            _biomechEnergyTrailMat.SetTexture("_BaseMap", _biomechEnergyTrailTex);
            _biomechEnergyTrailMat.SetColor("_BaseColor", Color.white);
            _biomechEnergyTrailMat.SetFloat("_Surface", 1f);
            _biomechEnergyTrailMat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            _biomechEnergyTrailMat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            _biomechEnergyTrailMat.SetInt("_ZWrite", 0);
            _biomechEnergyTrailMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            _biomechEnergyTrailMat.renderQueue = 3022;

            AnimationCurve widthCurve = new AnimationCurve(
                new Keyframe(0f, 0.08f),
                new Keyframe(0.5f, 0.25f),
                new Keyframe(1f, 0.09f));

            for (int i = 0; i < BiomechTrailCount; i++)
            {
                var tGo = new GameObject($"BiomechChargeTrail_{i}");
                tGo.transform.SetParent(_biomechEnergyTrailRoot, false);
                var lr = tGo.AddComponent<LineRenderer>();
                lr.positionCount = BiomechTrailSegments;
                lr.useWorldSpace = true;
                lr.textureMode = LineTextureMode.Tile;
                lr.numCapVertices = 2;
                lr.widthCurve = widthCurve;
                lr.sharedMaterial = _biomechEnergyTrailMat;
                lr.shadowCastingMode = ShadowCastingMode.Off;
                lr.receiveShadows = false;
                tGo.SetActive(false);
                _biomechEnergyTrails[i] = lr;
            }
        }

        private void DeactivateBiomechEnergyTrails()
        {
            for (int i = 0; i < _biomechEnergyTrails.Length; i++)
                if (_biomechEnergyTrails[i] != null && _biomechEnergyTrails[i].gameObject.activeSelf)
                    _biomechEnergyTrails[i].gameObject.SetActive(false);
        }

        private void UpdateBiomechEnergyTrails(float dt, EvolutionBranch e3Path)
        {
            bool shouldShow = _activeScale >= 3
                && e3Path == EvolutionBranch.TechRadioactive
                && _biomechEnergyCooldownTimer <= 0f
                && IsInRadioactiveZone
                && (_biomechCharging || _biomechEnergyActiveTimer > BiomechEnergyActiveDuration - 1.6f);

            _biomechTrailFlowFade = Mathf.MoveTowards(_biomechTrailFlowFade, shouldShow ? 1f : 0f, dt * (shouldShow ? 3.8f : 2.8f));
            if (_biomechTrailFlowFade <= 0.01f)
            {
                if (_biomechEnergyTrailRoot != null)
                    DeactivateBiomechEnergyTrails();
                return;
            }

            EnsureBiomechEnergyTrails();
            float t = Time.time;
            _biomechEnergyTrailMat.SetTextureOffset("_BaseMap", new Vector2(-t * 2.2f, 0f));

            Vector3 endPos = transform.position + Vector3.up * 0.52f;
            Color greenCol = PrimordiaPalette.Hex("#6BFF38");
            Color cyanCol = PrimordiaPalette.Hex("#38E8FF");

            for (int i = 0; i < BiomechTrailCount; i++)
            {
                LineRenderer lr = _biomechEnergyTrails[i];
                if (lr == null) continue;
                if (!lr.gameObject.activeSelf)
                    lr.gameObject.SetActive(true);

                float ang = i * (Mathf.PI * 2f / BiomechTrailCount) + t * 0.35f;
                float r = 5.0f + (i % 3) * 2.6f;
                Vector3 startPos = _biomechChargeSourceCenter + new Vector3(Mathf.Cos(ang) * r, 0f, Mathf.Sin(ang) * r);
                startPos.y = GroundYAt(startPos) + 0.65f + (i % 2) * 1.15f;

                Vector3 chord = endPos - startPos;
                Vector3 side = Vector3.Cross(Vector3.up, chord);
                if (side.sqrMagnitude > 0.001f) side.Normalize();
                else side = Vector3.right;
                float sign = (i % 2 == 0) ? 1f : -1f;
                Vector3 ctrl = Vector3.Lerp(startPos, endPos, 0.48f)
                    + Vector3.up * (1.8f + (i % 3) * 0.45f)
                    + side * (sign * 1.85f * Mathf.Sin(t * 2.2f + i * 1.3f));

                for (int s = 0; s < BiomechTrailSegments; s++)
                {
                    float u = s / (float)(BiomechTrailSegments - 1);
                    float inv = 1f - u;
                    Vector3 pt = inv * inv * startPos + 2f * inv * u * ctrl + u * u * endPos;
                    pt.y += Mathf.Sin(u * Mathf.PI * 3f - t * 5.2f + i) * 0.14f * Mathf.Sin(u * Mathf.PI);
                    _biomechTrailPtsBuf[s] = pt;
                }
                lr.SetPositions(_biomechTrailPtsBuf);

                float alphaStart = 0.22f * _biomechTrailFlowFade;
                float alphaEnd = 0.34f * _biomechTrailFlowFade;
                lr.startColor = new Color(greenCol.r, greenCol.g, greenCol.b, alphaStart);
                lr.endColor = new Color(cyanCol.r, cyanCol.g, cyanCol.b, alphaEnd);
            }
        }

        private void UpdateBiomechIonizedBrushTrail(float dt, EvolutionBranch e3Path)
        {
            if (_activeScale < 3 || e3Path != EvolutionBranch.TechRadioactive || _biomechEnergyActiveTimer <= 0f || CurrentSpeed <= 1.0f)
            {
                _ionizedBrushTimer = 0f;
                return;
            }
            _ionizedBrushTimer -= dt;
            if (_ionizedBrushTimer > 0f) return;
            if (Scale3ChunkManager.Instance != null && Scale3ChunkManager.Instance.IsBrushingEra3VegetationOrMushroom(transform.position, 1.85f))
            {
                _ionizedBrushTimer = 0.18f;
                ShockwavePulseEffect.Instance?.SpawnIonizedBrushSparks(transform.position, 5);
                TotalIonizedBrushSparksDebug++;
            }
        }

        private void UpdatePredatoryOverheatAndEmbers(float dt, EvolutionBranch e3Path)
        {
            if (_activeScale < 3 || e3Path != EvolutionBranch.Seismic)
            {
                _predatoryKillStreak = 0;
                _predatoryStreakTimer = 0f;
                _predatoryHeat01 = Mathf.Lerp(_predatoryHeat01, 0f, 1f - Mathf.Exp(-5.0f * dt));
                return;
            }
            if (_predatoryStreakTimer > 0f)
            {
                _predatoryStreakTimer -= dt;
                if (_predatoryStreakTimer <= 0f)
                {
                    _predatoryStreakTimer = 0f;
                    _predatoryKillStreak = Mathf.Max(0, _predatoryKillStreak - 1);
                    if (_predatoryKillStreak > 0)
                        _predatoryStreakTimer = PredatoryStreakWindowSeconds * 0.55f;
                }
            }
            float targetHeat = _predatoryKillStreak / 3.0f;
            _predatoryHeat01 = Mathf.Lerp(_predatoryHeat01, targetHeat, 1f - Mathf.Exp(-5.5f * dt));

            if (_predatoryHeat01 > 0.25f && dashBurstParticles != null)
            {
                _predatoryEmberTimer -= dt;
                if (_predatoryEmberTimer <= 0f)
                {
                    _predatoryEmberTimer = Mathf.Lerp(0.22f, 0.08f, _predatoryHeat01);
                    Color ember = Color.Lerp(PrimordiaPalette.Hex("#FF5A1F"), PrimordiaPalette.Hex("#FF9E3D"), Random.value);
                    dashBurstParticles.Emit(new ParticleSystem.EmitParams
                    {
                        position = transform.position + Random.insideUnitSphere * 0.48f + Vector3.up * 0.35f,
                        velocity = Vector3.up * Random.Range(1.2f, 2.6f) + Random.insideUnitSphere * 0.4f,
                        startSize = Random.Range(0.10f, 0.18f),
                        startLifetime = 0.40f,
                        startColor = ember
                    }, 1);
                }
            }
        }

        private void EnsurePredatoryBloodTrails()
        {
            if (_bloodTrailRoot != null) return;
            var rootGo = new GameObject("__PredatoryBloodTrails");
            rootGo.transform.SetParent(transform, false);
            _bloodTrailRoot = rootGo.transform;

            Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Universal Render Pipeline/Unlit");
            _bloodTrailMat = new Material(sh);
            if (_biomechEnergyTrailTex != null) _bloodTrailMat.SetTexture("_BaseMap", _biomechEnergyTrailTex);
            _bloodTrailMat.SetColor("_BaseColor", Color.white);
            _bloodTrailMat.SetFloat("_Surface", 1f);
            _bloodTrailMat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            _bloodTrailMat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            _bloodTrailMat.SetInt("_ZWrite", 0);
            _bloodTrailMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            _bloodTrailMat.renderQueue = 3021;

            AnimationCurve wCurve = new AnimationCurve(
                new Keyframe(0f, 0.05f),
                new Keyframe(0.5f, 0.14f),
                new Keyframe(1f, 0.06f));

            for (int i = 0; i < BloodTrailCount; i++)
            {
                var go = new GameObject($"BloodTrail_{i}");
                go.transform.SetParent(_bloodTrailRoot, false);
                var lr = go.AddComponent<LineRenderer>();
                lr.positionCount = BloodTrailSegments;
                lr.useWorldSpace = true;
                lr.numCapVertices = 2;
                lr.widthCurve = wCurve;
                lr.sharedMaterial = _bloodTrailMat;
                lr.shadowCastingMode = ShadowCastingMode.Off;
                lr.receiveShadows = false;
                go.SetActive(false);
                _bloodTrails[i] = lr;
            }
        }

        private void DeactivatePredatoryBloodTrails()
        {
            for (int i = 0; i < _bloodTrails.Length; i++)
                if (_bloodTrails[i] != null && _bloodTrails[i].gameObject.activeSelf)
                    _bloodTrails[i].gameObject.SetActive(false);
        }

        private void UpdatePredatoryBloodTrails(float dt, EvolutionBranch e3Path)
        {
            if (_activeScale < 3 || e3Path != EvolutionBranch.Seismic || PredatorManager.Instance == null)
            {
                if (_bloodTrailRoot != null) DeactivatePredatoryBloodTrails();
                return;
            }
            int found = PredatorManager.Instance.GetBleedingTargetsNear(transform.position, 28f, _bloodTargetBuf, BloodTrailCount);
            if (found <= 0)
            {
                if (_bloodTrailRoot != null) DeactivatePredatoryBloodTrails();
                return;
            }
            EnsurePredatoryBloodTrails();
            float t = Time.time;
            Vector3 endPos = transform.position + Vector3.up * 0.45f;
            Color cStart = PrimordiaPalette.Hex("#C94A48");
            Color cEnd = PrimordiaPalette.Hex("#FF6B5A");

            for (int i = 0; i < BloodTrailCount; i++)
            {
                LineRenderer lr = _bloodTrails[i];
                if (lr == null) continue;
                if (i >= found)
                {
                    if (lr.gameObject.activeSelf) lr.gameObject.SetActive(false);
                    continue;
                }
                if (!lr.gameObject.activeSelf) lr.gameObject.SetActive(true);
                Vector3 startPos = _bloodTargetBuf[i];
                Vector3 chord = endPos - startPos;
                Vector3 side = Vector3.Cross(Vector3.up, chord);
                if (side.sqrMagnitude > 0.001f) side.Normalize();
                else side = Vector3.right;
                float sign = (i % 2 == 0) ? 1f : -1f;
                Vector3 ctrl = Vector3.Lerp(startPos, endPos, 0.5f)
                    + Vector3.up * (1.25f + (i % 2) * 0.45f)
                    + side * (sign * 1.45f * Mathf.Sin(t * 2.4f + i * 1.4f));

                for (int s = 0; s < BloodTrailSegments; s++)
                {
                    float u = s / (float)(BloodTrailSegments - 1);
                    float inv = 1f - u;
                    Vector3 pt = inv * inv * startPos + 2f * inv * u * ctrl + u * u * endPos;
                    pt.y += Mathf.Sin(u * Mathf.PI * 2.5f - t * 4.5f + i) * 0.12f * Mathf.Sin(u * Mathf.PI);
                    _bloodTrailPtsBuf[s] = pt;
                }
                lr.SetPositions(_bloodTrailPtsBuf);
                lr.startColor = new Color(cStart.r, cStart.g, cStart.b, 0.20f);
                lr.endColor = new Color(cEnd.r, cEnd.g, cEnd.b, 0.34f);
            }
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
                bool apexNow = IsApexVisualActive;
                float bioGlowNow = GetBiomechEnergyGlow01();
                float symBloomNow = Mathf.Clamp01(_symBloomActiveTimer / SymbioticBloomActiveDuration);
                bool diegeticDirty = Mathf.Abs(bioGlowNow - _lastAppliedBiomechGlow01) > 0.008f
                    || bioGlowNow > 0.01f
                    || Mathf.Abs(_symNodeAbsorb01 - _lastAppliedSymAbsorb01) > 0.008f
                    || _symNodeAbsorb01 > 0.01f
                    || Mathf.Abs(symBloomNow - _lastAppliedSymBloom01) > 0.008f
                    || symBloomNow > 0.01f
                    || Mathf.Abs(_predatoryHeat01 - _lastAppliedPredHeat01) > 0.008f
                    || _predatoryHeat01 > 0.01f;
                if (curBr != _lastAppliedBranch || hasSeal != _lastAppliedHasSeal || apexNow != _lastAppliedApexVisual || curBr == EvolutionBranch.ApexAerial || diegeticDirty)
                    ApplyActiveFormRuntimeTints(stage);
            }

            // Escala global con Metabolismo + crecimiento progresivo entre Formas 1-4 en Era III (1.00 -> 1.10 -> 1.22 -> 1.35; Apice 1.38)
            float targetFormGrowth = GetEra3FormGrowthMultiplier(stage, IsApexVisualActive);
            if (_activeScale >= 3)
            {
                float growthLerpK = 1f - Mathf.Exp(-6.5f * Mathf.Max(0.001f, dt));
                _smoothedEra3FormGrowth = Mathf.Lerp(_smoothedEra3FormGrowth, targetFormGrowth, growthLerpK);
            }
            else
            {
                _smoothedEra3FormGrowth = 1.0f;
            }
            float eraScale = _activeScale >= 3 ? (1.14f * _smoothedEra3FormGrowth) : (_activeScale == 2 ? 1.18f : 1.0f);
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
            float squashYExtra = 1f;
            float forwardSurgeZ = 0f;
            float dashLvlT = (Mathf.Clamp(DashLevel, 1, EconomyManager.MaxAbilityLevel) - 1) / (float)(EconomyManager.MaxAbilityLevel - 1);
            if (_dashChargeTimer > 0f)
            {
                squashZ = 0.88f;
                squashXY = 1.08f;
                forwardSurgeZ = -0.10f;
            }
            else if (_dashActiveTimer > 0f)
            {
                squashZ = Mathf.Lerp(1.22f, 1.32f, dashLvlT);
                squashXY = Mathf.Lerp(0.88f, 0.82f, dashLvlT);
                float activeFrac = Mathf.Clamp01(_dashActiveTimer / Mathf.Max(0.05f, EffectiveDashDuration));
                forwardSurgeZ = Mathf.Lerp(0.16f, 0.32f, dashLvlT) * Mathf.Sin(activeFrac * Mathf.PI);
            }
            else if (_dashReboundTimer > 0f)
            {
                float t = 1f - Mathf.Clamp01(_dashReboundTimer / 0.22f);
                float spring = Mathf.Exp(-7.5f * t) * Mathf.Sin(t * Mathf.PI * 3.0f);
                squashZ = 1f - spring * 0.14f;
                squashXY = 1f + spring * 0.10f;
            }
            else if (_squashTimer > 0f)
            {
                float u = _squashTimer / 0.24f;
                float wave = Mathf.Sin(u * Mathf.PI);
                squashZ = 1f + wave * 0.16f;
                squashXY = 1f - wave * 0.08f;
            }
            if (_spineWindupPending)
            {
                float wu = 1f - Mathf.Clamp01(_spineWindupTimer / 0.07f);
                squashZ *= Mathf.Lerp(1f, 0.90f, wu);
                squashXY *= Mathf.Lerp(1f, 1.10f, wu);
            }
            if (_abilityRecoilTimer > 0f)
            {
                float ru = _abilityRecoilTimer / 0.20f;
                float rw = Mathf.Sin(ru * Mathf.PI);
                forwardSurgeZ -= 0.26f * rw;
                squashZ *= 1f - rw * 0.14f;
                squashXY *= 1f + rw * 0.10f;
            }
            if (_suctionPulseTimer > 0f)
            {
                float su = _suctionPulseTimer / 1.10f;
                float beat = Mathf.Sin((1f - su) * Mathf.PI * 6f) * su * 0.065f;
                squashXY *= 1f + beat;
                squashZ *= 1f + beat * 0.8f;
            }
            if (_broodDilateTimer > 0f)
            {
                float bu = Mathf.Sin((_broodDilateTimer / 0.24f) * Mathf.PI);
                squashXY *= 1f + bu * 0.12f;
                squashZ *= 1f + bu * 0.10f;
            }
            if (_electroContractTimer > 0f)
            {
                float eu = 1f - Mathf.Clamp01(_electroContractTimer / 0.16f);
                float ew = eu < 0.45f ? Mathf.Lerp(0f, -0.14f, eu / 0.45f) : Mathf.Lerp(-0.14f, 0f, (eu - 0.45f) / 0.55f);
                squashXY *= 1f + ew;
                squashZ *= 1f + ew;
            }
            if (_leapTakeoffSquashTimer > 0f)
            {
                float tu = Mathf.Sin((_leapTakeoffSquashTimer / 0.08f) * Mathf.PI);
                squashYExtra *= 1f - tu * 0.22f;
                squashXY *= 1f + tu * 0.14f;
            }
            else if (IsLeaping)
            {
                squashZ *= 1.10f;
                squashXY *= 0.94f;
            }
            if (_leapLandSquashTimer > 0f)
            {
                float lu = 1f - Mathf.Clamp01(_leapLandSquashTimer / 0.24f);
                float spring = Mathf.Exp(-6.5f * lu) * Mathf.Sin(lu * Mathf.PI * 2.5f);
                squashYExtra *= 1f - spring * 0.24f;
                squashXY *= 1f + spring * 0.16f;
            }
            if (_activeScale >= 3)
            {
                // Deformacion corporal natural y solida en Era III (±6-8%)
                squashZ = Mathf.Clamp(squashZ, 0.92f, 1.08f);
                squashXY = Mathf.Clamp(squashXY, 0.93f, 1.07f);
                squashYExtra = Mathf.Clamp(squashYExtra, 0.92f, 1.08f);
                forwardSurgeZ = Mathf.Clamp(forwardSurgeZ, -0.10f, 0.14f);
            }
            bool isPlayingNow = PrimordiaGameController.Instance == null || PrimordiaGameController.Instance.Mode == PrimordiaMode.Playing;
            if (isPlayingNow && _invulnTimer > 0f)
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
                float sy = _smoothedBodyScale * _smoothedSquashXY * squashYExtra;
                float vibeX = 0f;
                if (_voltaicVibeTimer > 0f)
                {
                    float vu = _voltaicVibeTimer / 0.22f;
                    vibeX = Mathf.Sin(Time.unscaledTime * 88f) * 0.085f * vu;
                }
                visualRoot.localScale = new Vector3(_smoothedBodyScale * _smoothedSquashXY, sy, _smoothedBodyScale * _smoothedSquashZ);
                visualRoot.localPosition = new Vector3(vibeX, 0f, _smoothedForwardSurge);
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
                                EvolutionBranch dashPath = ResolveEra3Pathway(eco);
                                float alpha = IsDashing ? 0.72f : (IsLeaping ? 0.56f : 0.42f);
                                Color lineCol;
                                if (IsDashing && dashPath == EvolutionBranch.Seismic)
                                    lineCol = new Color(0.85f, 0.32f, 0.31f, alpha);
                                else if (IsDashing && dashPath == EvolutionBranch.Symbiotic)
                                    lineCol = new Color(0.12f, 0.88f, 0.83f, alpha);
                                else if (IsDashing && dashPath == EvolutionBranch.TechRadioactive)
                                    lineCol = Random.value < 0.38f ? new Color(0.22f, 0.91f, 1.00f, alpha) : new Color(0.42f, 1.00f, 0.22f, alpha);
                                else if (IsSymbioticFoodSpeedActive && !IsLeaping)
                                    lineCol = Color.Lerp(new Color(0.58f, 0.88f, 1.00f, alpha), new Color(0.12f, 0.88f, 0.83f, 0.68f), Mathf.Clamp01((_symFoodSpeedMult - 1f) / 0.5f));
                                else
                                    lineCol = IsLeaping ? new Color(0.76f, 0.96f, 1.00f, alpha) : new Color(0.58f, 0.88f, 1.00f, alpha);
                                var ep = new ParticleSystem.EmitParams
                                {
                                    position = transform.position + side * lateral + Vector3.up * vert + fwd * 0.15f,
                                    velocity = -fwd * Mathf.Clamp(spd * 0.68f, 4.2f, 10.2f),
                                    startSize = (IsDashing || IsLeaping) ? 0.088f : 0.058f,
                                    startLifetime = (IsDashing || IsLeaping) ? 0.28f : 0.20f,
                                    startColor = lineCol
                                };
                                _e3MotionLinesPs.Emit(ep, 1);

                                if (IsDashing && dashPath == EvolutionBranch.Symbiotic && _venomSmokeParticles != null)
                                {
                                    _dashMistTrailTimer -= dt;
                                    if (_dashMistTrailTimer <= 0f)
                                    {
                                        _dashMistTrailTimer = 0.045f;
                                        _venomSmokeParticles.Emit(new ParticleSystem.EmitParams
                                        {
                                            position = transform.position - fwd * 0.45f + Vector3.up * 0.42f,
                                            velocity = -fwd * 0.8f + Vector3.up * 0.22f,
                                            startSize = Random.Range(1.1f, 1.8f),
                                            startLifetime = 0.72f,
                                            startColor = new Color(0.12f, 0.88f, 0.83f, 0.32f)
                                        }, 1);
                                    }
                                }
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
                    float foodBoost01 = Mathf.Clamp01((_symFoodSpeedMult - 1.0f) / 0.5f);
                    float dashWidthFactor = (IsDashing ? Mathf.Lerp(1.75f, 2.75f, dashLvlT) : (highFlow ? 1.55f : 1.0f)) * (1.0f + foodBoost01 * 0.15f);
                    liquidTrail.time = Mathf.Lerp(0.55f, 1.38f, mRatio) * (IsDashing ? Mathf.Lerp(1.1f, 1.5f, dashLvlT) : (highFlow ? 1.25f : 1f));
                    liquidTrail.widthMultiplier = (_activeScale >= 2 ? 0.60f : 0.44f) * dashWidthFactor;

                    Color dashPathTint = speciesPrimary;
                    if (IsDashing && _activeScale == 2)
                    {
                        EvolutionBranch e2d = ResolveEra2SpacePathway(eco);
                        if (e2d == EvolutionBranch.Seismic) dashPathTint = PrimordiaPalette.Hex("#D9534F");
                        else if (e2d == EvolutionBranch.Symbiotic) dashPathTint = PrimordiaPalette.Hex("#1FE0D4");
                        else if (e2d == EvolutionBranch.TechRadioactive) dashPathTint = PrimordiaPalette.Hex("#6BFF38");
                    }
                    else if (foodBoost01 > 0.05f)
                    {
                        dashPathTint = Color.Lerp(dashPathTint, PrimordiaPalette.Hex("#1FE0D4"), foodBoost01 * 0.55f);
                    }
                    Color trailStart = IsSlipstreaming
                        ? new Color(dashPathTint.r, dashPathTint.g, dashPathTint.b, 0.90f)
                        : (highFlow
                            ? new Color(speciesAccent.r, speciesAccent.g, speciesAccent.b, 0.64f)
                            : new Color(speciesPrimary.r, speciesPrimary.g, speciesPrimary.b, 0.48f));
                    liquidTrail.startColor = trailStart;
                    liquidTrail.endColor = new Color(dashPathTint.r, dashPathTint.g, dashPathTint.b, 0f);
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
                EvolutionBranch.Seismic => PrimordiaPalette.Hex("#C94A48"),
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
            if (_corrosivePocketTex == null) _corrosivePocketTex = CreateVenomCloudSoftTexture(128);
            Texture2D tex = _corrosivePocketTex;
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

            // Era III PBR: recolor dinamico por luminancia monocroma + Volcanico Sismico + Apice Plata/Oro
            if (_activeScale >= 3 && IsEra3FormPbr(stage))
            {
                bool apexActive = IsApexVisualActive;
                _lastAppliedApexVisual = apexActive;
                RefreshVisualAssimilationAttachments(stage);
                if (_branchEmissionMpb == null) _branchEmissionMpb = new MaterialPropertyBlock();
                EvolutionBranch eff = ResolveEffectiveVisualPathway(eco);
                bool volcanicSeismic = !apexActive && eff == EvolutionBranch.Seismic;
                Color pathCol = apexActive ? ApexGoldColor : GetUnifiedPathwayColor(eff);
                Color targetCol = echoWave > 0.001f
                    ? Color.Lerp(pathCol, _dnaEchoColor, echoWave * 0.55f)
                    : pathCol;
                float hdrGain = volcanicSeismic
                    ? (1.38f + 0.30f * echoWave)
                    : (apexActive ? (1.65f + 0.35f * echoWave) : (2.05f + 0.45f * echoWave));
                if (!apexActive && eff == EvolutionBranch.Symbiotic && _symNodeAbsorb01 > 0.01f)
                {
                    Color absorbTint = Color.Lerp(PrimordiaPalette.Hex("#4DC9FF"), PrimordiaPalette.Hex("#E4F0FF"), 0.5f + 0.5f * Mathf.Sin(Time.time * 4.4f));
                    targetCol = Color.Lerp(targetCol, absorbTint, 0.42f * _symNodeAbsorb01);
                    hdrGain += _symNodeAbsorb01 * (0.62f + 0.22f * Mathf.Sin(Time.time * 5.2f));
                }
                float symBloom01 = Mathf.Clamp01(_symBloomActiveTimer / SymbioticBloomActiveDuration);
                if (!apexActive && eff == EvolutionBranch.Symbiotic && symBloom01 > 0.005f)
                {
                    Color pearlCyan = Color.Lerp(PrimordiaPalette.Hex("#1FE0D4"), PrimordiaPalette.Hex("#E8FBFF"), 0.55f + 0.35f * Mathf.Sin(Time.time * 4.2f));
                    targetCol = Color.Lerp(targetCol, pearlCyan, 0.55f * symBloom01);
                    hdrGain += symBloom01 * 1.55f;
                }
                if (!apexActive && eff == EvolutionBranch.Seismic && _predatoryHeat01 > 0.005f)
                {
                    Color heatCol = Color.Lerp(PrimordiaPalette.Hex("#FF5A1F"), PrimordiaPalette.Hex("#FF9E3D"), 0.5f + 0.5f * Mathf.Sin(Time.time * 7.5f));
                    targetCol = Color.Lerp(targetCol, heatCol, 0.65f * _predatoryHeat01);
                    hdrGain += _predatoryHeat01 * (2.20f + 0.35f * Mathf.Sin(Time.time * 7.5f));
                }
                float bioGlow = GetBiomechEnergyGlow01();
                if (!apexActive && eff == EvolutionBranch.TechRadioactive && bioGlow > 0.005f)
                {
                    Color chargeTint = Color.Lerp(PrimordiaPalette.Hex("#6BFF38"), PrimordiaPalette.Hex("#38E8FF"), 0.5f + 0.5f * Mathf.Sin(Time.time * 6.5f));
                    targetCol = Color.Lerp(targetCol, chargeTint, 0.58f * bioGlow);
                    hdrGain += bioGlow * (2.65f + 0.45f * Mathf.Sin(Time.time * 8.2f));
                }
                _lastAppliedSymAbsorb01 = _symNodeAbsorb01;
                _lastAppliedSymBloom01 = symBloom01;
                _lastAppliedPredHeat01 = _predatoryHeat01;
                _lastAppliedBiomechGlow01 = bioGlow;
                Color hdrEmission = new Color(targetCol.r * hdrGain, targetCol.g * hdrGain, targetCol.b * hdrGain, 1f);
                LastAppliedEra3BranchEmissionDebug = hdrEmission;

                Renderer[] pbrRends = activeForm.GetComponentsInChildren<Renderer>(true);
                for (int i = 0; i < pbrRends.Length; i++)
                {
                    Renderer r = pbrRends[i];
                    if (r == null || r.sharedMaterial == null) continue;
                    _branchEmissionMpb.Clear();
                    if (r.sharedMaterial.HasProperty("_PathwayGlowColor"))
                    {
                        _branchEmissionMpb.SetColor("_PathwayGlowColor", targetCol);
                        _branchEmissionMpb.SetFloat("_PathwayGlowGain", hdrGain);
                        _branchEmissionMpb.SetFloat("_VolcanicAmount", volcanicSeismic ? 1.0f : 0.0f);
                        _branchEmissionMpb.SetFloat("_ApexAmount", apexActive ? 1.0f : 0.0f);
                    }
                    else if (r.sharedMaterial.HasProperty("_EmissionColor"))
                    {
                        _branchEmissionMpb.SetColor("_EmissionColor", hdrEmission);
                    }
                    r.SetPropertyBlock(_branchEmissionMpb);
                }
                return;
            }
            _lastAppliedApexVisual = false;
            if (_assimRigRoot != null) _assimRigRoot.gameObject.SetActive(false);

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

        public void ForceRefreshAssimilationVisuals()
        {
            int stage = ActiveEra3StageDebug;
            RefreshVisualAssimilationAttachments(stage);
            ApplyActiveFormRuntimeTints(stage);
            RefreshWingColorForBranch();
        }

        private void EnsureVisualAssimilationRig()
        {
            if (_assimRigRoot != null || visualRoot == null) return;
            _assimRigRoot = new GameObject("__VisualAssimilationRig").transform;
            _assimRigRoot.SetParent(visualRoot, false);
            _assimRigRoot.localPosition = Vector3.zero;
            _assimRigRoot.localRotation = Quaternion.identity;

            Shader litSh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Universal Render Pipeline/Unlit");
            Shader ptSh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Universal Render Pipeline/Unlit");
            _assimMpb = new MaterialPropertyBlock();

            _matMetalDark = new Material(litSh) { enableInstancing = true };
            _matMetalDark.SetColor("_BaseColor", new Color(0.18f, 0.16f, 0.14f, 1f));
            if (_matMetalDark.HasProperty("_Metallic")) _matMetalDark.SetFloat("_Metallic", 0.84f);
            if (_matMetalDark.HasProperty("_Smoothness")) _matMetalDark.SetFloat("_Smoothness", 0.38f);

            Color bioCol = GetUnifiedPathwayColor(EvolutionBranch.TechRadioactive);
            _matAcidConduit = new Material(litSh) { enableInstancing = true };
            _matAcidConduit.SetColor("_BaseColor", bioCol * 0.65f);
            _matAcidConduit.EnableKeyword("_EMISSION");
            _matAcidConduit.SetColor("_EmissionColor", bioCol * 1.12f);

            Color seiCol = GetUnifiedPathwayColor(EvolutionBranch.Seismic);
            _matSeismicChitin = new Material(litSh) { enableInstancing = true };
            _matSeismicChitin.SetColor("_BaseColor", seiCol * 0.55f);
            if (_matSeismicChitin.HasProperty("_Metallic")) _matSeismicChitin.SetFloat("_Metallic", 0.20f);
            if (_matSeismicChitin.HasProperty("_Smoothness")) _matSeismicChitin.SetFloat("_Smoothness", 0.38f);
            _matSeismicChitin.EnableKeyword("_EMISSION");
            _matSeismicChitin.SetColor("_EmissionColor", seiCol * 0.85f);

            _matSeismicObsidian = new Material(litSh) { enableInstancing = true };
            _matSeismicObsidian.SetColor("_BaseColor", new Color(0.075f, 0.068f, 0.066f, 1f));
            if (_matSeismicObsidian.HasProperty("_Metallic")) _matSeismicObsidian.SetFloat("_Metallic", 0.18f);
            if (_matSeismicObsidian.HasProperty("_Smoothness")) _matSeismicObsidian.SetFloat("_Smoothness", 0.28f);

            Color symCol = GetUnifiedPathwayColor(EvolutionBranch.Symbiotic);
            _matSymbioticGlow = new Material(litSh) { enableInstancing = true };
            _matSymbioticGlow.SetColor("_BaseColor", symCol * 0.82f);
            _matSymbioticGlow.EnableKeyword("_EMISSION");
            _matSymbioticGlow.SetColor("_EmissionColor", symCol * 1.30f);

            _matSymbioticCapTop = new Material(litSh) { enableInstancing = true };
            _matSymbioticCapTop.SetColor("_BaseColor", new Color(0.03f, 0.16f, 0.15f, 1f));
            if (_matSymbioticCapTop.HasProperty("_Smoothness")) _matSymbioticCapTop.SetFloat("_Smoothness", 0.62f);
            _matSymbioticCapTop.EnableKeyword("_EMISSION");
            _matSymbioticCapTop.SetColor("_EmissionColor", new Color(0.04f, 0.28f, 0.24f, 1f) * 0.35f);

            _assimParticleTex = CreateSoftContactShadowTexture(32);
            _assimParticleMat = new Material(ptSh) { enableInstancing = true };
            _assimParticleMat.SetTexture("_BaseMap", _assimParticleTex);
            _assimParticleMat.SetFloat("_Surface", 1f);
            _assimParticleMat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            _assimParticleMat.SetInt("_DstBlend", (int)BlendMode.One);
            _assimParticleMat.SetInt("_ZWrite", 0);
            _assimParticleMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            _assimParticleMat.renderQueue = 3020;

            _assimProceduralMeshes.Clear();
            Mesh capMesh = CreateBioMushroomCapMesh(); _assimProceduralMeshes.Add(capMesh);
            Mesh tendrilMesh = CreateCurvedTendrilMesh(); _assimProceduralMeshes.Add(tendrilMesh);
            Mesh spikeMesh = CreateSharpDorsalSpikeMesh(); _assimProceduralMeshes.Add(spikeMesh);
            Mesh ribMesh = CreateCurvedExoskelRibMesh(); _assimProceduralMeshes.Add(ribMesh);

            GameObject MakeMeshPart(Transform parent, Mesh mesh, string name, Vector3 lp, Vector3 le, Vector3 ls, Material mat)
            {
                var go = new GameObject(name);
                go.transform.SetParent(parent, false);
                go.transform.localPosition = lp;
                go.transform.localEulerAngles = le;
                go.transform.localScale = ls;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = true;
                return go;
            }

            GameObject MakePrim(Transform parent, PrimitiveType type, string name, Vector3 lp, Vector3 le, Vector3 ls, Material mat)
            {
                var p = GameObject.CreatePrimitive(type);
                p.name = name;
                Destroy(p.GetComponent<Collider>());
                p.transform.SetParent(parent, false);
                p.transform.localPosition = lp;
                p.transform.localEulerAngles = le;
                p.transform.localScale = ls;
                var mr = p.GetComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = true;
                return p;
            }

            void AttachSubtleParticles(Transform parent, Color colA, Color colB, int maxPt, float rate, float speedY)
            {
                var psGo = new GameObject("AuraParticles");
                psGo.transform.SetParent(parent, false);
                psGo.transform.localPosition = new Vector3(0f, 0.08f, -0.05f);
                var ps = psGo.AddComponent<ParticleSystem>();
                var main = ps.main;
                main.loop = true;
                main.playOnAwake = true;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.maxParticles = maxPt;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.4f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(speedY * 0.6f, speedY);
                main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.17f);
                main.startColor = new ParticleSystem.MinMaxGradient(colA, colB);
                var em = ps.emission;
                em.enabled = true;
                em.rateOverTime = rate;
                var sh = ps.shape;
                sh.enabled = true;
                sh.shapeType = ParticleSystemShapeType.Sphere;
                sh.radius = 0.42f;
                var colLife = ps.colorOverLifetime;
                colLife.enabled = true;
                var g = new Gradient();
                g.SetKeys(
                    new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                    new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.75f, 0.25f), new GradientAlphaKey(0f, 1f) });
                colLife.color = g;
                var pr = psGo.GetComponent<ParticleSystemRenderer>();
                if (pr != null) { pr.shadowCastingMode = ShadowCastingMode.Off; pr.receiveShadows = false; pr.sharedMaterial = _assimParticleMat; }
            }

            // 1. VÍA SIMBIÓTICA — Corona fungica baja ceñida al dorso medio/trasero (cabeza 100% limpia) + 5 zarcillos finos fluyendo hacia atras
            _symbioticAttachRoot = new GameObject("Attach_Symbiotic");
            _symbioticAttachRoot.transform.SetParent(_assimRigRoot, false);
            Vector3[] capPos = {
                new Vector3( 0.00f,  0.07f,  0.04f),
                new Vector3(-0.14f,  0.03f, -0.02f),
                new Vector3( 0.15f,  0.04f, -0.06f),
                new Vector3(-0.11f,  0.00f, -0.20f),
                new Vector3( 0.12f,  0.00f, -0.22f),
                new Vector3( 0.00f,  0.05f, -0.14f)
            };
            float[] capScales = { 0.145f, 0.125f, 0.135f, 0.105f, 0.115f, 0.155f };
            Vector3[] capRot = {
                new Vector3(-6, 8, 0), new Vector3(-6, -18, 22), new Vector3(-8, 20, -24),
                new Vector3(-12, -26, 18), new Vector3(-12, 24, -18), new Vector3(-8, -6, 4)
            };
            for (int i = 0; i < capPos.Length; i++)
            {
                float s = capScales[i];
                MakeMeshPart(_symbioticAttachRoot.transform, capMesh, $"SymCap_{i}", capPos[i], capRot[i], new Vector3(s, s * 0.56f, s), _matSymbioticCapTop);
                MakePrim(_symbioticAttachRoot.transform, PrimitiveType.Sphere, $"SymGill_{i}",
                    capPos[i] + new Vector3(0f, -0.012f, 0f), capRot[i], new Vector3(s * 0.80f, s * 0.14f, s * 0.80f), _matSymbioticGlow);
            }
            _symbioticFilaments.Clear();
            _symbioticBaseRots.Clear();
            Vector3[] tPos = {
                new Vector3(-0.08f, 0.02f, -0.18f),
                new Vector3( 0.08f, 0.02f, -0.18f),
                new Vector3(-0.14f, -0.01f, -0.26f),
                new Vector3( 0.14f, -0.01f, -0.26f),
                new Vector3( 0.00f, 0.03f, -0.24f)
            };
            Vector3[] tRot = {
                new Vector3( 22f, -18f,  10f),
                new Vector3( 22f,  18f, -10f),
                new Vector3( 18f, -32f,  14f),
                new Vector3( 18f,  32f, -14f),
                new Vector3( 26f,   0f,   0f)
            };
            float[] tLen = { 0.56f, 0.56f, 0.68f, 0.68f, 0.62f };
            for (int i = 0; i < tPos.Length; i++)
            {
                var tGo = MakeMeshPart(_symbioticAttachRoot.transform, tendrilMesh, $"SymTendril_{i}",
                    tPos[i], tRot[i], new Vector3(0.024f, 0.024f, tLen[i]), _matSymbioticGlow);
                _symbioticFilaments.Add(tGo.transform);
                _symbioticBaseRots.Add(tGo.transform.localRotation);
            }
            AttachSubtleParticles(_symbioticAttachRoot.transform, symCol * new Color(1, 1, 1, 0.42f), symCol * new Color(0.6f, 0.9f, 0.8f, 0.28f), 10, 4.0f, 0.36f);

            // 2. VÍA SÍSMICA VOLCÁNICA — 14 púas/pinchos erizados tipo puercoespin (6 centro + 4 izq + 4 der) en basalto oscuro con raiz brasa sutil
            _seismicAttachRoot = new GameObject("Attach_Seismic");
            _seismicAttachRoot.transform.SetParent(_assimRigRoot, false);
            for (int i = 0; i < _seismicSpikes.Length; i++)
            {
                var sp = MakeMeshPart(_seismicAttachRoot.transform, spikeMesh, $"VolcanicSpike_{i}",
                    Vector3.zero, Vector3.zero, new Vector3(0.045f, 0.36f, 0.055f), _matSeismicObsidian);
                var core = MakeMeshPart(sp.transform, spikeMesh, $"SpikeMagmaCore_{i}",
                    new Vector3(0f, 0.00f, 0f), Vector3.zero, new Vector3(0.56f, 0.28f, 0.56f), _matSeismicChitin);
                core.transform.localRotation = Quaternion.identity;
                _seismicSpikes[i] = sp.transform;
            }
            var emberGo = new GameObject("VolcanicEmbers");
            emberGo.transform.SetParent(_seismicAttachRoot.transform, false);
            emberGo.transform.localPosition = new Vector3(0f, 0.55f, 0f);
            _seismicEmberPsTf = emberGo.transform;
            var emberPs = emberGo.AddComponent<ParticleSystem>();
            var eMain = emberPs.main;
            eMain.loop = true;
            eMain.playOnAwake = true;
            eMain.simulationSpace = ParticleSystemSimulationSpace.World;
            eMain.maxParticles = 10;
            eMain.startLifetime = new ParticleSystem.MinMaxCurve(0.75f, 1.25f);
            eMain.startSpeed = new ParticleSystem.MinMaxCurve(0.42f, 0.75f);
            eMain.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.085f);
            eMain.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.788f, 0.290f, 0.282f, 0.72f),
                new Color(0.62f, 0.19f, 0.20f, 0.58f));
            var eEm = emberPs.emission;
            eEm.enabled = true;
            eEm.rateOverTime = 4.2f;
            var eSh = emberPs.shape;
            eSh.enabled = true;
            eSh.shapeType = ParticleSystemShapeType.Box;
            eSh.scale = new Vector3(0.32f, 0.14f, 0.85f);
            var eCol = emberPs.colorOverLifetime;
            eCol.enabled = true;
            var eg = new Gradient();
            eg.SetKeys(
                new[] { new GradientColorKey(new Color(0.902f, 0.451f, 0.431f), 0f), new GradientColorKey(new Color(0.788f, 0.290f, 0.282f), 0.65f), new GradientColorKey(new Color(0.20f, 0.063f, 0.071f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.82f, 0.18f), new GradientAlphaKey(0.48f, 0.62f), new GradientAlphaKey(0f, 1f) });
            eCol.color = eg;
            var ePr = emberGo.GetComponent<ParticleSystemRenderer>();
            if (ePr != null) { ePr.shadowCastingMode = ShadowCastingMode.Off; ePr.receiveShadows = false; ePr.sharedMaterial = _assimParticleMat; }

            // 3. VÍA BIOMECÁNICA — Exoesqueleto dorsal esbelto de acero oscuro + 2 capsulas verde-acido PARALELAS a la columna (cero ladrillos)
            _biomechAttachRoot = new GameObject("Attach_Biomech");
            _biomechAttachRoot.transform.SetParent(_assimRigRoot, false);
            for (int i = 0; i < 3; i++)
            {
                float t = i / 2f;
                float z = Mathf.Lerp(0.16f, -0.18f, t);
                float y = Mathf.Lerp(-0.01f, -0.05f, t);
                float sc = Mathf.Lerp(0.22f, 0.17f, t);
                MakeMeshPart(_biomechAttachRoot.transform, ribMesh, $"BioRibArch_{i}",
                    new Vector3(0f, y, z), new Vector3(-10f, 0f, 0f), new Vector3(sc, sc * 0.62f, 0.052f), _matMetalDark);
            }
            MakePrim(_biomechAttachRoot.transform, PrimitiveType.Capsule, "BioSpineRail",
                new Vector3(0f, 0.055f, -0.01f), new Vector3(84f, 0f, 0f), new Vector3(0.058f, 0.24f, 0.058f), _matMetalDark);
            for (int s = 0; s < 2; s++)
            {
                float side = s == 0 ? -1f : 1f;
                // Capsulas esbeltas paralelas a la columna sobre el lomo (no sobresalen como ladrillos)
                MakePrim(_biomechAttachRoot.transform, PrimitiveType.Capsule, $"BioConduitCore_{s}",
                    new Vector3(side * 0.145f, 0.02f, -0.04f), new Vector3(88f, side * 3f, 0f), new Vector3(0.048f, 0.16f, 0.048f), _matAcidConduit);
                MakePrim(_biomechAttachRoot.transform, PrimitiveType.Cylinder, $"BioCollarF_{s}",
                    new Vector3(side * 0.14f, 0.02f, 0.08f), new Vector3(88f, side * 3f, 0f), new Vector3(0.068f, 0.022f, 0.068f), _matMetalDark);
                MakePrim(_biomechAttachRoot.transform, PrimitiveType.Cylinder, $"BioCollarB_{s}",
                    new Vector3(side * 0.15f, 0.015f, -0.16f), new Vector3(88f, side * 3f, 0f), new Vector3(0.068f, 0.022f, 0.068f), _matMetalDark);
            }
            AttachSubtleParticles(_biomechAttachRoot.transform, bioCol * new Color(1, 1, 1, 0.44f), new Color(0.24f, 0.85f, 0.16f, 0.24f), 8, 3.8f, 0.48f);

            _biomechAttachRoot.SetActive(false);
            _seismicAttachRoot.SetActive(false);
            _symbioticAttachRoot.SetActive(false);
        }

        private static Mesh CreateBioMushroomCapMesh()
        {
            const int segs = 12;
            var verts = new Vector3[segs + 2];
            var tris = new int[segs * 6];
            verts[0] = new Vector3(0f, 0.55f, 0f);
            verts[segs + 1] = new Vector3(0f, 0.02f, 0f);
            for (int i = 0; i < segs; i++)
            {
                float a = (i / (float)segs) * Mathf.PI * 2f;
                float r = 1.0f + Mathf.Sin(a * 3f) * 0.08f;
                verts[i + 1] = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
            }
            int ti = 0;
            for (int i = 0; i < segs; i++)
            {
                int n = (i + 1) % segs;
                tris[ti++] = 0; tris[ti++] = n + 1; tris[ti++] = i + 1;
                tris[ti++] = segs + 1; tris[ti++] = i + 1; tris[ti++] = n + 1;
            }
            var m = new Mesh { name = "Mesh_BioMushroomCap" };
            m.vertices = verts; m.triangles = tris; m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        private static Mesh CreateCurvedTendrilMesh()
        {
            const int rings = 8, sides = 6;
            var verts = new Vector3[rings * sides];
            var tris = new int[(rings - 1) * sides * 6];
            for (int r = 0; r < rings; r++)
            {
                float t = r / (float)(rings - 1);
                float rad = Mathf.Lerp(1.0f, 0.12f, t);
                // Arco botanico gracioso hacia arriba y atras con ligera onda lateral en S
                float x = Mathf.Sin(t * Mathf.PI * 1.4f) * 0.16f;
                float y = Mathf.Sin(t * Mathf.PI) * 0.42f + t * 0.24f;
                Vector3 c = new Vector3(x, y, -t);
                for (int s = 0; s < sides; s++)
                {
                    float a = (s / (float)sides) * Mathf.PI * 2f;
                    verts[r * sides + s] = c + new Vector3(Mathf.Cos(a) * rad, Mathf.Sin(a) * rad, 0f);
                }
            }
            int ti = 0;
            for (int r = 0; r < rings - 1; r++)
            {
                for (int s = 0; s < sides; s++)
                {
                    int n = (s + 1) % sides;
                    int i0 = r * sides + s, i1 = r * sides + n, i2 = (r + 1) * sides + s, i3 = (r + 1) * sides + n;
                    tris[ti++] = i0; tris[ti++] = i1; tris[ti++] = i2;
                    tris[ti++] = i1; tris[ti++] = i3; tris[ti++] = i2;
                }
            }
            var m = new Mesh { name = "Mesh_BioTendril" };
            m.vertices = verts; m.triangles = tris; m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        /// <summary>
        /// Pua/pincho afilado de basalto hexagonal tipo puercoespin (base y=-0.05..0, punta afilada en y=1.0).
        /// </summary>
        private static Mesh CreateSharpDorsalSpikeMesh()
        {
            const int sides = 6;
            float[] ringY = { -0.05f, 0.18f, 0.56f };
            float[] ringRX = { 0.72f, 0.50f, 0.22f };
            float[] ringRZ = { 0.85f, 0.56f, 0.24f };
            float[] ringZ = {  0.00f, 0.00f, -0.01f };
            Vector3 tip = new Vector3(0f, 1.0f, -0.03f);

            var vertsList = new List<Vector3>(140);
            var trisList = new List<int>(140);

            Vector3 RingPt(int r, int s)
            {
                float a = (s / (float)sides) * Mathf.PI * 2f;
                return new Vector3(Mathf.Cos(a) * ringRX[r], ringY[r], Mathf.Sin(a) * ringRZ[r] + ringZ[r]);
            }

            void AddFlatTri(Vector3 a, Vector3 b, Vector3 c)
            {
                int idx = vertsList.Count;
                vertsList.Add(a); vertsList.Add(b); vertsList.Add(c);
                trisList.Add(idx); trisList.Add(idx + 1); trisList.Add(idx + 2);
            }

            for (int r = 0; r < ringY.Length - 1; r++)
            {
                for (int s = 0; s < sides; s++)
                {
                    int n = (s + 1) % sides;
                    Vector3 p0 = RingPt(r, s);
                    Vector3 p1 = RingPt(r, n);
                    Vector3 p2 = RingPt(r + 1, s);
                    Vector3 p3 = RingPt(r + 1, n);
                    AddFlatTri(p0, p2, p1);
                    AddFlatTri(p1, p2, p3);
                }
            }
            int topR = ringY.Length - 1;
            for (int s = 0; s < sides; s++)
            {
                int n = (s + 1) % sides;
                AddFlatTri(RingPt(topR, s), tip, RingPt(topR, n));
            }

            var m = new Mesh { name = "Mesh_SharpDorsalSpike" };
            m.vertices = vertsList.ToArray();
            m.triangles = trisList.ToArray();
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        private void SampleEra3DorsalProfile(int stage, GameObject pbrGo, Transform formRoot, float targetLengthZ)
        {
            if (stage < 0 || stage >= 4 || pbrGo == null || formRoot == null) return;
            Transform targetSpace = visualRoot != null ? visualRoot : formRoot;
            Matrix4x4 worldToTarget = targetSpace.worldToLocalMatrix;
            var pts = new List<Vector3>(2048);
            Renderer[] rends = pbrGo.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < rends.Length; i++)
            {
                if (rends[i] == null) continue;
                if (rends[i] is SkinnedMeshRenderer smr && smr.sharedMesh != null)
                {
                    Mesh baked = new Mesh();
                    // BakeMesh(true) devuelve vertices sin escala de transform; luego localToWorldMatrix -> VisualRoot aplica escala exacta una sola vez
                    smr.BakeMesh(baked, true);
                    Vector3[] verts = baked.vertices;
                    Matrix4x4 mat = worldToTarget * smr.transform.localToWorldMatrix;
                    for (int v = 0; v < verts.Length; v++)
                        pts.Add(mat.MultiplyPoint3x4(verts[v]));
                    DestroyImmediate(baked);
                }
                else if (rends[i].TryGetComponent<MeshFilter>(out var mf) && mf.sharedMesh != null)
                {
                    Vector3[] verts = mf.sharedMesh.vertices;
                    Matrix4x4 mat = worldToTarget * mf.transform.localToWorldMatrix;
                    for (int v = 0; v < verts.Length; v++)
                        pts.Add(mat.MultiplyPoint3x4(verts[v]));
                }
            }
            if (pts.Count < 8) return;

            float minZ = float.MaxValue, maxZ = float.MinValue;
            float minX = float.MaxValue, maxX = float.MinValue;
            float maxYAll = float.MinValue;
            for (int i = 0; i < pts.Count; i++)
            {
                Vector3 p = pts[i];
                if (p.z < minZ) minZ = p.z;
                if (p.z > maxZ) maxZ = p.z;
                if (p.x < minX) minX = p.x;
                if (p.x > maxX) maxX = p.x;
                if (p.y > maxYAll) maxYAll = p.y;
            }
            float spanZ = Mathf.Max(0.2f, maxZ - minZ);
            float spanX = Mathf.Max(0.2f, maxX - minX);

            float SampleMaxYAt(float xTarget, float zTarget, float xBand, float zBand)
            {
                float bestY = float.MinValue;
                bool found = false;
                for (int i = 0; i < pts.Count; i++)
                {
                    Vector3 p = pts[i];
                    if (Mathf.Abs(p.z - zTarget) <= zBand && Mathf.Abs(p.x - xTarget) <= xBand)
                    {
                        if (!found || p.y > bestY) { bestY = p.y; found = true; }
                    }
                }
                if (!found)
                {
                    float bestScore = float.MaxValue;
                    for (int i = 0; i < pts.Count; i++)
                    {
                        Vector3 p = pts[i];
                        float sc = Mathf.Abs(p.z - zTarget) + Mathf.Abs(p.x - xTarget) * 1.3f;
                        if (sc < bestScore) { bestScore = sc; bestY = p.y; }
                    }
                    if (bestScore > spanZ) bestY = maxYAll * 0.65f;
                }
                return bestY;
            }

            // Fila central: 6 puntos sobre la cresta/columna dorsal real (asentados 2.5cm para cero hueco)
            float zStartC = Mathf.Lerp(minZ, maxZ, 0.68f);
            float zEndC = Mathf.Lerp(minZ, maxZ, 0.22f);
            var spine = new Vector3[6];
            for (int s = 0; s < 6; s++)
            {
                float zTarget = Mathf.Lerp(zStartC, zEndC, s / 5f);
                float bestY = SampleMaxYAt(0f, zTarget, spanX * 0.14f, spanZ * 0.085f);
                spine[s] = new Vector3(0f, bestY - 0.025f, zTarget);
            }

            // Filas laterales flanqueantes: 4 izq + 4 der sobre el lomo/hombros reales (asentados 2.8cm)
            float zStartF = Mathf.Lerp(minZ, maxZ, 0.64f);
            float zEndF = Mathf.Lerp(minZ, maxZ, 0.28f);
            float flankXMag = spanX * (stage == 2 ? 0.18f : 0.22f);
            var leftFlank = new Vector3[4];
            var rightFlank = new Vector3[4];
            for (int f = 0; f < 4; f++)
            {
                float zTarget = Mathf.Lerp(zStartF, zEndF, f / 3f);
                float yL = SampleMaxYAt(-flankXMag, zTarget, spanX * 0.11f, spanZ * 0.09f);
                float yR = SampleMaxYAt( flankXMag, zTarget, spanX * 0.11f, spanZ * 0.09f);
                leftFlank[f] = new Vector3(-flankXMag, yL - 0.028f, zTarget);
                rightFlank[f] = new Vector3( flankXMag, yR - 0.028f, zTarget);
            }

            _era3DorsalSpinePoints[stage] = spine;
            _era3LeftFlankPoints[stage] = leftFlank;
            _era3RightFlankPoints[stage] = rightFlank;
            _era3DorsalSpineValid[stage] = true;
        }

        private static Mesh CreateCurvedExoskelRibMesh()
        {
            const int segs = 8, sides = 6;
            var verts = new Vector3[(segs + 1) * sides];
            var tris = new int[segs * sides * 6];
            for (int i = 0; i <= segs; i++)
            {
                float t = i / (float)segs;
                float a = Mathf.Lerp(-Mathf.PI * 0.12f, Mathf.PI * 1.12f, t);
                Vector3 c = new Vector3(Mathf.Cos(a) * 1.0f, Mathf.Sin(a) * 0.85f - 0.15f, 0f);
                Vector3 n = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                for (int s = 0; s < sides; s++)
                {
                    float sa = (s / (float)sides) * Mathf.PI * 2f;
                    verts[i * sides + s] = c + n * (Mathf.Cos(sa) * 0.14f) + new Vector3(0f, 0f, Mathf.Sin(sa) * 0.50f);
                }
            }
            int ti = 0;
            for (int i = 0; i < segs; i++)
            {
                for (int s = 0; s < sides; s++)
                {
                    int n = (s + 1) % sides;
                    int i0 = i * sides + s, i1 = i * sides + n, i2 = (i + 1) * sides + s, i3 = (i + 1) * sides + n;
                    tris[ti++] = i0; tris[ti++] = i2; tris[ti++] = i1;
                    tris[ti++] = i1; tris[ti++] = i2; tris[ti++] = i3;
                }
            }
            var m = new Mesh { name = "Mesh_BioExoskelRib" };
            m.vertices = verts; m.triangles = tris; m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        private void RefreshVisualAssimilationAttachments(int stage)
        {
            if (_activeScale < 3)
            {
                if (_assimRigRoot != null) _assimRigRoot.gameObject.SetActive(false);
                UpdateApexGoldParticles(false);
                ActiveAssimilationVisualDebug = "None";
                return;
            }
            EnsureVisualAssimilationRig();
            if (_assimRigRoot == null) return;

            EconomyManager eco = EconomyManager.Instance;
            if (eco == null)
            {
                _assimRigRoot.gameObject.SetActive(false);
                UpdateApexGoldParticles(false);
                ActiveAssimilationVisualDebug = "None";
                return;
            }

            bool apexActive = IsApexVisualActive;
            UpdateApexGoldParticles(apexActive && !IsRespawning);
            if (apexActive)
            {
                _assimRigRoot.gameObject.SetActive(false);
                if (_biomechAttachRoot != null) _biomechAttachRoot.SetActive(false);
                if (_seismicAttachRoot != null) _seismicAttachRoot.SetActive(false);
                if (_symbioticAttachRoot != null) _symbioticAttachRoot.SetActive(false);
                ActiveAssimilationVisualDebug = "Apex";
                return;
            }

            EvolutionBranch effective = ResolveEffectiveVisualPathway(eco);

            // 100% excluyentes para siluetas claras y conmutacion en tiempo real
            bool showBio = effective == EvolutionBranch.TechRadioactive;
            bool showSei = effective == EvolutionBranch.Seismic;
            bool showSym = effective == EvolutionBranch.Symbiotic;

            int sIdx = Mathf.Clamp(stage, 0, 3);
            if (showSei)
            {
                // Posicion exacta en espacio visualRoot usando el muestreo dorsal real de cada forma (erizado puercoespin de 14 puas)
                _assimRigRoot.gameObject.SetActive(true);
                _assimRigRoot.localPosition = Vector3.zero;
                _assimRigRoot.localScale = Vector3.one;

                float stageMult = sIdx >= 3 ? 1.00f : (sIdx == 2 ? 0.74f : (sIdx == 1 ? 0.76f : 0.74f));
                if (_spineWindupPending)
                    stageMult *= Mathf.Lerp(1.0f, 1.28f, 1f - Mathf.Clamp01(_spineWindupTimer / 0.07f));
                bool hasSpine = _era3DorsalSpineValid[sIdx] && _era3DorsalSpinePoints[sIdx] != null;

                // Fila central: 6 puas erguidas casi en vertical (inclinacion atras 8-20 deg -> dot >= 0.94)
                float[] cH = { 0.34f, 0.44f, 0.42f, 0.36f, 0.29f, 0.22f };
                float[] cX = { 0.042f, 0.046f, 0.044f, 0.038f, 0.033f, 0.027f };
                float[] cZ = { 0.052f, 0.058f, 0.054f, 0.047f, 0.041f, 0.034f };
                for (int i = 0; i < 6; i++)
                {
                    Transform sp = _seismicSpikes[i];
                    if (sp == null) continue;
                    Vector3 p = hasSpine
                        ? _era3DorsalSpinePoints[sIdx][i]
                        : new Vector3(0f, sIdx >= 3 ? 0.95f : 0.58f, Mathf.Lerp(0.45f, -0.45f, i / 5f));
                    sp.localPosition = p;
                    float tiltBackDeg = Mathf.Lerp(8f, 20f, i / 5f);
                    sp.localRotation = Quaternion.Euler(-tiltBackDeg, 0f, 0f);
                    sp.localScale = new Vector3(cX[i] * stageMult, cH[i] * stageMult, cZ[i] * stageMult);
                }

                // Filas laterales flanqueantes: 4 izq (6..9) + 4 der (10..13) abiertas en abanico (roll ±24-33 deg, dot >= 0.77)
                float[] fH = { 0.28f, 0.36f, 0.32f, 0.24f };
                float[] fX = { 0.036f, 0.040f, 0.036f, 0.028f };
                float[] fZ = { 0.044f, 0.048f, 0.044f, 0.034f };
                for (int f = 0; f < 4; f++)
                {
                    float tiltBackDeg = Mathf.Lerp(10f, 22f, f / 3f);
                    float rollOutDeg = Mathf.Lerp(24f, 33f, f / 3f);

                    Transform spL = _seismicSpikes[6 + f];
                    if (spL != null)
                    {
                        Vector3 pL = (hasSpine && _era3LeftFlankPoints[sIdx] != null)
                            ? _era3LeftFlankPoints[sIdx][f]
                            : new Vector3(-0.22f, sIdx >= 3 ? 0.88f : 0.52f, Mathf.Lerp(0.36f, -0.30f, f / 3f));
                        spL.localPosition = pL;
                        spL.localRotation = Quaternion.Euler(-tiltBackDeg, 0f, rollOutDeg);
                        spL.localScale = new Vector3(fX[f] * stageMult, fH[f] * stageMult, fZ[f] * stageMult);
                    }
                    Transform spR = _seismicSpikes[10 + f];
                    if (spR != null)
                    {
                        Vector3 pR = (hasSpine && _era3RightFlankPoints[sIdx] != null)
                            ? _era3RightFlankPoints[sIdx][f]
                            : new Vector3( 0.22f, sIdx >= 3 ? 0.88f : 0.52f, Mathf.Lerp(0.36f, -0.30f, f / 3f));
                        spR.localPosition = pR;
                        spR.localRotation = Quaternion.Euler(-tiltBackDeg, 0f, -rollOutDeg);
                        spR.localScale = new Vector3(fX[f] * stageMult, fH[f] * stageMult, fZ[f] * stageMult);
                    }
                }

                if (_seismicEmberPsTf != null)
                {
                    Vector3 mid = hasSpine ? _era3DorsalSpinePoints[sIdx][2] : new Vector3(0f, 0.90f, 0f);
                    _seismicEmberPsTf.localPosition = mid + Vector3.up * 0.08f;
                }
            }
            else
            {
                Vector3 anchorPos;
                float formScale;
                if (sIdx >= 3)      { anchorPos = new Vector3(-0.02f, 0.72f,  0.04f); formScale = 0.96f; }
                else if (sIdx == 2) { anchorPos = new Vector3(-0.01f, 0.37f,  0.16f); formScale = 0.70f; }
                else if (sIdx == 1) { anchorPos = new Vector3( 0.00f, 0.40f, -0.06f); formScale = 0.56f; }
                else                { anchorPos = new Vector3( 0.00f, 0.58f, -0.14f); formScale = 0.52f; }
                _assimRigRoot.gameObject.SetActive(showBio || showSym);
                _assimRigRoot.localPosition = anchorPos;
                _assimRigRoot.localScale = Vector3.one * formScale;
            }

            if (_biomechAttachRoot != null) _biomechAttachRoot.SetActive(showBio);
            if (_seismicAttachRoot != null) _seismicAttachRoot.SetActive(showSei);
            if (_symbioticAttachRoot != null) _symbioticAttachRoot.SetActive(showSym);

            if (showBio) ActiveAssimilationVisualDebug = "Biomech";
            else if (showSei) ActiveAssimilationVisualDebug = "Seismic";
            else if (showSym) ActiveAssimilationVisualDebug = "Symbiotic";
            else ActiveAssimilationVisualDebug = "None";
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
