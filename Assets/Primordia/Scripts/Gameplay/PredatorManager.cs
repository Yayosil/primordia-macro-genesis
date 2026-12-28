using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Primordia.Audio;
using Primordia.Core;
using Primordia.Economy;
using Primordia.Player;
using Primordia.Scales;
using Primordia.Visuals;

namespace Primordia.Gameplay
{
    /// <summary>
    /// Sistema de depredadores regulares y Leviatanes de siguiente Era para PRIMORDIA (Eras I y II, extensible):
    /// - Dano real por contacto fisico contra cualquier depredador regular no-vulnerable
    /// - 2 especies articuladas con animacion organica rica por Era (Era I: Bacteriofago + Ameba; Era II: Quetognato + Hidra)
    /// - Aparicion progresiva segun tiempo transcurrido en la Era (tope 4 en Era I, 5 en Era II)
    /// - Sistema estandar de Leviatanes de siguiente Era (180s / 420s, tope 2, trayectoria amplia sin perseguir, no devorables, sombra y estela)
    /// </summary>
    public class PredatorManager : MonoBehaviour
    {
        public static PredatorManager Instance { get; private set; }

        public const float TelegraphSeconds = 0.72f;
        public const float LungeSeconds = 0.42f;
        public const float RecoverSeconds = 2.15f;
        public const float RespawnSeconds = 20f;
        public const float HitInvulnerabilitySeconds = 2.5f;
        public const float HitBiomassRatio = 0.025f;
        public const float OrbLifetime = 8f;
        public const float VortexVulnerableSeconds = 4.2f;

        public const float FirstLeviathanDelaySeconds = 60f;
        public const float SecondLeviathanDelaySeconds = 180f;
        public const int MaxRegularPool = 5;
        public const int MaxLeviathans = 2;

        public enum LeviathanDuelPhase
        {
            None = 0,
            Converging = 1,
            ApproachAndOrbit = 2,
            CombatExchange = 3,
            DeathSequence = 4,
            CorpseDissolve = 5
        }

        private enum PredState { Patrol, Telegraph, Lunge, Recover, Dead }
        public enum RegularSpecies { Phage, Amoeba, Chaetognath, Hydra, Scolopendra, AshArachnid }

        [Serializable]
        public sealed class LeviathanProfile
        {
            public int forScaleIndex;
            public string codexId;
            public string displayName;
            public float baseScale;
            public float cruiseSpeed;
            public float contactRadius;
            public bool isSegmentedArthropod;
            public bool isColossusQuadruped;
            public bool hasHeavyFootsteps;
            public float footstepInterval;
            public float quakeMaxRadius;
            public float quakeIntensity;
        }

        [Serializable]
        public sealed class EraPredatorProfile
        {
            public int scaleIndex;
            public RegularSpecies speciesEven;
            public RegularSpecies speciesOdd;
            public int maxActive;
            public float predatorScale;
            public float patrolSpeed;
            public float detectRadius;
            public float lungeDistance;
            public float contactHitRadius;
            public LeviathanProfile leviathan;
        }

        private static readonly Dictionary<int, EraPredatorProfile> EraProfiles = new Dictionary<int, EraPredatorProfile>
        {
            [1] = new EraPredatorProfile
            {
                scaleIndex = 1,
                speciesEven = RegularSpecies.Phage,
                speciesOdd = RegularSpecies.Amoeba,
                maxActive = 4,
                predatorScale = 1.08f,
                patrolSpeed = 3.2f,
                detectRadius = 7.8f,
                lungeDistance = 6.8f,
                contactHitRadius = 1.20f,
                leviathan = new LeviathanProfile
                {
                    forScaleIndex = 1,
                    codexId = "l1_metazoan_colossus",
                    displayName = "Coloso Metazoo",
                    baseScale = 7.8f,
                    cruiseSpeed = 2.60f,
                    contactRadius = 4.65f,
                    isSegmentedArthropod = false,
                    isColossusQuadruped = false,
                    hasHeavyFootsteps = false
                }
            },
            [2] = new EraPredatorProfile
            {
                scaleIndex = 2,
                speciesEven = RegularSpecies.Chaetognath,
                speciesOdd = RegularSpecies.Hydra,
                maxActive = 5,
                predatorScale = 1.28f,
                patrolSpeed = 4.1f,
                detectRadius = 9.8f,
                lungeDistance = 8.6f,
                contactHitRadius = 1.45f,
                leviathan = new LeviathanProfile
                {
                    forScaleIndex = 2,
                    codexId = "l2_eurypterid_colossus",
                    displayName = "Coloso Eurípterido",
                    baseScale = 8.4f,
                    cruiseSpeed = 3.05f,
                    contactRadius = 4.85f,
                    isSegmentedArthropod = true,
                    isColossusQuadruped = false,
                    hasHeavyFootsteps = false
                }
            },
            [3] = new EraPredatorProfile
            {
                scaleIndex = 3,
                speciesEven = RegularSpecies.Scolopendra,
                speciesOdd = RegularSpecies.AshArachnid,
                maxActive = 5,
                predatorScale = 1.38f,
                patrolSpeed = 4.6f,
                detectRadius = 11.5f,
                lungeDistance = 9.5f,
                contactHitRadius = 1.60f,
                leviathan = new LeviathanProfile
                {
                    forScaleIndex = 3,
                    codexId = "l3_moss_colossus",
                    displayName = "Coloso Musgoso",
                    baseScale = 3.0625f,
                    cruiseSpeed = 3.45f,
                    contactRadius = 6.25f,
                    isSegmentedArthropod = false,
                    isColossusQuadruped = true,
                    hasHeavyFootsteps = true,
                    footstepInterval = 0.72f,
                    quakeMaxRadius = 34.0f,
                    quakeIntensity = 0.56f
                }
            }
        };

        public static void RegisterEraProfile(EraPredatorProfile profile)
        {
            if (profile != null && profile.scaleIndex >= 1)
                EraProfiles[profile.scaleIndex] = profile;
        }

        private static EraPredatorProfile GetEraProfile(int scaleIndex)
        {
            if (EraProfiles.TryGetValue(scaleIndex, out EraPredatorProfile prof))
                return prof;
            return EraProfiles[2];
        }

        private sealed class RegularPredator
        {
            public GameObject root;
            public Transform tf;
            public RegularSpecies species;
            public readonly List<MeshRenderer> renderers = new List<MeshRenderer>(16);
            public MaterialPropertyBlock mpb;
            public LineRenderer warnLine;
            public Material warnMat;

            // Sub-rigs articulados
            public GameObject phageRig;
            public Transform phageCapsid;
            public Transform phageSheath;
            public readonly Transform[] phageLegs = new Transform[6];

            public GameObject amoebaRig;
            public Transform amoebaCore;
            public readonly Transform[] amoebaPseudopods = new Transform[5];

            public GameObject chaetRig;
            public readonly Transform[] chaetSegments = new Transform[5];
            public readonly float[] chaetSegmentYaws = new float[5];
            public readonly Transform[] chaetJaws = new Transform[2];

            public GameObject hydraRig;
            public Transform hydraBody;
            public readonly Transform[] hydraTentacles = new Transform[7];

            public GameObject scolopendraRig;
            public readonly Transform[] scolopendraSegs = new Transform[6];
            public bool scolopendraIsPbr;
            public Transform scolopendraPbrRoot;
            public ProceduralRigLocomotion scolopendraLocomotion;
            public readonly List<Renderer> scolopendraPbrRenderers = new List<Renderer>(4);

            public GameObject arachnidRig;
            public Transform arachnidBody;
            public readonly Transform[] arachnidLegs = new Transform[8];
            public bool arachnidIsPbr;
            public Transform arachnidPbrRoot;
            public ProceduralRigLocomotion arachnidLocomotion;
            public readonly List<Renderer> arachnidPbrRenderers = new List<Renderer>(4);

            public PredState state;
            public float timer;
            public float attackCooldown;
            public float vulnerableTimer;
            public bool keepAggressiveWhileVulnerable;
            public float stunTimer;
            public float venomSlowTimer;
            public float venomDamageAccum;
            public float bleedTimer;
            public float bleedTickTimer;
            public float bleedVfxTimer;
            public float bleedDps;
            public float electrolyticFearTimer;
            public float hitFlashTimer;
            public float hitSquashTimer;
            public float reactiveSlowTimer;
            public float corrosiveSlowTimer;
            public float swarmMarkedTimer;
            public int isotopeStacks;
            public float isotopeTimer;
            public int venomTickCounter;
            public float maxHp;
            public float currentHp;
            public float wakeTimer;
            public float webDropTimer;
            public Vector3 patrolTarget;
            public Vector3 lungeDir;
            public Vector3 velocity;
            public Vector3 vortexPull;
            public float phase;
            public float stepPhase;
            public float lastTurnBias;
            public int steerAvoidSign;
            public float steerAvoidLockTimer;
            public bool isDyingCollapse;
            public float deathCollapseTimer;
            public float deathCollapseSide;
            public bool deathCollapseDustDone;
            public float actualForwardSpeedXZ;
            public Transform contactShadowTf;
            public MeshRenderer contactShadowMr;
        }

        private sealed class LeviathanActor
        {
            public GameObject root;
            public Transform tf;
            public LeviathanProfile profile;
            public MaterialPropertyBlock mpb;
            public Transform shadowTf;
            public readonly List<MeshRenderer> bodyRenderers = new List<MeshRenderer>(32);

            // Era I: Coloso Metazoo (campana + costillas + 7 tentaculos x 4 segs + 2 aletas)
            public GameObject medusaRig;
            public Transform medusaBell;
            public readonly Transform[] medusaRibs = new Transform[8];
            public readonly Transform[] medusaFins = new Transform[2];
            public readonly Transform[][] medusaTentacles = new Transform[7][];

            // Era II: Coloso Euripterido (cabeza + 2 antenas + 8 placas + 12 remos/patas)
            public GameObject arthropodRig;
            public Transform headTf;
            public readonly Transform[] antennae = new Transform[2];
            public readonly Transform[] plates = new Transform[8];
            public readonly Transform[] paddles = new Transform[12];
            public readonly Vector3[] trailHistory = new Vector3[72];
            public int historyHead;

            // Era III: Coloso Musgoso cuadrupedo PBR solido multi-tono + trufas colosales + grietas telúricas
            public GameObject colossusRig;
            public Transform colossusBody;
            public Transform colossusHeadTf;
            public Transform colossusMantleTf;
            public MeshRenderer colossusBodyMr;
            public MeshRenderer colossusHeadMr;
            public MeshRenderer colossusMantleMr;
            public readonly Transform[] colossusLegs = new Transform[4];
            public readonly MeshRenderer[] colossusLegMrs = new MeshRenderer[4];
            public readonly Transform[] colossusFronds = new Transform[6];
            public readonly MeshRenderer[] colossusFrondMrs = new MeshRenderer[6];
            public readonly Transform[] colossusTruffles = new Transform[3];
            public readonly MeshRenderer[] colossusTruffleMrs = new MeshRenderer[3];
            public readonly bool[] colossusTruffleReady = new bool[3];
            public readonly float[] colossusTruffleTimers = new float[3];
            public int pendingDeathTruffleCount;
            public float bleedTimer;
            public float bleedTickTimer;
            public float bleedVfxTimer;
            public float bleedDps;
            public Transform quakeCrackTf;
            public Material quakeCrackMat;
            public float footstepTimer;
            public int footstepLegIndex;
            public bool colossusIsPbr;
            public Transform colossusPbrRoot;
            public ProceduralRigLocomotion colossusLocomotion;
            public float colossusTopLocalY;
            public readonly List<Renderer> colossusPbrRenderers = new List<Renderer>(4);
            public float colossusHalfLengthLocal = 1.45f;
            public float colossusHalfWidthLocal = 1.15f;
            public float colossusBoundsHalfLenLocal = 2.15f;
            public float colossusBoundsHalfWidLocal = 1.65f;
            public float colossusFootMinLocalY;
            public Vector3 currentVelocityXZ;
            public float smoothedPitchDeg;
            public float smoothedRollDeg;
            public float quakeImpactTimer;
            public float quakeRecoverTimer;
            public float quakeLiftY;
            public float quakePitchOffset;
            public float quakeSquashY = 1f;
            public float lastActualSpeedXZ;
            public float lastTurnBias;
            public float currentForwardSpeed;
            public float venomSlowTimer;
            public bool isDyingCollapse;
            public float deathCollapseTimer;
            public bool deathCollapseDustDone;

            // Campo bioelectrico organico de area (sin circulos/aros geometricos)
            public GameObject areaFieldGo;
            public Transform areaFieldTf;
            public Material areaFieldMat;
            public readonly LineRenderer[] bioTendrils = new LineRenderer[6];
            public Material tendrilsMat;
            public float areaCooldown;
            public float areaChargeTimer;
            public float areaDischargeTimer;
            public bool areaDamageApplied;
            public float areaRadius;

            public bool active;
            public float angle;
            public float angularSpeed;
            public float phase;
            public float wakeTimer;
            public float overloadTimer;

            // Combate Era II (Forma 3+) y barra diegetica organica
            public float maxHp;
            public float currentHp;
            public float hitFlashTimer;
            public float hitSquashTimer;
            public float dashHitCooldown;
            public float symbiontNibbleTimer;
            public float swarmMarkedTimer;
            public int isotopeStacks;
            public float isotopeTimer;
            public int venomTickCounter;
            public float respawnTimer;
            public float lastSpeedMultiplier;
            public float lastEffectiveSpeed;
            public float proximityFade;
            public float rollDeg;
            public float pitchDeg;
            public float animRateMult = 1f;
            public float spineArchAmp;
            public float corpseDecay01;
            public bool isProvokedByPlayer;
            public bool damagedByPlayer;
            public float attackCooldown;
            public float telegraphTimer;
            public float lungeTimer;
            public float calmRetreatTimer;
            public Vector3 lungeDir;
            public Vector3 retreatDir;
            public GameObject hpBarRoot;
            public Transform hpFillTf;
            public Material hpFillMat;
            public Material hpTrackMat;
        }

        private sealed class DuelDebrisStrike
        {
            public GameObject root;
            public Transform chunkTf;
            public MeshRenderer chunkMr;
            public Material chunkMat;
            public GameObject warnGo;
            public Transform warnTf;
            public Material warnMat;
            public Vector3 originPos;
            public Vector3 targetPos;
            public float arcPeakHeight;
            public float impactRadius;
            public bool isRockChunk;
            public float totalFallTime;
            public float elapsed;
            public Vector3 rotSpeed;
            public bool active;
        }

        private sealed class Orb
        {
            public GameObject go;
            public MaterialPropertyBlock mpb;
            public MeshRenderer mr;
            public Vector3 velocity;
            public float life;
            public double value;
            public bool active;
            public bool homing;
        }

        private sealed class StickyWeb
        {
            public GameObject go;
            public Transform tf;
            public Vector3 pos;
            public float radius;
            public float life;
            public bool active;
        }

        [Header("Assets Procedurales")]
        [SerializeField] private Mesh bacteriophageMesh;
        [SerializeField] private Mesh chaetognathMesh;
        [SerializeField] private Material predatorMaterial;
        [SerializeField] private Material amoebaMaterial;
        [SerializeField] private Material leviathanMaterial;
        [SerializeField] private Material leviathanAreaMaterial;
        [SerializeField] private Material shadowMaterial;
        [SerializeField] private Material wakeParticleMaterial;
        [SerializeField] private Material orbMaterial;
        [SerializeField] private Material tendrilMaterial;
        [SerializeField] private Mesh quadMesh;

        [SerializeField] private Mesh phageCapsidMesh;
        [SerializeField] private Mesh phageSheathMesh;
        [SerializeField] private Mesh phageLegMesh;
        [SerializeField] private Mesh amoebaCoreMesh;
        [SerializeField] private Mesh amoebaPseudopodMesh;
        [SerializeField] private Mesh chaetSegmentMesh;
        [SerializeField] private Mesh chaetFinSegmentMesh;
        [SerializeField] private Mesh chaetJawMesh;
        [SerializeField] private Mesh hydraBodyMesh;
        [SerializeField] private Mesh flagellumMesh;
        [SerializeField] private Mesh sphereMesh;
        [SerializeField] private Mesh discMesh;
        [SerializeField] private Mesh leviathanBellMesh;
        [SerializeField] private Mesh leviathanFinMesh;
        [SerializeField] private Mesh eurypteridHeadMesh;
        [SerializeField] private Mesh eurypteridSegmentMesh;
        [SerializeField] private Mesh eurypteridPaddleMesh;
        [SerializeField] private Mesh detritusChunkMesh;

        [Header("Assets Era III (PBR Solido)")]
        [SerializeField] private Mesh scolopendraSegMesh;
        [SerializeField] private Mesh arachnidBodyMesh;
        [SerializeField] private Mesh arachnidLegMesh;
        [SerializeField] private Mesh stickyWebMesh;
        [SerializeField] private Mesh colossusBodyMesh;
        [SerializeField] private Mesh colossusHeadMesh;
        [SerializeField] private Mesh colossusLegMesh;
        [SerializeField] private Mesh colossusMantleMesh;
        [SerializeField] private Mesh colossusFernMesh;
        [SerializeField] private Mesh colossusTruffleMesh;
        [SerializeField] private Material solidPredatorMaterial;
        [SerializeField] private Material solidColossusMaterial;
        public bool HasOrganicDebrisTelegraphDebug => _debrisTelegraphTex != null;

        private Material _colossalTruffleMaterial;
        private Material _ashArachnidChitinMat;
        private Texture2D _debrisTelegraphTex;
        [SerializeField] private Material stickyWebMaterial;

        private readonly List<RegularPredator> _predators = new List<RegularPredator>(MaxRegularPool);
        private readonly List<LeviathanActor> _leviathans = new List<LeviathanActor>(MaxLeviathans);
        private readonly List<Orb> _orbs = new List<Orb>(30);
        private readonly List<DuelDebrisStrike> _duelDebris = new List<DuelDebrisStrike>(18);
        private readonly List<StickyWeb> _stickyWebs = new List<StickyWeb>(8);
        private readonly List<Vector4> _venomCloudBuffer = new List<Vector4>(4);
        private readonly List<Renderer> _showcaseHiddenRenderers = new List<Renderer>(64);
        private float _quakeTremorThrottleTimer;

        public void SetNearbyEnemiesHiddenForShowcase(Vector3 focusPos, float radius, bool hidden)
        {
            if (!hidden)
            {
                for (int i = 0; i < _showcaseHiddenRenderers.Count; i++)
                    if (_showcaseHiddenRenderers[i] != null) _showcaseHiddenRenderers[i].enabled = true;
                _showcaseHiddenRenderers.Clear();
                return;
            }
            Vector2 fXZ = new Vector2(focusPos.x, focusPos.z);
            float rSq = radius * radius;
            for (int i = 0; i < _predators.Count; i++)
            {
                RegularPredator p = _predators[i];
                if (p == null || p.state == PredState.Dead || p.root == null || !p.root.activeSelf) continue;
                Vector2 pXZ = new Vector2(p.tf.position.x, p.tf.position.z);
                if ((pXZ - fXZ).sqrMagnitude <= rSq)
                {
                    if (p.warnLine != null) p.warnLine.gameObject.SetActive(false);
                    var rends = p.root.GetComponentsInChildren<Renderer>(false);
                    for (int r = 0; r < rends.Length; r++)
                    {
                        if (rends[r] != null && rends[r].enabled)
                        {
                            rends[r].enabled = false;
                            _showcaseHiddenRenderers.Add(rends[r]);
                        }
                    }
                }
            }
            for (int i = 0; i < _leviathans.Count; i++)
            {
                LeviathanActor act = _leviathans[i];
                if (act == null || !act.active || act.root == null) continue;
                Vector2 lXZ = new Vector2(act.tf.position.x, act.tf.position.z);
                if ((lXZ - fXZ).sqrMagnitude <= (radius + 6.5f) * (radius + 6.5f))
                {
                    var rends = act.root.GetComponentsInChildren<Renderer>(false);
                    for (int r = 0; r < rends.Length; r++)
                    {
                        if (rends[r] != null && rends[r].enabled)
                        {
                            rends[r].enabled = false;
                            _showcaseHiddenRenderers.Add(rends[r]);
                        }
                    }
                }
            }
        }
        private ParticleSystem _wakeParticles;
        private PlayerOrganismController _subscribedPlayer;

        private Transform _root;
        private Material _orbMaterial;
        private Material _era3SoftShadowMat;
        private Texture2D _era3SoftShadowTex;
        private Mesh _era3SoftShadowQuadMesh;
        private ScaleConfig _cfg;
        private int _scaleIndex = 1;
        private bool _initialized;
        private bool _leviathanNotifiedThisEra;
        private int _targetActiveFromTimer = 2;
        private RegularPredator _tutorialPhage;

        public bool AutoSpawnsPaused { get; private set; }
        public bool TutorialHarmlessMode { get; private set; }
        public event Action TutorialPhageTouchedPlayer;

        // Duelo territorial 3D de Leviatanes
        private const float DuelAutoWaitAfterTwoAlive = 60f;
        private const float DuelEvalInterval = 40f;
        private const float DuelAutoProbability = 0.45f;
        private const float DuelOrbitDuration = 8.0f;
        private const float DuelDeathDuration = 8.0f;
        private const float DuelCorpseDuration = 28.0f;

        private LeviathanDuelPhase _duelPhase = LeviathanDuelPhase.None;
        private float _duelPhaseTimer;
        private float _bothLeviathansAliveSeconds;
        private float _duelEvalTimer = DuelEvalInterval;
        private Vector3 _duelCenter;
        private float _duelOrbitAngle;
        private int _duelVictorIdx = -1;
        private int _duelLoserIdx = -1;
        private int _duelTurnIndex;
        private int _duelTotalExchanges = 9;
        private float _duelSubTimer;
        private int _duelSubStage;
        private float _duelLoserIntegrity = 1f;
        private float _duelBioArcTimer;
        private bool _duelSecondLootSpawned;
        private Vector3 _duelStrikeStart;
        private Vector3 _duelStrikeTarget;
        private Vector3 _duelRecoilDir;
        private float _duelDebrisSpawnTimer;
        private float _duelAreaSkillCooldown;
        private readonly LineRenderer[] _duelBioArcs = new LineRenderer[4];
        private Material _duelArcMat;

        public float EraElapsedSeconds { get; private set; }
        public int TotalDevoured { get; private set; }
        public int TotalLeviathansDefeated { get; private set; }
        public int Era3ColossiDefeated { get; private set; }
        public int Era3PredatorsSlain { get; private set; }
        public int TotalHitsTaken { get; private set; }
        public float LastTechRadDamageDealtDebug { get; private set; }
        public event Action<int> Era3ColossusDefeated;
        public event Action<int> Era3PredatorSlain;
        public int TotalSanctuaryRepelsDebug { get; private set; }
        public bool IsColossusFearImmuneDebug => true;
        public int ActiveBleedingEnemyCountDebug
        {
            get
            {
                int c = 0;
                for (int i = 0; i < _predators.Count; i++)
                    if (_predators[i].state != PredState.Dead && _predators[i].root.activeSelf && _predators[i].bleedTimer > 0f) c++;
                for (int i = 0; i < _leviathans.Count; i++)
                    if (_leviathans[i].active && !_leviathans[i].isDyingCollapse && _leviathans[i].bleedTimer > 0f) c++;
                return c;
            }
        }
        public int ActiveTerrifiedPredatorCountDebug
        {
            get
            {
                int c = 0;
                for (int i = 0; i < _predators.Count; i++)
                    if (_predators[i].state != PredState.Dead && _predators[i].root.activeSelf && _predators[i].electrolyticFearTimer > 0f) c++;
                return c;
            }
        }

        private static float GetTechRadDamageMultiplier() => EconomyManager.Instance != null ? EconomyManager.Instance.TechRadAmpMultiplier : 1.0f;
        public int TotalColossusQuakesDebug { get; private set; }
        public int TotalQuakeRocksLaunchedDebug { get; private set; }
        public int TotalColossalTrufflesCollectedDebug { get; private set; }
        public int TotalVenomTicksHitDebug { get; private set; }
        public int TotalSporeBurstsTriggeredDebug { get; private set; }
        public int TotalQuakeSlamsTriggeredDebug { get; private set; }
        public int TotalArcDischargesTriggeredDebug { get; private set; }
        public float CurrentAscensionPressureMultiplierDebug => EconomyManager.Instance != null ? EconomyManager.Instance.AscensionPressureMultiplier : 1.0f;

        private int _sporeBurstDepth;
        private sealed class VoltaicArcVfx
        {
            public LineRenderer lr;
            public float remaining;
        }
        private readonly List<VoltaicArcVfx> _voltaicArcs = new List<VoltaicArcVfx>(4);
        private Material _voltaicArcMat;
        private sealed class QuakeSlamRingVfx
        {
            public GameObject go;
            public Material mat;
            public float elapsed;
            public float duration;
            public float targetRadius;
            public bool active;
        }
        private readonly List<QuakeSlamRingVfx> _quakeSlamRings = new List<QuakeSlamRingVfx>(2);
        public int ActiveVoltaicArcCountDebug
        {
            get
            {
                int c = 0;
                for (int i = 0; i < _voltaicArcs.Count; i++)
                    if (_voltaicArcs[i].lr != null && _voltaicArcs[i].lr.gameObject.activeSelf) c++;
                return c;
            }
        }
        private ParticleSystem _colossusClashBurstPs;
        private Material _colossusClashMat;
        private Texture2D _colossusClashTex;
        private Mesh _quakeRingMesh;
        private double _orbPopupFractionBuffer;
        public int TotalColossusClashBurstsDebug { get; private set; }
        public int ColossusClashMaxParticlesDebug => _colossusClashBurstPs != null ? _colossusClashBurstPs.main.maxParticles : 0;

        public Vector3 LastDuelDebrisOriginDebug { get; private set; }
        public float LastEra3SteeringDeflectionDegDebug { get; private set; }

        public float GetFirstActiveLeviathanScaleDebug()
        {
            for (int i = 0; i < _leviathans.Count; i++)
            {
                if (_leviathans[i].active && _leviathans[i].tf != null)
                    return _leviathans[i].tf.localScale.x;
            }
            return 0f;
        }

        public Transform GetFirstActiveLeviathanTransformDebug()
        {
            for (int i = 0; i < _leviathans.Count; i++)
            {
                if (_leviathans[i].active && _leviathans[i].tf != null)
                    return _leviathans[i].tf;
            }
            return null;
        }

        public bool IsScolopendraPbrActiveDebug
        {
            get
            {
                for (int i = 0; i < _predators.Count; i++)
                    if (_predators[i].state != PredState.Dead && _predators[i].species == RegularSpecies.Scolopendra && _predators[i].scolopendraIsPbr)
                        return true;
                return false;
            }
        }

        public bool IsAshArachnidPbrActiveDebug
        {
            get
            {
                for (int i = 0; i < _predators.Count; i++)
                    if (_predators[i].state != PredState.Dead && _predators[i].species == RegularSpecies.AshArachnid && _predators[i].arachnidIsPbr)
                        return true;
                return false;
            }
        }

        public bool IsMossColossusPbrActiveDebug
        {
            get
            {
                for (int i = 0; i < _leviathans.Count; i++)
                    if (_leviathans[i].active && _leviathans[i].profile != null && _leviathans[i].profile.isColossusQuadruped && _leviathans[i].colossusIsPbr)
                        return true;
                return false;
            }
        }

        public bool TryGetFirstActiveColossusMetricsDebug(
            out float baseScale,
            out float footGroundError,
            out int activeTruffles,
            out float truffleMinY,
            out float colossusWorldTopY,
            out bool hpBarVisible,
            out float hpBarY,
            out ProceduralRigLocomotion loco)
        {
            baseScale = 0f;
            footGroundError = 99f;
            activeTruffles = 0;
            truffleMinY = 0f;
            colossusWorldTopY = 0f;
            hpBarVisible = false;
            hpBarY = 0f;
            loco = null;

            for (int i = 0; i < _leviathans.Count; i++)
            {
                LeviathanActor act = _leviathans[i];
                if (!act.active || act.profile == null || !act.profile.isColossusQuadruped) continue;

                baseScale = act.tf.localScale.x;
                loco = act.colossusLocomotion;
                float gY = GroundYAt(act.tf.position);
                float minFootY = act.tf.position.y;
                if (act.colossusPbrRenderers.Count > 0 && act.colossusPbrRenderers[0] is SkinnedMeshRenderer smr && smr.sharedMesh != null)
                {
                    Mesh baked = new Mesh();
                    smr.BakeMesh(baked, false);
                    Vector3[] verts = baked.vertices;
                    Matrix4x4 trs = Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
                    minFootY = float.MaxValue;
                    colossusWorldTopY = float.MinValue;
                    for (int v = 0; v < verts.Length; v++)
                    {
                        float wy = trs.MultiplyPoint3x4(verts[v]).y;
                        if (wy < minFootY) minFootY = wy;
                        if (wy > colossusWorldTopY) colossusWorldTopY = wy;
                    }
                    DestroyImmediate(baked);
                }
                else if (act.colossusPbrRenderers.Count > 0 && act.colossusPbrRenderers[0] != null)
                {
                    Bounds wb = act.colossusPbrRenderers[0].bounds;
                    minFootY = wb.min.y;
                    colossusWorldTopY = wb.max.y;
                }
                else
                {
                    colossusWorldTopY = act.tf.position.y + act.colossusTopLocalY * baseScale;
                }
                footGroundError = Mathf.Abs(minFootY - gY);

                truffleMinY = float.MaxValue;
                for (int tr = 0; tr < act.colossusTruffles.Length; tr++)
                {
                    if (act.colossusTruffles[tr] != null && act.colossusTruffles[tr].gameObject.activeSelf)
                    {
                        activeTruffles++;
                        if (act.colossusTruffles[tr].position.y < truffleMinY)
                            truffleMinY = act.colossusTruffles[tr].position.y;
                    }
                }
                if (activeTruffles == 0) truffleMinY = 0f;

                hpBarVisible = act.hpBarRoot != null && act.hpBarRoot.activeSelf;
                hpBarY = act.hpBarRoot != null ? act.hpBarRoot.transform.position.y : 0f;
                return true;
            }
            return false;
        }

        private float GetLeviathanGroundOffset(LeviathanActor act)
        {
            if (act == null || act.profile == null || !act.profile.isColossusQuadruped)
                return 0.58f;
            if (act.colossusIsPbr)
                return 0f;
            if (colossusLegMesh != null)
            {
                float localFootMinY = 1.16f + colossusLegMesh.bounds.min.y;
                if (localFootMinY < -0.01f)
                    return Mathf.Clamp(-localFootMinY * act.profile.baseScale, 0.05f, 3.2f);
            }
            return 0.58f * 1.25f;
        }
        public bool AnyVoronoiActiveInEra3Debug
        {
            get
            {
                if (_scaleIndex < 3) return false;
                for (int i = 0; i < _leviathans.Count; i++)
                {
                    if (_leviathans[i].areaFieldGo != null && _leviathans[i].areaFieldGo.activeSelf)
                        return true;
                }
                return false;
            }
        }
        public bool CurrentEraLeviathanHasHeavyFootsteps
        {
            get
            {
                LeviathanProfile lp = GetProfileForScale(_scaleIndex);
                return lp != null && lp.hasHeavyFootsteps;
            }
        }
        public int TotalHeavyFootstepsDebug { get; private set; }
        public float LastFootstepQuakeIntensityDebug { get; private set; }
        public int ActiveStickyWebCount
        {
            get
            {
                int c = 0;
                for (int i = 0; i < _stickyWebs.Count; i++)
                    if (_stickyWebs[i].active) c++;
                return c;
            }
        }
        public bool IsLeviathanDamageableNow
        {
            get
            {
                EconomyManager eco = EconomyManager.Instance;
                if (_scaleIndex < 2 || eco == null || eco.CurrentTaxonomicStage < 2)
                    return false;
                if (PlayerOrganismController.IsSymbioticPacifistNow(eco, _scaleIndex))
                    return false;
                if (_scaleIndex == 2)
                    return PlayerOrganismController.ResolveEra2SpacePathway(eco) == EvolutionBranch.Seismic;
                return true;
            }
        }

        public float GetFirstActiveLeviathanFadeDebug()
        {
            for (int i = 0; i < _leviathans.Count; i++)
                if (_leviathans[i].active) return _leviathans[i].proximityFade;
            return 0f;
        }

        public float GetFirstActiveLeviathanSpeedDebug()
        {
            for (int i = 0; i < _leviathans.Count; i++)
                if (_leviathans[i].active) return _leviathans[i].lastEffectiveSpeed;
            return 0f;
        }

        public float GetFirstActiveLeviathanCruiseSpeedDebug()
        {
            for (int i = 0; i < _leviathans.Count; i++)
                if (_leviathans[i].active && _leviathans[i].profile != null) return _leviathans[i].profile.cruiseSpeed;
            return 0f;
        }

        public bool IsPredatorKeepAggressiveDebug(int idx)
        {
            if (idx < 0 || idx >= _predators.Count) return false;
            return _predators[idx].keepAggressiveWhileVulnerable;
        }

        public bool TryGetFirstActiveRegularPredatorStateDebug(out Vector3 pos, out float vulnerableTimer, out float stunTimer, out bool keepAggressive)
        {
            for (int i = 0; i < _predators.Count; i++)
            {
                RegularPredator p = _predators[i];
                if (p.state != PredState.Dead && p.root != null && p.root.activeSelf)
                {
                    pos = p.tf.position;
                    vulnerableTimer = p.vulnerableTimer;
                    stunTimer = p.stunTimer;
                    keepAggressive = p.keepAggressiveWhileVulnerable;
                    return true;
                }
            }
            pos = Vector3.zero; vulnerableTimer = 0f; stunTimer = 0f; keepAggressive = false;
            return false;
        }

        public bool TryMoveFirstActiveRegularPredatorDebug(Vector3 pos)
        {
            for (int i = 0; i < _predators.Count; i++)
            {
                RegularPredator p = _predators[i];
                if (p.state != PredState.Dead && p.root != null && p.root.activeSelf)
                {
                    p.tf.position = pos;
                    p.vulnerableTimer = 0f;
                    p.keepAggressiveWhileVulnerable = false;
                    p.stunTimer = 0f;
                    p.state = PredState.Patrol;
                    return true;
                }
            }
            return false;
        }
        public bool CanDevourRegularPredatorsNow =>
            EconomyManager.Instance != null &&
            EconomyManager.Instance.CurrentTaxonomicStage >= (_scaleIndex <= 2 ? 2 : 3);
        public LeviathanDuelPhase CurrentDuelPhase => _duelPhase;
        public bool IsLeviathanDuelActive => _duelPhase == LeviathanDuelPhase.Converging
            || _duelPhase == LeviathanDuelPhase.ApproachAndOrbit
            || _duelPhase == LeviathanDuelPhase.CombatExchange
            || _duelPhase == LeviathanDuelPhase.DeathSequence;
        public bool IsLeviathanCorpseActive => _duelPhase == LeviathanDuelPhase.CorpseDissolve;
        public int ActiveDuelDebrisCount
        {
            get
            {
                int c = 0;
                for (int i = 0; i < _duelDebris.Count; i++)
                    if (_duelDebris[i].active) c++;
                return c;
            }
        }
        public Vector3 DuelCenterWorldPos => _duelPhase == LeviathanDuelPhase.CorpseDissolve && _duelLoserIdx >= 0 && _duelLoserIdx < _leviathans.Count && _leviathans[_duelLoserIdx].tf != null
            ? _leviathans[_duelLoserIdx].tf.position
            : _duelCenter;
        public string DuelBannerText
        {
            get
            {
                return _duelPhase switch
                {
                    LeviathanDuelPhase.Converging => Primordia.Core.LocalizationManager.Get("duel.banner.converging"),
                    LeviathanDuelPhase.ApproachAndOrbit => Primordia.Core.LocalizationManager.Get("duel.banner.orbit"),
                    LeviathanDuelPhase.CombatExchange => Primordia.Core.LocalizationManager.Get("duel.banner.combat"),
                    LeviathanDuelPhase.DeathSequence => Primordia.Core.LocalizationManager.Get("duel.banner.death"),
                    LeviathanDuelPhase.CorpseDissolve => Primordia.Core.LocalizationManager.Format("duel.banner.corpse", Mathf.CeilToInt(Mathf.Max(0f, _duelPhaseTimer))),
                    _ => string.Empty
                };
            }
        }

        private static string GetLocalizedLeviathanName(LeviathanActor act)
        {
            if (act?.profile == null)
                return Primordia.Core.LocalizationManager.Get("leviathan.1.name");
            int s = Mathf.Clamp(act.profile.forScaleIndex, 1, 3);
            return Primordia.Core.LocalizationManager.GetOrFallback($"leviathan.{s}.name", act.profile.displayName);
        }

        public int ActivePredatorCount
        {
            get
            {
                int c = 0;
                for (int i = 0; i < _predators.Count; i++)
                    if (_predators[i].state != PredState.Dead && _predators[i].root.activeSelf) c++;
                return c;
            }
        }

        public int ActiveLeviathanCount
        {
            get
            {
                int c = 0;
                for (int i = 0; i < _leviathans.Count; i++)
                    if (_leviathans[i].active) c++;
                return c;
            }
        }

        public int ActiveOrbCount
        {
            get
            {
                int c = 0;
                for (int i = 0; i < _orbs.Count; i++) if (_orbs[i].active) c++;
                return c;
            }
        }

        public void RestoreTotalDevoured(int count)
        {
            TotalDevoured = Mathf.Max(0, count);
        }

        public void RestoreRunStats(int devoured, int leviathansDefeated, int era3ColossiDefeated = 0, int era3PredatorsSlain = 0)
        {
            TotalDevoured = Mathf.Max(0, devoured);
            TotalLeviathansDefeated = Mathf.Max(0, leviathansDefeated);
            Era3ColossiDefeated = Mathf.Max(0, era3ColossiDefeated);
            Era3PredatorsSlain = Mathf.Max(0, era3PredatorsSlain);
        }

        public void ResetRunStats()
        {
            TotalDevoured = 0;
            TotalLeviathansDefeated = 0;
            Era3ColossiDefeated = 0;
            Era3PredatorsSlain = 0;
            TotalHitsTaken = 0;
            _orbPopupFractionBuffer = 0.0;
            ResetLeviathanDuelState();
        }

        public void SetTutorialIsolation(bool paused, bool clearActive = false)
        {
            AutoSpawnsPaused = paused;
            if (!paused)
            {
                TutorialHarmlessMode = false;
                _tutorialPhage = null;
            }
            if (!clearActive) return;

            EnsureInitialized();
            EraElapsedSeconds = 0f;
            _targetActiveFromTimer = 2;
            _tutorialPhage = null;
            TutorialHarmlessMode = false;
            ResetLeviathanDuelState();

            for (int i = 0; i < _orbs.Count; i++)
                DeactivateOrb(_orbs[i]);
            for (int i = 0; i < _stickyWebs.Count; i++)
            {
                _stickyWebs[i].active = false;
                if (_stickyWebs[i].go != null) _stickyWebs[i].go.SetActive(false);
            }
            for (int i = 0; i < _leviathans.Count; i++)
            {
                _leviathans[i].active = false;
                _leviathans[i].respawnTimer = 0f;
                if (_leviathans[i].root != null) _leviathans[i].root.SetActive(false);
                if (_leviathans[i].areaFieldGo != null) _leviathans[i].areaFieldGo.SetActive(false);
                if (_leviathans[i].quakeCrackTf != null) _leviathans[i].quakeCrackTf.gameObject.SetActive(false);
                if (_leviathans[i].hpBarRoot != null) _leviathans[i].hpBarRoot.SetActive(false);
            }
            for (int i = 0; i < _predators.Count; i++)
            {
                RegularPredator rp = _predators[i];
                rp.state = PredState.Dead;
                rp.timer = float.MaxValue;
                if (rp.warnLine != null) rp.warnLine.gameObject.SetActive(false);
                if (rp.root != null) rp.root.SetActive(false);
            }
        }

        public Transform SpawnTutorialPhage(Vector3 playerPos, float distance = 6.2f)
        {
            EnsureInitialized();
            if (_cfg == null && ScaleSpaceManager.Instance != null && ScaleSpaceManager.Instance.ActiveRig != null)
                ConfigureForScale(1, ScaleSpaceManager.Instance.ActiveRig.Config);

            SetTutorialIsolation(true, clearActive: true);
            if (_predators.Count == 0) return null;

            TutorialHarmlessMode = true;
            RegularPredator rp = _predators[0];
            AssignSpeciesRig(rp, 0);

            Vector2 away = new Vector2(-playerPos.x, -playerPos.z);
            Vector2 dir2 = away.sqrMagnitude > 0.25f ? away.normalized : new Vector2(0.86f, 0.51f).normalized;
            Vector3 spawnPos = new Vector3(playerPos.x + dir2.x * distance, PlaneY, playerPos.z + dir2.y * distance);
            Vector2 xz = new Vector2(spawnPos.x, spawnPos.z);
            if (xz.magnitude > 9.0f)
            {
                xz = xz.normalized * 9.0f;
                spawnPos.x = xz.x;
                spawnPos.z = xz.y;
            }

            rp.state = PredState.Patrol;
            rp.timer = 0f;
            rp.attackCooldown = 0.75f;
            rp.vulnerableTimer = 0f;
            rp.stunTimer = 0f;
            rp.wakeTimer = 0f;
            rp.velocity = Vector3.zero;
            rp.vortexPull = Vector3.zero;
            rp.patrolTarget = playerPos;
            rp.tf.position = spawnPos;
            rp.tf.localScale = Vector3.one * PredatorScale;
            rp.root.SetActive(true);
            ApplyPredatorVisual(rp, 0f);
            _tutorialPhage = rp;
            return rp.tf;
        }

        public void ClearTutorialPhage()
        {
            if (_tutorialPhage != null)
            {
                _tutorialPhage.state = PredState.Dead;
                _tutorialPhage.timer = float.MaxValue;
                if (_tutorialPhage.warnLine != null) _tutorialPhage.warnLine.gameObject.SetActive(false);
                if (_tutorialPhage.root != null) _tutorialPhage.root.SetActive(false);
                _tutorialPhage = null;
            }
            TutorialHarmlessMode = false;
        }

        public void ResumeNormalSpawnsAfterTutorial()
        {
            ClearTutorialPhage();
            AutoSpawnsPaused = false;
            EraElapsedSeconds = 0f;
            _targetActiveFromTimer = 2;

            int eraMax = MaxPredatorsForScale;
            for (int i = 0; i < _targetActiveFromTimer && i < eraMax && i < _predators.Count; i++)
            {
                if (_predators[i].state == PredState.Dead)
                {
                    AssignSpeciesRig(_predators[i], i);
                    SpawnPredator(_predators[i], RandomPointInHuntBand());
                }
            }
        }

        private void ResetLeviathanDuelState()
        {
            _duelPhase = LeviathanDuelPhase.None;
            _duelPhaseTimer = 0f;
            _bothLeviathansAliveSeconds = 0f;
            _duelEvalTimer = DuelEvalInterval;
            _duelVictorIdx = -1;
            _duelLoserIdx = -1;
            _duelTurnIndex = 0;
            _duelSubTimer = 0f;
            _duelSubStage = 0;
            _duelLoserIntegrity = 1f;
            _duelBioArcTimer = 0f;
            _duelSecondLootSpawned = false;
            _duelDebrisSpawnTimer = 2.0f;
            HideDuelBioArcs();
            HideAllDuelDebris();
            for (int i = 0; i < _leviathans.Count; i++)
            {
                LeviathanActor act = _leviathans[i];
                if (act != null && act.active && !act.isDyingCollapse && act.currentHp > 0f)
                    ResetLeviathanVisualPose(act);
            }
        }

        private void HideAllDuelDebris()
        {
            for (int i = 0; i < _duelDebris.Count; i++)
            {
                _duelDebris[i].active = false;
                if (_duelDebris[i].root != null)
                    _duelDebris[i].root.SetActive(false);
            }
        }

        public bool IsLeviathanProvokedDebug(int idx = 0)
        {
            if (idx < 0 || idx >= _leviathans.Count) return false;
            return _leviathans[idx].active && _leviathans[idx].isProvokedByPlayer;
        }

        public void ReleaseLeviathanAggroNearCenter()
        {
            for (int i = 0; i < _leviathans.Count; i++)
            {
                LeviathanActor act = _leviathans[i];
                act.isProvokedByPlayer = false;
                act.telegraphTimer = 0f;
                act.lungeTimer = 0f;
                act.attackCooldown = UnityEngine.Random.Range(5.5f, 7.0f);
                if (!act.active || act.tf == null) continue;
                Vector2 xz = new Vector2(act.tf.position.x, act.tf.position.z);
                if (_scaleIndex >= 2 && xz.magnitude < SanctuaryRadius + 16.0f)
                {
                    Vector2 outDir = xz.sqrMagnitude > 0.01f ? xz.normalized : new Vector2(Mathf.Cos(i * 2.1f), Mathf.Sin(i * 2.1f));
                    act.retreatDir = new Vector3(outDir.x, 0f, outDir.y);
                    act.calmRetreatTimer = 6.0f;
                }
            }
        }

        private static void ResetLeviathanVisualPose(LeviathanActor act)
        {
            if (act == null) return;
            act.rollDeg = 0f;
            act.pitchDeg = 0f;
            act.smoothedPitchDeg = 0f;
            act.smoothedRollDeg = 0f;
            act.quakeImpactTimer = 0f;
            act.quakeRecoverTimer = 0f;
            act.quakeLiftY = 0f;
            act.quakePitchOffset = 0f;
            act.quakeSquashY = 1f;
            act.currentVelocityXZ = Vector3.zero;
            act.currentForwardSpeed = 0f;
            act.venomSlowTimer = 0f;
            act.lastActualSpeedXZ = 0f;
            act.lastTurnBias = 0f;
            act.animRateMult = 1f;
            act.spineArchAmp = 0f;
            act.corpseDecay01 = 0f;
            if (act.medusaRig != null) act.medusaRig.transform.localRotation = Quaternion.identity;
            if (act.arthropodRig != null) act.arthropodRig.transform.localRotation = Quaternion.identity;
            if (act.colossusRig != null)
            {
                act.colossusRig.transform.localRotation = Quaternion.identity;
                act.colossusRig.transform.localScale = Vector3.one;
            }
            act.colossusLocomotion?.ResetGaitState();
            if (act.profile != null && act.tf != null) act.tf.localScale = Vector3.one * act.profile.baseScale;
        }

        public bool TriggerColossusSweepDebug()
        {
            for (int i = 0; i < _leviathans.Count; i++)
            {
                LeviathanActor act = _leviathans[i];
                if (act.active && act.profile != null && act.profile.isColossusQuadruped && act.colossusLocomotion != null)
                {
                    act.colossusLocomotion.TriggerLeviathanSweep(1f);
                    return true;
                }
            }
            return false;
        }

        public bool TriggerColossusDeathDebug()
        {
            for (int i = 0; i < _leviathans.Count; i++)
            {
                LeviathanActor act = _leviathans[i];
                if (act.active && act.profile != null && act.profile.isColossusQuadruped)
                {
                    act.damagedByPlayer = true;
                    DefeatLeviathan(act);
                    return true;
                }
            }
            return false;
        }

        public bool TryGetFirstActiveColossusForwardSlipDebug(out float slipDeg, out float speedXZ)
        {
            for (int i = 0; i < _leviathans.Count; i++)
            {
                LeviathanActor act = _leviathans[i];
                if (!act.active || act.profile == null || !act.profile.isColossusQuadruped) continue;
                Vector3 fwd = new Vector3(act.tf.forward.x, 0f, act.tf.forward.z);
                Vector3 vel = new Vector3(act.currentVelocityXZ.x, 0f, act.currentVelocityXZ.z);
                speedXZ = vel.magnitude;
                slipDeg = (fwd.sqrMagnitude > 0.0001f && vel.sqrMagnitude > 0.0001f) ? Vector3.Angle(fwd, vel) : 0f;
                return true;
            }
            slipDeg = 0f;
            speedXZ = 0f;
            return false;
        }

        public bool TryGetFirstActiveCentipedeSteeringDebug(
            out Transform tf,
            out ProceduralRigLocomotion loco,
            out float slipDeg,
            out int avoidSign,
            out float forwardSpeed)
        {
            for (int i = 0; i < _predators.Count; i++)
            {
                RegularPredator p = _predators[i];
                if (p.state != PredState.Dead && !p.isDyingCollapse && p.root != null && p.root.activeSelf && p.species == RegularSpecies.Scolopendra)
                {
                    tf = p.tf;
                    loco = p.scolopendraLocomotion;
                    Vector3 fwd = new Vector3(p.tf.forward.x, 0f, p.tf.forward.z);
                    Vector3 vel = new Vector3(p.velocity.x, 0f, p.velocity.z);
                    slipDeg = (fwd.sqrMagnitude > 0.0001f && vel.sqrMagnitude > 0.0001f) ? Vector3.Angle(fwd, vel) : 0f;
                    avoidSign = p.steerAvoidSign;
                    forwardSpeed = p.actualForwardSpeedXZ;
                    return true;
                }
            }
            tf = null;
            loco = null;
            slipDeg = 0f;
            avoidSign = 0;
            forwardSpeed = 0f;
            return false;
        }

        public bool TryGetFirstActiveColossusPoseDebug(
            out float pitchDeg,
            out float rollDeg,
            out float boundsMinY,
            out float groundY,
            out bool isQuaking)
        {
            for (int i = 0; i < _leviathans.Count; i++)
            {
                LeviathanActor act = _leviathans[i];
                if (!act.active || act.profile == null || !act.profile.isColossusQuadruped) continue;
                pitchDeg = act.smoothedPitchDeg;
                rollDeg = act.smoothedRollDeg;
                groundY = GroundYAt(act.tf.position);
                isQuaking = act.areaChargeTimer > 0f || act.quakeImpactTimer > 0f || act.quakeRecoverTimer > 0f;
                boundsMinY = act.tf.position.y;
                if (act.colossusPbrRenderers.Count > 0 && act.colossusPbrRenderers[0] is SkinnedMeshRenderer smr && smr.sharedMesh != null)
                {
                    Mesh baked = new Mesh();
                    smr.BakeMesh(baked, true);
                    Vector3[] verts = baked.vertices;
                    if (verts != null && verts.Length > 0)
                    {
                        Matrix4x4 trs = Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
                        float minVertY = float.MaxValue;
                        for (int v = 0; v < verts.Length; v++)
                        {
                            float wy = trs.MultiplyPoint3x4(verts[v]).y;
                            if (wy < minVertY) minVertY = wy;
                        }
                        boundsMinY = minVertY;
                    }
                    DestroyImmediate(baked);
                }
                else if (act.colossusPbrRenderers.Count > 0 && act.colossusPbrRenderers[0] != null)
                {
                    Bounds wb = act.colossusPbrRenderers[0].bounds;
                    for (int r = 1; r < act.colossusPbrRenderers.Count; r++)
                        if (act.colossusPbrRenderers[r] != null) wb.Encapsulate(act.colossusPbrRenderers[r].bounds);
                    boundsMinY = wb.min.y;
                }
                return true;
            }
            pitchDeg = 0f;
            rollDeg = 0f;
            boundsMinY = 0f;
            groundY = 0f;
            isQuaking = false;
            return false;
        }

        public bool TryGetFirstActiveScolopendraDebug(out Transform tf, out ProceduralRigLocomotion loco, out Vector3 velocity)
        {
            for (int i = 0; i < _predators.Count; i++)
            {
                RegularPredator p = _predators[i];
                if (p.state != PredState.Dead && p.root != null && p.root.activeSelf && p.species == RegularSpecies.Scolopendra)
                {
                    tf = p.tf;
                    loco = p.scolopendraLocomotion;
                    velocity = p.velocity;
                    return true;
                }
            }
            tf = null;
            loco = null;
            velocity = Vector3.zero;
            return false;
        }

        public Vector3 EvaluateEra3ObstacleSteeringDebug(Vector3 pos, Vector3 desiredDir, float agentRadius = 0.72f, float lookAhead = 4.2f)
        {
            int dummySign = 0;
            float dummyLock = 0f;
            return ComputeEra3ObstacleAvoidanceSteering(pos, desiredDir, agentRadius, lookAhead, 1f, avoidVenom: false, ref dummySign, ref dummyLock, 0.02f);
        }

        private void HideDuelBioArcs()
        {
            for (int i = 0; i < _duelBioArcs.Length; i++)
                if (_duelBioArcs[i] != null && _duelBioArcs[i].gameObject.activeSelf)
                    _duelBioArcs[i].gameObject.SetActive(false);
        }

        public float GetLeviathanRaceSpeedMultiplierDebug(int idx = 0)
        {
            if (idx < 0 || idx >= _leviathans.Count) return 1.0f;
            return _leviathans[idx].lastSpeedMultiplier;
        }

        public float GetLeviathanHpNormalizedDebug(int idx = 0)
        {
            if (idx < 0 || idx >= _leviathans.Count) return 1.0f;
            LeviathanActor a = _leviathans[idx];
            if (a.maxHp <= 0.01f) return 1.0f;
            return Mathf.Clamp01(a.currentHp / a.maxHp);
        }

        public event Action<string, Vector3, Color> PopupRequested;
        public event Action<string, string> PredatorDiscovered;
        public event Action<string, Color> ToastRequested;
        public event Action<string, string> LeviathanEntered;
        public event Action<string, string> LeviathanDuelAnnouncement;

        private static readonly List<Vector3> _sharedAllyBuffer = new List<Vector3>(16);

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            if (_subscribedPlayer != null)
            {
                _subscribedPlayer.PlayerRespawnedAtCenter -= ReleaseLeviathanAggroNearCenter;
                _subscribedPlayer = null;
            }
            if (_era3SoftShadowMat != null) Destroy(_era3SoftShadowMat);
            if (_era3SoftShadowTex != null) Destroy(_era3SoftShadowTex);
            if (_era3SoftShadowQuadMesh != null) Destroy(_era3SoftShadowQuadMesh);
            if (_colossalTruffleMaterial != null) Destroy(_colossalTruffleMaterial);
            if (_ashArachnidChitinMat != null) Destroy(_ashArachnidChitinMat);
            if (_debrisTelegraphTex != null) Destroy(_debrisTelegraphTex);
            if (_colossusClashMat != null) Destroy(_colossusClashMat);
            if (_colossusClashTex != null) Destroy(_colossusClashTex);
            if (Instance == this)
                Instance = null;
        }

        private void EnsurePlayerEventSubscription()
        {
            PlayerOrganismController p = PlayerOrganismController.Instance;
            if (p == _subscribedPlayer) return;
            if (_subscribedPlayer != null)
                _subscribedPlayer.PlayerRespawnedAtCenter -= ReleaseLeviathanAggroNearCenter;
            _subscribedPlayer = p;
            if (_subscribedPlayer != null)
                _subscribedPlayer.PlayerRespawnedAtCenter += ReleaseLeviathanAggroNearCenter;
        }

        public void InitializeAssets(Mesh phageMesh, Mesh chaetMesh, Material predMat)
        {
            bacteriophageMesh = phageMesh;
            chaetognathMesh = chaetMesh;
            predatorMaterial = predMat;
        }

        public void InitializeExtendedAssets(
            Mesh phageCap, Mesh phageSh, Mesh phageLg,
            Mesh amoebaC, Mesh amoebaP,
            Mesh chaetS, Mesh chaetFinS, Mesh chaetJ,
            Mesh hydraB, Mesh flagM, Mesh sphM, Mesh dscM,
            Mesh levBell, Mesh levFin,
            Mesh euryHead, Mesh eurySeg, Mesh euryPad,
            Material predMat, Material amoMat, Material levMat, Material shadMat,
            Material levAreaMat = null,
            Material wakeMat = null,
            Material orbMat = null,
            Material tendrilMat = null,
            Mesh qMesh = null,
            Mesh debrisChunkM = null)
        {
            phageCapsidMesh = phageCap;
            phageSheathMesh = phageSh;
            phageLegMesh = phageLg;
            amoebaCoreMesh = amoebaC;
            amoebaPseudopodMesh = amoebaP;
            chaetSegmentMesh = chaetS;
            chaetFinSegmentMesh = chaetFinS;
            chaetJawMesh = chaetJ;
            hydraBodyMesh = hydraB;
            flagellumMesh = flagM;
            sphereMesh = sphM;
            discMesh = dscM;
            leviathanBellMesh = levBell;
            leviathanFinMesh = levFin;
            eurypteridHeadMesh = euryHead;
            eurypteridSegmentMesh = eurySeg;
            eurypteridPaddleMesh = euryPad;
            predatorMaterial = predMat;
            amoebaMaterial = amoMat;
            leviathanMaterial = levMat;
            shadowMaterial = shadMat;
            if (levAreaMat != null) leviathanAreaMaterial = levAreaMat;
            if (wakeMat != null) wakeParticleMaterial = wakeMat;
            if (orbMat != null) orbMaterial = orbMat;
            if (tendrilMat != null) tendrilMaterial = tendrilMat;
            if (qMesh != null) quadMesh = qMesh;
            if (debrisChunkM != null) detritusChunkMesh = debrisChunkM;
        }

        public void InitializeEra3Assets(
            Mesh scolSegM,
            Mesh arachBodyM,
            Mesh arachLegM,
            Mesh webM,
            Mesh colBodyM,
            Mesh colHeadM,
            Mesh colLegM,
            Mesh colFernM,
            Material solidPredMat,
            Material solidColMat,
            Material webMat,
            Mesh colMantleM = null,
            Mesh colTruffleM = null)
        {
            scolopendraSegMesh = scolSegM;
            arachnidBodyMesh = arachBodyM;
            arachnidLegMesh = arachLegM;
            stickyWebMesh = webM;
            colossusBodyMesh = colBodyM;
            colossusHeadMesh = colHeadM;
            colossusLegMesh = colLegM;
            if (colMantleM != null) colossusMantleMesh = colMantleM;
            colossusFernMesh = colFernM;
            if (colTruffleM != null) colossusTruffleMesh = colTruffleM;
            solidPredatorMaterial = solidPredMat;
            solidColossusMaterial = solidColMat;
            stickyWebMaterial = webMat;
        }

        private void EnsureInitialized()
        {
            if (_initialized) return;
            _initialized = true;

            if (_root == null)
            {
                var r = new GameObject("PredatorsPool");
                r.transform.SetParent(transform, false);
                _root = r.transform;
            }

            EnsureMeshesAndMaterials();
            BuildWakeParticles();

            for (int i = 0; i < MaxRegularPool; i++)
                _predators.Add(CreateRegularPredator(i));
            for (int i = 0; i < MaxLeviathans; i++)
                _leviathans.Add(CreateLeviathanActor(i));
            for (int i = 0; i < 48; i++)
                _orbs.Add(CreateOrb(i));
            for (int i = 0; i < 18; i++)
                _duelDebris.Add(CreateDuelDebrisStrike(i));
            for (int i = 0; i < 8; i++)
                _stickyWebs.Add(CreateStickyWeb(i));

            _duelArcMat = tendrilMaterial != null ? new Material(tendrilMaterial) : CreateTransparentUnlit(PrimordiaPalette.AnomalocarisGold);
            for (int i = 0; i < _duelBioArcs.Length; i++)
            {
                var arcGo = new GameObject($"LeviathanDuelBioArc_{i}");
                arcGo.transform.SetParent(_root, false);
                var lr = arcGo.AddComponent<LineRenderer>();
                lr.useWorldSpace = true;
                lr.positionCount = 16;
                lr.startWidth = 0.22f;
                lr.endWidth = 0.14f;
                lr.numCapVertices = 4;
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                lr.receiveShadows = false;
                lr.sharedMaterial = _duelArcMat;
                arcGo.SetActive(false);
                _duelBioArcs[i] = lr;
            }
        }

        private void EnsureMeshesAndMaterials()
        {
            if (sphereMesh == null)
            {
                var tmp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                sphereMesh = tmp.GetComponent<MeshFilter>().sharedMesh;
                DestroyImmediate(tmp);
            }
            if (discMesh == null) discMesh = ProceduralMeshFactory.CreateDiscMesh(1.0f, 36);
            if (flagellumMesh == null) flagellumMesh = ProceduralMeshFactory.CreateTaperedFlagellumMesh(1.1f, 0.065f, 12, 8);
            if (phageCapsidMesh == null) phageCapsidMesh = ProceduralMeshFactory.CreatePhageCapsidMesh(1.0f);
            if (phageSheathMesh == null) phageSheathMesh = ProceduralMeshFactory.CreatePhageSheathMesh(1.0f);
            if (phageLegMesh == null) phageLegMesh = ProceduralMeshFactory.CreatePhageLegMesh(1.0f);
            if (amoebaCoreMesh == null) amoebaCoreMesh = ProceduralMeshFactory.CreateAmoebaCoreMesh(1.0f);
            if (amoebaPseudopodMesh == null) amoebaPseudopodMesh = ProceduralMeshFactory.CreateAmoebaPseudopodMesh(1.0f);
            if (chaetSegmentMesh == null) chaetSegmentMesh = ProceduralMeshFactory.CreateChaetognathSegmentMesh(0.20f, 0.44f, false);
            if (chaetFinSegmentMesh == null) chaetFinSegmentMesh = ProceduralMeshFactory.CreateChaetognathSegmentMesh(0.18f, 0.46f, true);
            if (chaetJawMesh == null) chaetJawMesh = ProceduralMeshFactory.CreateChaetognathJawMesh(1.0f);
            if (hydraBodyMesh == null) hydraBodyMesh = ProceduralMeshFactory.CreateHydraBodyMesh(1.0f);
            if (leviathanBellMesh == null) leviathanBellMesh = ProceduralMeshFactory.CreateLeviathanMedusaBellMesh(1.0f, 0.85f);
            if (leviathanFinMesh == null) leviathanFinMesh = ProceduralMeshFactory.CreateAnomalocarisFinMesh(0.70f, 0.34f);
            if (eurypteridHeadMesh == null) eurypteridHeadMesh = ProceduralMeshFactory.CreateEurypteridHeadMesh(1.0f);
            if (eurypteridSegmentMesh == null) eurypteridSegmentMesh = ProceduralMeshFactory.CreateEurypteridSegmentMesh(0.56f, 0.42f);
            if (quadMesh == null)
            {
                var qTmp = GameObject.CreatePrimitive(PrimitiveType.Quad);
                quadMesh = qTmp.GetComponent<MeshFilter>().sharedMesh;
                DestroyImmediate(qTmp);
            }
            if (eurypteridPaddleMesh == null) eurypteridPaddleMesh = ProceduralMeshFactory.CreateEurypteridPaddleMesh(1.0f);
            if (detritusChunkMesh == null) detritusChunkMesh = ProceduralMeshFactory.CreateJaggedDetritusChunkMesh(1.0f);

            if (scolopendraSegMesh == null) scolopendraSegMesh = ProceduralSculptMeshFactory.CreateScolopendraSegmentMesh(0.58f);
            if (arachnidBodyMesh == null) arachnidBodyMesh = ProceduralSculptMeshFactory.CreateArachnidBodyMesh(0.88f);
            if (arachnidLegMesh == null) arachnidLegMesh = ProceduralSculptMeshFactory.CreateArticulatedLegMesh(0.70f, 0.08f);
            if (stickyWebMesh == null) stickyWebMesh = ProceduralSculptMeshFactory.CreateStickyWebDiscMesh(1.0f);
            if (_quakeRingMesh == null) _quakeRingMesh = ProceduralSculptMeshFactory.CreateThinRingMesh(1.0f, 0.022f, 64);
            if (colossusBodyMesh == null) colossusBodyMesh = ProceduralSculptMeshFactory.CreateMossColossusBodyMesh(1.0f);
            if (colossusHeadMesh == null) colossusHeadMesh = ProceduralSculptMeshFactory.CreateMossColossusHeadMesh(1.0f);
            if (colossusLegMesh == null) colossusLegMesh = ProceduralSculptMeshFactory.CreateColossusPillarLegMesh(1.65f, 0.38f);
            if (colossusMantleMesh == null) colossusMantleMesh = ProceduralSculptMeshFactory.CreateColossusMossMantleMesh(1.0f);
            if (colossusFernMesh == null) colossusFernMesh = ProceduralSculptMeshFactory.CreateMultiFrondFernMesh(5, 1.05f);
            if (colossusTruffleMesh == null) colossusTruffleMesh = ProceduralSculptMeshFactory.CreateColossusBackTruffleMesh(0.40f);

            Shader solidSh = Shader.Find("Primordia/SolidPBR");
            if (solidPredatorMaterial == null && solidSh != null)
            {
                solidPredatorMaterial = new Material(solidSh) { enableInstancing = true };
                solidPredatorMaterial.SetColor("_BaseColor", new Color(0.55f, 0.14f, 0.22f, 1f));
                solidPredatorMaterial.SetFloat("_Smoothness", 0.62f);
                solidPredatorMaterial.SetFloat("_Metallic", 0.12f);
                solidPredatorMaterial.SetFloat("_BumpScale", 0.85f);
            }
            if (solidColossusMaterial == null && solidSh != null)
            {
                solidColossusMaterial = new Material(solidSh) { enableInstancing = true };
                solidColossusMaterial.SetColor("_BaseColor", PrimordiaPalette.Hex("#6B747B"));
                solidColossusMaterial.SetFloat("_Smoothness", 0.36f);
                solidColossusMaterial.SetFloat("_BumpScale", 1.25f);
                solidColossusMaterial.SetFloat("_GroundAOStrength", 0.45f);
            }
            if (stickyWebMaterial == null)
            {
                Shader webSh = Shader.Find("Universal Render Pipeline/Unlit");
                stickyWebMaterial = webSh != null ? new Material(webSh) : (solidSh != null ? new Material(solidSh) : null);
                if (stickyWebMaterial != null)
                {
                    stickyWebMaterial.SetColor("_BaseColor", new Color(0.88f, 0.94f, 0.96f, 0.92f));
                    stickyWebMaterial.SetFloat("_Surface", 1f);
                    stickyWebMaterial.SetOverrideTag("RenderType", "Transparent");
                    stickyWebMaterial.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                    stickyWebMaterial.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                    stickyWebMaterial.SetInt("_ZWrite", 0);
                    stickyWebMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    stickyWebMaterial.renderQueue = 3008;
                }
            }

            Shader organism = Shader.Find("Primordia/MicrobeOrganism");
            if (predatorMaterial == null && organism != null)
            {
                predatorMaterial = new Material(organism) { enableInstancing = true };
                predatorMaterial.SetColor("_MembraneColor", new Color(0.52f, 0.08f, 0.14f, 0.94f));
                predatorMaterial.SetColor("_RimColor", PrimordiaPalette.PredatorCrimson);
                predatorMaterial.SetColor("_CoreColor", PrimordiaPalette.PredatorVolcanic);
            }
            if (amoebaMaterial == null && organism != null)
            {
                amoebaMaterial = new Material(organism) { enableInstancing = true };
                amoebaMaterial.SetColor("_MembraneColor", new Color(0.68f, 0.16f, 0.08f, 0.72f));
                amoebaMaterial.SetColor("_RimColor", PrimordiaPalette.AmoebaAmber);
                amoebaMaterial.SetColor("_CoreColor", PrimordiaPalette.AmoebaCore);
            }
            if (leviathanMaterial == null && organism != null)
            {
                leviathanMaterial = new Material(organism) { enableInstancing = true };
                leviathanMaterial.SetColor("_MembraneColor", new Color(0.14f, 0.24f, 0.42f, 0.78f));
                leviathanMaterial.SetColor("_RimColor", PrimordiaPalette.Leviathan1Rib);
                leviathanMaterial.SetColor("_CoreColor", PrimordiaPalette.Leviathan1Bell);
                leviathanMaterial.SetFloat("_EmissionGain", 1.25f);
            }
            if (leviathanAreaMaterial == null)
            {
                Shader areaSh = Shader.Find("Primordia/LeviathanOrganicArea");
                if (areaSh != null)
                {
                    leviathanAreaMaterial = new Material(areaSh);
                    leviathanAreaMaterial.SetFloat("_MaxHdr", 1.65f);
                }
            }
            if (shadowMaterial == null)
            {
                Shader sp = Shader.Find("Primordia/SoftParticle");
                if (sp != null)
                {
                    shadowMaterial = new Material(sp);
                    shadowMaterial.SetTexture("_BaseMap", ProceduralTextureFactory.CreateSoftGlowCircleTexture(128));
                    shadowMaterial.SetColor("_BaseColor", new Color(0.01f, 0.02f, 0.03f, 0.65f));
                    shadowMaterial.SetFloat("_HdrScale", 0.35f);
                    shadowMaterial.SetFloat("_MaxHdr", 0.5f);
                    shadowMaterial.SetFloat("_Softness", 2.4f);
                }
            }
            if (_orbMaterial == null)
                _orbMaterial = orbMaterial != null ? orbMaterial : (organism != null ? new Material(organism) { enableInstancing = true } : null);
            if (tendrilMaterial == null)
                tendrilMaterial = CreateTransparentUnlit(new Color(0.45f, 0.95f, 1.0f, 0.58f));
        }

        private void BuildWakeParticles()
        {
            var go = new GameObject("PredatorWakeParticles");
            go.transform.SetParent(_root, false);
            _wakeParticles = go.AddComponent<ParticleSystem>();
            _wakeParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = _wakeParticles.main;
            main.playOnAwake = false;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.90f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 2.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.36f);
            main.maxParticles = 320;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = _wakeParticles.emission;
            em.enabled = false;

            var colorLife = _wakeParticles.colorOverLifetime;
            colorLife.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0.80f, 0f), new GradientAlphaKey(0f, 1f) }
            );
            colorLife.color = g;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            if (wakeParticleMaterial != null)
            {
                renderer.sharedMaterial = wakeParticleMaterial;
            }
            else
            {
                Shader sp = Shader.Find("Primordia/SoftParticle");
                if (sp != null)
                {
                    Material m = new Material(sp);
                    m.SetTexture("_BaseMap", ProceduralTextureFactory.CreateSoftGlowCircleTexture(128));
                    m.SetColor("_BaseColor", Color.white);
                    m.SetFloat("_HdrScale", 1.15f);
                    m.SetFloat("_MaxHdr", 1.45f);
                    renderer.sharedMaterial = m;
                }
            }
        }

        private static MeshRenderer AddPart(string name, Transform parent, Mesh mesh, Material mat, Vector3 pos, Vector3 scale, List<MeshRenderer> collector = null, bool castShadows = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = castShadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = castShadows;
            collector?.Add(mr);
            return mr;
        }

        private static void StripColliders(GameObject go)
        {
            Collider[] cols = go.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++)
            {
                if (cols[i] != null) Destroy(cols[i]);
            }
        }

        private static Bounds ComputeLocalBoundsAndEnableShadows(GameObject root, List<Renderer> collector)
        {
            Renderer[] rends = root.GetComponentsInChildren<Renderer>(true);
            Bounds b = default;
            bool has = false;
            for (int i = 0; i < rends.Length; i++)
            {
                Renderer r = rends[i];
                if (r == null) continue;
                r.shadowCastingMode = ShadowCastingMode.On;
                r.receiveShadows = true;
                collector?.Add(r);

                if (r is SkinnedMeshRenderer smr && smr.sharedMesh != null)
                {
                    bool prevOff = smr.updateWhenOffscreen;
                    smr.updateWhenOffscreen = true;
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
                    Bounds padded = smr.localBounds;
                    padded.Expand(Mathf.Max(0.45f, padded.size.magnitude * 0.45f));
                    smr.localBounds = padded;
                    smr.updateWhenOffscreen = false;
                }
                else
                {
                    Bounds rb = r.bounds;
                    rb.center -= root.transform.position;
                    if (!has) { b = rb; has = true; }
                    else b.Encapsulate(rb);
                }
            }
            return has ? b : new Bounds(Vector3.zero, Vector3.one);
        }

        private static float SampleLocalDorsalY(GameObject pbrRoot, float localX, float localZ, float fallbackY, float minAllowedLocalY, float maxAllowedLocalY)
        {
            SkinnedMeshRenderer smr = pbrRoot != null ? pbrRoot.GetComponentInChildren<SkinnedMeshRenderer>(true) : null;
            if (smr == null || smr.sharedMesh == null) return Mathf.Clamp(fallbackY, minAllowedLocalY, maxAllowedLocalY);

            Mesh baked = new Mesh();
            // BakeMesh(true) incluye la escala real del SMR; transformamos solo con pos+rot para evitar doble escala.
            smr.BakeMesh(baked, true);
            Vector3[] verts = baked.vertices;
            Transform space = pbrRoot.transform.parent != null ? pbrRoot.transform.parent : pbrRoot.transform;
            Matrix4x4 mat = space.worldToLocalMatrix * Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);

            float maxY = float.MinValue;
            float radiusSq = 0.65f * 0.65f;
            for (int i = 0; i < verts.Length; i++)
            {
                Vector3 lp = mat.MultiplyPoint3x4(verts[i]);
                float dx = lp.x - localX;
                float dz = lp.z - localZ;
                if (dx * dx + dz * dz <= radiusSq && lp.y > maxY)
                    maxY = lp.y;
            }
            DestroyImmediate(baked);
            float chosen = maxY > 0.5f ? maxY : fallbackY;
            return Mathf.Clamp(chosen, minAllowedLocalY, maxAllowedLocalY);
        }

        private StickyWeb CreateStickyWeb(int idx)
        {
            var go = new GameObject($"StickyWeb_{idx}");
            go.transform.SetParent(_root, false);
            go.AddComponent<MeshFilter>().sharedMesh = stickyWebMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = stickyWebMaterial;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = true;
            go.SetActive(false);
            return new StickyWeb
            {
                go = go,
                tf = go.transform,
                radius = 2.35f,
                life = 0f,
                active = false
            };
        }

        private RegularPredator CreateRegularPredator(int idx)
        {
            var root = new GameObject($"Predator_{idx}");
            root.transform.SetParent(_root, false);
            var rp = new RegularPredator
            {
                root = root,
                tf = root.transform,
                mpb = new MaterialPropertyBlock(),
                state = PredState.Dead,
                phase = UnityEngine.Random.Range(0f, Mathf.PI * 2f)
            };

            // 1. Sub-rig Bacteriofago (capside + vaina contractil + 6 patas articuladas)
            rp.phageRig = new GameObject("PhageRig");
            rp.phageRig.transform.SetParent(root.transform, false);
            rp.phageCapsid = AddPart("Capsid", rp.phageRig.transform, phageCapsidMesh, predatorMaterial, new Vector3(0f, 0.42f, 0.10f), Vector3.one, rp.renderers).transform;
            rp.phageSheath = AddPart("SyringeSheath", rp.phageRig.transform, phageSheathMesh, predatorMaterial, new Vector3(0f, 0.02f, 0f), Vector3.one, rp.renderers).transform;
            for (int l = 0; l < 6; l++)
            {
                float yaw = (l / 6f) * 360f + 30f;
                var leg = AddPart($"Leg_{l}", rp.phageRig.transform, phageLegMesh, predatorMaterial, new Vector3(0f, -0.18f, 0f), Vector3.one, rp.renderers).transform;
                leg.localRotation = Quaternion.Euler(0f, yaw, 0f);
                rp.phageLegs[l] = leg;
            }

            // 2. Sub-rig Ameba Fagocitica (nucleo irregular + 5 pseudopodos estirables)
            rp.amoebaRig = new GameObject("AmoebaRig");
            rp.amoebaRig.transform.SetParent(root.transform, false);
            rp.amoebaCore = AddPart("AmoebaCore", rp.amoebaRig.transform, amoebaCoreMesh, amoebaMaterial, Vector3.zero, Vector3.one * 1.1f, rp.renderers).transform;
            for (int p = 0; p < 5; p++)
            {
                var pod = AddPart($"Pseudopod_{p}", rp.amoebaRig.transform, amoebaPseudopodMesh, amoebaMaterial, Vector3.zero, Vector3.one, rp.renderers).transform;
                rp.amoebaPseudopods[p] = pod;
            }

            // 3. Sub-rig Quetognato (5 segmentos en onda S + 2 mandibulas articuladas)
            rp.chaetRig = new GameObject("ChaetognathRig");
            rp.chaetRig.transform.SetParent(root.transform, false);
            for (int s = 0; s < 5; s++)
            {
                Mesh segM = (s == 1 || s == 3) ? chaetFinSegmentMesh : chaetSegmentMesh;
                float taper = s == 0 ? 1.15f : Mathf.Lerp(1.0f, 0.62f, s / 4f);
                var seg = AddPart($"Segment_{s}", rp.chaetRig.transform, segM, predatorMaterial, new Vector3(0f, 0f, 0.68f - s * 0.34f), Vector3.one * taper, rp.renderers).transform;
                rp.chaetSegments[s] = seg;
            }
            for (int j = 0; j < 2; j++)
            {
                float side = j == 0 ? -1f : 1f;
                var jaw = AddPart($"Jaw_{j}", rp.chaetSegments[0], chaetJawMesh, predatorMaterial, new Vector3(side * 0.12f, 0f, 0.16f), new Vector3(side, 1f, 1f), rp.renderers).transform;
                rp.chaetJaws[j] = jaw;
            }

            // 4. Sub-rig Hidra Cazadora (cuerpo tubular estriado + corona de 7 tentaculos articulados)
            rp.hydraRig = new GameObject("HydraRig");
            rp.hydraRig.transform.SetParent(root.transform, false);
            rp.hydraBody = AddPart("HydraStalk", rp.hydraRig.transform, hydraBodyMesh, predatorMaterial, Vector3.zero, Vector3.one, rp.renderers).transform;
            for (int t = 0; t < 7; t++)
            {
                float ang = (t / 7f) * Mathf.PI * 2f;
                var tent = AddPart($"HydraTentacle_{t}", rp.hydraRig.transform, flagellumMesh, predatorMaterial,
                    new Vector3(Mathf.Cos(ang) * 0.18f, Mathf.Sin(ang) * 0.14f, 0.42f), Vector3.one * 0.95f, rp.renderers).transform;
                rp.hydraTentacles[t] = tent;
            }

            // 5. Sub-rig Escolopendra de Musgo (PBR Char_E3_GiantCentipede_01 con fallback procedural)
            rp.scolopendraRig = new GameObject("ScolopendraRig");
            rp.scolopendraRig.transform.SetParent(root.transform, false);
            GameObject centipedePrefab = Era3AssetRegistry.Load()?.charGiantCentipede;
            if (centipedePrefab != null)
            {
                rp.scolopendraIsPbr = true;
                GameObject pbrGo = Instantiate(centipedePrefab, rp.scolopendraRig.transform);
                pbrGo.name = "PBR_GiantCentipede";
                pbrGo.transform.localPosition = new Vector3(0f, -0.02f, 0f);
                pbrGo.transform.localRotation = Quaternion.identity;
                pbrGo.transform.localScale = Vector3.one;
                StripColliders(pbrGo);
                Bounds b = ComputeLocalBoundsAndEnableShadows(pbrGo, rp.scolopendraPbrRenderers);
                float calScale = 2.45f / Mathf.Max(0.25f, b.size.z);
                pbrGo.transform.localScale = Vector3.one * calScale;

                var loco = pbrGo.GetComponent<ProceduralRigLocomotion>();
                if (loco == null) loco = pbrGo.AddComponent<ProceduralRigLocomotion>();
                loco.ConfigureStyle(ProceduralRigLocomotion.LocomotionStyle.Centipede);
                loco.EnsureInitialized();
                rp.scolopendraPbrRoot = pbrGo.transform;
                rp.scolopendraLocomotion = loco;

                for (int s = 0; s < 6; s++)
                {
                    var segAnchor = new GameObject($"ScolSeg_{s}");
                    segAnchor.transform.SetParent(rp.scolopendraRig.transform, false);
                    segAnchor.transform.localPosition = new Vector3(0f, 0.16f, 0.85f - s * 0.36f);
                    rp.scolopendraSegs[s] = segAnchor.transform;
                }
            }
            else
            {
                for (int s = 0; s < 6; s++)
                {
                    float taper = s == 0 ? 1.15f : Mathf.Lerp(1.04f, 0.56f, s / 5f);
                    var seg = AddPart($"ScolSeg_{s}", rp.scolopendraRig.transform, scolopendraSegMesh, solidPredatorMaterial,
                        new Vector3(0f, 0.16f, 0.85f - s * 0.36f), Vector3.one * taper, rp.renderers, castShadows: true).transform;
                    rp.scolopendraSegs[s] = seg;
                }
            }

            // 6. Sub-rig Aracnido de Ceniza (PBR Char_E3_AshArachnid_01 con 8 patas limpias y bioluminiscencia roja)
            rp.arachnidRig = new GameObject("AshArachnidRig");
            rp.arachnidRig.transform.SetParent(root.transform, false);
            GameObject arachnidPrefab = Era3AssetRegistry.Load()?.charAshArachnid;
            if (arachnidPrefab != null)
            {
                rp.arachnidIsPbr = true;
                GameObject pbrGo = Instantiate(arachnidPrefab, rp.arachnidRig.transform);
                pbrGo.name = "PBR_AshArachnid";
                pbrGo.transform.localPosition = new Vector3(0f, -0.02f, 0f);
                pbrGo.transform.localRotation = Quaternion.identity;
                pbrGo.transform.localScale = Vector3.one;
                StripColliders(pbrGo);
                Bounds b = ComputeLocalBoundsAndEnableShadows(pbrGo, rp.arachnidPbrRenderers);
                float calScale = 2.05f / Mathf.Max(0.25f, Mathf.Max(b.size.x, b.size.z));
                pbrGo.transform.localScale = Vector3.one * calScale;

                for (int r = 0; r < rp.arachnidPbrRenderers.Count; r++)
                {
                    if (rp.arachnidPbrRenderers[r] is SkinnedMeshRenderer smr)
                    {
                        smr.updateWhenOffscreen = false;
                        Bounds lb = smr.localBounds;
                        lb.Expand(0.75f);
                        smr.localBounds = lb;
                    }
                }

                var loco = pbrGo.GetComponent<ProceduralRigLocomotion>();
                if (loco == null) loco = pbrGo.AddComponent<ProceduralRigLocomotion>();
                loco.ConfigureStyle(ProceduralRigLocomotion.LocomotionStyle.Arachnid);
                loco.EnsureInitialized();
                rp.arachnidPbrRoot = pbrGo.transform;
                rp.arachnidLocomotion = loco;
                rp.arachnidBody = pbrGo.transform;
            }
            else
            {
                Material arachnidMat = GetOrCreateAshArachnidChitinMaterial();
                rp.arachnidBody = AddPart("ArachnidBody", rp.arachnidRig.transform, arachnidBodyMesh, arachnidMat,
                    new Vector3(0f, 0.28f, 0f), Vector3.one, rp.renderers, castShadows: true).transform;
                for (int leg = 0; leg < 8; leg++)
                {
                    float side = (leg % 2 == 0) ? -1f : 1f;
                    int pair = leg / 2;
                    float zOff = Mathf.Lerp(0.32f, -0.34f, pair / 3f);
                    float yaw = side * Mathf.Lerp(58f, 128f, pair / 3f);
                    var legTf = AddPart($"ArachnidLeg_{leg}", rp.arachnidRig.transform, arachnidLegMesh, arachnidMat,
                        new Vector3(side * 0.28f, 0.24f, zOff), Vector3.one * 1.05f, rp.renderers, castShadows: true).transform;
                    legTf.localRotation = Quaternion.Euler(0f, yaw, side * -12f);
                    rp.arachnidLegs[leg] = legTf;
                }
            }

            // Linea de telegrafia carmesi
            var lineGo = new GameObject("TelegraphLine");
            lineGo.transform.SetParent(root.transform, false);
            var lr = lineGo.AddComponent<LineRenderer>();
            lr.positionCount = 2;
            lr.useWorldSpace = true;
            lr.startWidth = 0.15f;
            lr.endWidth = 0.04f;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            Material lineMat = CreateTransparentUnlit(new Color(PrimordiaPalette.PredatorCrimson.r, PrimordiaPalette.PredatorCrimson.g, PrimordiaPalette.PredatorCrimson.b, 0.65f));
            lr.sharedMaterial = lineMat;
            lineGo.SetActive(false);
            rp.warnLine = lr;
            rp.warnMat = lineMat;

            root.SetActive(false);
            return rp;
        }

        private LeviathanActor CreateLeviathanActor(int idx)
        {
            var root = new GameObject($"Leviathan_{idx}");
            root.transform.SetParent(_root, false);
            var act = new LeviathanActor
            {
                root = root,
                tf = root.transform,
                mpb = new MaterialPropertyBlock(),
                phase = idx * 2.1f
            };

            // Sombra proyectada en el fondo
            var shad = AddPart("FloorShadow", root.transform, discMesh, shadowMaterial, new Vector3(0f, -0.35f, 0f), new Vector3(1.45f, 1f, 1.85f));
            act.shadowTf = shad.transform;

            // Rig 1: Coloso Metazoo (campana con costillas luminosas + 2 aletas + 7 tentaculos multi-segmentados)
            act.medusaRig = new GameObject("ColossusMedusaRig");
            act.medusaRig.transform.SetParent(root.transform, false);
            act.medusaBell = AddPart("ColossusBell", act.medusaRig.transform, leviathanBellMesh, leviathanMaterial, new Vector3(0f, 0.18f, 0.25f), Vector3.one, act.bodyRenderers).transform;
            act.medusaBell.localRotation = Quaternion.Euler(48f, 0f, 0f);

            for (int r = 0; r < 8; r++)
            {
                float ang = (r / 8f) * Mathf.PI * 2f;
                var rib = AddPart($"RibNode_{r}", act.medusaBell, sphereMesh, leviathanMaterial,
                    new Vector3(Mathf.Cos(ang) * 0.72f, 0.42f, Mathf.Sin(ang) * 0.72f), Vector3.one * 0.16f, act.bodyRenderers).transform;
                act.medusaRibs[r] = rib;
            }
            for (int f = 0; f < 2; f++)
            {
                float side = f == 0 ? -1f : 1f;
                var fin = AddPart($"ColossusFin_{f}", act.medusaRig.transform, leviathanFinMesh, leviathanMaterial,
                    new Vector3(side * 0.68f, 0.05f, -0.15f), new Vector3(side * 1.25f, 1.1f, 1.25f), act.bodyRenderers).transform;
                act.medusaFins[f] = fin;
            }
            for (int t = 0; t < 7; t++)
            {
                float ang = (t / 7f) * Mathf.PI * 2f;
                act.medusaTentacles[t] = new Transform[4];
                Transform parentT = act.medusaRig.transform;
                Vector3 localStart = new Vector3(Mathf.Cos(ang) * 0.44f, Mathf.Sin(ang) * 0.26f, -0.18f);
                for (int s = 0; s < 4; s++)
                {
                    var seg = AddPart($"Tent_{t}_Seg_{s}", parentT, flagellumMesh, leviathanMaterial,
                        s == 0 ? localStart : new Vector3(0f, 0f, -0.78f), Vector3.one * (0.95f - s * 0.14f), act.bodyRenderers).transform;
                    act.medusaTentacles[t][s] = seg;
                    parentT = seg;
                }
            }

            // Rig 2: Coloso Euripterido (cabeza + 2 antenas + 8 placas articuladas + 12 remos/patas)
            act.arthropodRig = new GameObject("ColossusEurypteridRig");
            act.arthropodRig.transform.SetParent(root.transform, false);
            act.headTf = AddPart("ArthropodHead", act.arthropodRig.transform, eurypteridHeadMesh, leviathanMaterial, Vector3.zero, Vector3.one * 1.1f, act.bodyRenderers).transform;
            for (int a = 0; a < 2; a++)
            {
                float side = a == 0 ? -1f : 1f;
                var ant = AddPart($"Antenna_{a}", act.headTf, flagellumMesh, leviathanMaterial,
                    new Vector3(side * 0.22f, 0.08f, 0.45f), new Vector3(0.5f, 0.5f, 0.9f), act.bodyRenderers).transform;
                ant.localRotation = Quaternion.Euler(0f, side * 145f, 0f);
                act.antennae[a] = ant;
            }
            for (int p = 0; p < 8; p++)
            {
                float taper = Mathf.Lerp(1.0f, 0.42f, p / 7f);
                var seg = AddPart($"TergitePlate_{p}", root.transform, eurypteridSegmentMesh, leviathanMaterial,
                    new Vector3(0f, 0f, -(p + 1) * 0.44f), Vector3.one * taper, act.bodyRenderers).transform;
                act.plates[p] = seg;
            }
            for (int k = 0; k < 12; k++)
            {
                int pair = k / 2;
                float side = (k % 2 == 0) ? -1f : 1f;
                Transform anchor = pair == 0 ? act.headTf : act.plates[Mathf.Min(5, pair - 1)];
                var pad = AddPart($"Paddle_{k}", anchor, eurypteridPaddleMesh, leviathanMaterial,
                    new Vector3(side * 0.36f, -0.02f, 0f), new Vector3(side * (pair == 0 ? 1.15f : 0.85f), 1f, 1f), act.bodyRenderers).transform;
                act.paddles[k] = pad;
            }

            // Rig 3: Coloso Musgoso (PBR Char_E3_MossColossus_01 con volumen +25%, hitboxes multi-segmento y 3 Trufas Colosales en lomo)
            act.colossusRig = new GameObject("ColossusMossRig");
            act.colossusRig.transform.SetParent(root.transform, false);
            GameObject colossusPrefab = Era3AssetRegistry.Load()?.charMossColossus;
            if (colossusPrefab != null)
            {
                act.colossusIsPbr = true;
                GameObject pbrGo = Instantiate(colossusPrefab, act.colossusRig.transform);
                pbrGo.name = "PBR_MossColossus";
                pbrGo.transform.localPosition = Vector3.zero;
                pbrGo.transform.localRotation = Quaternion.identity;
                pbrGo.transform.localScale = Vector3.one;
                StripColliders(pbrGo);
                Bounds rawB = ComputeLocalBoundsAndEnableShadows(pbrGo, act.colossusPbrRenderers);
                // Mantiene estrictamente el volumen aumentado +25% (baseScale=3.0625 * 4.25m ~= 13.0m)
                float calScale = 4.25f / Mathf.Max(0.25f, rawB.size.z);
                pbrGo.transform.localScale = Vector3.one * calScale;

                Bounds scaledB = new Bounds(rawB.center * calScale, rawB.size * calScale);
                act.colossusTopLocalY = Mathf.Max(1.6f, scaledB.max.y);
                act.colossusHalfLengthLocal = Mathf.Max(0.8f, scaledB.extents.z * 0.62f);
                act.colossusHalfWidthLocal = Mathf.Max(0.6f, scaledB.extents.x * 0.65f);
                act.colossusBoundsHalfLenLocal = Mathf.Max(1.0f, Mathf.Max(Mathf.Abs(scaledB.min.z), Mathf.Abs(scaledB.max.z)));
                act.colossusBoundsHalfWidLocal = Mathf.Max(0.8f, Mathf.Max(Mathf.Abs(scaledB.min.x), Mathf.Abs(scaledB.max.x)));
                act.colossusFootMinLocalY = scaledB.min.y;
                act.colossusPbrRoot = pbrGo.transform;

                var loco = pbrGo.GetComponent<ProceduralRigLocomotion>();
                if (loco == null) loco = pbrGo.AddComponent<ProceduralRigLocomotion>();
                loco.ConfigureStyle(ProceduralRigLocomotion.LocomotionStyle.Colossus);
                loco.EnsureInitialized();
                LeviathanActor capturedAct = act;
                loco.OnFootPlant += (footPos, legIdx) => HandleColossusPbrFootPlant(capturedAct, footPos);
                act.colossusLocomotion = loco;

                var bodyAnchor = new GameObject("MossColossusBody");
                bodyAnchor.transform.SetParent(act.colossusRig.transform, false);
                bodyAnchor.transform.localPosition = scaledB.center;
                act.colossusBody = bodyAnchor.transform;

                var headAnchor = new GameObject("MossColossusHead");
                headAnchor.transform.SetParent(act.colossusRig.transform, false);
                headAnchor.transform.localPosition = new Vector3(0f, scaledB.center.y, scaledB.max.z * 0.72f);
                act.colossusHeadTf = headAnchor.transform;

                float footX = Mathf.Max(0.45f, scaledB.extents.x * 0.65f);
                float footZ = Mathf.Max(0.55f, scaledB.extents.z * 0.55f);
                Vector3[] pbrLegAnchors =
                {
                    new Vector3(-footX, 0.05f,  footZ),
                    new Vector3( footX, 0.05f,  footZ),
                    new Vector3(-footX, 0.05f, -footZ),
                    new Vector3( footX, 0.05f, -footZ)
                };
                for (int leg = 0; leg < 4; leg++)
                {
                    var legAnchor = new GameObject($"MossPillarLeg_{leg}");
                    legAnchor.transform.SetParent(act.colossusRig.transform, false);
                    legAnchor.transform.localPosition = pbrLegAnchors[leg];
                    act.colossusLegs[leg] = legAnchor.transform;
                }

                Vector2[] truffleXZ =
                {
                    new Vector2( 0.00f,                   scaledB.size.z * 0.12f),
                    new Vector2(-scaledB.size.x * 0.15f, -scaledB.size.z * 0.04f),
                    new Vector2( scaledB.size.x * 0.15f, -scaledB.size.z * 0.16f)
                };
                Material trMat = GetOrCreateColossalTruffleMaterial();
                for (int tr = 0; tr < 3; tr++)
                {
                    float surfY = SampleLocalDorsalY(
                        pbrGo,
                        truffleXZ[tr].x,
                        truffleXZ[tr].y,
                        act.colossusTopLocalY * 0.88f,
                        act.colossusTopLocalY * 0.82f,
                        act.colossusTopLocalY + 0.02f);
                    // Anclar directamente a act.colossusRig.transform (escala 1, rotacion identidad) para evitar doble escala Tripo3D
                    Vector3 rigLocalPos = new Vector3(truffleXZ[tr].x, surfY + 0.06f, truffleXZ[tr].y);
                    var trMr = AddPart($"ColossusBackTruffle_{tr}", act.colossusRig.transform, colossusTruffleMesh, trMat,
                        rigLocalPos, Vector3.one * 0.62f, null, castShadows: false);
                    act.colossusTruffles[tr] = trMr.transform;
                    act.colossusTruffleMrs[tr] = trMr;
                    act.colossusTruffleReady[tr] = true;
                    act.colossusTruffleTimers[tr] = 0f;
                }
            }
            else
            {
                act.colossusHalfLengthLocal = 1.0f;
                act.colossusHalfWidthLocal = 0.92f;
                act.colossusBoundsHalfLenLocal = 1.85f;
                act.colossusBoundsHalfWidLocal = 1.35f;
                act.colossusFootMinLocalY = 0f;
                act.colossusBodyMr = AddPart("MossColossusBody", act.colossusRig.transform, colossusBodyMesh, solidColossusMaterial,
                    new Vector3(0f, 1.16f, 0f), Vector3.one, act.bodyRenderers, castShadows: true);
                act.colossusBody = act.colossusBodyMr.transform;

                act.colossusMantleMr = AddPart("MossBackMantle", act.colossusBody, colossusMantleMesh, solidColossusMaterial,
                    Vector3.zero, Vector3.one, act.bodyRenderers, castShadows: true);
                act.colossusMantleTf = act.colossusMantleMr.transform;

                act.colossusHeadMr = AddPart("MossColossusHead", act.colossusRig.transform, colossusHeadMesh, solidColossusMaterial,
                    new Vector3(0f, 1.08f, 1.85f), Vector3.one, act.bodyRenderers, castShadows: true);
                act.colossusHeadTf = act.colossusHeadMr.transform;

                Vector3[] legAnchors =
                {
                    new Vector3(-0.92f, 1.18f,  0.92f),
                    new Vector3( 0.92f, 1.18f,  0.92f),
                    new Vector3(-0.88f, 1.16f, -1.02f),
                    new Vector3( 0.88f, 1.16f, -1.02f)
                };
                for (int leg = 0; leg < 4; leg++)
                {
                    float side = (leg % 2 == 0) ? -1f : 1f;
                    var legMr = AddPart($"MossPillarLeg_{leg}", act.colossusRig.transform, colossusLegMesh, solidColossusMaterial,
                        legAnchors[leg], Vector3.one, act.bodyRenderers, castShadows: true);
                    var legTf = legMr.transform;
                    legTf.localRotation = Quaternion.Euler(0f, side < 0f ? 180f : 0f, 0f);
                    act.colossusLegs[leg] = legTf;
                    act.colossusLegMrs[leg] = legMr;
                }
                for (int f = 0; f < 6; f++)
                {
                    float side = (f % 2 == 0) ? -1f : 1f;
                    int row = f / 2;
                    float zOff = Mathf.Lerp(0.75f, -0.95f, row / 2f);
                    var frondMr = AddPart($"MossBackFrond_{f}", act.colossusBody, colossusFernMesh, solidColossusMaterial,
                        new Vector3(side * 0.50f, 0.82f, zOff), Vector3.one * 0.72f, act.bodyRenderers, castShadows: true);
                    var frond = frondMr.transform;
                    frond.localRotation = Quaternion.Euler(14f, side * 35f, side * 18f);
                    act.colossusFronds[f] = frond;
                    act.colossusFrondMrs[f] = frondMr;
                }

                Vector3[] truffleAnchors =
                {
                    new Vector3( 0.00f, 0.94f,  0.65f),
                    new Vector3(-0.34f, 0.92f, -0.25f),
                    new Vector3( 0.34f, 0.90f, -0.78f)
                };
                Material fbTrMat = GetOrCreateColossalTruffleMaterial();
                for (int tr = 0; tr < 3; tr++)
                {
                    var trMr = AddPart($"ColossusBackTruffle_{tr}", act.colossusBody, colossusTruffleMesh, fbTrMat,
                        truffleAnchors[tr], Vector3.one * 0.86f, null, castShadows: false);
                    act.colossusTruffles[tr] = trMr.transform;
                    act.colossusTruffleMrs[tr] = trMr;
                    act.colossusTruffleReady[tr] = true;
                    act.colossusTruffleTimers[tr] = 0f;
                }
            }

            var crackGo = new GameObject($"QuakeCrackTelegraph_{idx}");
            crackGo.transform.SetParent(_root, false);
            if (_quakeRingMesh == null) _quakeRingMesh = ProceduralSculptMeshFactory.CreateThinRingMesh(1.0f, 0.022f, 64);
            crackGo.AddComponent<MeshFilter>().sharedMesh = _quakeRingMesh;
            var crackMr = crackGo.AddComponent<MeshRenderer>();
            act.quakeCrackMat = CreateTransparentUnlit(new Color(1.0f, 0.16f, 0.14f, 0.42f));
            if (act.quakeCrackMat != null) act.quakeCrackMat.SetInt("_Cull", 0);
            crackMr.sharedMaterial = act.quakeCrackMat;
            crackMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            crackMr.receiveShadows = false;
            crackGo.SetActive(false);
            act.quakeCrackTf = crackGo.transform;

            root.SetActive(false);

            // Campo bioelectrico organico independiente en espacio mundo (sin circulos/aros HUD)
            var areaGo = new GameObject($"LeviathanOrganicArea_{idx}");
            areaGo.transform.SetParent(_root, false);
            areaGo.AddComponent<MeshFilter>().sharedMesh = discMesh;
            var areaMr = areaGo.AddComponent<MeshRenderer>();
            areaMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            areaMr.receiveShadows = false;
            Material areaMat = leviathanAreaMaterial != null
                ? new Material(leviathanAreaMaterial)
                : CreateTransparentUnlit(new Color(0.95f, 0.35f, 0.85f, 0.35f));
            areaMr.sharedMaterial = areaMat;
            act.areaFieldGo = areaGo;
            act.areaFieldTf = areaGo.transform;
            act.areaFieldMat = areaMat;

            act.tendrilsMat = tendrilMaterial != null ? new Material(tendrilMaterial) : CreateTransparentUnlit(new Color(0.45f, 0.95f, 1.0f, 0.58f));
            for (int b = 0; b < act.bioTendrils.Length; b++)
            {
                var tGo = new GameObject($"BioTendril_{b}");
                tGo.transform.SetParent(areaGo.transform, false);
                var lr = tGo.AddComponent<LineRenderer>();
                lr.useWorldSpace = true;
                lr.positionCount = 28;
                lr.startWidth = 0.16f;
                lr.endWidth = 0.02f;
                lr.numCapVertices = 4;
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                lr.receiveShadows = false;
                lr.sharedMaterial = act.tendrilsMat;
                act.bioTendrils[b] = lr;
            }
            areaGo.SetActive(false);

            // Barra de salud diegetica organica sobre el Leviatan (oculta mientras este ileso)
            var hpRoot = new GameObject($"LeviathanHpBar_{idx}");
            hpRoot.transform.SetParent(_root, false);
            act.hpTrackMat = tendrilMaterial != null ? new Material(tendrilMaterial) : CreateTransparentUnlit(new Color(0.05f, 0.10f, 0.14f, 0.78f));
            if (act.hpTrackMat != null) act.hpTrackMat.SetColor("_BaseColor", new Color(0.04f, 0.08f, 0.12f, 0.78f));
            var trackGo = new GameObject("Track");
            trackGo.transform.SetParent(hpRoot.transform, false);
            trackGo.transform.localScale = new Vector3(4.6f, 0.34f, 1f);
            trackGo.AddComponent<MeshFilter>().sharedMesh = quadMesh;
            var trackMr = trackGo.AddComponent<MeshRenderer>();
            trackMr.sharedMaterial = act.hpTrackMat;
            trackMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            act.hpFillMat = tendrilMaterial != null ? new Material(tendrilMaterial) : CreateTransparentUnlit(PrimordiaPalette.MedusaMagenta);
            if (act.hpFillMat != null) act.hpFillMat.SetColor("_BaseColor", new Color(0.95f, 0.32f, 0.78f, 0.94f));
            var fillGo = new GameObject("Fill");
            fillGo.transform.SetParent(hpRoot.transform, false);
            fillGo.transform.localPosition = new Vector3(0f, 0f, -0.02f);
            fillGo.transform.localScale = new Vector3(4.4f, 0.22f, 1f);
            fillGo.AddComponent<MeshFilter>().sharedMesh = quadMesh;
            var fillMr = fillGo.AddComponent<MeshRenderer>();
            fillMr.sharedMaterial = act.hpFillMat;
            fillMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            hpRoot.SetActive(false);
            act.hpBarRoot = hpRoot;
            act.hpFillTf = fillGo.transform;

            return act;
        }

        private Material GetOrCreateAshArachnidChitinMaterial()
        {
            if (_ashArachnidChitinMat != null) return _ashArachnidChitinMat;
            Shader sh = solidPredatorMaterial != null ? solidPredatorMaterial.shader : Shader.Find("Primordia/SolidPBR");
            if (sh == null) return solidPredatorMaterial;

            var mat = new Material(sh) { name = "Mat_AshArachnidVolcanicChitin" };
            if (solidPredatorMaterial != null)
            {
                mat.SetTexture("_BaseMap", solidPredatorMaterial.GetTexture("_BaseMap"));
                mat.SetTexture("_BumpMap", solidPredatorMaterial.GetTexture("_BumpMap"));
            }
            mat.SetColor("_BaseColor", PrimordiaPalette.Hex("#211F24"));
            mat.SetFloat("_BumpScale", 1.45f);
            mat.SetFloat("_OrganicMicroBump", 1.35f);
            mat.SetFloat("_WorldVarStrength", 0.24f);
            mat.SetFloat("_Smoothness", 0.52f);
            mat.SetFloat("_Metallic", 0.22f);
            mat.SetFloat("_WetSpecStrength", 0.72f);
            mat.SetFloat("_TintStrength", 0.92f);
            mat.SetFloat("_VeinPatternStrength", 0.82f);
            mat.SetColor("_VeinColor", PrimordiaPalette.Hex("#D96B1B"));
            mat.SetColor("_EmissionColor", PrimordiaPalette.Hex("#C45112"));
            mat.SetFloat("_EmissionGain", 0.08f);
            mat.SetFloat("_GroundAOStrength", 0.48f);
            mat.SetFloat("_MaxHdr", 1.20f);
            _ashArachnidChitinMat = mat;
            return _ashArachnidChitinMat;
        }

        private Material GetOrCreateColossalTruffleMaterial()
        {
            if (_colossalTruffleMaterial != null) return _colossalTruffleMaterial;
            Shader sh = solidColossusMaterial != null ? solidColossusMaterial.shader : Shader.Find("Primordia/SolidPBR");
            if (sh == null) return solidColossusMaterial;

            var mat = new Material(sh);
            if (solidColossusMaterial != null)
            {
                mat.SetTexture("_BaseMap", solidColossusMaterial.GetTexture("_BaseMap"));
                mat.SetTexture("_BumpMap", solidColossusMaterial.GetTexture("_BumpMap"));
            }
            mat.enableInstancing = true;
            mat.SetColor("_BaseColor", PrimordiaPalette.Hex("#7C4D18"));
            mat.SetFloat("_BumpScale", 1.85f);
            mat.SetFloat("_OrganicMicroBump", 0.95f);
            mat.SetFloat("_Smoothness", 0.34f);
            mat.SetFloat("_WetSpecStrength", 0.36f);
            mat.SetFloat("_Metallic", 0.06f);
            mat.SetFloat("_VeinPatternStrength", 0.85f);
            mat.SetColor("_VeinColor", PrimordiaPalette.Hex("#FFB830"));
            mat.SetColor("_EmissionColor", PrimordiaPalette.Hex("#FFA81E"));
            mat.SetFloat("_EmissionGain", 0.52f);
            mat.SetFloat("_GroundAOStrength", 0.35f);
            mat.SetFloat("_MaxHdr", 1.65f);
            _colossalTruffleMaterial = mat;
            return _colossalTruffleMaterial;
        }

        private Orb CreateOrb(int idx)
        {
            var go = new GameObject($"RecoverableOrb_{idx}");
            go.transform.SetParent(_root, false);
            go.AddComponent<MeshFilter>().sharedMesh = sphereMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = _orbMaterial;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            go.SetActive(false);
            return new Orb { go = go, mr = mr, mpb = new MaterialPropertyBlock() };
        }

        private DuelDebrisStrike CreateDuelDebrisStrike(int idx)
        {
            var root = new GameObject($"DuelDebrisStrike_{idx}");
            root.transform.SetParent(_root, false);

            var chunkGo = new GameObject("Chunk");
            chunkGo.transform.SetParent(root.transform, false);
            chunkGo.AddComponent<MeshFilter>().sharedMesh = detritusChunkMesh != null ? detritusChunkMesh : sphereMesh;
            var chunkMr = chunkGo.AddComponent<MeshRenderer>();
            Material chunkMat = CreateTransparentUnlit(PrimordiaPalette.Hex("#8B5A2B"));
            if (chunkMat != null)
            {
                chunkMat.SetColor("_BaseColor", Color.Lerp(PrimordiaPalette.AnomalocarisGold, PrimordiaPalette.PredatorCrimson, 0.35f));
                chunkMat.renderQueue = 3015;
            }
            chunkMr.sharedMaterial = chunkMat != null ? chunkMat : predatorMaterial;
            chunkMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;

            var warnGo = new GameObject("Telegraph");
            warnGo.transform.SetParent(root.transform, false);
            warnGo.AddComponent<MeshFilter>().sharedMesh = discMesh;
            var warnMr = warnGo.AddComponent<MeshRenderer>();
            Material warnMat = CreateTransparentUnlit(new Color(0.86f, 0.34f, 0.14f, 0.32f));
            if (warnMat != null)
            {
                if (_debrisTelegraphTex == null)
                    _debrisTelegraphTex = CreateOrganicTelegraphTexture(128);
                warnMat.SetTexture("_BaseMap", _debrisTelegraphTex);
            }
            warnMr.sharedMaterial = warnMat;
            warnMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            warnMr.receiveShadows = false;

            root.SetActive(false);
            return new DuelDebrisStrike
            {
                root = root,
                chunkTf = chunkGo.transform,
                chunkMr = chunkMr,
                chunkMat = chunkMat,
                warnGo = warnGo,
                warnTf = warnGo.transform,
                warnMat = warnMat
            };
        }

        private static Texture2D CreateOrganicTelegraphTexture(int size)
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
                    float r = Mathf.Sqrt(r2);
                    float ang = Mathf.Atan2(ny, nx);
                    float gauss = Mathf.Exp(-4.2f * r2) * Mathf.Clamp01(1f - r2 / 0.96f);
                    float streak = 0.72f
                        + 0.18f * Mathf.Sin(ang * 5f + r * 6.5f)
                        + 0.10f * Mathf.Cos(ang * 9f - r * 4.2f);
                    float dustRim = Mathf.Exp(-14f * (r - 0.56f) * (r - 0.56f)) * 0.28f;
                    float a = Mathf.Clamp01((gauss + dustRim) * streak);
                    cols[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(cols);
            tex.Apply(false, true);
            return tex;
        }

        private static Material CreateTransparentUnlit(Color c)
        {
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlit == null) return null;
            var m = new Material(unlit);
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Surface", 1f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = 3020;
            return m;
        }

        // ------------------------------------------------------------------ Configuracion por Era

        public void ConfigureForScale(int scaleIndex, ScaleConfig cfg)
        {
            EnsureInitialized();
            _scaleIndex = Mathf.Max(1, scaleIndex);
            _cfg = cfg;
            EraElapsedSeconds = 0f;
            TotalHeavyFootstepsDebug = 0;
            LastFootstepQuakeIntensityDebug = 0f;
            TotalColossusQuakesDebug = 0;
            TotalQuakeRocksLaunchedDebug = 0;
            TotalColossalTrufflesCollectedDebug = 0;
            TotalVenomTicksHitDebug = 0;
            LastDuelDebrisOriginDebug = Vector3.zero;
            _leviathanNotifiedThisEra = false;
            _targetActiveFromTimer = 2;
            ResetLeviathanDuelState();

            for (int i = 0; i < _orbs.Count; i++)
                DeactivateOrb(_orbs[i]);

            for (int i = 0; i < _stickyWebs.Count; i++)
            {
                _stickyWebs[i].active = false;
                if (_stickyWebs[i].go != null) _stickyWebs[i].go.SetActive(false);
            }

            for (int i = 0; i < _leviathans.Count; i++)
            {
                _leviathans[i].active = false;
                _leviathans[i].respawnTimer = 0f;
                _leviathans[i].root.SetActive(false);
                if (_leviathans[i].areaFieldGo != null)
                    _leviathans[i].areaFieldGo.SetActive(false);
                if (_leviathans[i].quakeCrackTf != null)
                    _leviathans[i].quakeCrackTf.gameObject.SetActive(false);
                if (_leviathans[i].hpBarRoot != null)
                    _leviathans[i].hpBarRoot.SetActive(false);
            }

            int eraMax = MaxPredatorsForScale;
            for (int i = 0; i < _predators.Count; i++)
            {
                RegularPredator rp = _predators[i];
                rp.warnLine.gameObject.SetActive(false);
                AssignSpeciesRig(rp, i);

                if (i < _targetActiveFromTimer && i < eraMax)
                    SpawnPredator(rp, RandomPointInHuntBand());
                else
                {
                    rp.state = PredState.Dead;
                    rp.timer = float.MaxValue;
                    rp.root.SetActive(false);
                }
            }
        }

        private void AssignSpeciesRig(RegularPredator rp, int slotIdx)
        {
            EraPredatorProfile prof = GetEraProfile(_scaleIndex);
            bool alt = (slotIdx % 2) == 1;
            rp.species = alt ? prof.speciesOdd : prof.speciesEven;

            rp.phageRig.SetActive(rp.species == RegularSpecies.Phage);
            rp.amoebaRig.SetActive(rp.species == RegularSpecies.Amoeba);
            rp.chaetRig.SetActive(rp.species == RegularSpecies.Chaetognath);
            rp.hydraRig.SetActive(rp.species == RegularSpecies.Hydra);
            if (rp.scolopendraRig != null) rp.scolopendraRig.SetActive(rp.species == RegularSpecies.Scolopendra);
            if (rp.arachnidRig != null) rp.arachnidRig.SetActive(rp.species == RegularSpecies.AshArachnid);
            Array.Clear(rp.chaetSegmentYaws, 0, rp.chaetSegmentYaws.Length);
        }

        private int MaxPredatorsForScale => GetEraProfile(_scaleIndex).maxActive;
        private float SanctuaryRadius => (_cfg != null ? _cfg.zone1Radius : 10.5f) + 0.6f;
        public float GetRestorationPredatorSpeedMultiplier(Vector3 worldPos)
        {
            if (_scaleIndex < 3 || Scale3MycorrhizalRig.Instance == null || Scale3ChunkManager.Instance == null)
                return 1.0f;
            if (!Scale3ChunkManager.Instance.IsPositionInPurifiedInfluence(worldPos))
                return 1.0f;
            return Mathf.Max(0.79f, 1.0f - 0.03f * Scale3MycorrhizalRig.Instance.AwakeMotherNodeCount);
        }

        private float OuterRadius => (_scaleIndex >= 3 && Scale3ChunkManager.Instance != null)
            ? Scale3ChunkManager.WorldSoftBorder
            : ((_cfg != null ? _cfg.playableRadius : 26f) - 1.2f);
        private float PlaneY => _cfg != null ? _cfg.playPlaneHeight : 0.25f;
        private float GroundYAt(Vector3 pos) => PlaneY + TerrainRelief.GroundOffset(_scaleIndex, pos.x, pos.z);
        private float PredatorScale => GetEraProfile(_scaleIndex).predatorScale;
        private float PatrolSpeed => GetEraProfile(_scaleIndex).patrolSpeed;
        private float DetectRadius => GetEraProfile(_scaleIndex).detectRadius;
        private float LungeDistance => GetEraProfile(_scaleIndex).lungeDistance;
        private float ContactHitRadius => GetEraProfile(_scaleIndex).contactHitRadius;

        private string GetCodexId(RegularSpecies sp)
        {
            return sp switch
            {
                RegularSpecies.Amoeba => "p1_amoeba",
                RegularSpecies.Chaetognath => "p2_chaetognath",
                RegularSpecies.Hydra => "p2_hydra",
                RegularSpecies.Scolopendra => "p3_scolopendra",
                RegularSpecies.AshArachnid => "p3_arachnid",
                _ => "p1_phage"
            };
        }

        private static LeviathanProfile GetProfileForScale(int scaleIndex)
        {
            return GetEraProfile(scaleIndex).leviathan;
        }

        private Vector3 RandomPointInHuntBand()
        {
            if (_scaleIndex >= 3 && Scale3ChunkManager.Instance != null && PlayerOrganismController.Instance != null)
            {
                Vector3 pp = PlayerOrganismController.Instance.transform.position;
                for (int tries = 0; tries < 10; tries++)
                {
                    float a = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                    float d = UnityEngine.Random.Range(24f, 58f);
                    float wx = Mathf.Clamp(pp.x + Mathf.Cos(a) * d, -Scale3ChunkManager.WorldSoftBorder, Scale3ChunkManager.WorldSoftBorder);
                    float wz = Mathf.Clamp(pp.z + Mathf.Sin(a) * d, -Scale3ChunkManager.WorldSoftBorder, Scale3ChunkManager.WorldSoftBorder);
                    if (wx * wx + wz * wz >= 14f * 14f)
                        return new Vector3(wx, PlaneY, wz);
                }
                return new Vector3(Mathf.Clamp(pp.x + 32f, -Scale3ChunkManager.WorldSoftBorder, Scale3ChunkManager.WorldSoftBorder), PlaneY, pp.z);
            }
            float ang = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            float r = UnityEngine.Random.Range(SanctuaryRadius + 1.2f, Mathf.Max(SanctuaryRadius + 2f, OuterRadius));
            return new Vector3(Mathf.Cos(ang) * r, PlaneY, Mathf.Sin(ang) * r);
        }

        private void SpawnPredator(RegularPredator p, Vector3 pos)
        {
            p.state = PredState.Patrol;
            p.timer = 0f;
            p.attackCooldown = UnityEngine.Random.Range(1.0f, 2.5f);
            p.vulnerableTimer = 0f;
            p.keepAggressiveWhileVulnerable = false;
            p.stunTimer = 0f;
            p.venomSlowTimer = 0f;
            p.venomDamageAccum = 0f;
            p.bleedTimer = 0f;
            p.bleedTickTimer = 0f;
            p.bleedVfxTimer = 0f;
            p.bleedDps = 0f;
            p.electrolyticFearTimer = 0f;
            p.hitFlashTimer = 0f;
            p.hitSquashTimer = 0f;
            p.reactiveSlowTimer = 0f;
            p.corrosiveSlowTimer = 0f;
            p.swarmMarkedTimer = 0f;
            p.isotopeStacks = 0;
            p.isotopeTimer = 0f;
            p.venomTickCounter = 0;
            p.maxHp = _scaleIndex >= 3 ? 220f : 100f;
            p.currentHp = p.maxHp;
            p.wakeTimer = 0f;
            p.webDropTimer = UnityEngine.Random.Range(4.0f, 8.5f);
            p.velocity = Vector3.zero;
            p.vortexPull = Vector3.zero;
            p.stepPhase = 0f;
            p.lastTurnBias = 0f;
            p.actualForwardSpeedXZ = 0f;
            p.steerAvoidSign = 0;
            p.steerAvoidLockTimer = 0f;
            p.isDyingCollapse = false;
            p.deathCollapseTimer = 0f;
            p.deathCollapseDustDone = false;
            if (p.scolopendraLocomotion != null) p.scolopendraLocomotion.ResetGaitState();
            if (p.arachnidLocomotion != null) p.arachnidLocomotion.ResetGaitState();
            if (p.arachnidRig != null) p.arachnidRig.transform.localRotation = Quaternion.identity;
            if (p.scolopendraRig != null) p.scolopendraRig.transform.localRotation = Quaternion.identity;
            EnsurePredatorContactShadow(p);
            if (p.contactShadowTf != null) p.contactShadowTf.gameObject.SetActive(_scaleIndex >= 3);
            p.patrolTarget = RandomPointInHuntBand();
            p.tf.position = ClampToHuntBand(pos);
            p.tf.localScale = Vector3.one * PredatorScale;
            p.root.SetActive(true);
            ApplyPredatorVisual(p, 0f);
        }

        private Vector3 ClampToHuntBand(Vector3 pos)
        {
            if (_scaleIndex >= 3 && Scale3ChunkManager.Instance != null)
            {
                float bx = Mathf.Clamp(pos.x, -Scale3ChunkManager.WorldHalfExtent + 8f, Scale3ChunkManager.WorldHalfExtent - 8f);
                float bz = Mathf.Clamp(pos.z, -Scale3ChunkManager.WorldHalfExtent + 8f, Scale3ChunkManager.WorldHalfExtent - 8f);
                Vector2 safe = new Vector2(bx, bz);
                if (safe.magnitude < 12f)
                {
                    safe = safe.sqrMagnitude > 0.001f ? safe.normalized * 12f : new Vector2(12f, 0f);
                    bx = safe.x; bz = safe.y;
                }
                return new Vector3(bx, PlaneY, bz);
            }
            Vector2 xz = new Vector2(pos.x, pos.z);
            float r = xz.magnitude;
            if (r < 0.001f) xz = new Vector2(1f, 0f) * SanctuaryRadius;
            else if (r < SanctuaryRadius) xz = xz / r * SanctuaryRadius;
            else if (r > OuterRadius) xz = xz / r * OuterRadius;
            return new Vector3(xz.x, PlaneY, xz.y);
        }

        private Vector3 ClampToProvokedHuntBand(Vector3 pos)
        {
            if (_scaleIndex >= 3 && Scale3ChunkManager.Instance != null)
            {
                float bx = Mathf.Clamp(pos.x, -Scale3ChunkManager.WorldSoftBorder, Scale3ChunkManager.WorldSoftBorder);
                float bz = Mathf.Clamp(pos.z, -Scale3ChunkManager.WorldSoftBorder, Scale3ChunkManager.WorldSoftBorder);
                return new Vector3(bx, pos.y, bz);
            }
            float minR = SanctuaryRadius + 1.5f;
            float maxR = Mathf.Max(minR + 1.0f, OuterRadius);
            Vector2 xz = new Vector2(pos.x, pos.z);
            float r = xz.magnitude;
            if (r < 0.001f) xz = new Vector2(1f, 0f) * minR;
            else if (r < minR) xz = xz / r * minR;
            else if (r > maxR) xz = xz / r * maxR;
            return new Vector3(xz.x, pos.y, xz.y);
        }

        /// <summary>F6 (Director): invoca o reposiciona un depredador regular en zona media.</summary>
        public void SpawnOrSummonNearMidZone()
        {
            EnsureInitialized();
            if (_cfg == null && ScaleSpaceManager.Instance != null && ScaleSpaceManager.Instance.ActiveRig != null)
                ConfigureForScale(ScaleSpaceManager.Instance.ActiveScaleIndex, ScaleSpaceManager.Instance.ActiveRig.Config);

            Vector3 playerPos = PlayerOrganismController.Instance != null ? PlayerOrganismController.Instance.transform.position : Vector3.zero;
            Vector2 dir = new Vector2(playerPos.x, playerPos.z);
            if (dir.sqrMagnitude < 0.01f) dir = new Vector2(1f, 0f);
            dir.Normalize();
            float midR = Mathf.Lerp(SanctuaryRadius + 1.5f, OuterRadius, 0.35f);
            Vector3 target = new Vector3(dir.x * midR, PlaneY, dir.y * midR);

            int maxForEra = MaxPredatorsForScale;
            RegularPredator chosen = null;
            for (int i = 0; i < maxForEra && i < _predators.Count; i++)
            {
                if (_predators[i].state == PredState.Dead) { chosen = _predators[i]; break; }
            }
            if (chosen == null && _predators.Count > 0) chosen = _predators[0];
            if (chosen == null) return;

            SpawnPredator(chosen, target + new Vector3(UnityEngine.Random.Range(-1.5f, 1.5f), 0f, UnityEngine.Random.Range(-1.5f, 1.5f)));
            chosen.attackCooldown = 0.5f;
        }

        /// <summary>F5 (Director): invoca al instante un Leviatan de la siguiente Era.</summary>
        public bool SpawnLeviathanDebug()
        {
            EnsureInitialized();
            if (_cfg == null && ScaleSpaceManager.Instance != null && ScaleSpaceManager.Instance.ActiveRig != null)
                ConfigureForScale(ScaleSpaceManager.Instance.ActiveScaleIndex, ScaleSpaceManager.Instance.ActiveRig.Config);

            for (int i = 0; i < _leviathans.Count; i++)
            {
                if (!_leviathans[i].active)
                    return ActivateLeviathan(_leviathans[i], UnityEngine.Random.Range(0f, Mathf.PI * 2f));
            }
            return ActivateLeviathan(_leviathans[0], UnityEngine.Random.Range(0f, Mathf.PI * 2f));
        }

        public bool TryGetNearestActiveLeviathanDistance(Vector3 fromPos, out float distXZ, out Vector3 worldPos)
        {
            distXZ = float.MaxValue;
            worldPos = Vector3.zero;
            bool found = false;
            Vector2 fXZ = new Vector2(fromPos.x, fromPos.z);
            for (int i = 0; i < _leviathans.Count; i++)
            {
                LeviathanActor act = _leviathans[i];
                if (!act.active || act.isDyingCollapse || act.tf == null) continue;
                float d = Vector2.Distance(fXZ, new Vector2(act.tf.position.x, act.tf.position.z));
                if (d < distXZ)
                {
                    distXZ = d;
                    worldPos = act.tf.position;
                    found = true;
                }
            }
            return found;
        }

        public void GetNearbyActiveEnemyPositions(Vector3 origin, float maxRadius, List<Vector3> outPositions)
        {
            if (outPositions == null) return;
            Vector2 oXZ = new Vector2(origin.x, origin.z);
            for (int i = 0; i < _predators.Count; i++)
            {
                RegularPredator p = _predators[i];
                if (p.state == PredState.Dead || p.isDyingCollapse || p.root == null || !p.root.activeSelf || p.tf == null) continue;
                if (Vector2.Distance(oXZ, new Vector2(p.tf.position.x, p.tf.position.z)) <= maxRadius)
                    outPositions.Add(p.tf.position + Vector3.up * 0.55f);
            }
            for (int i = 0; i < _leviathans.Count; i++)
            {
                LeviathanActor act = _leviathans[i];
                if (!act.active || act.isDyingCollapse || act.tf == null) continue;
                float pad = act.profile != null ? act.profile.contactRadius * 0.5f : 2.5f;
                if (Vector2.Distance(oXZ, new Vector2(act.tf.position.x, act.tf.position.z)) <= maxRadius + pad)
                    outPositions.Add(act.tf.position + Vector3.up * 1.35f);
            }
        }

        public void GetActiveLeviathanPositions(List<Vector3> buffer)
        {
            if (buffer == null) return;
            for (int i = 0; i < _leviathans.Count; i++)
            {
                if (_leviathans[i].active && _leviathans[i].tf != null)
                    buffer.Add(_leviathans[i].tf.position);
            }
        }

        public void GetActiveRegularPredatorPositions(List<Vector3> buffer)
        {
            if (buffer == null) return;
            for (int i = 0; i < _predators.Count; i++)
            {
                RegularPredator p = _predators[i];
                if (p.state != PredState.Dead && !p.isDyingCollapse && p.root != null && p.root.activeSelf && p.tf != null)
                    buffer.Add(p.tf.position);
            }
        }

        public void GetActiveLeviathanPushZones(List<Vector4> buffer)
        {
            if (buffer == null) return;
            for (int i = 0; i < _leviathans.Count; i++)
            {
                LeviathanActor act = _leviathans[i];
                if (!act.active || act.tf == null) continue;
                Vector3 wp = act.tf.position;
                float r = act.profile != null ? act.profile.contactRadius * 1.65f : 7.5f;
                float weight = 1.8f;
                if (act.areaChargeTimer > 0f || act.areaDischargeTimer > 0f)
                {
                    r = Mathf.Max(r, act.areaRadius * 0.92f);
                    weight = act.areaDischargeTimer > 0f ? 2.6f : 1.9f;
                }
                buffer.Add(new Vector4(wp.x, wp.z, r, weight));
            }
        }

        public bool TriggerLeviathanAreaNowDebug()
        {
            if (_leviathans.Count == 0) return false;
            LeviathanActor target = null;
            for (int i = 0; i < _leviathans.Count; i++)
            {
                if (_leviathans[i].active) { target = _leviathans[i]; break; }
            }
            if (target == null)
            {
                SpawnLeviathanDebug();
                target = _leviathans[0];
            }
            if (target == null || !target.active) return false;

            if (target.profile != null && target.profile.isColossusQuadruped)
            {
                if (target.areaFieldGo != null) target.areaFieldGo.SetActive(false);
                target.areaCooldown = 0f;
                target.areaChargeTimer = 1.15f;
                target.areaDischargeTimer = 0f;
                target.areaDamageApplied = false;
                PrimordiaAudio.Instance?.PlayColossusQuakeTelegraph();
                return true;
            }

            target.areaCooldown = 0f;
            target.areaChargeTimer = 2.4f;
            target.areaDischargeTimer = 0f;
            target.areaDamageApplied = false;
            PrimordiaAudio.Instance?.PlayLeviathanCharge();
            return true;
        }

        public bool TriggerColossusQuakeDebug(bool immediateImpact = false)
        {
            if (_scaleIndex < 3) return false;
            LeviathanActor target = null;
            for (int i = 0; i < _leviathans.Count; i++)
            {
                if (_leviathans[i].active && _leviathans[i].profile != null && _leviathans[i].profile.isColossusQuadruped)
                {
                    target = _leviathans[i];
                    break;
                }
            }
            if (target == null)
            {
                SpawnLeviathanDebug();
                for (int i = 0; i < _leviathans.Count; i++)
                    if (_leviathans[i].active) { target = _leviathans[i]; break; }
            }
            if (target == null || !target.active) return false;

            if (target.areaFieldGo != null) target.areaFieldGo.SetActive(false);
            if (immediateImpact)
            {
                target.areaChargeTimer = 0f;
                target.quakeImpactTimer = 0f;
                target.quakePitchOffset = 0f;
                target.quakeLiftY = 0f;
                TriggerColossusSeismicSlam(target, PlayerOrganismController.Instance,
                    PlayerOrganismController.Instance != null ? PlayerOrganismController.Instance.transform.position : Vector3.zero,
                    false);
                target.quakeRecoverTimer = 0.35f;
                ApplyColossusGroundedPose(target, 0.016f, isCorpse: false);
                return true;
            }
            target.areaCooldown = 0f;
            target.areaChargeTimer = 0.58f;
            target.quakeImpactTimer = 0f;
            target.quakeRecoverTimer = 0f;
            target.areaDischargeTimer = 0f;
            target.areaDamageApplied = false;
            PrimordiaAudio.Instance?.PlayColossusQuakeTelegraph();
            return true;
        }

        private bool ActivateLeviathan(LeviathanActor act, float startAngle)
        {
            if (act == null || _cfg == null) return false;
            LeviathanProfile prof = GetProfileForScale(_scaleIndex);
            act.profile = prof;
            act.active = true;
            act.angle = startAngle;
            act.angularSpeed = prof.cruiseSpeed / Mathf.Max(10f, (_cfg.zone1Radius + OuterRadius) * 0.52f);
            act.wakeTimer = 0f;
            act.areaRadius = prof.isColossusQuadruped ? 16.5f : (prof.isSegmentedArthropod ? 15.8f : 14.2f);
            act.areaCooldown = UnityEngine.Random.Range(12f, 16f);
            act.areaChargeTimer = 0f;
            act.areaDischargeTimer = 0f;
            act.areaDamageApplied = false;
            act.overloadTimer = 0f;
            act.maxHp = _scaleIndex >= 3 ? 2650f : (_scaleIndex >= 2 ? 1200f : 900f);
            act.currentHp = act.maxHp;
            act.hitFlashTimer = 0f;
            act.hitSquashTimer = 0f;
            act.bleedTimer = 0f;
            act.bleedTickTimer = 0f;
            act.bleedVfxTimer = 0f;
            act.bleedDps = 0f;
            act.swarmMarkedTimer = 0f;
            act.isotopeStacks = 0;
            act.isotopeTimer = 0f;
            act.venomTickCounter = 0;
            act.pendingDeathTruffleCount = 0;
            act.dashHitCooldown = 0f;
            act.symbiontNibbleTimer = 0.5f;
            act.respawnTimer = 0f;
            act.lastSpeedMultiplier = 1.0f;
            act.lastEffectiveSpeed = prof.cruiseSpeed;
            act.proximityFade = 0f;
            act.isProvokedByPlayer = false;
            act.damagedByPlayer = false;
            act.attackCooldown = UnityEngine.Random.Range(5.5f, 7.0f);
            act.telegraphTimer = 0f;
            act.lungeTimer = 0f;
            act.calmRetreatTimer = 0f;
            act.footstepTimer = prof.hasHeavyFootsteps ? prof.footstepInterval * 0.45f : 0f;
            act.footstepLegIndex = 0;
            ResetLeviathanVisualPose(act);
            if (act.areaFieldGo != null) act.areaFieldGo.SetActive(false);
            if (act.quakeCrackTf != null) act.quakeCrackTf.gameObject.SetActive(false);
            if (act.hpBarRoot != null) act.hpBarRoot.SetActive(false);
            for (int tr = 0; tr < act.colossusTruffles.Length; tr++)
            {
                act.colossusTruffleReady[tr] = prof.isColossusQuadruped;
                act.colossusTruffleTimers[tr] = 0f;
                if (act.colossusTruffles[tr] != null)
                    act.colossusTruffles[tr].gameObject.SetActive(prof.isColossusQuadruped);
            }

            bool showMedusa = !prof.isSegmentedArthropod && !prof.isColossusQuadruped;
            act.medusaRig.SetActive(showMedusa);
            act.arthropodRig.SetActive(prof.isSegmentedArthropod);
            for (int p = 0; p < act.plates.Length; p++)
                if (act.plates[p] != null) act.plates[p].gameObject.SetActive(prof.isSegmentedArthropod);
            if (act.colossusRig != null) act.colossusRig.SetActive(prof.isColossusQuadruped);

            Vector3 spawnPos = EvaluateLeviathanPath(act, startAngle);
            act.tf.position = spawnPos;
            act.tf.localScale = Vector3.one * prof.baseScale;
            for (int h = 0; h < act.trailHistory.Length; h++)
                act.trailHistory[h] = spawnPos;
            act.historyHead = 0;
            act.root.SetActive(true);

            Color initPrim = prof.isColossusQuadruped
                ? PrimordiaPalette.Leviathan3Moss
                : (prof.isSegmentedArthropod ? PrimordiaPalette.Leviathan2Shell : PrimordiaPalette.Leviathan1Bell);
            Color initRib = prof.isColossusQuadruped
                ? PrimordiaPalette.Leviathan3Glow
                : (prof.isSegmentedArthropod ? PrimordiaPalette.Leviathan2Glow : PrimordiaPalette.Leviathan1Rib);
            Color initTrim = prof.isColossusQuadruped
                ? PrimordiaPalette.MycelialVein
                : (prof.isSegmentedArthropod ? PrimordiaPalette.Leviathan2Trim : PrimordiaPalette.Leviathan1Tentacle);
            act.rollDeg = 0f;
            act.pitchDeg = 0f;
            act.animRateMult = 1f;
            act.spineArchAmp = 0f;
            act.corpseDecay01 = 0f;
            AnimateLeviathanRig(act, 0.016f, initPrim, initRib, initTrim, false);

            BiologicalCodex.Discover(prof.codexId);
            PrimordiaAudio.Instance?.PlayLeviathanCall();

            string levDiscId = _scaleIndex == 1 ? "Leviathan_Era1" : (_scaleIndex == 2 ? "Leviathan_Era2" : null);
            if (!string.IsNullOrEmpty(levDiscId))
                DiscoverySpotlightManager.Instance?.RequestDiscovery(levDiscId, act.tf);

            if (!_leviathanNotifiedThisEra)
            {
                _leviathanNotifiedThisEra = true;
                string locName = GetLocalizedLeviathanName(act);
                LeviathanEntered?.Invoke(Primordia.Core.LocalizationManager.Format("toast.leviathan_entered", locName), locName);
            }
            return true;
        }

        private static float GetIsotopeDamageMultiplier(int stacks) => 1.0f + Mathf.Clamp(stacks, 0, 5) * 0.08f;

        private void EnsureKeystoneVfxPools()
        {
            if (_voltaicArcs.Count == 0)
            {
                Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
                if (_voltaicArcMat == null && unlit != null)
                {
                    _voltaicArcMat = new Material(unlit);
                    _voltaicArcMat.SetColor("_BaseColor", PrimordiaPalette.Hex("#8BFF5C"));
                }
                for (int i = 0; i < 4; i++)
                {
                    var go = new GameObject($"__VoltaicArc_{i}");
                    if (_root != null) go.transform.SetParent(_root, false);
                    var lr = go.AddComponent<LineRenderer>();
                    lr.positionCount = 5;
                    lr.useWorldSpace = true;
                    lr.startWidth = 0.14f;
                    lr.endWidth = 0.06f;
                    lr.sharedMaterial = _voltaicArcMat;
                    lr.shadowCastingMode = ShadowCastingMode.Off;
                    lr.receiveShadows = false;
                    go.SetActive(false);
                    _voltaicArcs.Add(new VoltaicArcVfx { lr = lr });
                }
            }
            if (_quakeSlamRings.Count == 0)
            {
                if (_quakeRingMesh == null) _quakeRingMesh = ProceduralSculptMeshFactory.CreateThinRingMesh(1.0f, 0.022f, 64);
                Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
                for (int i = 0; i < 2; i++)
                {
                    var go = new GameObject($"__QuakeSlamRing_{i}");
                    if (_root != null) go.transform.SetParent(_root, false);
                    go.AddComponent<MeshFilter>().sharedMesh = _quakeRingMesh;
                    var mr = go.AddComponent<MeshRenderer>();
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                    Material m = null;
                    if (unlit != null)
                    {
                        m = new Material(unlit);
                        m.SetColor("_BaseColor", new Color(0.788f, 0.290f, 0.282f, 0.85f));
                        m.SetFloat("_Surface", 1f);
                        m.SetOverrideTag("RenderType", "Transparent");
                        m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                        m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                        m.SetInt("_ZWrite", 0);
                        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                        m.renderQueue = 3015;
                        mr.sharedMaterial = m;
                    }
                    go.SetActive(false);
                    _quakeSlamRings.Add(new QuakeSlamRingVfx { go = go, mat = m });
                }
            }
        }

        private void SpawnVoltaicArc(Vector3 fromPos, Vector3 toPos)
        {
            EnsureKeystoneVfxPools();
            VoltaicArcVfx slot = null;
            for (int i = 0; i < _voltaicArcs.Count; i++)
            {
                if (!_voltaicArcs[i].lr.gameObject.activeSelf) { slot = _voltaicArcs[i]; break; }
            }
            if (slot == null) slot = _voltaicArcs[0];
            slot.remaining = 0.18f;
            Vector3 a = fromPos + Vector3.up * 0.9f;
            Vector3 b = toPos + Vector3.up * 0.9f;
            for (int k = 0; k < 5; k++)
            {
                float t = k / 4f;
                Vector3 pt = Vector3.Lerp(a, b, t);
                if (k > 0 && k < 4)
                    pt += new Vector3(UnityEngine.Random.Range(-0.45f, 0.45f), UnityEngine.Random.Range(-0.18f, 0.35f), UnityEngine.Random.Range(-0.45f, 0.45f));
                slot.lr.SetPosition(k, pt);
            }
            slot.lr.gameObject.SetActive(true);
        }

        private void SpawnQuakeSlamRing(Vector3 center, float radius)
        {
            EnsureKeystoneVfxPools();
            QuakeSlamRingVfx slot = _quakeSlamRings[0].active ? _quakeSlamRings[1] : _quakeSlamRings[0];
            slot.active = true;
            slot.elapsed = 0f;
            slot.duration = 0.45f;
            slot.targetRadius = radius;
            slot.go.transform.position = new Vector3(center.x, GroundYAt(center) + 0.16f, center.z);
            slot.go.transform.localScale = new Vector3(0.5f, 1f, 0.5f);
            slot.go.SetActive(true);
        }

        private void UpdateKeystoneVfx(float dt)
        {
            for (int i = 0; i < _voltaicArcs.Count; i++)
            {
                VoltaicArcVfx v = _voltaicArcs[i];
                if (v.lr == null || !v.lr.gameObject.activeSelf) continue;
                v.remaining -= dt;
                if (v.remaining <= 0f) v.lr.gameObject.SetActive(false);
            }
            for (int i = 0; i < _quakeSlamRings.Count; i++)
            {
                QuakeSlamRingVfx r = _quakeSlamRings[i];
                if (!r.active) continue;
                r.elapsed += dt;
                float u = Mathf.Clamp01(r.elapsed / Mathf.Max(0.05f, r.duration));
                if (u >= 1f)
                {
                    r.active = false;
                    if (r.go != null) r.go.SetActive(false);
                    continue;
                }
                float ease = 1f - Mathf.Pow(1f - u, 3f);
                float curR = Mathf.Lerp(0.8f, r.targetRadius, ease);
                r.go.transform.localScale = new Vector3(curR, 1f, curR);
                if (r.mat != null)
                    r.mat.SetColor("_BaseColor", new Color(0.788f, 0.290f, 0.282f, (1f - u) * 0.90f));
            }
        }

        public bool TryFindSwarmMarkedTarget(Vector3 fromPos, float maxRange, out Vector3 targetPos, out int regIdx, out int levIdx)
        {
            targetPos = Vector3.zero;
            regIdx = -1;
            levIdx = -1;
            float bestSqr = maxRange * maxRange;
            for (int i = 0; i < _predators.Count; i++)
            {
                RegularPredator p = _predators[i];
                if (p.state == PredState.Dead || p.isDyingCollapse || p.currentHp <= 0f || p.swarmMarkedTimer <= 0f || !p.root.activeSelf) continue;
                float sqr = (p.tf.position - fromPos).sqrMagnitude;
                if (sqr < bestSqr)
                {
                    bestSqr = sqr;
                    targetPos = p.tf.position;
                    regIdx = i;
                    levIdx = -1;
                }
            }
            if (_scaleIndex >= 3 && IsLeviathanDamageableNow)
            {
                for (int i = 0; i < _leviathans.Count; i++)
                {
                    LeviathanActor act = _leviathans[i];
                    if (!act.active || act.isDyingCollapse || act.currentHp <= 0f || act.swarmMarkedTimer <= 0f) continue;
                    float sqr = (act.tf.position - fromPos).sqrMagnitude;
                    if (sqr < bestSqr)
                    {
                        bestSqr = sqr;
                        targetPos = act.tf.position;
                        regIdx = -1;
                        levIdx = i;
                    }
                }
            }
            return regIdx >= 0 || levIdx >= 0;
        }

        public void ApplySymbioticSwarmBite(int regIdx, int levIdx, float damage)
        {
            if (PlayerOrganismController.IsSymbioticPacifistNow(EconomyManager.Instance, _scaleIndex))
                return;
            if (regIdx >= 0 && regIdx < _predators.Count)
            {
                RegularPredator p = _predators[regIdx];
                if (p.state == PredState.Dead || p.isDyingCollapse || p.currentHp <= 0f) return;
                float dmg = damage * GetIsotopeDamageMultiplier(p.isotopeStacks);
                p.currentHp = Mathf.Max(0f, p.currentHp - dmg);
                if (p.currentHp <= 0f) DevourPredator(p, killedByPlayer: false);
            }
            else if (levIdx >= 0 && levIdx < _leviathans.Count)
            {
                LeviathanActor act = _leviathans[levIdx];
                if (act.active && !act.isDyingCollapse && act.currentHp > 0f)
                    DamageLeviathan(act, damage, act.tf.position, isVortex: false, silent: true);
            }
        }

        public int ApplyCorrosivePocketTick(Vector3 center, float radius)
        {
            int hits = 0;
            Vector2 cXZ = new Vector2(center.x, center.z);
            float techRadMult = GetTechRadDamageMultiplier();
            for (int i = 0; i < _predators.Count; i++)
            {
                RegularPredator p = _predators[i];
                if (p.state == PredState.Dead || p.isDyingCollapse || p.currentHp <= 0f || !p.root.activeSelf || (TutorialHarmlessMode && p == _tutorialPhage)) continue;
                if (Vector2.Distance(cXZ, new Vector2(p.tf.position.x, p.tf.position.z)) > radius + 0.7f) continue;
                p.corrosiveSlowTimer = Mathf.Max(p.corrosiveSlowTimer, 0.9f);
                float dmg = 18f * GetIsotopeDamageMultiplier(p.isotopeStacks) * techRadMult;
                LastTechRadDamageDealtDebug = dmg;
                p.currentHp = Mathf.Max(0f, p.currentHp - dmg);
                if (p.currentHp <= 0f) DevourPredator(p);
                hits++;
            }
            if (IsLeviathanDamageableNow)
            {
                for (int i = 0; i < _leviathans.Count; i++)
                {
                    LeviathanActor act = _leviathans[i];
                    if (!act.active || act.isDyingCollapse || act.currentHp <= 0f) continue;
                    if (Vector2.Distance(cXZ, new Vector2(act.tf.position.x, act.tf.position.z)) <= radius + 3.0f)
                    {
                        float lDmg = 24f * techRadMult;
                        LastTechRadDamageDealtDebug = lDmg;
                        DamageLeviathan(act, lDmg, act.tf.position, isVortex: true, silent: true);
                        hits++;
                    }
                }
            }
            return hits;
        }

        private void TriggerArcDischargeFrom(Vector3 originPos, RegularPredator excludeReg, LeviathanActor excludeLev)
        {
            float bestDist = 6.5f;
            RegularPredator bestReg = null;
            LeviathanActor bestLev = null;
            Vector2 oXZ = new Vector2(originPos.x, originPos.z);

            for (int i = 0; i < _predators.Count; i++)
            {
                RegularPredator other = _predators[i];
                if (other == excludeReg || other.state == PredState.Dead || other.isDyingCollapse || other.currentHp <= 0f || !other.root.activeSelf) continue;
                float d = Vector2.Distance(oXZ, new Vector2(other.tf.position.x, other.tf.position.z));
                if (d < bestDist)
                {
                    bestDist = d;
                    bestReg = other;
                    bestLev = null;
                }
            }
            if (IsLeviathanDamageableNow)
            {
                for (int i = 0; i < _leviathans.Count; i++)
                {
                    LeviathanActor act = _leviathans[i];
                    if (act == excludeLev || !act.active || act.isDyingCollapse || act.currentHp <= 0f) continue;
                    float d = Mathf.Max(0f, Vector2.Distance(oXZ, new Vector2(act.tf.position.x, act.tf.position.z)) - 2.6f);
                    if (d < bestDist)
                    {
                        bestDist = d;
                        bestLev = act;
                        bestReg = null;
                    }
                }
            }

            float techRadMult = GetTechRadDamageMultiplier();
            if (bestReg != null)
            {
                TotalArcDischargesTriggeredDebug++;
                SpawnVoltaicArc(originPos, bestReg.tf.position);
                float arcDmg = 38f * GetIsotopeDamageMultiplier(bestReg.isotopeStacks) * techRadMult;
                LastTechRadDamageDealtDebug = arcDmg;
                bestReg.currentHp = Mathf.Max(0f, bestReg.currentHp - arcDmg);
                PopupRequested?.Invoke(LocalizationManager.Get("popup.arc_discharge"), bestReg.tf.position + Vector3.up * 1.55f, PrimordiaPalette.Hex("#8BFF5C"));
                if (bestReg.currentHp <= 0f) DevourPredator(bestReg);
            }
            else if (bestLev != null)
            {
                TotalArcDischargesTriggeredDebug++;
                SpawnVoltaicArc(originPos, bestLev.tf.position);
                float arcLevDmg = 62f * techRadMult;
                LastTechRadDamageDealtDebug = arcLevDmg;
                DamageLeviathan(bestLev, arcLevDmg, bestLev.tf.position, isVortex: true);
                PopupRequested?.Invoke(LocalizationManager.Get("popup.arc_discharge"), bestLev.tf.position + Vector3.up * 2.1f, PrimordiaPalette.Hex("#8BFF5C"));
            }
        }

        // ------------------------------------------------------------------ Habilidades [ESPACIO] Era II por Via

        public void TriggerSymbioticSwarmFrenzy(Vector3 center, float radius, float duration = 5.0f)
        {
            float reach = radius * 1.15f;
            Vector2 cXZ = new Vector2(center.x, center.z);
            for (int i = 0; i < _predators.Count; i++)
            {
                RegularPredator p = _predators[i];
                if (p.state == PredState.Dead || p.isDyingCollapse || !p.root.activeSelf) continue;
                if (Vector2.Distance(cXZ, new Vector2(p.tf.position.x, p.tf.position.z)) <= reach)
                    p.swarmMarkedTimer = Mathf.Max(p.swarmMarkedTimer, duration);
            }
            if (_scaleIndex >= 3 && IsLeviathanDamageableNow)
            {
                for (int i = 0; i < _leviathans.Count; i++)
                {
                    LeviathanActor act = _leviathans[i];
                    if (!act.active || act.tf == null) continue;
                    if (Vector2.Distance(cXZ, new Vector2(act.tf.position.x, act.tf.position.z)) <= reach + 3.0f)
                        act.swarmMarkedTimer = Mathf.Max(act.swarmMarkedTimer, duration);
                }
            }
        }

        public void TriggerSpineVolley(Vector3 center, float radius)
        {
            float reach = radius * 1.15f;
            EconomyManager eco = EconomyManager.Instance;
            Vector2 cXZ = new Vector2(center.x, center.z);
            int hits = 0;
            for (int i = 0; i < _predators.Count; i++)
            {
                RegularPredator p = _predators[i];
                if (p.state == PredState.Dead || p.isDyingCollapse || !p.root.activeSelf) continue;
                float d = Vector2.Distance(cXZ, new Vector2(p.tf.position.x, p.tf.position.z));
                if (d > reach) continue;

                // Hace vulnerables y devorables a los depredadores golpeados SIN quitarles la agresividad
                p.vulnerableTimer = VortexVulnerableSeconds;
                p.keepAggressiveWhileVulnerable = true;
                p.hitFlashTimer = 0.18f;
                p.hitSquashTimer = 0.18f;
                hits++;
                PopupRequested?.Invoke(Primordia.Core.LocalizationManager.Get("popup.vulnerable"), p.tf.position + Vector3.up * 1.2f, PrimordiaPalette.Hex("#D9534F"));
            }

            if (IsLeviathanDamageableNow)
            {
                float seiAmp = eco != null ? eco.SeismicAmpMultiplier : 1.0f;
                float spineDmg = (160f + (eco != null ? eco.VortexAbilityLevel * 28f : 28f)) * seiAmp;
                for (int i = 0; i < _leviathans.Count; i++)
                {
                    LeviathanActor act = _leviathans[i];
                    if (!act.active || act.tf == null) continue;
                    Vector3 targetPos = act.profile != null && act.profile.isColossusQuadruped
                        ? (act.colossusHeadTf != null ? act.colossusHeadTf.position : act.tf.position)
                        : (act.headTf != null ? act.headTf.position : act.tf.position);
                    float distCenter = Vector2.Distance(cXZ, new Vector2(act.tf.position.x, act.tf.position.z));
                    float distHead = Vector2.Distance(cXZ, new Vector2(targetPos.x, targetPos.z));
                    float pad = act.profile != null ? act.profile.contactRadius * 0.55f : 2.5f;
                    if (Mathf.Min(distCenter, distHead) <= reach + pad)
                    {
                        act.hitSquashTimer = 0.18f;
                        DamageLeviathan(act, spineDmg, targetPos, isVortex: true);
                        hits++;
                    }
                }
            }
            if (hits > 0)
            {
                PrimordiaGameController.Instance?.TriggerMicroHitstop(0.026f);
                OrbitalCameraRig.Instance?.AddCameraShake(0.15f, 0.13f);
            }
        }

        public void TriggerElectrolyticPulse(Vector3 center, float radius)
        {
            float reach = radius * 1.15f;
            EconomyManager eco = EconomyManager.Instance;
            bool hasIsotope = eco != null && eco.HasKeystone("ks_rad_isotope_overload");
            Vector2 cXZ = new Vector2(center.x, center.z);
            for (int i = 0; i < _predators.Count; i++)
            {
                RegularPredator p = _predators[i];
                if (p.state == PredState.Dead || p.isDyingCollapse || !p.root.activeSelf) continue;
                float d = Vector2.Distance(cXZ, new Vector2(p.tf.position.x, p.tf.position.z));
                if (d > reach) continue;

                p.stunTimer = Mathf.Max(p.stunTimer, 1.2f);
                p.state = PredState.Recover;
                p.timer = Mathf.Max(p.timer, 1.2f);
                p.hitFlashTimer = 0.18f;
                p.hitSquashTimer = 0.16f;
                if (p.warnLine != null) p.warnLine.gameObject.SetActive(false);
                if (hasIsotope) { p.isotopeStacks = Mathf.Min(5, p.isotopeStacks + 1); p.isotopeTimer = 6.0f; }
                PopupRequested?.Invoke(Primordia.Core.LocalizationManager.Get("popup.stunned"), p.tf.position + Vector3.up * 1.35f, PrimordiaPalette.Hex("#38E8FF"));
            }
            // Era II: Pulso Electrolitico NO hiere Colosos
        }

        // ------------------------------------------------------------------ Habilidades Asimetricas Era III por Via

        public int TriggerEra3SpineBarrage(Vector3 origin, Vector3 forward, float range, float coneHalfAngleDeg, int abilityLevel)
        {
            Vector3 fwd = new Vector3(forward.x, 0f, forward.z);
            if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
            fwd.Normalize();
            float minDot = Mathf.Cos(coneHalfAngleDeg * Mathf.Deg2Rad);
            EconomyManager eco = EconomyManager.Instance;
            float seiAmp = eco != null ? eco.SeismicAmpMultiplier : 1.0f;
            float directDmg = (58f + abilityLevel * 14f) * seiAmp;
            float bleedDps = (16f + abilityLevel * 4f) * seiAmp;
            int hits = 0;

            for (int i = 0; i < _predators.Count; i++)
            {
                RegularPredator p = _predators[i];
                if (p.state == PredState.Dead || p.isDyingCollapse || p.currentHp <= 0f || !p.root.activeSelf || (TutorialHarmlessMode && p == _tutorialPhage)) continue;
                Vector3 to = p.tf.position - origin;
                to.y = 0f;
                float d = to.magnitude;
                float bodyPad = p.species == RegularSpecies.Scolopendra ? 1.8f : 1.0f;
                if (d > range + bodyPad) continue;
                if (d > bodyPad + 0.6f && Vector3.Dot(fwd, to / d) < minDot) continue;

                p.bleedTickTimer = p.bleedTimer > 0f ? Mathf.Min(p.bleedTickTimer, 0.45f) : 0.45f;
                p.bleedTimer = 4.0f;
                p.bleedDps = bleedDps;
                p.hitFlashTimer = 0.18f;
                p.hitSquashTimer = 0.18f;
                p.vulnerableTimer = Mathf.Max(p.vulnerableTimer, VortexVulnerableSeconds);
                p.keepAggressiveWhileVulnerable = true;
                float finalDmg = directDmg * GetIsotopeDamageMultiplier(p.isotopeStacks);
                p.currentHp = Mathf.Max(0f, p.currentHp - finalDmg);
                PopupRequested?.Invoke(LocalizationManager.Get("popup.bleed"), p.tf.position + Vector3.up * 1.45f, PrimordiaPalette.Hex("#D9534F"));
                if (p.currentHp <= 0f) DevourPredator(p, killedByPlayer: true);
                hits++;
            }

            if (IsLeviathanDamageableNow)
            {
                for (int i = 0; i < _leviathans.Count; i++)
                {
                    LeviathanActor act = _leviathans[i];
                    if (!act.active || act.isDyingCollapse || act.currentHp <= 0f || act.tf == null) continue;
                    Vector3 to = act.tf.position - origin;
                    to.y = 0f;
                    float d = to.magnitude;
                    float pad = act.profile != null ? act.profile.contactRadius * 0.65f : 3.5f;
                    bool headHit = false;
                    if (act.colossusHeadTf != null)
                    {
                        Vector3 toH = act.colossusHeadTf.position - origin;
                        toH.y = 0f;
                        float dH = toH.magnitude;
                        headHit = dH <= range + 2.2f && (dH <= 2.4f || Vector3.Dot(fwd, toH / dH) >= minDot - 0.12f);
                    }
                    bool centerHit = d <= range + pad && (d <= pad + 1.5f || Vector3.Dot(fwd, to / Mathf.Max(0.01f, d)) >= minDot - 0.12f);
                    if (!centerHit && !headHit) continue;

                    act.bleedTickTimer = act.bleedTimer > 0f ? Mathf.Min(act.bleedTickTimer, 0.45f) : 0.45f;
                    act.bleedTimer = 4.0f;
                    act.bleedDps = bleedDps * 1.6f;
                    act.hitSquashTimer = 0.18f;
                    DamageLeviathan(act, directDmg * 2.1f, act.tf.position, isVortex: true);
                    hits++;
                }
            }
            if (hits > 0)
            {
                PrimordiaGameController.Instance?.TriggerMicroHitstop(0.028f);
                OrbitalCameraRig.Instance?.AddCameraShake(0.18f, 0.14f);
            }
            return hits;
        }

        public int TotalStickyWebsTornDebug { get; private set; }
        public int LastEmLandingStunnedCountDebug { get; private set; }

        public int GetBleedingTargetsNear(Vector3 playerPos, float maxRadius, Vector3[] outPositions, int maxCount)
        {
            if (outPositions == null || maxCount <= 0) return 0;
            int found = 0;
            float maxRangeSq = maxRadius * maxRadius;
            for (int i = 0; i < _predators.Count && found < maxCount; i++)
            {
                RegularPredator p = _predators[i];
                if (p.state == PredState.Dead || p.isDyingCollapse || !p.root.activeSelf || p.bleedTimer <= 0f) continue;
                float dx = p.tf.position.x - playerPos.x;
                float dz = p.tf.position.z - playerPos.z;
                if (dx * dx + dz * dz <= maxRangeSq)
                    outPositions[found++] = p.tf.position + Vector3.up * 0.65f;
            }
            for (int i = 0; i < _leviathans.Count && found < maxCount; i++)
            {
                LeviathanActor act = _leviathans[i];
                if (!act.active || act.isDyingCollapse || act.bleedTimer <= 0f || act.tf == null) continue;
                float dx = act.tf.position.x - playerPos.x;
                float dz = act.tf.position.z - playerPos.z;
                if (dx * dx + dz * dz <= maxRangeSq)
                    outPositions[found++] = act.tf.position + Vector3.up * 1.45f;
            }
            return found;
        }

        public int TearStickyWebsByPredatoryDashAt(Vector3 center, float radius)
        {
            int removed = 0;
            Vector2 cXZ = new Vector2(center.x, center.z);
            for (int i = 0; i < _stickyWebs.Count; i++)
            {
                StickyWeb w = _stickyWebs[i];
                if (!w.active) continue;
                if (Vector2.Distance(cXZ, new Vector2(w.pos.x, w.pos.z)) <= w.radius + radius)
                {
                    w.active = false;
                    if (w.go != null) w.go.SetActive(false);
                    ShockwavePulseEffect.Instance?.SpawnWebTearBurst(w.pos);
                    removed++;
                    TotalStickyWebsTornDebug++;
                }
            }
            return removed;
        }

        public int ApplyElectromagneticStunInRadius(Vector3 center, float radius, float duration = 1.0f)
        {
            int count = 0;
            float rSq = radius * radius;
            for (int i = 0; i < _predators.Count; i++)
            {
                RegularPredator p = _predators[i];
                if (p.state == PredState.Dead || p.isDyingCollapse || p.currentHp <= 0f || !p.root.activeSelf) continue;
                float dx = p.tf.position.x - center.x;
                float dz = p.tf.position.z - center.z;
                if (dx * dx + dz * dz <= rSq)
                {
                    p.stunTimer = Mathf.Max(p.stunTimer, duration);
                    p.state = PredState.Recover;
                    p.timer = Mathf.Max(p.timer, duration);
                    p.hitFlashTimer = 0.22f;
                    if (p.warnLine != null) p.warnLine.gameObject.SetActive(false);
                    count++;
                }
            }
            LastEmLandingStunnedCountDebug = count;
            return count;
        }

        public bool IsPlayerOnOrAboveColossusBack(Vector3 playerPos, out Vector3 colossusCenter)
        {
            colossusCenter = Vector3.zero;
            for (int i = 0; i < _leviathans.Count; i++)
            {
                LeviathanActor act = _leviathans[i];
                if (!act.active || act.isDyingCollapse || act.tf == null || act.profile == null || !act.profile.isColossusQuadruped)
                    continue;
                float dx = playerPos.x - act.tf.position.x;
                float dz = playerPos.z - act.tf.position.z;
                if (dx * dx + dz * dz <= 5.5f * 5.5f && playerPos.y >= GroundYAt(act.tf.position) + 0.85f)
                {
                    colossusCenter = act.tf.position;
                    return true;
                }
            }
            return false;
        }

        public Vector3 ForceSpawnAndBleedPredatorForQADebug(Vector3 worldPos)
        {
            if (_predators.Count == 0) return Vector3.zero;
            RegularPredator p = _predators[0];
            p.root.SetActive(true);
            worldPos.y = GroundYAt(worldPos);
            p.tf.position = worldPos;
            p.state = PredState.Patrol;
            p.isDyingCollapse = false;
            p.currentHp = 200f;
            p.bleedTimer = 5.0f;
            p.bleedTickTimer = 0.45f;
            return worldPos;
        }

        public void SpawnStickyWebForQADebug(Vector3 worldPos, float radius = 2.6f)
        {
            if (_stickyWebs.Count == 0) return;
            StickyWeb w = _stickyWebs[0];
            worldPos.y = GroundYAt(worldPos) + 0.08f;
            w.pos = worldPos;
            w.radius = radius;
            w.active = true;
            w.life = 20f;
            if (w.go != null)
            {
                w.go.transform.position = worldPos;
                w.go.transform.localScale = new Vector3(radius * 2f, 1f, radius * 2f);
                w.go.SetActive(true);
            }
        }

        public Vector3 EnsureColossusNearPosForQADebug(Vector3 worldPos)
        {
            for (int i = 0; i < _leviathans.Count; i++)
            {
                LeviathanActor act = _leviathans[i];
                if (act.profile != null && act.profile.isColossusQuadruped && act.tf != null)
                {
                    act.active = true;
                    act.isDyingCollapse = false;
                    worldPos.y = GroundYAt(worldPos);
                    act.tf.position = worldPos;
                    if (act.root != null) act.root.SetActive(true);
                    return worldPos;
                }
            }
            return Vector3.zero;
        }

        public bool IsMovingTowardBleedingPrey(Vector3 playerPos, Vector3 moveDir)
        {
            Vector2 md = new Vector2(moveDir.x, moveDir.z);
            if (md.sqrMagnitude < 0.04f) return false;
            md.Normalize();
            const float maxRangeSq = 24f * 24f;
            for (int i = 0; i < _predators.Count; i++)
            {
                RegularPredator p = _predators[i];
                if (p.state == PredState.Dead || p.isDyingCollapse || !p.root.activeSelf || p.bleedTimer <= 0f) continue;
                Vector2 to = new Vector2(p.tf.position.x - playerPos.x, p.tf.position.z - playerPos.z);
                if (to.sqrMagnitude > maxRangeSq || to.sqrMagnitude < 0.1f) continue;
                if (Vector2.Dot(md, to.normalized) > 0.25f) return true;
            }
            for (int i = 0; i < _leviathans.Count; i++)
            {
                LeviathanActor act = _leviathans[i];
                if (!act.active || act.isDyingCollapse || act.bleedTimer <= 0f || act.tf == null) continue;
                Vector2 to = new Vector2(act.tf.position.x - playerPos.x, act.tf.position.z - playerPos.z);
                if (to.sqrMagnitude > maxRangeSq || to.sqrMagnitude < 0.1f) continue;
                if (Vector2.Dot(md, to.normalized) > 0.25f) return true;
            }
            return false;
        }

        public int ApplyCalmingMistSlow(Vector3 center, float radius, float duration)
        {
            int count = 0;
            Vector2 cXZ = new Vector2(center.x, center.z);
            for (int i = 0; i < _predators.Count; i++)
            {
                RegularPredator p = _predators[i];
                if (p.state == PredState.Dead || p.isDyingCollapse || !p.root.activeSelf) continue;
                if (Vector2.Distance(cXZ, new Vector2(p.tf.position.x, p.tf.position.z)) <= radius)
                {
                    p.reactiveSlowTimer = Mathf.Max(p.reactiveSlowTimer, duration);
                    PopupRequested?.Invoke(LocalizationManager.Get("popup.calming_mist"), p.tf.position + Vector3.up * 1.4f, PrimordiaPalette.Hex("#1FE0D4"));
                    count++;
                }
            }
            return count;
        }

        public int ApplyPacifistRepelPulse(Vector3 center, float radius, float pushSpeed)
        {
            int repelled = 0;
            Vector2 cXZ = new Vector2(center.x, center.z);
            for (int i = 0; i < _predators.Count; i++)
            {
                RegularPredator p = _predators[i];
                if (p.state == PredState.Dead || p.isDyingCollapse || !p.root.activeSelf) continue;
                Vector2 to = new Vector2(p.tf.position.x - cXZ.x, p.tf.position.z - cXZ.y);
                float d = to.magnitude;
                if (d > radius) continue;
                Vector2 push = d > 0.01f ? to / d : Vector2.right;
                p.velocity = new Vector3(push.x, 0f, push.y) * pushSpeed;
                p.state = PredState.Recover;
                p.timer = Mathf.Max(p.timer, 1.0f);
                if (p.warnLine != null) p.warnLine.gameObject.SetActive(false);
                repelled++;
            }
            return repelled;
        }

        public int DissolveStickyWebsAt(Vector3 center, float radius)
        {
            int removed = 0;
            Vector2 cXZ = new Vector2(center.x, center.z);
            for (int i = 0; i < _stickyWebs.Count; i++)
            {
                StickyWeb w = _stickyWebs[i];
                if (!w.active) continue;
                if (Vector2.Distance(cXZ, new Vector2(w.pos.x, w.pos.z)) <= w.radius + radius)
                {
                    w.active = false;
                    if (w.go != null) w.go.SetActive(false);
                    ShockwavePulseEffect.Instance?.SpawnCollectPop(w.pos, PrimordiaPalette.Hex("#6BFF38"));
                    removed++;
                }
            }
            return removed;
        }

        public void TickBiomechElectrolyticAura(Vector3 center, float radius, bool isOverload, int abilityLevel)
        {
            float fearR = radius + 3.2f;
            float dmgTick = (isOverload ? 22f + abilityLevel * 4f : 11f + abilityLevel * 2f) * GetTechRadDamageMultiplier();
            EconomyManager eco = EconomyManager.Instance;
            bool hasIsotope = eco != null && eco.HasKeystone("ks_rad_isotope_overload");
            Vector2 cXZ = new Vector2(center.x, center.z);

            for (int i = 0; i < _predators.Count; i++)
            {
                RegularPredator p = _predators[i];
                if (p.state == PredState.Dead || p.isDyingCollapse || p.currentHp <= 0f || !p.root.activeSelf || (TutorialHarmlessMode && p == _tutorialPhage)) continue;
                float d = Vector2.Distance(cXZ, new Vector2(p.tf.position.x, p.tf.position.z));
                if (d <= fearR)
                {
                    p.electrolyticFearTimer = Mathf.Max(p.electrolyticFearTimer, 1.6f);
                    if (p.state == PredState.Telegraph || p.state == PredState.Lunge)
                    {
                        p.state = PredState.Recover;
                        p.timer = 1.0f;
                        if (p.warnLine != null) p.warnLine.gameObject.SetActive(false);
                    }
                }
                if (d <= radius + 0.65f)
                {
                    if (hasIsotope) { p.isotopeStacks = Mathf.Min(5, p.isotopeStacks + 1); p.isotopeTimer = 6.0f; }
                    float finalDmg = dmgTick * GetIsotopeDamageMultiplier(p.isotopeStacks);
                    p.currentHp = Mathf.Max(0f, p.currentHp - finalDmg);
                    if (p.currentHp <= 0f) DevourPredator(p, killedByPlayer: true);
                }
            }

            // Coloso Musgoso es inmune al miedo; solo recibe dano si esta en Sobrecarga Voltaica
            if (isOverload && IsLeviathanDamageableNow)
            {
                for (int i = 0; i < _leviathans.Count; i++)
                {
                    LeviathanActor act = _leviathans[i];
                    if (!act.active || act.isDyingCollapse || act.currentHp <= 0f || act.tf == null) continue;
                    float pad = act.profile != null ? act.profile.contactRadius * 0.5f : 2.8f;
                    if (Vector2.Distance(cXZ, new Vector2(act.tf.position.x, act.tf.position.z)) <= radius + pad)
                    {
                        act.hitSquashTimer = 0.16f;
                        if (hasIsotope) { act.isotopeStacks = Mathf.Min(5, act.isotopeStacks + 1); act.isotopeTimer = 6.0f; }
                        DamageLeviathan(act, dmgTick * 1.15f, act.tf.position, isVortex: true, silent: true);
                    }
                }
            }
        }

        public void TriggerBiomechVoltaicOverload(Vector3 center, float radius, int abilityLevel)
        {
            EconomyManager eco = EconomyManager.Instance;
            bool hasArc = eco != null && eco.HasKeystone("ks_rad_arc_discharge");
            bool hasIsotope = eco != null && eco.HasKeystone("ks_rad_isotope_overload");
            float burstDmg = (48f + abilityLevel * 10f) * GetTechRadDamageMultiplier();
            Vector2 cXZ = new Vector2(center.x, center.z);

            for (int i = 0; i < _predators.Count; i++)
            {
                RegularPredator p = _predators[i];
                if (p.state == PredState.Dead || p.isDyingCollapse || p.currentHp <= 0f || !p.root.activeSelf) continue;
                if (Vector2.Distance(cXZ, new Vector2(p.tf.position.x, p.tf.position.z)) > radius + 0.8f) continue;
                p.electrolyticFearTimer = 2.4f;
                p.hitFlashTimer = 0.18f;
                p.hitSquashTimer = 0.16f;
                if (hasIsotope) { p.isotopeStacks = Mathf.Min(5, p.isotopeStacks + 1); p.isotopeTimer = 6.0f; }
                float finalDmg = burstDmg * GetIsotopeDamageMultiplier(p.isotopeStacks);
                p.currentHp = Mathf.Max(0f, p.currentHp - finalDmg);
                PopupRequested?.Invoke(LocalizationManager.Get("popup.voltaic_overload"), p.tf.position + Vector3.up * 1.5f, PrimordiaPalette.Hex("#38E8FF"));
                if (hasArc) TriggerArcDischargeFrom(p.tf.position, p, null);
                if (p.currentHp <= 0f) DevourPredator(p, killedByPlayer: true);
            }

            if (IsLeviathanDamageableNow)
            {
                for (int i = 0; i < _leviathans.Count; i++)
                {
                    LeviathanActor act = _leviathans[i];
                    if (!act.active || act.isDyingCollapse || act.currentHp <= 0f || act.tf == null) continue;
                    float pad = act.profile != null ? act.profile.contactRadius * 0.55f : 3.2f;
                    if (Vector2.Distance(cXZ, new Vector2(act.tf.position.x, act.tf.position.z)) <= radius + pad)
                    {
                        act.hitSquashTimer = 0.16f;
                        if (hasIsotope) { act.isotopeStacks = Mathf.Min(5, act.isotopeStacks + 1); act.isotopeTimer = 6.0f; }
                        DamageLeviathan(act, burstDmg * 1.65f, act.tf.position, isVortex: true);
                        if (hasArc) TriggerArcDischargeFrom(act.tf.position, null, act);
                    }
                }
            }
        }

        public void ForceSetEra3PredatorsSlainForQA(int count)
        {
            Era3PredatorsSlain = Mathf.Max(0, count);
            Era3PredatorSlain?.Invoke(Era3PredatorsSlain);
        }

        public void ForceColossusKillForQA()
        {
            for (int i = 0; i < _leviathans.Count; i++)
            {
                LeviathanActor act = _leviathans[i];
                if (act.active && act.profile != null && act.profile.isColossusQuadruped)
                {
                    DefeatLeviathan(act);
                    return;
                }
            }
        }

        public Vector3 SpawnOrGetActiveRegularPredatorForQA(Vector3 nearPos)
        {
            for (int i = 0; i < _predators.Count; i++)
            {
                RegularPredator p = _predators[i];
                if (p.state != PredState.Dead && !p.isDyingCollapse && p.root != null && p.root.activeSelf)
                {
                    p.tf.position = new Vector3(nearPos.x, GroundYAt(nearPos) + 0.1f, nearPos.z);
                    p.currentHp = p.maxHp;
                    p.bleedTimer = 0f;
                    p.electrolyticFearTimer = 0f;
                    p.stunTimer = 0f;
                    return p.tf.position;
                }
            }
            if (_predators.Count > 0)
            {
                SpawnPredator(_predators[0], nearPos);
                return _predators[0].tf.position;
            }
            return nearPos;
        }

        public void TriggerVortexVulnerability(Vector3 center, float radius)
        {
            TriggerSpineVolley(center, radius);
        }

        // ------------------------------------------------------------------ Salto Anfibio [E] y Telaranas (Era III)

        public void TriggerSeismicLeapImpact(Vector3 center, float radius, float damage)
        {
            EconomyManager eco = EconomyManager.Instance;
            bool pacifistSym = PlayerOrganismController.IsSymbioticPacifistNow(eco, _scaleIndex);
            bool hasQuakeSlam = !pacifistSym && eco != null && eco.HasKeystone("ks_sei_quake_slam");
            float effectiveR = hasQuakeSlam ? Mathf.Max(radius, 5.5f) : radius;
            if (hasQuakeSlam)
            {
                TotalQuakeSlamsTriggeredDebug++;
                SpawnQuakeSlamRing(center, 5.5f);
            }

            for (int i = 0; i < _predators.Count; i++)
            {
                RegularPredator p = _predators[i];
                if (p.state == PredState.Dead || p.isDyingCollapse || p.currentHp <= 0f || !p.root.activeSelf) continue;
                Vector3 to = p.tf.position - center;
                to.y = 0f;
                float d = to.magnitude;
                if (d > effectiveR + 0.65f) continue;

                if (pacifistSym)
                {
                    // Simbiotica 100% pacifista: empuja suavemente sin aturdir/vulnerabilizar ni danar
                    p.velocity = (d > 0.01f ? to / d : Vector3.right) * 6.5f;
                    p.state = PredState.Recover;
                    p.timer = Mathf.Max(p.timer, 0.9f);
                    p.warnLine.gameObject.SetActive(false);
                    continue;
                }

                p.stunTimer = hasQuakeSlam ? Mathf.Max(1.8f, 1.2f) : 1.8f;
                p.vulnerableTimer = Mathf.Max(p.vulnerableTimer, 4.0f);
                p.state = PredState.Recover;
                p.timer = 1.8f;
                p.warnLine.gameObject.SetActive(false);
                p.velocity = (d > 0.01f ? to / d : UnityEngine.Random.insideUnitSphere) * 8.5f;
                if (hasQuakeSlam && d <= 5.5f + 0.65f)
                {
                    float seiAmp = EconomyManager.Instance != null ? EconomyManager.Instance.SeismicAmpMultiplier : 1f;
                    float qDmg = 65f * GetIsotopeDamageMultiplier(p.isotopeStacks) * seiAmp;
                    p.currentHp = Mathf.Max(0f, p.currentHp - qDmg);
                    PopupRequested?.Invoke(LocalizationManager.Get("popup.quake_slam"), p.tf.position + Vector3.up * 1.55f, PrimordiaPalette.Hex("#D9534F"));
                    if (p.currentHp <= 0f) { DevourPredator(p); continue; }
                }
                else
                {
                    PopupRequested?.Invoke(Primordia.Core.LocalizationManager.Get("popup.stunned"), p.tf.position + Vector3.up * 1.35f, PrimordiaPalette.Hex("#84CC16"));
                }
            }

            // Destruir telaranas pegajosas dentro del impacto sismico
            for (int i = 0; i < _stickyWebs.Count; i++)
            {
                StickyWeb w = _stickyWebs[i];
                if (!w.active) continue;
                if (Vector2.Distance(new Vector2(center.x, center.z), new Vector2(w.pos.x, w.pos.z)) <= effectiveR + 1.5f)
                {
                    w.active = false;
                    if (w.go != null) w.go.SetActive(false);
                }
            }

            if (!pacifistSym && IsLeviathanDamageableNow && (damage > 0f || hasQuakeSlam))
            {
                float finalLevDmg = damage + (hasQuakeSlam ? 165f : 0f);
                for (int i = 0; i < _leviathans.Count; i++)
                {
                    LeviathanActor act = _leviathans[i];
                    if (!act.active || act.isDyingCollapse || act.currentHp <= 0f || act.tf == null) continue;
                    Vector3 targetPos = act.profile != null && act.profile.isColossusQuadruped
                        ? (act.colossusHeadTf != null ? act.colossusHeadTf.position : act.tf.position)
                        : (act.headTf != null ? act.headTf.position : act.tf.position);
                    float d = Mathf.Min(
                        Vector2.Distance(new Vector2(center.x, center.z), new Vector2(act.tf.position.x, act.tf.position.z)),
                        Vector2.Distance(new Vector2(center.x, center.z), new Vector2(targetPos.x, targetPos.z)));
                    float levPad = (act.profile != null && act.profile.isColossusQuadruped) ? 4.0f : 3.2f;
                    if (d <= effectiveR + levPad)
                        DamageLeviathan(act, finalLevDmg, targetPos, isVortex: false);
                }
            }
        }

        public int ApplyVenomCloudTick(Vector3 center, float radius, int abilityLevel)
        {
            int lvl = Mathf.Clamp(abilityLevel, 1, EconomyManager.MaxAbilityLevel);
            float regDmg = 28f + lvl * 6f;
            float levDmg = 24f + lvl * 5f;
            int hits = 0;
            Vector2 centerXZ = new Vector2(center.x, center.z);
            EconomyManager eco = EconomyManager.Instance;
            bool hasIsotope = eco != null && eco.HasKeystone("ks_rad_isotope_overload");
            bool hasArc = eco != null && eco.HasKeystone("ks_rad_arc_discharge");
            bool hasSwarm = eco != null && eco.HasKeystone("ks_sym_venom_swarm");
            float techRadMult = GetTechRadDamageMultiplier();

            for (int i = 0; i < _predators.Count; i++)
            {
                RegularPredator p = _predators[i];
                if (p.state == PredState.Dead || p.isDyingCollapse || p.currentHp <= 0f || !p.root.activeSelf || (TutorialHarmlessMode && p == _tutorialPhage))
                    continue;

                float d = Vector2.Distance(centerXZ, new Vector2(p.tf.position.x, p.tf.position.z));
                if (d > radius + 0.75f) continue;

                p.venomSlowTimer = Mathf.Max(p.venomSlowTimer, 1.15f);
                if (hasSwarm) p.swarmMarkedTimer = 5.0f;
                if (hasIsotope) { p.isotopeStacks = Mathf.Min(5, p.isotopeStacks + 1); p.isotopeTimer = 6.0f; }
                float finalRegDmg = regDmg * GetIsotopeDamageMultiplier(p.isotopeStacks) * techRadMult;
                LastTechRadDamageDealtDebug = finalRegDmg;
                p.currentHp = Mathf.Max(0f, p.currentHp - finalRegDmg);
                p.venomDamageAccum += finalRegDmg;

                if (p.state == PredState.Telegraph)
                {
                    p.state = PredState.Recover;
                    p.timer = 1.1f;
                    if (p.warnLine != null) p.warnLine.gameObject.SetActive(false);
                }
                if (p.currentHp > 0f && p.currentHp <= p.maxHp * 0.5f)
                {
                    p.stunTimer = Mathf.Max(p.stunTimer, 0.45f);
                    p.vulnerableTimer = Mathf.Max(p.vulnerableTimer, 1.8f);
                }

                // Solo resta HP en el tick (0 XP / 0 biomasa). La recompensa se otorga una sola vez al morir (HP <= 0).
                PopupRequested?.Invoke($"-{Mathf.RoundToInt(finalRegDmg)}", p.tf.position + Vector3.up * 1.35f, PrimordiaPalette.Hex("#5CFF3B"));
                if (hasArc)
                {
                    p.venomTickCounter++;
                    if (p.venomTickCounter % 2 == 0)
                        TriggerArcDischargeFrom(p.tf.position, p, null);
                }
                if (p.currentHp <= 0f)
                {
                    DevourPredator(p);
                }
                hits++;
            }

            if (IsLeviathanDamageableNow)
            {
                for (int i = 0; i < _leviathans.Count; i++)
                {
                    LeviathanActor act = _leviathans[i];
                    if (!act.active || act.isDyingCollapse || act.currentHp <= 0f || act.tf == null) continue;
                    bool bodyHit = EvaluateLeviathanBodyHit(act, center, radius, out Vector3 hitPt);
                    float distCenter = Vector2.Distance(centerXZ, new Vector2(act.tf.position.x, act.tf.position.z));
                    if (bodyHit || distCenter <= radius + 1.5f)
                    {
                        if (!bodyHit) hitPt = act.colossusBody != null ? act.colossusBody.position : act.tf.position;
                        if (hasSwarm) act.swarmMarkedTimer = 5.0f;
                        if (hasIsotope) { act.isotopeStacks = Mathf.Min(5, act.isotopeStacks + 1); act.isotopeTimer = 6.0f; }
                        float finalLevDmg = levDmg * techRadMult;
                        if (act.profile != null && act.profile.isColossusQuadruped)
                        {
                            act.venomSlowTimer = Mathf.Max(act.venomSlowTimer, 1.35f);
                            float colossusVenomRes = lvl <= 1 ? 0.68f : (lvl == 2 ? 0.78f : (lvl == 3 ? 0.90f : 1.0f));
                            finalLevDmg *= colossusVenomRes;
                        }
                        LastTechRadDamageDealtDebug = finalLevDmg;
                        DamageLeviathan(act, finalLevDmg, hitPt, isVortex: true);
                        if (hasArc)
                        {
                            act.venomTickCounter++;
                            if (act.venomTickCounter % 2 == 0)
                                TriggerArcDischargeFrom(hitPt, null, act);
                        }
                        hits++;
                    }
                }
            }

            if (hits > 0)
                TotalVenomTicksHitDebug += hits;
            return hits;
        }

        public bool IsPlayerInStickyWeb(Vector3 worldPos)
        {
            if (_scaleIndex < 3) return false;
            Vector2 pXZ = new Vector2(worldPos.x, worldPos.z);
            for (int i = 0; i < _stickyWebs.Count; i++)
            {
                StickyWeb w = _stickyWebs[i];
                if (!w.active) continue;
                if (Vector2.Distance(pXZ, new Vector2(w.pos.x, w.pos.z)) <= w.radius)
                    return true;
            }
            return false;
        }

        private void SpawnStickyWeb(Vector3 worldPos)
        {
            StickyWeb free = null;
            for (int i = 0; i < _stickyWebs.Count; i++)
            {
                if (!_stickyWebs[i].active)
                {
                    free = _stickyWebs[i];
                    break;
                }
            }
            if (free == null) return;
            free.active = true;
            free.life = 14f;
            free.radius = 2.35f;
            float webY = GroundYAt(worldPos) + 0.07f;
            free.pos = new Vector3(worldPos.x, webY, worldPos.z);
            free.tf.position = free.pos;
            free.tf.rotation = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f);
            free.tf.localScale = Vector3.one * free.radius;
            free.go.SetActive(true);
        }

        private void UpdateStickyWebs(float dt)
        {
            for (int i = 0; i < _stickyWebs.Count; i++)
            {
                StickyWeb w = _stickyWebs[i];
                if (!w.active) continue;
                w.life -= dt;
                if (w.life <= 0f)
                {
                    w.active = false;
                    if (w.go != null) w.go.SetActive(false);
                }
            }
        }

        // ------------------------------------------------------------------ Bucle principal

        private void Update()
        {
            if (!_initialized || _cfg == null) return;
            if (PrimordiaGameController.Instance != null && PrimordiaGameController.Instance.Mode != PrimordiaMode.Playing)
                return;
            if (ScaleSpaceManager.Instance != null && ScaleSpaceManager.Instance.IsTransitioning)
                return;

            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            if (!AutoSpawnsPaused)
            {
                EraElapsedSeconds += dt;
                UpdateProgressiveSpawns();
            }

            PlayerOrganismController player = PlayerOrganismController.Instance;
            EconomyManager eco = EconomyManager.Instance;
            Vector3 playerPos = player != null ? player.transform.position : Vector3.zero;
            float playerR = new Vector2(playerPos.x, playerPos.z).magnitude;
            bool playerInSanctuary = _scaleIndex >= 3 && Scale3ChunkManager.Instance != null
                ? playerR < 12.0f
                : playerR < _cfg.zone1Radius;
            bool canDevourRegular = CanDevourRegularPredatorsNow;

            for (int i = 0; i < _predators.Count; i++)
                UpdateRegularPredator(_predators[i], dt, player, playerPos, playerInSanctuary, canDevourRegular);

            ApplySoftPredatorSeparation(dt);
            UpdateStickyWebs(dt);
            UpdateKeystoneVfx(dt);

            if (!AutoSpawnsPaused)
                UpdateLeviathanDuelLifecycle(dt, player, playerPos, playerInSanctuary);
            EnsurePlayerEventSubscription();
            UpdateDuelDebrisPool(dt, player, playerPos, playerInSanctuary);

            for (int i = 0; i < _leviathans.Count; i++)
            {
                if (IsLeviathanControlledByDuel(i))
                    continue;
                UpdateLeviathan(_leviathans[i], dt, player, playerPos, playerInSanctuary);
            }

            // Separacion pasiva entre Colosos Musgosos fuera de duelo para evitar solapes
            if (_scaleIndex >= 3 && _duelPhase == LeviathanDuelPhase.None && _leviathans.Count > 1)
            {
                for (int i = 0; i < _leviathans.Count; i++)
                {
                    for (int j = i + 1; j < _leviathans.Count; j++)
                        EnforceColossusDuelSeparation(_leviathans[i], _leviathans[j], 11.8f);
                }
            }

            UpdateOrbs(dt, player, playerPos, eco);
        }

        private bool IsLeviathanControlledByDuel(int index)
        {
            if (_duelPhase == LeviathanDuelPhase.None) return false;
            if (index < 0 || index >= _leviathans.Count) return false;
            LeviathanActor act = _leviathans[index];
            if (act == null || !act.active || act.isDyingCollapse || act.currentHp <= 0f) return false;
            if (_duelPhase == LeviathanDuelPhase.CorpseDissolve) return index == _duelLoserIdx;
            return index == _duelVictorIdx || index == _duelLoserIdx;
        }

        private void ApplySoftPredatorSeparation(float dt)
        {
            const float minSep = 2.0f;
            for (int i = 0; i < _predators.Count; i++)
            {
                RegularPredator a = _predators[i];
                if (a.state == PredState.Dead || !a.root.activeSelf) continue;
                for (int j = i + 1; j < _predators.Count; j++)
                {
                    RegularPredator b = _predators[j];
                    if (b.state == PredState.Dead || !b.root.activeSelf) continue;
                    Vector2 d = new Vector2(a.tf.position.x - b.tf.position.x, a.tf.position.z - b.tf.position.z);
                    float dist = d.magnitude;
                    if (dist < minSep && dist > 0.001f)
                    {
                        Vector2 push = (d / dist) * ((minSep - dist) * 0.45f * Mathf.Clamp01(dt * 8f));
                        a.tf.position += new Vector3(push.x, 0f, push.y);
                        b.tf.position -= new Vector3(push.x, 0f, push.y);
                    }
                }
            }
        }

        private void UpdateProgressiveSpawns()
        {
            int desired = _scaleIndex >= 2
                ? (EraElapsedSeconds >= 280f ? 5 : (EraElapsedSeconds >= 175f ? 4 : (EraElapsedSeconds >= 85f ? 3 : 2)))
                : (EraElapsedSeconds >= 195f ? 4 : (EraElapsedSeconds >= 90f ? 3 : 2));
            if (_scaleIndex >= 3 && Scale3ChunkManager.Instance != null && PlayerOrganismController.Instance != null
                && Scale3ChunkManager.Instance.GetSectorTypeAt(PlayerOrganismController.Instance.transform.position) == Era3SectorType.PredatorNest)
            {
                desired++;
            }

            desired = Mathf.Min(desired, MaxPredatorsForScale);
            if (desired > _targetActiveFromTimer)
            {
                for (int idx = _targetActiveFromTimer; idx < desired && idx < _predators.Count; idx++)
                {
                    if (_predators[idx].state == PredState.Dead)
                        SpawnPredator(_predators[idx], RandomPointInHuntBand());
                }
                _targetActiveFromTimer = desired;
            }

            if (EraElapsedSeconds >= FirstLeviathanDelaySeconds && ActiveLeviathanCount == 0 && _leviathans.Count > 0)
                ActivateLeviathan(_leviathans[0], 0.8f);
            if (EraElapsedSeconds >= SecondLeviathanDelaySeconds && ActiveLeviathanCount == 1 && _leviathans.Count > 1 && !_leviathans[1].active)
                ActivateLeviathan(_leviathans[1], 3.9f);
        }

        private static string GetDiscoveryId(RegularSpecies sp)
        {
            return sp switch
            {
                RegularSpecies.Amoeba => "Predator_Amoeba",
                RegularSpecies.Chaetognath => "Predator_Chaetognath",
                RegularSpecies.Hydra => "Predator_Hydra",
                _ => null
            };
        }

        private void UpdateRegularPredator(RegularPredator p, float dt, PlayerOrganismController player, Vector3 playerPos, bool playerInSanctuary, bool apex)
        {
            if (p.isDyingCollapse)
            {
                p.deathCollapseTimer -= dt;
                float u = 1f - Mathf.Clamp01(p.deathCollapseTimer / 0.85f);
                if (!p.deathCollapseDustDone && p.deathCollapseTimer <= 0.42f)
                {
                    p.deathCollapseDustDone = true;
                    Scale3MycorrhizalRig.Instance?.EmitFootstepDust(p.tf.position, heavy: false);
                }
                if (p.species == RegularSpecies.Scolopendra && p.scolopendraIsPbr && p.scolopendraLocomotion != null)
                    p.scolopendraLocomotion.TickLocomotion(dt, 0f, 0f, false, false, u, 0f);
                else if (p.species == RegularSpecies.AshArachnid && p.arachnidIsPbr && p.arachnidLocomotion != null)
                    p.arachnidLocomotion.TickLocomotion(dt, 0f, 0f, false, false, u, 0f);
                else if (p.species == RegularSpecies.AshArachnid && p.arachnidRig != null)
                    p.arachnidRig.transform.localRotation = Quaternion.Euler(4f * u, 0f, 82f * p.deathCollapseSide * (u * u * (3f - 2f * u)));

                if (p.deathCollapseTimer <= 0f)
                {
                    p.isDyingCollapse = false;
                    p.state = PredState.Dead;
                    p.timer = RespawnSeconds;
                    p.root.SetActive(false);
                    if (p.contactShadowTf != null) p.contactShadowTf.gameObject.SetActive(false);
                }
                return;
            }

            if (p.state == PredState.Dead)
            {
                if (p.contactShadowTf != null && p.contactShadowTf.gameObject.activeSelf)
                    p.contactShadowTf.gameObject.SetActive(false);
                if (AutoSpawnsPaused || p.timer == float.MaxValue) return;
                float pressureRespawn = EconomyManager.Instance != null ? EconomyManager.Instance.AscensionPressureMultiplier : 1.0f;
                if (_scaleIndex >= 3 && Scale3ChunkManager.Instance != null
                    && Scale3ChunkManager.Instance.GetSectorTypeAt(playerPos) == Era3SectorType.PredatorNest)
                    pressureRespawn *= 1.2f;
                p.timer -= dt * pressureRespawn;
                if (p.timer <= 0f)
                {
                    Vector3 pos = RandomPointInHuntBand();
                    for (int tries = 0; tries < 6 && Vector3.Distance(pos, playerPos) < DetectRadius + 3f; tries++)
                        pos = RandomPointInHuntBand();
                    SpawnPredator(p, pos);
                }
                return;
            }

            // Mundo abierto 7x7: reciclar depredadores regulares muy lejanos (> 85m del jugador)
            if (_scaleIndex >= 3 && Scale3ChunkManager.Instance != null && !(TutorialHarmlessMode && p == _tutorialPhage))
            {
                float dFar = Vector2.Distance(new Vector2(p.tf.position.x, p.tf.position.z), new Vector2(playerPos.x, playerPos.z));
                if (dFar > 85f)
                {
                    SpawnPredator(p, RandomPointInHuntBand());
                    return;
                }
            }

            float pressureMult = EconomyManager.Instance != null ? EconomyManager.Instance.AscensionPressureMultiplier : 1.0f;
            if (p.vulnerableTimer > 0f)
            {
                p.vulnerableTimer = Mathf.Max(0f, p.vulnerableTimer - dt);
                if (p.vulnerableTimer <= 0f)
                    p.keepAggressiveWhileVulnerable = false;
            }
            if (p.attackCooldown > 0f) p.attackCooldown = Mathf.Max(0f, p.attackCooldown - dt * pressureMult);
            if (p.stunTimer > 0f) p.stunTimer = Mathf.Max(0f, p.stunTimer - dt);
            if (p.venomSlowTimer > 0f) p.venomSlowTimer = Mathf.Max(0f, p.venomSlowTimer - dt);
            if (p.reactiveSlowTimer > 0f) p.reactiveSlowTimer = Mathf.Max(0f, p.reactiveSlowTimer - dt);
            if (p.corrosiveSlowTimer > 0f) p.corrosiveSlowTimer = Mathf.Max(0f, p.corrosiveSlowTimer - dt);
            if (p.electrolyticFearTimer > 0f) p.electrolyticFearTimer = Mathf.Max(0f, p.electrolyticFearTimer - dt);
            if (p.hitFlashTimer > 0f) p.hitFlashTimer = Mathf.Max(0f, p.hitFlashTimer - dt);
            if (p.hitSquashTimer > 0f) p.hitSquashTimer = Mathf.Max(0f, p.hitSquashTimer - dt);
            if (p.bleedTimer > 0f)
            {
                p.bleedTimer = Mathf.Max(0f, p.bleedTimer - dt);
                if (p.warnLine != null && p.warnLine.gameObject.activeSelf)
                    p.warnLine.gameObject.SetActive(false);
                p.bleedVfxTimer -= dt;
                if (p.bleedVfxTimer <= 0f && !p.isDyingCollapse)
                {
                    p.bleedVfxTimer = 0.16f;
                    Vector3 bleedPos = p.tf.position + Vector3.up * 0.45f;
                    ShockwavePulseEffect.Instance?.EmitOrganicAreaSpores(bleedPos, 0.42f, PrimordiaPalette.Hex("#7A1219"), PrimordiaPalette.Hex("#B5262E"), 2, 0.45f, 1.35f);
                    EmitWakeParticle(bleedPos + UnityEngine.Random.insideUnitSphere * 0.25f, Vector3.down * 0.35f + Vector3.up * 0.25f, PrimordiaPalette.Hex("#7A1219"), 0.20f);
                }
                p.bleedTickTimer -= dt;
                if (p.bleedTickTimer <= 0f && !p.isDyingCollapse && p.currentHp > 0f)
                {
                    p.bleedTickTimer = 0.5f;
                    float bDmg = p.bleedDps * 0.5f * GetIsotopeDamageMultiplier(p.isotopeStacks);
                    p.currentHp = Mathf.Max(0f, p.currentHp - bDmg);
                    if (p.currentHp <= 0f) { DevourPredator(p, killedByPlayer: true); return; }
                }
            }
            if (p.swarmMarkedTimer > 0f) p.swarmMarkedTimer = Mathf.Max(0f, p.swarmMarkedTimer - dt);
            if (p.isotopeTimer > 0f)
            {
                p.isotopeTimer = Mathf.Max(0f, p.isotopeTimer - dt);
                if (p.isotopeTimer <= 0f) p.isotopeStacks = 0;
            }
            bool isTutorialPred = TutorialHarmlessMode && p == _tutorialPhage;
            bool pacifistSymNow = PlayerOrganismController.IsSymbioticPacifistNow(EconomyManager.Instance, _scaleIndex);
            bool effectiveSanctuary = isTutorialPred ? false : playerInSanctuary;
            bool vulnerable = !isTutorialPred && !pacifistSymNow && (apex || p.vulnerableTimer > 0f);
            bool passiveVulnerable = vulnerable && !p.keepAggressiveWhileVulnerable;

            Vector3 toPlayer = playerPos - p.tf.position;
            toPlayer.y = 0f;
            float distPlayer = toPlayer.magnitude;

            if (!isTutorialPred && !AutoSpawnsPaused && distPlayer < DetectRadius + 2.5f)
            {
                string cid = GetCodexId(p.species);
                if (!BiologicalCodex.IsDiscovered(cid))
                {
                    BiologicalCodex.Discover(cid);
                    CodexEntry entry = BiologicalCodex.GetEntry(cid);
                    if (entry != null)
                        PredatorDiscovered?.Invoke(entry.Title, entry.ScientificFact);
                }

                string predDiscId = GetDiscoveryId(p.species);
                if (!string.IsNullOrEmpty(predDiscId))
                    DiscoverySpotlightManager.Instance?.RequestDiscovery(predDiscId, p.tf);
            }

            bool hitRegular = EvaluateRegularHit(p, playerPos, playerRadius: _scaleIndex >= 2 ? 0.55f : 0.42f, out float bodyDist, out float bodyHitRadius, out Vector3 hitCenter);

            // Impulso Flagelar Nivel 7..10, Keystone Embestida Tectonica (ks_sei_juggernaut_ram) o Racha Depredadora (Era III)
            bool hasJuggernautRam = !pacifistSymNow && EconomyManager.Instance != null && EconomyManager.Instance.HasKeystone("ks_sei_juggernaut_ram");
            bool hasPredStreakDash = !pacifistSymNow && _scaleIndex >= 3 && player != null && player.IsDashing && player.PredatoryKillStreakDebug > 0
                && PlayerOrganismController.ResolveEra3Pathway(EconomyManager.Instance) == EvolutionBranch.Seismic;
            if (!vulnerable && player != null && (player.IsDashKnockbackActive || (player.IsDashing && (hasJuggernautRam || hasPredStreakDash))) && p.stunTimer <= 0f)
            {
                Vector3 toPred = hitCenter - playerPos;
                toPred.y = 0f;
                float dPred = toPred.magnitude;
                bool inFrontCone = dPred <= 0.05f || Vector3.Dot(player.transform.forward, toPred / dPred) > -0.25f;
                float knockReach = bodyHitRadius + (inFrontCone ? 1.35f : 0.85f);
                if (bodyDist < knockReach)
                {
                    Vector3 pushDir = dPred > 0.01f ? toPred / dPred : player.transform.forward;
                    float seiAmp = EconomyManager.Instance != null ? EconomyManager.Instance.SeismicAmpMultiplier : 1f;
                    float streakPower = player.PredatoryDashPowerMultiplier;
                    float kbForce = (player.IsDashKnockbackActive ? player.DashKnockbackStrength : 11.5f) * seiAmp * streakPower;
                    p.velocity = pushDir * kbForce;
                    p.stunTimer = 0.80f;
                    p.state = PredState.Recover;
                    p.timer = Mathf.Max(p.timer, 0.95f);
                    p.attackCooldown = 1.65f;
                    p.warnLine.gameObject.SetActive(false);
                    p.hitFlashTimer = 0.16f;
                    p.hitSquashTimer = 0.18f;
                    player.TriggerDashImpactRecoil(pushDir);
                    if ((hasJuggernautRam || hasPredStreakDash) && player.IsDashing)
                    {
                        float baseRam = hasJuggernautRam
                            ? (48f + (EconomyManager.Instance != null ? EconomyManager.Instance.DashAbilityLevel * 10f : 10f))
                            : 32f;
                        float ramDmg = baseRam * GetIsotopeDamageMultiplier(p.isotopeStacks) * seiAmp * streakPower;
                        p.currentHp = Mathf.Max(0f, p.currentHp - ramDmg);
                        player.GrantSilentProtection(0.18f);
                        ShockwavePulseEffect.Instance?.SpawnDashImpactWave(p.tf.position, pushDir, PrimordiaPalette.Hex("#C94A48"));
                        PrimordiaAudio.Instance?.PlayDashKnockbackImpact();
                        PopupRequested?.Invoke(LocalizationManager.Get("popup.juggernaut_ram"), p.tf.position + Vector3.up * 1.45f, PrimordiaPalette.Hex("#D9534F"));
                        if (p.currentHp <= 0f) { DevourPredator(p); return; }
                    }
                    else
                    {
                        ShockwavePulseEffect.Instance?.SpawnDashImpactWave(p.tf.position, pushDir, PrimordiaPalette.Hex("#FFD166"));
                        PrimordiaAudio.Instance?.PlayDashKnockbackImpact();
                        PopupRequested?.Invoke(Primordia.Core.LocalizationManager.Get("popup.knockback"), p.tf.position + Vector3.up * 1.45f, PrimordiaPalette.Hex("#FFD166"));
                    }
                }
            }
            // Dano real por contacto directo con depredador regular no-vulnerable (nunca durante Dash Knockback ni Salto Anfibio en el aire)
            else if (!vulnerable && p.stunTimer <= 0f && player != null && !player.IsInvulnerable && !player.IsLeaping && !player.IsDashKnockbackActive && !effectiveSanctuary && hitRegular)
            {
                p.lungeDir = bodyDist > 0.01f ? (playerPos - hitCenter).normalized : p.tf.forward;
                if (isTutorialPred)
                {
                    player.GrantSilentProtection(1.0f);
                    p.state = PredState.Recover;
                    p.timer = 1.8f;
                    p.warnLine.gameObject.SetActive(false);
                    p.velocity = -p.lungeDir * 4.5f;
                    TutorialPhageTouchedPlayer?.Invoke();
                }
                else
                {
                    ApplyHitToPlayer(hitCenter, p.lungeDir, player, playerPos, isLeviathan: false);
                    p.state = PredState.Recover;
                    p.timer = RecoverSeconds;
                    p.warnLine.gameObject.SetActive(false);
                    p.velocity = -p.lungeDir * 3.0f;
                }
            }

            Vector3 desiredVel = Vector3.zero;
            float speedSlow = (p.venomSlowTimer > 0f ? 0.65f : 1f) * (p.reactiveSlowTimer > 0f ? 0.65f : 1f) * (p.corrosiveSlowTimer > 0f ? 0.70f : 1f);
            float restorationMult = GetRestorationPredatorSpeedMultiplier(p.tf.position);
            float speed = (isTutorialPred ? PatrolSpeed * 0.82f : PatrolSpeed * pressureMult * restorationMult) * speedSlow;

            if (p.electrolyticFearTimer > 0f)
            {
                Vector3 away = distPlayer > 0.01f ? -toPlayer / distPlayer : Vector3.forward;
                Vector3 fleeDir = away.normalized;
                if (_scaleIndex >= 3)
                    fleeDir = ComputeEra3ObstacleAvoidanceSteering(p.tf.position, fleeDir, 0.72f, 4.2f, p.phase, avoidVenom: true, ref p.steerAvoidSign, ref p.steerAvoidLockTimer, dt);
                desiredVel = fleeDir * (speed * 1.28f);
            }
            else if (_scaleIndex >= 3 && Scale3MycorrhizalRig.Instance != null
                && Scale3MycorrhizalRig.Instance.IsPositionInPurifiedSanctuary(p.tf.position, out Vector3 sancCenter, out float sancR))
            {
                Vector3 pushOut = p.tf.position - sancCenter;
                pushOut.y = 0f;
                if (pushOut.sqrMagnitude < 0.001f) pushOut = Vector3.right;
                pushOut.Normalize();
                p.state = PredState.Recover;
                p.timer = Mathf.Max(p.timer, 0.8f);
                if (p.warnLine != null) p.warnLine.gameObject.SetActive(false);
                desiredVel = pushOut * (speed * 1.35f);
                TotalSanctuaryRepelsDebug++;
            }
            else if (passiveVulnerable)
            {
                if (p.state == PredState.Telegraph || p.state == PredState.Lunge)
                {
                    p.state = PredState.Recover;
                    p.timer = RecoverSeconds;
                    p.warnLine.gameObject.SetActive(false);
                }
                Vector3 away = distPlayer > 0.01f ? -toPlayer / distPlayer : Vector3.forward;
                float wobble = Mathf.Sin(Time.time * 3.1f + p.phase) * 0.6f;
                Vector3 fleeDir = (away + new Vector3(-away.z, 0f, away.x) * wobble).normalized;
                if (_scaleIndex >= 3)
                    fleeDir = ComputeEra3ObstacleAvoidanceSteering(p.tf.position, fleeDir, 0.72f, 4.2f, p.phase, avoidVenom: true, ref p.steerAvoidSign, ref p.steerAvoidLockTimer, dt);
                desiredVel = fleeDir * (speed * 0.62f);
                if (distPlayer > DetectRadius * 1.6f) desiredVel = Vector3.zero;
            }
            else
            {
                switch (p.state)
                {
                    case PredState.Patrol:
                    {
                        EcosystemEventManager evtMgr = EcosystemEventManager.Instance;
                        if (evtMgr != null && evtMgr.HasActiveDetritusFall)
                        {
                            Vector3 detPos = evtMgr.DetritusFallWorldPos;
                            float dDet = Vector2.Distance(new Vector2(p.tf.position.x, p.tf.position.z), new Vector2(detPos.x, detPos.z));
                            float dPatrolDet = Vector2.Distance(new Vector2(p.patrolTarget.x, p.patrolTarget.z), new Vector2(detPos.x, detPos.z));
                            if (dDet < 21.0f && dPatrolDet > 6.0f)
                            {
                                float orbitAng = p.phase + Time.time * 0.4f;
                                float orbitR = UnityEngine.Random.Range(2.8f, 5.4f);
                                p.patrolTarget = ClampToHuntBand(detPos + new Vector3(Mathf.Cos(orbitAng) * orbitR, 0f, Mathf.Sin(orbitAng) * orbitR));
                            }
                        }

                        if (isTutorialPred)
                        {
                            float orbitAng = p.phase + Time.time * 0.65f;
                            p.patrolTarget = playerPos + new Vector3(Mathf.Cos(orbitAng) * 5.2f, 0f, Mathf.Sin(orbitAng) * 5.2f);
                        }

                        Vector3 desiredMoveDir = Vector3.zero;
                        bool canAttack = player != null && !player.IsInvulnerable && !effectiveSanctuary && p.attackCooldown <= 0f;
                        if (_scaleIndex >= 3 && !isTutorialPred && canAttack && distPlayer < DetectRadius * 1.45f)
                        {
                            // Interceptacion con ligero flanqueo y prediccion suave en Era III
                            Vector3 pVel = player.transform.forward * player.CurrentSpeed;
                            Vector3 dirToPl = distPlayer > 0.01f ? toPlayer / distPlayer : p.tf.forward;
                            Vector3 flankPerp = new Vector3(-dirToPl.z, 0f, dirToPl.x) * (Mathf.Sin(p.phase) >= 0f ? 1f : -1f);
                            Vector3 interceptPt = ClampToHuntBand(playerPos + pVel * 0.35f + flankPerp * Mathf.Clamp(distPlayer * 0.22f, 0.5f, 2.2f));
                            Vector3 toIntercept = interceptPt - p.tf.position;
                            toIntercept.y = 0f;
                            desiredMoveDir = toIntercept.sqrMagnitude > 0.01f ? toIntercept.normalized : dirToPl;
                        }
                        else
                        {
                            Vector3 toTarget = p.patrolTarget - p.tf.position;
                            toTarget.y = 0f;
                            if (!isTutorialPred && toTarget.magnitude < 1.25f)
                                p.patrolTarget = RandomPointInHuntBand();
                            desiredMoveDir = toTarget.sqrMagnitude > 0.001f ? toTarget.normalized : Vector3.zero;
                        }

                        if (_scaleIndex >= 3 && desiredMoveDir.sqrMagnitude > 0.001f)
                            desiredMoveDir = ComputeEra3ObstacleAvoidanceSteering(p.tf.position, desiredMoveDir, 0.72f, 4.4f, p.phase, avoidVenom: p.stunTimer <= 0f, ref p.steerAvoidSign, ref p.steerAvoidLockTimer, dt);

                        desiredVel = desiredMoveDir * speed;

                        if (canAttack && distPlayer < DetectRadius)
                        {
                            p.state = PredState.Telegraph;
                            p.timer = TelegraphSeconds;
                            Vector3 leadPos = (_scaleIndex >= 3 && player != null) ? (playerPos + player.transform.forward * (player.CurrentSpeed * 0.22f)) : playerPos;
                            Vector3 toLead = leadPos - p.tf.position;
                            toLead.y = 0f;
                            p.lungeDir = toLead.sqrMagnitude > 0.01f ? toLead.normalized : (distPlayer > 0.01f ? toPlayer / distPlayer : p.tf.forward);
                            if (p.species == RegularSpecies.AshArachnid || _scaleIndex >= 3 || p.bleedTimer > 0f)
                            {
                                if (p.warnLine != null) p.warnLine.gameObject.SetActive(false);
                                Vector3 gPos = new Vector3(p.tf.position.x, GroundYAt(p.tf.position) + 0.14f, p.tf.position.z);
                                for (int k = 0; k < 4; k++)
                                    EmitWakeParticle(gPos + UnityEngine.Random.insideUnitSphere * 0.35f, Vector3.up * 0.5f + p.lungeDir * 0.6f, k % 2 == 0 ? PrimordiaPalette.Hex("#B5262E") : PrimordiaPalette.Hex("#2A2226"), 0.24f);
                            }
                            else if (p.warnLine != null)
                            {
                                p.warnLine.gameObject.SetActive(true);
                            }
                            PrimordiaAudio.Instance?.PlayPredatorWarning();
                        }
                        break;
                    }
                    case PredState.Telegraph:
                    {
                        p.timer -= dt;
                        if (distPlayer > 0.01f)
                            p.lungeDir = Vector3.Slerp(p.lungeDir, toPlayer / distPlayer, 1f - Mathf.Exp(-4.5f * dt)).normalized;
                        desiredVel = -p.lungeDir * 0.45f; // ligero retroceso tenso antes de embestir
                        if ((p.species == RegularSpecies.AshArachnid || _scaleIndex >= 3 || p.bleedTimer > 0f) && UnityEngine.Random.value < dt * 8f)
                        {
                            Vector3 gPos = new Vector3(p.tf.position.x, GroundYAt(p.tf.position) + 0.12f, p.tf.position.z);
                            EmitWakeParticle(gPos, Vector3.up * 0.45f - p.lungeDir * 0.35f, PrimordiaPalette.Hex("#B5262E"), 0.18f);
                        }

                        if (effectiveSanctuary)
                        {
                            p.state = PredState.Recover;
                            p.timer = 1.0f;
                            p.warnLine.gameObject.SetActive(false);
                        }
                        else if (p.timer <= 0f)
                        {
                            p.state = PredState.Lunge;
                            p.timer = LungeSeconds;
                            p.warnLine.gameObject.SetActive(false);
                        }
                        break;
                    }
                    case PredState.Lunge:
                    {
                        p.timer -= dt;
                        desiredVel = p.lungeDir * ((LungeDistance / LungeSeconds) * (p.venomSlowTimer > 0f ? 0.65f : 1f));
                        p.velocity = desiredVel;
                        p.wakeTimer -= dt;
                        if (p.wakeTimer <= 0f)
                        {
                            p.wakeTimer = 0.045f;
                            EmitWakeParticle(p.tf.position, -p.lungeDir, PrimordiaPalette.PredatorCrimson, 0.24f);
                        }
                        if (p.timer <= 0f)
                        {
                            p.state = PredState.Recover;
                            p.timer = RecoverSeconds;
                        }
                        break;
                    }
                    case PredState.Recover:
                    {
                        p.timer -= dt;
                        desiredVel = Vector3.zero;
                        if (p.timer <= 0f)
                        {
                            p.state = PredState.Patrol;
                            p.attackCooldown = isTutorialPred ? 1.8f : UnityEngine.Random.Range(0.9f, 2.0f);
                            p.patrolTarget = isTutorialPred ? playerPos : RandomPointInHuntBand();
                        }
                        break;
                    }
                }
            }

            Vector3 faceDir = p.state == PredState.Telegraph ? p.lungeDir : desiredVel;
            faceDir.y = 0f;
            float prevYaw = p.tf.eulerAngles.y;

            if (_scaleIndex >= 3)
            {
                // Locomocion terrestre estrictamente direccional: girar suavemente hacia desiredDir y avanzar solo a lo largo de transform.forward
                if (faceDir.sqrMagnitude > 0.005f)
                {
                    Quaternion look = Quaternion.LookRotation(faceDir.normalized, Vector3.up);
                    float maxDegPerSec = p.species == RegularSpecies.Scolopendra ? 195f : 240f;
                    p.tf.rotation = Quaternion.RotateTowards(p.tf.rotation, look, maxDegPerSec * dt);
                }
                Vector3 fwdXZ = new Vector3(p.tf.forward.x, 0f, p.tf.forward.z);
                if (fwdXZ.sqrMagnitude < 0.0001f) fwdXZ = Vector3.forward;
                fwdXZ.Normalize();

                float curFwd = Mathf.Max(0f, Vector3.Dot(p.velocity, fwdXZ));
                if (p.stunTimer > 0f)
                {
                    curFwd *= Mathf.Exp(-4.5f * dt);
                    p.velocity = fwdXZ * curFwd;
                }
                else if (p.state == PredState.Telegraph && !passiveVulnerable)
                {
                    curFwd = Mathf.Lerp(curFwd, 0f, 1f - Mathf.Exp(-12f * dt));
                    p.velocity = fwdXZ * curFwd;
                }
                else if (p.state == PredState.Lunge && !passiveVulnerable)
                {
                    float lungeSpd = (LungeDistance / LungeSeconds) * (p.venomSlowTimer > 0f ? 0.65f : 1f);
                    p.velocity = fwdXZ * lungeSpd;
                }
                else
                {
                    float targetSpd = desiredVel.magnitude;
                    float align = desiredVel.sqrMagnitude > 0.001f
                        ? Mathf.Clamp(Vector3.Dot(fwdXZ, desiredVel.normalized), 0.15f, 1.0f)
                        : 0f;
                    curFwd = Mathf.Lerp(curFwd, targetSpd * align, 1f - Mathf.Exp(-9.5f * dt));
                    p.velocity = fwdXZ * curFwd;
                }
            }
            else
            {
                if (p.stunTimer > 0f)
                    p.velocity *= Mathf.Exp(-3.0f * dt);
                else if (p.state == PredState.Lunge && !passiveVulnerable)
                    p.velocity = desiredVel;
                else
                    p.velocity = Vector3.Lerp(p.velocity, desiredVel, 1f - Mathf.Exp(-5.0f * dt));
            }

            Vector3 prePos = p.tf.position;
            Vector3 next = prePos + (p.velocity + p.vortexPull) * dt;
            p.vortexPull *= Mathf.Exp(-2.2f * dt);
            if (isTutorialPred)
            {
                Vector2 txz = new Vector2(next.x, next.z);
                if (txz.magnitude > 9.4f)
                {
                    txz = txz.normalized * 9.4f;
                    next.x = txz.x;
                    next.z = txz.y;
                }
            }
            else
            {
                next = ClampToHuntBand(next);
            }
            if (_scaleIndex >= 2)
            {
                ScaleRig activeRig = _scaleIndex >= 3 && Scale3MycorrhizalRig.Instance != null
                    ? (ScaleRig)Scale3MycorrhizalRig.Instance
                    : (ScaleSpaceManager.Instance != null ? ScaleSpaceManager.Instance.ActiveRig : null);
                if (activeRig != null)
                {
                    float predRad = _scaleIndex >= 3 ? 0.68f : 0.62f;
                    IReadOnlyList<Vector3> obsList = activeRig.Obstacles;
                    if (obsList != null)
                    {
                        for (int o = 0; o < obsList.Count; o++)
                        {
                            Vector3 obs = obsList[o];
                            Vector2 diff = new Vector2(next.x - obs.x, next.z - obs.y);
                            float d = diff.magnitude;
                            float minD = obs.z + predRad;
                            if (d < minD)
                            {
                                Vector2 dirOut = d > 0.001f ? diff / d : new Vector2(1f, 0f);
                                next.x = obs.x + dirOut.x * minD;
                                next.z = obs.y + dirOut.y * minD;
                            }
                        }
                    }

                    if (_scaleIndex >= 3 && activeRig.ObbObstacles != null)
                    {
                        IReadOnlyList<ScaleRig.OrientedBoxObstacle> obbList = activeRig.ObbObstacles;
                        for (int b = 0; b < obbList.Count; b++)
                            ResolveObbPushOut(ref next, predRad, obbList[b]);
                    }
                }
            }
            if (_scaleIndex >= 3 && p.species == RegularSpecies.AshArachnid && (p.state == PredState.Patrol || p.state == PredState.Recover))
            {
                p.webDropTimer -= dt;
                if (p.webDropTimer <= 0f)
                {
                    p.webDropTimer = UnityEngine.Random.Range(7.5f, 11.5f);
                    SpawnStickyWeb(next);
                }
            }
            float groundHere = GroundYAt(next);
            next.y = groundHere + (_scaleIndex >= 3 ? 0.02f : Mathf.Sin(Time.time * 2.2f + p.phase) * 0.08f);
            p.tf.position = next;

            Vector3 fwdAfter = new Vector3(p.tf.forward.x, 0f, p.tf.forward.z);
            if (fwdAfter.sqrMagnitude < 0.0001f) fwdAfter = Vector3.forward;
            fwdAfter.Normalize();
            float rawDeltaFwd = dt > 0.0001f ? ((next.x - prePos.x) * fwdAfter.x + (next.z - prePos.z) * fwdAfter.z) / dt : 0f;
            float actualFwdSpeed = Mathf.Max(0f, rawDeltaFwd);
            if (actualFwdSpeed < 0.05f) actualFwdSpeed = 0f;
            p.actualForwardSpeedXZ = actualFwdSpeed;

            if (_scaleIndex >= 3)
            {
                if (p.state != PredState.Telegraph && p.state != PredState.Lunge)
                    p.stepPhase += (actualFwdSpeed * dt / 1.15f) * Mathf.PI * 2f;

                Vector3 gNorm = TerrainRelief.SampleNormal(next.x, next.z);
                float slopeP = Mathf.Clamp(-Vector3.Dot(gNorm, p.tf.forward) * 40f, -10f, 10f);
                float slopeR = Mathf.Clamp(-Vector3.Dot(gNorm, p.tf.right) * 40f, -8f, 8f);
                Quaternion slopeRot = Quaternion.Euler(slopeP, 0f, slopeR);
                if (p.species == RegularSpecies.Scolopendra && p.scolopendraRig != null)
                    p.scolopendraRig.transform.localRotation = Quaternion.Slerp(p.scolopendraRig.transform.localRotation, slopeRot, 1f - Mathf.Exp(-10f * dt));
                else if (p.species == RegularSpecies.AshArachnid && p.arachnidRig != null)
                    p.arachnidRig.transform.localRotation = Quaternion.Slerp(p.arachnidRig.transform.localRotation, slopeRot, 1f - Mathf.Exp(-10f * dt));

                if (p.contactShadowTf != null)
                {
                    if (!p.contactShadowTf.gameObject.activeSelf) p.contactShadowTf.gameObject.SetActive(true);
                    p.contactShadowTf.position = new Vector3(next.x, groundHere + 0.03f, next.z);
                    p.contactShadowTf.rotation = Quaternion.FromToRotation(Vector3.up, gNorm);
                    float shScale = p.species == RegularSpecies.Scolopendra ? 2.4f : 1.9f;
                    p.contactShadowTf.localScale = new Vector3(shScale * 0.65f, 1f, shScale * 1.25f);
                }
            }
            else
            {
                Vector3 rotDir = p.state == PredState.Telegraph ? p.lungeDir : p.velocity;
                rotDir.y = 0f;
                if (rotDir.sqrMagnitude > 0.01f)
                {
                    Quaternion look = Quaternion.LookRotation(rotDir.normalized, Vector3.up);
                    p.tf.rotation = Quaternion.Slerp(p.tf.rotation, look, 1f - Mathf.Exp(-10f * dt));
                }
            }

            float yawRate = dt > 0.0001f ? Mathf.DeltaAngle(prevYaw, p.tf.eulerAngles.y) / dt : 0f;
            p.lastTurnBias = Mathf.Clamp(yawRate / 180f, -1f, 1f);

            // Squash / stretch de anticipacion y animacion especifica amortiguada de cada especie
            AnimateRegularSpecies(p, vulnerable, dt, actualFwdSpeed);

            // Linea de telegrafia carmesi desactivada en Era III, AshArachnid y presas sangrando (usa bruma/particulas organicas)
            if (p.species == RegularSpecies.AshArachnid || _scaleIndex >= 3 || p.bleedTimer > 0f)
            {
                if (p.warnLine != null && p.warnLine.gameObject.activeSelf)
                    p.warnLine.gameObject.SetActive(false);
            }
            else if (p.state == PredState.Telegraph && p.warnLine != null)
            {
                Vector3 a = p.tf.position + Vector3.up * 0.16f;
                Vector3 b = a + p.lungeDir * LungeDistance;
                p.warnLine.SetPosition(0, a);
                p.warnLine.SetPosition(1, b);
                float u = 1f - Mathf.Clamp01(p.timer / TelegraphSeconds);
                float flicker = 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(Time.time * 22f));
                p.warnLine.widthMultiplier = Mathf.Lerp(0.6f, 1.35f, u);
                if (p.warnMat != null)
                {
                    Color c = PrimordiaPalette.PredatorCrimson;
                    c.a = Mathf.Lerp(0.32f, 0.88f, u) * flicker;
                    p.warnMat.SetColor("_BaseColor", c);
                }
            }

            if (vulnerable && player != null && (hitRegular || distPlayer < bodyHitRadius + 0.45f))
            {
                DevourPredator(p);
                return;
            }

            ApplyPredatorVisual(p, vulnerable ? 1f : 0f);
        }

        private bool EvaluateRegularHit(RegularPredator p, Vector3 playerPos, float playerRadius, out float minDist, out float effectiveRadius, out Vector3 sourcePos)
        {
            sourcePos = p.tf.position;
            float baseBodyR = p.species switch
            {
                RegularSpecies.Amoeba => 1.12f,
                RegularSpecies.Hydra => 1.15f,
                RegularSpecies.Chaetognath => 0.85f,
                RegularSpecies.Scolopendra => 0.86f,
                RegularSpecies.AshArachnid => 1.08f,
                _ => 0.95f
            };
            effectiveRadius = baseBodyR + playerRadius * 0.45f;
            minDist = Vector2.Distance(new Vector2(playerPos.x, playerPos.z), new Vector2(sourcePos.x, sourcePos.z));

            if (p.species == RegularSpecies.Chaetognath)
            {
                for (int s = 0; s < p.chaetSegments.Length; s += 2)
                {
                    Transform seg = p.chaetSegments[s];
                    if (seg == null) continue;
                    float segR = Mathf.Lerp(0.82f, 0.48f, s / 4f) + playerRadius * 0.45f;
                    float d = Vector2.Distance(new Vector2(playerPos.x, playerPos.z), new Vector2(seg.position.x, seg.position.z));
                    if (d < minDist)
                    {
                        minDist = d;
                        sourcePos = seg.position;
                        effectiveRadius = segR;
                    }
                    if (d < segR) return true;
                }
            }
            else if (p.species == RegularSpecies.Scolopendra)
            {
                for (int s = 0; s < p.scolopendraSegs.Length; s += 2)
                {
                    Transform seg = p.scolopendraSegs[s];
                    if (seg == null) continue;
                    float segR = Mathf.Lerp(0.88f, 0.50f, s / 5f) + playerRadius * 0.45f;
                    float d = Vector2.Distance(new Vector2(playerPos.x, playerPos.z), new Vector2(seg.position.x, seg.position.z));
                    if (d < minDist)
                    {
                        minDist = d;
                        sourcePos = seg.position;
                        effectiveRadius = segR;
                    }
                    if (d < segR) return true;
                }
            }
            return minDist < effectiveRadius;
        }

        private static void ResolveObbPushOut(ref Vector3 pos, float agentRadius, ScaleRig.OrientedBoxObstacle box)
        {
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
                    lx = (lx >= 0f ? 1f : -1f) * (box.halfLength + agentRadius);
                else
                    lz = (lz >= 0f ? 1f : -1f) * (box.halfWidth + agentRadius);
                Vector2 outPos = box.centerXZ + axisX * lx + axisZ * lz;
                pos.x = outPos.x;
                pos.z = outPos.y;
            }
            else
            {
                Vector2 closest = box.centerXZ + axisX * cx + axisZ * cz;
                Vector2 toP = new Vector2(pos.x - closest.x, pos.z - closest.y);
                float dist = toP.magnitude;
                if (dist < agentRadius)
                {
                    Vector2 pushDir = dist > 0.0005f ? toP / dist : (d.sqrMagnitude > 0.0005f ? d.normalized : axisZ);
                    Vector2 outPos = closest + pushDir * agentRadius;
                    pos.x = outPos.x;
                    pos.z = outPos.y;
                }
            }
        }

        private Vector3 ComputeEra3ObstacleAvoidanceSteering(
            Vector3 pos,
            Vector3 desiredDir,
            float agentRadius,
            float lookAhead,
            float phaseTieBreaker,
            bool avoidVenom,
            ref int avoidSign,
            ref float avoidLockTimer,
            float dt)
        {
            Vector2 fwd = new Vector2(desiredDir.x, desiredDir.z);
            if (fwd.sqrMagnitude < 0.0001f)
            {
                LastEra3SteeringDeflectionDegDebug = 0f;
                return desiredDir;
            }
            fwd.Normalize();
            Vector2 posXZ = new Vector2(pos.x, pos.z);
            Vector2 steer = fwd;
            if (avoidLockTimer > 0f) avoidLockTimer = Mathf.Max(0f, avoidLockTimer - dt);

            ScaleRig activeRig = Scale3MycorrhizalRig.Instance != null
                ? (ScaleRig)Scale3MycorrhizalRig.Instance
                : (ScaleSpaceManager.Instance != null ? ScaleSpaceManager.Instance.ActiveRig : null);

            bool anyHit = false;
            if (activeRig != null && activeRig.Obstacles != null)
            {
                IReadOnlyList<Vector3> obsList = activeRig.Obstacles;
                for (int i = 0; i < obsList.Count; i++)
                {
                    Vector3 obs = obsList[i];
                    if (AccumulateCircleAvoidance(posXZ, fwd, new Vector2(obs.x, obs.y), obs.z + agentRadius + 0.55f, lookAhead, 1.85f, phaseTieBreaker, ref steer, ref avoidSign, ref avoidLockTimer))
                        anyHit = true;
                }
            }

            if (activeRig != null && activeRig.ObbObstacles != null)
            {
                IReadOnlyList<ScaleRig.OrientedBoxObstacle> obbList = activeRig.ObbObstacles;
                for (int i = 0; i < obbList.Count; i++)
                {
                    ScaleRig.OrientedBoxObstacle box = obbList[i];
                    Vector2 axisX = box.axisXZ.sqrMagnitude > 0.0001f ? box.axisXZ.normalized : Vector2.right;
                    Vector2 axisZ = new Vector2(-axisX.y, axisX.x);
                    Vector2 rel = posXZ - box.centerXZ;
                    float lx = Mathf.Clamp(Vector2.Dot(rel, axisX), -box.halfLength, box.halfLength);
                    float lz = Mathf.Clamp(Vector2.Dot(rel, axisZ), -box.halfWidth, box.halfWidth);
                    Vector2 closest = box.centerXZ + axisX * lx + axisZ * lz;
                    if (AccumulateCircleAvoidance(posXZ, fwd, closest, agentRadius + 0.80f, lookAhead, 2.0f, phaseTieBreaker, ref steer, ref avoidSign, ref avoidLockTimer))
                        anyHit = true;
                }
            }

            if (avoidVenom && PlayerOrganismController.Instance != null)
            {
                PlayerOrganismController.Instance.GetActiveVenomClouds(_venomCloudBuffer);
                for (int i = 0; i < _venomCloudBuffer.Count; i++)
                {
                    Vector4 vc = _venomCloudBuffer[i];
                    Vector2 centerXZ = new Vector2(vc.x, vc.z);
                    float cloudSafeR = vc.w + agentRadius + 0.65f;
                    if (Vector2.Distance(posXZ, centerXZ) > vc.w * 0.92f)
                    {
                        if (AccumulateCircleAvoidance(posXZ, fwd, centerXZ, cloudSafeR, lookAhead + 1.2f, 2.25f, phaseTieBreaker, ref steer, ref avoidSign, ref avoidLockTimer))
                            anyHit = true;
                    }
                }
            }

            if (!anyHit && avoidLockTimer <= 0f)
                avoidSign = 0;

            if (steer.sqrMagnitude < 0.0001f)
                steer = fwd;
            steer.Normalize();

            LastEra3SteeringDeflectionDegDebug = Vector2.Angle(fwd, steer);
            return new Vector3(steer.x, 0f, steer.y);
        }

        private static bool AccumulateCircleAvoidance(
            Vector2 posXZ,
            Vector2 fwd,
            Vector2 obsCenter,
            float clearRadius,
            float lookAhead,
            float weight,
            float tieBreaker,
            ref Vector2 steer,
            ref int lockedSign,
            ref float lockTimer)
        {
            Vector2 toObs = obsCenter - posXZ;
            float dist = toObs.magnitude;
            if (dist > lookAhead + clearRadius) return false;

            float proj = Vector2.Dot(toObs, fwd);
            if (proj < -clearRadius * 0.35f) return false;

            Vector2 right = new Vector2(fwd.y, -fwd.x);
            float lateral = Vector2.Dot(toObs, right);
            if (Mathf.Abs(lateral) > clearRadius + 0.25f && dist > clearRadius) return false;

            float proximity = 1f - Mathf.Clamp01((dist - clearRadius * 0.5f) / Mathf.Max(0.4f, lookAhead));
            int sideSign;
            if (lockTimer > 0f && lockedSign != 0)
            {
                sideSign = lockedSign;
            }
            else
            {
                if (Mathf.Abs(lateral) > 0.08f)
                    sideSign = lateral > 0f ? -1 : 1;
                else
                    sideSign = Mathf.Sin(tieBreaker) >= 0f ? 1 : -1;
                lockedSign = sideSign;
                lockTimer = UnityEngine.Random.Range(0.75f, 1.10f);
            }

            Vector2 tangent = (right * sideSign + (dist > 0.001f ? (-toObs / dist) * 0.35f : Vector2.zero)).normalized;
            steer += tangent * (proximity * weight);
            return true;
        }

        private void AnimateRegularSpecies(RegularPredator p, bool vulnerable, float dt, float actualSpeedXZ = -1f)
        {
            float t = Time.time + p.phase;
            float speedNorm = Mathf.Clamp01(p.velocity.magnitude / 12f);

            // Squash & stretch de anticipacion/embestida
            float sZ = 1f;
            float sXY = 1f;
            if (p.state == PredState.Telegraph)
            {
                float u = 1f - Mathf.Clamp01(p.timer / TelegraphSeconds);
                sZ = Mathf.Lerp(1f, 0.78f, u);
                sXY = Mathf.Lerp(1f, 1.20f, u);
            }
            else if (p.state == PredState.Lunge)
            {
                sZ = 1.32f;
                sXY = 0.84f;
            }
            if (p.hitSquashTimer > 0f)
            {
                float u = p.hitSquashTimer / 0.18f;
                float hitWave = Mathf.Sin(u * Mathf.PI);
                sZ *= 1f - hitWave * 0.18f;
                sXY *= 1f + hitWave * 0.15f;
            }
            p.tf.localScale = new Vector3(PredatorScale * sXY, PredatorScale * sXY, PredatorScale * sZ);

            switch (p.species)
            {
                case RegularSpecies.Phage:
                {
                    float pulse = 1f + 0.12f * Mathf.Sin(t * (p.state == PredState.Telegraph ? 18f : 4.5f));
                    if (p.phageCapsid != null) p.phageCapsid.localScale = Vector3.one * pulse;
                    if (p.phageSheath != null)
                    {
                        float sheathY = p.state == PredState.Telegraph ? 0.65f : (p.state == PredState.Lunge ? 1.35f : 1.0f);
                        p.phageSheath.localScale = new Vector3(1.1f - (sheathY - 1f) * 0.25f, sheathY, 1.1f - (sheathY - 1f) * 0.25f);
                    }
                    float rowRate = p.state == PredState.Lunge ? 20f : 6.5f + speedNorm * 6f;
                    for (int l = 0; l < 6; l++)
                    {
                        Transform leg = p.phageLegs[l];
                        if (leg == null) continue;
                        float baseYaw = (l / 6f) * 360f + 30f;
                        float pitch = (p.state == PredState.Telegraph ? -22f : Mathf.Sin(t * rowRate + l * 1.05f) * 20f);
                        leg.localRotation = Quaternion.Euler(pitch, baseYaw, 0f);
                    }
                    if (p.state == PredState.Patrol && UnityEngine.Random.value < 0.06f)
                        EmitWakeParticle(p.tf.position, Vector3.up, PrimordiaPalette.PredatorCrimson, 0.14f);
                    break;
                }
                case RegularSpecies.Amoeba:
                {
                    if (p.amoebaCore != null)
                    {
                        float w = 1f + 0.14f * Mathf.Sin(t * 5.2f);
                        p.amoebaCore.localScale = new Vector3(w * 1.1f, 1.1f / Mathf.Sqrt(w), (2f - w) * 1.1f);
                    }
                    for (int i = 0; i < 5; i++)
                    {
                        Transform pod = p.amoebaPseudopods[i];
                        if (pod == null) continue;
                        float baseYaw = Mathf.Lerp(-72f, 72f, i / 4f);
                        float stretch = 0.78f + 0.42f * Mathf.Sin(t * (p.state == PredState.Lunge ? 14f : 4.6f) + i * 1.3f);
                        float reach = p.state == PredState.Lunge ? stretch * 1.45f : stretch;
                        float flare = p.state == PredState.Lunge ? 0.45f : 1.0f;
                        pod.localRotation = Quaternion.Euler(Mathf.Sin(t * 3.5f + i) * 8f, baseYaw * flare, 0f);
                        pod.localScale = new Vector3(1.1f - reach * 0.15f, 1f, reach);
                    }
                    break;
                }
                case RegularSpecies.Chaetognath:
                {
                    float sWaveRate = 7.5f + speedNorm * 10f;
                    float dampK = 1f - Mathf.Exp(-14f * Mathf.Max(0.002f, dt));
                    for (int s = 0; s < 5; s++)
                    {
                        Transform seg = p.chaetSegments[s];
                        if (seg == null) continue;
                        float amp = Mathf.Lerp(4f, 22f, s / 4f) * (vulnerable ? 0.7f : 1f);
                        float targetYaw = Mathf.Sin(t * sWaveRate - s * 0.85f) * amp;
                        p.chaetSegmentYaws[s] = Mathf.Lerp(p.chaetSegmentYaws[s], targetYaw, dampK);
                        seg.localRotation = Quaternion.Euler(0f, p.chaetSegmentYaws[s], 0f);
                    }
                    float jawOpen = p.state == PredState.Telegraph ? 42f : (p.state == PredState.Lunge ? 10f : 16f + 6f * Mathf.Sin(t * 4f));
                    for (int j = 0; j < 2; j++)
                    {
                        Transform jaw = p.chaetJaws[j];
                        if (jaw == null) continue;
                        float side = j == 0 ? -1f : 1f;
                        jaw.localRotation = Quaternion.Euler(0f, side * jawOpen, 0f);
                    }
                    break;
                }
                case RegularSpecies.Hydra:
                {
                    if (p.hydraBody != null)
                    {
                        float jet = Mathf.Sin(t * (p.state == PredState.Lunge ? 15f : 4.8f));
                        p.hydraBody.localScale = new Vector3(1f - jet * 0.14f, 1f - jet * 0.14f, 1f + jet * 0.18f);
                    }
                    float tentSpread = p.state == PredState.Telegraph ? 42f : (p.state == PredState.Lunge ? 14f : 26f);
                    for (int i = 0; i < 7; i++)
                    {
                        Transform tent = p.hydraTentacles[i];
                        if (tent == null) continue;
                        float ang = (i / 7f) * 360f;
                        float whip = Mathf.Sin(t * 7.5f + i * 0.9f) * 18f;
                        tent.localRotation = Quaternion.Euler(tentSpread + whip, ang, 0f);
                    }
                    break;
                }
                case RegularSpecies.Scolopendra:
                {
                    if (p.scolopendraIsPbr && p.scolopendraLocomotion != null)
                    {
                        float pbrSpeed = p.state == PredState.Lunge ? 1.0f : Mathf.Clamp01(actualSpeedXZ >= 0f ? actualSpeedXZ / Mathf.Max(0.5f, PatrolSpeed) : speedNorm);
                        p.scolopendraLocomotion.TickLocomotion(
                            dt,
                            pbrSpeed,
                            p.lastTurnBias,
                            false,
                            p.state == PredState.Telegraph,
                            0f,
                            actualSpeedXZ);
                    }
                    else
                    {
                        float slither = 8.2f + speedNorm * 11f;
                        for (int s = 0; s < 6; s++)
                        {
                            Transform seg = p.scolopendraSegs[s];
                            if (seg == null) continue;
                            float amp = Mathf.Lerp(6f, 24f, s / 5f) * (vulnerable ? 0.65f : 1f);
                            float yaw = Mathf.Sin(t * slither - s * 0.82f) * amp;
                            seg.localRotation = Quaternion.Euler(0f, yaw, 0f);
                            seg.localPosition = new Vector3(Mathf.Sin(t * slither - s * 0.82f) * 0.08f * s, 0.16f, 0.85f - s * 0.36f);
                        }
                    }
                    break;
                }
                case RegularSpecies.AshArachnid:
                {
                    if (p.arachnidIsPbr && p.arachnidLocomotion != null)
                    {
                        float pbrSpeed = p.state == PredState.Lunge ? 1.0f : Mathf.Clamp01(actualSpeedXZ >= 0f ? actualSpeedXZ / Mathf.Max(0.5f, PatrolSpeed) : speedNorm);
                        p.arachnidLocomotion.SetVenomSlowed(p.venomSlowTimer > 0f);
                        p.arachnidLocomotion.TickLocomotion(
                            dt,
                            pbrSpeed,
                            p.lastTurnBias,
                            false,
                            p.state == PredState.Telegraph,
                            0f,
                            actualSpeedXZ);
                    }
                    else
                    {
                        float speedMove01 = actualSpeedXZ >= 0f ? Mathf.Clamp01(actualSpeedXZ / Mathf.Max(0.5f, PatrolSpeed)) : speedNorm;
                        if (p.arachnidBody != null)
                        {
                            float crouch = p.state == PredState.Telegraph ? 0.16f : 0.28f;
                            p.arachnidBody.localPosition = new Vector3(0f, crouch, 0f);
                        }
                        float ampScale = p.state == PredState.Telegraph ? 0.35f : Mathf.Lerp(0.18f, 1.0f, speedMove01);
                        for (int leg = 0; leg < 8; leg++)
                        {
                            Transform legTf = p.arachnidLegs[leg];
                            if (legTf == null) continue;
                            float side = (leg % 2 == 0) ? -1f : 1f;
                            int pair = leg / 2;
                            float baseYaw = side * Mathf.Lerp(58f, 128f, pair / 3f);
                            float legPhase = p.stepPhase + ((leg + pair) % 2) * Mathf.PI;
                            float swing = Mathf.Sin(legPhase) * 24f * ampScale;
                            float lift = Mathf.Max(0f, Mathf.Cos(legPhase)) * 16f * ampScale;
                            legTf.localRotation = Quaternion.Euler(lift, baseYaw + swing * side, side * -12f);
                        }
                    }
                    break;
                }
            }
        }

        private void ApplyPredatorVisual(RegularPredator p, float vulnerable01)
        {
            if (p.mpb == null) return;
            Color baseCol = p.species switch
            {
                RegularSpecies.Amoeba => PrimordiaPalette.AmoebaAmber,
                RegularSpecies.Chaetognath => PrimordiaPalette.PredatorVolcanic,
                RegularSpecies.Hydra => PrimordiaPalette.HydraCrimson,
                RegularSpecies.Scolopendra => PrimordiaPalette.Hex("#8E2430"),
                RegularSpecies.AshArachnid => PrimordiaPalette.Hex("#5B2B68"),
                _ => PrimordiaPalette.PredatorCrimson
            };
            float boost = 0.62f;
            Color tint = baseCol;

            if (vulnerable01 > 0.5f)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 7.5f + p.phase);
                tint = Color.Lerp(PrimordiaPalette.PredatorVulnerable, Color.white, pulse * 0.18f);
                boost = 0.65f + pulse * 0.45f;
            }
            else if (p.state == PredState.Telegraph)
            {
                float flash = Mathf.Abs(Mathf.Sin(Time.time * 20f));
                tint = Color.Lerp(baseCol, PrimordiaPalette.Hex("#FFE0E6"), flash * 0.38f);
                boost = 0.95f + flash * 0.50f;
            }
            else if (p.state == PredState.Recover)
            {
                tint = p.stunTimer > 0f
                    ? Color.Lerp(baseCol, PrimordiaPalette.Hex("#FFD166"), 0.45f)
                    : Color.Lerp(baseCol, PrimordiaPalette.Hex("#5A1A2A"), 0.35f);
                boost = p.stunTimer > 0f ? 0.90f : 0.35f;
            }
            if (p.venomSlowTimer > 0f && vulnerable01 <= 0.5f)
            {
                tint = Color.Lerp(tint, PrimordiaPalette.Hex("#5CFF3B"), 0.50f);
                boost = Mathf.Max(boost, 0.78f);
            }

            if (p.stunTimer > 0f)
            {
                float shake = Mathf.Sin(Time.time * 48f + p.phase) * 0.14f;
                p.tf.localScale *= (1f + shake * 0.5f);
                p.tf.Rotate(Vector3.up, Mathf.Sin(Time.time * 42f) * 8f, Space.World);
            }

            if (p.species == RegularSpecies.Scolopendra && p.scolopendraIsPbr && p.scolopendraPbrRenderers.Count > 0)
            {
                float hostilePulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 4.2f + p.phase);
                Color pbrBase = new Color(0.84f, 0.82f, 0.82f, 1f);
                Color emCol = Color.Lerp(new Color(2.65f, 0.28f, 0.24f, 1f), new Color(3.30f, 0.42f, 0.34f, 1f), hostilePulse);
                if (vulnerable01 > 0.5f)
                {
                    float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 7.5f + p.phase);
                    pbrBase = Color.Lerp(pbrBase, PrimordiaPalette.PredatorVulnerable, 0.38f + pulse * 0.20f);
                    emCol = Color.Lerp(emCol, PrimordiaPalette.PredatorVulnerable * 2.2f, 0.65f);
                }
                else if (p.state == PredState.Telegraph)
                {
                    float flash = Mathf.Abs(Mathf.Sin(Time.time * 20f));
                    pbrBase = Color.Lerp(pbrBase, PrimordiaPalette.PredatorCrimson, 0.28f * flash);
                    emCol = Color.Lerp(emCol, new Color(3.60f, 0.55f, 0.35f, 1f), 0.55f * flash);
                }
                else if (p.state == PredState.Recover)
                {
                    pbrBase = p.stunTimer > 0f
                        ? Color.Lerp(pbrBase, PrimordiaPalette.Hex("#FFD166"), 0.35f)
                        : new Color(0.68f, 0.66f, 0.66f, 1f);
                    emCol *= 0.65f;
                }
                if (p.venomSlowTimer > 0f && vulnerable01 <= 0.5f)
                {
                    pbrBase = Color.Lerp(pbrBase, PrimordiaPalette.Hex("#5CFF3B"), 0.38f);
                    emCol = Color.Lerp(emCol, new Color(0.85f, 2.50f, 0.55f, 1f), 0.48f);
                }
                if (p.hitFlashTimer > 0f)
                {
                    float hf = Mathf.Clamp01(p.hitFlashTimer / 0.18f);
                    pbrBase = Color.Lerp(pbrBase, Color.white, hf * 0.72f);
                    emCol = Color.Lerp(emCol, new Color(3.8f, 1.4f, 1.3f, 1f), hf * 0.85f);
                }

                p.mpb.Clear();
                p.mpb.SetColor("_BaseColor", pbrBase);
                p.mpb.SetColor("_EmissionColor", emCol);
                for (int i = 0; i < p.scolopendraPbrRenderers.Count; i++)
                    if (p.scolopendraPbrRenderers[i] != null) p.scolopendraPbrRenderers[i].SetPropertyBlock(p.mpb);
                return;
            }

            if (p.species == RegularSpecies.AshArachnid && p.arachnidIsPbr && p.arachnidPbrRenderers.Count > 0)
            {
                float hostilePulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 4.8f + p.phase);
                Color pbrBase = new Color(0.86f, 0.84f, 0.86f, 1f);
                Color emCol = Color.Lerp(new Color(2.75f, 0.40f, 0.18f, 1f), new Color(3.40f, 0.58f, 0.26f, 1f), hostilePulse);
                if (vulnerable01 > 0.5f)
                {
                    float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 7.5f + p.phase);
                    pbrBase = Color.Lerp(pbrBase, PrimordiaPalette.PredatorVulnerable, 0.38f + pulse * 0.20f);
                    emCol = Color.Lerp(emCol, PrimordiaPalette.PredatorVulnerable * 2.2f, 0.65f);
                }
                else if (p.state == PredState.Telegraph)
                {
                    float flash = Mathf.Abs(Mathf.Sin(Time.time * 22f));
                    pbrBase = Color.Lerp(pbrBase, new Color(1.0f, 0.28f, 0.14f, 1f), 0.38f * flash);
                    emCol = Color.Lerp(emCol, new Color(4.20f, 0.72f, 0.24f, 1f), 0.72f * flash);
                }
                else if (p.state == PredState.Recover)
                {
                    pbrBase = p.stunTimer > 0f
                        ? Color.Lerp(pbrBase, PrimordiaPalette.Hex("#FFD166"), 0.35f)
                        : new Color(0.68f, 0.66f, 0.68f, 1f);
                    emCol *= 0.65f;
                }
                if (p.venomSlowTimer > 0f && vulnerable01 <= 0.5f)
                {
                    pbrBase = Color.Lerp(pbrBase, PrimordiaPalette.Hex("#5CFF3B"), 0.38f);
                    emCol = Color.Lerp(emCol, new Color(0.85f, 2.50f, 0.55f, 1f), 0.48f);
                }
                if (p.hitFlashTimer > 0f)
                {
                    float hf = Mathf.Clamp01(p.hitFlashTimer / 0.18f);
                    pbrBase = Color.Lerp(pbrBase, Color.white, hf * 0.72f);
                    emCol = Color.Lerp(emCol, new Color(3.8f, 1.4f, 1.3f, 1f), hf * 0.85f);
                }

                p.mpb.Clear();
                p.mpb.SetColor("_BaseColor", pbrBase);
                p.mpb.SetColor("_EmissionColor", emCol);
                for (int i = 0; i < p.arachnidPbrRenderers.Count; i++)
                    if (p.arachnidPbrRenderers[i] != null) p.arachnidPbrRenderers[i].SetPropertyBlock(p.mpb);
                return;
            }

            if (p.species == RegularSpecies.AshArachnid)
            {
                Color bodyBase = PrimordiaPalette.Hex("#252229");
                Color legBase = PrimordiaPalette.Hex("#1B191E");
                float bodyBoost = 0.16f;
                float legBoost = 0.06f;
                float bodyEmit = 0.06f;
                float legEmit = 0.0f;

                if (vulnerable01 > 0.5f)
                {
                    float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 7.5f + p.phase);
                    bodyBase = Color.Lerp(bodyBase, PrimordiaPalette.PredatorVulnerable, 0.55f + pulse * 0.20f);
                    legBase = Color.Lerp(legBase, PrimordiaPalette.PredatorVulnerable, 0.42f + pulse * 0.16f);
                    bodyBoost = 0.38f + pulse * 0.24f;
                    legBoost = 0.25f + pulse * 0.16f;
                    bodyEmit = 0.22f;
                }
                else if (p.state == PredState.Telegraph)
                {
                    float flash = Mathf.Abs(Mathf.Sin(Time.time * 20f));
                    bodyBase = Color.Lerp(bodyBase, PrimordiaPalette.Hex("#D96B1B"), 0.35f + flash * 0.35f);
                    legBase = Color.Lerp(legBase, PrimordiaPalette.Hex("#7C3A16"), 0.28f * flash);
                    bodyBoost = 0.32f + flash * 0.35f;
                    bodyEmit = 0.20f + flash * 0.18f;
                }
                else if (p.state == PredState.Recover)
                {
                    if (p.stunTimer > 0f)
                    {
                        bodyBase = Color.Lerp(bodyBase, PrimordiaPalette.Hex("#D99B26"), 0.40f);
                        bodyBoost = 0.36f;
                    }
                    else
                    {
                        bodyBase = Color.Lerp(bodyBase, new Color(0.10f, 0.10f, 0.12f, 1f), 0.35f);
                        bodyBoost = 0.08f;
                    }
                }
                if (p.venomSlowTimer > 0f && vulnerable01 <= 0.5f)
                {
                    bodyBase = Color.Lerp(bodyBase, PrimordiaPalette.Hex("#3FA82A"), 0.42f);
                    legBase = Color.Lerp(legBase, PrimordiaPalette.Hex("#2B781E"), 0.36f);
                    bodyBoost = Mathf.Max(bodyBoost, 0.28f);
                }

                for (int i = 0; i < p.renderers.Count; i++)
                {
                    MeshRenderer mr = p.renderers[i];
                    if (mr == null) continue;
                    bool isLeg = mr.gameObject.name.StartsWith("ArachnidLeg_", StringComparison.Ordinal);
                    p.mpb.Clear();
                    p.mpb.SetColor("_BaseColor", isLeg ? legBase : bodyBase);
                    p.mpb.SetColor("_InstanceTint", isLeg ? legBase : bodyBase);
                    p.mpb.SetFloat("_InstanceBoost", isLeg ? legBoost : bodyBoost);
                    p.mpb.SetFloat("_InstanceEmission", isLeg ? legEmit : bodyEmit);
                    mr.SetPropertyBlock(p.mpb);
                }
                return;
            }

            if (p.hitFlashTimer > 0f)
            {
                float hf = Mathf.Clamp01(p.hitFlashTimer / 0.18f);
                tint = Color.Lerp(tint, Color.white, hf * 0.75f);
                boost = Mathf.Max(boost, 1.0f + hf * 0.85f);
            }
            p.mpb.Clear();
            p.mpb.SetColor("_InstanceTint", tint);
            p.mpb.SetFloat("_InstanceBoost", boost);
            if (_scaleIndex >= 3)
                p.mpb.SetFloat("_InstanceEmission", boost * 0.45f);
            for (int i = 0; i < p.renderers.Count; i++)
                if (p.renderers[i] != null) p.renderers[i].SetPropertyBlock(p.mpb);
        }

        // ------------------------------------------------------------------ Leviatanes (Siguiente Era)

        private Vector3 EvaluateLeviathanPath(LeviathanActor act, float ang)
        {
            // Trayectoria amplia fluida para colosos 2x rodeando sin bloquear el centro
            float minR = Mathf.Max(_scaleIndex >= 2 ? 13.5f : 11.5f, _cfg.zone1Radius * 1.04f);
            float maxR = Mathf.Max(minR + 5.5f, OuterRadius - 2.0f);
            float rMod = 0.5f + 0.5f * Mathf.Sin(ang * 2.0f + act.phase);
            float r = Mathf.Lerp(minR, maxR, rMod);
            float x = Mathf.Cos(ang) * r;
            float z = Mathf.Sin(ang) * r;
            float groundY = PlaneY + TerrainRelief.GroundOffset(_scaleIndex, x, z);
            float yOff = GetLeviathanGroundOffset(act);
            float bob = (act.profile != null && act.profile.isColossusQuadruped) ? 0f : Mathf.Sin(Time.time * 1.1f + act.phase) * 0.16f;
            return new Vector3(x, groundY + yOff + bob, z);
        }

        private void UpdateLeviathan(LeviathanActor act, float dt, PlayerOrganismController player, Vector3 playerPos, bool playerInSanctuary)
        {
            if (!act.active)
            {
                if (act.respawnTimer > 0f)
                {
                    act.respawnTimer -= dt;
                    if (act.respawnTimer <= 0f)
                        ActivateLeviathan(act, UnityEngine.Random.Range(0f, Mathf.PI * 2f));
                }
                return;
            }
            if (act.profile == null) return;

            if (act.isDyingCollapse)
            {
                act.deathCollapseTimer -= dt;
                act.currentForwardSpeed = 0f;
                act.currentVelocityXZ = Vector3.zero;
                act.lastActualSpeedXZ = 0f;
                if (!act.deathCollapseDustDone && act.deathCollapseTimer <= 0.42f)
                {
                    act.deathCollapseDustDone = true;
                    Scale3MycorrhizalRig.Instance?.EmitFootstepDust(act.tf.position, heavy: true);
                }
                if (act.colossusIsPbr && act.colossusLocomotion != null)
                    act.colossusLocomotion.TickLocomotion(dt, 0f, 0f, false, false, 0f, 0f);
                ApplyColossusGroundedPose(act, dt, isCorpse: false);
                if (act.deathCollapseTimer <= 0f)
                    FinalizeColossusDefeat(act);
                return;
            }
            if (act.currentHp <= 0f)
            {
                DefeatLeviathan(act);
                return;
            }

            // En mundo abierto 7x7, si un Coloso se aleja > 120m del jugador, orientar su ruta hacia la region activa
            if (_scaleIndex >= 3 && Scale3ChunkManager.Instance != null && player != null)
            {
                float dLevPl = Vector2.Distance(new Vector2(act.tf.position.x, act.tf.position.z), new Vector2(playerPos.x, playerPos.z));
                if (dLevPl > 120f)
                {
                    float ang = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                    float rad = UnityEngine.Random.Range(45f, 70f);
                    act.tf.position = ClampToHuntBand(playerPos + new Vector3(Mathf.Cos(ang) * rad, 0f, Mathf.Sin(ang) * rad));
                }
            }

            if (act.overloadTimer > 0f)
                act.overloadTimer = Mathf.Max(0f, act.overloadTimer - dt);
            if (act.hitFlashTimer > 0f)
                act.hitFlashTimer = Mathf.Max(0f, act.hitFlashTimer - dt);
            if (act.hitSquashTimer > 0f)
                act.hitSquashTimer = Mathf.Max(0f, act.hitSquashTimer - dt);
            if (act.dashHitCooldown > 0f)
                act.dashHitCooldown = Mathf.Max(0f, act.dashHitCooldown - dt);
            if (act.calmRetreatTimer > 0f)
                act.calmRetreatTimer = Mathf.Max(0f, act.calmRetreatTimer - dt);
            if (act.venomSlowTimer > 0f)
                act.venomSlowTimer = Mathf.Max(0f, act.venomSlowTimer - dt);
            if (act.bleedTimer > 0f)
            {
                act.bleedTimer = Mathf.Max(0f, act.bleedTimer - dt);
                act.bleedVfxTimer -= dt;
                if (act.bleedVfxTimer <= 0f && !act.isDyingCollapse)
                {
                    act.bleedVfxTimer = 0.16f;
                    ShockwavePulseEffect.Instance?.EmitOrganicAreaSpores(act.tf.position + Vector3.up * 1.1f, 1.35f, PrimordiaPalette.Hex("#7A1219"), PrimordiaPalette.Hex("#B5262E"), 3, 0.55f, 1.55f);
                }
                act.bleedTickTimer -= dt;
                if (act.bleedTickTimer <= 0f && !act.isDyingCollapse && act.currentHp > 0f && IsLeviathanDamageableNow)
                {
                    act.bleedTickTimer = 0.5f;
                    DamageLeviathan(act, act.bleedDps * 0.5f, act.tf.position + Vector3.up * 1.2f, isVortex: true, silent: true);
                    if (!act.active) return;
                }
            }

            bool charging = act.areaChargeTimer > 0f || act.quakeImpactTimer > 0f;
            bool discharging = act.areaDischargeTimer > 0f;
            float overloadSpeedMult = act.overloadTimer > 0f ? 1.32f : 1.0f;

            Vector3 prevPos = act.tf.position;
            EcosystemEventManager evt = EcosystemEventManager.Instance;
            bool huntNucleus = evt != null && evt.HasActiveMutagenicNucleus;
            // Hotfix v0.2.1: recorte exacto del 50% en velocidad de carrera respecto al 2.0x de v0.2 (1.00x = justa desde todo el mapa)
            float raceMult = 1.0f;
            act.lastSpeedMultiplier = raceMult;
            float speedScale = (charging ? (act.profile.isColossusQuadruped ? 0.0f : 0.38f) : (discharging ? 0.55f : 1.0f)) * overloadSpeedMult * raceMult;
            Vector3 targetPos;
            bool hostile = _scaleIndex >= 2 && act.isProvokedByPlayer;
            float hostileRoll = 0f;
            float hostilePitch = 0f;
            float hostileArch = 0f;
            float hostileAnimBoost = 1f;

            if (act.profile.isColossusQuadruped)
            {
                Vector3 goalXZ = prevPos;
                float desiredSpeed = Mathf.Max(2.2f, act.profile.cruiseSpeed) * speedScale;
                float maxTurnRate = (hostile || huntNucleus) ? 76f : 38f;
                bool clampToProvoked = false;

                if (huntNucleus)
                {
                    Vector3 nuc = evt.MutagenicNucleusWorldPos;
                    goalXZ = new Vector3(nuc.x, prevPos.y, nuc.z);
                    Vector3 mouthPos = act.colossusHeadTf != null ? act.colossusHeadTf.position : act.tf.position;
                    float consumeDist = Vector2.Distance(new Vector2(mouthPos.x, mouthPos.z), new Vector2(nuc.x, nuc.z));
                    if (consumeDist <= 4.75f && evt.ConsumeMutagenicByLeviathan(mouthPos))
                        act.overloadTimer = 4.0f;
                }
                else if (act.calmRetreatTimer > 0f)
                {
                    desiredSpeed = Mathf.Max(2.6f, act.profile.cruiseSpeed) * 1.18f * (charging ? 0f : 1f);
                    goalXZ = ClampToProvokedHuntBand(prevPos + act.retreatDir * 8.0f);
                    clampToProvoked = true;
                    if (new Vector2(prevPos.x, prevPos.z).magnitude >= SanctuaryRadius + 14.5f)
                        act.calmRetreatTimer = 0f;
                }
                else if (hostile && player != null)
                {
                    clampToProvoked = true;
                    Vector3 toPl = playerPos - prevPos;
                    toPl.y = 0f;
                    float distXZ = toPl.magnitude;
                    Vector3 dirPl = distXZ > 0.01f ? toPl / distXZ : act.tf.forward;

                    if (act.lungeTimer > 0f)
                    {
                        act.lungeTimer = Mathf.Max(0f, act.lungeTimer - dt);
                        desiredSpeed = charging ? 0f : 13.4f;
                        goalXZ = ClampToProvokedHuntBand(prevPos + act.lungeDir * 8.0f);
                        hostilePitch = 2.5f;
                        hostileRoll = 1.5f;
                        hostileAnimBoost = 1.75f;
                        if (act.wakeTimer <= 0.04f)
                        {
                            Vector3 backFootL = act.tf.position - act.tf.forward * 2.2f - act.tf.right * 1.4f;
                            Vector3 backFootR = act.tf.position - act.tf.forward * 2.2f + act.tf.right * 1.4f;
                            Scale3MycorrhizalRig.Instance?.EmitFootstepDust(backFootL, heavy: true);
                            Scale3MycorrhizalRig.Instance?.EmitFootstepDust(backFootR, heavy: true);
                        }
                    }
                    else if (act.telegraphTimer > 0f)
                    {
                        act.telegraphTimer = Mathf.Max(0f, act.telegraphTimer - dt);
                        if (distXZ > 0.05f) act.lungeDir = dirPl;
                        desiredSpeed = 0.25f;
                        goalXZ = ClampToProvokedHuntBand(prevPos + act.lungeDir * 4.0f);
                        hostilePitch = -2.2f;
                        hostileAnimBoost = 1.35f;
                        if (act.telegraphTimer <= 0f)
                        {
                            act.lungeTimer = 0.72f;
                            PrimordiaAudio.Instance?.PlayLeviathanCharge();
                        }
                    }
                    else
                    {
                        act.attackCooldown -= dt;
                        goalXZ = playerInSanctuary
                            ? ClampToProvokedHuntBand(playerPos) + Vector3.Cross(Vector3.up, dirPl).normalized * 5.2f
                            : ClampToProvokedHuntBand(playerPos);
                        desiredSpeed = Mathf.Max(2.5f, act.profile.cruiseSpeed) * 2.05f * speedScale;
                        hostileAnimBoost = 1.62f;

                        if (act.attackCooldown <= 0f && !playerInSanctuary && distXZ <= 18.0f && !charging)
                        {
                            if (distXZ <= 8.5f && act.colossusLocomotion != null)
                            {
                                float side = Vector3.Dot(act.tf.right, dirPl) >= 0f ? 1f : -1f;
                                act.colossusLocomotion.TriggerLeviathanSweep(side);
                                act.attackCooldown = 3.2f;
                            }
                            else
                            {
                                act.telegraphTimer = 0.85f;
                                act.attackCooldown = UnityEngine.Random.Range(5.5f, 7.0f);
                                act.lungeDir = dirPl;
                                PopupRequested?.Invoke(Primordia.Core.LocalizationManager.Get("popup.colossal_charge"), act.tf.position + Vector3.up * 2.5f, PrimordiaPalette.PredatorCrimson);
                            }
                        }
                    }
                }
                else
                {
                    act.angle += act.angularSpeed * speedScale * dt;
                    goalXZ = EvaluateLeviathanPath(act, act.angle);
                }

                Vector3 toGoal = goalXZ - prevPos;
                toGoal.y = 0f;
                Vector3 desiredDir = toGoal.sqrMagnitude > 0.04f ? toGoal.normalized : act.tf.forward;

                // Desvio tangencial suave para respetar el radio del Santuario y el borde exterior sin atascarse
                Vector2 curXZ = new Vector2(prevPos.x, prevPos.z);
                float curR = curXZ.magnitude;
                float safeMinR = SanctuaryRadius + 2.8f;
                float safeMaxR = Mathf.Max(safeMinR + 4f, OuterRadius - 2.2f);
                if (curR > 0.01f && curR < safeMinR)
                {
                    Vector2 outR = curXZ / curR;
                    desiredDir = Vector3.Slerp(desiredDir, new Vector3(outR.x, 0f, outR.y), 0.72f).normalized;
                }
                else if (curR > safeMaxR)
                {
                    Vector2 inR = -curXZ / curR;
                    desiredDir = Vector3.Slerp(desiredDir, new Vector3(inR.x, 0f, inR.y), 0.65f).normalized;
                }

                float prevYaw = act.tf.eulerAngles.y;
                if (desiredDir.sqrMagnitude > 0.001f)
                {
                    Quaternion targetLook = Quaternion.LookRotation(desiredDir, Vector3.up);
                    act.tf.rotation = Quaternion.RotateTowards(act.tf.rotation, targetLook, maxTurnRate * dt);
                }
                float yawRate = dt > 0.0001f ? Mathf.DeltaAngle(prevYaw, act.tf.eulerAngles.y) / dt : 0f;
                act.lastTurnBias = Mathf.Clamp(yawRate / Mathf.Max(1f, maxTurnRate), -1f, 1f);

                Vector3 fwdXZ = act.tf.forward;
                fwdXZ.y = 0f;
                if (fwdXZ.sqrMagnitude < 0.0001f) fwdXZ = desiredDir;
                fwdXZ.Normalize();

                float distToGoal = toGoal.magnitude;
                if (!charging && (huntNucleus || hostile) && distToGoal < 1.25f)
                    desiredSpeed = Mathf.Min(desiredSpeed, distToGoal * 1.6f);

                float venomMult = act.venomSlowTimer > 0f ? (act.profile.isColossusQuadruped ? 0.76f : 0.65f) : 1.0f;
                float align = Mathf.Clamp(Vector3.Dot(fwdXZ, desiredDir), 0.15f, 1.0f);
                float targetFwdSpeed = charging ? 0f : desiredSpeed * align * venomMult;
                float accel = targetFwdSpeed < act.currentForwardSpeed ? 10.5f : 4.5f;
                act.currentForwardSpeed = Mathf.MoveTowards(act.currentForwardSpeed, targetFwdSpeed, accel * dt);
                act.currentVelocityXZ = fwdXZ * act.currentForwardSpeed;

                Vector3 next = prevPos + act.currentVelocityXZ * dt;
                if (clampToProvoked)
                    next = ClampToProvokedHuntBand(next);
                else
                {
                    Vector2 nxz = new Vector2(next.x, next.z);
                    float nr = nxz.magnitude;
                    if (nr > 0.001f && nr < SanctuaryRadius + 2.0f)
                    {
                        nxz = nxz / nr * (SanctuaryRadius + 2.0f);
                        next.x = nxz.x;
                        next.z = nxz.y;
                    }
                    else if (nr > OuterRadius)
                    {
                        nxz = nxz / nr * OuterRadius;
                        next.x = nxz.x;
                        next.z = nxz.y;
                    }
                }
                act.tf.position = next;
                act.angle = Mathf.Atan2(next.z, next.x);
                float movedFwd = dt > 0.0001f ? ((next.x - prevPos.x) * fwdXZ.x + (next.z - prevPos.z) * fwdXZ.z) / dt : 0f;
                act.lastActualSpeedXZ = Mathf.Max(0f, movedFwd);
            }
            else
            {
                if (huntNucleus)
                {
                    Vector3 nuc = evt.MutagenicNucleusWorldPos;
                    float yOff = GetLeviathanGroundOffset(act);
                    targetPos = new Vector3(nuc.x, GroundYAt(nuc) + yOff, nuc.z);
                    Vector3 toNuc = targetPos - prevPos;
                    toNuc.y = 0f;
                    float moveSpeed = Mathf.Max(2.2f, act.profile.cruiseSpeed) * speedScale;
                    Vector3 step = toNuc.magnitude > 0.05f ? toNuc.normalized * (moveSpeed * dt) : Vector3.zero;
                    if (step.magnitude > toNuc.magnitude) step = toNuc;
                    float nx = prevPos.x + step.x;
                    float nz = prevPos.z + step.z;
                    float bobH = Mathf.Sin(Time.time * 1.1f + act.phase) * 0.16f;
                    act.tf.position = new Vector3(nx, GroundYAt(new Vector3(nx, 0f, nz)) + yOff + bobH, nz);
                    act.angle = Mathf.Atan2(act.tf.position.z, act.tf.position.x);

                    Vector3 mouthPos = act.profile.isSegmentedArthropod
                        ? (act.headTf != null ? act.headTf.position : act.tf.position)
                        : (act.medusaBell != null ? act.medusaBell.position : act.tf.position);
                    float consumeDist = Vector2.Distance(new Vector2(mouthPos.x, mouthPos.z), new Vector2(nuc.x, nuc.z));
                    float consumeReach = act.profile.isSegmentedArthropod ? 4.4f : 3.8f;
                    if (consumeDist <= consumeReach)
                    {
                        if (evt.ConsumeMutagenicByLeviathan(mouthPos))
                            act.overloadTimer = 4.0f;
                    }
                }
                else if (act.calmRetreatTimer > 0f)
                {
                    float retSpd = Mathf.Max(2.6f, act.profile.cruiseSpeed) * 1.18f;
                    Vector3 next = prevPos + act.retreatDir * (retSpd * dt);
                    next = ClampToProvokedHuntBand(next);
                    next.y = GroundYAt(next) + GetLeviathanGroundOffset(act) + Mathf.Sin(Time.time * 1.1f + act.phase) * 0.16f;
                    act.tf.position = next;
                    act.angle = Mathf.Atan2(next.z, next.x);
                    if (new Vector2(next.x, next.z).magnitude >= SanctuaryRadius + 14.5f)
                        act.calmRetreatTimer = 0f;
                }
                else if (hostile && player != null)
                {
                    float yOff = GetLeviathanGroundOffset(act);
                    float hoverY = GroundYAt(prevPos) + yOff + Mathf.Sin(Time.time * 1.3f + act.phase) * 0.16f;
                    Vector3 toPl = playerPos - prevPos;
                    toPl.y = 0f;
                    float distXZ = toPl.magnitude;
                    Vector3 dirPl = distXZ > 0.01f ? toPl / distXZ : act.tf.forward;

                    if (act.lungeTimer > 0f)
                    {
                        act.lungeTimer = Mathf.Max(0f, act.lungeTimer - dt);
                        Vector3 next = prevPos + act.lungeDir * (13.5f * dt);
                        next.y = hoverY;
                        act.tf.position = ClampToProvokedHuntBand(next);
                        hostilePitch = 6f;
                        hostileRoll = 18f;
                        hostileAnimBoost = 2.1f;
                    }
                    else if (act.telegraphTimer > 0f)
                    {
                        act.telegraphTimer = Mathf.Max(0f, act.telegraphTimer - dt);
                        if (distXZ > 0.05f)
                            act.lungeDir = dirPl;
                        Quaternion look = Quaternion.LookRotation(act.lungeDir.sqrMagnitude > 0.01f ? act.lungeDir : dirPl, Vector3.up);
                        act.tf.rotation = Quaternion.Slerp(act.tf.rotation, look, 1f - Mathf.Exp(-8.5f * dt));
                        Vector3 brace = prevPos - act.lungeDir * (0.9f * dt);
                        brace.y = hoverY + 0.14f;
                        act.tf.position = ClampToProvokedHuntBand(brace);
                        hostilePitch = -12f;
                        hostileArch = 0.9f;
                        hostileAnimBoost = 1.95f;
                        if (act.telegraphTimer <= 0f)
                        {
                            act.lungeTimer = 0.72f;
                            PrimordiaAudio.Instance?.PlayLeviathanCharge();
                        }
                    }
                    else
                    {
                        act.attackCooldown -= dt;
                        Vector3 desired = playerInSanctuary
                            ? ClampToProvokedHuntBand(playerPos) + Vector3.Cross(Vector3.up, dirPl).normalized * 4.5f
                            : ClampToProvokedHuntBand(playerPos);
                        desired.y = hoverY;
                        Vector3 toTarget = desired - prevPos;
                        toTarget.y = 0f;
                        float chaseSpeed = Mathf.Max(2.5f, act.profile.cruiseSpeed) * 2.05f * speedScale;
                        Vector3 step = toTarget.magnitude > 0.05f ? toTarget.normalized * (chaseSpeed * dt) : Vector3.zero;
                        if (step.magnitude > toTarget.magnitude) step = toTarget;
                        Vector3 next = ClampToProvokedHuntBand(new Vector3(prevPos.x + step.x, hoverY, prevPos.z + step.z));
                        next.y = GroundYAt(next) + yOff + Mathf.Sin(Time.time * 1.3f + act.phase) * 0.16f;
                        act.tf.position = next;
                        hostileAnimBoost = 1.62f;

                        if (act.attackCooldown <= 0f && !playerInSanctuary && distXZ <= 18.0f)
                        {
                            act.telegraphTimer = 0.85f;
                            act.attackCooldown = UnityEngine.Random.Range(5.5f, 7.0f);
                            act.lungeDir = dirPl;
                            PopupRequested?.Invoke(Primordia.Core.LocalizationManager.Get("popup.colossal_charge"), act.tf.position + Vector3.up * 2.5f, PrimordiaPalette.PredatorCrimson);
                        }
                    }
                    act.angle = Mathf.Atan2(act.tf.position.z, act.tf.position.x);
                }
                else
                {
                    act.angle += act.angularSpeed * speedScale * dt;
                    targetPos = EvaluateLeviathanPath(act, act.angle);
                    Vector3 blendedXZ = Vector3.Lerp(prevPos, targetPos, 1f - Mathf.Exp(-3.4f * dt));
                    act.tf.position = new Vector3(blendedXZ.x, targetPos.y, blendedXZ.z);
                }

                Vector3 moveDelta = act.tf.position - prevPos;
                moveDelta.y = 0f;

                if (moveDelta.sqrMagnitude > 0.0001f)
                {
                    Quaternion look = Quaternion.LookRotation(moveDelta.normalized, Vector3.up);
                    act.tf.rotation = Quaternion.Slerp(act.tf.rotation, look, 1f - Mathf.Exp((hostile ? -9.0f : -3.5f) * dt));
                }
            }

            Vector3 totalStepXZ = act.tf.position - prevPos;
            totalStepXZ.y = 0f;
            if (dt > 0.0001f)
                act.lastEffectiveSpeed = totalStepXZ.magnitude / dt;

            // Fade-out suave de opacidad cuando un Coloso de Era I-II pasa directamente encima del jugador
            if (_scaleIndex <= 2 && !act.profile.isColossusQuadruped && player != null)
            {
                float dFade = ComputeLeviathanClosestXZDist(act, playerPos);
                float innerR = act.profile.contactRadius * 0.70f;
                float outerR = act.profile.contactRadius * 1.55f;
                float targetFade = (1f - Mathf.Clamp01((dFade - innerR) / Mathf.Max(0.5f, outerR - innerR))) * 0.60f;
                act.proximityFade = Mathf.MoveTowards(act.proximityFade, targetFade, dt * 3.2f);
            }
            else
            {
                act.proximityFade = 0f;
            }

            Color cPrim = act.profile.isColossusQuadruped
                ? PrimordiaPalette.Leviathan3Moss
                : (act.profile.isSegmentedArthropod ? PrimordiaPalette.Leviathan2Shell : PrimordiaPalette.Leviathan1Bell);
            Color cRib = act.profile.isColossusQuadruped
                ? PrimordiaPalette.Leviathan3Glow
                : (act.profile.isSegmentedArthropod ? PrimordiaPalette.Leviathan2Glow : PrimordiaPalette.Leviathan1Rib);
            Color cTrim = act.profile.isColossusQuadruped
                ? PrimordiaPalette.MycelialVein
                : (act.profile.isSegmentedArthropod ? PrimordiaPalette.Leviathan2Trim : PrimordiaPalette.Leviathan1Tentacle);
            if (hostile)
            {
                float hPulse = 0.30f + 0.14f * Mathf.Sin(Time.time * 6.5f + act.phase);
                cPrim = Color.Lerp(cPrim, PrimordiaPalette.PredatorCrimson, hPulse);
                cRib = Color.Lerp(cRib, PrimordiaPalette.MedusaMagenta, 0.45f);
            }

            act.rollDeg = Mathf.Lerp(act.rollDeg, hostileRoll, 1f - Mathf.Exp(-6f * dt));
            act.pitchDeg = Mathf.Lerp(act.pitchDeg, hostilePitch, 1f - Mathf.Exp(-6f * dt));
            act.animRateMult = huntNucleus ? 1.28f : hostileAnimBoost;
            act.spineArchAmp = hostileArch;
            act.corpseDecay01 = 0f;
            AnimateLeviathanRig(act, dt, cPrim, cRib, cTrim, huntNucleus || hostile);

            // Estela pesada de particulas + Habilidad de Area 100% Organica (cada 18-22s; 11-14s si hostil)
            act.wakeTimer -= dt;
            if (act.wakeTimer <= 0f)
            {
                act.wakeTimer = (huntNucleus || act.lungeTimer > 0f) ? 0.036f : (hostile ? 0.055f : 0.085f);
                Vector3 backDir = -act.tf.forward;
                Color wakeCol = huntNucleus ? PrimordiaPalette.AnomalocarisGold : (hostile ? PrimordiaPalette.PredatorCrimson : cRib);
                EmitWakeParticle(act.tf.position + backDir * 2.6f + Vector3.up * 0.15f, backDir, wakeCol, (huntNucleus || hostile) ? 0.72f : 0.58f);
            }

            UpdateLeviathanOrganicArea(act, dt, cRib, cTrim, player, playerPos, playerInSanctuary);

            if (act.profile.isColossusQuadruped)
                ApplyColossusGroundedPose(act, dt, isCorpse: false);

            if (act.swarmMarkedTimer > 0f) act.swarmMarkedTimer = Mathf.Max(0f, act.swarmMarkedTimer - dt);
            if (act.isotopeTimer > 0f)
            {
                act.isotopeTimer = Mathf.Max(0f, act.isotopeTimer - dt);
                if (act.isotopeTimer <= 0f) act.isotopeStacks = 0;
            }
            // Erosion continua de simbiontes si el Leviatan ya fue herido (solo Era III; en Era II solo Depredadora hiere Colosos)
            bool damageable = IsLeviathanDamageableNow;
            if (_scaleIndex >= 3 && damageable && act.currentHp < act.maxHp - 0.5f)
            {
                act.symbiontNibbleTimer -= dt;
                if (act.symbiontNibbleTimer <= 0f)
                {
                    act.symbiontNibbleTimer = 0.5f;
                    _sharedAllyBuffer.Clear();
                    ResourceNodeManager.Instance?.GetActiveAllyPositions(_sharedAllyBuffer);
                    int nearAllies = 0;
                    float allyReach = act.profile.isColossusQuadruped ? 10.6f : 8.5f;
                    for (int a = 0; a < _sharedAllyBuffer.Count; a++)
                    {
                        if (Vector2.Distance(new Vector2(_sharedAllyBuffer[a].x, _sharedAllyBuffer[a].z), new Vector2(act.tf.position.x, act.tf.position.z)) <= allyReach)
                            nearAllies++;
                    }
                    if (nearAllies > 0)
                    {
                        bool hasVenomSwarm = EconomyManager.Instance != null && EconomyManager.Instance.HasKeystone("ks_sym_venom_swarm");
                        float allyDmg = Mathf.Min(32f, nearAllies * 8f) * (hasVenomSwarm ? 1.18f : 1.0f);
                        DamageLeviathan(act, allyDmg, act.tf.position, isVortex: false, silent: true);
                        if (!act.active) return;
                    }
                }
            }

            // Embate de Impulso Flagelar (Shift) contra Leviatanes en Era II Forma 3+
            if (damageable && player != null && player.IsDashing && act.dashHitCooldown <= 0f)
            {
                Vector3 dashProbe = playerPos + player.transform.forward * 0.85f;
                if (EvaluateLeviathanBodyHit(act, dashProbe, 1.35f, out Vector3 ramPt))
                {
                    act.dashHitCooldown = 0.50f;
                    EconomyManager eco = EconomyManager.Instance;
                    float dashDmg = (95f + (eco != null ? eco.DashAbilityLevel * 18f : 18f)) * player.PredatoryDashPowerMultiplier;
                    Vector3 push = playerPos - ramPt;
                    push.y = 0f;
                    player.TriggerHitInvulnerability(0.65f, push.sqrMagnitude > 0.01f ? push.normalized * 0.45f : -player.transform.forward * 0.45f);
                    player.TriggerDashImpactRecoil(push.sqrMagnitude > 0.01f ? -push.normalized : player.transform.forward);
                    act.hitSquashTimer = 0.18f;
                    DamageLeviathan(act, dashDmg, ramPt, isVortex: false);
                    if (!act.active) return;
                }
            }

            UpdateLeviathanHpBar(act, damageable);

            // Regeneracion y cosecha aerea de Trufas Colosales sobre la espalda del Coloso Musgoso (Era III)
            if (act.profile.isColossusQuadruped && _scaleIndex >= 3)
                UpdateAndCheckColossusBackTruffles(act, dt, player, playerPos, damageable);

            // Dano por contacto multi-segmento preciso contra la silueta real del Leviatan (~88%)
            bool leapingAboveColossusBack = act.profile.isColossusQuadruped
                && player != null && player.IsLeaping
                && playerPos.y >= GroundYAt(act.tf.position) + 1.55f;
            if (player != null && !player.IsInvulnerable && !playerInSanctuary && !(damageable && player.IsDashing) && !leapingAboveColossusBack)
            {
                float playerProbeR = _scaleIndex >= 2 ? 0.70f : 0.55f;
                if (EvaluateLeviathanBodyHit(act, playerPos, playerProbeR, out Vector3 hitSource))
                {
                    Vector3 push = playerPos - hitSource;
                    push.y = 0f;
                    ApplyHitToPlayer(hitSource, push.sqrMagnitude > 0.01f ? push.normalized : act.tf.right, player, playerPos, isLeviathan: true);
                }
            }
        }

        private void AnimateLeviathanRig(LeviathanActor act, float dt, Color cPrim, Color cRib, Color cTrim, bool huntNucleus)
        {
            if (act == null || act.profile == null) return;

            if (act.shadowTf != null)
            {
                Vector3 wp = act.tf.position;
                if (act.profile.isColossusQuadruped)
                {
                    var shMr = act.shadowTf.GetComponent<MeshRenderer>();
                    var shMf = act.shadowTf.GetComponent<MeshFilter>();
                    Material softMat = GetOrCreateEra3SoftShadowMaterial();
                    Mesh shQuad = GetOrCreateEra3SoftShadowQuadMesh();
                    if (shMf != null && shQuad != null && shMf.sharedMesh != shQuad)
                        shMf.sharedMesh = shQuad;
                    if (shMr != null && softMat != null && shMr.sharedMaterial != softMat)
                        shMr.sharedMaterial = softMat;
                    Vector3 gNorm = TerrainRelief.SampleNormal(wp.x, wp.z);
                    act.shadowTf.position = new Vector3(wp.x, GroundYAt(wp) + 0.03f, wp.z);
                    act.shadowTf.rotation = Quaternion.FromToRotation(Vector3.up, gNorm);
                    act.shadowTf.localScale = new Vector3(6.8f, 1f, 8.8f);
                }
                else
                {
                    act.shadowTf.position = new Vector3(wp.x, PlaneY - 0.14f, wp.z);
                }
            }

            float t = Time.time + act.phase;
            float rate = Mathf.Max(0.15f, act.animRateMult);
            float archAmp = act.spineArchAmp;

            if (act.profile.isColossusQuadruped)
            {
                if (!act.colossusIsPbr && act.colossusRig != null)
                {
                    float swayAmp = 3.2f;
                    float pitchAmp = 2.1f;
                    float lumberRoll = act.rollDeg + Mathf.Sin(t * 2.1f * rate) * (act.corpseDecay01 > 0.01f ? 0f : swayAmp);
                    float lumberPitch = act.pitchDeg + Mathf.Cos(t * 4.2f * rate) * (act.corpseDecay01 > 0.01f ? 0f : pitchAmp);
                    act.colossusRig.transform.localRotation = Quaternion.Euler(lumberPitch, 0f, lumberRoll);
                }

                bool isQuakeTelegraphOrSlam = act.areaChargeTimer > 0f || act.quakeImpactTimer > 0f;
                if (act.colossusIsPbr && act.colossusLocomotion != null)
                {
                    float cruiseSpd = Mathf.Max(0.5f, act.profile.cruiseSpeed);
                    float realSpd = isQuakeTelegraphOrSlam ? 0f : act.lastActualSpeedXZ;
                    float pbrSpd = isQuakeTelegraphOrSlam ? 0f : Mathf.Clamp01(realSpd / cruiseSpd);
                    act.colossusLocomotion.SetColossusChargeState(act.lungeTimer > 0f);
                    act.colossusLocomotion.SetVenomSlowed(act.venomSlowTimer > 0f);
                    act.colossusLocomotion.TickLocomotion(
                        dt,
                        pbrSpd,
                        act.lastTurnBias,
                        false,
                        isQuakeTelegraphOrSlam,
                        act.corpseDecay01,
                        realSpd);
                }
                else
                {
                    for (int leg = 0; leg < act.colossusLegs.Length; leg++)
                    {
                        Transform legTf = act.colossusLegs[leg];
                        if (legTf == null) continue;
                        // Pares diagonales (0,3 y 1,2) en fase opuesta
                        float phaseOff = (leg == 0 || leg == 3) ? 0f : Mathf.PI;
                        float cycle = t * 4.0f * rate + phaseOff;
                        float swing = act.corpseDecay01 > 0.01f ? 4f : Mathf.Sin(cycle) * 22f;
                        float lift = act.corpseDecay01 > 0.01f ? 0f : Mathf.Max(0f, Mathf.Cos(cycle)) * 8f;
                        legTf.localRotation = Quaternion.Euler(swing, 0f, (leg % 2 == 0 ? 1f : -1f) * lift);
                    }

                    for (int f = 0; f < act.colossusFronds.Length; f++)
                    {
                        Transform fr = act.colossusFronds[f];
                        if (fr == null) continue;
                        float side = (f % 2 == 0) ? -1f : 1f;
                        float sway = Mathf.Sin(t * 2.8f + f * 1.1f) * 9f;
                        fr.localRotation = Quaternion.Euler(14f + sway, side * 35f, side * (18f + sway * 0.5f));
                    }
                }

                if (!act.colossusIsPbr && act.profile.hasHeavyFootsteps && act.corpseDecay01 <= 0.001f)
                {
                    act.footstepTimer -= dt * rate;
                    if (act.footstepTimer <= 0f)
                    {
                        act.footstepTimer = Mathf.Max(0.35f, act.profile.footstepInterval);
                        int legIdx = act.footstepLegIndex % act.colossusLegs.Length;
                        act.footstepLegIndex = (act.footstepLegIndex + 1) % act.colossusLegs.Length;
                        Transform footTf = act.colossusLegs[legIdx];
                        Vector3 stepPos = footTf != null ? footTf.TransformPoint(new Vector3(0f, -1.55f, 0f)) : act.tf.position;
                        HandleColossusPbrFootPlant(act, stepPos);
                    }
                }
            }
            else if (!act.profile.isSegmentedArthropod)
            {
                if (act.medusaRig != null)
                {
                    float swayRoll = act.rollDeg + (archAmp > 0.01f ? Mathf.Sin(t * 4.5f) * 9f * archAmp : 0f);
                    act.medusaRig.transform.localRotation = Quaternion.Euler(act.pitchDeg, 0f, swayRoll);
                }

                float contract = Mathf.Sin(t * 1.9f * rate);
                if (act.medusaBell != null)
                    act.medusaBell.localScale = new Vector3(1f + contract * 0.13f, 1f - contract * 0.14f, 1f + contract * 0.13f);

                for (int r = 0; r < act.medusaRibs.Length; r++)
                {
                    Transform rib = act.medusaRibs[r];
                    if (rib == null) continue;
                    float wave = 0.85f + 0.45f * Mathf.Sin(t * 4.2f * rate - r * 0.55f);
                    rib.localScale = Vector3.one * (0.15f * wave);
                }
                for (int f = 0; f < act.medusaFins.Length; f++)
                {
                    Transform fin = act.medusaFins[f];
                    if (fin == null) continue;
                    float side = f == 0 ? -1f : 1f;
                    fin.localRotation = Quaternion.Euler(0f, side * 12f, side * Mathf.Sin(t * 3.1f * rate + f) * 22f);
                }
                float tentSlerp = 1f - Mathf.Exp(-10f * dt);
                for (int tent = 0; tent < act.medusaTentacles.Length; tent++)
                {
                    Transform[] chain = act.medusaTentacles[tent];
                    if (chain == null) continue;
                    for (int s = 0; s < chain.Length; s++)
                    {
                        if (chain[s] == null) continue;
                        float yaw = Mathf.Sin(t * 3.4f * rate - s * 0.8f + tent * 0.65f) * (14f + s * 6f + archAmp * 10f);
                        float pitch = Mathf.Cos(t * 2.5f * rate - s * 0.7f + tent) * (8f + s * 4f);
                        chain[s].localRotation = Quaternion.Slerp(chain[s].localRotation, Quaternion.Euler(pitch, yaw, 0f), tentSlerp);
                    }
                }
            }
            else
            {
                if (act.arthropodRig != null)
                    act.arthropodRig.transform.localRotation = Quaternion.Euler(act.pitchDeg, 0f, act.rollDeg);

                if (act.corpseDecay01 <= 0.001f)
                {
                    act.historyHead = (act.historyHead + 1) % act.trailHistory.Length;
                    act.trailHistory[act.historyHead] = act.tf.position;
                }

                for (int a = 0; a < act.antennae.Length; a++)
                {
                    if (act.antennae[a] == null) continue;
                    float side = a == 0 ? -1f : 1f;
                    act.antennae[a].localRotation = Quaternion.Euler(0f, side * (145f + Mathf.Sin(t * 4.0f * rate + a) * 18f), 0f);
                }

                float platePosK = 1f - Mathf.Exp(-12f * dt);
                float plateRotK = 1f - Mathf.Exp(-11f * dt);
                for (int p = 0; p < act.plates.Length; p++)
                {
                    Transform pl = act.plates[p];
                    if (pl == null) continue;
                    if (act.corpseDecay01 <= 0.001f)
                    {
                        int histIdx = (act.historyHead - (p + 1) * 7 + act.trailHistory.Length) % act.trailHistory.Length;
                        Vector3 segPos = act.trailHistory[histIdx];
                        if (archAmp > 0.01f)
                            segPos += act.tf.right * (Mathf.Sin(t * 4.2f - p * 0.75f) * archAmp * 0.65f);
                        Vector3 fwd = p == 0 ? (act.tf.position - segPos) : (act.plates[p - 1].position - segPos);
                        fwd.y = 0f;
                        float sway = Mathf.Sin(t * 3.8f * rate - p * 0.65f) * (9f + archAmp * 14f);
                        pl.position = Vector3.Lerp(pl.position, segPos, platePosK);
                        if (fwd.sqrMagnitude > 0.0001f)
                        {
                            Quaternion targetRot = Quaternion.LookRotation(fwd.normalized, Vector3.up) * Quaternion.Euler(act.pitchDeg * 0.4f, sway, act.rollDeg);
                            pl.rotation = Quaternion.Slerp(pl.rotation, targetRot, plateRotK);
                        }
                    }
                    else
                    {
                        Vector3 eul = pl.rotation.eulerAngles;
                        Quaternion tilted = Quaternion.Euler(eul.x, eul.y, act.rollDeg);
                        pl.rotation = Quaternion.Slerp(pl.rotation, tilted, plateRotK);
                    }
                }

                for (int k = 0; k < act.paddles.Length; k++)
                {
                    Transform pad = act.paddles[k];
                    if (pad == null) continue;
                    int pair = k / 2;
                    float side = (k % 2 == 0) ? -1f : 1f;
                    float animRate = (huntNucleus ? 6.6f : 5.2f) * rate;
                    float amp = act.corpseDecay01 > 0.01f ? 4f : (huntNucleus ? 32f : 28f);
                    float rowYaw = Mathf.Sin(t * animRate - pair * 0.75f) * amp;
                    float rowRoll = Mathf.Cos(t * animRate - pair * 0.75f) * (act.corpseDecay01 > 0.01f ? 3f : 14f);
                    pad.localRotation = Quaternion.Euler(0f, side * rowYaw, side * rowRoll);
                }
            }

            float overload01 = Mathf.Clamp01(act.overloadTimer / 4.0f);
            float hit01 = Mathf.Clamp01(act.hitFlashTimer / 0.25f);
            float decay01 = Mathf.Clamp01(act.corpseDecay01);

            if (decay01 > 0.001f)
                act.tf.localScale = Vector3.one * (act.profile.baseScale * Mathf.Lerp(1.0f, 0.48f, decay01));

            if (act.profile.isColossusQuadruped)
            {
                Color slateRock = PrimordiaPalette.Hex("#8D99A1");
                Color barkBrown = PrimordiaPalette.Hex("#8A5B36");
                Color deepMoss = PrimordiaPalette.Hex("#2A6E33");
                Color fernMoss = PrimordiaPalette.Hex("#5CAD42");
                Color corpseDark = new Color(0.14f, 0.16f, 0.14f, 1f);
                Color flashCol = Color.Lerp(PrimordiaPalette.PredatorCrimson, PrimordiaPalette.AnomalocarisGold, 0.35f);

                void ApplyPartColor(MeshRenderer partMr, Color baseCol, float baseBoost, float baseEmit)
                {
                    if (partMr == null) return;
                    Color c = baseCol;
                    if (overload01 > 0.01f || huntNucleus)
                    {
                        Color overCol = PrimordiaPalette.AnomalocarisGold;
                        c = Color.Lerp(c, overCol, Mathf.Max(overload01 * 0.55f, huntNucleus ? 0.24f : 0f));
                    }
                    if (hit01 > 0.01f)
                        c = Color.Lerp(c, flashCol, hit01 * 0.85f);
                    if (decay01 > 0.001f)
                        c = Color.Lerp(c, corpseDark, decay01 * 0.86f);
                    float boost = (baseBoost + overload01 * 0.42f + hit01 * 0.85f) * (1f - decay01 * 0.88f);
                    act.mpb.SetColor("_InstanceTint", c);
                    act.mpb.SetFloat("_InstanceBoost", boost);
                    act.mpb.SetFloat("_InstanceEmission", (baseEmit + hit01 * 0.55f) * (1f - decay01 * 0.90f));
                    partMr.SetPropertyBlock(act.mpb);
                }

                if (act.colossusIsPbr && act.colossusPbrRenderers.Count > 0)
                {
                    Color pbrCol = Color.white;
                    if (overload01 > 0.01f || huntNucleus)
                        pbrCol = Color.Lerp(pbrCol, PrimordiaPalette.AnomalocarisGold, Mathf.Max(overload01 * 0.45f, huntNucleus ? 0.22f : 0f));
                    if (hit01 > 0.01f)
                        pbrCol = Color.Lerp(pbrCol, flashCol, hit01 * 0.65f);
                    if (decay01 > 0.001f)
                        pbrCol = Color.Lerp(pbrCol, corpseDark, decay01 * 0.82f);

                    act.mpb.Clear();
                    act.mpb.SetColor("_BaseColor", pbrCol);
                    act.mpb.SetColor("_EmissionColor", hit01 > 0.01f ? flashCol * (hit01 * 1.45f) : Color.black);
                    for (int i = 0; i < act.colossusPbrRenderers.Count; i++)
                        if (act.colossusPbrRenderers[i] != null) act.colossusPbrRenderers[i].SetPropertyBlock(act.mpb);
                }
                else
                {
                    ApplyPartColor(act.colossusBodyMr, slateRock, 0.32f, 0.08f);
                    ApplyPartColor(act.colossusHeadMr, Color.Lerp(slateRock, barkBrown, 0.24f), 0.34f, 0.10f);
                    ApplyPartColor(act.colossusMantleMr, deepMoss, 0.34f, 0.16f);
                    for (int leg = 0; leg < act.colossusLegMrs.Length; leg++)
                        ApplyPartColor(act.colossusLegMrs[leg], barkBrown, 0.28f, 0.06f);
                    for (int f = 0; f < act.colossusFrondMrs.Length; f++)
                        ApplyPartColor(act.colossusFrondMrs[f], (f % 2 == 0) ? deepMoss : fernMoss, 0.38f, 0.22f);
                }

                for (int tr = 0; tr < act.colossusTruffleMrs.Length; tr++)
                {
                    MeshRenderer trMr = act.colossusTruffleMrs[tr];
                    if (trMr == null || !act.colossusTruffleReady[tr]) continue;
                    float trPulse = 0.5f + 0.5f * Mathf.Sin(t * 4.5f + tr * 1.4f);
                    Color trCol = Color.Lerp(PrimordiaPalette.Hex("#B87420"), PrimordiaPalette.Hex("#F5B83D"), trPulse);
                    act.mpb.Clear();
                    act.mpb.SetColor("_InstanceTint", trCol);
                    act.mpb.SetFloat("_InstanceBoost", (0.34f + trPulse * 0.20f) * (1f - decay01 * 0.9f));
                    act.mpb.SetFloat("_InstanceEmission", (0.50f + trPulse * 0.32f) * (1f - decay01 * 0.9f));
                    trMr.SetPropertyBlock(act.mpb);
                }
                return;
            }

            for (int i = 0; i < act.bodyRenderers.Count; i++)
            {
                MeshRenderer mr = act.bodyRenderers[i];
                if (mr == null) continue;
                float u = i / (float)Mathf.Max(1, act.bodyRenderers.Count);
                float pulseWave = 0.5f + 0.5f * Mathf.Sin(t * 3.8f * rate - u * 6.0f);
                Color segCol = Color.Lerp(cPrim, Color.Lerp(cRib, cTrim, u), pulseWave * 0.75f);
                if (overload01 > 0.01f || huntNucleus)
                {
                    Color overCol = Color.Lerp(PrimordiaPalette.AnomalocarisGold, PrimordiaPalette.Hex("#FF4AD8"), 0.5f + 0.5f * Mathf.Sin(t * 9f - u * 5f));
                    segCol = Color.Lerp(segCol, overCol, Mathf.Max(overload01 * 0.75f, huntNucleus ? 0.32f : 0f));
                }
                if (hit01 > 0.01f)
                    segCol = Color.Lerp(segCol, Color.Lerp(PrimordiaPalette.PredatorCrimson, PrimordiaPalette.AnomalocarisGold, 0.35f), hit01 * 0.88f);
                if (decay01 > 0.001f)
                    segCol = Color.Lerp(segCol, new Color(0.10f, 0.14f, 0.18f, 1f), decay01 * 0.86f);

                float boost = (0.55f + pulseWave * 0.45f + overload01 * 0.52f + hit01 * 0.90f) * (1f - decay01 * 0.88f);
                act.mpb.SetColor("_InstanceTint", segCol);
                act.mpb.SetFloat("_InstanceBoost", boost);
                act.mpb.SetFloat("_InstanceFade", act.proximityFade);
                if (act.profile.isColossusQuadruped)
                    act.mpb.SetFloat("_InstanceEmission", boost * 0.42f);
                mr.SetPropertyBlock(act.mpb);
            }
        }

        // ------------------------------------------------------------------ Duelo Territorial 3D de Leviatanes

        public bool TriggerLeviathanDuelDebug()
        {
            EnsureInitialized();
            if (_cfg == null && ScaleSpaceManager.Instance != null && ScaleSpaceManager.Instance.ActiveRig != null)
                ConfigureForScale(ScaleSpaceManager.Instance.ActiveScaleIndex, ScaleSpaceManager.Instance.ActiveRig.Config);
            return StartLeviathanDuel(debugNearPlayer: true);
        }

        public void AdvanceLeviathanDuelToCorpseDebug()
        {
            if (_duelPhase == LeviathanDuelPhase.None)
                StartLeviathanDuel(debugNearPlayer: true);
            if (_duelPhase == LeviathanDuelPhase.Converging || _duelPhase == LeviathanDuelPhase.ApproachAndOrbit || _duelPhase == LeviathanDuelPhase.CombatExchange)
                EnterDuelDeathPhase();
        }

        public void SpawnDuelDebrisWaveNowDebug()
        {
            if (_duelPhase == LeviathanDuelPhase.None)
            {
                PlayerOrganismController p = PlayerOrganismController.Instance;
                Vector3 c = p != null ? p.transform.position + p.transform.forward * 6f : new Vector3(14f, PlaneY, 0f);
                _duelCenter = new Vector3(c.x, PlaneY + 0.58f, c.z);
            }
            SpawnDuelDebrisWave(UnityEngine.Random.Range(2, 5));
        }

        private bool StartLeviathanDuel(bool debugNearPlayer)
        {
            if (_cfg == null || _leviathans.Count < 2) return false;

            if (_duelPhase != LeviathanDuelPhase.None)
                ResetLeviathanDuelState();

            PlayerOrganismController player = PlayerOrganismController.Instance;
            float baseAng = player != null ? Mathf.Atan2(player.transform.position.z, player.transform.position.x) : 0.4f;
            if (!_leviathans[0].active)
            {
                float ang0 = _leviathans[1].active ? _leviathans[1].angle + Mathf.PI : baseAng + 1.35f;
                ActivateLeviathan(_leviathans[0], ang0);
            }
            if (!_leviathans[1].active)
            {
                float ang1 = _leviathans[0].angle + Mathf.PI * 0.92f;
                ActivateLeviathan(_leviathans[1], ang1);
            }
            if (!_leviathans[0].active || !_leviathans[1].active) return false;

            Vector3 p0 = _leviathans[0].tf.position;
            Vector3 p1 = _leviathans[1].tf.position;
            Vector3 mid = (p0 + p1) * 0.5f;
            float r = new Vector2(mid.x, mid.z).magnitude;
            float minR = SanctuaryRadius + 3.0f;
            float maxR = Mathf.Max(minR + 2f, OuterRadius - 4.0f);
            Vector2 midDir = r > 0.01f ? new Vector2(mid.x, mid.z) / r : new Vector2(Mathf.Cos(baseAng), Mathf.Sin(baseAng));
            float clampedR = Mathf.Clamp(r, minR, maxR);
            _duelCenter = new Vector3(midDir.x * clampedR, PlaneY + 0.58f, midDir.y * clampedR);

            _duelVictorIdx = UnityEngine.Random.value < 0.5f ? 0 : 1;
            _duelLoserIdx = _duelVictorIdx == 0 ? 1 : 0;
            _duelOrbitAngle = Mathf.Atan2(
                _leviathans[_duelVictorIdx].tf.position.z - _duelCenter.z,
                _leviathans[_duelVictorIdx].tf.position.x - _duelCenter.x);
            _duelPhase = LeviathanDuelPhase.Converging;
            _duelPhaseTimer = 18.0f;
            _duelTurnIndex = 0;
            _duelTotalExchanges = 9;
            _duelSubStage = 0;
            _duelSubTimer = 3.2f;
            _duelLoserIntegrity = 1f;
            _duelBioArcTimer = 0f;
            _duelSecondLootSpawned = false;
            _duelDebrisSpawnTimer = 1.6f;
            _duelAreaSkillCooldown = 3.2f;

            for (int i = 0; i < 2; i++)
            {
                LeviathanActor act = _leviathans[i];
                act.areaChargeTimer = 0f;
                act.areaDischargeTimer = 0f;
                act.isProvokedByPlayer = false;
                act.telegraphTimer = 0f;
                act.lungeTimer = 0f;
                act.calmRetreatTimer = 0f;
                if (act.areaFieldGo != null) act.areaFieldGo.SetActive(false);
                if (act.quakeCrackTf != null) act.quakeCrackTf.gameObject.SetActive(false);
                if (act.hpBarRoot != null) act.hpBarRoot.SetActive(false);
                ResetLeviathanVisualPose(act);
            }

            PrimordiaAudio.Instance?.PlayLeviathanDuelRoar();
            LeviathanDuelAnnouncement?.Invoke(
                Primordia.Core.LocalizationManager.Get("duel.announce_title"),
                Primordia.Core.LocalizationManager.Get("duel.announce_desc"));
            ToastRequested?.Invoke(Primordia.Core.LocalizationManager.Get("toast.duel_start"), PrimordiaPalette.PredatorCrimson);
            return true;
        }

        private void UpdateLeviathanDuelLifecycle(float dt, PlayerOrganismController player, Vector3 playerPos, bool playerInSanctuary)
        {
            if (_duelBioArcTimer > 0f)
            {
                _duelBioArcTimer = Mathf.Max(0f, _duelBioArcTimer - dt);
                UpdateDuelBioArcs();
                if (_duelBioArcTimer <= 0f) HideDuelBioArcs();
            }

            if (_duelPhase == LeviathanDuelPhase.None)
            {
                if (ActiveLeviathanCount >= 2)
                {
                    _bothLeviathansAliveSeconds += dt;
                    if (_bothLeviathansAliveSeconds >= DuelAutoWaitAfterTwoAlive)
                    {
                        _duelEvalTimer -= dt;
                        if (_duelEvalTimer <= 0f)
                        {
                            _duelEvalTimer = DuelEvalInterval;
                            if (UnityEngine.Random.value <= DuelAutoProbability)
                                StartLeviathanDuel(debugNearPlayer: false);
                        }
                    }
                }
                else
                {
                    _bothLeviathansAliveSeconds = 0f;
                    _duelEvalTimer = DuelEvalInterval;
                }
                return;
            }

            LeviathanActor victor = (_duelVictorIdx >= 0 && _duelVictorIdx < _leviathans.Count) ? _leviathans[_duelVictorIdx] : null;
            LeviathanActor loser = (_duelLoserIdx >= 0 && _duelLoserIdx < _leviathans.Count) ? _leviathans[_duelLoserIdx] : null;
            bool victorDead = victor == null || !victor.active || victor.isDyingCollapse || victor.currentHp <= 0f || (victor.root != null && !victor.root.activeSelf);
            bool loserDeadByPlayer = loser == null || !loser.active || loser.isDyingCollapse || loser.currentHp <= 0f || (loser.root != null && !loser.root.activeSelf);
            if (victorDead)
            {
                AbortDuelDueToParticipantDeath(victor);
                return;
            }
            if (loserDeadByPlayer)
            {
                AbortDuelDueToParticipantDeath(loser);
                return;
            }

            if (victor.hitFlashTimer > 0f) victor.hitFlashTimer = Mathf.Max(0f, victor.hitFlashTimer - dt);
            if (loser.hitFlashTimer > 0f) loser.hitFlashTimer = Mathf.Max(0f, loser.hitFlashTimer - dt);

            switch (_duelPhase)
            {
                case LeviathanDuelPhase.Converging:
                    UpdateDuelConverging(dt, victor, loser);
                    break;
                case LeviathanDuelPhase.ApproachAndOrbit:
                    UpdateDuelApproachOrbit(dt, victor, loser);
                    TickDuelDebrisRain(dt);
                    break;
                case LeviathanDuelPhase.CombatExchange:
                    UpdateDuelCombatExchange(dt, victor, loser);
                    TickDuelDebrisRain(dt);
                    break;
                case LeviathanDuelPhase.DeathSequence:
                    UpdateDuelDeathSequence(dt, victor, loser);
                    break;
                case LeviathanDuelPhase.CorpseDissolve:
                    UpdateDuelCorpseDissolve(dt, loser);
                    break;
            }

            // Animar visores 3D y dano de contacto mientras vivan/peleen (sin dano cuando ya es cadaver)
            AnimateDuelActor(victor, dt, isLoser: false);
            AnimateDuelActor(loser, dt, isLoser: true);

            if (_duelPhase != LeviathanDuelPhase.CorpseDissolve && player != null && !player.IsInvulnerable && !playerInSanctuary)
            {
                float playerProbeR = _scaleIndex >= 2 ? 0.70f : 0.55f;
                CheckDuelPlayerContact(victor, player, playerPos, playerProbeR);
                if (_duelPhase != LeviathanDuelPhase.DeathSequence)
                    CheckDuelPlayerContact(loser, player, playerPos, playerProbeR);
            }
        }

        private void CheckDuelPlayerContact(LeviathanActor act, PlayerOrganismController player, Vector3 playerPos, float playerProbeR)
        {
            if (player.IsInvulnerable) return;
            if (EvaluateLeviathanBodyHit(act, playerPos, playerProbeR, out Vector3 hitSource))
            {
                Vector3 push = playerPos - hitSource;
                push.y = 0f;
                ApplyHitToPlayer(hitSource, push.sqrMagnitude > 0.01f ? push.normalized : act.tf.right, player, playerPos, isLeviathan: true);
            }
        }

        private void AnimateDuelActor(LeviathanActor act, float dt, bool isLoser)
        {
            if (act == null || !act.active || act.profile == null) return;
            if (_duelPhase == LeviathanDuelPhase.CorpseDissolve && !isLoser) return;

            Color cPrim = act.profile.isColossusQuadruped
                ? PrimordiaPalette.Leviathan3Moss
                : (act.profile.isSegmentedArthropod ? PrimordiaPalette.Leviathan2Shell : PrimordiaPalette.Leviathan1Bell);
            Color cRib = act.profile.isColossusQuadruped
                ? PrimordiaPalette.Leviathan3Glow
                : (act.profile.isSegmentedArthropod ? PrimordiaPalette.Leviathan2Glow : PrimordiaPalette.Leviathan1Rib);
            Color cTrim = act.profile.isColossusQuadruped
                ? PrimordiaPalette.MycelialVein
                : (act.profile.isSegmentedArthropod ? PrimordiaPalette.Leviathan2Trim : PrimordiaPalette.Leviathan1Tentacle);

            // Parpadeo erratico y daño visual progresivo en el perdedor durante el duelo
            if (isLoser)
            {
                float dmgTint = Mathf.Clamp01(1f - _duelLoserIntegrity);
                if (dmgTint > 0.01f)
                    cPrim = Color.Lerp(cPrim, PrimordiaPalette.PredatorCrimson, dmgTint * 0.34f);
                if (_duelPhase == LeviathanDuelPhase.DeathSequence)
                {
                    float flicker = Mathf.Sin(Time.time * 26f) * 0.5f + 0.5f;
                    cPrim = Color.Lerp(cPrim, PrimordiaPalette.PredatorCrimson, flicker * 0.45f);
                }
            }

            AnimateLeviathanRig(act, dt, cPrim, cRib, cTrim, huntNucleus: _duelPhase == LeviathanDuelPhase.CombatExchange);
            if (act.profile.isColossusQuadruped)
            {
                bool isCorpse = isLoser && (_duelPhase == LeviathanDuelPhase.DeathSequence || _duelPhase == LeviathanDuelPhase.CorpseDissolve);
                ApplyColossusGroundedPose(act, dt, isCorpse);
            }
        }

        private void UpdateDuelConverging(float dt, LeviathanActor victor, LeviathanActor loser)
        {
            _duelPhaseTimer -= dt;
            Vector3 pV = victor.tf.position;
            Vector3 pL = loser.tf.position;
            Vector3 mid = (pV + pL) * 0.5f;
            float r = new Vector2(mid.x, mid.z).magnitude;
            float minR = SanctuaryRadius + 3.0f;
            float maxR = Mathf.Max(minR + 2f, OuterRadius - 4.0f);
            if (r > 0.01f)
            {
                Vector2 dir = new Vector2(mid.x, mid.z) / r;
                float clamped = Mathf.Clamp(r, minR, maxR);
                _duelCenter = Vector3.Lerp(_duelCenter, new Vector3(dir.x * clamped, PlaneY + 0.58f, dir.y * clamped), 1f - Mathf.Exp(-3f * dt));
            }

            MoveActorTowardDuelCenter(victor, dt);
            MoveActorTowardDuelCenter(loser, dt);

            bool colossusDuel = (victor.profile != null && victor.profile.isColossusQuadruped);
            float dist = Vector2.Distance(new Vector2(victor.tf.position.x, victor.tf.position.z), new Vector2(loser.tf.position.x, loser.tf.position.z));
            float minSep = colossusDuel ? 13.8f : 8.5f;
            if (dist < minSep)
            {
                if (colossusDuel)
                    EnforceColossusDuelSeparation(victor, loser, minSep);
                else if (dist > 0.01f)
                {
                    Vector3 sepDir = victor.tf.position - loser.tf.position;
                    sepDir.y = 0f;
                    sepDir.Normalize();
                    float push = (minSep - dist) * 0.5f;
                    victor.tf.position += sepDir * push;
                    loser.tf.position -= sepDir * push;
                }
            }
            float convergeDist = colossusDuel ? 16.5f : 12.0f;
            if (dist <= convergeDist || _duelPhaseTimer <= 0f)
            {
                _duelOrbitAngle = Mathf.Atan2(victor.tf.position.z - _duelCenter.z, victor.tf.position.x - _duelCenter.x);
                _duelPhase = LeviathanDuelPhase.ApproachAndOrbit;
                _duelPhaseTimer = DuelOrbitDuration;
                _duelDebrisSpawnTimer = 1.4f;
                PrimordiaAudio.Instance?.PlayLeviathanDuelRoar();
            }
        }

        private void MoveActorTowardDuelCenter(LeviathanActor act, float dt)
        {
            Vector3 cur = act.tf.position;
            Vector3 toC = _duelCenter - cur;
            toC.y = 0f;
            float spd = Mathf.Max(2.6f, act.profile != null ? act.profile.cruiseSpeed : 4.2f) * 1.15f;
            if (toC.sqrMagnitude > 0.04f)
            {
                Vector3 dir = toC.normalized;
                Vector3 step = dir * Mathf.Min(toC.magnitude, spd * dt);
                Vector3 next = ClampToHuntBand(cur + step);
                next.y = GroundYAt(next) + GetLeviathanGroundOffset(act) + (act.profile != null && act.profile.isColossusQuadruped ? 0f : Mathf.Sin(Time.time * 1.3f + act.phase) * 0.14f);
                act.tf.position = next;
                act.lastActualSpeedXZ = dt > 0.0001f ? Vector2.Distance(new Vector2(cur.x, cur.z), new Vector2(next.x, next.z)) / dt : spd;
                Quaternion look = Quaternion.LookRotation(dir, Vector3.up);
                act.tf.rotation = Quaternion.Slerp(act.tf.rotation, look, 1f - Mathf.Exp(-5.5f * dt));
            }
            else
            {
                act.lastActualSpeedXZ = 0f;
            }
            act.rollDeg = Mathf.Lerp(act.rollDeg, 0f, 1f - Mathf.Exp(-6f * dt));
            act.pitchDeg = Mathf.Lerp(act.pitchDeg, 0f, 1f - Mathf.Exp(-6f * dt));
            act.animRateMult = 1.55f;
            act.spineArchAmp = 0.45f;
            act.wakeTimer -= dt;
            if (act.wakeTimer <= 0f)
            {
                act.wakeTimer = 0.055f;
                EmitWakeParticle(act.tf.position - act.tf.forward * 2.4f, -act.tf.forward, PrimordiaPalette.AnomalocarisGold, 0.70f);
            }
        }

        private void TickDuelDebrisRain(float dt)
        {
            _duelDebrisSpawnTimer -= dt;
            if (_duelDebrisSpawnTimer <= 0f)
            {
                _duelDebrisSpawnTimer = UnityEngine.Random.Range(3.5f, 4.5f);
                SpawnDuelDebrisWave(UnityEngine.Random.Range(2, 5));
            }
        }

        private void SpawnDuelDebrisWave(int count)
        {
            Vector3 srcPos = _duelCenter + Vector3.up * 1.5f;
            if (_duelVictorIdx >= 0 && _duelVictorIdx < _leviathans.Count && _duelLoserIdx >= 0 && _duelLoserIdx < _leviathans.Count)
            {
                LeviathanActor v = _leviathans[_duelVictorIdx];
                LeviathanActor l = _leviathans[_duelLoserIdx];
                if (v != null && l != null && v.active && l.active)
                    srcPos = Vector3.Lerp(v.tf.position, l.tf.position, 0.5f) + Vector3.up * 1.55f;
            }
            LaunchParabolicRockWave(srcPos, count, 4.0f, 14.0f, 2.15f, 4.8f, isQuakeRock: _scaleIndex >= 3);
        }

        private void LaunchParabolicRockWave(
            Vector3 originPos,
            int count,
            float minDist,
            float maxDist,
            float impactRadius,
            float arcHeight,
            bool isQuakeRock)
        {
            float maxR = Mathf.Max(SanctuaryRadius + 2f, OuterRadius - 0.8f);
            float baseAngOffset = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            LastDuelDebrisOriginDebug = originPos;

            for (int i = 0; i < count; i++)
            {
                DuelDebrisStrike slot = null;
                for (int k = 0; k < _duelDebris.Count; k++)
                {
                    if (!_duelDebris[k].active) { slot = _duelDebris[k]; break; }
                }
                if (slot == null) break;

                // En Terremoto Sismico o duel wave, distribucion radial 360 grados con ligera variacion organica
                float sectorAng = baseAngOffset + (i / (float)Mathf.Max(1, count)) * Mathf.PI * 2f + UnityEngine.Random.Range(-0.22f, 0.22f);
                float dist = UnityEngine.Random.Range(minDist, maxDist);
                Vector3 wp = new Vector3(originPos.x + Mathf.Cos(sectorAng) * dist, 0f, originPos.z + Mathf.Sin(sectorAng) * dist);
                Vector2 xz = new Vector2(wp.x, wp.z);
                if (xz.magnitude > maxR) xz = xz.normalized * maxR;
                wp = new Vector3(xz.x, GroundYAt(wp), xz.y);

                slot.active = true;
                slot.originPos = originPos;
                slot.targetPos = wp;
                slot.arcPeakHeight = arcHeight + UnityEngine.Random.Range(-0.55f, 0.95f);
                slot.impactRadius = impactRadius;
                slot.isRockChunk = isQuakeRock || _scaleIndex >= 3;
                slot.elapsed = 0f;
                slot.totalFallTime = UnityEngine.Random.Range(0.78f, 1.08f) + (isQuakeRock ? i * 0.04f : i * 0.09f);
                slot.rotSpeed = new Vector3(UnityEngine.Random.Range(95f, 210f), UnityEngine.Random.Range(-180f, 180f), UnityEngine.Random.Range(85f, 175f));

                slot.root.SetActive(true);
                slot.warnTf.position = new Vector3(wp.x, wp.y + 0.06f, wp.z);
                slot.warnTf.rotation = Quaternion.identity;
                slot.warnTf.localScale = Vector3.one * impactRadius;
                slot.chunkTf.position = originPos;
                slot.chunkTf.localScale = Vector3.one * UnityEngine.Random.Range(0.72f, 1.08f);
                if (slot.chunkMat != null)
                {
                    Color c = slot.isRockChunk
                        ? PrimordiaPalette.Hex("#6B5B45")
                        : Color.Lerp(PrimordiaPalette.AnomalocarisGold, PrimordiaPalette.PredatorCrimson, 0.35f);
                    slot.chunkMat.SetColor("_BaseColor", c);
                }

                if (isQuakeRock)
                    TotalQuakeRocksLaunchedDebug++;
            }
        }

        private void UpdateDuelDebrisPool(float dt, PlayerOrganismController player, Vector3 playerPos, bool playerInSanctuary)
        {
            for (int i = 0; i < _duelDebris.Count; i++)
            {
                DuelDebrisStrike s = _duelDebris[i];
                if (!s.active) continue;

                s.elapsed += dt;
                float u = Mathf.Clamp01(s.elapsed / Mathf.Max(0.1f, s.totalFallTime));
                Vector3 pos = Vector3.Lerp(s.originPos, s.targetPos + Vector3.up * 0.14f, u);
                pos.y += 4f * s.arcPeakHeight * u * (1f - u);
                s.chunkTf.position = pos;
                s.chunkTf.Rotate(s.rotSpeed * dt, Space.Self);

                float pulse = 0.90f + 0.14f * Mathf.Sin(Time.time * 18f + i);
                s.warnTf.localScale = Vector3.one * (s.impactRadius * pulse);
                if (s.warnMat != null)
                {
                    Color wc = Color.Lerp(new Color(0.86f, 0.34f, 0.14f, 0.26f), new Color(0.98f, 0.62f, 0.18f, 0.56f), u);
                    s.warnMat.SetColor("_BaseColor", wc);
                }

                if (u >= 1f)
                {
                    if (s.isRockChunk)
                    {
                        PrimordiaAudio.Instance?.PlayRockImpactThud();
                        ShockwavePulseEffect.Instance?.SpawnCollectPop(s.targetPos, PrimordiaPalette.Hex("#8B6947"));
                        ShockwavePulseEffect.Instance?.EmitOrganicAreaSpores(s.targetPos, s.impactRadius,
                            PrimordiaPalette.Hex("#785C3A"), PrimordiaPalette.AnomalocarisGold, 18, 2.2f, 6.8f);
                    }
                    else
                    {
                        PrimordiaAudio.Instance?.PlayDetritusImpact();
                        ShockwavePulseEffect.Instance?.SpawnCollectPop(s.targetPos, PrimordiaPalette.PredatorCrimson);
                        ShockwavePulseEffect.Instance?.EmitOrganicAreaSpores(s.targetPos, s.impactRadius,
                            PrimordiaPalette.AnomalocarisGold, PrimordiaPalette.PredatorCrimson, 14, 1.6f, 5.2f);
                    }
                    if (player != null && !player.IsInvulnerable && !player.IsLeaping && !playerInSanctuary)
                    {
                        float d = Vector2.Distance(new Vector2(playerPos.x, playerPos.z), new Vector2(s.targetPos.x, s.targetPos.z));
                        if (d <= s.impactRadius)
                        {
                            Vector3 push = playerPos - s.targetPos;
                            push.y = 0f;
                            ApplyHitToPlayer(s.targetPos, push.sqrMagnitude > 0.01f ? push.normalized : Vector3.forward, player, playerPos, isLeviathan: false);
                        }
                    }
                    s.active = false;
                    s.root.SetActive(false);
                }
            }
        }

        private void UpdateDuelApproachOrbit(float dt, LeviathanActor victor, LeviathanActor loser)
        {
            _duelOrbitAngle += dt * 0.56f;
            bool colossusDuel = victor.profile != null && victor.profile.isColossusQuadruped;
            float orbitR = colossusDuel ? 8.2f : 5.4f;
            MoveDuelPairInOrbit(dt, victor, loser, orbitR, rollAmp: 11f, animRate: 1.45f, spineArch: 1.0f);
            if (colossusDuel)
                EnforceColossusDuelSeparation(victor, loser, 13.2f);

            _duelPhaseTimer -= dt;
            if (_duelPhaseTimer <= 0f)
            {
                _duelPhase = LeviathanDuelPhase.CombatExchange;
                _duelTurnIndex = 0;
                _duelSubStage = 0;
                _duelSubTimer = 2.8f;
            }
        }

        private void UpdateDuelCombatExchange(float dt, LeviathanActor victor, LeviathanActor loser)
        {
            // Ultimos 2 golpes siempre los propina el vencedor
            bool victorAttacks = (_duelTurnIndex >= _duelTotalExchanges - 2) || (_duelTurnIndex % 2 == 0);
            LeviathanActor attacker = victorAttacks ? victor : loser;
            LeviathanActor defender = victorAttacks ? loser : victor;

            // Habilitar habilidades de area activas durante los intercambios de duelo
            _duelAreaSkillCooldown -= dt;
            if (_duelAreaSkillCooldown <= 0f && _duelSubStage == 0)
            {
                _duelAreaSkillCooldown = 6.2f;
                PlayerOrganismController pl = PlayerOrganismController.Instance;
                Vector3 pPos = pl != null ? pl.transform.position : Vector3.zero;
                bool pSanc = new Vector2(pPos.x, pPos.z).magnitude < _cfg.zone1Radius;
                if (attacker.profile != null && attacker.profile.isColossusQuadruped)
                {
                    TriggerColossusSeismicSlam(attacker, pl, pPos, pSanc, rockCount: 6);
                }
                else
                {
                    // Descarga bioelectrica/Voronoi del atacante durante el duelo en Eras I-II
                    if (attacker.areaFieldGo != null)
                    {
                        attacker.areaChargeTimer = 0f;
                        attacker.areaDischargeTimer = 1.0f;
                        attacker.areaDamageApplied = false;
                        PrimordiaAudio.Instance?.PlayLeviathanDischarge();
                        ShockwavePulseEffect.Instance?.EmitOrganicAreaSpores(attacker.tf.position + Vector3.up * 0.25f,
                            attacker.areaRadius * 0.55f, PrimordiaPalette.AnomalocarisGold, PrimordiaPalette.MedusaMagenta, 32, 3.2f, 9.5f);
                    }
                }
            }

            _duelSubTimer -= dt;
            switch (_duelSubStage)
            {
                case 0: // Orbita tensa de preparacion
                    _duelOrbitAngle += dt * 0.66f;
                    bool prepColossus = victor.profile != null && victor.profile.isColossusQuadruped;
                    float prepOrbitR = prepColossus ? 8.2f : 5.4f;
                    MoveDuelPairInOrbit(dt, victor, loser, prepOrbitR, rollAmp: 8f, animRate: 1.40f, spineArch: 0.75f);
                    if (prepColossus)
                        EnforceColossusDuelSeparation(victor, loser, 13.2f);
                    if (_duelSubTimer <= 0f)
                    {
                        _duelSubStage = 1;
                        _duelSubTimer = 0.65f;
                        _duelStrikeStart = attacker.tf.position;
                    }
                    break;

                case 1: // Anticipacion enroscada
                {
                    Vector3 prevAtkPos = attacker.tf.position;
                    Vector3 toDef = defender.tf.position - prevAtkPos;
                    toDef.y = 0f;
                    Vector3 dir = toDef.sqrMagnitude > 0.01f ? toDef.normalized : attacker.tf.forward;
                    Vector3 coilPos = _duelStrikeStart - dir * 1.45f;
                    bool atkColossus = attacker.profile != null && attacker.profile.isColossusQuadruped;
                    coilPos.y = atkColossus ? (GroundYAt(coilPos) + GetLeviathanGroundOffset(attacker)) : (PlaneY + 0.72f);
                    attacker.tf.position = Vector3.Lerp(prevAtkPos, coilPos, 1f - Mathf.Exp(-7f * dt));
                    attacker.tf.rotation = Quaternion.Slerp(attacker.tf.rotation, Quaternion.LookRotation(dir, Vector3.up), 1f - Mathf.Exp(-10f * dt));
                    attacker.pitchDeg = atkColossus ? -2.2f : -14f;
                    attacker.rollDeg = 0f;
                    attacker.spineArchAmp = 1.15f;
                    attacker.animRateMult = 2.1f;
                    attacker.lastActualSpeedXZ = dt > 0.0001f ? Vector2.Distance(new Vector2(prevAtkPos.x, prevAtkPos.z), new Vector2(attacker.tf.position.x, attacker.tf.position.z)) / dt : 0f;
                    defender.lastActualSpeedXZ = 0f;

                    Vector3 defToAtk = -dir;
                    defender.tf.rotation = Quaternion.Slerp(defender.tf.rotation, Quaternion.LookRotation(defToAtk, Vector3.up), 1f - Mathf.Exp(-7f * dt));
                    defender.pitchDeg = 0f;
                    defender.animRateMult = 1.35f;

                    if (atkColossus)
                        EnforceColossusDuelSeparation(attacker, defender, 13.2f);

                    if (_duelSubTimer <= 0f)
                    {
                        _duelSubStage = 2;
                        _duelSubTimer = 0.44f;
                        _duelStrikeStart = attacker.tf.position;
                        float strikeGap = atkColossus ? 11.2f : 2.1f;
                        _duelStrikeTarget = defender.tf.position - dir * strikeGap;
                        _duelStrikeTarget.y = atkColossus ? (GroundYAt(_duelStrikeTarget) + GetLeviathanGroundOffset(attacker)) : (PlaneY + 0.60f);
                    }
                    break;
                }

                case 2: // Embestida rapida con inclinacion
                {
                    Vector3 prevAtkPos = attacker.tf.position;
                    float frac = 1f - Mathf.Clamp01(_duelSubTimer / 0.44f);
                    float eased = 1f - Mathf.Pow(1f - frac, 2.2f);
                    attacker.tf.position = Vector3.Lerp(_duelStrikeStart, _duelStrikeTarget, eased);
                    bool atkColossus = attacker.profile != null && attacker.profile.isColossusQuadruped;
                    attacker.pitchDeg = atkColossus ? 2.2f : 6f;
                    attacker.rollDeg = atkColossus ? ((_duelTurnIndex % 2 == 0 ? 1f : -1f) * 1.8f) : ((_duelTurnIndex % 2 == 0 ? 1f : -1f) * 24f);
                    attacker.animRateMult = 2.4f;
                    if (atkColossus)
                        EnforceColossusDuelSeparation(attacker, defender, 10.6f);
                    attacker.lastActualSpeedXZ = dt > 0.0001f ? Vector2.Distance(new Vector2(prevAtkPos.x, prevAtkPos.z), new Vector2(attacker.tf.position.x, attacker.tf.position.z)) / dt : 0f;
                    defender.lastActualSpeedXZ = 0f;

                    attacker.wakeTimer -= dt;
                    if (attacker.wakeTimer <= 0f)
                    {
                        attacker.wakeTimer = 0.03f;
                        EmitWakeParticle(attacker.tf.position - attacker.tf.forward * 2.0f, -attacker.tf.forward, PrimordiaPalette.AnomalocarisGold, 0.78f);
                    }

                    if (_duelSubTimer <= 0f)
                    {
                        _duelSubStage = 3;
                        _duelSubTimer = 0.14f; // Hitstop breve de impacto
                        TriggerDuelStrikeImpact(attacker, defender);
                    }
                    break;
                }

                case 3: // Hitstop de impacto
                    attacker.animRateMult = 0.25f;
                    defender.animRateMult = 0.25f;
                    attacker.lastActualSpeedXZ = 0f;
                    defender.lastActualSpeedXZ = 0f;
                    if (attacker.profile != null && attacker.profile.isColossusQuadruped)
                        EnforceColossusDuelSeparation(attacker, defender, 10.6f);
                    if (_duelSubTimer <= 0f)
                    {
                        _duelSubStage = 4;
                        _duelSubTimer = 0.58f;
                    }
                    break;

                case 4: // Latigazo de retroceso + chispas + recuperacion
                {
                    Vector3 prevDefPos = defender.tf.position;
                    bool defColossus = defender.profile != null && defender.profile.isColossusQuadruped;
                    defender.tf.position += _duelRecoilDir * (5.2f * (1f - Mathf.Clamp01(1f - _duelSubTimer / 0.58f)) * dt);
                    defender.rollDeg = defColossus ? 0f : Mathf.Lerp(32f, 0f, 1f - Mathf.Clamp01(_duelSubTimer / 0.58f));
                    defender.pitchDeg = defColossus ? -2.0f : 10f;
                    defender.animRateMult = 2.6f;

                    attacker.rollDeg = Mathf.Lerp(attacker.rollDeg, 0f, 1f - Mathf.Exp(-7f * dt));
                    attacker.pitchDeg = Mathf.Lerp(attacker.pitchDeg, 0f, 1f - Mathf.Exp(-7f * dt));
                    attacker.lastActualSpeedXZ = 0f;
                    if (defColossus)
                        EnforceColossusDuelSeparation(attacker, defender, 13.2f);
                    defender.lastActualSpeedXZ = dt > 0.0001f ? Vector2.Distance(new Vector2(prevDefPos.x, prevDefPos.z), new Vector2(defender.tf.position.x, defender.tf.position.z)) / dt : 0f;

                    if (_duelSubTimer <= 0f)
                    {
                        _duelTurnIndex++;
                        if (_duelTurnIndex >= _duelTotalExchanges)
                        {
                            EnterDuelDeathPhase();
                        }
                        else
                        {
                            _duelSubStage = 0;
                            _duelSubTimer = 3.2f;
                        }
                    }
                    break;
                }
            }
        }

        private void TriggerDuelStrikeImpact(LeviathanActor attacker, LeviathanActor defender)
        {
            Vector3 hitPos = Vector3.Lerp(attacker.tf.position, defender.tf.position, 0.55f);
            Vector3 dir = defender.tf.position - attacker.tf.position;
            dir.y = 0f;
            _duelRecoilDir = dir.sqrMagnitude > 0.01f ? dir.normalized : attacker.tf.forward;

            defender.hitFlashTimer = 0.35f;
            if (defender == _leviathans[_duelLoserIdx])
                _duelLoserIntegrity = Mathf.Max(0.08f, _duelLoserIntegrity - 0.16f);

            PrimordiaAudio.Instance?.PlayLeviathanDuelImpact();
            bool isColossusClash = attacker.profile != null && attacker.profile.isColossusQuadruped;
            if (isColossusClash && attacker.colossusLocomotion != null)
                attacker.colossusLocomotion.TriggerLeviathanSweep(_duelTurnIndex % 2 == 0 ? 1f : -1f);
            if (defender.profile != null && defender.profile.isColossusQuadruped && defender.colossusLocomotion != null)
                defender.colossusLocomotion.TriggerHitFlinch();
            ShockwavePulseEffect.Instance?.SpawnPulse(hitPos, 6.6f);
            ShockwavePulseEffect.Instance?.EmitOrganicAreaSpores(hitPos, 4.8f, PrimordiaPalette.AnomalocarisGold, PrimordiaPalette.PredatorCrimson, 32, 3.5f, 10.5f);

            if (isColossusClash)
            {
                Vector3 clashMid = (attacker.tf.position + defender.tf.position) * 0.5f;
                clashMid.y = GroundYAt(clashMid) + 1.35f;
                EmitColossusClashBurst(clashMid);
                PlayerOrganismController pl = PlayerOrganismController.Instance;
                if (pl != null)
                {
                    float dPl = Vector2.Distance(new Vector2(pl.transform.position.x, pl.transform.position.z), new Vector2(clashMid.x, clashMid.z));
                    if (dPl <= 42f)
                    {
                        float atten = 1f - Mathf.Clamp01(dPl / 42f);
                        OrbitalCameraRig.Instance?.AddCameraShake(Mathf.Lerp(0.08f, 0.34f, atten * atten), 0.22f);
                    }
                }
            }

            // Al chocar fisicamente, los escombros/proyectiles nacen de los propios colosos
            LaunchParabolicRockWave(hitPos + Vector3.up * 1.45f, 3, 5.0f, 13.0f, 2.0f, 4.6f, isQuakeRock: _scaleIndex >= 3);

            // Cada 2-3 golpes: arcos bioelectricos entre ambos colosos + 4-6 trozos jugosos de biomasa
            if (_duelTurnIndex % 2 == 1)
            {
                _duelBioArcTimer = 0.70f;
                for (int i = 0; i < _duelBioArcs.Length; i++)
                    if (_duelBioArcs[i] != null) _duelBioArcs[i].gameObject.SetActive(true);
                UpdateDuelBioArcs();

                ResourceNodeManager.Instance?.SpawnBurstNodesAround(hitPos, 5, minTier: 2, maxTier: 3, spreadRadius: 4.5f);
                EconomyManager eco = EconomyManager.Instance;
                double chunkVal = eco != null ? Math.Max(45.0, eco.CurrentLevelXpRequired * 0.14) : 90.0;
                ScatterOrbs(hitPos, chunkVal, 6);
                PopupRequested?.Invoke(Primordia.Core.LocalizationManager.Get("popup.colossal_clash"), hitPos + Vector3.up * 2.2f, PrimordiaPalette.AnomalocarisGold);
            }
        }

        private void EnterDuelDeathPhase()
        {
            _duelPhase = LeviathanDuelPhase.DeathSequence;
            _duelPhaseTimer = DuelDeathDuration;
            HideDuelBioArcs();

            LeviathanActor victor = _leviathans[_duelVictorIdx];
            LeviathanActor loser = _leviathans[_duelLoserIdx];
            Vector3 crashPos = loser.tf.position;

            loser.hitFlashTimer = 0.6f;
            victor.overloadTimer = 3.5f;
            ReleaseColossusTrufflesOnDeath(loser, spawnGroundDrops: true);
            PrimordiaAudio.Instance?.PlayLeviathanDischarge();
            PrimordiaAudio.Instance?.PlayLeviathanDuelImpact();
            ShockwavePulseEffect.Instance?.SpawnMetamorphosisFlash(crashPos, PrimordiaPalette.AnomalocarisGold);
            ShockwavePulseEffect.Instance?.EmitOrganicAreaSpores(crashPos, 7.5f, PrimordiaPalette.PredatorCrimson, PrimordiaPalette.MedusaMagenta, 54, 4f, 12f);
            ToastRequested?.Invoke(Primordia.Core.LocalizationManager.Get("toast.duel_fall"), PrimordiaPalette.AnomalocarisGold);
        }

        private void UpdateDuelDeathSequence(float dt, LeviathanActor victor, LeviathanActor loser)
        {
            _duelPhaseTimer -= dt;
            float u = 1f - Mathf.Clamp01(_duelPhaseTimer / DuelDeathDuration);

            // Vencedor da una vuelta triunfal alejandose suavemente
            _duelOrbitAngle += dt * 0.52f;
            bool vicColossus = victor.profile != null && victor.profile.isColossusQuadruped;
            float vicOrbitR = vicColossus ? 10.25f : 8.2f;
            Vector3 vicTarget = _duelCenter + new Vector3(Mathf.Cos(_duelOrbitAngle) * vicOrbitR, 0f, Mathf.Sin(_duelOrbitAngle) * vicOrbitR);
            vicTarget.y = vicColossus ? (GroundYAt(vicTarget) + GetLeviathanGroundOffset(victor)) : (PlaneY + 0.62f);
            Vector3 vicPrev = victor.tf.position;
            Vector3 vicStep = vicTarget - vicPrev;
            victor.tf.position = Vector3.Lerp(vicPrev, vicTarget, 1f - Mathf.Exp(-3.0f * dt));
            victor.lastActualSpeedXZ = dt > 0.0001f ? Vector2.Distance(new Vector2(vicPrev.x, vicPrev.z), new Vector2(victor.tf.position.x, victor.tf.position.z)) / dt : 0f;
            loser.lastActualSpeedXZ = 0f;
            vicStep.y = 0f;
            if (vicStep.sqrMagnitude > 0.01f)
                victor.tf.rotation = Quaternion.Slerp(victor.tf.rotation, Quaternion.LookRotation(vicStep.normalized, Vector3.up), 1f - Mathf.Exp(-4f * dt));
            victor.rollDeg = Mathf.Lerp(victor.rollDeg, 0f, 1f - Mathf.Exp(-5f * dt));
            victor.pitchDeg = Mathf.Lerp(victor.pitchDeg, 0f, 1f - Mathf.Exp(-5f * dt));
            victor.animRateMult = 1.25f;

            // Perdedor desacelera, gira de costado (~74 grados) con espasmos y se posa en el fondo
            loser.rollDeg = Mathf.SmoothStep(0f, 74f, Mathf.Clamp01(u * 1.25f));
            loser.pitchDeg = Mathf.Sin(Time.time * 9f) * (1f - u) * 8f;
            loser.animRateMult = Mathf.Lerp(2.8f, 0.25f, u);
            Vector3 lp = loser.tf.position;
            bool loserColossus = loser.profile != null && loser.profile.isColossusQuadruped;
            float loserStartY = loserColossus ? (GroundYAt(lp) + GetLeviathanGroundOffset(loser)) : (PlaneY + 0.58f);
            float loserEndY = loserColossus ? (GroundYAt(lp) + 0.12f) : (PlaneY + 0.08f);
            lp.y = Mathf.Lerp(loserStartY, loserEndY, u);
            loser.tf.position = lp;

            if (UnityEngine.Random.value < dt * 8f)
            {
                ShockwavePulseEffect.Instance?.EmitOrganicAreaSpores(
                    loser.tf.position,
                    2.6f,
                    PrimordiaPalette.MedusaMagenta,
                    PrimordiaPalette.AnomalocarisGold,
                    4,
                    0.8f,
                    3.2f);
            }

            if (_duelPhaseTimer <= 0f)
            {
                _duelPhase = LeviathanDuelPhase.CorpseDissolve;
                _duelPhaseTimer = DuelCorpseDuration;
                _duelSecondLootSpawned = false;
                victor.angle = Mathf.Atan2(victor.tf.position.z, victor.tf.position.x);
                PrimordiaAudio.Instance?.PlayLeviathanCall();

                // Primera gran oleada de biomasa del cadaver (7 nodos + 7 orbes)
                SpawnDuelCorpseLootWave(loser.tf.position, waveIndex: 0);
            }
        }

        private void UpdateDuelCorpseDissolve(float dt, LeviathanActor loser)
        {
            _duelPhaseTimer -= dt;
            float u = 1f - Mathf.Clamp01(_duelPhaseTimer / DuelCorpseDuration);

            loser.rollDeg = 74f;
            loser.pitchDeg = 0f;
            loser.animRateMult = 0.20f;
            loser.corpseDecay01 = u;

            if (!_duelSecondLootSpawned && _duelPhaseTimer <= DuelCorpseDuration * 0.5f)
            {
                _duelSecondLootSpawned = true;
                SpawnDuelCorpseLootWave(loser.tf.position, waveIndex: 1);
            }

            if (_duelPhaseTimer <= 0f)
            {
                LeviathanActor victor = (_duelVictorIdx >= 0 && _duelVictorIdx < _leviathans.Count) ? _leviathans[_duelVictorIdx] : null;
                ReleaseColossusTrufflesOnDeath(loser, spawnGroundDrops: true);
                loser.active = false;
                loser.currentHp = 0f;
                loser.isDyingCollapse = false;
                loser.respawnTimer = 95f;
                if (loser.root != null) loser.root.SetActive(false);
                _duelPhase = LeviathanDuelPhase.None;
                _duelVictorIdx = -1;
                _duelLoserIdx = -1;
                _bothLeviathansAliveSeconds = 0f;
                _duelEvalTimer = DuelEvalInterval;
                if (victor != null && victor.active && !victor.isDyingCollapse && victor.currentHp > 0f)
                    ResetLeviathanVisualPose(victor);
            }
        }

        private void SpawnDuelCorpseLootWave(Vector3 corpsePos, int waveIndex)
        {
            int nodeCount = waveIndex == 0 ? 7 : 6;
            ResourceNodeManager.Instance?.SpawnBurstNodesAround(corpsePos, nodeCount, minTier: 2, maxTier: 3, spreadRadius: 6.2f);

            EconomyManager eco = EconomyManager.Instance;
            double orbTotal = eco != null ? Math.Max(180.0, eco.CurrentLevelXpRequired * 0.65) : 450.0;
            ScatterOrbs(corpsePos, orbTotal, 7);
            ShockwavePulseEffect.Instance?.SpawnCollectPop(corpsePos, PrimordiaPalette.AnomalocarisGold);
            PopupRequested?.Invoke(Primordia.Core.LocalizationManager.Get("popup.colossal_biomass"), corpsePos + Vector3.up * 2.1f, PrimordiaPalette.AnomalocarisGold);
        }

        private void MoveDuelPairInOrbit(float dt, LeviathanActor a, LeviathanActor b, float orbitR, float rollAmp, float animRate, float spineArch)
        {
            Vector3 pA = _duelCenter + new Vector3(Mathf.Cos(_duelOrbitAngle) * orbitR, 0f, Mathf.Sin(_duelOrbitAngle) * orbitR);
            Vector3 pB = _duelCenter + new Vector3(Mathf.Cos(_duelOrbitAngle + Mathf.PI) * orbitR, 0f, Mathf.Sin(_duelOrbitAngle + Mathf.PI) * orbitR);
            bool colA = a.profile != null && a.profile.isColossusQuadruped;
            bool colB = b.profile != null && b.profile.isColossusQuadruped;
            pA.y = colA ? (GroundYAt(pA) + GetLeviathanGroundOffset(a)) : (PlaneY + 0.58f + Mathf.Sin(Time.time * 1.4f + a.phase) * 0.14f);
            pB.y = colB ? (GroundYAt(pB) + GetLeviathanGroundOffset(b)) : (PlaneY + 0.58f + Mathf.Sin(Time.time * 1.4f + b.phase) * 0.14f);

            float kPos = 1f - Mathf.Exp(-4.5f * dt);
            Vector3 prevA = a.tf.position;
            Vector3 prevB = b.tf.position;
            a.tf.position = Vector3.Lerp(prevA, pA, kPos);
            b.tf.position = Vector3.Lerp(prevB, pB, kPos);
            if (dt > 0.0001f)
            {
                a.lastActualSpeedXZ = Vector2.Distance(new Vector2(prevA.x, prevA.z), new Vector2(a.tf.position.x, a.tf.position.z)) / dt;
                b.lastActualSpeedXZ = Vector2.Distance(new Vector2(prevB.x, prevB.z), new Vector2(b.tf.position.x, b.tf.position.z)) / dt;
            }

            Vector3 dirAB = (b.tf.position - a.tf.position); dirAB.y = 0f;
            Vector3 dirBA = -dirAB;
            if (dirAB.sqrMagnitude > 0.01f)
            {
                float kRot = 1f - Mathf.Exp(-6.5f * dt);
                a.tf.rotation = Quaternion.Slerp(a.tf.rotation, Quaternion.LookRotation(dirAB.normalized, Vector3.up), kRot);
                b.tf.rotation = Quaternion.Slerp(b.tf.rotation, Quaternion.LookRotation(dirBA.normalized, Vector3.up), kRot);
            }

            a.rollDeg = Mathf.Sin(Time.time * 2.4f + a.phase) * rollAmp;
            b.rollDeg = Mathf.Sin(Time.time * 2.4f + b.phase) * rollAmp;
            a.pitchDeg = 0f;
            b.pitchDeg = 0f;
            a.animRateMult = animRate;
            b.animRateMult = animRate;
            a.spineArchAmp = spineArch;
            b.spineArchAmp = spineArch;
        }

        private void EnforceColossusDuelSeparation(LeviathanActor a, LeviathanActor b, float minSep)
        {
            if (a == null || b == null || !a.active || !b.active || a.isDyingCollapse || b.isDyingCollapse || a.currentHp <= 0f || b.currentHp <= 0f || a.tf == null || b.tf == null)
                return;
            if (a.profile == null || !a.profile.isColossusQuadruped)
                return;

            Vector3 diff = a.tf.position - b.tf.position;
            diff.y = 0f;
            float dist = diff.magnitude;
            if (dist >= minSep)
                return;

            Vector3 sepDir = dist > 0.01f ? (diff / dist) : Vector3.right;
            float push = (minSep - dist) * 0.5f;
            Vector3 nextA = ClampToHuntBand(a.tf.position + sepDir * push);
            Vector3 nextB = ClampToHuntBand(b.tf.position - sepDir * push);
            nextA.y = GroundYAt(nextA) + GetLeviathanGroundOffset(a);
            nextB.y = GroundYAt(nextB) + GetLeviathanGroundOffset(b);
            a.tf.position = nextA;
            b.tf.position = nextB;
        }

        private void EnsureColossusClashBurstPool()
        {
            if (_colossusClashBurstPs != null) return;

            if (_colossusClashTex == null)
            {
                const int sz = 64;
                _colossusClashTex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
                float half = (sz - 1) * 0.5f;
                for (int y = 0; y < sz; y++)
                {
                    for (int x = 0; x < sz; x++)
                    {
                        float nx = (x - half) / half;
                        float ny = (y - half) / half;
                        float r2 = nx * nx + ny * ny;
                        float a = r2 < 1f ? Mathf.Exp(-3.6f * r2) * (1f - r2) : 0f;
                        _colossusClashTex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                    }
                }
                _colossusClashTex.Apply(false, true);
            }

            if (_colossusClashMat == null)
            {
                Shader sp = Shader.Find("Primordia/SoftParticle");
                if (sp != null)
                {
                    _colossusClashMat = new Material(sp);
                    _colossusClashMat.SetTexture("_BaseMap", _colossusClashTex);
                    _colossusClashMat.SetColor("_BaseColor", Color.white);
                    _colossusClashMat.SetFloat("_HdrScale", 1.30f);
                    _colossusClashMat.SetFloat("_MaxHdr", 1.50f);
                }
            }

            var go = new GameObject("__ColossusClashBurstPool");
            go.transform.SetParent(_root != null ? _root : transform, false);
            _colossusClashBurstPs = go.AddComponent<ParticleSystem>();

            var main = _colossusClashBurstPs.main;
            main.loop = false;
            main.playOnAwake = false;
            main.maxParticles = 28;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 0.65f;
            main.startLifetime = 0.55f;
            main.startSpeed = 4.0f;
            main.startSize = 0.35f;

            var em = _colossusClashBurstPs.emission;
            em.enabled = false;
            em.rateOverTime = 0f;

            var colLife = _colossusClashBurstPs.colorOverLifetime;
            colLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0.85f, 0.35f), new GradientAlphaKey(0f, 1f) });
            colLife.color = new ParticleSystem.MinMaxGradient(grad);

            var pr = go.GetComponent<ParticleSystemRenderer>();
            if (pr != null)
            {
                pr.shadowCastingMode = ShadowCastingMode.Off;
                pr.receiveShadows = false;
                if (_colossusClashMat != null)
                    pr.sharedMaterial = _colossusClashMat;
            }
        }

        private void EmitColossusClashBurst(Vector3 midPos)
        {
            EnsureColossusClashBurstPool();
            if (_colossusClashBurstPs == null) return;

            Color earthCol = PrimordiaPalette.Hex("#5B452E");
            Color blueSpark = PrimordiaPalette.Hex("#28D8FF");
            Color amberSpark = PrimordiaPalette.Hex("#FFB038");

            const int count = 24;
            for (int i = 0; i < count; i++)
            {
                float ang = (i / (float)count) * Mathf.PI * 2f + UnityEngine.Random.Range(-0.22f, 0.22f);
                bool isEarth = i < 12;
                Color col = isEarth ? earthCol : ((i % 2 == 0) ? blueSpark : amberSpark);
                col.a = isEarth ? 0.85f : 0.94f;

                float spd = isEarth ? UnityEngine.Random.Range(2.4f, 5.2f) : UnityEngine.Random.Range(4.2f, 8.2f);
                float vy = isEarth ? UnityEngine.Random.Range(1.4f, 3.6f) : UnityEngine.Random.Range(2.0f, 5.2f);
                var ep = new ParticleSystem.EmitParams
                {
                    position = midPos + new Vector3(Mathf.Cos(ang) * 0.45f, UnityEngine.Random.Range(-0.25f, 0.45f), Mathf.Sin(ang) * 0.45f),
                    velocity = new Vector3(Mathf.Cos(ang) * spd, vy, Mathf.Sin(ang) * spd),
                    startSize = isEarth ? UnityEngine.Random.Range(0.36f, 0.62f) : UnityEngine.Random.Range(0.18f, 0.34f),
                    startLifetime = isEarth ? UnityEngine.Random.Range(0.45f, 0.72f) : UnityEngine.Random.Range(0.32f, 0.56f),
                    startColor = col
                };
                _colossusClashBurstPs.Emit(ep, 1);
            }
            TotalColossusClashBurstsDebug++;
        }

        private void UpdateDuelBioArcs()
        {
            if (_duelVictorIdx < 0 || _duelLoserIdx < 0) return;
            Vector3 p0 = _leviathans[_duelVictorIdx].tf.position;
            Vector3 p1 = _leviathans[_duelLoserIdx].tf.position;
            if (_duelArcMat != null)
            {
                float fade = Mathf.Clamp01(_duelBioArcTimer / 0.70f);
                Color col = Color.Lerp(PrimordiaPalette.AnomalocarisGold, PrimordiaPalette.UiAccentCyan, 0.5f + 0.5f * Mathf.Sin(Time.time * 24f));
                col.a = fade * 0.85f;
                _duelArcMat.SetColor("_BaseColor", col);
            }

            Vector3 side = Vector3.Cross(Vector3.up, (p1 - p0).normalized);
            for (int i = 0; i < _duelBioArcs.Length; i++)
            {
                LineRenderer lr = _duelBioArcs[i];
                if (lr == null || !lr.gameObject.activeSelf) continue;
                for (int n = 0; n < lr.positionCount; n++)
                {
                    float frac = n / (float)(lr.positionCount - 1);
                    float env = Mathf.Sin(frac * Mathf.PI);
                    float jag = Mathf.Sin(frac * 18f + Time.time * 28f + i * 1.9f) * 1.25f * env;
                    float yOff = Mathf.Cos(frac * 12f - Time.time * 20f + i) * 0.65f * env;
                    Vector3 pt = Vector3.Lerp(p0, p1, frac) + side * (jag + (i - 1.5f) * 0.55f * env) + Vector3.up * (0.4f + yOff);
                    lr.SetPosition(n, pt);
                }
            }
        }

        private void UpdateLeviathanHpBar(LeviathanActor act, bool damageable)
        {
            if (act.hpBarRoot == null) return;
            bool show = act.active && damageable && act.currentHp < act.maxHp - 0.5f && act.currentHp > 0f;
            if (act.hpBarRoot.activeSelf != show)
                act.hpBarRoot.SetActive(show);
            if (!show) return;

            bool isColossus = act.profile != null && act.profile.isColossusQuadruped;
            Vector3 anchor = (isColossus && act.colossusIsPbr)
                ? act.tf.position
                : (isColossus
                    ? (act.colossusBody != null ? act.colossusBody.position : act.tf.position)
                    : (act.headTf != null ? act.headTf.position : act.tf.position));
            float hpYOffset = (isColossus && act.colossusIsPbr)
                ? (act.colossusTopLocalY * act.tf.localScale.y + 1.45f)
                : (isColossus ? (act.profile.baseScale * 1.65f) : 3.1f);
            act.hpBarRoot.transform.position = anchor + Vector3.up * hpYOffset;
            act.hpBarRoot.transform.localScale = Vector3.one * (isColossus ? 1.25f : 1.0f);
            Camera cam = Camera.main;
            if (cam != null)
                act.hpBarRoot.transform.rotation = cam.transform.rotation;

            float hp01 = Mathf.Clamp01(act.currentHp / Mathf.Max(1f, act.maxHp));
            if (act.hpFillTf != null)
            {
                float fullW = 4.4f;
                act.hpFillTf.localScale = new Vector3(fullW * hp01, 0.22f, 1f);
                act.hpFillTf.localPosition = new Vector3(-(fullW * (1f - hp01)) * 0.5f, 0f, -0.02f);
            }
        }

        private void ReleaseColossusTrufflesOnDeath(LeviathanActor act, bool spawnGroundDrops)
        {
            if (act == null || act.colossusTruffles == null || act.colossusTruffleReady == null) return;
            int readyTruffles = 0;
            for (int tr = 0; tr < act.colossusTruffles.Length; tr++)
            {
                if (tr < act.colossusTruffleReady.Length && act.colossusTruffleReady[tr])
                {
                    readyTruffles++;
                    act.colossusTruffleReady[tr] = false;
                }
                if (act.colossusTruffles[tr] != null && act.colossusTruffles[tr].gameObject.activeSelf)
                    act.colossusTruffles[tr].gameObject.SetActive(false);
            }
            if (readyTruffles > 0)
                act.pendingDeathTruffleCount = Mathf.Max(act.pendingDeathTruffleCount, readyTruffles);
            if (spawnGroundDrops && act.pendingDeathTruffleCount > 0 && _scaleIndex >= 3 && act.tf != null)
            {
                int dropCount = Mathf.Clamp(Mathf.Max(3, act.pendingDeathTruffleCount), 3, 5);
                act.pendingDeathTruffleCount = 0;
                ResourceNodeManager.Instance?.SpawnColossusDroppedTruffles(act.tf.position, dropCount);
            }
        }

        private void AbortDuelDueToParticipantDeath(LeviathanActor deadActor)
        {
            if (_duelPhase == LeviathanDuelPhase.None) return;

            LeviathanActor victor = (_duelVictorIdx >= 0 && _duelVictorIdx < _leviathans.Count) ? _leviathans[_duelVictorIdx] : null;
            LeviathanActor loser = (_duelLoserIdx >= 0 && _duelLoserIdx < _leviathans.Count) ? _leviathans[_duelLoserIdx] : null;
            if (deadActor != null && deadActor != victor && deadActor != loser) return;

            LeviathanActor survivor = (deadActor == victor) ? loser : victor;

            _duelPhase = LeviathanDuelPhase.None;
            _duelPhaseTimer = 0f;
            _duelVictorIdx = -1;
            _duelLoserIdx = -1;
            _duelTurnIndex = 0;
            _duelSubStage = 0;
            _duelSubTimer = 0f;
            _duelBioArcTimer = 0f;
            _bothLeviathansAliveSeconds = 0f;
            _duelEvalTimer = DuelEvalInterval;
            _duelLoserIntegrity = 1f;
            _duelSecondLootSpawned = false;
            HideDuelBioArcs();
            HideAllDuelDebris();

            if (survivor != null && survivor.active && !survivor.isDyingCollapse && survivor.currentHp > 0f && (survivor.root == null || survivor.root.activeSelf))
            {
                ResetLeviathanVisualPose(survivor);
                survivor.angle = Mathf.Atan2(survivor.tf.position.z, survivor.tf.position.x);
                survivor.corpseDecay01 = 0f;
                survivor.calmRetreatTimer = 0f;
            }
        }

        private void DamageLeviathan(LeviathanActor act, float damage, Vector3 hitPos, bool isVortex, bool silent = false)
        {
            if (act == null || !act.active || act.isDyingCollapse || damage <= 0f || !IsLeviathanDamageableNow) return;
            if (act.currentHp <= 0f)
            {
                DefeatLeviathan(act);
                return;
            }
            if (_duelPhase >= LeviathanDuelPhase.DeathSequence && _duelLoserIdx >= 0 && _duelLoserIdx < _leviathans.Count && act == _leviathans[_duelLoserIdx])
                return;

            damage *= GetIsotopeDamageMultiplier(act.isotopeStacks);
            act.currentHp = Mathf.Max(0f, act.currentHp - damage);
            if (!silent)
                act.damagedByPlayer = true;
            act.hitFlashTimer = 0.25f;
            if (act.profile != null && act.profile.isColossusQuadruped && act.colossusLocomotion != null)
                act.colossusLocomotion.TriggerHitFlinch();

            if (_scaleIndex >= 2 && !silent && !act.isProvokedByPlayer)
            {
                act.isProvokedByPlayer = true;
                act.calmRetreatTimer = 0f;
                act.attackCooldown = Mathf.Min(act.attackCooldown, 2.8f);
                act.areaCooldown = Mathf.Min(act.areaCooldown, 6.5f);
                ToastRequested?.Invoke(Primordia.Core.LocalizationManager.Format("toast.leviathan_hostile", GetLocalizedLeviathanName(act).ToUpperInvariant()), PrimordiaPalette.PredatorCrimson);
            }

            if (!silent)
            {
                PrimordiaAudio.Instance?.PlayLeviathanDamageHit();
                Color hitFxCol = isVortex
                    ? (_scaleIndex >= 3 ? PrimordiaPalette.Hex("#5CFF3B") : PrimordiaPalette.MedusaMagenta)
                    : PrimordiaPalette.AnomalocarisGold;
                ShockwavePulseEffect.Instance?.SpawnDashImpactWave(hitPos, (hitPos - act.tf.position).normalized, hitFxCol);
                PopupRequested?.Invoke($"-{Mathf.RoundToInt(damage)}", hitPos + Vector3.up * 1.8f,
                    (isVortex && _scaleIndex >= 3) ? PrimordiaPalette.Hex("#5CFF3B") : PrimordiaPalette.AnomalocarisGold);
            }

            UpdateLeviathanHpBar(act, true);
            if (act.currentHp <= 0f)
                DefeatLeviathan(act);
        }

        private void DefeatLeviathan(LeviathanActor act)
        {
            if (act == null || !act.active) return;

            AbortDuelDueToParticipantDeath(act);

            if (act.profile != null && act.profile.isColossusQuadruped)
                ReleaseColossusTrufflesOnDeath(act, spawnGroundDrops: false);

            if (act.profile != null && act.profile.isColossusQuadruped && !act.isDyingCollapse)
            {
                act.currentHp = 0f;
                act.isDyingCollapse = true;
                if (_scaleIndex >= 3)
                    PlayerOrganismController.Instance?.NotifyPredatoryHuntKill();
                act.deathCollapseTimer = 0.85f;
                act.deathCollapseDustDone = false;
                if (act.areaFieldGo != null) act.areaFieldGo.SetActive(false);
                if (act.quakeCrackTf != null) act.quakeCrackTf.gameObject.SetActive(false);
                if (act.hpBarRoot != null) act.hpBarRoot.SetActive(false);
                act.colossusLocomotion?.TriggerDeathCollapse(0.85f);
                PrimordiaAudio.Instance?.PlayLeviathanDefeated();
                PrimordiaGameController.Instance?.TriggerBossKillClimax(hitstopSeconds: 0.18f, modalDelaySeconds: 1.2f);
                ShockwavePulseEffect.Instance?.EmitOrganicAreaSpores(act.tf.position + Vector3.up * 0.8f, 7.5f, PrimordiaPalette.AnomalocarisGold, PrimordiaPalette.Hex("#8B6947"), 30, 3.2f, 10.5f);
                return;
            }

            FinalizeColossusDefeat(act);
        }

        private void FinalizeColossusDefeat(LeviathanActor act)
        {
            if (act == null || !act.active) return;
            AbortDuelDueToParticipantDeath(act);

            Vector3 wp = act.tf.position;
            act.active = false;
            act.currentHp = 0f;
            act.isDyingCollapse = false;
            act.bleedTimer = 0f;
            act.bleedTickTimer = 0f;
            act.bleedVfxTimer = 0f;
            act.bleedDps = 0f;
            act.swarmMarkedTimer = 0f;
            act.isotopeStacks = 0;
            act.isotopeTimer = 0f;
            act.venomTickCounter = 0;
            act.hitSquashTimer = 0f;
            act.pendingDeathTruffleCount = 0;
            act.respawnTimer = 90f;
            act.root.SetActive(false);
            if (act.areaFieldGo != null) act.areaFieldGo.SetActive(false);
            if (act.quakeCrackTf != null) act.quakeCrackTf.gameObject.SetActive(false);
            if (act.hpBarRoot != null) act.hpBarRoot.SetActive(false);

            TotalLeviathansDefeated++;
            EconomyManager eco = EconomyManager.Instance;
            if (eco != null && act.damagedByPlayer)
                eco.RecordColossusDefeatedAffinity();
            double totalLoot = eco != null
                ? (_scaleIndex >= 3 ? Math.Max(800.0, eco.CurrentLevelXpRequired * 2.25) : Math.Max(400.0, eco.CurrentLevelXpRequired * 1.75))
                : 1200.0;
            if (act.bleedTimer > 0f) totalLoot *= 1.35;
            ScatterOrbs(wp, totalLoot, 16);

            if (_scaleIndex >= 3 && act.profile != null && act.profile.isColossusQuadruped)
            {
                Era3ColossiDefeated++;
                int dropCount = Mathf.Clamp(Mathf.Max(3, act.pendingDeathTruffleCount), 3, 5);
                act.pendingDeathTruffleCount = 0;
                ResourceNodeManager.Instance?.SpawnColossusDroppedTruffles(wp, dropCount);
                Era3ColossusDefeated?.Invoke(Era3ColossiDefeated);
            }
            if (eco != null && eco.HasKeystone("ks_sym_chain_harvest"))
                ResourceNodeManager.Instance?.TriggerChainHarvestPulse(wp, 4.5f, 1.5f);

            if (act.profile != null)
                BiologicalCodex.Discover(act.profile.codexId);

            if (act.profile == null || !act.profile.isColossusQuadruped)
                PrimordiaAudio.Instance?.PlayLeviathanDefeated();
            ShockwavePulseEffect.Instance?.SpawnMetamorphosisFlash(wp, PrimordiaPalette.AnomalocarisGold);
            ShockwavePulseEffect.Instance?.SpawnLethalLysisBurst(wp, PrimordiaPalette.MedusaMagenta);
            ShockwavePulseEffect.Instance?.EmitOrganicAreaSpores(wp, 9.5f, PrimordiaPalette.AnomalocarisGold, PrimordiaPalette.S1BioCyan, 35, 4f, 13f);
            PopupRequested?.Invoke(Primordia.Core.LocalizationManager.Format("popup.leviathan_slain", FormatPopupInt(totalLoot)), wp + Vector3.up * 2.4f, PrimordiaPalette.AnomalocarisGold);
            ToastRequested?.Invoke(Primordia.Core.LocalizationManager.Get("toast.leviathan_slain"), PrimordiaPalette.AnomalocarisGold);
        }

        public bool CheckLeviathanBodyCollision(int leviathanIdx, Vector3 worldPos, float probeRadius = 0.65f)
        {
            if (leviathanIdx < 0 || leviathanIdx >= _leviathans.Count) return false;
            LeviathanActor act = _leviathans[leviathanIdx];
            if (!act.active || act.profile == null) return false;
            return EvaluateLeviathanBodyHit(act, worldPos, probeRadius, out _);
        }

        private static float ComputeLeviathanClosestXZDist(LeviathanActor act, Vector3 pos)
        {
            Vector2 pXZ = new Vector2(pos.x, pos.z);
            float best = Vector2.Distance(pXZ, new Vector2(act.tf.position.x, act.tf.position.z));
            if (act.profile != null && !act.profile.isSegmentedArthropod && act.medusaBell != null)
            {
                best = Mathf.Min(best, Vector2.Distance(pXZ, new Vector2(act.medusaBell.position.x, act.medusaBell.position.z)));
            }
            else if (act.profile != null && act.profile.isSegmentedArthropod)
            {
                if (act.headTf != null)
                    best = Mathf.Min(best, Vector2.Distance(pXZ, new Vector2(act.headTf.position.x, act.headTf.position.z)));
                for (int p = 0; p < act.plates.Length && p < 6; p++)
                {
                    if (act.plates[p] != null)
                        best = Mathf.Min(best, Vector2.Distance(pXZ, new Vector2(act.plates[p].position.x, act.plates[p].position.z)));
                }
            }
            return best;
        }

        private static bool EvaluateLeviathanBodyHit(LeviathanActor act, Vector3 probePos, float probeRadius, out Vector3 closestSource)
        {
            closestSource = act.tf.position;
            if (act.profile == null) return false;

            Vector2 probeXZ = new Vector2(probePos.x, probePos.z);
            float scale = act.profile.baseScale;

            if (act.profile.isColossusQuadruped)
            {
                float silhouetteMult = act.colossusIsPbr ? 0.94f : 1.0f;
                float underbellyR = Mathf.Max(scale * 1.42f, act.profile.contactRadius * 0.78f) + probeRadius * 0.60f;
                if (Vector2.Distance(probeXZ, new Vector2(act.tf.position.x, act.tf.position.z)) < underbellyR)
                {
                    closestSource = act.tf.position;
                    return true;
                }
                Vector3 rearCenter = act.tf.position - act.tf.forward * (scale * 0.85f);
                if (Vector2.Distance(probeXZ, new Vector2(rearCenter.x, rearCenter.z)) < scale * 1.18f + probeRadius * 0.50f)
                {
                    closestSource = rearCenter;
                    return true;
                }
                Vector3 cBody = act.colossusBody != null ? act.colossusBody.position : act.tf.position;
                float cBodyR = scale * 1.48f * silhouetteMult + probeRadius * 0.65f;
                if (Vector2.Distance(probeXZ, new Vector2(cBody.x, cBody.z)) < cBodyR)
                {
                    closestSource = cBody;
                    return true;
                }
                Vector3 cHead = act.colossusHeadTf != null ? act.colossusHeadTf.position : act.tf.position;
                float cHeadR = scale * 0.92f * silhouetteMult + probeRadius * 0.60f;
                if (Vector2.Distance(probeXZ, new Vector2(cHead.x, cHead.z)) < cHeadR)
                {
                    closestSource = cHead;
                    return true;
                }
                for (int leg = 0; leg < act.colossusLegs.Length; leg++)
                {
                    Transform legTf = act.colossusLegs[leg];
                    if (legTf == null) continue;
                    float legR = scale * 0.62f * silhouetteMult + probeRadius * 0.50f;
                    if (Vector2.Distance(probeXZ, new Vector2(legTf.position.x, legTf.position.z)) < legR)
                    {
                        closestSource = legTf.position;
                        return true;
                    }
                }
                return false;
            }

            if (!act.profile.isSegmentedArthropod)
            {
                if (Vector2.Distance(probeXZ, new Vector2(act.tf.position.x, act.tf.position.z)) < act.profile.contactRadius * 0.85f + probeRadius * 0.55f)
                {
                    closestSource = act.tf.position;
                    return true;
                }
                Vector3 bellPos = act.medusaBell != null ? act.medusaBell.position : act.tf.position;
                float bellR = scale * 0.48f + probeRadius * 0.60f;
                if (Vector2.Distance(probeXZ, new Vector2(bellPos.x, bellPos.z)) < bellR)
                {
                    closestSource = bellPos;
                    return true;
                }

                float[] segRadii = { 1.05f, 0.76f, 0.52f };
                for (int tent = 0; tent < act.medusaTentacles.Length; tent++)
                {
                    Transform[] chain = act.medusaTentacles[tent];
                    if (chain == null) continue;
                    for (int s = 0; s < chain.Length && s < segRadii.Length; s++)
                    {
                        Transform seg = chain[s];
                        if (seg == null) continue;
                        float r = segRadii[s] + probeRadius * 0.45f;
                        if (Vector2.Distance(probeXZ, new Vector2(seg.position.x, seg.position.z)) < r)
                        {
                            closestSource = seg.position;
                            return true;
                        }
                    }
                }
                return false;
            }

            if (Vector2.Distance(probeXZ, new Vector2(act.tf.position.x, act.tf.position.z)) < act.profile.contactRadius * 0.80f + probeRadius * 0.55f)
            {
                closestSource = act.tf.position;
                return true;
            }
            Vector3 headPos = act.headTf != null ? act.headTf.position : act.tf.position;
            float headR = scale * 0.42f + probeRadius * 0.60f;
            if (Vector2.Distance(probeXZ, new Vector2(headPos.x, headPos.z)) < headR)
            {
                closestSource = headPos;
                return true;
            }

            for (int p = 0; p < act.plates.Length; p++)
            {
                Transform pl = act.plates[p];
                if (pl == null) continue;
                float plateR = Mathf.Lerp(scale * 0.34f, scale * 0.17f, p / 7f) + probeRadius * 0.55f;
                if (Vector2.Distance(probeXZ, new Vector2(pl.position.x, pl.position.z)) < plateR)
                {
                    closestSource = pl.position;
                    return true;
                }
            }
            return false;
        }

        private void UpdateAndCheckColossusBackTruffles(
            LeviathanActor act,
            float dt,
            PlayerOrganismController player,
            Vector3 playerPos,
            bool damageable)
        {
            for (int tr = 0; tr < act.colossusTruffles.Length; tr++)
            {
                if (!act.colossusTruffleReady[tr])
                {
                    act.colossusTruffleTimers[tr] -= dt;
                    if (act.colossusTruffleTimers[tr] <= 0f)
                    {
                        act.colossusTruffleReady[tr] = true;
                        if (act.colossusTruffles[tr] != null)
                            act.colossusTruffles[tr].gameObject.SetActive(true);
                    }
                    continue;
                }

                Transform tf = act.colossusTruffles[tr];
                if (tf == null) continue;

                // Cosecha aerea o sobre el lomo mediante Salto Anfibio [E] con comprobacion vertical 3D real
                if (player != null && !player.IsRespawning && player.IsLeaping)
                {
                    Vector3 wPos = tf.position;
                    float distXZ = Vector2.Distance(new Vector2(playerPos.x, playerPos.z), new Vector2(wPos.x, wPos.z));
                    float dy = Mathf.Abs(playerPos.y - wPos.y);
                    float dist3D = Vector3.Distance(playerPos, wPos);
                    if (dy <= 1.20f && distXZ <= 3.15f && dist3D <= 3.35f)
                    {
                        act.colossusTruffleReady[tr] = false;
                        act.colossusTruffleTimers[tr] = 24f;
                        tf.gameObject.SetActive(false);
                        TotalColossalTrufflesCollectedDebug++;

                        EconomyManager eco = EconomyManager.Instance;
                        double reward = eco != null ? eco.CollectResource(3, wPos, true, extraMultiplier: 7.5, isColossalSource: true) : 1800.0;
                        BiologicalCodex.Discover("g_vertical_truffles");
                        PrimordiaAudio.Instance?.PlayColossalTrufflePickup();
                        ShockwavePulseEffect.Instance?.SpawnCollectPop(wPos, PrimordiaPalette.Hex("#FBBF24"));
                        ShockwavePulseEffect.Instance?.EmitOrganicAreaSpores(wPos, 2.4f,
                            PrimordiaPalette.Hex("#FDE047"), PrimordiaPalette.MycelialVein, 26, 2.5f, 7.5f);
                        PopupRequested?.Invoke(Primordia.Core.LocalizationManager.Format("popup.colossal_truffle", FormatPopupInt(reward)), wPos + Vector3.up * 1.1f, PrimordiaPalette.Hex("#FDE047"));

                        Vector3 away = playerPos - act.tf.position;
                        away.y = 0f;
                        if (away.sqrMagnitude < 0.01f) away = act.tf.right;
                        player.TriggerAerialBounceAway(away.normalized, isSymbioticColossusRebound: PlayerOrganismController.ResolveEra3Pathway(eco) == EvolutionBranch.Symbiotic);

                        if (damageable)
                        {
                            float critDmg = 240f + (eco != null ? eco.LeapDamage * 0.45f : 90f);
                            DamageLeviathan(act, critDmg, wPos, isVortex: false);
                        }
                        else if (act.colossusLocomotion != null)
                        {
                            act.colossusLocomotion.TriggerHitFlinch();
                        }
                        break;
                    }
                }
            }
        }

        private void ApplyColossusGroundedPose(LeviathanActor act, float dt, bool isCorpse)
        {
            if (act == null || act.tf == null || act.profile == null || !act.profile.isColossusQuadruped)
                return;

            float s = act.tf.localScale.x;
            float footHalfL = Mathf.Max(0.8f, act.colossusHalfLengthLocal * s);
            float footHalfW = Mathf.Max(0.6f, act.colossusHalfWidthLocal * s);
            float meshHalfL = Mathf.Max(1.0f, act.colossusBoundsHalfLenLocal * s);
            float meshHalfW = Mathf.Max(0.8f, act.colossusBoundsHalfWidLocal * s);

            Vector3 pos = act.tf.position;
            Vector3 fwd = act.tf.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.0001f) fwd = Vector3.forward;
            fwd.Normalize();
            Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);

            float hC = GroundYAt(pos);
            Vector3 fl = pos + fwd * footHalfL - right * footHalfW;
            Vector3 fr = pos + fwd * footHalfL + right * footHalfW;
            Vector3 rl = pos - fwd * footHalfL - right * footHalfW;
            Vector3 rr = pos - fwd * footHalfL + right * footHalfW;
            float hFL = GroundYAt(fl);
            float hFR = GroundYAt(fr);
            float hRL = GroundYAt(rl);
            float hRR = GroundYAt(rr);

            if (isCorpse)
            {
                if (act.colossusRig != null)
                {
                    act.colossusRig.transform.localRotation = Quaternion.Euler(act.pitchDeg, 0f, act.rollDeg);
                    act.colossusRig.transform.localScale = Vector3.one;
                }
                pos.y = Mathf.Max(pos.y, hC + 0.12f);
                act.tf.position = pos;
                return;
            }

            float frontAvg = (hFL + hFR) * 0.5f;
            float rearAvg = (hRL + hRR) * 0.5f;
            float leftAvg = (hFL + hRL) * 0.5f;
            float rightAvg = (hFR + hRR) * 0.5f;

            float terrainPitch = Mathf.Clamp(-Mathf.Atan2(frontAvg - rearAvg, 2f * footHalfL) * Mathf.Rad2Deg, -7.0f, 7.0f);
            float terrainRoll = Mathf.Clamp(Mathf.Atan2(rightAvg - leftAvg, 2f * footHalfW) * Mathf.Rad2Deg, -6.0f, 6.0f);

            bool quaking = act.areaChargeTimer > 0f || act.quakeImpactTimer > 0f;
            float targetPitch = quaking
                ? Mathf.Clamp(terrainPitch * 0.25f + act.quakePitchOffset, -19.5f, 0f)
                : Mathf.Clamp(terrainPitch + Mathf.Clamp(act.pitchDeg, -2.5f, 2.5f), -7.0f, 7.0f);
            float targetRoll = quaking
                ? Mathf.Clamp(terrainRoll * 0.50f, -5.5f, 5.5f)
                : Mathf.Clamp(terrainRoll + Mathf.Clamp(act.rollDeg, -2.0f, 2.0f), -6.0f, 6.0f);

            float k = 1f - Mathf.Exp(-10.5f * Mathf.Clamp(dt, 0.001f, 0.05f));
            act.smoothedPitchDeg = Mathf.Lerp(act.smoothedPitchDeg, targetPitch, k);
            act.smoothedRollDeg = Mathf.Lerp(act.smoothedRollDeg, targetRoll, k);

            act.smoothedPitchDeg = quaking
                ? Mathf.Clamp(act.smoothedPitchDeg, -19.5f, 0f)
                : Mathf.Clamp(act.smoothedPitchDeg, -7.0f, 7.0f);
            act.smoothedRollDeg = Mathf.Clamp(act.smoothedRollDeg, -6.0f, 6.0f);

            if (act.colossusRig != null)
            {
                act.colossusRig.transform.localRotation = Quaternion.Euler(act.smoothedPitchDeg, 0f, act.smoothedRollDeg);
                float sqY = Mathf.Clamp(act.quakeSquashY, 0.85f, 1.05f);
                if (act.hitSquashTimer > 0f)
                {
                    float hu = act.hitSquashTimer / 0.18f;
                    sqY *= 1f - Mathf.Sin(hu * Mathf.PI) * 0.09f;
                }
                float sqXZ = 1f + (1f - sqY) * 0.5f;
                act.colossusRig.transform.localScale = new Vector3(sqXZ, sqY, sqXZ);
            }

            float pitchRad = act.smoothedPitchDeg * Mathf.Deg2Rad;
            float rollRad = act.smoothedRollDeg * Mathf.Deg2Rad;
            float sinP = Mathf.Sin(pitchRad);
            float sinR = Mathf.Sin(rollRad);

            // Compensacion trigonometrica ajustada a las patas reales (sin doble conteo en laderas ni clavado en Terremoto)
            float tiltFootL = quaking ? Mathf.Max(footHalfL, meshHalfL * 0.80f) : footHalfL;
            float tiltFootW = quaking ? Mathf.Max(footHalfW, meshHalfW * 0.80f) : footHalfW;
            float reqFL = hFL - (-tiltFootL * sinP - tiltFootW * sinR);
            float reqFR = hFR - (-tiltFootL * sinP + tiltFootW * sinR);
            float reqRL = hRL - (tiltFootL * sinP - tiltFootW * sinR);
            float reqRR = hRR - (tiltFootL * sinP + tiltFootW * sinR);
            float maxCornerReq = Mathf.Max(Mathf.Max(reqFL, reqFR), Mathf.Max(reqRL, reqRR));

            float footOffset = Mathf.Max(0f, -act.colossusFootMinLocalY * s);
            float safeGroundY = Mathf.Max(hC, maxCornerReq);
            pos.y = safeGroundY + footOffset + (quaking ? 0.010f : -0.015f) + act.quakeLiftY;
            act.tf.position = pos;
        }

        private void UpdateColossusSeismicQuake(
            LeviathanActor act,
            float dt,
            PlayerOrganismController player,
            Vector3 playerPos,
            bool playerInSanctuary)
        {
            if (act.areaFieldGo != null && act.areaFieldGo.activeSelf)
                act.areaFieldGo.SetActive(false);

            Vector3 wp = act.tf.position;
            float groundY = GroundYAt(wp);

            if (act.areaChargeTimer <= 0f && act.quakeImpactTimer <= 0f && act.quakeRecoverTimer <= 0f && act.areaDischargeTimer <= 0f)
            {
                act.quakePitchOffset = 0f;
                act.quakeLiftY = 0f;
                act.quakeSquashY = 1f;
                act.areaCooldown -= dt;
                if (act.areaCooldown <= 0f)
                {
                    act.areaChargeTimer = 0.85f;
                    act.areaDamageApplied = false;
                    PrimordiaAudio.Instance?.PlayColossusQuakeTelegraph();
                    ToastRequested?.Invoke(Primordia.Core.LocalizationManager.Get("toast.leviathan_quake"), PrimordiaPalette.AnomalocarisGold);
                }
                else
                {
                    if (act.quakeCrackTf != null && act.quakeCrackTf.gameObject.activeSelf)
                        act.quakeCrackTf.gameObject.SetActive(false);
                    return;
                }
            }

            // Fase 1: Anticipacion / Telegrafo (0.85s) -> alza dramaticamente el torso hasta -18 deg con aviso claro en suelo para [E]
            if (act.areaChargeTimer > 0f)
            {
                act.areaChargeTimer = Mathf.Max(0f, act.areaChargeTimer - dt);
                float charge01 = 1f - (act.areaChargeTimer / 0.85f);
                float easeOut = 1f - (1f - charge01) * (1f - charge01);
                act.quakePitchOffset = -18.0f * easeOut;
                act.quakeLiftY = 0.04f * easeOut;
                act.quakeSquashY = 1f;

                if (act.quakeCrackTf != null)
                {
                    if (!act.quakeCrackTf.gameObject.activeSelf) act.quakeCrackTf.gameObject.SetActive(true);
                    act.quakeCrackTf.position = new Vector3(wp.x, groundY + 0.30f, wp.z);
                    act.quakeCrackTf.localRotation = Quaternion.identity;
                    act.quakeCrackTf.localScale = Vector3.one * 8.4f;
                    if (act.quakeCrackMat != null)
                    {
                        float fadeIn = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(charge01 * 2.8f));
                        float pulse = 0.90f + 0.10f * Mathf.Sin(Time.time * 16f);
                        act.quakeCrackMat.SetColor("_BaseColor", new Color(1.0f, 0.16f, 0.14f, 0.42f * fadeIn * pulse));
                    }
                }

                _quakeTremorThrottleTimer -= dt;
                if (_quakeTremorThrottleTimer <= 0f)
                {
                    _quakeTremorThrottleTimer = 0.14f;
                    OrbitalCameraRig.Instance?.AddCameraShake(0.10f * charge01, 0.08f);
                }

                if (UnityEngine.Random.value < dt * 14f)
                {
                    ShockwavePulseEffect.Instance?.EmitOrganicAreaSpores(
                        new Vector3(wp.x, groundY + 0.18f, wp.z), 4.2f,
                        PrimordiaPalette.Hex("#8B6947"), PrimordiaPalette.AnomalocarisGold, 4, 0.8f, 3.0f);
                }

                if (act.areaChargeTimer <= 0f)
                    act.quakeImpactTimer = 0.16f;
            }
            // Fase 2: Impacto (0.16s) -> cae contundentemente hasta pitch = 0 en suelo + nube radial
            else if (act.quakeImpactTimer > 0f)
            {
                act.quakeImpactTimer = Mathf.Max(0f, act.quakeImpactTimer - dt);
                float imp01 = 1f - (act.quakeImpactTimer / 0.16f);
                float easeIn = imp01 * imp01;
                act.quakePitchOffset = Mathf.Lerp(-18.0f, 0f, easeIn);
                act.quakeLiftY = Mathf.Lerp(0.04f, 0f, easeIn);
                act.quakeSquashY = 1f;

                if (act.quakeCrackTf != null)
                {
                    if (!act.quakeCrackTf.gameObject.activeSelf) act.quakeCrackTf.gameObject.SetActive(true);
                    act.quakeCrackTf.position = new Vector3(wp.x, groundY + 0.30f, wp.z);
                    act.quakeCrackTf.localRotation = Quaternion.identity;
                    act.quakeCrackTf.localScale = Vector3.one * 8.4f;
                    if (act.quakeCrackMat != null)
                        act.quakeCrackMat.SetColor("_BaseColor", new Color(1.0f, 0.16f, 0.14f, 0.46f));
                }

                if (act.quakeImpactTimer <= 0f)
                {
                    act.quakePitchOffset = 0f;
                    act.quakeLiftY = 0f;
                    TriggerColossusSeismicSlam(act, player, playerPos, playerInSanctuary, rockCount: 8);
                    Scale3MycorrhizalRig.Instance?.EmitFootstepDust(wp, heavy: true);
                    act.quakeRecoverTimer = 0.35f;
                }
            }
            else
            {
                // Fase 3: Rebote pesado (0.35s) + desvanecimiento de anillo rojo
                if (act.quakeRecoverTimer > 0f)
                {
                    act.quakeRecoverTimer = Mathf.Max(0f, act.quakeRecoverTimer - dt);
                    float rec01 = 1f - (act.quakeRecoverTimer / 0.35f);
                    act.quakePitchOffset = 0f;
                    act.quakeLiftY = 0f;
                    act.quakeSquashY = 1f - 0.09f * Mathf.Sin(rec01 * Mathf.PI);
                    if (act.quakeRecoverTimer <= 0f)
                        act.quakeSquashY = 1f;
                }

                if (act.areaDischargeTimer > 0f)
                {
                    act.areaDischargeTimer = Mathf.Max(0f, act.areaDischargeTimer - dt);
                    if (act.quakeCrackTf != null)
                    {
                        float fade = Mathf.Clamp01(act.areaDischargeTimer / 0.35f);
                        if (act.quakeCrackMat != null)
                            act.quakeCrackMat.SetColor("_BaseColor", new Color(1.0f, 0.16f, 0.14f, 0.42f * fade));
                        if (fade <= 0.01f)
                            act.quakeCrackTf.gameObject.SetActive(false);
                    }
                    if (act.areaDischargeTimer <= 0f)
                        act.areaCooldown = act.isProvokedByPlayer ? UnityEngine.Random.Range(10f, 13f) : UnityEngine.Random.Range(16f, 20f);
                }
            }
        }

        private void TriggerColossusSeismicSlam(
            LeviathanActor act,
            PlayerOrganismController player,
            Vector3 playerPos,
            bool playerInSanctuary,
            int rockCount = 8)
        {
            if (act == null || act.tf == null) return;
            if (act.areaFieldGo != null) act.areaFieldGo.SetActive(false);

            Vector3 wp = act.tf.position;
            float groundY = GroundYAt(wp);
            Vector3 slamPos = new Vector3(wp.x, groundY + 0.12f, wp.z);

            act.areaDischargeTimer = 0.85f;
            TotalColossusQuakesDebug++;
            BiologicalCodex.Discover("g_seismic_quake");

            float distToPl = Vector2.Distance(new Vector2(playerPos.x, playerPos.z), new Vector2(wp.x, wp.z));
            float atten = Mathf.Clamp01(1f - distToPl / 34f);
            atten = atten * atten;
            if (atten > 0.02f)
                OrbitalCameraRig.Instance?.AddCameraShake(Mathf.Lerp(0.18f, 0.74f, atten), 0.36f);

            PrimordiaAudio.Instance?.PlayColossusQuakeSlam();
            ShockwavePulseEffect.Instance?.SpawnPulse(slamPos, 9.2f);
            ShockwavePulseEffect.Instance?.EmitOrganicAreaSpores(
                slamPos, 5.2f,
                PrimordiaPalette.Hex("#6B5B45"), PrimordiaPalette.AnomalocarisGold, 54, 4.5f, 12.5f);

            // Dano cercano al golpear (100% esquivable saltando [E])
            if (player != null && !player.IsInvulnerable && !player.IsLeaping && !playerInSanctuary && distToPl <= 8.4f)
            {
                Vector3 push = playerPos - wp;
                push.y = 0f;
                ApplyHitToPlayer(wp, push.sqrMagnitude > 0.01f ? push.normalized : act.tf.right, player, playerPos, isLeviathan: true);
            }

            // Eyeccion radial 360 grados de 6-10 rocas 3D en arco parabolico real
            LaunchParabolicRockWave(slamPos + Vector3.up * 0.95f, Mathf.Clamp(rockCount, 6, 10), 6.5f, 20.5f, 2.25f, 5.2f, isQuakeRock: true);
        }

        private void UpdateLeviathanOrganicArea(
            LeviathanActor act,
            float dt,
            Color cCore,
            Color cVein,
            PlayerOrganismController player,
            Vector3 playerPos,
            bool playerInSanctuary)
        {
            if (act.profile != null && act.profile.isColossusQuadruped)
            {
                UpdateColossusSeismicQuake(act, dt, player, playerPos, playerInSanctuary);
                return;
            }

            Vector3 wp = act.tf.position;
            if (act.areaChargeTimer <= 0f && act.areaDischargeTimer <= 0f)
            {
                act.areaCooldown -= dt;
                if (act.areaCooldown <= 0f)
                {
                    act.areaChargeTimer = 2.6f;
                    act.areaDamageApplied = false;
                    PrimordiaAudio.Instance?.PlayLeviathanCharge();
                    ToastRequested?.Invoke(Primordia.Core.LocalizationManager.Format("toast.leviathan_area", GetLocalizedLeviathanName(act).ToUpperInvariant()), cCore);
                }
                else
                {
                    if (act.areaFieldGo != null && act.areaFieldGo.activeSelf)
                        act.areaFieldGo.SetActive(false);
                    return;
                }
            }

            if (act.areaFieldGo != null)
            {
                if (!act.areaFieldGo.activeSelf) act.areaFieldGo.SetActive(true);
                act.areaFieldTf.position = new Vector3(wp.x, PlaneY + 0.06f, wp.z);
                act.areaFieldTf.rotation = Quaternion.identity;
                act.areaFieldTf.localScale = new Vector3(act.areaRadius, 1f, act.areaRadius);
            }

            float charge01 = 0f;
            float flash01 = 0f;
            float alpha = 0f;

            if (act.areaChargeTimer > 0f)
            {
                act.areaChargeTimer = Mathf.Max(0f, act.areaChargeTimer - dt);
                charge01 = 1f - (act.areaChargeTimer / 2.6f);
                alpha = Mathf.Lerp(0.22f, 0.80f, Mathf.Sqrt(charge01));

                if (UnityEngine.Random.value < dt * 11f)
                {
                    ShockwavePulseEffect.Instance?.EmitOrganicAreaSpores(
                        new Vector3(wp.x, PlaneY + 0.14f, wp.z),
                        act.areaRadius * 0.85f,
                        cCore,
                        cVein,
                        4,
                        -2.6f,
                        -0.6f);
                }

                if (act.areaChargeTimer <= 0f)
                {
                    act.areaDischargeTimer = 1.1f;
                    act.areaDamageApplied = false;
                    PrimordiaAudio.Instance?.PlayLeviathanDischarge();
                    ShockwavePulseEffect.Instance?.EmitOrganicAreaSpores(
                        new Vector3(wp.x, PlaneY + 0.22f, wp.z),
                        act.areaRadius * 0.55f,
                        cVein,
                        cCore,
                        46,
                        3.5f,
                        10.5f);
                }
            }
            else if (act.areaDischargeTimer > 0f)
            {
                act.areaDischargeTimer = Mathf.Max(0f, act.areaDischargeTimer - dt);
                float u = act.areaDischargeTimer / 1.1f;
                charge01 = 1f;
                flash01 = Mathf.Pow(u, 0.7f);
                alpha = Mathf.Clamp01(u * 1.1f);

                if (!act.areaDamageApplied && player != null && !player.IsInvulnerable && !playerInSanctuary)
                {
                    float dist = Vector2.Distance(new Vector2(playerPos.x, playerPos.z), new Vector2(wp.x, wp.z));
                    if (dist <= act.areaRadius * 0.82f)
                    {
                        act.areaDamageApplied = true;
                        Vector3 push = playerPos - wp;
                        push.y = 0f;
                        ApplyHitToPlayer(wp, push.sqrMagnitude > 0.01f ? push.normalized : act.tf.right, player, playerPos, isLeviathan: true);
                    }
                }

                if (act.areaDischargeTimer <= 0f)
                {
                    act.areaCooldown = (_scaleIndex >= 2 && act.isProvokedByPlayer)
                        ? UnityEngine.Random.Range(11f, 14f)
                        : UnityEngine.Random.Range(18f, 22f);
                    if (act.areaFieldGo != null) act.areaFieldGo.SetActive(false);
                }
            }

            if (act.areaFieldMat != null)
            {
                if (act.areaFieldMat.HasProperty("_ChargeProgress"))
                {
                    act.areaFieldMat.SetColor("_CoreColor", cCore);
                    act.areaFieldMat.SetColor("_VeinColor", cVein);
                    act.areaFieldMat.SetFloat("_ChargeProgress", charge01);
                    act.areaFieldMat.SetFloat("_DetonateFlash", flash01);
                    act.areaFieldMat.SetFloat("_Alpha", alpha);
                    act.areaFieldMat.SetFloat("_Seed", act.phase);
                }
                else
                {
                    Color c = Color.Lerp(cCore, cVein, flash01 * 0.6f);
                    c.a = alpha * 0.55f;
                    act.areaFieldMat.SetColor("_BaseColor", c);
                }
            }

            // 6 zarcillos bioelectricos sinuosos animando fluidos hacia afuera (cero circulos geometricos)
            float t = Time.time * (2.2f + charge01 * 3.8f) + act.phase;
            if (act.tendrilsMat != null)
            {
                Color tc = Color.Lerp(cCore, cVein, 0.5f + flash01 * 0.5f);
                tc.a = Mathf.Clamp01(alpha * 0.68f);
                act.tendrilsMat.SetColor("_BaseColor", tc);
            }
            for (int b = 0; b < act.bioTendrils.Length; b++)
            {
                LineRenderer lr = act.bioTendrils[b];
                if (lr == null) continue;
                float baseAng = (b / (float)act.bioTendrils.Length) * Mathf.PI * 2f + act.phase + Mathf.Sin(t * 0.35f + b) * 0.25f;
                float reach = act.areaRadius * (0.45f + 0.52f * Mathf.Clamp01(charge01 + flash01 * 0.4f));
                for (int n = 0; n < lr.positionCount; n++)
                {
                    float frac = n / (float)(lr.positionCount - 1);
                    float meander = Mathf.Sin(frac * 4.5f - t + b * 1.4f) * (0.18f + frac * 0.42f);
                    float ang = baseAng + meander;
                    float dist = frac * reach * (0.85f + 0.15f * Mathf.Cos(b * 2.1f + frac * 3f));
                    Vector3 pt = new Vector3(
                        wp.x + Mathf.Cos(ang) * dist,
                        PlaneY + 0.14f + Mathf.Sin(frac * 4f + t) * 0.06f,
                        wp.z + Mathf.Sin(ang) * dist);
                    lr.SetPosition(n, pt);
                }
            }
        }

        private void EmitWakeParticle(Vector3 pos, Vector3 dir, Color col, float size)
        {
            if (_wakeParticles == null) return;
            var ep = new ParticleSystem.EmitParams
            {
                position = pos + new Vector3(UnityEngine.Random.Range(-0.4f, 0.4f), 0f, UnityEngine.Random.Range(-0.4f, 0.4f)),
                velocity = dir * UnityEngine.Random.Range(0.9f, 2.2f) + Vector3.up * 0.25f,
                startSize = size,
                startLifetime = UnityEngine.Random.Range(0.45f, 0.85f),
                startColor = new Color(col.r, col.g, col.b, 0.72f)
            };
            _wakeParticles.Emit(ep, 1);
        }

        // ------------------------------------------------------------------ Golpe, orbes y caza

        private void ApplyHitToPlayer(Vector3 sourcePos, Vector3 fallbackDir, PlayerOrganismController player, Vector3 playerPos, bool isLeviathan)
        {
            EconomyManager eco = EconomyManager.Instance;
            bool hasReactiveShell = eco != null && eco.HasKeystone("ks_sei_reactive_shell");
            float seiAmp = eco != null ? eco.SeismicAmpMultiplier : 1f;
            float hitRatio = (hasReactiveShell ? HitBiomassRatio * 0.80f : HitBiomassRatio) / Mathf.Max(1f, seiAmp);
            double lost = 0.0;
            double recoverable = 0.0;
            if (eco != null)
                lost = eco.ApplyPredatorHitPenalty(hitRatio, out recoverable);

            Vector3 knock = playerPos - sourcePos;
            knock.y = 0f;
            if (knock.sqrMagnitude < 0.01f) knock = fallbackDir;
            player.TriggerHitInvulnerability(HitInvulnerabilitySeconds, knock.normalized);

            if (hasReactiveShell)
            {
                ShockwavePulseEffect.Instance?.SpawnPulse(playerPos, 6.5f);
                PopupRequested?.Invoke(LocalizationManager.Get("popup.reactive_shell"), playerPos + Vector3.up * 1.8f, PrimordiaPalette.Hex("#D9534F"));
                for (int i = 0; i < _predators.Count; i++)
                {
                    RegularPredator rp = _predators[i];
                    if (rp.state == PredState.Dead || rp.isDyingCollapse || !rp.root.activeSelf) continue;
                    Vector3 away = rp.tf.position - playerPos;
                    away.y = 0f;
                    float dist = away.magnitude;
                    if (dist <= 6.5f)
                    {
                        rp.velocity = (dist > 0.01f ? away / dist : -knock.normalized) * (10.5f * seiAmp);
                        rp.reactiveSlowTimer = 2.0f;
                        rp.state = PredState.Recover;
                        rp.timer = Mathf.Max(rp.timer, 0.8f);
                        if (rp.warnLine != null) rp.warnLine.gameObject.SetActive(false);
                    }
                }
            }

            if (recoverable > 0.0)
                ScatterOrbs(playerPos, recoverable, UnityEngine.Random.Range(6, 11));

            TotalHitsTaken++;
            PrimordiaAudio.Instance?.PlayPredatorHit();
            ShockwavePulseEffect.Instance?.SpawnCollectPop(playerPos, PrimordiaPalette.PredatorCrimson);
            if (Math.Round(lost) >= 1.0)
                PopupRequested?.Invoke($"-{FormatPopupInt(lost)}", playerPos + Vector3.up * 1.4f, PrimordiaPalette.PredatorCrimson);
            ToastRequested?.Invoke(Primordia.Core.LocalizationManager.Get(isLeviathan ? "toast.hit_leviathan" : "toast.hit_predator"),
                PrimordiaPalette.PredatorCrimson);
        }

        private void ScatterOrbs(Vector3 center, double totalValue, int orbCount)
        {
            int count = Mathf.Clamp(orbCount, 6, 18);
            double each = totalValue / count;
            float maxR = (_cfg != null ? _cfg.playableRadius : 26f) - 1.5f;
            for (int i = 0; i < count; i++)
            {
                Orb o = AcquireOrb();
                if (o == null) break;
                float ang = (i / (float)count) * Mathf.PI * 2f + UnityEngine.Random.Range(-0.2f, 0.2f);
                Vector3 dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                Vector3 spawnPos = new Vector3(center.x, PlaneY, center.z) + dir * 0.6f;
                Vector2 xz = new Vector2(spawnPos.x, spawnPos.z);
                if (xz.magnitude > maxR) { xz = xz.normalized * maxR; spawnPos.x = xz.x; spawnPos.z = xz.y; }
                spawnPos.y = GroundYAt(spawnPos) + (_scaleIndex >= 3 ? 0.50f : 0.20f);
                o.active = true;
                o.homing = false;
                o.value = each;
                o.life = OrbLifetime;
                o.velocity = dir * UnityEngine.Random.Range(6.5f, 9.5f);
                o.go.transform.position = spawnPos;
                o.go.transform.localScale = Vector3.one * (_scaleIndex >= 3 ? 0.56f : (_scaleIndex >= 2 ? 0.42f : 0.34f));
                o.go.SetActive(true);
            }
        }

        private Orb AcquireOrb()
        {
            for (int i = 0; i < _orbs.Count; i++)
                if (!_orbs[i].active) return _orbs[i];
            return null;
        }

        private static void DeactivateOrb(Orb o)
        {
            o.active = false;
            o.homing = false;
            if (o.go != null) o.go.SetActive(false);
        }

        private void UpdateOrbs(float dt, PlayerOrganismController player, Vector3 playerPos, EconomyManager eco)
        {
            float absR = eco != null ? eco.AbsorptionRadius : 2.4f;
            for (int i = 0; i < _orbs.Count; i++)
            {
                Orb o = _orbs[i];
                if (!o.active) continue;

                o.life -= dt;
                if (o.life <= 0f)
                {
                    DeactivateOrb(o);
                    continue;
                }

                Transform tf = o.go.transform;
                Vector3 to = playerPos - tf.position;
                to.y = 0f;
                float d = to.magnitude;
                bool collectable = o.life < OrbLifetime - 0.45f && player != null;

                if (collectable && d < absR)
                    o.homing = true;

                if (o.homing)
                    o.velocity = Vector3.Lerp(o.velocity, to.normalized * 16f, 1f - Mathf.Exp(-10f * dt));
                else
                    o.velocity *= Mathf.Exp(-3.2f * dt);

                Vector3 next = tf.position + o.velocity * dt;
                next.y = GroundYAt(next) + (_scaleIndex >= 3 ? 0.48f : 0.20f) + Mathf.Abs(Mathf.Sin(Time.time * 5f + i)) * 0.18f;
                Vector2 xz = new Vector2(next.x, next.z);
                float maxR = (_cfg != null ? _cfg.playableRadius : 26f) - 1.5f;
                if (xz.magnitude > maxR)
                {
                    Vector2 rad = xz.normalized;
                    xz = rad * maxR;
                    next.x = xz.x;
                    next.z = xz.y;
                    Vector2 vel2 = new Vector2(o.velocity.x, o.velocity.z);
                    float outDot = Vector2.Dot(vel2, rad);
                    if (outDot > 0f)
                    {
                        vel2 -= rad * (outDot * 1.4f);
                        o.velocity.x = vel2.x;
                        o.velocity.z = vel2.y;
                    }
                }
                tf.position = next;

                if (collectable && d < 0.8f)
                {
                    eco?.RefundRecoveredOrb(o.value);
                    PrimordiaAudio.Instance?.PlayOrbRecover();
                    ShockwavePulseEffect.Instance?.SpawnCollectPop(tf.position, PrimordiaPalette.AnomalocarisGold);
                    _orbPopupFractionBuffer += o.value;
                    if (_orbPopupFractionBuffer >= 1.0)
                    {
                        double whole = Math.Floor(_orbPopupFractionBuffer);
                        _orbPopupFractionBuffer -= whole;
                        PopupRequested?.Invoke($"+{FormatPopupInt(whole)}", tf.position + Vector3.up * 0.9f, PrimordiaPalette.AnomalocarisGold);
                    }
                    DeactivateOrb(o);
                    continue;
                }

                bool visible = o.life > 2f || Mathf.Repeat(o.life * 8f, 1f) > 0.35f;
                if (o.mr != null) o.mr.enabled = visible;
                if (o.mpb != null && o.mr != null)
                {
                    o.mpb.SetColor("_InstanceTint", PrimordiaPalette.AnomalocarisGold);
                    o.mpb.SetFloat("_InstanceBoost", 0.75f + 0.25f * Mathf.Sin(Time.time * 9f + i));
                    o.mr.SetPropertyBlock(o.mpb);
                }
            }
        }

        private static string FormatPopupInt(double val)
        {
            return val < 1000.0 ? Math.Round(val).ToString("0") : NumberFormatter.Format(val);
        }

        private void DevourPredator(RegularPredator p, bool killedByPlayer = true)
        {
            if (p == null || p.state == PredState.Dead || p.isDyingCollapse || p.root == null || !p.root.activeSelf)
                return;
            if (PlayerOrganismController.IsSymbioticPacifistNow(EconomyManager.Instance, _scaleIndex))
                return;
            p.currentHp = 0f;
            bool diedUnderVenom = p.venomSlowTimer > 0f || p.venomDamageAccum > 0f;
            bool diedBleeding = p.bleedTimer > 0f;
            p.venomDamageAccum = 0f;
            p.bleedTimer = 0f;
            if (diedBleeding && killedByPlayer)
            {
                PrimordiaAudio.Instance?.PlayBleedKillImpact();
                PrimordiaGameController.Instance?.TriggerMicroHitstop(0.028f);
                OrbitalCameraRig.Instance?.AddCameraShake(0.18f, 0.14f);
            }
            Vector3 deathPos = p.tf.position;

            EconomyManager eco = EconomyManager.Instance;
            double reward = 0.0;
            if (eco != null)
            {
                double baseReward = eco.BaseNodeYield * eco.NodeYieldMultiplier * eco.MetabolicFlowMultiplier;
                double mult = (_scaleIndex >= 2 ? 60.0 : 45.0) * (diedBleeding ? 1.35 : 1.0);
                reward = eco.GrantPredatorHuntBonus(baseReward * mult, 0.35f);
                if (killedByPlayer)
                    eco.RecordPredatorDevouredAffinity();
                if (eco.HasKeystone("ks_sym_chain_harvest"))
                    ResourceNodeManager.Instance?.TriggerChainHarvestPulse(deathPos, 4.5f, 1.5f);
            }
            if (_scaleIndex >= 3 && killedByPlayer)
            {
                Era3PredatorsSlain++;
                Era3PredatorSlain?.Invoke(Era3PredatorsSlain);
                PlayerOrganismController.Instance?.NotifyPredatoryHuntKill();
            }

            if (diedUnderVenom && eco != null && eco.HasKeystone("ks_sym_spore_burst") && !PlayerOrganismController.IsSymbioticPacifistNow(eco, _scaleIndex) && _sporeBurstDepth < 2)
            {
                _sporeBurstDepth++;
                try
                {
                    TotalSporeBurstsTriggeredDebug++;
                    ShockwavePulseEffect.Instance?.EmitOrganicAreaSpores(deathPos + Vector3.up * 0.6f, 4.2f, PrimordiaPalette.Hex("#1FE0D4"), PrimordiaPalette.Hex("#5CFF3B"), 18, 2.2f, 5.5f);
                    PopupRequested?.Invoke(LocalizationManager.Get("popup.spore_burst"), deathPos + Vector3.up * 1.9f, PrimordiaPalette.Hex("#1FE0D4"));
                    Vector2 dXZ = new Vector2(deathPos.x, deathPos.z);
                    for (int i = 0; i < _predators.Count; i++)
                    {
                        RegularPredator other = _predators[i];
                        if (other == p || other.state == PredState.Dead || other.isDyingCollapse || other.currentHp <= 0f || !other.root.activeSelf) continue;
                        if (Vector2.Distance(dXZ, new Vector2(other.tf.position.x, other.tf.position.z)) <= 4.2f)
                        {
                            other.venomSlowTimer = Mathf.Max(other.venomSlowTimer, 2.0f);
                            float sDmg = 45f * GetIsotopeDamageMultiplier(other.isotopeStacks);
                            other.venomDamageAccum += sDmg;
                            other.currentHp = Mathf.Max(0f, other.currentHp - sDmg);
                            if (other.currentHp <= 0f) DevourPredator(other);
                        }
                    }
                    if (IsLeviathanDamageableNow)
                    {
                        for (int i = 0; i < _leviathans.Count; i++)
                        {
                            LeviathanActor act = _leviathans[i];
                            if (!act.active || act.isDyingCollapse || act.currentHp <= 0f) continue;
                            if (Vector2.Distance(dXZ, new Vector2(act.tf.position.x, act.tf.position.z)) <= 4.2f + 3.0f)
                                DamageLeviathan(act, 75f, act.tf.position, isVortex: true);
                        }
                    }
                }
                finally
                {
                    _sporeBurstDepth--;
                }
            }

            TotalDevoured++;
            Vector3 pos = p.tf.position;
            p.vulnerableTimer = 0f;
            p.warnLine.gameObject.SetActive(false);

            BiologicalCodex.Discover(GetCodexId(p.species));
            PrimordiaAudio.Instance?.PlayPredatorDevour();
            ShockwavePulseEffect.Instance?.SpawnMetamorphosisFlash(pos, PrimordiaPalette.PredatorVulnerable);
            PlayerOrganismController.Instance?.NotifyNodeAbsorbed(3);
            PopupRequested?.Invoke(Primordia.Core.LocalizationManager.Format("popup.devoured", FormatPopupInt(reward)), pos + Vector3.up * 1.6f, PrimordiaPalette.PredatorVulnerable);

            string spName = p.species switch
            {
                RegularSpecies.Amoeba => Primordia.Core.LocalizationManager.Get("codex.entry.p1_amoeba.title").ToUpperInvariant(),
                RegularSpecies.Chaetognath => Primordia.Core.LocalizationManager.Get("spotlight.Predator_Chaetognath.title"),
                RegularSpecies.Hydra => Primordia.Core.LocalizationManager.Get("codex.entry.p2_hydra.title").ToUpperInvariant(),
                RegularSpecies.Scolopendra => Primordia.Core.LocalizationManager.Get("codex.entry.p3_scolopendra.title").ToUpperInvariant(),
                RegularSpecies.AshArachnid => Primordia.Core.LocalizationManager.Get("codex.entry.p3_arachnid.title").ToUpperInvariant(),
                _ => Primordia.Core.LocalizationManager.Get("codex.entry.p1_phage.title").ToUpperInvariant()
            };
            ToastRequested?.Invoke(Primordia.Core.LocalizationManager.Format("toast.devoured", spName), PrimordiaPalette.PredatorVulnerable);

            if (_scaleIndex >= 3)
            {
                p.isDyingCollapse = true;
                p.deathCollapseTimer = 0.85f;
                p.deathCollapseSide = UnityEngine.Random.value >= 0.5f ? 1f : -1f;
                p.deathCollapseDustDone = false;
                p.velocity = Vector3.zero;
                if (p.species == RegularSpecies.Scolopendra && p.scolopendraIsPbr && p.scolopendraLocomotion != null)
                    p.scolopendraLocomotion.TriggerDeathCollapse(0.85f);
                else if (p.species == RegularSpecies.AshArachnid && p.arachnidIsPbr && p.arachnidLocomotion != null)
                    p.arachnidLocomotion.TriggerDeathCollapse(0.85f);
                return;
            }

            p.state = PredState.Dead;
            p.timer = RespawnSeconds;
            p.root.SetActive(false);
        }

        private void HandleColossusPbrFootPlant(LeviathanActor act, Vector3 footPos)
        {
            if (act == null || !act.active || act.isDyingCollapse || act.corpseDecay01 > 0.001f) return;
            Vector3 stepPos = new Vector3(footPos.x, GroundYAt(footPos) + 0.05f, footPos.z);

            if (_scaleIndex >= 3)
                Scale3MycorrhizalRig.Instance?.EmitFootstepDust(stepPos, heavy: true);

            EmitWakeParticle(stepPos, Vector3.up + UnityEngine.Random.insideUnitSphere * 0.45f, PrimordiaPalette.Hex("#6B5B45"), 0.40f);
            EmitWakeParticle(stepPos, -act.tf.forward + UnityEngine.Random.insideUnitSphere * 0.35f, PrimordiaPalette.Leviathan3Glow, 0.24f);

            Vector3 pPos = PlayerOrganismController.Instance != null ? PlayerOrganismController.Instance.transform.position : Vector3.zero;
            float dPlayer = Vector2.Distance(new Vector2(stepPos.x, stepPos.z), new Vector2(pPos.x, pPos.z));
            float raw = Mathf.Clamp01(1f - dPlayer / Mathf.Max(1f, act.profile != null ? act.profile.quakeMaxRadius : 34f));
            float atten = raw * raw;
            if (atten > 0.01f)
            {
                float qInt = (act.profile != null ? act.profile.quakeIntensity : 0.56f) * atten * 0.72f;
                PrimordiaAudio.Instance?.PlayLeviathanHeavyFootstep(atten);
                OrbitalCameraRig.Instance?.AddCameraShake(qInt, 0.18f);
                LastFootstepQuakeIntensityDebug = qInt;
            }
            else
            {
                LastFootstepQuakeIntensityDebug = 0f;
            }
            TotalHeavyFootstepsDebug++;
        }

        private void EnsurePredatorContactShadow(RegularPredator p)
        {
            if (p == null || p.contactShadowTf != null) return;
            Material mat = GetOrCreateEra3SoftShadowMaterial();
            if (mat == null) return;

            var go = new GameObject($"PredContactShadow_{p.root.name}");
            go.transform.SetParent(_root, false);
            go.AddComponent<MeshFilter>().sharedMesh = GetOrCreateEra3SoftShadowQuadMesh();
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            go.SetActive(false);
            p.contactShadowTf = go.transform;
            p.contactShadowMr = mr;
        }

        private Material GetOrCreateEra3SoftShadowMaterial()
        {
            if (_era3SoftShadowMat != null) return _era3SoftShadowMat;
            Shader sh = Shader.Find("Universal Render Pipeline/Unlit");
            if (sh == null) return null;

            const int sz = 64;
            _era3SoftShadowTex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            float half = (sz - 1) * 0.5f;
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float nx = (x - half) / half;
                    float ny = (y - half) / half;
                    float r2 = nx * nx + ny * ny;
                    float a = r2 < 1f ? Mathf.Exp(-r2 * 3.4f) * (1f - r2) : 0f;
                    _era3SoftShadowTex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            _era3SoftShadowTex.Apply(false, true);

            _era3SoftShadowMat = new Material(sh);
            _era3SoftShadowMat.SetTexture("_BaseMap", _era3SoftShadowTex);
            _era3SoftShadowMat.SetColor("_BaseColor", new Color(0.02f, 0.03f, 0.02f, 0.52f));
            _era3SoftShadowMat.SetFloat("_Surface", 1f);
            _era3SoftShadowMat.SetOverrideTag("RenderType", "Transparent");
            _era3SoftShadowMat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            _era3SoftShadowMat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            _era3SoftShadowMat.SetInt("_ZWrite", 0);
            _era3SoftShadowMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            _era3SoftShadowMat.renderQueue = 2990;
            return _era3SoftShadowMat;
        }

        private Mesh GetOrCreateEra3SoftShadowQuadMesh()
        {
            if (_era3SoftShadowQuadMesh != null) return _era3SoftShadowQuadMesh;
            var m = new Mesh { name = "Era3SoftShadowQuadXZ" };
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
            _era3SoftShadowQuadMesh = m;
            return _era3SoftShadowQuadMesh;
        }
    }
}
