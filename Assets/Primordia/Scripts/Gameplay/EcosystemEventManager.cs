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
    public enum EcosystemEventType
    {
        None = 0,
        NutrientCyst = 1,
        SporeCurrent = 2,
        DetritusFall = 3
    }

    public struct ActiveEventSlotInfo
    {
        public EcosystemEventType Type;
        public Vector3 WorldPos;
        public string ShortLabel;
        public string BannerText;
        public Color AccentColor;
        public float Progress01;
        public int Order;
    }

    /// <summary>
    /// Orquesta los micro-eventos organicos (Quiste/Nodulo, Corriente de Esporas y Caida de Detrito),
    /// eventos dobles simultaneos (~25% de probabilidad en sectores separados >= 22m),
    /// el Nucleo Mutagenico contra Leviatanes y la Enzima Catalitica aleatoria (x2/x3/x4 por 60s).
    /// </summary>
    public class EcosystemEventManager : MonoBehaviour
    {
        public static EcosystemEventManager Instance { get; private set; }

        private const float CystDrainDuration = 3.5f;
        private const float SporeCurrentDuration = 18.0f;
        private const float DetritusDropDuration = 1.2f;
        private const float DetritusActiveDuration = 22.0f;
        private const float DetritusWaveInterval = 2.4f;
        private const float DualEventProbability = 0.25f;
        private const float DualEventMinSeparation = 22.0f;
        private const float Era3EventRecycleDistance = 105.0f;

        private const float MutagenicRollInterval = 30.0f;
        private static readonly float[] MutagenicProbs = { 0.10f, 0.20f, 0.40f, 0.80f };

        private const float CatalyticRollInterval = 42.0f;
        private static readonly float[] CatalyticProbs = { 0.35f, 0.65f, 1.0f };

        [SerializeField] private Mesh cystMesh;
        [SerializeField] private Mesh drainRingMesh;
        [SerializeField] private Material cystMaterial;
        [SerializeField] private Material drainRingMaterial;
        [SerializeField] private Material sporeParticleMaterial;
        [SerializeField] private Mesh rnaHelixMesh;
        [SerializeField] private Mesh crystalMesh;
        [SerializeField] private Mesh bacillusMesh;
        [SerializeField] private Mesh sphereMesh;
        [SerializeField] private Mesh mutagenicOctaMesh;
        [SerializeField] private Mesh energyRingMesh;
        [SerializeField] private Mesh verticalHelixMesh;
        [SerializeField] private Mesh multiLobedCystMesh;
        [SerializeField] private Mesh detritusChunkMesh;

        private readonly List<Vector3> _leviathanPosBuffer = new List<Vector3>(4);
        private readonly List<ActiveEventSlotInfo> _internalSlotCache = new List<ActiveEventSlotInfo>(3);

        [SerializeField] private float minSecondsBetweenEvents = 30.0f;
        private int _eventOrderCounter;
        private float _nextEventCooldown;
        private float _globalEventCooldownRemaining;

        public float MinSecondsBetweenEvents => minSecondsBetweenEvents;
        public float GlobalEventCooldownRemaining => _globalEventCooldownRemaining;
        public bool IsGlobalEventCooldownActive => _globalEventCooldownRemaining > 0.01f;
        public void AdvanceGlobalEventCooldownForQA(float seconds) =>
            _globalEventCooldownRemaining = Mathf.Max(0f, _globalEventCooldownRemaining - Mathf.Max(0f, seconds));

        // 1) Quiste Nutritivo / Nodulo Algal
        private GameObject _cystGo;
        private GameObject _cystLegacyVisualGo;
        private Transform _cystE3VisualRoot;
        private Renderer[] _cystE3Renderers = Array.Empty<Renderer>();
        private ParticleSystem _cystE3Ps;
        private ParticleSystem.EmissionModule _cystE3PsEm;
        private MeshRenderer _cystMr;
        private readonly List<MeshRenderer> _cystPoreMrs = new List<MeshRenderer>(4);
        private Transform _drainRingTf;
        private MeshRenderer _drainRingMr;
        private MaterialPropertyBlock _cystMpb;
        private MaterialPropertyBlock _ringMpb;
        private MaterialPropertyBlock _cystE3Mpb;
        private bool _cystActive;
        private bool _cystIsEra3;
        private float _cystEmergeTimer;
        private float _cystConsumeTimer;
        private bool _cystConsumeBurst;
        private int _cystOrder;
        private Vector3 _cystPos;
        private float _cystDrainTimer;
        private float _cystRemainingLife;
        private float _drainAudioTimer;

        // 2) Corriente de Esporas
        private bool _sporeActive;
        private int _sporeOrder;
        private Vector3 _streamStart;
        private Vector3 _streamEnd;
        private Vector3 _streamControl;
        private float _streamElapsed;
        private float _streamSpawnTimer;
        private readonly LineRenderer[] _streamRibbons = new LineRenderer[3];
        private Material _streamRibbonMat;
        private Transform _sporeSpotlightAnchor;

        public bool AutoSpawnsPaused { get; private set; }

        // 3) Caida de Detrito / Sedimento Rico
        private GameObject _detritusRoot;
        private GameObject _detritusLegacyVisualGo;
        private Transform _detritusE3VisualRoot;
        private Transform _detritusE3RockTf;
        private Vector3 _detritusE3RockBaseScale = Vector3.one;
        private Renderer[] _detritusE3RockRenderers = Array.Empty<Renderer>();
        private Renderer[] _detritusE3SproutRenderers = Array.Empty<Renderer>();
        private readonly Transform[] _detritusE3Sprouts = new Transform[5];
        private readonly float[] _detritusE3SproutBaseScales = new float[5];
        private ParticleSystem _detritusE3Ps;
        private ParticleSystem.EmissionModule _detritusE3PsEm;
        private MaterialPropertyBlock _detritusE3RockMpb;
        private MaterialPropertyBlock _detritusE3SproutMpb;
        private bool _detritusIsEra3;
        private float _detritusEmergeTimer;
        private float _detritusConsumeTimer;
        private Transform _detritusMassTf;
        private Transform _detritusShadowTf;
        private MeshRenderer _detritusShadowMr;
        private readonly List<MeshRenderer> _detritusPieceMrs = new List<MeshRenderer>(6);
        private MaterialPropertyBlock _detritusMassMpb;
        private MaterialPropertyBlock _detritusShadowMpb;
        private ParticleSystem _detritusDustPs;
        private bool _detritusActive;
        private int _detritusOrder;
        private Vector3 _detritusPos;
        private float _detritusFallingTimer;
        private float _detritusRemaining;
        private float _detritusWaveTimer;
        private bool _detritusDiscoveredThisSpawn;

        public bool IsDetritusEra3PbrActiveDebug =>
            _detritusActive && _detritusIsEra3 && _detritusE3VisualRoot != null && _detritusE3VisualRoot.gameObject.activeInHierarchy;

        // Nucleo Mutagenico / Reliquia Micorrizica (carrera vs Leviatanes cada 30s: 10% -> 20% -> 40% -> 80%)
        private GameObject _mutagenicGo;
        private GameObject _mutagenicLegacyVisualGo;
        private Transform _mutagenicE3VisualRoot;
        private Renderer[] _mutagenicE3Renderers = Array.Empty<Renderer>();
        private readonly Transform[] _mutagenicE3Roots = new Transform[5];
        private ParticleSystem _mutagenicE3Ps;
        private MeshRenderer _mutagenicMr;
        private Transform _mutagenicRingATf;
        private Transform _mutagenicRingBTf;
        private MeshRenderer _mutagenicRingAMr;
        private MeshRenderer _mutagenicRingBMr;
        private Transform _mutagenicAuraTf;
        private MeshRenderer _mutagenicAuraMr;
        private ParticleSystem _mutagenicSporesPs;
        private MaterialPropertyBlock _mutagenicMpb;
        private MaterialPropertyBlock _mutagenicAuraMpb;
        private MaterialPropertyBlock _mutagenicE3Mpb;
        private Material _mutagenicSporeMat;
        private Material _e3RootMat;
        private Material _e3SoftParticleMat;
        private Material _e3RelicSharedMat;
        private Material _e3AmberSharedMat;
        private bool _mutagenicActive;
        private bool _mutagenicIsEra3;
        private float _mutagenicEmergeTimer;
        private float _mutagenicConsumeTimer;
        private Vector3 _mutagenicPos;
        private Vector3 _mutagenicConsumeTargetPos;
        private float _mutagenicRollTimer = MutagenicRollInterval;
        private int _mutagenicStepIndex;

        // Enzima Catalitica / Savia Ambar (x2 / x3 / x4 por 60s)
        private GameObject _catalyticGo;
        private GameObject _catalyticLegacyVisualGo;
        private Transform _catalyticE3VisualRoot;
        private Renderer[] _catalyticE3Renderers = Array.Empty<Renderer>();
        private readonly Transform[] _catalyticE3Roots = new Transform[4];
        private ParticleSystem _catalyticE3Ps;
        private ParticleSystem.EmissionModule _catalyticE3PsEm;
        private Transform _catalyticCoreTf;
        private Transform _catalyticAuraTf;
        private MeshRenderer _catalyticAuraMr;
        private readonly List<MeshRenderer> _catalyticRenderers = new List<MeshRenderer>(3);
        private ParticleSystem _catalyticPs;
        private MaterialPropertyBlock _catalyticMpb;
        private MaterialPropertyBlock _catalyticAuraMpb;
        private MaterialPropertyBlock _catalyticE3Mpb;
        private bool _catalyticActive;
        private bool _catalyticIsEra3;
        private float _catalyticEmergeTimer;
        private float _catalyticConsumeTimer;
        private Vector3 _catalyticPos;
        private float _catalyticRollTimer = CatalyticRollInterval;
        private float _catalyticCooldownAfterBuff;
        private int _catalyticStepIndex;

        public int ActiveEventCount => (_cystActive ? 1 : 0) + (_sporeActive ? 1 : 0) + (_detritusActive ? 1 : 0);
        public bool HasActiveEvent => ActiveEventCount > 0;
        public bool IsDualEventActive => ActiveEventCount >= 2;
        public bool HasActiveDetritusFall => _detritusActive && _detritusFallingTimer <= 0f;
        public Vector3 DetritusFallWorldPos => _detritusPos;
        public bool HasActiveCatalyticEnzyme => _catalyticActive;
        public Vector3 CatalyticEnzymeWorldPos => _catalyticPos;

        public EcosystemEventType ActiveEventType
        {
            get
            {
                GetActiveEventSlots(_internalSlotCache);
                return _internalSlotCache.Count > 0 ? _internalSlotCache[0].Type : EcosystemEventType.None;
            }
        }

        public bool HasActiveMutagenicNucleus => _mutagenicActive;
        public Vector3 MutagenicNucleusWorldPos => _mutagenicPos;
        public int MutagenicStepIndex => _mutagenicStepIndex;
        public float CurrentMutagenicProbability => MutagenicProbs[Mathf.Clamp(_mutagenicStepIndex, 0, MutagenicProbs.Length - 1)];
        public string MutagenicBannerText
        {
            get
            {
                int scale = ScaleSpaceManager.Instance != null ? ScaleSpaceManager.Instance.ActiveScaleIndex : 1;
                return Primordia.Core.LocalizationManager.Get(scale >= 3 ? "event.mutagenic_e3.banner" : "event.mutagenic_banner");
            }
        }

        public static bool IsEventAllowedInScale(EcosystemEventType t, int scaleIndex)
        {
            if (scaleIndex >= 3 && t == EcosystemEventType.SporeCurrent)
                return false;
            return t != EcosystemEventType.None;
        }

        public event Action<EcosystemEventType> EventStarted;
        public event Action DualEventStarted;
        public event Action<string, string, Color> MutagenicBannerRequested;
        public event Action<int, Vector3> CatalyticEnzymePickedUp;

        public static string GetDiscoveryIdForEvent(EcosystemEventType type) => type switch
        {
            EcosystemEventType.NutrientCyst => "Event_NutrientCyst",
            EcosystemEventType.SporeCurrent => "Event_SporeCurrent",
            EcosystemEventType.DetritusFall => "Event_DetritusFall",
            _ => null
        };

        public void SetAutoSpawnsPaused(bool paused, bool clearActive = false)
        {
            AutoSpawnsPaused = paused;
            if (clearActive)
                ResetForScale();
        }

        public void GetActiveEventSlots(List<ActiveEventSlotInfo> buffer)
        {
            buffer.Clear();
            int scale = ScaleSpaceManager.Instance != null ? ScaleSpaceManager.Instance.ActiveScaleIndex : 1;

            if (_cystActive)
            {
                string nameKey = scale >= 3 ? "event.cyst_e3.name" : (scale == 2 ? "event.cyst_e2.name" : "event.cyst_e1.name");
                string shortKey = scale >= 3 ? "event.cyst_e3.short" : (scale == 2 ? "event.cyst_e2.short" : "event.cyst_e1.short");
                string name = Primordia.Core.LocalizationManager.Get(nameKey);
                float prog = Mathf.Clamp01(_cystDrainTimer / CystDrainDuration);
                int pct = Mathf.RoundToInt(prog * 100f);
                buffer.Add(new ActiveEventSlotInfo
                {
                    Type = EcosystemEventType.NutrientCyst,
                    WorldPos = _cystPos,
                    ShortLabel = Primordia.Core.LocalizationManager.Get(shortKey),
                    BannerText = pct > 0
                        ? Primordia.Core.LocalizationManager.Format("event.cyst_draining", name, pct)
                        : Primordia.Core.LocalizationManager.Format("event.cyst_approach", name),
                    AccentColor = PrimordiaPalette.Hex("#FFD166"),
                    Progress01 = prog,
                    Order = _cystOrder
                });
            }

            if (_sporeActive && scale < 3)
            {
                float u = Mathf.Clamp01(_streamElapsed / SporeCurrentDuration);
                Vector3 pos = EvaluateQuadratic(_streamStart, _streamControl, _streamEnd, u);
                int sec = Mathf.CeilToInt(Mathf.Max(0f, SporeCurrentDuration - _streamElapsed));
                buffer.Add(new ActiveEventSlotInfo
                {
                    Type = EcosystemEventType.SporeCurrent,
                    WorldPos = pos,
                    ShortLabel = Primordia.Core.LocalizationManager.Get(scale >= 3 ? "event.current_e3.short" : "event.current_other.short"),
                    BannerText = Primordia.Core.LocalizationManager.Format(scale >= 3 ? "event.current_e3.banner" : "event.current_other.banner", sec),
                    AccentColor = PrimordiaPalette.UiAccentCyan,
                    Progress01 = 1f - u,
                    Order = _sporeOrder
                });
            }

            if (_detritusActive)
            {
                string detNameKey = scale >= 3 ? "event.detritus_e3.name" : (scale == 2 ? "event.detritus_e2.name" : "event.detritus_e1.name");
                string detShortKey = scale >= 3 ? "event.detritus_e3.short" : (scale == 2 ? "event.detritus_e2.short" : "event.detritus_e1.short");
                string detName = Primordia.Core.LocalizationManager.Get(detNameKey);
                string shortLbl = Primordia.Core.LocalizationManager.Get(detShortKey);
                string text;
                float prog;
                if (_detritusFallingTimer > 0f)
                {
                    text = Primordia.Core.LocalizationManager.Format("event.detritus_falling", detName);
                    prog = 1f;
                }
                else
                {
                    int sec = Mathf.CeilToInt(Mathf.Max(0f, _detritusRemaining));
                    text = Primordia.Core.LocalizationManager.Format("event.detritus_active", detName, sec);
                    prog = Mathf.Clamp01(_detritusRemaining / DetritusActiveDuration);
                }

                buffer.Add(new ActiveEventSlotInfo
                {
                    Type = EcosystemEventType.DetritusFall,
                    WorldPos = _detritusPos,
                    ShortLabel = shortLbl,
                    BannerText = text,
                    AccentColor = PrimordiaPalette.Hex("#F59E0B"),
                    Progress01 = prog,
                    Order = _detritusOrder
                });
            }

            if (buffer.Count > 1)
                buffer.Sort((a, b) => a.Order.CompareTo(b.Order));
        }

        public string ActiveEventShortCompassLabel
        {
            get
            {
                GetActiveEventSlots(_internalSlotCache);
                return _internalSlotCache.Count > 0 ? _internalSlotCache[0].ShortLabel : string.Empty;
            }
        }

        public Vector3 ActiveEventWorldPos
        {
            get
            {
                GetActiveEventSlots(_internalSlotCache);
                return _internalSlotCache.Count > 0 ? _internalSlotCache[0].WorldPos : Vector3.zero;
            }
        }

        public float ActiveEventProgress
        {
            get
            {
                GetActiveEventSlots(_internalSlotCache);
                return _internalSlotCache.Count > 0 ? _internalSlotCache[0].Progress01 : 0f;
            }
        }

        public string ActiveEventBannerText
        {
            get
            {
                GetActiveEventSlots(_internalSlotCache);
                if (_internalSlotCache.Count == 0) return string.Empty;
                if (_internalSlotCache.Count == 1) return _internalSlotCache[0].BannerText;
                return Primordia.Core.LocalizationManager.Format("event.double_banner", _internalSlotCache[0].ShortLabel, _internalSlotCache[1].ShortLabel);
            }
        }

        private void Awake()
        {
            Instance = this;
            _cystMpb = new MaterialPropertyBlock();
            _ringMpb = new MaterialPropertyBlock();
            _detritusMassMpb = new MaterialPropertyBlock();
            _detritusShadowMpb = new MaterialPropertyBlock();
            _detritusE3RockMpb = new MaterialPropertyBlock();
            _detritusE3SproutMpb = new MaterialPropertyBlock();
            _mutagenicMpb = new MaterialPropertyBlock();
            _mutagenicAuraMpb = new MaterialPropertyBlock();
            _mutagenicE3Mpb = new MaterialPropertyBlock();
            _catalyticMpb = new MaterialPropertyBlock();
            _catalyticAuraMpb = new MaterialPropertyBlock();
            _catalyticE3Mpb = new MaterialPropertyBlock();
            _cystE3Mpb = new MaterialPropertyBlock();
            _nextEventCooldown = UnityEngine.Random.Range(32f, 44f);
            _globalEventCooldownRemaining = 0f;
            _mutagenicRollTimer = MutagenicRollInterval;
            _catalyticRollTimer = CatalyticRollInterval;
        }

        private void OnDestroy()
        {
            if (_e3RootMat != null) Destroy(_e3RootMat);
            if (_e3SoftParticleMat != null)
            {
                Texture t = _e3SoftParticleMat.GetTexture("_BaseMap");
                if (t != null) Destroy(t);
                Destroy(_e3SoftParticleMat);
            }
            if (_streamRibbonMat != null) Destroy(_streamRibbonMat);
            if (_mutagenicSporeMat != null && _mutagenicSporeMat != sporeParticleMaterial)
            {
                Texture t = _mutagenicSporeMat.GetTexture("_BaseMap");
                if (t != null) Destroy(t);
                Destroy(_mutagenicSporeMat);
            }
            if (_e3RelicSharedMat != null) Destroy(_e3RelicSharedMat);
            if (_e3AmberSharedMat != null) Destroy(_e3AmberSharedMat);
            if (Instance == this)
                Instance = null;
        }

        public void InitializeAssets(
            Mesh cystM,
            Mesh ringM,
            Material cystMat,
            Material ringMat,
            Material sporeMat = null,
            Mesh rnaM = null,
            Mesh crysM = null,
            Mesh bacM = null,
            Mesh sphereM = null,
            Mesh mutagenicOctaM = null,
            Mesh energyRingM = null,
            Mesh doubleHelixM = null,
            Mesh multiLobedCystM = null,
            Mesh detritusChunkM = null)
        {
            cystMesh = cystM;
            drainRingMesh = ringM;
            cystMaterial = cystMat;
            drainRingMaterial = ringMat;
            if (sporeMat != null) sporeParticleMaterial = sporeMat;
            if (rnaM != null) rnaHelixMesh = rnaM;
            if (crysM != null) crystalMesh = crysM;
            if (bacM != null) bacillusMesh = bacM;
            if (sphereM != null) sphereMesh = sphereM;
            if (mutagenicOctaM != null) mutagenicOctaMesh = mutagenicOctaM;
            if (energyRingM != null) energyRingMesh = energyRingM;
            if (doubleHelixM != null) verticalHelixMesh = doubleHelixM;
            if (multiLobedCystM != null) multiLobedCystMesh = multiLobedCystM;
            if (detritusChunkM != null) detritusChunkMesh = detritusChunkM;
            EnsureVisuals();
        }

        private void EnsureVisuals()
        {
            if (cystMesh == null) cystMesh = ProceduralMeshFactory.CreateCystSphereMesh(1.45f);
            if (drainRingMesh == null) drainRingMesh = ProceduralMeshFactory.CreateDiscMesh(1.0f, 48);
            if (rnaHelixMesh == null) rnaHelixMesh = ProceduralMeshFactory.CreateRnaHelixRibbonMesh(0.66f, 0.18f);
            if (crystalMesh == null) crystalMesh = ProceduralMeshFactory.CreateResourceCrystalMesh();
            if (bacillusMesh == null) bacillusMesh = ProceduralMeshFactory.CreateBacillusBodyMesh(0.20f, 0.34f, 12, 14);
            if (mutagenicOctaMesh == null) mutagenicOctaMesh = ProceduralMeshFactory.CreateMutagenicOctahedronMesh(0.78f, 1.38f);
            if (energyRingMesh == null) energyRingMesh = ProceduralMeshFactory.CreateEnergyTorusRingMesh(1.05f, 0.055f, 40, 10);
            if (verticalHelixMesh == null) verticalHelixMesh = ProceduralMeshFactory.CreateVerticalDoubleHelixMesh(1.85f, 0.36f, 0.056f, 2.0f, 36, 7);
            if (multiLobedCystMesh == null) multiLobedCystMesh = ProceduralMeshFactory.CreateMultiLobedCystMesh(1.05f);
            if (detritusChunkMesh == null) detritusChunkMesh = ProceduralMeshFactory.CreateJaggedDetritusChunkMesh(0.85f);
            if (sphereMesh == null)
            {
                var tmp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                sphereMesh = tmp.GetComponent<MeshFilter>().sharedMesh;
                DestroyImmediate(tmp);
            }
            if (cystMaterial == null) cystMaterial = new Material(Shader.Find("Primordia/MicrobeOrganism"));
            if (drainRingMaterial == null) drainRingMaterial = new Material(Shader.Find("Primordia/OrganicAura"));

            EnsureSporeMaterial();
            Era3AssetRegistry era3Reg = Era3AssetRegistry.Load();

            if (_e3RootMat == null)
            {
                Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Primordia/SolidPBR");
                if (lit != null)
                {
                    _e3RootMat = new Material(lit);
                    _e3RootMat.enableInstancing = true;
                    _e3RootMat.SetColor("_BaseColor", new Color(0.11f, 0.085f, 0.068f, 1f));
                    _e3RootMat.SetFloat("_Smoothness", 0.22f);
                }
            }

            if (_e3SoftParticleMat == null)
            {
                Shader spShader = Shader.Find("Primordia/SoftParticle");
                if (spShader != null)
                {
                    _e3SoftParticleMat = new Material(spShader);
                    _e3SoftParticleMat.SetTexture("_BaseMap", ProceduralTextureFactory.CreateSoftGlowCircleTexture(128));
                    _e3SoftParticleMat.SetColor("_BaseColor", Color.white);
                    _e3SoftParticleMat.SetFloat("_HdrScale", 0.78f);
                    _e3SoftParticleMat.SetFloat("_MaxHdr", 1.05f);
                }
            }

            if (_cystGo == null)
            {
                _cystGo = new GameObject("ActiveNutrientCyst");
                _cystGo.transform.SetParent(transform, false);

                _cystLegacyVisualGo = new GameObject("CystLegacyVisual");
                _cystLegacyVisualGo.transform.SetParent(_cystGo.transform, false);
                var cystBodyGo = new GameObject("CystBody");
                cystBodyGo.transform.SetParent(_cystLegacyVisualGo.transform, false);
                cystBodyGo.AddComponent<MeshFilter>().sharedMesh = multiLobedCystMesh;
                _cystMr = cystBodyGo.AddComponent<MeshRenderer>();
                _cystMr.sharedMaterial = cystMaterial;
                _cystMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

                _cystPoreMrs.Clear();
                Vector3[] poreOffsets =
                {
                    new Vector3(0.58f, 0.32f, 0.24f),
                    new Vector3(-0.56f, 0.28f, 0.28f),
                    new Vector3(0.18f, 0.42f, -0.52f),
                    new Vector3(-0.32f, -0.02f, -0.56f)
                };
                for (int p = 0; p < poreOffsets.Length; p++)
                {
                    var pore = new GameObject($"CystPoreBud_{p}");
                    pore.transform.SetParent(_cystLegacyVisualGo.transform, false);
                    pore.transform.localPosition = poreOffsets[p];
                    pore.transform.localRotation = Quaternion.LookRotation(poreOffsets[p].normalized, Vector3.up);
                    pore.transform.localScale = new Vector3(0.24f, 0.24f, 0.38f);
                    pore.AddComponent<MeshFilter>().sharedMesh = bacillusMesh;
                    var pmr = pore.AddComponent<MeshRenderer>();
                    pmr.sharedMaterial = cystMaterial;
                    pmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    _cystPoreMrs.Add(pmr);
                }

                var ringGo = new GameObject("CystDrainAura");
                ringGo.transform.SetParent(_cystGo.transform, false);
                ringGo.transform.localPosition = new Vector3(0f, -0.45f, 0f);
                ringGo.AddComponent<MeshFilter>().sharedMesh = drainRingMesh;
                _drainRingMr = ringGo.AddComponent<MeshRenderer>();
                _drainRingMr.sharedMaterial = drainRingMaterial;
                _drainRingMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _drainRingTf = ringGo.transform;

                if (era3Reg != null && era3Reg.propSporePod != null)
                {
                    var podGo = Instantiate(era3Reg.propSporePod, _cystGo.transform);
                    podGo.name = "Era3_SporePod_VisualRoot";
                    StripAllColliders(podGo);
                    ConfigureEventVisualRenderers(podGo, cloneSharedEmissiveMat: false, ref _cystE3Renderers, ref _e3AmberSharedMat);
                    _cystE3Ps = BuildEventSoftParticles(
                        _cystGo.transform,
                        "Era3SporePodSpores",
                        new Vector3(0f, 1.85f, 0f),
                        maxParticles: 22,
                        rateOverTime: 8f,
                        startLifetime: 1.35f,
                        startSpeed: 0.75f,
                        startSize: 0.42f,
                        emitRadius: 0.42f,
                        riseSpeed: 0.95f,
                        new Color(0.18f, 0.88f, 0.76f, 0.65f),
                        new Color(0.08f, 0.52f, 0.58f, 0.48f));
                    _cystE3PsEm = _cystE3Ps.emission;
                    podGo.SetActive(false);
                    _cystE3VisualRoot = podGo.transform;
                }

                _cystGo.SetActive(false);
            }

            if (_streamRibbons[0] == null)
            {
                if (_streamRibbonMat == null)
                {
                    Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
                    if (unlit != null)
                    {
                        _streamRibbonMat = new Material(unlit);
                        _streamRibbonMat.SetColor("_BaseColor", new Color(0.20f, 0.94f, 0.88f, 0.48f));
                        _streamRibbonMat.SetFloat("_Surface", 1f);
                        _streamRibbonMat.SetOverrideTag("RenderType", "Transparent");
                        _streamRibbonMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                        _streamRibbonMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                        _streamRibbonMat.SetInt("_ZWrite", 0);
                        _streamRibbonMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                        _streamRibbonMat.renderQueue = 3012;
                    }
                }
                for (int r = 0; r < _streamRibbons.Length; r++)
                {
                    var rbGo = new GameObject($"SporeCurrentRibbon_{r}");
                    rbGo.transform.SetParent(transform, false);
                    var lr = rbGo.AddComponent<LineRenderer>();
                    lr.useWorldSpace = true;
                    lr.positionCount = 24;
                    lr.startWidth = 0.05f;
                    lr.endWidth = 0.16f;
                    lr.numCapVertices = 4;
                    lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    lr.receiveShadows = false;
                    if (_streamRibbonMat != null) lr.sharedMaterial = _streamRibbonMat;
                    rbGo.SetActive(false);
                    _streamRibbons[r] = lr;
                }
            }

            if (_sporeSpotlightAnchor == null)
            {
                var sa = new GameObject("SporeCurrentSpotlightAnchor");
                sa.transform.SetParent(transform, false);
                sa.SetActive(false);
                _sporeSpotlightAnchor = sa.transform;
            }

            if (_detritusRoot == null)
            {
                _detritusRoot = new GameObject("ActiveDetritusFall");
                _detritusRoot.transform.SetParent(transform, false);

                _detritusLegacyVisualGo = new GameObject("DetritusLegacyVisual");
                _detritusLegacyVisualGo.transform.SetParent(_detritusRoot.transform, false);

                var shGo = new GameObject("DetritusGroundShadow");
                shGo.transform.SetParent(_detritusLegacyVisualGo.transform, false);
                shGo.transform.localPosition = new Vector3(0f, 0.03f, 0f);
                shGo.AddComponent<MeshFilter>().sharedMesh = drainRingMesh;
                _detritusShadowMr = shGo.AddComponent<MeshRenderer>();
                _detritusShadowMr.sharedMaterial = drainRingMaterial;
                _detritusShadowMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _detritusShadowTf = shGo.transform;

                var massGo = new GameObject("DetritusMass");
                massGo.transform.SetParent(_detritusLegacyVisualGo.transform, false);
                _detritusMassTf = massGo.transform;
                _detritusPieceMrs.Clear();

                AddDetritusPiece("JaggedCore", detritusChunkMesh, Vector3.zero, new Vector3(12f, 22f, -8f), Vector3.one * 1.18f);
                AddDetritusPiece("FiberA", bacillusMesh, new Vector3(0.76f, -0.06f, 0.30f), new Vector3(26f, 48f, 18f), Vector3.one * 1.55f);
                AddDetritusPiece("FiberB", bacillusMesh, new Vector3(-0.74f, -0.14f, -0.34f), new Vector3(-22f, 132f, 36f), Vector3.one * 1.45f);
                AddDetritusPiece("FiberC", bacillusMesh, new Vector3(0.20f, 0.18f, -0.80f), new Vector3(38f, -65f, 14f), Vector3.one * 1.32f);
                AddDetritusPiece("RichAmberChip", detritusChunkMesh, new Vector3(-0.42f, 0.36f, 0.44f), new Vector3(-34f, 95f, 24f), Vector3.one * 0.56f);

                _detritusDustPs = BuildGlowTrailParticles(
                    _detritusLegacyVisualGo.transform,
                    "DetritusSedimentDust",
                    PrimordiaPalette.Hex("#D97706"),
                    PrimordiaPalette.Hex("#5EEAD4"));
                var dustMain = _detritusDustPs.main;
                dustMain.startSize = 0.28f;
                dustMain.startSpeed = 0.75f;
                var dustShape = _detritusDustPs.shape;
                dustShape.radius = 1.65f;

                GameObject barkPrefab = era3Reg != null
                    ? (era3Reg.propMossyLog != null ? era3Reg.propMossyLog : era3Reg.propStratifiedRock)
                    : null;
                if (barkPrefab != null)
                {
                    var e3Container = new GameObject("Era3_DetritusCorteza_Container");
                    e3Container.transform.SetParent(_detritusRoot.transform, false);

                    var logGo = Instantiate(barkPrefab, e3Container.transform);
                    logGo.name = "Era3_CortezaLog_VisualRoot";
                    StripAllColliders(logGo);
                    logGo.transform.localPosition = Vector3.zero;
                    logGo.transform.localRotation = Quaternion.Euler(0f, 28f, 0f);
                    logGo.transform.localScale = Vector3.one;

                    // Medir bounds reales de Prop_E3_MossyLog_01 en escala 1 para apoyar corteza/tronco musgoso naturalmente
                    Bounds logUnitB = new Bounds(Vector3.up * 0.35f, new Vector3(1f, 0.45f, 0.45f));
                    Renderer[] logProbe = logGo.GetComponentsInChildren<Renderer>(true);
                    bool hasLogB = false;
                    for (int rb = 0; rb < logProbe.Length; rb++)
                    {
                        if (logProbe[rb] == null) continue;
                        if (!hasLogB) { logUnitB = logProbe[rb].bounds; hasLogB = true; }
                        else logUnitB.Encapsulate(logProbe[rb].bounds);
                    }
                    bool longAlongX = logUnitB.size.x >= logUnitB.size.z;
                    float unitFoot = Mathf.Max(0.2f, Mathf.Max(logUnitB.size.x, logUnitB.size.z));
                    float unitHeight = Mathf.Max(0.2f, logUnitB.size.y);
                    float targetLogScale = Mathf.Clamp(Mathf.Max(4.4f / unitFoot, 1.35f / unitHeight), 1.6f, 5.8f);
                    _detritusE3RockBaseScale = Vector3.one * targetLogScale;
                    logGo.transform.localScale = _detritusE3RockBaseScale;
                    logGo.transform.localPosition = new Vector3(0f, -0.04f, 0f);
                    _detritusE3RockTf = logGo.transform;

                    float logTopY = Mathf.Clamp(unitHeight * targetLogScale * 0.84f, 0.72f, 1.85f);
                    float logHalfLen = Mathf.Clamp(unitFoot * targetLogScale * 0.34f, 0.85f, 1.75f);
                    Vector3 logAxis = Quaternion.Euler(0f, 28f, 0f) * (longAlongX ? Vector3.right : Vector3.forward);
                    Vector3 logSide = Quaternion.Euler(0f, 28f, 0f) * (longAlongX ? Vector3.forward : Vector3.right);

                    Material dummyBarkMat = null;
                    ConfigureEventVisualRenderers(logGo, cloneSharedEmissiveMat: false, ref _detritusE3RockRenderers, ref dummyBarkMat, receiveShadows: true);

                    var sproutRendererList = new List<Renderer>(8);
                    // 5 brotes exclusivamente de Esporas y Gotas de Ambar a lo largo del lomo superior de la corteza (sin rocas ni trufas)
                    Vector3[] sproutOffsets =
                    {
                        logAxis * (-logHalfLen * 0.62f) + logSide *  0.10f + Vector3.up * (logTopY * 0.76f),
                        logAxis * (-logHalfLen * 0.24f) + logSide * -0.14f + Vector3.up * (logTopY * 0.88f),
                        logAxis * ( logHalfLen * 0.08f) + logSide *  0.08f + Vector3.up * (logTopY * 0.94f),
                        logAxis * ( logHalfLen * 0.38f) + logSide * -0.10f + Vector3.up * (logTopY * 0.84f),
                        logAxis * ( logHalfLen * 0.68f) + logSide *  0.06f + Vector3.up * (logTopY * 0.72f)
                    };
                    for (int s = 0; s < _detritusE3Sprouts.Length; s++)
                    {
                        bool useAmber = (s == 1 || s == 3) && era3Reg.pickupAmberDrop != null;
                        GameObject src = useAmber
                            ? era3Reg.pickupAmberDrop
                            : (era3Reg.pickupSporeCluster != null ? era3Reg.pickupSporeCluster : era3Reg.pickupAmberDrop);
                        if (src == null) continue;

                        GameObject spInst = Instantiate(src, e3Container.transform);
                        spInst.name = $"Era3_CortezaSprout_{s}";
                        StripAllColliders(spInst);
                        spInst.transform.localPosition = sproutOffsets[s];
                        spInst.transform.localRotation = Quaternion.Euler(
                            (s % 2 == 0 ? 8f : -7f),
                            s * 72f + 18f,
                            (s % 3 == 0 ? -6f : 7f));
                        float baseS = useAmber ? 0.56f : 0.68f;
                        _detritusE3SproutBaseScales[s] = baseS;
                        spInst.transform.localScale = Vector3.one * baseS;
                        _detritusE3Sprouts[s] = spInst.transform;

                        Renderer[] spRends = spInst.GetComponentsInChildren<Renderer>(true);
                        for (int sr = 0; sr < spRends.Length; sr++)
                        {
                            if (spRends[sr] == null) continue;
                            spRends[sr].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                            spRends[sr].receiveShadows = false;
                            sproutRendererList.Add(spRends[sr]);
                        }
                    }
                    _detritusE3SproutRenderers = sproutRendererList.ToArray();

                    _detritusE3Ps = BuildEventSoftParticles(
                        e3Container.transform,
                        "Era3CortezaSpores",
                        new Vector3(0f, logTopY * 0.78f, 0f),
                        maxParticles: 24,
                        rateOverTime: 6.5f,
                        startLifetime: 1.55f,
                        startSpeed: 0.55f,
                        startSize: 0.48f,
                        emitRadius: 1.15f,
                        riseSpeed: 1.20f,
                        new Color(0.18f, 0.90f, 1.0f, 0.68f),
                        new Color(0.95f, 0.68f, 0.22f, 0.54f));
                    _detritusE3PsEm = _detritusE3Ps.emission;

                    e3Container.SetActive(false);
                    _detritusE3VisualRoot = e3Container.transform;
                }

                _detritusRoot.SetActive(false);
            }

            if (_mutagenicGo == null)
            {
                _mutagenicGo = new GameObject("ActiveMutagenicNucleus");
                _mutagenicGo.transform.SetParent(transform, false);

                _mutagenicLegacyVisualGo = new GameObject("MutagenicLegacyVisual");
                _mutagenicLegacyVisualGo.transform.SetParent(_mutagenicGo.transform, false);

                var mBodyGo = new GameObject("MutagenicCoreBody");
                mBodyGo.transform.SetParent(_mutagenicLegacyVisualGo.transform, false);
                mBodyGo.AddComponent<MeshFilter>().sharedMesh = mutagenicOctaMesh;
                _mutagenicMr = mBodyGo.AddComponent<MeshRenderer>();
                _mutagenicMr.sharedMaterial = cystMaterial;
                _mutagenicMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

                var ringAGo = new GameObject("MutagenicRingA");
                ringAGo.transform.SetParent(_mutagenicLegacyVisualGo.transform, false);
                ringAGo.transform.localRotation = Quaternion.Euler(34f, 0f, 18f);
                ringAGo.AddComponent<MeshFilter>().sharedMesh = energyRingMesh;
                _mutagenicRingAMr = ringAGo.AddComponent<MeshRenderer>();
                _mutagenicRingAMr.sharedMaterial = cystMaterial;
                _mutagenicRingAMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _mutagenicRingATf = ringAGo.transform;

                var ringBGo = new GameObject("MutagenicRingB");
                ringBGo.transform.SetParent(_mutagenicLegacyVisualGo.transform, false);
                ringBGo.transform.localRotation = Quaternion.Euler(-38f, 48f, -24f);
                ringBGo.AddComponent<MeshFilter>().sharedMesh = energyRingMesh;
                _mutagenicRingBMr = ringBGo.AddComponent<MeshRenderer>();
                _mutagenicRingBMr.sharedMaterial = cystMaterial;
                _mutagenicRingBMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _mutagenicRingBTf = ringBGo.transform;

                var mAuraGo = new GameObject("MutagenicAura");
                mAuraGo.transform.SetParent(_mutagenicLegacyVisualGo.transform, false);
                mAuraGo.transform.localPosition = new Vector3(0f, -0.45f, 0f);
                mAuraGo.AddComponent<MeshFilter>().sharedMesh = drainRingMesh;
                _mutagenicAuraMr = mAuraGo.AddComponent<MeshRenderer>();
                _mutagenicAuraMr.sharedMaterial = drainRingMaterial;
                _mutagenicAuraMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _mutagenicAuraTf = mAuraGo.transform;

                _mutagenicSporesPs = BuildGlowTrailParticles(
                    _mutagenicLegacyVisualGo.transform,
                    "MutagenicSporeTrail",
                    PrimordiaPalette.AnomalocarisGold,
                    PrimordiaPalette.Hex("#FF6BF2"));

                if (era3Reg != null && era3Reg.propMutagenicRelic != null)
                {
                    var relicContainer = new GameObject("Era3_MutagenicRelic_Container");
                    relicContainer.transform.SetParent(_mutagenicGo.transform, false);
                    var relicGo = Instantiate(era3Reg.propMutagenicRelic, relicContainer.transform);
                    relicGo.name = "Era3_Relic_VisualRoot";
                    StripAllColliders(relicGo);
                    ConfigureEventVisualRenderers(relicGo, cloneSharedEmissiveMat: true, ref _mutagenicE3Renderers, ref _e3RelicSharedMat);

                    for (int r = 0; r < _mutagenicE3Roots.Length; r++)
                    {
                        var rootObj = new GameObject($"RelicTendrilRoot_{r}");
                        rootObj.transform.SetParent(relicContainer.transform, false);
                        rootObj.AddComponent<MeshFilter>().sharedMesh = detritusChunkMesh;
                        var rmr = rootObj.AddComponent<MeshRenderer>();
                        rmr.sharedMaterial = _e3RootMat != null ? _e3RootMat : cystMaterial;
                        rmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        rmr.receiveShadows = true;
                        float ang = r * (Mathf.PI * 2f / _mutagenicE3Roots.Length);
                        rootObj.transform.localPosition = new Vector3(Mathf.Cos(ang) * 0.72f, 0.25f, Mathf.Sin(ang) * 0.72f);
                        rootObj.transform.localScale = Vector3.zero;
                        _mutagenicE3Roots[r] = rootObj.transform;
                    }

                    _mutagenicE3Ps = BuildEventSoftParticles(
                        relicContainer.transform,
                        "Era3RelicSpores",
                        new Vector3(0f, 0.9f, 0f),
                        maxParticles: 20,
                        rateOverTime: 3.5f,
                        startLifetime: 1.25f,
                        startSpeed: 0.55f,
                        startSize: 0.40f,
                        emitRadius: 0.65f,
                        riseSpeed: 0.55f,
                        new Color(0.24f, 0.85f, 0.78f, 0.52f),
                        new Color(0.95f, 0.66f, 0.22f, 0.46f));

                    // Anillo bioluminiscente organico sutil ambar-violeta en la base de la Reliquia
                    Shader bioRingSh = Shader.Find("Primordia/BioInteractiveRing");
                    if (bioRingSh != null)
                    {
                        var rRingGo = new GameObject("Era3RelicBioRing");
                        rRingGo.transform.SetParent(relicContainer.transform, false);
                        rRingGo.transform.localPosition = new Vector3(0f, 0.08f, 0f);
                        rRingGo.transform.localScale = new Vector3(3.2f, 1f, 3.2f);
                        rRingGo.AddComponent<MeshFilter>().sharedMesh = ProceduralMeshFactory.CreateShockwaveRingMesh(0.45f, 1.32f, 64);
                        var rRingMr = rRingGo.AddComponent<MeshRenderer>();
                        var rRingMat = new Material(bioRingSh) { enableInstancing = true };
                        rRingMr.sharedMaterial = rRingMat;
                        rRingMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        rRingMr.receiveShadows = false;
                        var rRingMpb = new MaterialPropertyBlock();
                        rRingMpb.SetColor("_BaseColor", new Color(0.98f, 0.68f, 0.24f, 0.88f));
                        rRingMpb.SetColor("_SecondaryColor", new Color(0.62f, 0.24f, 0.88f, 0.78f));
                        rRingMpb.SetFloat("_Intensity", 1.32f);
                        rRingMpb.SetFloat("_PulseSpeed", 2.6f);
                        rRingMpb.SetFloat("_AwakeFactor", 0.35f);
                        rRingMr.SetPropertyBlock(rRingMpb);
                    }

                    relicContainer.SetActive(false);
                    _mutagenicE3VisualRoot = relicContainer.transform;
                }

                _mutagenicGo.SetActive(false);
            }

            if (_catalyticGo == null)
            {
                _catalyticGo = new GameObject("ActiveCatalyticEnzyme");
                _catalyticGo.transform.SetParent(transform, false);
                _catalyticRenderers.Clear();

                _catalyticLegacyVisualGo = new GameObject("CatalyticLegacyVisual");
                _catalyticLegacyVisualGo.transform.SetParent(_catalyticGo.transform, false);

                var coreGo = new GameObject("CatalyticDoubleHelix");
                coreGo.transform.SetParent(_catalyticLegacyVisualGo.transform, false);
                coreGo.transform.localScale = Vector3.one * 1.15f;
                coreGo.AddComponent<MeshFilter>().sharedMesh = verticalHelixMesh;
                var hMr = coreGo.AddComponent<MeshRenderer>();
                hMr.sharedMaterial = cystMaterial;
                hMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _catalyticCoreTf = coreGo.transform;
                _catalyticRenderers.Add(hMr);

                var cAuraGo = new GameObject("CatalyticAura");
                cAuraGo.transform.SetParent(_catalyticLegacyVisualGo.transform, false);
                cAuraGo.transform.localPosition = new Vector3(0f, -0.45f, 0f);
                cAuraGo.AddComponent<MeshFilter>().sharedMesh = drainRingMesh;
                _catalyticAuraMr = cAuraGo.AddComponent<MeshRenderer>();
                _catalyticAuraMr.sharedMaterial = drainRingMaterial;
                _catalyticAuraMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _catalyticAuraTf = cAuraGo.transform;

                _catalyticPs = BuildGlowTrailParticles(
                    _catalyticLegacyVisualGo.transform,
                    "CatalyticSparkTrail",
                    PrimordiaPalette.Hex("#34F5B2"),
                    PrimordiaPalette.AnomalocarisGold);

                if (era3Reg != null && era3Reg.propAmberResin != null)
                {
                    var amberContainer = new GameObject("Era3_AmberResin_Container");
                    amberContainer.transform.SetParent(_catalyticGo.transform, false);
                    var amberGo = Instantiate(era3Reg.propAmberResin, amberContainer.transform);
                    amberGo.name = "Era3_Amber_VisualRoot";
                    StripAllColliders(amberGo);
                    ConfigureEventVisualRenderers(amberGo, cloneSharedEmissiveMat: true, ref _catalyticE3Renderers, ref _e3AmberSharedMat);

                    for (int r = 0; r < _catalyticE3Roots.Length; r++)
                    {
                        var rootObj = new GameObject($"AmberBasalRoot_{r}");
                        rootObj.transform.SetParent(amberContainer.transform, false);
                        rootObj.AddComponent<MeshFilter>().sharedMesh = detritusChunkMesh;
                        var rmr = rootObj.AddComponent<MeshRenderer>();
                        rmr.sharedMaterial = _e3RootMat != null ? _e3RootMat : cystMaterial;
                        rmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        rmr.receiveShadows = true;
                        float ang = (r + 0.5f) * (Mathf.PI * 2f / _catalyticE3Roots.Length);
                        rootObj.transform.localPosition = new Vector3(Mathf.Cos(ang) * 0.65f, 0.14f, Mathf.Sin(ang) * 0.65f);
                        rootObj.transform.localRotation = Quaternion.Euler(22f, -ang * Mathf.Rad2Deg, 16f);
                        rootObj.transform.localScale = Vector3.zero;
                        _catalyticE3Roots[r] = rootObj.transform;
                    }

                    _catalyticE3Ps = BuildEventSoftParticles(
                        amberContainer.transform,
                        "Era3AmberMotes",
                        new Vector3(0f, 0.65f, 0f),
                        maxParticles: 16,
                        rateOverTime: 3.5f,
                        startLifetime: 1.4f,
                        startSpeed: 0.32f,
                        startSize: 0.32f,
                        emitRadius: 0.52f,
                        riseSpeed: 0.38f,
                        new Color(0.95f, 0.65f, 0.18f, 0.55f),
                        new Color(0.75f, 0.42f, 0.12f, 0.42f));
                    _catalyticE3PsEm = _catalyticE3Ps.emission;

                    amberContainer.SetActive(false);
                    _catalyticE3VisualRoot = amberContainer.transform;
                }

                _catalyticGo.SetActive(false);
            }
        }

        private void AddDetritusPiece(string name, Mesh mesh, Vector3 pos, Vector3 euler, Vector3 scale)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_detritusMassTf, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = cystMaterial;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _detritusPieceMrs.Add(mr);
        }

        private void EnsureSporeMaterial()
        {
            if (_mutagenicSporeMat != null) return;
            if (sporeParticleMaterial != null)
            {
                _mutagenicSporeMat = sporeParticleMaterial;
                return;
            }
            Shader spShader = Shader.Find("Primordia/SoftParticle");
            if (spShader != null)
            {
                _mutagenicSporeMat = new Material(spShader);
                _mutagenicSporeMat.SetTexture("_BaseMap", ProceduralTextureFactory.CreateSoftGlowCircleTexture(128));
                _mutagenicSporeMat.SetColor("_BaseColor", Color.white);
                _mutagenicSporeMat.SetFloat("_HdrScale", 1.15f);
                _mutagenicSporeMat.SetFloat("_MaxHdr", 1.45f);
            }
        }

        private static void StripAllColliders(GameObject root)
        {
            if (root == null) return;
            Collider[] cols = root.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++)
            {
                if (cols[i] != null)
                    DestroyImmediate(cols[i]);
            }
        }

        private void ConfigureEventVisualRenderers(
            GameObject root,
            bool cloneSharedEmissiveMat,
            ref Renderer[] cachedRenderers,
            ref Material sharedMatCache,
            bool receiveShadows = true)
        {
            cachedRenderers = root.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < cachedRenderers.Length; i++)
            {
                Renderer r = cachedRenderers[i];
                if (r == null) continue;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = receiveShadows;

                if (cloneSharedEmissiveMat && r.sharedMaterial != null && !r.sharedMaterial.IsKeywordEnabled("_EMISSION"))
                {
                    if (sharedMatCache == null)
                    {
                        sharedMatCache = new Material(r.sharedMaterial);
                        sharedMatCache.enableInstancing = true;
                        sharedMatCache.EnableKeyword("_EMISSION");
                    }
                    r.sharedMaterial = sharedMatCache;
                }
            }
        }

        private ParticleSystem BuildEventSoftParticles(
            Transform parent,
            string name,
            Vector3 localPos,
            int maxParticles,
            float rateOverTime,
            float startLifetime,
            float startSpeed,
            float startSize,
            float emitRadius,
            float riseSpeed,
            Color colA,
            Color colB)
        {
            var spGo = new GameObject(name);
            spGo.transform.SetParent(parent, false);
            spGo.transform.localPosition = localPos;
            var ps = spGo.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.startLifetime = startLifetime;
            main.startSpeed = startSpeed;
            main.startSize = startSize;
            main.maxParticles = Mathf.Clamp(maxParticles, 4, 24);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = new ParticleSystem.MinMaxGradient(colA, colB);

            var em = ps.emission;
            em.rateOverTime = rateOverTime;

            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Sphere;
            sh.radius = emitRadius;

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.y = riseSpeed;

            var colOverLife = ps.colorOverLifetime;
            colOverLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.85f, 0.22f), new GradientAlphaKey(0f, 1f) });
            colOverLife.color = new ParticleSystem.MinMaxGradient(grad);

            var psr = spGo.GetComponent<ParticleSystemRenderer>();
            psr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            psr.receiveShadows = false;
            if (_e3SoftParticleMat != null) psr.sharedMaterial = _e3SoftParticleMat;
            else if (_mutagenicSporeMat != null) psr.sharedMaterial = _mutagenicSporeMat;
            return ps;
        }

        private ParticleSystem BuildGlowTrailParticles(Transform parent, string name, Color colA, Color colB)
        {
            var spGo = new GameObject(name);
            spGo.transform.SetParent(parent, false);
            spGo.transform.localPosition = Vector3.zero;
            var ps = spGo.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.startLifetime = 1.15f;
            main.startSpeed = 1.35f;
            main.startSize = 0.24f;
            main.maxParticles = 48;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = new ParticleSystem.MinMaxGradient(colA, colB);
            var em = ps.emission;
            em.rateOverTime = 24f;
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Sphere;
            sh.radius = 0.55f;
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.y = 1.65f;
            var psr = spGo.GetComponent<ParticleSystemRenderer>();
            if (_mutagenicSporeMat != null) psr.sharedMaterial = _mutagenicSporeMat;
            return ps;
        }

        public void RestoreMutagenicStep(int step)
        {
            _mutagenicStepIndex = Mathf.Clamp(step, 0, MutagenicProbs.Length - 1);
            _mutagenicRollTimer = MutagenicRollInterval;
        }

        public void ResetForScale()
        {
            _cystActive = false;
            _cystEmergeTimer = 0f;
            _cystConsumeTimer = 0f;
            _sporeActive = false;
            for (int r = 0; r < _streamRibbons.Length; r++)
                if (_streamRibbons[r] != null) _streamRibbons[r].gameObject.SetActive(false);
            if (_sporeSpotlightAnchor != null) _sporeSpotlightAnchor.gameObject.SetActive(false);
            _detritusActive = false;
            _detritusEmergeTimer = 0f;
            _detritusConsumeTimer = 0f;
            if (_cystGo != null) _cystGo.SetActive(false);
            if (_detritusRoot != null) _detritusRoot.SetActive(false);

            _mutagenicActive = false;
            _mutagenicEmergeTimer = 0f;
            _mutagenicConsumeTimer = 0f;
            if (_mutagenicGo != null) _mutagenicGo.SetActive(false);
            _catalyticActive = false;
            _catalyticEmergeTimer = 0f;
            _catalyticConsumeTimer = 0f;
            if (_catalyticGo != null) _catalyticGo.SetActive(false);

            _nextEventCooldown = UnityEngine.Random.Range(38f, 56f);
            _globalEventCooldownRemaining = 0f;
            _mutagenicRollTimer = MutagenicRollInterval;
            _catalyticRollTimer = CatalyticRollInterval;
            _catalyticCooldownAfterBuff = 0f;
            _catalyticStepIndex = 0;
            _eventOrderCounter = 0;
            _cystDrainTimer = 0f;
            _drainAudioTimer = 0f;
            AutoSpawnsPaused = false;
        }

        private void Update()
        {
            if (AutoSpawnsPaused)
                return;
            if (PrimordiaGameController.Instance != null && PrimordiaGameController.Instance.Mode != PrimordiaMode.Playing)
                return;

            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            if (_globalEventCooldownRemaining > 0f)
                _globalEventCooldownRemaining = Mathf.Max(0f, _globalEventCooldownRemaining - dt);

            UpdateMutagenicLifecycle(dt);
            UpdateCatalyticLifecycle(dt);

            if (ScaleSpaceManager.Instance != null && ScaleSpaceManager.Instance.ActiveScaleIndex >= 3
                && PlayerOrganismController.Instance != null)
            {
                RecycleDistantEra3Events(PlayerOrganismController.Instance.transform.position);
            }

            if (!HasActiveEvent && !IsGlobalEventCooldownActive)
            {
                float support = EconomyManager.Instance != null ? Mathf.Max(1.0f, EconomyManager.Instance.AdaptiveFoodSupportMultiplier) : 1.0f;
                _nextEventCooldown -= dt * support;
                if (_nextEventCooldown <= 0f)
                {
                    _nextEventCooldown = UnityEngine.Random.Range(42f, 64f);
                    TriggerScheduledEventCycle();
                }
            }

            if (_cystActive || _cystConsumeTimer > 0f) UpdateCystEvent(dt);
            if (_sporeActive && (ScaleSpaceManager.Instance == null || ScaleSpaceManager.Instance.ActiveScaleIndex < 3)) UpdateSporeCurrentEvent(dt);
            if (_detritusActive || _detritusConsumeTimer > 0f) UpdateDetritusFallEvent(dt);
        }

        private void TriggerScheduledEventCycle()
        {
            int scale = ScaleSpaceManager.Instance != null ? ScaleSpaceManager.Instance.ActiveScaleIndex : 1;
            bool era3 = scale >= 3;
            EcosystemEventType firstType;
            if (era3)
            {
                // En Era III Corriente/Ráfaga queda eliminada; reparto equilibrado 50/50 entre Saco de Esporas y Caída de Corteza
                firstType = UnityEngine.Random.value < 0.5f
                    ? EcosystemEventType.NutrientCyst
                    : EcosystemEventType.DetritusFall;
            }
            else
            {
                float r = UnityEngine.Random.value;
                firstType = r < 0.36f
                    ? EcosystemEventType.NutrientCyst
                    : (r < 0.68f ? EcosystemEventType.SporeCurrent : EcosystemEventType.DetritusFall);
            }

            Vector3 firstPos = TriggerEventByType(firstType, farFromPoint: null);

            if (minSecondsBetweenEvents <= 0f && UnityEngine.Random.value <= DualEventProbability)
            {
                EcosystemEventType secondType;
                if (era3)
                {
                    secondType = firstType == EcosystemEventType.NutrientCyst
                        ? EcosystemEventType.DetritusFall
                        : EcosystemEventType.NutrientCyst;
                }
                else
                {
                    secondType = firstType switch
                    {
                        EcosystemEventType.NutrientCyst => UnityEngine.Random.value < 0.5f ? EcosystemEventType.DetritusFall : EcosystemEventType.SporeCurrent,
                        EcosystemEventType.SporeCurrent => UnityEngine.Random.value < 0.5f ? EcosystemEventType.DetritusFall : EcosystemEventType.NutrientCyst,
                        _ => UnityEngine.Random.value < 0.5f ? EcosystemEventType.NutrientCyst : EcosystemEventType.SporeCurrent
                    };
                }
                TriggerEventByType(secondType, farFromPoint: firstPos);
                DualEventStarted?.Invoke();
            }
        }

        public void TriggerDualEventDebug()
        {
            Vector3 firstPos = TriggerDetritusFallInternal(farFromPoint: null);
            TriggerNutrientCystInternal(farFromPoint: firstPos);
            DualEventStarted?.Invoke();
        }

        private Vector3 TriggerEventByType(EcosystemEventType t, Vector3? farFromPoint)
        {
            return t switch
            {
                EcosystemEventType.NutrientCyst => TriggerNutrientCystInternal(farFromPoint),
                EcosystemEventType.SporeCurrent => TriggerSporeCurrentInternal(farFromPoint),
                EcosystemEventType.DetritusFall => TriggerDetritusFallInternal(farFromPoint),
                _ => Vector3.zero
            };
        }

        private void RecycleDistantEra3Events(Vector3 playerPos)
        {
            float maxDistSq = Era3EventRecycleDistance * Era3EventRecycleDistance;
            float DistSqXZ(Vector3 p)
            {
                float dx = p.x - playerPos.x;
                float dz = p.z - playerPos.z;
                return dx * dx + dz * dz;
            }

            if (_cystActive && _cystDrainTimer <= 0.01f && DistSqXZ(_cystPos) > maxDistSq)
            {
                _cystActive = false;
                _cystConsumeTimer = 0f;
                _cystEmergeTimer = 0f;
                if (_cystGo != null) _cystGo.SetActive(false);
                _nextEventCooldown = Mathf.Min(_nextEventCooldown, 8.0f);
            }

            if (_detritusActive && DistSqXZ(_detritusPos) > maxDistSq)
            {
                _detritusActive = false;
                _detritusConsumeTimer = 0f;
                _detritusEmergeTimer = 0f;
                if (_detritusRoot != null) _detritusRoot.SetActive(false);
                _nextEventCooldown = Mathf.Min(_nextEventCooldown, 8.0f);
            }

            if (_catalyticActive && DistSqXZ(_catalyticPos) > maxDistSq)
            {
                _catalyticActive = false;
                _catalyticConsumeTimer = 0f;
                _catalyticEmergeTimer = 0f;
                if (_catalyticGo != null) _catalyticGo.SetActive(false);
                _catalyticRollTimer = Mathf.Min(_catalyticRollTimer, 10.0f);
            }

            if (_mutagenicActive && DistSqXZ(_mutagenicPos) > maxDistSq)
            {
                _mutagenicActive = false;
                _mutagenicConsumeTimer = 0f;
                _mutagenicEmergeTimer = 0f;
                if (_mutagenicGo != null) _mutagenicGo.SetActive(false);
                _mutagenicRollTimer = Mathf.Min(_mutagenicRollTimer, 10.0f);
            }
        }

        private Vector3 PickEventPoint(ScaleConfig cfg, Vector3? farFromPoint, float minSeparation)
        {
            bool useChunkWorld = ScaleSpaceManager.Instance != null && ScaleSpaceManager.Instance.ActiveScaleIndex >= 3
                && Scale3ChunkManager.Instance != null && PlayerOrganismController.Instance != null;
            Vector3 playerPos = useChunkWorld ? PlayerOrganismController.Instance.transform.position : Vector3.zero;
            float minR = useChunkWorld ? 18.0f : cfg.zone1Radius * 0.58f;
            float maxR = useChunkWorld ? 46.0f : Mathf.Max(minR + 3f, cfg.zone2Radius * 0.94f);
            Vector3 best = Vector3.zero;
            float bestDist = -1f;

            for (int i = 0; i < 16; i++)
            {
                float ang = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                float dist = UnityEngine.Random.Range(minR, maxR);
                Vector3 candidate = useChunkWorld
                    ? new Vector3(
                        Mathf.Clamp(playerPos.x + Mathf.Cos(ang) * dist, -152f, 152f),
                        cfg.playPlaneHeight,
                        Mathf.Clamp(playerPos.z + Mathf.Sin(ang) * dist, -152f, 152f))
                    : new Vector3(Mathf.Cos(ang) * dist, cfg.playPlaneHeight, Mathf.Sin(ang) * dist);
                if (!farFromPoint.HasValue)
                    return candidate;

                float d = Vector2.Distance(new Vector2(candidate.x, candidate.z), new Vector2(farFromPoint.Value.x, farFromPoint.Value.z));
                if (d >= minSeparation)
                    return candidate;
                if (d > bestDist)
                {
                    bestDist = d;
                    best = candidate;
                }
            }
            return best;
        }

        // ------------------------------------------------------------------ Enzima Catalitica (x2 / x3 / x4)

        private void UpdateCatalyticLifecycle(float dt)
        {
            EconomyManager eco = EconomyManager.Instance;
            if (eco != null && eco.IsCatalyticEnzymeActive)
                _catalyticCooldownAfterBuff = 32.0f;
            else if (_catalyticCooldownAfterBuff > 0f)
                _catalyticCooldownAfterBuff = Mathf.Max(0f, _catalyticCooldownAfterBuff - dt);

            if (!_catalyticActive)
            {
                if (_catalyticConsumeTimer > 0f && _catalyticGo != null)
                {
                    _catalyticConsumeTimer = Mathf.Max(0f, _catalyticConsumeTimer - dt);
                    float cT = 1f - (_catalyticConsumeTimer / 0.55f);
                    UpdateCatalyticE3ConsumeVisual(cT);
                    if (_catalyticConsumeTimer <= 0f)
                        _catalyticGo.SetActive(false);
                }

                if (!IsGlobalEventCooldownActive && _catalyticCooldownAfterBuff <= 0f && (eco == null || eco.CurrentEraElapsedSeconds >= 28.0f))
                {
                    _catalyticRollTimer -= dt;
                    if (_catalyticRollTimer <= 0f)
                    {
                        _catalyticRollTimer = CatalyticRollInterval;
                        float p = CatalyticProbs[Mathf.Clamp(_catalyticStepIndex, 0, CatalyticProbs.Length - 1)];
                        if (UnityEngine.Random.value <= p)
                            SpawnCatalyticEnzyme(nearPlayerForDebug: false);
                        else
                            _catalyticStepIndex = Mathf.Min(CatalyticProbs.Length - 1, _catalyticStepIndex + 1);
                    }
                }
                return;
            }

            if (_catalyticGo == null) return;
            float t = Time.time;
            ScaleConfig cfg = ScaleSpaceManager.Instance?.ActiveRig?.Config;
            if (_catalyticIsEra3 && _catalyticE3VisualRoot != null)
            {
                _catalyticEmergeTimer = Mathf.Max(0f, _catalyticEmergeTimer - dt);
                float emerge01 = 1f - (_catalyticEmergeTimer / 0.85f);
                UpdateCatalyticE3ActiveVisual(emerge01, t);
            }
            else
            {
                float baseScale = cfg != null && cfg.scaleIndex >= 2 ? 1.05f : 0.85f;
                float pulse = 1f + Mathf.Sin(t * 5.8f) * 0.12f;

                _catalyticPos.y = (cfg != null ? cfg.playPlaneHeight : 0.35f) + 0.56f + Mathf.Sin(t * 3.1f) * 0.16f;
                _catalyticGo.transform.position = _catalyticPos;
                _catalyticGo.transform.localScale = Vector3.one * (baseScale * pulse);

                if (_catalyticCoreTf != null)
                    _catalyticCoreTf.Rotate(Vector3.up, dt * 115f, Space.World);

                Color em = PrimordiaPalette.Hex("#34F5B2");
                Color gold = PrimordiaPalette.AnomalocarisGold;
                Color tint = Color.Lerp(em, gold, 0.5f + 0.5f * Mathf.Sin(t * 4.4f));
                _catalyticMpb.SetColor("_InstanceTint", tint);
                _catalyticMpb.SetFloat("_InstanceBoost", 0.78f + 0.32f * Mathf.Sin(t * 7.0f));
                for (int i = 0; i < _catalyticRenderers.Count; i++)
                    if (_catalyticRenderers[i] != null) _catalyticRenderers[i].SetPropertyBlock(_catalyticMpb);

                if (_catalyticAuraTf != null && _catalyticAuraMr != null)
                {
                    float r = 2.4f + Mathf.Sin(t * 4.8f) * 0.28f;
                    _catalyticAuraTf.localScale = new Vector3(r, 1f, r);
                    _catalyticAuraMpb.SetFloat("_ToxicPulse", 0.15f);
                    _catalyticAuraMpb.SetFloat("_FlowBoost", 0.92f);
                    _catalyticAuraMr.SetPropertyBlock(_catalyticAuraMpb);
                }
            }

            PlayerOrganismController pc = PlayerOrganismController.Instance;
            if (pc != null && eco != null)
            {
                float absR = eco.AbsorptionRadius * 0.72f + 1.2f;
                float d = Vector2.Distance(new Vector2(pc.transform.position.x, pc.transform.position.z), new Vector2(_catalyticPos.x, _catalyticPos.z));
                if (d <= absR)
                    CollectCatalyticEnzyme(eco);
            }
        }

        public void SpawnCatalyticEnzymeDebug()
        {
            SpawnCatalyticEnzyme(nearPlayerForDebug: true);
        }

        private void SpawnCatalyticEnzyme(bool nearPlayerForDebug)
        {
            ScaleRig activeRig = ScaleSpaceManager.Instance != null ? ScaleSpaceManager.Instance.ActiveRig : null;
            ScaleConfig cfg = activeRig != null ? activeRig.Config : null;
            if (cfg == null) return;

            EnsureVisuals();
            PlayerOrganismController pc = PlayerOrganismController.Instance;
            Vector3 playerPos = pc != null ? pc.transform.position : Vector3.zero;
            Vector3 playerFwd = pc != null ? pc.transform.forward : Vector3.forward;

            Vector3 chosen;
            if (nearPlayerForDebug && pc != null)
            {
                Vector3 candidate = playerPos + playerFwd * 7.5f;
                Vector2 xz = new Vector2(candidate.x, candidate.z);
                float maxR = Mathf.Max(4f, cfg.playableRadius - 3.5f);
                if (xz.magnitude > maxR) xz = xz.normalized * maxR;
                chosen = new Vector3(xz.x, cfg.playPlaneHeight + 0.56f, xz.y);
            }
            else
            {
                bool useChunkWorld = ScaleSpaceManager.Instance != null && ScaleSpaceManager.Instance.ActiveScaleIndex >= 3
                    && Scale3ChunkManager.Instance != null;
                float minR = useChunkWorld ? 18.0f : cfg.zone1Radius * 0.45f;
                float maxR = useChunkWorld ? 46.0f : Mathf.Max(minR + 3f, cfg.zone2Radius * 0.96f);
                chosen = new Vector3(playerPos.x + minR, cfg.playPlaneHeight + 0.56f, playerPos.z);
                float bestD = -1f;
                for (int i = 0; i < 24; i++)
                {
                    float ang = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                    float dist = Mathf.Sqrt(UnityEngine.Random.Range(minR * minR, maxR * maxR));
                    Vector3 c = useChunkWorld
                        ? new Vector3(
                            Mathf.Clamp(playerPos.x + Mathf.Cos(ang) * dist, -152f, 152f),
                            cfg.playPlaneHeight + 0.56f,
                            Mathf.Clamp(playerPos.z + Mathf.Sin(ang) * dist, -152f, 152f))
                        : new Vector3(Mathf.Cos(ang) * dist, cfg.playPlaneHeight + 0.56f, Mathf.Sin(ang) * dist);
                    float dp = Vector2.Distance(new Vector2(c.x, c.z), new Vector2(playerPos.x, playerPos.z));
                    if (dp >= 11.0f)
                    {
                        chosen = c;
                        break;
                    }
                    if (dp > bestD)
                    {
                        bestD = dp;
                        chosen = c;
                    }
                }
            }

            bool isEra3 = cfg.scaleIndex >= 3;
            if (isEra3)
                chosen.y = cfg.playPlaneHeight + TerrainRelief.SampleHeight(chosen.x, chosen.z);

            _catalyticPos = chosen;
            _catalyticActive = true;
            _catalyticStepIndex = 0;
            _catalyticConsumeTimer = 0f;
            _catalyticIsEra3 = isEra3 && _catalyticE3VisualRoot != null;
            _catalyticEmergeTimer = _catalyticIsEra3 ? 0.85f : 0f;

            _catalyticGo.transform.position = _catalyticPos;
            _catalyticGo.transform.localScale = Vector3.one;
            if (_catalyticLegacyVisualGo != null) _catalyticLegacyVisualGo.SetActive(!_catalyticIsEra3);
            if (_catalyticE3VisualRoot != null)
            {
                _catalyticE3VisualRoot.gameObject.SetActive(_catalyticIsEra3);
                if (_catalyticIsEra3)
                {
                    _catalyticE3VisualRoot.localRotation = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f);
                    UpdateCatalyticE3ActiveVisual(0f, Time.time);
                    if (_catalyticE3Ps != null)
                    {
                        _catalyticE3PsEm.rateOverTime = 3.5f;
                        _catalyticE3Ps.Emit(10);
                    }
                }
            }
            _catalyticGo.SetActive(true);
            _globalEventCooldownRemaining = Mathf.Max(_globalEventCooldownRemaining, minSecondsBetweenEvents);
            PrimordiaAudio.Instance?.PlayEventAlert();
            DiscoverySpotlightManager.Instance?.RequestDiscovery("Pickup_CatalyticEnzyme", _catalyticGo.transform);
        }

        private void CollectCatalyticEnzyme(EconomyManager eco)
        {
            _catalyticActive = false;
            _catalyticStepIndex = 0;
            _catalyticRollTimer = CatalyticRollInterval;
            _catalyticCooldownAfterBuff = 35.0f;
            if (_catalyticIsEra3 && _catalyticE3VisualRoot != null && _catalyticGo != null)
            {
                _catalyticConsumeTimer = 0.55f;
                if (_catalyticE3Ps != null)
                {
                    _catalyticE3PsEm.rateOverTime = 0f;
                    _catalyticE3Ps.Emit(8);
                }
            }
            else if (_catalyticGo != null)
            {
                _catalyticGo.SetActive(false);
            }

            int scaleIdx = ScaleSpaceManager.Instance != null ? ScaleSpaceManager.Instance.ActiveScaleIndex : 1;
            int mult = eco.ActivateCatalyticEnzyme();
            BiologicalCodex.Discover("f_catalytic_enzyme");
            PrimordiaAudio.Instance?.PlayCatalyticEnzymePickup();
            ShockwavePulseEffect.Instance?.SpawnPulse(_catalyticPos, 6.2f);
            CatalyticEnzymePickedUp?.Invoke(mult, _catalyticPos);
            if (!DiscoverySpotlightManager.HasSeen("Pickup_CatalyticEnzyme"))
            {
                MutagenicBannerRequested?.Invoke(
                    Primordia.Core.LocalizationManager.Format(scaleIdx >= 3 ? "event.catalytic_e3.popup" : "toast.enzyme_title", mult),
                    Primordia.Core.LocalizationManager.Get("toast.enzyme_desc"),
                    scaleIdx >= 3 ? PrimordiaPalette.AnomalocarisGold : PrimordiaPalette.Hex("#34F5B2"));
            }
        }

        private void UpdateCatalyticE3ActiveVisual(float emerge01, float t)
        {
            if (_catalyticE3VisualRoot == null || _catalyticE3VisualRoot.childCount == 0) return;
            float eased = 1f - Mathf.Pow(1f - Mathf.Clamp01(emerge01), 3f);
            Transform amberTf = _catalyticE3VisualRoot.GetChild(0);
            amberTf.localPosition = new Vector3(0f, Mathf.Lerp(-1.38f, -0.06f, eased), 0f);
            float tilt = Mathf.Lerp(10f, 3.5f, eased);
            amberTf.localRotation = Quaternion.Euler(tilt, 0f, -tilt * 0.65f);
            amberTf.localScale = Vector3.one * 2.05f;

            for (int r = 0; r < _catalyticE3Roots.Length; r++)
            {
                if (_catalyticE3Roots[r] == null) continue;
                float rootGrow = Mathf.Clamp01((emerge01 - r * 0.08f) / 0.68f);
                float rg = 1f - Mathf.Pow(1f - rootGrow, 2f);
                _catalyticE3Roots[r].localScale = new Vector3(0.18f * rg, 0.85f * rg, 0.18f * rg);
            }

            float pulse = 0.5f + 0.5f * Mathf.Sin(t * 2.5f);
            Color emCol = Color.Lerp(new Color(2.20f, 2.02f, 1.72f, 1f), new Color(2.90f, 2.60f, 2.15f, 1f), pulse) * eased;
            _catalyticE3Mpb.SetColor("_EmissionColor", emCol);
            _catalyticE3Mpb.SetColor("_BaseColor", Color.Lerp(new Color(0.84f, 0.80f, 0.76f, 1f), Color.white, pulse * 0.45f));
            for (int i = 0; i < _catalyticE3Renderers.Length; i++)
                if (_catalyticE3Renderers[i] != null) _catalyticE3Renderers[i].SetPropertyBlock(_catalyticE3Mpb);
        }

        private void UpdateCatalyticE3ConsumeVisual(float consume01)
        {
            if (_catalyticE3VisualRoot == null || _catalyticE3VisualRoot.childCount == 0) return;
            float u = Mathf.Clamp01(consume01);
            float easeIn = u * u;
            Transform amberTf = _catalyticE3VisualRoot.GetChild(0);
            amberTf.localPosition = new Vector3(0f, Mathf.Lerp(-0.06f, -1.55f, easeIn), 0f);
            amberTf.localScale = Vector3.one * (2.05f * Mathf.Lerp(1f, 0.35f, easeIn));

            for (int r = 0; r < _catalyticE3Roots.Length; r++)
            {
                if (_catalyticE3Roots[r] == null) continue;
                float rg = 1f - u;
                _catalyticE3Roots[r].localScale = new Vector3(0.18f * rg, 0.85f * rg, 0.18f * rg);
            }

            _catalyticE3Mpb.SetColor("_EmissionColor", new Color(0.88f, 0.50f, 0.10f, 1f) * Mathf.Max(0f, (1f - u * 1.4f) * 0.5f));
            for (int i = 0; i < _catalyticE3Renderers.Length; i++)
                if (_catalyticE3Renderers[i] != null) _catalyticE3Renderers[i].SetPropertyBlock(_catalyticE3Mpb);
        }

        // ------------------------------------------------------------------ Nucleo Mutagenico

        private void UpdateMutagenicLifecycle(float dt)
        {
            if (!_mutagenicActive)
            {
                if (_mutagenicConsumeTimer > 0f && _mutagenicGo != null)
                {
                    _mutagenicConsumeTimer = Mathf.Max(0f, _mutagenicConsumeTimer - dt);
                    float cT = 1f - (_mutagenicConsumeTimer / 0.65f);
                    UpdateMutagenicE3ConsumeVisual(cT);
                    if (_mutagenicConsumeTimer <= 0f)
                        _mutagenicGo.SetActive(false);
                }

                if (!IsGlobalEventCooldownActive)
                {
                    _mutagenicRollTimer -= dt;
                    if (_mutagenicRollTimer <= 0f)
                    {
                        _mutagenicRollTimer = MutagenicRollInterval;
                        EvaluateMutagenicRoll(UnityEngine.Random.value);
                    }
                }
                return;
            }

            if (_mutagenicGo == null) return;
            float t = Time.time;
            if (_mutagenicIsEra3 && _mutagenicE3VisualRoot != null)
            {
                _mutagenicEmergeTimer = Mathf.Max(0f, _mutagenicEmergeTimer - dt);
                float emerge01 = 1f - (_mutagenicEmergeTimer / 0.85f);
                UpdateMutagenicE3ActiveVisual(emerge01, t);
            }
            else
            {
                float pulse = 1f + Mathf.Sin(t * 5.2f) * 0.14f;
                ScaleConfig cfg = ScaleSpaceManager.Instance?.ActiveRig?.Config;
                float baseScale = cfg != null && cfg.scaleIndex >= 2 ? 0.92f : 0.72f;
                _mutagenicGo.transform.localScale = Vector3.one * (baseScale * pulse);
                _mutagenicGo.transform.Rotate(Vector3.up, dt * 58f, Space.World);
                _mutagenicPos.y = (cfg != null ? cfg.playPlaneHeight : 0.35f) + 0.55f + Mathf.Sin(t * 2.8f) * 0.14f;
                _mutagenicGo.transform.position = _mutagenicPos;

                Color cTint = Color.Lerp(PrimordiaPalette.AnomalocarisGold, PrimordiaPalette.Hex("#FF4AD8"), 0.32f + 0.25f * Mathf.Sin(t * 3.8f));
                _mutagenicMpb.SetColor("_InstanceTint", cTint);
                _mutagenicMpb.SetFloat("_InstanceBoost", 0.78f + 0.28f * Mathf.Sin(t * 6.5f));
                _mutagenicMr.SetPropertyBlock(_mutagenicMpb);

                if (_mutagenicRingATf != null)
                    _mutagenicRingATf.Rotate(Vector3.up, dt * 135f, Space.Self);
                if (_mutagenicRingBTf != null)
                    _mutagenicRingBTf.Rotate(Vector3.up, -dt * 155f, Space.Self);
                if (_mutagenicRingAMr != null || _mutagenicRingBMr != null)
                {
                    _mutagenicMpb.SetColor("_InstanceTint", PrimordiaPalette.Hex("#FF4AD8"));
                    _mutagenicMpb.SetFloat("_InstanceBoost", 0.92f + 0.20f * Mathf.Sin(t * 7.2f));
                    if (_mutagenicRingAMr != null) _mutagenicRingAMr.SetPropertyBlock(_mutagenicMpb);
                    if (_mutagenicRingBMr != null) _mutagenicRingBMr.SetPropertyBlock(_mutagenicMpb);
                }

                if (_mutagenicAuraTf != null && _mutagenicAuraMr != null)
                {
                    float r = 2.6f + Mathf.Sin(t * 4.5f) * 0.32f;
                    _mutagenicAuraTf.localScale = new Vector3(r, 1f, r);
                    _mutagenicAuraMpb.SetFloat("_ToxicPulse", 0.25f);
                    _mutagenicAuraMpb.SetFloat("_FlowBoost", 0.85f);
                    _mutagenicAuraMr.SetPropertyBlock(_mutagenicAuraMpb);
                }
            }

            PlayerOrganismController pc = PlayerOrganismController.Instance;
            EconomyManager eco = EconomyManager.Instance;
            if (pc != null && eco != null)
            {
                float absR = eco.AbsorptionRadius * 0.72f + 1.15f;
                float dist = Vector2.Distance(new Vector2(pc.transform.position.x, pc.transform.position.z), new Vector2(_mutagenicPos.x, _mutagenicPos.z));
                if (dist <= absR)
                    CollectMutagenicByPlayer(eco);
            }
        }

        public bool EvaluateMutagenicRollDebug(float forcedRoll01) => EvaluateMutagenicRoll(forcedRoll01);

        private bool EvaluateMutagenicRoll(float roll01)
        {
            float chance = CurrentMutagenicProbability;
            if (roll01 <= chance)
            {
                SpawnMutagenicNucleus();
                return true;
            }
            _mutagenicStepIndex = Mathf.Min(MutagenicProbs.Length - 1, _mutagenicStepIndex + 1);
            return false;
        }

        public void SpawnMutagenicNucleusDebug()
        {
            SpawnMutagenicNucleus();
        }

        public void SpawnMutagenicNucleus()
        {
            ScaleRig activeRig = ScaleSpaceManager.Instance != null ? ScaleSpaceManager.Instance.ActiveRig : null;
            ScaleConfig cfg = activeRig != null ? activeRig.Config : null;
            if (cfg == null) return;

            EnsureVisuals();
            _leviathanPosBuffer.Clear();
            PredatorManager.Instance?.GetActiveLeviathanPositions(_leviathanPosBuffer);
            Vector3 playerPos = PlayerOrganismController.Instance != null ? PlayerOrganismController.Instance.transform.position : Vector3.zero;

            bool useChunkWorld = ScaleSpaceManager.Instance != null && ScaleSpaceManager.Instance.ActiveScaleIndex >= 3
                && Scale3ChunkManager.Instance != null;
            float minR = useChunkWorld ? 18.0f : cfg.zone1Radius * 0.55f;
            float maxR = useChunkWorld ? 46.0f : Mathf.Max(minR + 3f, cfg.playableRadius - 2.8f);
            Vector3 bestPos = useChunkWorld
                ? new Vector3(Mathf.Clamp(playerPos.x + 24f, -152f, 152f), cfg.playPlaneHeight + 0.55f, playerPos.z)
                : new Vector3(minR + 4f, cfg.playPlaneHeight + 0.55f, 0f);
            float bestScore = -1f;

            for (int i = 0; i < 36; i++)
            {
                float ang = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                float dist = Mathf.Sqrt(UnityEngine.Random.Range(minR * minR, maxR * maxR));
                Vector3 candidate = useChunkWorld
                    ? new Vector3(
                        Mathf.Clamp(playerPos.x + Mathf.Cos(ang) * dist, -152f, 152f),
                        cfg.playPlaneHeight + 0.55f,
                        Mathf.Clamp(playerPos.z + Mathf.Sin(ang) * dist, -152f, 152f))
                    : new Vector3(Mathf.Cos(ang) * dist, cfg.playPlaneHeight + 0.55f, Mathf.Sin(ang) * dist);
                float dPlayer = Vector2.Distance(new Vector2(candidate.x, candidate.z), new Vector2(playerPos.x, playerPos.z));
                float minLev = 999f;
                for (int l = 0; l < _leviathanPosBuffer.Count; l++)
                {
                    float dl = Vector2.Distance(new Vector2(candidate.x, candidate.z), new Vector2(_leviathanPosBuffer[l].x, _leviathanPosBuffer[l].z));
                    if (dl < minLev) minLev = dl;
                }

                if (dPlayer >= 12f && minLev >= 18f)
                {
                    bestPos = candidate;
                    break;
                }

                float fallbackScore = Mathf.Min(dPlayer / 12f, 1.2f) + Mathf.Min(minLev / 18f, 1.4f);
                if (fallbackScore > bestScore)
                {
                    bestScore = fallbackScore;
                    bestPos = candidate;
                }
            }

            bool isEra3 = cfg.scaleIndex >= 3;
            if (isEra3)
                bestPos.y = cfg.playPlaneHeight + TerrainRelief.SampleHeight(bestPos.x, bestPos.z);

            _mutagenicPos = bestPos;
            _mutagenicActive = true;
            _mutagenicConsumeTimer = 0f;
            _mutagenicIsEra3 = isEra3 && _mutagenicE3VisualRoot != null;
            _mutagenicEmergeTimer = _mutagenicIsEra3 ? 0.85f : 0f;

            _mutagenicGo.transform.position = _mutagenicPos;
            _mutagenicGo.transform.localScale = Vector3.one;
            if (_mutagenicLegacyVisualGo != null) _mutagenicLegacyVisualGo.SetActive(!_mutagenicIsEra3);
            if (_mutagenicE3VisualRoot != null)
            {
                _mutagenicE3VisualRoot.gameObject.SetActive(_mutagenicIsEra3);
                if (_mutagenicIsEra3)
                {
                    _mutagenicE3VisualRoot.localRotation = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f);
                    UpdateMutagenicE3ActiveVisual(0f, Time.time);
                    if (_mutagenicE3Ps != null) _mutagenicE3Ps.Emit(12);
                }
            }
            _mutagenicGo.SetActive(true);
            _globalEventCooldownRemaining = Mathf.Max(_globalEventCooldownRemaining, minSecondsBetweenEvents);
            PrimordiaAudio.Instance?.PlayMutagenicSpawn();
            DiscoverySpotlightManager.Instance?.RequestDiscovery("Pickup_MutagenicCore", _mutagenicGo.transform);
        }

        private void CollectMutagenicByPlayer(EconomyManager eco)
        {
            _mutagenicActive = false;
            _mutagenicStepIndex = 0;
            _mutagenicRollTimer = MutagenicRollInterval;
            _mutagenicConsumeTargetPos = PlayerOrganismController.Instance != null ? PlayerOrganismController.Instance.transform.position : _mutagenicPos;
            if (_mutagenicIsEra3 && _mutagenicE3VisualRoot != null && _mutagenicGo != null)
            {
                _mutagenicConsumeTimer = 0.65f;
                EmitRelicConsumeTrail(_mutagenicConsumeTargetPos);
            }
            else if (_mutagenicGo != null)
            {
                _mutagenicGo.SetActive(false);
            }

            BiologicalCodex.Discover("f_mutagenic_nucleus");
            PrimordiaAudio.Instance?.PlayMutagenicPickup();
            ShockwavePulseEffect.Instance?.SpawnMetamorphosisFlash(_mutagenicPos, PrimordiaPalette.Hex("#FF6BF2"));

            int scale = ScaleSpaceManager.Instance != null ? ScaleSpaceManager.Instance.ActiveScaleIndex : eco.CurrentScaleIndex;
            if (scale <= 1)
            {
                if (eco.CanMutagenicUpgradeDash)
                {
                    int prev = eco.DashAbilityLevel;
                    eco.GrantMutagenicDashUpgrade();
                    MutagenicBannerRequested?.Invoke(
                        Primordia.Core.LocalizationManager.Format("toast.dash_up_title", prev, eco.DashAbilityLevel),
                        Primordia.Core.LocalizationManager.Get(prev == 6 ? "toast.dash_up_unlock" : "toast.dash_up_desc"),
                        PrimordiaPalette.UiAccentEmerald);
                }
                else
                {
                    eco.ActivateMutagenicFrenzy();
                    PrimordiaAudio.Instance?.PlayMutagenicFrenzyStart();
                }
                return;
            }

            int upgradeChoices = eco.EligibleMutagenicAbilityCount;

            if (upgradeChoices >= 2)
            {
                PrimordiaGameController.Instance?.OpenMutagenicChoiceModal();
            }
            else if (upgradeChoices == 1)
            {
                int singleIdx = eco.SingleEligibleMutagenicAbilityIndex;
                if (singleIdx == 0 && eco.CanMutagenicUpgradeDash)
                {
                    int prev = eco.DashAbilityLevel;
                    eco.GrantMutagenicDashUpgrade();
                    MutagenicBannerRequested?.Invoke(
                        Primordia.Core.LocalizationManager.Format("toast.dash_up_title", prev, eco.DashAbilityLevel),
                        Primordia.Core.LocalizationManager.Get(prev == 6 ? "toast.dash_up_unlock" : "toast.dash_up_desc"),
                        PrimordiaPalette.UiAccentEmerald);
                }
                else if (singleIdx == 1 && eco.CanMutagenicUpgradeVortex)
                {
                    int prev = eco.VortexAbilityLevel;
                    eco.GrantMutagenicVortexUpgrade();
                    MutagenicBannerRequested?.Invoke(
                        Primordia.Core.LocalizationManager.Format("toast.vortex_up_title", prev, eco.VortexAbilityLevel),
                        Primordia.Core.LocalizationManager.Get("toast.vortex_up_desc"),
                        PrimordiaPalette.MedusaMagenta);
                }
                else if (singleIdx == 2 && eco.CanMutagenicUpgradeLeap)
                {
                    int prev = eco.LeapAbilityLevel;
                    eco.GrantMutagenicLeapUpgrade();
                    MutagenicBannerRequested?.Invoke(
                        Primordia.Core.LocalizationManager.Format("toast.leap_up_title", prev, eco.LeapAbilityLevel),
                        Primordia.Core.LocalizationManager.Get("toast.leap_up_desc"),
                        PrimordiaPalette.Hex("#84CC16"));
                }
            }
            else
            {
                eco.ActivateMutagenicFrenzy();
                PrimordiaAudio.Instance?.PlayMutagenicFrenzyStart();
            }
        }

        public bool ConsumeMutagenicByLeviathan(Vector3 leviathanPos)
        {
            if (!_mutagenicActive) return false;
            _mutagenicActive = false;
            _mutagenicStepIndex = 1;
            _mutagenicRollTimer = MutagenicRollInterval;
            _mutagenicConsumeTargetPos = leviathanPos;
            if (_mutagenicIsEra3 && _mutagenicE3VisualRoot != null && _mutagenicGo != null)
            {
                _mutagenicConsumeTimer = 0.65f;
                EmitRelicConsumeTrail(leviathanPos);
            }
            else if (_mutagenicGo != null)
            {
                _mutagenicGo.SetActive(false);
            }

            PrimordiaAudio.Instance?.PlayLeviathanMutagenicDevour();
            ShockwavePulseEffect.Instance?.SpawnMetamorphosisFlash(_mutagenicPos, PrimordiaPalette.Hex("#FF4AD8"));
            MutagenicBannerRequested?.Invoke(
                Primordia.Core.LocalizationManager.Get("toast.leviathan_stole_title"),
                Primordia.Core.LocalizationManager.Get("toast.leviathan_stole_desc"),
                PrimordiaPalette.PredatorCrimson);
            return true;
        }

        private void EmitRelicConsumeTrail(Vector3 targetPos)
        {
            if (_mutagenicE3Ps == null) return;
            Vector3 toTarget = (targetPos - _mutagenicPos);
            toTarget.y = 0.4f;
            if (toTarget.sqrMagnitude > 0.01f) toTarget.Normalize();
            var ep = new ParticleSystem.EmitParams
            {
                position = _mutagenicPos + Vector3.up * 0.85f,
                velocity = toTarget * 4.5f,
                startSize = 0.36f,
                startLifetime = 0.65f
            };
            for (int k = 0; k < 8; k++)
            {
                ep.position = _mutagenicPos + Vector3.up * (0.4f + k * 0.14f) + toTarget * (k * 0.18f);
                _mutagenicE3Ps.Emit(ep, 1);
            }
        }

        private void UpdateMutagenicE3ActiveVisual(float emerge01, float t)
        {
            if (_mutagenicE3VisualRoot == null || _mutagenicE3VisualRoot.childCount == 0) return;
            float u = Mathf.Clamp01(emerge01);
            float eased = 1f - Mathf.Pow(1f - u, 3f);
            Transform relicTf = _mutagenicE3VisualRoot.GetChild(0);
            relicTf.localPosition = new Vector3(0f, Mathf.Lerp(-1.95f, -0.07f, eased), 0f);
            relicTf.localScale = Vector3.one * 2.35f;

            for (int r = 0; r < _mutagenicE3Roots.Length; r++)
            {
                if (_mutagenicE3Roots[r] == null) continue;
                float rg = 1f - Mathf.Pow(1f - Mathf.Clamp01((u - r * 0.06f) / 0.72f), 2f);
                float baseAng = r * (Mathf.PI * 2f / _mutagenicE3Roots.Length);
                float coilAng = baseAng + Mathf.Lerp(-0.35f, 0.48f, rg);
                float dist = Mathf.Lerp(1.05f, 0.56f, rg);
                _mutagenicE3Roots[r].localPosition = new Vector3(Mathf.Cos(coilAng) * dist, 0.38f * rg, Mathf.Sin(coilAng) * dist);
                _mutagenicE3Roots[r].localRotation = Quaternion.Euler(Mathf.Lerp(45f, 24f, rg), -coilAng * Mathf.Rad2Deg, 32f * rg);
                _mutagenicE3Roots[r].localScale = new Vector3(0.17f * rg, 1.05f * rg, 0.17f * rg);
            }

            float pulse = 0.5f + 0.5f * Mathf.Sin(t * 2.1f);
            Color emCol = Color.Lerp(new Color(2.25f, 2.48f, 2.62f, 1f), new Color(2.95f, 2.82f, 2.90f, 1f), pulse) * eased;
            if (_mutagenicE3Mpb == null) _mutagenicE3Mpb = new MaterialPropertyBlock();
            _mutagenicE3Mpb.SetColor("_EmissionColor", emCol);
            _mutagenicE3Mpb.SetColor("_BaseColor", Color.Lerp(new Color(0.84f, 0.88f, 0.90f, 1f), Color.white, pulse * 0.45f));
            if (_mutagenicE3Renderers != null)
            {
                for (int i = 0; i < _mutagenicE3Renderers.Length; i++)
                    if (_mutagenicE3Renderers[i] != null) _mutagenicE3Renderers[i].SetPropertyBlock(_mutagenicE3Mpb);
            }
        }

        private void UpdateMutagenicE3ConsumeVisual(float consume01)
        {
            if (_mutagenicE3VisualRoot == null || _mutagenicE3VisualRoot.childCount == 0) return;
            float u = Mathf.Clamp01(consume01);
            float easeIn = u * u;
            Transform relicTf = _mutagenicE3VisualRoot.GetChild(0);
            relicTf.localPosition = new Vector3(0f, Mathf.Lerp(-0.07f, -2.10f, easeIn), 0f);
            relicTf.localScale = Vector3.one * (2.35f * Mathf.Lerp(1f, 0.45f, easeIn));

            for (int r = 0; r < _mutagenicE3Roots.Length; r++)
            {
                if (_mutagenicE3Roots[r] == null) continue;
                float rg = 1f - u;
                float baseAng = r * (Mathf.PI * 2f / _mutagenicE3Roots.Length);
                float coilAng = baseAng + Mathf.Lerp(0.48f, -0.30f, u);
                float dist = Mathf.Lerp(0.56f, 1.15f, u);
                _mutagenicE3Roots[r].localPosition = new Vector3(Mathf.Cos(coilAng) * dist, 0.35f * rg, Mathf.Sin(coilAng) * dist);
                _mutagenicE3Roots[r].localScale = new Vector3(0.17f * rg, 1.05f * rg, 0.17f * rg);
            }

            _mutagenicE3Mpb.SetColor("_EmissionColor", new Color(0.20f, 0.72f, 0.70f, 1f) * Mathf.Max(0f, (1f - u * 1.5f) * 0.45f));
            for (int i = 0; i < _mutagenicE3Renderers.Length; i++)
                if (_mutagenicE3Renderers[i] != null) _mutagenicE3Renderers[i].SetPropertyBlock(_mutagenicE3Mpb);
        }

        // ------------------------------------------------------------------ 3 Micro-Eventos Dinamicos

        public void TriggerNutrientCystEvent() => TriggerNutrientCystInternal(null);
        public void TriggerSporeCurrentEvent() => TriggerSporeCurrentInternal(null);
        public void TriggerDetritusFallEvent() => TriggerDetritusFallInternal(null);

        public Vector3 CurrentCystPosDebug => _cystPos;
        public bool IsCystActiveDebug => _cystActive;
        public void SpawnCystAtPosForQADebug(Vector3 worldPos)
        {
            ScaleRig activeRig = ScaleSpaceManager.Instance != null ? ScaleSpaceManager.Instance.ActiveRig : null;
            ScaleConfig cfg = activeRig != null ? activeRig.Config : null;
            TriggerNutrientCystInternal(null);
            bool isEra3 = cfg != null && cfg.scaleIndex >= 3;
            float baseH = cfg != null ? cfg.playPlaneHeight : 0.35f;
            _cystPos = isEra3
                ? new Vector3(worldPos.x, baseH + TerrainRelief.SampleHeight(worldPos.x, worldPos.z), worldPos.z)
                : new Vector3(worldPos.x, baseH + 0.55f, worldPos.z);
            _cystDrainTimer = 0f;
            if (_cystGo != null)
                _cystGo.transform.position = _cystPos;
        }

        public bool TryTriggerEventWithCooldown(EcosystemEventType type)
        {
            if (IsGlobalEventCooldownActive) return false;
            switch (type)
            {
                case EcosystemEventType.NutrientCyst:
                    TriggerNutrientCystInternal(null);
                    return true;
                case EcosystemEventType.SporeCurrent:
                    if (ScaleSpaceManager.Instance != null && ScaleSpaceManager.Instance.ActiveScaleIndex >= 3) return false;
                    TriggerSporeCurrentInternal(null);
                    return true;
                case EcosystemEventType.DetritusFall:
                    TriggerDetritusFallInternal(null);
                    return true;
                default:
                    return false;
            }
        }

        public bool TrySpawnCatalyticWithCooldown()
        {
            if (IsGlobalEventCooldownActive) return false;
            SpawnCatalyticEnzyme(nearPlayerForDebug: false);
            return true;
        }

        public bool TrySpawnMutagenicWithCooldown()
        {
            if (IsGlobalEventCooldownActive) return false;
            SpawnMutagenicNucleus();
            return true;
        }

        private Vector3 TriggerNutrientCystInternal(Vector3? farFromPoint)
        {
            ScaleRig activeRig = ScaleSpaceManager.Instance != null ? ScaleSpaceManager.Instance.ActiveRig : null;
            ScaleConfig cfg = activeRig != null ? activeRig.Config : null;
            if (cfg == null) return Vector3.zero;

            EnsureVisuals();
            bool isEra3 = cfg.scaleIndex >= 3;
            if (isEra3 && _detritusDustPs != null)
            {
                var dm = _detritusDustPs.main;
                dm.maxParticles = 24;
            }
            Vector3 pt = PickEventPoint(cfg, farFromPoint, DualEventMinSeparation);
            _cystPos = isEra3
                ? new Vector3(pt.x, cfg.playPlaneHeight + TerrainRelief.SampleHeight(pt.x, pt.z), pt.z)
                : new Vector3(pt.x, cfg.playPlaneHeight + 0.55f, pt.z);
            _cystDrainTimer = 0f;
            _cystRemainingLife = 45f;
            _cystActive = true;
            _cystConsumeTimer = 0f;
            _cystConsumeBurst = false;
            _cystIsEra3 = isEra3 && _cystE3VisualRoot != null;
            _cystEmergeTimer = _cystIsEra3 ? 0.85f : 0f;
            _cystOrder = ++_eventOrderCounter;

            _cystGo.transform.position = _cystPos;
            _cystGo.transform.rotation = _cystIsEra3 ? Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f) : Quaternion.identity;
            _cystGo.transform.localScale = _cystIsEra3 ? Vector3.one : Vector3.one * (cfg.scaleIndex >= 2 ? 1.35f : 1.0f);
            if (_cystLegacyVisualGo != null) _cystLegacyVisualGo.SetActive(!_cystIsEra3);
            if (_cystE3VisualRoot != null)
            {
                _cystE3VisualRoot.gameObject.SetActive(_cystIsEra3);
                if (_cystIsEra3)
                {
                    UpdateSporePodE3ActiveVisual(0f, 0f, Time.time);
                    if (_cystE3Ps != null)
                    {
                        _cystE3PsEm.rateOverTime = 7.5f;
                        _cystE3Ps.Emit(10);
                    }
                }
            }
            _cystGo.SetActive(true);
            _globalEventCooldownRemaining = Mathf.Max(_globalEventCooldownRemaining, minSecondsBetweenEvents);

            PrimordiaAudio.Instance?.PlayEventAlert();
            BiologicalCodex.Discover("f_cyst");
            EventStarted?.Invoke(EcosystemEventType.NutrientCyst);
            DiscoverySpotlightManager.Instance?.RequestDiscovery("Event_NutrientCyst", _cystGo.transform);
            return _cystPos;
        }

        private Vector3 TriggerSporeCurrentInternal(Vector3? farFromPoint)
        {
            ScaleRig activeRig = ScaleSpaceManager.Instance != null ? ScaleSpaceManager.Instance.ActiveRig : null;
            ScaleConfig cfg = activeRig != null ? activeRig.Config : null;
            if (cfg == null) return Vector3.zero;
            if (cfg.scaleIndex >= 3)
                return Vector3.zero;

            EnsureVisuals();
            float startAng = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            float r = cfg.zone2Radius * 0.92f;
            if (farFromPoint.HasValue)
            {
                float awayAng = Mathf.Atan2(-farFromPoint.Value.z, -farFromPoint.Value.x);
                startAng = awayAng + UnityEngine.Random.Range(-0.55f, 0.55f);
            }
            float endAng = startAng + UnityEngine.Random.Range(2.0f, 3.3f);
            _streamStart = new Vector3(Mathf.Cos(startAng) * r, cfg.playPlaneHeight, Mathf.Sin(startAng) * r);
            _streamEnd = new Vector3(Mathf.Cos(endAng) * r, cfg.playPlaneHeight, Mathf.Sin(endAng) * r);
            float midAng = (startAng + endAng) * 0.5f + 0.45f;
            _streamControl = new Vector3(Mathf.Cos(midAng) * (cfg.zone1Radius * 0.65f), cfg.playPlaneHeight, Mathf.Sin(midAng) * (cfg.zone1Radius * 0.65f));

            _streamElapsed = 0f;
            _streamSpawnTimer = 0f;
            _sporeActive = true;
            _sporeOrder = ++_eventOrderCounter;
            for (int rb = 0; rb < _streamRibbons.Length; rb++)
                if (_streamRibbons[rb] != null) _streamRibbons[rb].gameObject.SetActive(true);
            if (_sporeSpotlightAnchor != null)
            {
                _sporeSpotlightAnchor.position = EvaluateQuadratic(_streamStart, _streamControl, _streamEnd, 0.25f);
                _sporeSpotlightAnchor.gameObject.SetActive(true);
            }
            UpdateSporeCurrentRibbons();
            _globalEventCooldownRemaining = Mathf.Max(_globalEventCooldownRemaining, minSecondsBetweenEvents);

            PrimordiaAudio.Instance?.PlayEventAlert();
            BiologicalCodex.Discover("f_spore_current");
            EventStarted?.Invoke(EcosystemEventType.SporeCurrent);
            DiscoverySpotlightManager.Instance?.RequestDiscovery("Event_SporeCurrent", _sporeSpotlightAnchor);
            return _streamStart;
        }

        private Vector3 TriggerDetritusFallInternal(Vector3? farFromPoint)
        {
            ScaleRig activeRig = ScaleSpaceManager.Instance != null ? ScaleSpaceManager.Instance.ActiveRig : null;
            ScaleConfig cfg = activeRig != null ? activeRig.Config : null;
            if (cfg == null) return Vector3.zero;

            EnsureVisuals();
            bool isEra3 = cfg.scaleIndex >= 3;
            if (isEra3 && _detritusDustPs != null)
            {
                var dm = _detritusDustPs.main;
                dm.maxParticles = 24;
            }
            Vector3 pt = PickEventPoint(cfg, farFromPoint, DualEventMinSeparation);
            _detritusPos = new Vector3(pt.x, cfg.playPlaneHeight + (isEra3 ? TerrainRelief.SampleHeight(pt.x, pt.z) : 0f), pt.z);
            _detritusIsEra3 = isEra3 && _detritusE3VisualRoot != null;
            _detritusFallingTimer = _detritusIsEra3 ? 0f : DetritusDropDuration;
            _detritusEmergeTimer = _detritusIsEra3 ? 0.90f : 0f;
            _detritusConsumeTimer = 0f;
            _detritusRemaining = DetritusActiveDuration;
            _detritusWaveTimer = _detritusIsEra3 ? 0.45f : 0.25f;
            _detritusActive = true;
            _detritusDiscoveredThisSpawn = false;
            _detritusOrder = ++_eventOrderCounter;

            _detritusRoot.transform.position = _detritusPos;
            _detritusRoot.transform.rotation = _detritusIsEra3 ? Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f) : Quaternion.identity;
            if (_detritusLegacyVisualGo != null) _detritusLegacyVisualGo.SetActive(!_detritusIsEra3);
            if (_detritusE3VisualRoot != null)
            {
                _detritusE3VisualRoot.gameObject.SetActive(_detritusIsEra3);
                if (_detritusIsEra3)
                {
                    UpdateDetritusE3ActiveVisual(0f, 1f, Time.time);
                    if (_detritusE3Ps != null)
                    {
                        _detritusE3PsEm.rateOverTime = 6.5f;
                        _detritusE3Ps.Emit(20);
                    }
                    ShockwavePulseEffect.Instance?.SpawnPulse(_detritusPos, 6.4f);
                    PrimordiaAudio.Instance?.PlayDetritusImpact();
                    ResourceNodeManager.Instance?.SpawnBurstNodesAround(_detritusPos, 6, minTier: 2, maxTier: 3, spreadRadius: 4.5f);
                }
            }
            if (!_detritusIsEra3)
            {
                _detritusMassTf.localPosition = new Vector3(0f, 13.5f, 0f);
                _detritusMassTf.localScale = Vector3.one * (cfg.scaleIndex >= 2 ? 1.32f : 1.0f);
                _detritusShadowTf.localScale = Vector3.one * 0.45f;
            }
            _detritusRoot.SetActive(true);
            _globalEventCooldownRemaining = Mathf.Max(_globalEventCooldownRemaining, minSecondsBetweenEvents);

            PrimordiaAudio.Instance?.PlayEventAlert();
            EventStarted?.Invoke(EcosystemEventType.DetritusFall);
            DiscoverySpotlightManager.Instance?.RequestDiscovery("Event_DetritusFall", _detritusRoot.transform);
            return _detritusPos;
        }

        private void UpdateCystEvent(float dt)
        {
            if (_cystGo == null) return;

            if (!_cystActive)
            {
                if (_cystConsumeTimer > 0f)
                {
                    _cystConsumeTimer = Mathf.Max(0f, _cystConsumeTimer - dt);
                    float cT = 1f - (_cystConsumeTimer / 0.65f);
                    UpdateSporePodE3ConsumeVisual(cT, _cystConsumeBurst);
                    if (_cystConsumeTimer <= 0f)
                        _cystGo.SetActive(false);
                }
                return;
            }

            _cystRemainingLife -= dt;
            if (_cystRemainingLife <= 0f)
            {
                _cystActive = false;
                if (_cystIsEra3 && _cystE3VisualRoot != null)
                {
                    _cystConsumeTimer = 0.55f;
                    _cystConsumeBurst = false;
                    if (_cystE3Ps != null) _cystE3PsEm.rateOverTime = 0f;
                }
                else
                {
                    _cystGo.SetActive(false);
                }
                return;
            }

            PlayerOrganismController pc = PlayerOrganismController.Instance;
            float absR = EconomyManager.Instance != null ? EconomyManager.Instance.AbsorptionRadius : 2.4f;
            float triggerDist = absR + 1.4f;

            bool draining = false;
            if (pc != null)
            {
                float d = Vector2.Distance(new Vector2(pc.transform.position.x, pc.transform.position.z), new Vector2(_cystPos.x, _cystPos.z));
                draining = d <= triggerDist;
            }

            if (draining)
                _cystDrainTimer += dt;
            else
                _cystDrainTimer = Mathf.Max(0f, _cystDrainTimer - dt * 0.35f);

            float prog = Mathf.Clamp01(_cystDrainTimer / CystDrainDuration);
            if (draining)
            {
                _drainAudioTimer -= dt;
                if (_drainAudioTimer <= 0f)
                {
                    _drainAudioTimer = 0.28f;
                    PrimordiaAudio.Instance?.PlayCystDrainPulse(prog);
                }
            }
            else
            {
                _drainAudioTimer = 0f;
            }

            if (_cystIsEra3 && _cystE3VisualRoot != null)
            {
                _cystEmergeTimer = Mathf.Max(0f, _cystEmergeTimer - dt);
                float emerge01 = 1f - (_cystEmergeTimer / 0.85f);
                UpdateSporePodE3ActiveVisual(emerge01, prog, Time.time);

                if (_cystE3Ps != null)
                    _cystE3PsEm.rateOverTime = Mathf.Lerp(6.5f, 12.5f, prog);

                if (_drainRingTf != null)
                {
                    float ringR = Mathf.Lerp(2.45f, 1.55f, prog);
                    _drainRingTf.localPosition = new Vector3(0f, 0.05f, 0f);
                    _drainRingTf.localScale = new Vector3(ringR, 1f, ringR);
                    _ringMpb.SetFloat("_ToxicPulse", 0.05f);
                    _ringMpb.SetFloat("_FlowBoost", 0.14f + prog * 0.28f);
                    _drainRingMr.SetPropertyBlock(_ringMpb);
                }
            }
            else
            {
                float pulseSpeed = Mathf.Lerp(2.4f, 11.0f, prog);
                float scalePulse = 1f + Mathf.Sin(Time.time * pulseSpeed) * (0.06f + prog * 0.12f);
                ScaleConfig cfg = ScaleSpaceManager.Instance?.ActiveRig?.Config;
                float baseScale = cfg != null && cfg.scaleIndex >= 2 ? 1.35f : 1.0f;
                _cystGo.transform.localScale = Vector3.one * (baseScale * scalePulse);
                _cystGo.transform.Rotate(Vector3.up, dt * Mathf.Lerp(18f, 95f, prog), Space.World);

                Color cTint = Color.Lerp(PrimordiaPalette.Hex("#F59E0B"), PrimordiaPalette.S1BioEmerald, prog);
                _cystMpb.SetColor("_InstanceTint", cTint);
                _cystMpb.SetFloat("_InstanceBoost", 0.35f + prog * 0.75f);
                _cystMr.SetPropertyBlock(_cystMpb);
                Color poreTint = Color.Lerp(PrimordiaPalette.AnomalocarisGold, PrimordiaPalette.S1BioCyan, 0.45f + 0.45f * Mathf.Sin(Time.time * 5.2f));
                _cystMpb.SetColor("_InstanceTint", poreTint);
                _cystMpb.SetFloat("_InstanceBoost", 0.72f + prog * 0.55f);
                for (int p = 0; p < _cystPoreMrs.Count; p++)
                    if (_cystPoreMrs[p] != null) _cystPoreMrs[p].SetPropertyBlock(_cystMpb);

                if (_drainRingTf != null)
                {
                    float ringR = Mathf.Lerp(2.8f, 1.8f, prog);
                    _drainRingTf.localPosition = new Vector3(0f, -0.45f, 0f);
                    _drainRingTf.localScale = new Vector3(ringR, 1f, ringR);
                    _ringMpb.SetFloat("_ToxicPulse", draining ? 0f : 0.45f);
                    _ringMpb.SetFloat("_FlowBoost", prog);
                    _drainRingMr.SetPropertyBlock(_ringMpb);
                }
            }

            if (_cystDrainTimer >= CystDrainDuration)
            {
                _cystActive = false;
                if (_cystIsEra3 && _cystE3VisualRoot != null)
                {
                    _cystConsumeTimer = 0.65f;
                    _cystConsumeBurst = true;
                    if (_cystE3Ps != null)
                    {
                        _cystE3PsEm.rateOverTime = 0f;
                        _cystE3Ps.Emit(18);
                    }
                }
                else
                {
                    _cystGo.SetActive(false);
                }

                ShockwavePulseEffect.Instance?.SpawnPulse(_cystPos, 8.5f);
                PrimordiaAudio.Instance?.PlayCystBurst();
                EconomyManager eco = EconomyManager.Instance;
                if (eco != null)
                {
                    double cystMult = _cystIsEra3 ? 4.5 : 3.5;
                    double gained = eco.CollectResource(3, _cystPos, collectedByPlayer: true, extraMultiplier: cystMult, isColossalSource: true);
                    ResourceNodeManager.Instance?.EmitExternalResourcePopup(gained, _cystPos + Vector3.up * 0.85f, 3);
                }
                ResourceNodeManager.Instance?.SpawnBurstNodesAround(_cystPos, 20, minTier: 2, maxTier: 3, spreadRadius: 5.5f, allowNearPlayer: true);
            }
        }

        private void UpdateSporePodE3ActiveVisual(float emerge01, float prog, float t)
        {
            if (_cystE3VisualRoot == null) return;
            float u = Mathf.Clamp01(emerge01);
            float baseScale = 2.45f;
            if (u < 1f)
            {
                float eased = 1f - Mathf.Pow(1f - u, 3f);
                float squashXZ = Mathf.Lerp(0.18f, 1.0f, eased) + Mathf.Sin(u * Mathf.PI) * 0.16f;
                float stretchY = Mathf.Lerp(0.18f, 1.0f, eased) - Mathf.Sin(u * Mathf.PI) * 0.12f;
                _cystE3VisualRoot.localPosition = new Vector3(0f, Mathf.Lerp(-1.05f, -0.05f, eased), 0f);
                _cystE3VisualRoot.localScale = new Vector3(baseScale * squashXZ, baseScale * stretchY, baseScale * squashXZ);
            }
            else
            {
                float breathSpeed = Mathf.Lerp(2.3f, 6.2f, prog);
                float breath = Mathf.Sin(t * breathSpeed) * (0.055f + prog * 0.065f);
                _cystE3VisualRoot.localPosition = new Vector3(0f, -0.05f, 0f);
                _cystE3VisualRoot.localScale = new Vector3(baseScale * (1f + breath), baseScale * (1f - breath * 0.75f), baseScale * (1f + breath));
            }
            float emPulse = 0.5f + 0.5f * Mathf.Sin(t * 2.8f);
            Color emCol = Color.Lerp(new Color(2.20f, 2.55f, 2.70f, 1f), new Color(2.80f, 2.90f, 2.95f, 1f), Mathf.Max(emPulse * 0.7f, prog)) * Mathf.Clamp01(u * 1.4f);
            _cystE3Mpb.SetColor("_EmissionColor", emCol);
            for (int i = 0; i < _cystE3Renderers.Length; i++)
                if (_cystE3Renderers[i] != null) _cystE3Renderers[i].SetPropertyBlock(_cystE3Mpb);
        }

        private void UpdateSporePodE3ConsumeVisual(float consume01, bool withBurst)
        {
            if (_cystE3VisualRoot == null) return;
            float u = Mathf.Clamp01(consume01);
            float baseScale = 2.45f;
            if (withBurst && u < 0.28f)
            {
                float swellT = u / 0.28f;
                float sc = baseScale * Mathf.Lerp(1.0f, 1.24f, swellT);
                _cystE3VisualRoot.localPosition = new Vector3(0f, -0.05f, 0f);
                _cystE3VisualRoot.localScale = new Vector3(sc, sc * 0.94f, sc);
            }
            else
            {
                float defT = withBurst ? (u - 0.28f) / 0.72f : u;
                float e = defT * defT;
                float sxz = Mathf.Lerp(withBurst ? 1.24f : 1.0f, 0.12f, e);
                float sy = Mathf.Lerp(withBurst ? 1.16f : 1.0f, 0.06f, e);
                _cystE3VisualRoot.localPosition = new Vector3(0f, Mathf.Lerp(-0.05f, -0.85f, e), 0f);
                _cystE3VisualRoot.localScale = new Vector3(baseScale * sxz, baseScale * sy, baseScale * sxz);
            }
        }

        private void UpdateSporeCurrentEvent(float dt)
        {
            _streamElapsed += dt;
            if (_streamElapsed >= SporeCurrentDuration)
            {
                _sporeActive = false;
                for (int r = 0; r < _streamRibbons.Length; r++)
                    if (_streamRibbons[r] != null) _streamRibbons[r].gameObject.SetActive(false);
                if (_sporeSpotlightAnchor != null) _sporeSpotlightAnchor.gameObject.SetActive(false);
                return;
            }

            if (_sporeSpotlightAnchor != null)
            {
                float anchorU = Mathf.Clamp01((_streamElapsed / SporeCurrentDuration) * 0.35f + 0.12f);
                _sporeSpotlightAnchor.position = EvaluateQuadratic(_streamStart, _streamControl, _streamEnd, anchorU);
            }

            UpdateSporeCurrentRibbons();

            _streamSpawnTimer -= dt;
            if (_streamSpawnTimer <= 0f)
            {
                _streamSpawnTimer = 0.45f;
                float u = Mathf.Clamp01(_streamElapsed / SporeCurrentDuration);
                Vector3 pos = EvaluateQuadratic(_streamStart, _streamControl, _streamEnd, Mathf.Clamp01(u * 0.35f));
                Vector3 nextPos = EvaluateQuadratic(_streamStart, _streamControl, _streamEnd, Mathf.Clamp01(u * 0.35f + 0.08f));
                Vector3 tangent = (nextPos - pos).normalized;
                if (tangent.sqrMagnitude < 0.01f) tangent = (_streamEnd - _streamStart).normalized;

                Vector3 jitter = new Vector3(UnityEngine.Random.Range(-1.1f, 1.1f), 0f, UnityEngine.Random.Range(-1.1f, 1.1f));
                int tier = UnityEngine.Random.value < 0.35f ? 2 : 1;
                ResourceNodeManager.Instance?.SpawnCurrentSpore(pos + jitter, tangent * 4.2f, 9.5f, tier);
            }
        }

        private void UpdateSporeCurrentRibbons()
        {
            if (_streamRibbonMat != null)
            {
                float uLife = 1f - Mathf.Clamp01(_streamElapsed / SporeCurrentDuration);
                Color rc = Color.Lerp(PrimordiaPalette.S1BioCyan, PrimordiaPalette.S1BioEmerald, 0.5f + 0.5f * Mathf.Sin(Time.time * 2.8f));
                rc.a = Mathf.Clamp01(uLife * 1.4f) * 0.48f;
                _streamRibbonMat.SetColor("_BaseColor", rc);
            }

            for (int r = 0; r < _streamRibbons.Length; r++)
            {
                LineRenderer lr = _streamRibbons[r];
                if (lr == null) continue;
                int count = lr.positionCount;
                float latOffset = (r - 1) * 1.15f;
                for (int i = 0; i < count; i++)
                {
                    float frac = i / (float)(count - 1);
                    Vector3 p = EvaluateQuadratic(_streamStart, _streamControl, _streamEnd, frac);
                    Vector3 pNext = EvaluateQuadratic(_streamStart, _streamControl, _streamEnd, Mathf.Min(1f, frac + 0.04f));
                    Vector3 tangent = (pNext - p);
                    tangent.y = 0f;
                    Vector3 side = tangent.sqrMagnitude > 0.0001f ? Vector3.Cross(Vector3.up, tangent.normalized) : Vector3.right;
                    float wave = Mathf.Sin(frac * 10f - Time.time * 4.4f + r * 2.1f) * 0.65f * Mathf.Sin(frac * Mathf.PI);
                    p += side * (latOffset + wave);
                    p.y += 0.14f + Mathf.Cos(frac * 8f - Time.time * 3.0f + r) * 0.06f;
                    lr.SetPosition(i, p);
                }
            }
        }

        public void SpawnAllFiveEventsShowcaseDebug()
        {
            ScaleConfig cfg = ScaleSpaceManager.Instance?.ActiveRig?.Config;
            if (cfg == null) return;
            EnsureVisuals();
            PlayerOrganismController pc = PlayerOrganismController.Instance;
            Vector3 c = pc != null ? pc.transform.position : Vector3.zero;
            Vector3 fwd = pc != null ? pc.transform.forward : Vector3.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
            fwd.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
            float y = cfg.playPlaneHeight;

            // 1. Nucleo Mutagenico (izquierda-frente)
            _mutagenicPos = c + fwd * 5.2f - right * 5.0f;
            _mutagenicPos.y = y + 0.55f;
            _mutagenicActive = true;
            _mutagenicGo.transform.position = _mutagenicPos;
            _mutagenicGo.SetActive(true);

            // 2. Enzima Catalitica (izquierda-centro)
            _catalyticPos = c + fwd * 5.6f - right * 2.4f;
            _catalyticPos.y = y + 0.56f;
            _catalyticActive = true;
            _catalyticGo.transform.position = _catalyticPos;
            _catalyticGo.SetActive(true);

            // 3. Quiste Multi-Lobulado (centro)
            _cystPos = c + fwd * 6.0f;
            _cystPos.y = y + 0.55f;
            _cystDrainTimer = 0.6f;
            _cystRemainingLife = 40f;
            _cystActive = true;
            _cystOrder = ++_eventOrderCounter;
            _cystGo.transform.position = _cystPos;
            _cystGo.SetActive(true);

            // 4. Caida de Detrito aterrizada (derecha-centro)
            bool era3Showcase = cfg.scaleIndex >= 3;
            _detritusPos = c + fwd * 5.6f + right * 2.8f;
            _detritusPos.y = era3Showcase ? (y + TerrainRelief.SampleHeight(_detritusPos.x, _detritusPos.z)) : y;
            _detritusIsEra3 = era3Showcase && _detritusE3VisualRoot != null;
            _detritusFallingTimer = 0f;
            _detritusEmergeTimer = 0f;
            _detritusConsumeTimer = 0f;
            _detritusRemaining = DetritusActiveDuration;
            _detritusWaveTimer = 99f;
            _detritusActive = true;
            _detritusOrder = ++_eventOrderCounter;
            _detritusRoot.transform.position = _detritusPos;
            if (_detritusLegacyVisualGo != null) _detritusLegacyVisualGo.SetActive(!_detritusIsEra3);
            if (_detritusE3VisualRoot != null)
            {
                _detritusE3VisualRoot.gameObject.SetActive(_detritusIsEra3);
                if (_detritusIsEra3) UpdateDetritusE3ActiveVisual(1f, 1f, Time.time);
            }
            if (!_detritusIsEra3) _detritusMassTf.localPosition = new Vector3(0f, 0.42f, 0f);
            _detritusRoot.SetActive(true);

            // 5. Corriente de Esporas + espora cometa (fondo cruzando)
            _streamStart = c + fwd * 8.4f - right * 6.0f;
            _streamStart.y = y;
            _streamControl = c + fwd * 9.5f;
            _streamControl.y = y;
            _streamEnd = c + fwd * 8.2f + right * 6.0f;
            _streamEnd.y = y;
            _streamElapsed = 0f;
            _streamSpawnTimer = 0f;
            _sporeActive = true;
            _sporeOrder = ++_eventOrderCounter;
            for (int r = 0; r < _streamRibbons.Length; r++)
                if (_streamRibbons[r] != null) _streamRibbons[r].gameObject.SetActive(true);
            UpdateSporeCurrentRibbons();
            Vector3 sporeDir = (_streamEnd - _streamStart).normalized;
            ResourceNodeManager.Instance?.SpawnCurrentSpore(_streamStart + right * 3.5f, sporeDir * 2.8f, 9.5f, 2);
            ResourceNodeManager.Instance?.SpawnCurrentSpore(_streamStart + right * 5.5f, sporeDir * 2.8f, 9.5f, 1);
        }

        private void UpdateDetritusFallEvent(float dt)
        {
            if (_detritusRoot == null) return;

            if (_detritusIsEra3 && _detritusE3VisualRoot != null)
            {
                if (!_detritusActive)
                {
                    if (_detritusConsumeTimer > 0f)
                    {
                        _detritusConsumeTimer = Mathf.Max(0f, _detritusConsumeTimer - dt);
                        float cT = 1f - (_detritusConsumeTimer / 0.70f);
                        UpdateDetritusE3ConsumeVisual(cT);
                        if (_detritusConsumeTimer <= 0f)
                            _detritusRoot.SetActive(false);
                    }
                    return;
                }

                _detritusRemaining -= dt;
                if (_detritusRemaining <= 0f)
                {
                    _detritusActive = false;
                    _detritusConsumeTimer = 0.70f;
                    if (_detritusE3Ps != null) _detritusE3PsEm.rateOverTime = 0f;
                    return;
                }

                _detritusEmergeTimer = Mathf.Max(0f, _detritusEmergeTimer - dt);
                float emerge01 = 1f - (_detritusEmergeTimer / 0.90f);
                float e3LifeFrac = Mathf.Clamp01(_detritusRemaining / DetritusActiveDuration);
                UpdateDetritusE3ActiveVisual(emerge01, e3LifeFrac, Time.time);

                if (!_detritusDiscoveredThisSpawn && PlayerOrganismController.Instance != null)
                {
                    float distPlayer = Vector2.Distance(
                        new Vector2(PlayerOrganismController.Instance.transform.position.x, PlayerOrganismController.Instance.transform.position.z),
                        new Vector2(_detritusPos.x, _detritusPos.z));
                    float absR = EconomyManager.Instance != null ? EconomyManager.Instance.AbsorptionRadius : 2.4f;
                    if (distPlayer <= absR + 4.5f)
                    {
                        _detritusDiscoveredThisSpawn = true;
                        BiologicalCodex.Discover("f_detritus_fall");
                    }
                }

                _detritusWaveTimer -= dt;
                if (_detritusWaveTimer <= 0f)
                {
                    _detritusWaveTimer = DetritusWaveInterval;
                    ResourceNodeManager.Instance?.SpawnBurstNodesAround(_detritusPos, 5, minTier: 2, maxTier: 3, spreadRadius: 5.2f);
                }
                return;
            }

            ScaleConfig cfg = ScaleSpaceManager.Instance?.ActiveRig?.Config;
            float baseScale = cfg != null && cfg.scaleIndex >= 2 ? 1.32f : 1.0f;

            if (_detritusFallingTimer > 0f)
            {
                _detritusFallingTimer = Mathf.Max(0f, _detritusFallingTimer - dt);
                float dropT = 1f - Mathf.Clamp01(_detritusFallingTimer / DetritusDropDuration);
                float eased = dropT * dropT;
                _detritusMassTf.localPosition = new Vector3(0f, Mathf.Lerp(13.5f, 0.45f, eased), 0f);
                _detritusMassTf.Rotate(new Vector3(42f, 95f, 28f) * dt, Space.Self);
                _detritusMassTf.localScale = Vector3.one * baseScale;

                float shR = Mathf.Lerp(0.55f, 3.1f, eased);
                _detritusShadowTf.localScale = new Vector3(shR, 1f, shR);
                _detritusShadowMpb.SetFloat("_ToxicPulse", 0.65f);
                _detritusShadowMpb.SetFloat("_FlowBoost", 0.25f + dropT * 0.55f);
                _detritusShadowMr.SetPropertyBlock(_detritusShadowMpb);

                ApplyDetritusTint(0f, 1f);

                if (_detritusFallingTimer <= 0f)
                {
                    ShockwavePulseEffect.Instance?.SpawnPulse(_detritusPos, 7.6f);
                    PrimordiaAudio.Instance?.PlayDetritusImpact();
                    ResourceNodeManager.Instance?.SpawnBurstNodesAround(_detritusPos, 7, minTier: 2, maxTier: 3, spreadRadius: 4.8f);
                }
                return;
            }

            _detritusRemaining -= dt;
            if (_detritusRemaining <= 0f)
            {
                _detritusActive = false;
                _detritusRoot.SetActive(false);
                return;
            }

            float lifeFrac = Mathf.Clamp01(_detritusRemaining / DetritusActiveDuration);
            float pulse = 1f + Mathf.Sin(Time.time * 4.2f) * 0.08f;
            float shrink = Mathf.Lerp(0.32f, 1.0f, lifeFrac);
            _detritusMassTf.localPosition = new Vector3(0f, 0.40f + Mathf.Sin(Time.time * 2.4f) * 0.08f, 0f);
            _detritusMassTf.localScale = Vector3.one * (baseScale * pulse * shrink);
            _detritusMassTf.Rotate(Vector3.up, dt * 16f, Space.World);

            float groundR = Mathf.Lerp(1.6f, 3.4f, lifeFrac);
            _detritusShadowTf.localScale = new Vector3(groundR, 1f, groundR);
            _detritusShadowMpb.SetFloat("_ToxicPulse", 0.35f);
            _detritusShadowMpb.SetFloat("_FlowBoost", 0.45f * lifeFrac);
            _detritusShadowMr.SetPropertyBlock(_detritusShadowMpb);

            ApplyDetritusTint(1f - lifeFrac, lifeFrac);

            if (!_detritusDiscoveredThisSpawn && PlayerOrganismController.Instance != null)
            {
                float distPlayer = Vector2.Distance(
                    new Vector2(PlayerOrganismController.Instance.transform.position.x, PlayerOrganismController.Instance.transform.position.z),
                    new Vector2(_detritusPos.x, _detritusPos.z));
                float absR = EconomyManager.Instance != null ? EconomyManager.Instance.AbsorptionRadius : 2.4f;
                if (distPlayer <= absR + 4.5f)
                {
                    _detritusDiscoveredThisSpawn = true;
                    BiologicalCodex.Discover("f_detritus_fall");
                }
            }

            _detritusWaveTimer -= dt;
            if (_detritusWaveTimer <= 0f)
            {
                _detritusWaveTimer = DetritusWaveInterval;
                ResourceNodeManager.Instance?.SpawnBurstNodesAround(_detritusPos, 5, minTier: 2, maxTier: 3, spreadRadius: 5.2f);
            }
        }

        private void UpdateDetritusE3ActiveVisual(float emerge01, float lifeFrac, float t)
        {
            if (_detritusE3VisualRoot == null) return;
            float u = Mathf.Clamp01(emerge01);
            float eased = 1f - Mathf.Pow(1f - u, 3f);

            if (_detritusE3RockTf != null)
            {
                _detritusE3RockTf.localPosition = new Vector3(0f, Mathf.Lerp(-1.15f, -0.04f, eased), 0f);
                _detritusE3RockTf.localScale = _detritusE3RockBaseScale * Mathf.Lerp(0.45f, 1.0f, eased);
            }

            _detritusE3RockMpb.Clear();
            _detritusE3RockMpb.SetColor("_BaseColor", new Color(0.95f, 0.92f, 0.86f, 1f));
            for (int i = 0; i < _detritusE3RockRenderers.Length; i++)
                if (_detritusE3RockRenderers[i] != null) _detritusE3RockRenderers[i].SetPropertyBlock(_detritusE3RockMpb);

            float pulse = 0.5f + 0.5f * Mathf.Sin(t * 2.8f);
            float breath = 1f + Mathf.Sin(t * 2.2f) * 0.05f * eased;
            float glowScale = eased * Mathf.Lerp(0.65f, 1.0f, lifeFrac);
            Color cyanHdr = new Color(0.32f, 2.05f, 2.35f, 1f);
            Color amberHdr = new Color(2.35f, 1.65f, 0.42f, 1f);

            for (int s = 0; s < _detritusE3Sprouts.Length; s++)
            {
                Transform st = _detritusE3Sprouts[s];
                if (st == null) continue;
                float sg = 1f - Mathf.Pow(1f - Mathf.Clamp01((u - s * 0.07f) / 0.65f), 2f);
                float baseS = _detritusE3SproutBaseScales[s] > 0.1f ? _detritusE3SproutBaseScales[s] : 0.62f;
                st.localScale = Vector3.one * (baseS * sg * breath);
            }

            for (int i = 0; i < _detritusE3SproutRenderers.Length; i++)
            {
                Renderer sr = _detritusE3SproutRenderers[i];
                if (sr == null) continue;
                Color targetEm = (i % 2 == 0)
                    ? Color.Lerp(cyanHdr * 0.85f, cyanHdr * 1.04f, pulse)
                    : Color.Lerp(amberHdr * 0.85f, amberHdr * 1.04f, pulse);
                _detritusE3SproutMpb.Clear();
                _detritusE3SproutMpb.SetColor("_EmissionColor", targetEm * glowScale);
                sr.SetPropertyBlock(_detritusE3SproutMpb);
            }
        }

        private void UpdateDetritusE3ConsumeVisual(float consume01)
        {
            if (_detritusE3VisualRoot == null) return;
            float u = Mathf.Clamp01(consume01);
            float easeIn = u * u;

            if (_detritusE3RockTf != null)
            {
                _detritusE3RockTf.localPosition = new Vector3(0f, Mathf.Lerp(-0.04f, -1.25f, easeIn), 0f);
                _detritusE3RockTf.localScale = _detritusE3RockBaseScale * Mathf.Lerp(1.0f, 0.35f, easeIn);
            }

            float sg = Mathf.Max(0.05f, 1f - easeIn);
            for (int s = 0; s < _detritusE3Sprouts.Length; s++)
            {
                if (_detritusE3Sprouts[s] == null) continue;
                float baseS = _detritusE3SproutBaseScales[s] > 0.1f ? _detritusE3SproutBaseScales[s] : 0.62f;
                _detritusE3Sprouts[s].localScale = Vector3.one * (baseS * sg);
            }

            _detritusE3SproutMpb.Clear();
            _detritusE3SproutMpb.SetColor("_EmissionColor", new Color(0.95f, 1.15f, 1.35f, 1f) * Mathf.Max(0f, 1f - u * 1.4f));
            for (int i = 0; i < _detritusE3SproutRenderers.Length; i++)
                if (_detritusE3SproutRenderers[i] != null) _detritusE3SproutRenderers[i].SetPropertyBlock(_detritusE3SproutMpb);
        }

        private void ApplyDetritusTint(float decayT, float lifeFrac)
        {
            Color rich = Color.Lerp(PrimordiaPalette.Hex("#8B4513"), PrimordiaPalette.Hex("#D97706"), 0.45f + 0.35f * Mathf.Sin(Time.time * 2.6f));
            Color dim = Color.Lerp(rich, PrimordiaPalette.Hex("#334155"), decayT * 0.50f);
            _detritusMassMpb.SetColor("_InstanceTint", dim);
            _detritusMassMpb.SetFloat("_InstanceBoost", 0.44f * lifeFrac);
            for (int i = 0; i < _detritusPieceMrs.Count; i++)
                if (_detritusPieceMrs[i] != null) _detritusPieceMrs[i].SetPropertyBlock(_detritusMassMpb);
        }

        private static Vector3 EvaluateQuadratic(Vector3 a, Vector3 b, Vector3 c, float t)
        {
            float omt = 1f - t;
            return omt * omt * a + 2f * omt * t * b + t * t * c;
        }
    }
}
