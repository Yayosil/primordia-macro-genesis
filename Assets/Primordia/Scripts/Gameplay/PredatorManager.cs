using System;
using System.Collections.Generic;
using UnityEngine;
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
                    baseScale = 2.45f,
                    cruiseSpeed = 2.75f,
                    contactRadius = 5.0f,
                    isSegmentedArthropod = false,
                    isColossusQuadruped = true,
                    hasHeavyFootsteps = true,
                    footstepInterval = 0.78f,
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

            public GameObject arachnidRig;
            public Transform arachnidBody;
            public readonly Transform[] arachnidLegs = new Transform[8];

            public PredState state;
            public float timer;
            public float attackCooldown;
            public float vulnerableTimer;
            public float stunTimer;
            public float wakeTimer;
            public float webDropTimer;
            public Vector3 patrolTarget;
            public Vector3 lungeDir;
            public Vector3 velocity;
            public Vector3 vortexPull;
            public float phase;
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
            public Transform quakeCrackTf;
            public Material quakeCrackMat;
            public float footstepTimer;
            public int footstepLegIndex;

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
            public float dashHitCooldown;
            public float symbiontNibbleTimer;
            public float respawnTimer;
            public float lastSpeedMultiplier;
            public float rollDeg;
            public float pitchDeg;
            public float animRateMult = 1f;
            public float spineArchAmp;
            public float corpseDecay01;
            public bool isProvokedByPlayer;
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
        [SerializeField] private Material stickyWebMaterial;

        private readonly List<RegularPredator> _predators = new List<RegularPredator>(MaxRegularPool);
        private readonly List<LeviathanActor> _leviathans = new List<LeviathanActor>(MaxLeviathans);
        private readonly List<Orb> _orbs = new List<Orb>(30);
        private readonly List<DuelDebrisStrike> _duelDebris = new List<DuelDebrisStrike>(18);
        private readonly List<StickyWeb> _stickyWebs = new List<StickyWeb>(8);
        private ParticleSystem _wakeParticles;
        private PlayerOrganismController _subscribedPlayer;

        private Transform _root;
        private Material _orbMaterial;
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
        public int TotalHitsTaken { get; private set; }
        public int TotalColossusQuakesDebug { get; private set; }
        public int TotalQuakeRocksLaunchedDebug { get; private set; }
        public int TotalColossalTrufflesCollectedDebug { get; private set; }
        public Vector3 LastDuelDebrisOriginDebug { get; private set; }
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
        public bool IsLeviathanDamageableNow => _scaleIndex >= 2 && EconomyManager.Instance != null && EconomyManager.Instance.CurrentTaxonomicStage >= 2;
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

        public void RestoreRunStats(int devoured, int leviathansDefeated)
        {
            TotalDevoured = Mathf.Max(0, devoured);
            TotalLeviathansDefeated = Mathf.Max(0, leviathansDefeated);
        }

        public void ResetRunStats()
        {
            TotalDevoured = 0;
            TotalLeviathansDefeated = 0;
            TotalHitsTaken = 0;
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
                ResetLeviathanVisualPose(_leviathans[i]);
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
            act.animRateMult = 1f;
            act.spineArchAmp = 0f;
            act.corpseDecay01 = 0f;
            if (act.medusaRig != null) act.medusaRig.transform.localRotation = Quaternion.identity;
            if (act.arthropodRig != null) act.arthropodRig.transform.localRotation = Quaternion.identity;
            if (act.colossusRig != null) act.colossusRig.transform.localRotation = Quaternion.identity;
            if (act.profile != null && act.tf != null) act.tf.localScale = Vector3.one * act.profile.baseScale;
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

            // 5. Sub-rig Escolopendra de Musgo (6 segmentos PBR solidos con sombras reales)
            rp.scolopendraRig = new GameObject("ScolopendraRig");
            rp.scolopendraRig.transform.SetParent(root.transform, false);
            for (int s = 0; s < 6; s++)
            {
                float taper = s == 0 ? 1.15f : Mathf.Lerp(1.04f, 0.56f, s / 5f);
                var seg = AddPart($"ScolSeg_{s}", rp.scolopendraRig.transform, scolopendraSegMesh, solidPredatorMaterial,
                    new Vector3(0f, 0.16f, 0.85f - s * 0.36f), Vector3.one * taper, rp.renderers, castShadows: true).transform;
                rp.scolopendraSegs[s] = seg;
            }

            // 6. Sub-rig Aracnido de Ceniza (cefalotorax + abdomen + 8 patas articuladas)
            rp.arachnidRig = new GameObject("AshArachnidRig");
            rp.arachnidRig.transform.SetParent(root.transform, false);
            rp.arachnidBody = AddPart("ArachnidBody", rp.arachnidRig.transform, arachnidBodyMesh, solidPredatorMaterial,
                new Vector3(0f, 0.28f, 0f), Vector3.one, rp.renderers, castShadows: true).transform;
            for (int leg = 0; leg < 8; leg++)
            {
                float side = (leg % 2 == 0) ? -1f : 1f;
                int pair = leg / 2;
                float zOff = Mathf.Lerp(0.32f, -0.34f, pair / 3f);
                float yaw = side * Mathf.Lerp(58f, 128f, pair / 3f);
                var legTf = AddPart($"ArachnidLeg_{leg}", rp.arachnidRig.transform, arachnidLegMesh, solidPredatorMaterial,
                    new Vector3(side * 0.28f, 0.24f, zOff), Vector3.one * 1.05f, rp.renderers, castShadows: true).transform;
                legTf.localRotation = Quaternion.Euler(0f, yaw, side * -12f);
                rp.arachnidLegs[leg] = legTf;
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

            // Rig 3: Coloso Musgoso multi-material (roca pizarra + patas corteza + manto musgoso + 6 helechos + 3 trufas colosales)
            act.colossusRig = new GameObject("ColossusMossRig");
            act.colossusRig.transform.SetParent(root.transform, false);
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
            for (int tr = 0; tr < 3; tr++)
            {
                var trMr = AddPart($"ColossusBackTruffle_{tr}", act.colossusBody, colossusTruffleMesh, solidColossusMaterial,
                    truffleAnchors[tr], Vector3.one * 0.86f, null, castShadows: false);
                act.colossusTruffles[tr] = trMr.transform;
                act.colossusTruffleMrs[tr] = trMr;
                act.colossusTruffleReady[tr] = true;
                act.colossusTruffleTimers[tr] = 0f;
            }

            var crackGo = new GameObject($"QuakeCrackTelegraph_{idx}");
            crackGo.transform.SetParent(_root, false);
            crackGo.AddComponent<MeshFilter>().sharedMesh = stickyWebMesh != null ? stickyWebMesh : discMesh;
            var crackMr = crackGo.AddComponent<MeshRenderer>();
            act.quakeCrackMat = CreateTransparentUnlit(new Color(0.95f, 0.56f, 0.16f, 0.65f));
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
            Material warnMat = CreateTransparentUnlit(new Color(0.95f, 0.25f, 0.18f, 0.45f));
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
        private float OuterRadius => (_cfg != null ? _cfg.playableRadius : 26f) - 1.2f;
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
            p.stunTimer = 0f;
            p.wakeTimer = 0f;
            p.webDropTimer = UnityEngine.Random.Range(4.0f, 8.5f);
            p.velocity = Vector3.zero;
            p.vortexPull = Vector3.zero;
            p.patrolTarget = RandomPointInHuntBand();
            p.tf.position = ClampToHuntBand(pos);
            p.tf.localScale = Vector3.one * PredatorScale;
            p.root.SetActive(true);
            ApplyPredatorVisual(p, 0f);
        }

        private Vector3 ClampToHuntBand(Vector3 pos)
        {
            Vector2 xz = new Vector2(pos.x, pos.z);
            float r = xz.magnitude;
            if (r < 0.001f) xz = new Vector2(1f, 0f) * SanctuaryRadius;
            else if (r < SanctuaryRadius) xz = xz / r * SanctuaryRadius;
            else if (r > OuterRadius) xz = xz / r * OuterRadius;
            return new Vector3(xz.x, PlaneY, xz.y);
        }

        private Vector3 ClampToProvokedHuntBand(Vector3 pos)
        {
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

        public void GetActiveLeviathanPositions(List<Vector3> buffer)
        {
            if (buffer == null) return;
            for (int i = 0; i < _leviathans.Count; i++)
            {
                if (_leviathans[i].active && _leviathans[i].tf != null)
                    buffer.Add(_leviathans[i].tf.position);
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
                TriggerColossusSeismicSlam(target, PlayerOrganismController.Instance,
                    PlayerOrganismController.Instance != null ? PlayerOrganismController.Instance.transform.position : Vector3.zero,
                    false);
                return true;
            }
            target.areaCooldown = 0f;
            target.areaChargeTimer = 1.15f;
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
            act.maxHp = _scaleIndex >= 3 ? 1600f : (_scaleIndex >= 2 ? 1200f : 900f);
            act.currentHp = act.maxHp;
            act.hitFlashTimer = 0f;
            act.dashHitCooldown = 0f;
            act.symbiontNibbleTimer = 0.5f;
            act.respawnTimer = 0f;
            act.lastSpeedMultiplier = 1.0f;
            act.isProvokedByPlayer = false;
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

        // ------------------------------------------------------------------ Vortice (Era II)

        public void TriggerVortexVulnerability(Vector3 center, float radius)
        {
            float reach = radius * 1.15f;
            for (int i = 0; i < _predators.Count; i++)
            {
                RegularPredator p = _predators[i];
                if (p.state == PredState.Dead || !p.root.activeSelf) continue;
                Vector3 to = center - p.tf.position;
                to.y = 0f;
                float d = to.magnitude;
                if (d > reach) continue;

                p.vulnerableTimer = VortexVulnerableSeconds;
                p.state = PredState.Recover;
                p.timer = RecoverSeconds;
                p.warnLine.gameObject.SetActive(false);
                p.vortexPull = d > 0.01f ? to / d * Mathf.Lerp(9f, 4f, d / Mathf.Max(0.1f, reach)) : Vector3.zero;
                PopupRequested?.Invoke(Primordia.Core.LocalizationManager.Get("popup.vulnerable"), p.tf.position + Vector3.up * 1.2f, PrimordiaPalette.PredatorVulnerable);
            }

            if (IsLeviathanDamageableNow)
            {
                EconomyManager eco = EconomyManager.Instance;
                float vortexDmg = 145f + (eco != null ? eco.VortexAbilityLevel * 24f : 24f);
                for (int i = 0; i < _leviathans.Count; i++)
                {
                    LeviathanActor act = _leviathans[i];
                    if (!act.active || act.tf == null) continue;
                    Vector3 targetPos = act.profile != null && act.profile.isColossusQuadruped
                        ? (act.colossusHeadTf != null ? act.colossusHeadTf.position : act.tf.position)
                        : (act.headTf != null ? act.headTf.position : act.tf.position);
                    float distCenter = Vector2.Distance(new Vector2(center.x, center.z), new Vector2(act.tf.position.x, act.tf.position.z));
                    float distHead = Vector2.Distance(new Vector2(center.x, center.z), new Vector2(targetPos.x, targetPos.z));
                    if (Mathf.Min(distCenter, distHead) <= radius * 1.10f)
                        DamageLeviathan(act, vortexDmg, targetPos, isVortex: true);
                }
            }
        }

        // ------------------------------------------------------------------ Salto Anfibio [E] y Telaranas (Era III)

        public void TriggerSeismicLeapImpact(Vector3 center, float radius, float damage)
        {
            for (int i = 0; i < _predators.Count; i++)
            {
                RegularPredator p = _predators[i];
                if (p.state == PredState.Dead || !p.root.activeSelf) continue;
                Vector3 to = p.tf.position - center;
                to.y = 0f;
                float d = to.magnitude;
                if (d > radius + 0.65f) continue;

                p.stunTimer = 1.8f;
                p.vulnerableTimer = Mathf.Max(p.vulnerableTimer, 4.0f);
                p.state = PredState.Recover;
                p.timer = 1.8f;
                p.warnLine.gameObject.SetActive(false);
                p.velocity = (d > 0.01f ? to / d : UnityEngine.Random.insideUnitSphere) * 8.5f;
                PopupRequested?.Invoke(Primordia.Core.LocalizationManager.Get("popup.stunned"), p.tf.position + Vector3.up * 1.35f, PrimordiaPalette.Hex("#84CC16"));
            }

            // Destruir telaranas pegajosas dentro del impacto sismico
            for (int i = 0; i < _stickyWebs.Count; i++)
            {
                StickyWeb w = _stickyWebs[i];
                if (!w.active) continue;
                if (Vector2.Distance(new Vector2(center.x, center.z), new Vector2(w.pos.x, w.pos.z)) <= radius + 1.5f)
                {
                    w.active = false;
                    if (w.go != null) w.go.SetActive(false);
                }
            }

            if (IsLeviathanDamageableNow && damage > 0f)
            {
                for (int i = 0; i < _leviathans.Count; i++)
                {
                    LeviathanActor act = _leviathans[i];
                    if (!act.active || act.tf == null) continue;
                    Vector3 targetPos = act.profile != null && act.profile.isColossusQuadruped
                        ? (act.colossusHeadTf != null ? act.colossusHeadTf.position : act.tf.position)
                        : (act.headTf != null ? act.headTf.position : act.tf.position);
                    float d = Mathf.Min(
                        Vector2.Distance(new Vector2(center.x, center.z), new Vector2(act.tf.position.x, act.tf.position.z)),
                        Vector2.Distance(new Vector2(center.x, center.z), new Vector2(targetPos.x, targetPos.z)));
                    if (d <= radius + 3.2f)
                        DamageLeviathan(act, damage, targetPos, isVortex: false);
                }
            }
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
            bool playerInSanctuary = playerR < _cfg.zone1Radius;
            bool apex = eco != null && eco.IsApexFormInCurrentEra;

            for (int i = 0; i < _predators.Count; i++)
                UpdateRegularPredator(_predators[i], dt, player, playerPos, playerInSanctuary, apex);

            ApplySoftPredatorSeparation(dt);
            UpdateStickyWebs(dt);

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

            UpdateOrbs(dt, player, playerPos, eco);
        }

        private bool IsLeviathanControlledByDuel(int index)
        {
            if (_duelPhase == LeviathanDuelPhase.None) return false;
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
            if (p.state == PredState.Dead)
            {
                if (AutoSpawnsPaused || p.timer == float.MaxValue) return;
                p.timer -= dt;
                if (p.timer <= 0f)
                {
                    Vector3 pos = RandomPointInHuntBand();
                    for (int tries = 0; tries < 6 && Vector3.Distance(pos, playerPos) < DetectRadius + 3f; tries++)
                        pos = RandomPointInHuntBand();
                    SpawnPredator(p, pos);
                }
                return;
            }

            if (p.vulnerableTimer > 0f) p.vulnerableTimer = Mathf.Max(0f, p.vulnerableTimer - dt);
            if (p.attackCooldown > 0f) p.attackCooldown = Mathf.Max(0f, p.attackCooldown - dt);
            if (p.stunTimer > 0f) p.stunTimer = Mathf.Max(0f, p.stunTimer - dt);
            bool isTutorialPred = TutorialHarmlessMode && p == _tutorialPhage;
            bool effectiveSanctuary = isTutorialPred ? false : playerInSanctuary;
            bool vulnerable = !isTutorialPred && (apex || p.vulnerableTimer > 0f);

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

            // Impulso Flagelar Nivel 7..10: prioridad absoluta a proa frontal + 0.10s gracia sin dano accidental
            if (!vulnerable && player != null && player.IsDashKnockbackActive && p.stunTimer <= 0f)
            {
                Vector3 toPred = hitCenter - playerPos;
                toPred.y = 0f;
                float dPred = toPred.magnitude;
                bool inFrontCone = dPred <= 0.05f || Vector3.Dot(player.transform.forward, toPred / dPred) > -0.25f;
                float knockReach = bodyHitRadius + (inFrontCone ? 1.35f : 0.85f);
                if (bodyDist < knockReach)
                {
                    Vector3 pushDir = dPred > 0.01f ? toPred / dPred : player.transform.forward;
                    p.velocity = pushDir * player.DashKnockbackStrength;
                    p.stunTimer = 0.80f;
                    p.state = PredState.Recover;
                    p.timer = Mathf.Max(p.timer, 0.95f);
                    p.attackCooldown = 1.65f;
                    p.warnLine.gameObject.SetActive(false);
                    ShockwavePulseEffect.Instance?.SpawnDashImpactWave(p.tf.position, pushDir, PrimordiaPalette.Hex("#FFD166"));
                    PrimordiaAudio.Instance?.PlayDashKnockbackImpact();
                    PopupRequested?.Invoke(Primordia.Core.LocalizationManager.Get("popup.knockback"), p.tf.position + Vector3.up * 1.45f, PrimordiaPalette.Hex("#FFD166"));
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
            float speed = isTutorialPred ? PatrolSpeed * 0.82f : PatrolSpeed;

            if (vulnerable)
            {
                if (p.state == PredState.Telegraph || p.state == PredState.Lunge)
                {
                    p.state = PredState.Recover;
                    p.timer = RecoverSeconds;
                    p.warnLine.gameObject.SetActive(false);
                }
                Vector3 away = distPlayer > 0.01f ? -toPlayer / distPlayer : Vector3.forward;
                float wobble = Mathf.Sin(Time.time * 3.1f + p.phase) * 0.6f;
                desiredVel = (away + new Vector3(-away.z, 0f, away.x) * wobble).normalized * (speed * 0.62f);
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

                        Vector3 toTarget = p.patrolTarget - p.tf.position;
                        toTarget.y = 0f;
                        if (!isTutorialPred && toTarget.magnitude < 1.0f)
                            p.patrolTarget = RandomPointInHuntBand();
                        desiredVel = toTarget.sqrMagnitude > 0.001f ? toTarget.normalized * speed : Vector3.zero;

                        bool canAttack = player != null && !player.IsInvulnerable && !effectiveSanctuary && p.attackCooldown <= 0f;
                        if (canAttack && distPlayer < DetectRadius)
                        {
                            p.state = PredState.Telegraph;
                            p.timer = TelegraphSeconds;
                            p.lungeDir = distPlayer > 0.01f ? toPlayer / distPlayer : p.tf.forward;
                            p.warnLine.gameObject.SetActive(true);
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
                        desiredVel = p.lungeDir * (LungeDistance / LungeSeconds);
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

            if (p.stunTimer > 0f)
                p.velocity *= Mathf.Exp(-3.0f * dt);
            else if (p.state == PredState.Lunge && !vulnerable)
                p.velocity = desiredVel;
            else
                p.velocity = Vector3.Lerp(p.velocity, desiredVel, 1f - Mathf.Exp(-5.0f * dt));

            Vector3 next = p.tf.position + (p.velocity + p.vortexPull) * dt;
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
            if (_scaleIndex >= 2 && ScaleSpaceManager.Instance != null && ScaleSpaceManager.Instance.ActiveRig != null)
            {
                IReadOnlyList<Vector3> obsList = ScaleSpaceManager.Instance.ActiveRig.Obstacles;
                if (obsList != null)
                {
                    for (int o = 0; o < obsList.Count; o++)
                    {
                        Vector3 obs = obsList[o];
                        Vector2 diff = new Vector2(next.x - obs.x, next.z - obs.y);
                        float d = diff.magnitude;
                        float minD = obs.z + 0.62f;
                        if (d < minD)
                        {
                            Vector2 dirOut = d > 0.001f ? diff / d : new Vector2(1f, 0f);
                            next.x = obs.x + dirOut.x * minD;
                            next.z = obs.y + dirOut.y * minD;
                        }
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
            next.y = GroundYAt(next) + (_scaleIndex >= 3 ? 0.04f : Mathf.Sin(Time.time * 2.2f + p.phase) * 0.08f);
            p.tf.position = next;

            Vector3 faceDir = p.state == PredState.Telegraph ? p.lungeDir : p.velocity;
            faceDir.y = 0f;
            if (faceDir.sqrMagnitude > 0.01f)
            {
                Quaternion look = Quaternion.LookRotation(faceDir.normalized, Vector3.up);
                p.tf.rotation = Quaternion.Slerp(p.tf.rotation, look, 1f - Mathf.Exp(-10f * dt));
            }

            // Squash / stretch de anticipacion y animacion especifica amortiguada de cada especie
            AnimateRegularSpecies(p, vulnerable, dt);

            // Linea de telegrafia carmesi
            if (p.state == PredState.Telegraph && p.warnLine != null)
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

        private void AnimateRegularSpecies(RegularPredator p, bool vulnerable, float dt)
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
                    break;
                }
                case RegularSpecies.AshArachnid:
                {
                    if (p.arachnidBody != null)
                    {
                        float crouch = p.state == PredState.Telegraph ? 0.16f : 0.28f;
                        p.arachnidBody.localPosition = new Vector3(0f, crouch, 0f);
                    }
                    float stepRate = p.state == PredState.Lunge ? 24f : 9.5f + speedNorm * 10f;
                    for (int leg = 0; leg < 8; leg++)
                    {
                        Transform legTf = p.arachnidLegs[leg];
                        if (legTf == null) continue;
                        float side = (leg % 2 == 0) ? -1f : 1f;
                        int pair = leg / 2;
                        float baseYaw = side * Mathf.Lerp(58f, 128f, pair / 3f);
                        float legPhase = t * stepRate + ((leg + pair) % 2) * Mathf.PI;
                        float swing = Mathf.Sin(legPhase) * (p.state == PredState.Telegraph ? 8f : 22f);
                        float lift = Mathf.Max(0f, Mathf.Cos(legPhase)) * 16f;
                        legTf.localRotation = Quaternion.Euler(lift, baseYaw + swing * side, side * -12f);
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

            if (p.stunTimer > 0f)
            {
                float shake = Mathf.Sin(Time.time * 48f + p.phase) * 0.14f;
                p.tf.localScale *= (1f + shake * 0.5f);
                p.tf.Rotate(Vector3.up, Mathf.Sin(Time.time * 42f) * 8f, Space.World);
            }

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
            float bob = (act.profile != null && act.profile.isColossusQuadruped) ? 0f : Mathf.Sin(Time.time * 1.1f + act.phase) * 0.16f;
            return new Vector3(x, groundY + 0.58f + bob, z);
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

            if (act.overloadTimer > 0f)
                act.overloadTimer = Mathf.Max(0f, act.overloadTimer - dt);
            if (act.hitFlashTimer > 0f)
                act.hitFlashTimer = Mathf.Max(0f, act.hitFlashTimer - dt);
            if (act.dashHitCooldown > 0f)
                act.dashHitCooldown = Mathf.Max(0f, act.dashHitCooldown - dt);
            if (act.calmRetreatTimer > 0f)
                act.calmRetreatTimer = Mathf.Max(0f, act.calmRetreatTimer - dt);

            bool charging = act.areaChargeTimer > 0f;
            bool discharging = act.areaDischargeTimer > 0f;
            float overloadSpeedMult = act.overloadTimer > 0f ? 1.32f : 1.0f;

            Vector3 prevPos = act.tf.position;
            EcosystemEventManager evt = EcosystemEventManager.Instance;
            bool huntNucleus = evt != null && evt.HasActiveMutagenicNucleus;
            // Hotfix v0.2.1: recorte exacto del 50% en velocidad de carrera respecto al 2.0x de v0.2 (1.00x = justa desde todo el mapa)
            float raceMult = 1.0f;
            act.lastSpeedMultiplier = raceMult;
            float speedScale = (charging ? (act.profile.isColossusQuadruped ? 0.08f : 0.38f) : (discharging ? 0.55f : 1.0f)) * overloadSpeedMult * raceMult;
            Vector3 targetPos;
            bool hostile = _scaleIndex >= 2 && act.isProvokedByPlayer;
            float hostileRoll = 0f;
            float hostilePitch = (act.profile.isColossusQuadruped && charging) ? -24f : (act.profile.isColossusQuadruped && discharging ? 10f : 0f);
            float hostileArch = 0f;
            float hostileAnimBoost = 1f;

            if (huntNucleus)
            {
                Vector3 nuc = evt.MutagenicNucleusWorldPos;
                targetPos = new Vector3(nuc.x, GroundYAt(nuc) + 0.58f, nuc.z);
                Vector3 toNuc = targetPos - prevPos;
                toNuc.y = 0f;
                float moveSpeed = Mathf.Max(2.2f, act.profile.cruiseSpeed) * speedScale;
                Vector3 step = toNuc.magnitude > 0.05f ? toNuc.normalized * (moveSpeed * dt) : Vector3.zero;
                if (step.magnitude > toNuc.magnitude) step = toNuc;
                float nx = prevPos.x + step.x;
                float nz = prevPos.z + step.z;
                float bobH = act.profile.isColossusQuadruped ? 0f : Mathf.Sin(Time.time * 1.1f + act.phase) * 0.16f;
                act.tf.position = new Vector3(nx, GroundYAt(new Vector3(nx, 0f, nz)) + 0.58f + bobH, nz);
                act.angle = Mathf.Atan2(act.tf.position.z, act.tf.position.x);

                Vector3 mouthPos = act.profile.isColossusQuadruped
                    ? (act.colossusHeadTf != null ? act.colossusHeadTf.position : act.tf.position)
                    : (act.profile.isSegmentedArthropod
                        ? (act.headTf != null ? act.headTf.position : act.tf.position)
                        : (act.medusaBell != null ? act.medusaBell.position : act.tf.position));
                float consumeDist = Vector2.Distance(new Vector2(mouthPos.x, mouthPos.z), new Vector2(nuc.x, nuc.z));
                if (consumeDist <= (act.profile.isSegmentedArthropod ? 4.4f : 3.8f))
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
                next.y = GroundYAt(next) + 0.58f + (act.profile.isColossusQuadruped ? 0f : Mathf.Sin(Time.time * 1.1f + act.phase) * 0.16f);
                act.tf.position = next;
                act.angle = Mathf.Atan2(next.z, next.x);
                if (new Vector2(next.x, next.z).magnitude >= SanctuaryRadius + 14.5f)
                    act.calmRetreatTimer = 0f;
            }
            else if (hostile && player != null)
            {
                float hoverY = GroundYAt(prevPos) + 0.58f + (act.profile.isColossusQuadruped ? 0f : Mathf.Sin(Time.time * 1.3f + act.phase) * 0.16f);
                Vector3 toPl = playerPos - prevPos;
                toPl.y = 0f;
                float distXZ = toPl.magnitude;
                Vector3 dirPl = distXZ > 0.01f ? toPl / distXZ : act.tf.forward;

                if (act.lungeTimer > 0f)
                {
                    act.lungeTimer = Mathf.Max(0f, act.lungeTimer - dt);
                    Vector3 next = prevPos + act.lungeDir * (10.5f * dt);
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
                    float chaseSpeed = Mathf.Max(2.5f, act.profile.cruiseSpeed) * 1.48f * speedScale;
                    Vector3 step = toTarget.magnitude > 0.05f ? toTarget.normalized * (chaseSpeed * dt) : Vector3.zero;
                    if (step.magnitude > toTarget.magnitude) step = toTarget;
                    Vector3 next = ClampToProvokedHuntBand(new Vector3(prevPos.x + step.x, hoverY, prevPos.z + step.z));
                    next.y = GroundYAt(next) + 0.58f + (act.profile.isColossusQuadruped ? 0f : Mathf.Sin(Time.time * 1.3f + act.phase) * 0.16f);
                    act.tf.position = next;
                    hostileAnimBoost = 1.38f;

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
                act.tf.rotation = Quaternion.Slerp(act.tf.rotation, look, 1f - Mathf.Exp((hostile ? -6.2f : -3.5f) * dt));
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

            // Erosión continua de simbiontes si el Leviatan ya fue herido (Era II Forma 3+)
            bool damageable = IsLeviathanDamageableNow;
            if (damageable && act.currentHp < act.maxHp - 0.5f)
            {
                act.symbiontNibbleTimer -= dt;
                if (act.symbiontNibbleTimer <= 0f)
                {
                    act.symbiontNibbleTimer = 0.5f;
                    var allies = new List<Vector3>(14);
                    ResourceNodeManager.Instance?.GetActiveAllyPositions(allies);
                    int nearAllies = 0;
                    for (int a = 0; a < allies.Count; a++)
                    {
                        if (Vector2.Distance(new Vector2(allies[a].x, allies[a].z), new Vector2(act.tf.position.x, act.tf.position.z)) <= 8.5f)
                            nearAllies++;
                    }
                    if (nearAllies > 0)
                    {
                        float allyDmg = Mathf.Min(32f, nearAllies * 8f);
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
                    float dashDmg = 95f + (eco != null ? eco.DashAbilityLevel * 18f : 18f);
                    Vector3 push = playerPos - ramPt;
                    push.y = 0f;
                    player.TriggerHitInvulnerability(0.65f, push.sqrMagnitude > 0.01f ? push.normalized * 0.45f : -player.transform.forward * 0.45f);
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
                float sy = act.profile.isColossusQuadruped ? (GroundYAt(wp) + 0.03f) : (PlaneY - 0.14f);
                act.shadowTf.position = new Vector3(wp.x, sy, wp.z);
            }

            float t = Time.time + act.phase;
            float rate = Mathf.Max(0.15f, act.animRateMult);
            float archAmp = act.spineArchAmp;

            if (act.profile.isColossusQuadruped)
            {
                if (act.colossusRig != null)
                {
                    float lumberRoll = act.rollDeg + Mathf.Sin(t * 2.1f * rate) * (act.corpseDecay01 > 0.01f ? 0f : 3.2f);
                    float lumberPitch = act.pitchDeg + Mathf.Cos(t * 4.2f * rate) * (act.corpseDecay01 > 0.01f ? 0f : 2.1f);
                    act.colossusRig.transform.localRotation = Quaternion.Euler(lumberPitch, 0f, lumberRoll);
                }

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

                if (act.profile.hasHeavyFootsteps && act.corpseDecay01 <= 0.001f)
                {
                    act.footstepTimer -= dt * rate;
                    if (act.footstepTimer <= 0f)
                    {
                        act.footstepTimer = Mathf.Max(0.35f, act.profile.footstepInterval);
                        int legIdx = act.footstepLegIndex % act.colossusLegs.Length;
                        act.footstepLegIndex = (act.footstepLegIndex + 1) % act.colossusLegs.Length;
                    Transform footTf = act.colossusLegs[legIdx];
                        Vector3 stepPos = footTf != null
                            ? footTf.TransformPoint(new Vector3(0f, -1.55f, 0f))
                            : act.tf.position;
                        stepPos.y = GroundYAt(stepPos) + 0.06f;

                        EmitWakeParticle(stepPos, Vector3.up + UnityEngine.Random.insideUnitSphere * 0.5f, PrimordiaPalette.Hex("#6B5B45"), 0.44f);
                        EmitWakeParticle(stepPos, -act.tf.forward + UnityEngine.Random.insideUnitSphere * 0.4f, PrimordiaPalette.Leviathan3Glow, 0.28f);

                        Vector3 pPos = PlayerOrganismController.Instance != null ? PlayerOrganismController.Instance.transform.position : Vector3.zero;
                        float dPlayer = Vector2.Distance(new Vector2(stepPos.x, stepPos.z), new Vector2(pPos.x, pPos.z));
                        float raw = Mathf.Clamp01(1f - dPlayer / Mathf.Max(1f, act.profile.quakeMaxRadius));
                        float atten = raw * raw;
                        if (atten > 0.01f)
                        {
                            float qInt = act.profile.quakeIntensity * atten;
                            PrimordiaAudio.Instance?.PlayLeviathanHeavyFootstep(atten);
                            OrbitalCameraRig.Instance?.AddCameraShake(qInt, 0.22f);
                            LastFootstepQuakeIntensityDebug = qInt;
                        }
                        else
                        {
                            LastFootstepQuakeIntensityDebug = 0f;
                        }
                        TotalHeavyFootstepsDebug++;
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

                ApplyPartColor(act.colossusBodyMr, slateRock, 0.32f, 0.08f);
                ApplyPartColor(act.colossusHeadMr, Color.Lerp(slateRock, barkBrown, 0.24f), 0.34f, 0.10f);
                ApplyPartColor(act.colossusMantleMr, deepMoss, 0.34f, 0.16f);
                for (int leg = 0; leg < act.colossusLegMrs.Length; leg++)
                    ApplyPartColor(act.colossusLegMrs[leg], barkBrown, 0.28f, 0.06f);
                for (int f = 0; f < act.colossusFrondMrs.Length; f++)
                    ApplyPartColor(act.colossusFrondMrs[f], (f % 2 == 0) ? deepMoss : fernMoss, 0.38f, 0.22f);

                for (int tr = 0; tr < act.colossusTruffleMrs.Length; tr++)
                {
                    MeshRenderer trMr = act.colossusTruffleMrs[tr];
                    if (trMr == null || !act.colossusTruffleReady[tr]) continue;
                    float trPulse = 0.5f + 0.5f * Mathf.Sin(t * 4.5f + tr * 1.4f);
                    Color trCol = Color.Lerp(PrimordiaPalette.Hex("#F59E0B"), PrimordiaPalette.Hex("#FDE047"), trPulse);
                    act.mpb.SetColor("_InstanceTint", trCol);
                    act.mpb.SetFloat("_InstanceBoost", (0.85f + trPulse * 0.45f) * (1f - decay01 * 0.9f));
                    act.mpb.SetFloat("_InstanceEmission", (0.65f + trPulse * 0.35f) * (1f - decay01 * 0.9f));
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
            if (victor == null || loser == null || !victor.active || !loser.active)
            {
                ResetLeviathanDuelState();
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

            float dist = Vector2.Distance(new Vector2(victor.tf.position.x, victor.tf.position.z), new Vector2(loser.tf.position.x, loser.tf.position.z));
            if (dist <= 12.0f || _duelPhaseTimer <= 0f)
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
            float spd = Mathf.Max(2.8f, act.profile != null ? act.profile.cruiseSpeed : 4.2f) * 1.65f;
            if (toC.sqrMagnitude > 0.04f)
            {
                Vector3 dir = toC.normalized;
                Vector3 step = dir * Mathf.Min(toC.magnitude, spd * dt);
                Vector3 next = ClampToHuntBand(cur + step);
                next.y = GroundYAt(next) + 0.58f + (act.profile != null && act.profile.isColossusQuadruped ? 0f : Mathf.Sin(Time.time * 1.3f + act.phase) * 0.14f);
                act.tf.position = next;
                Quaternion look = Quaternion.LookRotation(dir, Vector3.up);
                act.tf.rotation = Quaternion.Slerp(act.tf.rotation, look, 1f - Mathf.Exp(-5.5f * dt));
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
                    Color wc = Color.Lerp(new Color(0.95f, 0.30f, 0.16f, 0.32f), new Color(1.0f, 0.72f, 0.18f, 0.76f), u);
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
            _duelOrbitAngle += dt * 0.62f;
            float orbitR = 5.4f;
            MoveDuelPairInOrbit(dt, victor, loser, orbitR, rollAmp: 11f, animRate: 1.65f, spineArch: 1.0f);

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
                    _duelOrbitAngle += dt * 0.72f;
                    MoveDuelPairInOrbit(dt, victor, loser, 5.4f, rollAmp: 8f, animRate: 1.50f, spineArch: 0.75f);
                    if (_duelSubTimer <= 0f)
                    {
                        _duelSubStage = 1;
                        _duelSubTimer = 0.65f;
                        _duelStrikeStart = attacker.tf.position;
                    }
                    break;

                case 1: // Anticipacion enroscada
                {
                    Vector3 toDef = defender.tf.position - attacker.tf.position;
                    toDef.y = 0f;
                    Vector3 dir = toDef.sqrMagnitude > 0.01f ? toDef.normalized : attacker.tf.forward;
                    Vector3 coilPos = _duelStrikeStart - dir * 1.45f;
                    coilPos.y = PlaneY + 0.72f;
                    attacker.tf.position = Vector3.Lerp(attacker.tf.position, coilPos, 1f - Mathf.Exp(-7f * dt));
                    attacker.tf.rotation = Quaternion.Slerp(attacker.tf.rotation, Quaternion.LookRotation(dir, Vector3.up), 1f - Mathf.Exp(-10f * dt));
                    attacker.pitchDeg = -14f;
                    attacker.rollDeg = 0f;
                    attacker.spineArchAmp = 1.15f;
                    attacker.animRateMult = 2.1f;

                    Vector3 defToAtk = -dir;
                    defender.tf.rotation = Quaternion.Slerp(defender.tf.rotation, Quaternion.LookRotation(defToAtk, Vector3.up), 1f - Mathf.Exp(-7f * dt));
                    defender.pitchDeg = 0f;
                    defender.animRateMult = 1.35f;

                    if (_duelSubTimer <= 0f)
                    {
                        _duelSubStage = 2;
                        _duelSubTimer = 0.44f;
                        _duelStrikeStart = attacker.tf.position;
                        _duelStrikeTarget = defender.tf.position - dir * 2.1f;
                        _duelStrikeTarget.y = PlaneY + 0.60f;
                    }
                    break;
                }

                case 2: // Embestida rapida con inclinacion
                {
                    float frac = 1f - Mathf.Clamp01(_duelSubTimer / 0.44f);
                    float eased = 1f - Mathf.Pow(1f - frac, 2.2f);
                    attacker.tf.position = Vector3.Lerp(_duelStrikeStart, _duelStrikeTarget, eased);
                    attacker.pitchDeg = 6f;
                    attacker.rollDeg = (_duelTurnIndex % 2 == 0 ? 1f : -1f) * 24f;
                    attacker.animRateMult = 2.4f;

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
                    if (_duelSubTimer <= 0f)
                    {
                        _duelSubStage = 4;
                        _duelSubTimer = 0.58f;
                    }
                    break;

                case 4: // Latigazo de retroceso + chispas + recuperacion
                {
                    defender.tf.position += _duelRecoilDir * (5.2f * (1f - Mathf.Clamp01(1f - _duelSubTimer / 0.58f)) * dt);
                    defender.rollDeg = Mathf.Lerp(32f, 0f, 1f - Mathf.Clamp01(_duelSubTimer / 0.58f));
                    defender.pitchDeg = 10f;
                    defender.animRateMult = 2.6f;

                    attacker.rollDeg = Mathf.Lerp(attacker.rollDeg, 0f, 1f - Mathf.Exp(-7f * dt));
                    attacker.pitchDeg = Mathf.Lerp(attacker.pitchDeg, 0f, 1f - Mathf.Exp(-7f * dt));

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
            ShockwavePulseEffect.Instance?.SpawnPulse(hitPos, 6.6f);
            ShockwavePulseEffect.Instance?.EmitOrganicAreaSpores(hitPos, 4.8f, PrimordiaPalette.AnomalocarisGold, PrimordiaPalette.PredatorCrimson, 32, 3.5f, 10.5f);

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
            Vector3 vicTarget = _duelCenter + new Vector3(Mathf.Cos(_duelOrbitAngle) * 8.2f, 0f, Mathf.Sin(_duelOrbitAngle) * 8.2f);
            vicTarget.y = PlaneY + 0.62f;
            Vector3 vicStep = vicTarget - victor.tf.position;
            victor.tf.position = Vector3.Lerp(victor.tf.position, vicTarget, 1f - Mathf.Exp(-3.0f * dt));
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
            lp.y = Mathf.Lerp(PlaneY + 0.58f, PlaneY + 0.08f, u);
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
                loser.active = false;
                loser.respawnTimer = 95f;
                loser.root.SetActive(false);
                ResetLeviathanVisualPose(loser);
                _duelPhase = LeviathanDuelPhase.None;
                _duelVictorIdx = -1;
                _duelLoserIdx = -1;
                _bothLeviathansAliveSeconds = 0f;
                _duelEvalTimer = DuelEvalInterval;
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
            pA.y = PlaneY + 0.58f + Mathf.Sin(Time.time * 1.4f + a.phase) * 0.14f;
            pB.y = PlaneY + 0.58f + Mathf.Sin(Time.time * 1.4f + b.phase) * 0.14f;

            float kPos = 1f - Mathf.Exp(-4.5f * dt);
            a.tf.position = Vector3.Lerp(a.tf.position, pA, kPos);
            b.tf.position = Vector3.Lerp(b.tf.position, pB, kPos);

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

            Vector3 anchor = act.headTf != null ? act.headTf.position : act.tf.position;
            act.hpBarRoot.transform.position = anchor + Vector3.up * 3.1f;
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

        private void DamageLeviathan(LeviathanActor act, float damage, Vector3 hitPos, bool isVortex, bool silent = false)
        {
            if (act == null || !act.active || damage <= 0f || !IsLeviathanDamageableNow) return;
            if (_duelPhase >= LeviathanDuelPhase.DeathSequence && _duelLoserIdx >= 0 && _duelLoserIdx < _leviathans.Count && act == _leviathans[_duelLoserIdx])
                return;

            act.currentHp = Mathf.Max(0f, act.currentHp - damage);
            act.hitFlashTimer = 0.25f;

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
                ShockwavePulseEffect.Instance?.SpawnDashImpactWave(hitPos, (hitPos - act.tf.position).normalized,
                    isVortex ? PrimordiaPalette.MedusaMagenta : PrimordiaPalette.AnomalocarisGold);
                PopupRequested?.Invoke($"-{Mathf.RoundToInt(damage)}", hitPos + Vector3.up * 1.8f, PrimordiaPalette.AnomalocarisGold);
            }

            UpdateLeviathanHpBar(act, true);
            if (act.currentHp <= 0f)
                DefeatLeviathan(act);
        }

        private void DefeatLeviathan(LeviathanActor act)
        {
            Vector3 wp = act.tf.position;
            act.active = false;
            act.respawnTimer = 90f;
            act.root.SetActive(false);
            if (act.areaFieldGo != null) act.areaFieldGo.SetActive(false);
            if (act.hpBarRoot != null) act.hpBarRoot.SetActive(false);

            TotalLeviathansDefeated++;
            EconomyManager eco = EconomyManager.Instance;
            double totalLoot = eco != null ? Math.Max(400.0, eco.CurrentLevelXpRequired * 1.75) : 1200.0;
            ScatterOrbs(wp, totalLoot, 16);

            if (act.profile != null)
                BiologicalCodex.Discover(act.profile.codexId);

            PrimordiaAudio.Instance?.PlayLeviathanDefeated();
            ShockwavePulseEffect.Instance?.SpawnMetamorphosisFlash(wp, PrimordiaPalette.AnomalocarisGold);
            ShockwavePulseEffect.Instance?.SpawnLethalLysisBurst(wp, PrimordiaPalette.MedusaMagenta);
            ShockwavePulseEffect.Instance?.EmitOrganicAreaSpores(wp, 9.5f, PrimordiaPalette.AnomalocarisGold, PrimordiaPalette.S1BioCyan, 75, 4f, 13f);
            PopupRequested?.Invoke(Primordia.Core.LocalizationManager.Format("popup.leviathan_slain", NumberFormatter.Format(totalLoot)), wp + Vector3.up * 2.4f, PrimordiaPalette.AnomalocarisGold);
            ToastRequested?.Invoke(Primordia.Core.LocalizationManager.Get("toast.leviathan_slain"), PrimordiaPalette.AnomalocarisGold);
        }

        public bool CheckLeviathanBodyCollision(int leviathanIdx, Vector3 worldPos, float probeRadius = 0.65f)
        {
            if (leviathanIdx < 0 || leviathanIdx >= _leviathans.Count) return false;
            LeviathanActor act = _leviathans[leviathanIdx];
            if (!act.active || act.profile == null) return false;
            return EvaluateLeviathanBodyHit(act, worldPos, probeRadius, out _);
        }

        private static bool EvaluateLeviathanBodyHit(LeviathanActor act, Vector3 probePos, float probeRadius, out Vector3 closestSource)
        {
            closestSource = act.tf.position;
            if (act.profile == null) return false;

            Vector2 probeXZ = new Vector2(probePos.x, probePos.z);
            float scale = act.profile.baseScale;

            if (act.profile.isColossusQuadruped)
            {
                Vector3 cBody = act.colossusBody != null ? act.colossusBody.position : act.tf.position;
                float cBodyR = scale * 1.15f + probeRadius * 0.45f;
                if (Vector2.Distance(probeXZ, new Vector2(cBody.x, cBody.z)) < cBodyR)
                {
                    closestSource = cBody;
                    return true;
                }
                Vector3 cHead = act.colossusHeadTf != null ? act.colossusHeadTf.position : act.tf.position;
                float cHeadR = scale * 0.72f + probeRadius * 0.45f;
                if (Vector2.Distance(probeXZ, new Vector2(cHead.x, cHead.z)) < cHeadR)
                {
                    closestSource = cHead;
                    return true;
                }
                for (int leg = 0; leg < act.colossusLegs.Length; leg++)
                {
                    Transform legTf = act.colossusLegs[leg];
                    if (legTf == null) continue;
                    float legR = scale * 0.45f + probeRadius * 0.35f;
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
                Vector3 bellPos = act.medusaBell != null ? act.medusaBell.position : act.tf.position;
                float bellR = scale * 0.34f * 0.88f + probeRadius * 0.45f;
                if (Vector2.Distance(probeXZ, new Vector2(bellPos.x, bellPos.z)) < bellR)
                {
                    closestSource = bellPos;
                    return true;
                }

                float[] segRadii = { 0.85f * 0.88f, 0.60f * 0.88f, 0.40f * 0.88f };
                for (int tent = 0; tent < act.medusaTentacles.Length; tent++)
                {
                    Transform[] chain = act.medusaTentacles[tent];
                    if (chain == null) continue;
                    for (int s = 0; s < chain.Length && s < segRadii.Length; s++)
                    {
                        Transform seg = chain[s];
                        if (seg == null) continue;
                        float r = segRadii[s] + probeRadius * 0.40f;
                        if (Vector2.Distance(probeXZ, new Vector2(seg.position.x, seg.position.z)) < r)
                        {
                            closestSource = seg.position;
                            return true;
                        }
                    }
                }
                return false;
            }

            Vector3 headPos = act.headTf != null ? act.headTf.position : act.tf.position;
            float headR = scale * 0.28f * 0.88f + probeRadius * 0.45f;
            if (Vector2.Distance(probeXZ, new Vector2(headPos.x, headPos.z)) < headR)
            {
                closestSource = headPos;
                return true;
            }

            for (int p = 0; p < act.plates.Length; p++)
            {
                Transform pl = act.plates[p];
                if (pl == null) continue;
                float plateR = Mathf.Lerp(scale * 0.23f, scale * 0.11f, p / 7f) * 0.88f + probeRadius * 0.40f;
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

                // Cosecha aerea o sobre el lomo mediante Salto Anfibio [E]
                if (player != null && !player.IsRespawning && player.IsLeaping && playerPos.y >= GroundYAt(playerPos) + 1.25f)
                {
                    Vector3 wPos = tf.position;
                    float distXZ = Vector2.Distance(new Vector2(playerPos.x, playerPos.z), new Vector2(wPos.x, wPos.z));
                    if (distXZ <= 2.75f)
                    {
                        act.colossusTruffleReady[tr] = false;
                        act.colossusTruffleTimers[tr] = 24f;
                        tf.gameObject.SetActive(false);
                        TotalColossalTrufflesCollectedDebug++;

                        EconomyManager eco = EconomyManager.Instance;
                        double reward = eco != null ? eco.CollectResource(3, wPos, true, extraMultiplier: 3.8) : 1200.0;
                        BiologicalCodex.Discover("g_vertical_truffles");
                        PrimordiaAudio.Instance?.PlayColossalTrufflePickup();
                        ShockwavePulseEffect.Instance?.SpawnCollectPop(wPos, PrimordiaPalette.Hex("#FBBF24"));
                        ShockwavePulseEffect.Instance?.EmitOrganicAreaSpores(wPos, 2.4f,
                            PrimordiaPalette.Hex("#FDE047"), PrimordiaPalette.MycelialVein, 26, 2.5f, 7.5f);
                        PopupRequested?.Invoke(Primordia.Core.LocalizationManager.Format("popup.colossal_truffle", NumberFormatter.Format(reward)), wPos + Vector3.up * 1.1f, PrimordiaPalette.Hex("#FDE047"));

                        Vector3 away = playerPos - act.tf.position;
                        away.y = 0f;
                        if (away.sqrMagnitude < 0.01f) away = act.tf.right;
                        player.TriggerAerialBounceAway(away.normalized);

                        if (damageable)
                        {
                            float critDmg = 240f + (eco != null ? eco.LeapDamage * 0.45f : 90f);
                            DamageLeviathan(act, critDmg, wPos, isVortex: false);
                        }
                        break;
                    }
                }
            }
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

            if (act.areaChargeTimer <= 0f && act.areaDischargeTimer <= 0f)
            {
                act.areaCooldown -= dt;
                if (act.areaCooldown <= 0f)
                {
                    act.areaChargeTimer = 1.15f;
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

            if (act.areaChargeTimer > 0f)
            {
                act.areaChargeTimer = Mathf.Max(0f, act.areaChargeTimer - dt);
                float charge01 = 1f - (act.areaChargeTimer / 1.15f);
                if (act.quakeCrackTf != null)
                {
                    if (!act.quakeCrackTf.gameObject.activeSelf) act.quakeCrackTf.gameObject.SetActive(true);
                    act.quakeCrackTf.position = new Vector3(wp.x, groundY + 0.08f, wp.z);
                    act.quakeCrackTf.Rotate(Vector3.up, dt * 18f, Space.World);
                    float crackScale = Mathf.Lerp(3.2f, 7.4f, charge01);
                    act.quakeCrackTf.localScale = Vector3.one * crackScale;
                    if (act.quakeCrackMat != null)
                    {
                        Color kc = Color.Lerp(new Color(0.92f, 0.54f, 0.14f, 0.35f), new Color(1.0f, 0.80f, 0.20f, 0.90f), charge01);
                        act.quakeCrackMat.SetColor("_BaseColor", kc);
                    }
                }

                if (UnityEngine.Random.value < dt * 14f)
                {
                    ShockwavePulseEffect.Instance?.EmitOrganicAreaSpores(
                        new Vector3(wp.x, groundY + 0.18f, wp.z), 4.2f,
                        PrimordiaPalette.Hex("#8B6947"), PrimordiaPalette.AnomalocarisGold, 4, 0.8f, 3.0f);
                }

                if (act.areaChargeTimer <= 0f)
                    TriggerColossusSeismicSlam(act, player, playerPos, playerInSanctuary, rockCount: 8);
            }
            else if (act.areaDischargeTimer > 0f)
            {
                act.areaDischargeTimer = Mathf.Max(0f, act.areaDischargeTimer - dt);
                if (act.quakeCrackTf != null)
                {
                    float u = act.areaDischargeTimer / 0.85f;
                    if (act.quakeCrackMat != null)
                    {
                        Color kc = PrimordiaPalette.AnomalocarisGold;
                        kc.a = Mathf.Clamp01(u * 0.85f);
                        act.quakeCrackMat.SetColor("_BaseColor", kc);
                    }
                    if (act.areaDischargeTimer <= 0f)
                        act.quakeCrackTf.gameObject.SetActive(false);
                }
                if (act.areaDischargeTimer <= 0f)
                    act.areaCooldown = act.isProvokedByPlayer ? UnityEngine.Random.Range(10f, 13f) : UnityEngine.Random.Range(16f, 20f);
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
            if (player != null && !player.IsInvulnerable && !player.IsLeaping && !playerInSanctuary && distToPl <= 7.2f)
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
            double lost = 0.0;
            double recoverable = 0.0;
            if (eco != null)
                lost = eco.ApplyPredatorHitPenalty(HitBiomassRatio, out recoverable);

            Vector3 knock = playerPos - sourcePos;
            knock.y = 0f;
            if (knock.sqrMagnitude < 0.01f) knock = fallbackDir;
            player.TriggerHitInvulnerability(HitInvulnerabilitySeconds, knock.normalized);

            if (recoverable > 0.0)
                ScatterOrbs(playerPos, recoverable, UnityEngine.Random.Range(6, 11));

            TotalHitsTaken++;
            PrimordiaAudio.Instance?.PlayPredatorHit();
            ShockwavePulseEffect.Instance?.SpawnCollectPop(playerPos, PrimordiaPalette.PredatorCrimson);
            PopupRequested?.Invoke($"-{NumberFormatter.Format(lost)}", playerPos + Vector3.up * 1.4f, PrimordiaPalette.PredatorCrimson);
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
                Vector3 spawnPos = new Vector3(center.x, PlaneY + 0.2f, center.z) + dir * 0.6f;
                Vector2 xz = new Vector2(spawnPos.x, spawnPos.z);
                if (xz.magnitude > maxR) { xz = xz.normalized * maxR; spawnPos.x = xz.x; spawnPos.z = xz.y; }
                o.active = true;
                o.homing = false;
                o.value = each;
                o.life = OrbLifetime;
                o.velocity = dir * UnityEngine.Random.Range(6.5f, 9.5f);
                o.go.transform.position = spawnPos;
                o.go.transform.localScale = Vector3.one * (_scaleIndex >= 2 ? 0.42f : 0.34f);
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
                next.y = PlaneY + 0.2f + Mathf.Abs(Mathf.Sin(Time.time * 5f + i)) * 0.18f;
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
                    PopupRequested?.Invoke($"+{NumberFormatter.Format(o.value)}", tf.position + Vector3.up * 0.9f, PrimordiaPalette.AnomalocarisGold);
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

        private void DevourPredator(RegularPredator p)
        {
            EconomyManager eco = EconomyManager.Instance;
            double reward = 0.0;
            if (eco != null)
            {
                double baseReward = eco.BaseNodeYield * eco.NodeYieldMultiplier * eco.MetabolicFlowMultiplier;
                double mult = _scaleIndex >= 2 ? 60.0 : 45.0;
                reward = eco.GrantPredatorHuntBonus(baseReward * mult, 0.35f);
            }

            TotalDevoured++;
            Vector3 pos = p.tf.position;
            p.state = PredState.Dead;
            p.timer = RespawnSeconds;
            p.vulnerableTimer = 0f;
            p.warnLine.gameObject.SetActive(false);
            p.root.SetActive(false);

            BiologicalCodex.Discover(GetCodexId(p.species));
            PrimordiaAudio.Instance?.PlayPredatorDevour();
            ShockwavePulseEffect.Instance?.SpawnMetamorphosisFlash(pos, PrimordiaPalette.PredatorVulnerable);
            PlayerOrganismController.Instance?.NotifyNodeAbsorbed(3);
            PopupRequested?.Invoke(Primordia.Core.LocalizationManager.Format("popup.devoured", NumberFormatter.Format(reward)), pos + Vector3.up * 1.6f, PrimordiaPalette.PredatorVulnerable);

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
        }
    }
}
