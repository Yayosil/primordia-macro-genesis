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

        private readonly List<Vector3> _leviathanPosBuffer = new List<Vector3>(4);
        private readonly List<ActiveEventSlotInfo> _internalSlotCache = new List<ActiveEventSlotInfo>(3);

        private int _eventOrderCounter;
        private float _nextEventCooldown;

        // 1) Quiste Nutritivo / Nodulo Algal
        private GameObject _cystGo;
        private MeshRenderer _cystMr;
        private Transform _drainRingTf;
        private MeshRenderer _drainRingMr;
        private MaterialPropertyBlock _cystMpb;
        private MaterialPropertyBlock _ringMpb;
        private bool _cystActive;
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

        // 3) Caida de Detrito / Sedimento Rico
        private GameObject _detritusRoot;
        private Transform _detritusMassTf;
        private Transform _detritusShadowTf;
        private MeshRenderer _detritusShadowMr;
        private readonly List<MeshRenderer> _detritusPieceMrs = new List<MeshRenderer>(6);
        private MaterialPropertyBlock _detritusMassMpb;
        private MaterialPropertyBlock _detritusShadowMpb;
        private bool _detritusActive;
        private int _detritusOrder;
        private Vector3 _detritusPos;
        private float _detritusFallingTimer;
        private float _detritusRemaining;
        private float _detritusWaveTimer;
        private bool _detritusDiscoveredThisSpawn;

        // Nucleo Mutagenico (carrera vs Leviatanes cada 30s: 10% -> 20% -> 40% -> 80%)
        private GameObject _mutagenicGo;
        private MeshRenderer _mutagenicMr;
        private Transform _mutagenicAuraTf;
        private MeshRenderer _mutagenicAuraMr;
        private ParticleSystem _mutagenicSporesPs;
        private MaterialPropertyBlock _mutagenicMpb;
        private MaterialPropertyBlock _mutagenicAuraMpb;
        private Material _mutagenicSporeMat;
        private bool _mutagenicActive;
        private Vector3 _mutagenicPos;
        private float _mutagenicRollTimer = MutagenicRollInterval;
        private int _mutagenicStepIndex;

        // Enzima Catalitica (x2 / x3 / x4 por 60s)
        private GameObject _catalyticGo;
        private Transform _catalyticCoreTf;
        private Transform _catalyticOrbitTf;
        private Transform _catalyticAuraTf;
        private MeshRenderer _catalyticAuraMr;
        private readonly List<MeshRenderer> _catalyticRenderers = new List<MeshRenderer>(5);
        private ParticleSystem _catalyticPs;
        private MaterialPropertyBlock _catalyticMpb;
        private MaterialPropertyBlock _catalyticAuraMpb;
        private bool _catalyticActive;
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
        public string MutagenicBannerText => "NÚCLEO MUTAGÉNICO DETECTADO · ¡ALCÁNZALO ANTES QUE LOS LEVIATANES!";

        public event Action<EcosystemEventType> EventStarted;
        public event Action DualEventStarted;
        public event Action<string, string, Color> MutagenicBannerRequested;
        public event Action<int, Vector3> CatalyticEnzymePickedUp;

        public void GetActiveEventSlots(List<ActiveEventSlotInfo> buffer)
        {
            buffer.Clear();
            int scale = ScaleSpaceManager.Instance != null ? ScaleSpaceManager.Instance.ActiveScaleIndex : 1;

            if (_cystActive)
            {
                string name = scale >= 2 ? "NÓDULO ALGAL GIGANTE" : "QUISTE NUTRITIVO";
                float prog = Mathf.Clamp01(_cystDrainTimer / CystDrainDuration);
                int pct = Mathf.RoundToInt(prog * 100f);
                buffer.Add(new ActiveEventSlotInfo
                {
                    Type = EcosystemEventType.NutrientCyst,
                    WorldPos = _cystPos,
                    ShortLabel = scale >= 2 ? "NÓDULO" : "QUISTE",
                    BannerText = pct > 0 ? $"EVENTO: {name} · DRENANDO ({pct}%)" : $"EVENTO: {name} · ACÉRCATE PARA DRENAR",
                    AccentColor = PrimordiaPalette.Hex("#FFD166"),
                    Progress01 = prog,
                    Order = _cystOrder
                });
            }

            if (_sporeActive)
            {
                float u = Mathf.Clamp01(_streamElapsed / SporeCurrentDuration);
                Vector3 pos = EvaluateQuadratic(_streamStart, _streamControl, _streamEnd, u);
                int sec = Mathf.CeilToInt(Mathf.Max(0f, SporeCurrentDuration - _streamElapsed));
                buffer.Add(new ActiveEventSlotInfo
                {
                    Type = EcosystemEventType.SporeCurrent,
                    WorldPos = pos,
                    ShortLabel = "ESPORAS",
                    BannerText = $"EVENTO: CORRIENTE DE ESPORAS · {sec}s",
                    AccentColor = PrimordiaPalette.UiAccentCyan,
                    Progress01 = 1f - u,
                    Order = _sporeOrder
                });
            }

            if (_detritusActive)
            {
                string detName = scale >= 2 ? "SEDIMENTO RICO / HOJARASCA" : "CAÍDA DE DETRITO ORGÁNICO";
                string shortLbl = scale >= 2 ? "SEDIMENTO" : "DETRITO";
                string text;
                float prog;
                if (_detritusFallingTimer > 0f)
                {
                    text = $"EVENTO: {detName} · CAYENDO...";
                    prog = 1f;
                }
                else
                {
                    int sec = Mathf.CeilToInt(Mathf.Max(0f, _detritusRemaining));
                    text = $"EVENTO: {detName} · {sec}s (CUIDADO CON DEPREDADORES)";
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
                return $"¡DOBLE EVENTO EN EL ECOSISTEMA! · {_internalSlotCache[0].ShortLabel} + {_internalSlotCache[1].ShortLabel}";
            }
        }

        private void Awake()
        {
            Instance = this;
            _cystMpb = new MaterialPropertyBlock();
            _ringMpb = new MaterialPropertyBlock();
            _detritusMassMpb = new MaterialPropertyBlock();
            _detritusShadowMpb = new MaterialPropertyBlock();
            _mutagenicMpb = new MaterialPropertyBlock();
            _mutagenicAuraMpb = new MaterialPropertyBlock();
            _catalyticMpb = new MaterialPropertyBlock();
            _catalyticAuraMpb = new MaterialPropertyBlock();
            _nextEventCooldown = UnityEngine.Random.Range(32f, 44f);
            _mutagenicRollTimer = MutagenicRollInterval;
            _catalyticRollTimer = CatalyticRollInterval;
        }

        private void OnDestroy()
        {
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
            Mesh sphereM = null)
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
            EnsureVisuals();
        }

        private void EnsureVisuals()
        {
            if (cystMesh == null) cystMesh = ProceduralMeshFactory.CreateCystSphereMesh(1.45f);
            if (drainRingMesh == null) drainRingMesh = ProceduralMeshFactory.CreateDiscMesh(1.0f, 48);
            if (rnaHelixMesh == null) rnaHelixMesh = ProceduralMeshFactory.CreateRnaHelixRibbonMesh(0.66f, 0.18f);
            if (crystalMesh == null) crystalMesh = ProceduralMeshFactory.CreateResourceCrystalMesh();
            if (bacillusMesh == null) bacillusMesh = ProceduralMeshFactory.CreateBacillusBodyMesh(0.20f, 0.34f, 12, 14);
            if (sphereMesh == null)
            {
                var tmp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                sphereMesh = tmp.GetComponent<MeshFilter>().sharedMesh;
                DestroyImmediate(tmp);
            }
            if (cystMaterial == null) cystMaterial = new Material(Shader.Find("Primordia/MicrobeOrganism"));
            if (drainRingMaterial == null) drainRingMaterial = new Material(Shader.Find("Primordia/OrganicAura"));

            EnsureSporeMaterial();

            if (_cystGo == null)
            {
                _cystGo = new GameObject("ActiveNutrientCyst");
                _cystGo.transform.SetParent(transform, false);
                _cystGo.AddComponent<MeshFilter>().sharedMesh = cystMesh;
                _cystMr = _cystGo.AddComponent<MeshRenderer>();
                _cystMr.sharedMaterial = cystMaterial;
                _cystMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

                var ringGo = new GameObject("CystDrainAura");
                ringGo.transform.SetParent(_cystGo.transform, false);
                ringGo.transform.localPosition = new Vector3(0f, -0.45f, 0f);
                ringGo.AddComponent<MeshFilter>().sharedMesh = drainRingMesh;
                _drainRingMr = ringGo.AddComponent<MeshRenderer>();
                _drainRingMr.sharedMaterial = drainRingMaterial;
                _drainRingMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _drainRingTf = ringGo.transform;

                _cystGo.SetActive(false);
            }

            if (_detritusRoot == null)
            {
                _detritusRoot = new GameObject("ActiveDetritusFall");
                _detritusRoot.transform.SetParent(transform, false);

                var shGo = new GameObject("DetritusGroundShadow");
                shGo.transform.SetParent(_detritusRoot.transform, false);
                shGo.transform.localPosition = new Vector3(0f, 0.03f, 0f);
                shGo.AddComponent<MeshFilter>().sharedMesh = drainRingMesh;
                _detritusShadowMr = shGo.AddComponent<MeshRenderer>();
                _detritusShadowMr.sharedMaterial = drainRingMaterial;
                _detritusShadowMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _detritusShadowTf = shGo.transform;

                var massGo = new GameObject("DetritusMass");
                massGo.transform.SetParent(_detritusRoot.transform, false);
                _detritusMassTf = massGo.transform;
                _detritusPieceMrs.Clear();

                AddDetritusPiece("CoreMass", cystMesh, Vector3.zero, Vector3.zero, Vector3.one * 0.92f);
                AddDetritusPiece("FiberA", bacillusMesh, new Vector3(0.75f, 0.12f, 0.25f), new Vector3(22f, 48f, 18f), Vector3.one * 1.45f);
                AddDetritusPiece("FiberB", bacillusMesh, new Vector3(-0.72f, -0.10f, -0.30f), new Vector3(-18f, 132f, 34f), Vector3.one * 1.35f);
                AddDetritusPiece("FiberC", bacillusMesh, new Vector3(0.18f, 0.22f, -0.78f), new Vector3(36f, -65f, 12f), Vector3.one * 1.25f);
                AddDetritusPiece("RichCrystal", crystalMesh, new Vector3(-0.20f, 0.35f, 0.55f), new Vector3(15f, 30f, -20f), Vector3.one * 0.90f);

                _detritusRoot.SetActive(false);
            }

            if (_mutagenicGo == null)
            {
                _mutagenicGo = new GameObject("ActiveMutagenicNucleus");
                _mutagenicGo.transform.SetParent(transform, false);
                _mutagenicGo.AddComponent<MeshFilter>().sharedMesh = cystMesh;
                _mutagenicMr = _mutagenicGo.AddComponent<MeshRenderer>();
                _mutagenicMr.sharedMaterial = cystMaterial;
                _mutagenicMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

                var mAuraGo = new GameObject("MutagenicAura");
                mAuraGo.transform.SetParent(_mutagenicGo.transform, false);
                mAuraGo.transform.localPosition = new Vector3(0f, -0.45f, 0f);
                mAuraGo.AddComponent<MeshFilter>().sharedMesh = drainRingMesh;
                _mutagenicAuraMr = mAuraGo.AddComponent<MeshRenderer>();
                _mutagenicAuraMr.sharedMaterial = drainRingMaterial;
                _mutagenicAuraMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _mutagenicAuraTf = mAuraGo.transform;

                _mutagenicSporesPs = BuildGlowTrailParticles(
                    _mutagenicGo.transform,
                    "MutagenicSporeTrail",
                    PrimordiaPalette.AnomalocarisGold,
                    PrimordiaPalette.Hex("#FF6BF2"));

                _mutagenicGo.SetActive(false);
            }

            if (_catalyticGo == null)
            {
                _catalyticGo = new GameObject("ActiveCatalyticEnzyme");
                _catalyticGo.transform.SetParent(transform, false);
                _catalyticRenderers.Clear();

                var coreGo = new GameObject("CatalyticCore");
                coreGo.transform.SetParent(_catalyticGo.transform, false);
                _catalyticCoreTf = coreGo.transform;

                var helixGo = new GameObject("HelixShell");
                helixGo.transform.SetParent(coreGo.transform, false);
                helixGo.transform.localScale = Vector3.one * 1.35f;
                helixGo.transform.localRotation = Quaternion.Euler(24f, 0f, 16f);
                helixGo.AddComponent<MeshFilter>().sharedMesh = rnaHelixMesh;
                var hMr = helixGo.AddComponent<MeshRenderer>();
                hMr.sharedMaterial = cystMaterial;
                hMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _catalyticRenderers.Add(hMr);

                var crystalGo = new GameObject("InnerPrism");
                crystalGo.transform.SetParent(coreGo.transform, false);
                crystalGo.transform.localScale = Vector3.one * 1.10f;
                crystalGo.AddComponent<MeshFilter>().sharedMesh = crystalMesh;
                var cMr = crystalGo.AddComponent<MeshRenderer>();
                cMr.sharedMaterial = cystMaterial;
                cMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _catalyticRenderers.Add(cMr);

                var orbitGo = new GameObject("CatalyticOrbit");
                orbitGo.transform.SetParent(_catalyticGo.transform, false);
                _catalyticOrbitTf = orbitGo.transform;
                for (int m = 0; m < 3; m++)
                {
                    float ang = (m / 3f) * Mathf.PI * 2f;
                    var mGo = new GameObject($"Orb_{m}");
                    mGo.transform.SetParent(orbitGo.transform, false);
                    mGo.transform.localPosition = new Vector3(Mathf.Cos(ang) * 0.95f, Mathf.Sin(ang * 2f) * 0.22f, Mathf.Sin(ang) * 0.95f);
                    mGo.transform.localScale = Vector3.one * 0.26f;
                    mGo.AddComponent<MeshFilter>().sharedMesh = sphereMesh;
                    var oMr = mGo.AddComponent<MeshRenderer>();
                    oMr.sharedMaterial = cystMaterial;
                    oMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    _catalyticRenderers.Add(oMr);
                }

                var cAuraGo = new GameObject("CatalyticAura");
                cAuraGo.transform.SetParent(_catalyticGo.transform, false);
                cAuraGo.transform.localPosition = new Vector3(0f, -0.45f, 0f);
                cAuraGo.AddComponent<MeshFilter>().sharedMesh = drainRingMesh;
                _catalyticAuraMr = cAuraGo.AddComponent<MeshRenderer>();
                _catalyticAuraMr.sharedMaterial = drainRingMaterial;
                _catalyticAuraMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _catalyticAuraTf = cAuraGo.transform;

                _catalyticPs = BuildGlowTrailParticles(
                    _catalyticGo.transform,
                    "CatalyticSparkTrail",
                    PrimordiaPalette.Hex("#34F5B2"),
                    PrimordiaPalette.AnomalocarisGold);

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
            _sporeActive = false;
            _detritusActive = false;
            if (_cystGo != null) _cystGo.SetActive(false);
            if (_detritusRoot != null) _detritusRoot.SetActive(false);

            _mutagenicActive = false;
            if (_mutagenicGo != null) _mutagenicGo.SetActive(false);
            _catalyticActive = false;
            if (_catalyticGo != null) _catalyticGo.SetActive(false);

            _nextEventCooldown = UnityEngine.Random.Range(38f, 56f);
            _mutagenicRollTimer = MutagenicRollInterval;
            _catalyticRollTimer = CatalyticRollInterval;
            _catalyticCooldownAfterBuff = 0f;
            _catalyticStepIndex = 0;
        }

        private void Update()
        {
            if (PrimordiaGameController.Instance != null && PrimordiaGameController.Instance.Mode != PrimordiaMode.Playing)
                return;

            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            UpdateMutagenicLifecycle(dt);
            UpdateCatalyticLifecycle(dt);

            if (!HasActiveEvent)
            {
                float support = EconomyManager.Instance != null ? Mathf.Max(1.0f, EconomyManager.Instance.AdaptiveFoodSupportMultiplier) : 1.0f;
                _nextEventCooldown -= dt * support;
                if (_nextEventCooldown <= 0f)
                {
                    _nextEventCooldown = UnityEngine.Random.Range(42f, 64f);
                    TriggerScheduledEventCycle();
                }
            }

            if (_cystActive) UpdateCystEvent(dt);
            if (_sporeActive) UpdateSporeCurrentEvent(dt);
            if (_detritusActive) UpdateDetritusFallEvent(dt);
        }

        private void TriggerScheduledEventCycle()
        {
            float r = UnityEngine.Random.value;
            EcosystemEventType firstType = r < 0.36f
                ? EcosystemEventType.NutrientCyst
                : (r < 0.68f ? EcosystemEventType.SporeCurrent : EcosystemEventType.DetritusFall);

            Vector3 firstPos = TriggerEventByType(firstType, farFromPoint: null);

            if (UnityEngine.Random.value <= DualEventProbability)
            {
                EcosystemEventType secondType = firstType switch
                {
                    EcosystemEventType.NutrientCyst => UnityEngine.Random.value < 0.5f ? EcosystemEventType.DetritusFall : EcosystemEventType.SporeCurrent,
                    EcosystemEventType.SporeCurrent => UnityEngine.Random.value < 0.5f ? EcosystemEventType.DetritusFall : EcosystemEventType.NutrientCyst,
                    _ => UnityEngine.Random.value < 0.5f ? EcosystemEventType.NutrientCyst : EcosystemEventType.SporeCurrent
                };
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

        private Vector3 PickEventPoint(ScaleConfig cfg, Vector3? farFromPoint, float minSeparation)
        {
            float minR = cfg.zone1Radius * 0.58f;
            float maxR = Mathf.Max(minR + 3f, cfg.zone2Radius * 0.94f);
            Vector3 best = Vector3.zero;
            float bestDist = -1f;

            for (int i = 0; i < 16; i++)
            {
                float ang = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                float dist = UnityEngine.Random.Range(minR, maxR);
                Vector3 candidate = new Vector3(Mathf.Cos(ang) * dist, cfg.playPlaneHeight, Mathf.Sin(ang) * dist);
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
                if (_catalyticCooldownAfterBuff <= 0f && (eco == null || eco.CurrentEraElapsedSeconds >= 28.0f))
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
            float baseScale = cfg != null && cfg.scaleIndex >= 2 ? 1.05f : 0.85f;
            float pulse = 1f + Mathf.Sin(t * 5.8f) * 0.12f;

            _catalyticPos.y = (cfg != null ? cfg.playPlaneHeight : 0.35f) + 0.56f + Mathf.Sin(t * 3.1f) * 0.16f;
            _catalyticGo.transform.position = _catalyticPos;
            _catalyticGo.transform.localScale = Vector3.one * (baseScale * pulse);

            if (_catalyticCoreTf != null)
                _catalyticCoreTf.Rotate(new Vector3(24f, 118f, 18f) * dt, Space.Self);
            if (_catalyticOrbitTf != null)
                _catalyticOrbitTf.Rotate(Vector3.up, -dt * 145f, Space.Self);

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
                float minR = cfg.zone1Radius * 0.45f;
                float maxR = Mathf.Max(minR + 3f, cfg.zone2Radius * 0.96f);
                chosen = new Vector3(minR + 5f, cfg.playPlaneHeight + 0.56f, 0f);
                float bestD = -1f;
                for (int i = 0; i < 24; i++)
                {
                    float ang = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                    float dist = Mathf.Sqrt(UnityEngine.Random.Range(minR * minR, maxR * maxR));
                    Vector3 c = new Vector3(Mathf.Cos(ang) * dist, cfg.playPlaneHeight + 0.56f, Mathf.Sin(ang) * dist);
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

            _catalyticPos = chosen;
            _catalyticActive = true;
            _catalyticStepIndex = 0;
            _catalyticGo.transform.position = _catalyticPos;
            _catalyticGo.SetActive(true);
            PrimordiaAudio.Instance?.PlayEventAlert();
        }

        private void CollectCatalyticEnzyme(EconomyManager eco)
        {
            _catalyticActive = false;
            _catalyticStepIndex = 0;
            _catalyticRollTimer = CatalyticRollInterval;
            _catalyticCooldownAfterBuff = 35.0f;
            if (_catalyticGo != null) _catalyticGo.SetActive(false);

            int mult = eco.ActivateCatalyticEnzyme();
            BiologicalCodex.Discover("f_catalytic_enzyme");
            PrimordiaAudio.Instance?.PlayCatalyticEnzymePickup();
            ShockwavePulseEffect.Instance?.SpawnPulse(_catalyticPos, 6.2f);
            CatalyticEnzymePickedUp?.Invoke(mult, _catalyticPos);
            MutagenicBannerRequested?.Invoke(
                $"¡ENZIMA CATALÍTICA x{mult}!",
                $"Multiplicador x{mult} a toda la biomasa y XP obtenida durante 60 segundos.",
                PrimordiaPalette.Hex("#34F5B2"));
        }

        // ------------------------------------------------------------------ Nucleo Mutagenico

        private void UpdateMutagenicLifecycle(float dt)
        {
            if (!_mutagenicActive)
            {
                _mutagenicRollTimer -= dt;
                if (_mutagenicRollTimer <= 0f)
                {
                    _mutagenicRollTimer = MutagenicRollInterval;
                    EvaluateMutagenicRoll(UnityEngine.Random.value);
                }
                return;
            }

            if (_mutagenicGo == null) return;
            float t = Time.time;
            float pulse = 1f + Mathf.Sin(t * 5.2f) * 0.14f;
            ScaleConfig cfg = ScaleSpaceManager.Instance?.ActiveRig?.Config;
            float baseScale = cfg != null && cfg.scaleIndex >= 2 ? 0.92f : 0.72f;
            _mutagenicGo.transform.localScale = Vector3.one * (baseScale * pulse);
            _mutagenicGo.transform.Rotate(Vector3.up, dt * 62f, Space.World);
            _mutagenicPos.y = (cfg != null ? cfg.playPlaneHeight : 0.35f) + 0.55f + Mathf.Sin(t * 2.8f) * 0.14f;
            _mutagenicGo.transform.position = _mutagenicPos;

            Color cTint = Color.Lerp(PrimordiaPalette.AnomalocarisGold, PrimordiaPalette.Hex("#FF4AD8"), 0.5f + 0.5f * Mathf.Sin(t * 3.8f));
            _mutagenicMpb.SetColor("_InstanceTint", cTint);
            _mutagenicMpb.SetFloat("_InstanceBoost", 0.72f + 0.28f * Mathf.Sin(t * 6.5f));
            _mutagenicMr.SetPropertyBlock(_mutagenicMpb);

            if (_mutagenicAuraTf != null && _mutagenicAuraMr != null)
            {
                float r = 2.6f + Mathf.Sin(t * 4.5f) * 0.32f;
                _mutagenicAuraTf.localScale = new Vector3(r, 1f, r);
                _mutagenicAuraMpb.SetFloat("_ToxicPulse", 0.25f);
                _mutagenicAuraMpb.SetFloat("_FlowBoost", 0.85f);
                _mutagenicAuraMr.SetPropertyBlock(_mutagenicAuraMpb);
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

            float minR = cfg.zone1Radius * 0.55f;
            float maxR = Mathf.Max(minR + 3f, cfg.playableRadius - 2.8f);
            Vector3 bestPos = new Vector3(minR + 4f, cfg.playPlaneHeight + 0.55f, 0f);
            float bestScore = -1f;

            for (int i = 0; i < 36; i++)
            {
                float ang = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                float dist = Mathf.Sqrt(UnityEngine.Random.Range(minR * minR, maxR * maxR));
                Vector3 candidate = new Vector3(Mathf.Cos(ang) * dist, cfg.playPlaneHeight + 0.55f, Mathf.Sin(ang) * dist);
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

            _mutagenicPos = bestPos;
            _mutagenicActive = true;
            _mutagenicGo.transform.position = _mutagenicPos;
            _mutagenicGo.SetActive(true);
            PrimordiaAudio.Instance?.PlayMutagenicSpawn();
        }

        private void CollectMutagenicByPlayer(EconomyManager eco)
        {
            _mutagenicActive = false;
            _mutagenicStepIndex = 0;
            _mutagenicRollTimer = MutagenicRollInterval;
            if (_mutagenicGo != null) _mutagenicGo.SetActive(false);

            BiologicalCodex.Discover("f_mutagenic_nucleus");
            PrimordiaAudio.Instance?.PlayMutagenicPickup();
            ShockwavePulseEffect.Instance?.SpawnMetamorphosisFlash(_mutagenicPos, PrimordiaPalette.Hex("#FF6BF2"));

            int scale = ScaleSpaceManager.Instance != null ? ScaleSpaceManager.Instance.ActiveScaleIndex : eco.CurrentScaleIndex;
            if (scale <= 1)
            {
                if (eco.DashAbilityLevel < EconomyManager.MaxAbilityLevel)
                {
                    int prev = eco.DashAbilityLevel;
                    eco.GrantMutagenicDashUpgrade();
                    MutagenicBannerRequested?.Invoke(
                        $"IMPULSO FLAGELAR MEJORADO · NVL {prev} → {eco.DashAbilityLevel}",
                        prev == 6 ? "¡Empuje frontal a depredadores desbloqueado! [SHIFT]" : "Mayor impulso, duración y menor enfriamiento.",
                        PrimordiaPalette.UiAccentEmerald);
                }
                else
                {
                    eco.ActivateMutagenicFrenzy();
                    PrimordiaAudio.Instance?.PlayMutagenicFrenzyStart();
                    MutagenicBannerRequested?.Invoke(
                        "¡FRENESÍ MUTAGÉNICO ACTIVADO! · BIOMASA x5",
                        "Multiplicador x5 y densidad extrema de nutrientes en el ecosistema durante 1 minuto.",
                        PrimordiaPalette.AnomalocarisGold);
                }
                return;
            }

            bool canDash = eco.DashAbilityLevel < EconomyManager.MaxAbilityLevel;
            bool canVortex = eco.VortexAbilityLevel < EconomyManager.MaxAbilityLevel;
            if (canDash && canVortex)
            {
                PrimordiaGameController.Instance?.OpenMutagenicChoiceModal();
            }
            else if (canDash)
            {
                int prev = eco.DashAbilityLevel;
                eco.GrantMutagenicDashUpgrade();
                MutagenicBannerRequested?.Invoke(
                    $"IMPULSO FLAGELAR MEJORADO · NVL {prev} → {eco.DashAbilityLevel}",
                    "Vórtice ya está al máximo · Impulso potenciado sin pausa.",
                    PrimordiaPalette.UiAccentEmerald);
            }
            else if (canVortex)
            {
                int prev = eco.VortexAbilityLevel;
                eco.GrantMutagenicVortexUpgrade();
                MutagenicBannerRequested?.Invoke(
                    $"VÓRTICE DE ABSORCIÓN MEJORADO · NVL {prev} → {eco.VortexAbilityLevel}",
                    "Impulso ya está al máximo · Vórtice ampliado sin pausa.",
                    PrimordiaPalette.MedusaMagenta);
            }
            else
            {
                eco.ActivateMutagenicFrenzy();
                PrimordiaAudio.Instance?.PlayMutagenicFrenzyStart();
                MutagenicBannerRequested?.Invoke(
                    "¡FRENESÍ MUTAGÉNICO ACTIVADO! · BIOMASA x5",
                    "Habilidades al máximo · Multiplicador x5 y densidad extrema durante 1 minuto.",
                    PrimordiaPalette.AnomalocarisGold);
            }
        }

        public bool ConsumeMutagenicByLeviathan(Vector3 leviathanPos)
        {
            if (!_mutagenicActive) return false;
            _mutagenicActive = false;
            _mutagenicStepIndex = 1;
            _mutagenicRollTimer = MutagenicRollInterval;
            if (_mutagenicGo != null) _mutagenicGo.SetActive(false);

            PrimordiaAudio.Instance?.PlayLeviathanMutagenicDevour();
            ShockwavePulseEffect.Instance?.SpawnMetamorphosisFlash(_mutagenicPos, PrimordiaPalette.Hex("#FF4AD8"));
            MutagenicBannerRequested?.Invoke(
                "UN LEVIATÁN DEVORÓ EL NÚCLEO MUTAGÉNICO",
                "El coloso gana sobrecarga temporal mientras otro núcleo se gesta en el ecosistema.",
                PrimordiaPalette.PredatorCrimson);
            return true;
        }

        // ------------------------------------------------------------------ 3 Micro-Eventos Dinamicos

        public void TriggerNutrientCystEvent() => TriggerNutrientCystInternal(null);
        public void TriggerSporeCurrentEvent() => TriggerSporeCurrentInternal(null);
        public void TriggerDetritusFallEvent() => TriggerDetritusFallInternal(null);

        private Vector3 TriggerNutrientCystInternal(Vector3? farFromPoint)
        {
            ScaleRig activeRig = ScaleSpaceManager.Instance != null ? ScaleSpaceManager.Instance.ActiveRig : null;
            ScaleConfig cfg = activeRig != null ? activeRig.Config : null;
            if (cfg == null) return Vector3.zero;

            EnsureVisuals();
            Vector3 pt = PickEventPoint(cfg, farFromPoint, DualEventMinSeparation);
            _cystPos = new Vector3(pt.x, cfg.playPlaneHeight + 0.55f, pt.z);
            _cystDrainTimer = 0f;
            _cystRemainingLife = 45f;
            _cystActive = true;
            _cystOrder = ++_eventOrderCounter;

            _cystGo.transform.position = _cystPos;
            _cystGo.transform.localScale = Vector3.one * (cfg.scaleIndex >= 2 ? 1.35f : 1.0f);
            _cystGo.SetActive(true);

            PrimordiaAudio.Instance?.PlayEventAlert();
            BiologicalCodex.Discover("f_cyst");
            EventStarted?.Invoke(EcosystemEventType.NutrientCyst);
            return _cystPos;
        }

        private Vector3 TriggerSporeCurrentInternal(Vector3? farFromPoint)
        {
            ScaleRig activeRig = ScaleSpaceManager.Instance != null ? ScaleSpaceManager.Instance.ActiveRig : null;
            ScaleConfig cfg = activeRig != null ? activeRig.Config : null;
            if (cfg == null) return Vector3.zero;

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

            PrimordiaAudio.Instance?.PlayEventAlert();
            BiologicalCodex.Discover("f_spore_current");
            EventStarted?.Invoke(EcosystemEventType.SporeCurrent);
            return _streamStart;
        }

        private Vector3 TriggerDetritusFallInternal(Vector3? farFromPoint)
        {
            ScaleRig activeRig = ScaleSpaceManager.Instance != null ? ScaleSpaceManager.Instance.ActiveRig : null;
            ScaleConfig cfg = activeRig != null ? activeRig.Config : null;
            if (cfg == null) return Vector3.zero;

            EnsureVisuals();
            Vector3 pt = PickEventPoint(cfg, farFromPoint, DualEventMinSeparation);
            _detritusPos = new Vector3(pt.x, cfg.playPlaneHeight, pt.z);
            _detritusFallingTimer = DetritusDropDuration;
            _detritusRemaining = DetritusActiveDuration;
            _detritusWaveTimer = 0.25f;
            _detritusActive = true;
            _detritusDiscoveredThisSpawn = false;
            _detritusOrder = ++_eventOrderCounter;

            _detritusRoot.transform.position = _detritusPos;
            _detritusMassTf.localPosition = new Vector3(0f, 13.5f, 0f);
            _detritusMassTf.localScale = Vector3.one * (cfg.scaleIndex >= 2 ? 1.32f : 1.0f);
            _detritusShadowTf.localScale = Vector3.one * 0.45f;
            _detritusRoot.SetActive(true);

            PrimordiaAudio.Instance?.PlayEventAlert();
            EventStarted?.Invoke(EcosystemEventType.DetritusFall);
            return _detritusPos;
        }

        private void UpdateCystEvent(float dt)
        {
            if (_cystGo == null) return;

            _cystRemainingLife -= dt;
            if (_cystRemainingLife <= 0f)
            {
                _cystActive = false;
                _cystGo.SetActive(false);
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

            if (_drainRingTf != null)
            {
                float ringR = Mathf.Lerp(2.8f, 1.8f, prog);
                _drainRingTf.localScale = new Vector3(ringR, 1f, ringR);
                _ringMpb.SetFloat("_ToxicPulse", draining ? 0f : 0.45f);
                _ringMpb.SetFloat("_FlowBoost", prog);
                _drainRingMr.SetPropertyBlock(_ringMpb);
            }

            if (_cystDrainTimer >= CystDrainDuration)
            {
                _cystActive = false;
                _cystGo.SetActive(false);

                ShockwavePulseEffect.Instance?.SpawnPulse(_cystPos, 8.5f);
                PrimordiaAudio.Instance?.PlayCystBurst();
                ResourceNodeManager.Instance?.SpawnBurstNodesAround(_cystPos, 20, minTier: 2, maxTier: 3, spreadRadius: 6.0f);
            }
        }

        private void UpdateSporeCurrentEvent(float dt)
        {
            _streamElapsed += dt;
            if (_streamElapsed >= SporeCurrentDuration)
            {
                _sporeActive = false;
                return;
            }

            _streamSpawnTimer -= dt;
            if (_streamSpawnTimer <= 0f)
            {
                _streamSpawnTimer = 0.62f;
                float u = Mathf.Clamp01(_streamElapsed / SporeCurrentDuration);
                Vector3 pos = EvaluateQuadratic(_streamStart, _streamControl, _streamEnd, Mathf.Clamp01(u * 0.35f));
                Vector3 nextPos = EvaluateQuadratic(_streamStart, _streamControl, _streamEnd, Mathf.Clamp01(u * 0.35f + 0.08f));
                Vector3 tangent = (nextPos - pos).normalized;
                if (tangent.sqrMagnitude < 0.01f) tangent = (_streamEnd - _streamStart).normalized;

                Vector3 jitter = new Vector3(UnityEngine.Random.Range(-1.2f, 1.2f), 0f, UnityEngine.Random.Range(-1.2f, 1.2f));
                int tier = UnityEngine.Random.value < 0.35f ? 2 : 1;
                ResourceNodeManager.Instance?.SpawnCurrentSpore(pos + jitter, tangent * 4.2f, 9.5f, tier);
            }
        }

        private void UpdateDetritusFallEvent(float dt)
        {
            if (_detritusRoot == null) return;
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

        private void ApplyDetritusTint(float decayT, float lifeFrac)
        {
            Color rich = Color.Lerp(PrimordiaPalette.Hex("#D97706"), PrimordiaPalette.Hex("#34D399"), 0.25f + 0.25f * Mathf.Sin(Time.time * 3.0f));
            Color dim = Color.Lerp(rich, PrimordiaPalette.Hex("#475569"), decayT * 0.55f);
            _detritusMassMpb.SetColor("_InstanceTint", dim);
            _detritusMassMpb.SetFloat("_InstanceBoost", 0.48f * lifeFrac);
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
