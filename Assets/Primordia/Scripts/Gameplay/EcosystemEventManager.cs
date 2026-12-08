using System;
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
        SporeCurrent = 2
    }

    /// <summary>
    /// Orquesta los 2 micro-eventos dinamicos organicos cada 55-85 segundos:
    /// 1) Quiste Nutritivo (Escala 1) / Nodulo Algal (Escala 2): organismo gigante que se drena en ~3.5s
    ///    dentro del Radio de Absorcion y estalla liberando 20 nodos Tier 2/3.
    /// 2) Corriente de Esporas: flujo curvo de ~26 esporas brillantes cruzando la arena durante 18s.
    /// </summary>
    public class EcosystemEventManager : MonoBehaviour
    {
        public static EcosystemEventManager Instance { get; private set; }

        private const float CystDrainDuration = 3.5f;
        private const float SporeCurrentDuration = 18.0f;
        private const float MutagenicRollInterval = 30.0f;
        private static readonly float[] MutagenicProbs = { 0.10f, 0.20f, 0.40f, 0.80f };

        [SerializeField] private Mesh cystMesh;
        [SerializeField] private Mesh drainRingMesh;
        [SerializeField] private Material cystMaterial;
        [SerializeField] private Material drainRingMaterial;
        [SerializeField] private Material sporeParticleMaterial;

        private GameObject _cystGo;
        private MeshRenderer _cystMr;
        private Transform _drainRingTf;
        private MeshRenderer _drainRingMr;
        private MaterialPropertyBlock _cystMpb;
        private MaterialPropertyBlock _ringMpb;

        private EcosystemEventType _activeType = EcosystemEventType.None;
        private float _nextEventCooldown;
        private Vector3 _cystPos;
        private float _cystDrainTimer;
        private float _cystRemainingLife;
        private float _drainAudioTimer;

        // Corriente de esporas
        private Vector3 _streamStart;
        private Vector3 _streamEnd;
        private Vector3 _streamControl;
        private float _streamElapsed;
        private float _streamSpawnTimer;

        // Nucleo Mutagenico (carrera vs Leviatanes cada 30s: 10% -> 20% -> 40% -> 80%)
        private readonly System.Collections.Generic.List<Vector3> _leviathanPosBuffer = new System.Collections.Generic.List<Vector3>(4);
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

        public bool HasActiveEvent => _activeType != EcosystemEventType.None;
        public EcosystemEventType ActiveEventType => _activeType;
        public bool HasActiveMutagenicNucleus => _mutagenicActive;
        public Vector3 MutagenicNucleusWorldPos => _mutagenicPos;
        public int MutagenicStepIndex => _mutagenicStepIndex;
        public float CurrentMutagenicProbability => MutagenicProbs[Mathf.Clamp(_mutagenicStepIndex, 0, MutagenicProbs.Length - 1)];
        public string MutagenicBannerText => "NÚCLEO MUTAGÉNICO DETECTADO · ¡ALCÁNZALO ANTES QUE LOS LEVIATANES!";

        public event Action<EcosystemEventType> EventStarted;
        public event Action<string, string, Color> MutagenicBannerRequested;

        public string ActiveEventShortCompassLabel
        {
            get
            {
                if (_activeType == EcosystemEventType.NutrientCyst)
                {
                    int scale = ScaleSpaceManager.Instance != null ? ScaleSpaceManager.Instance.ActiveScaleIndex : 1;
                    return scale >= 2 ? "NÓDULO" : "QUISTE";
                }
                if (_activeType == EcosystemEventType.SporeCurrent)
                    return "ESPORAS";
                return string.Empty;
            }
        }

        public Vector3 ActiveEventWorldPos
        {
            get
            {
                if (_activeType == EcosystemEventType.NutrientCyst) return _cystPos;
                if (_activeType == EcosystemEventType.SporeCurrent)
                {
                    float u = Mathf.Clamp01(_streamElapsed / SporeCurrentDuration);
                    return EvaluateQuadratic(_streamStart, _streamControl, _streamEnd, u);
                }
                return Vector3.zero;
            }
        }

        public float ActiveEventProgress
        {
            get
            {
                if (_activeType == EcosystemEventType.NutrientCyst)
                    return Mathf.Clamp01(_cystDrainTimer / CystDrainDuration);
                if (_activeType == EcosystemEventType.SporeCurrent)
                    return 1f - Mathf.Clamp01(_streamElapsed / SporeCurrentDuration);
                return 0f;
            }
        }

        public string ActiveEventBannerText
        {
            get
            {
                int scale = ScaleSpaceManager.Instance != null ? ScaleSpaceManager.Instance.ActiveScaleIndex : 1;
                if (_activeType == EcosystemEventType.NutrientCyst)
                {
                    string name = scale >= 2 ? "NÓDULO ALGAL GIGANTE" : "QUISTE NUTRITIVO";
                    int pct = Mathf.RoundToInt(ActiveEventProgress * 100f);
                    return pct > 0 ? $"EVENTO: {name} · DRENANDO ({pct}%)" : $"EVENTO: {name} · ACÉRCATE PARA DRENAR";
                }
                if (_activeType == EcosystemEventType.SporeCurrent)
                {
                    int sec = Mathf.CeilToInt(Mathf.Max(0f, SporeCurrentDuration - _streamElapsed));
                    return $"EVENTO: CORRIENTE DE ESPORAS · {sec}s";
                }
                return string.Empty;
            }
        }

        private void Awake()
        {
            Instance = this;
            _cystMpb = new MaterialPropertyBlock();
            _ringMpb = new MaterialPropertyBlock();
            _mutagenicMpb = new MaterialPropertyBlock();
            _mutagenicAuraMpb = new MaterialPropertyBlock();
            _nextEventCooldown = UnityEngine.Random.Range(34f, 46f);
            _mutagenicRollTimer = MutagenicRollInterval;
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        public void InitializeAssets(Mesh cystM, Mesh ringM, Material cystMat, Material ringMat, Material sporeMat = null)
        {
            cystMesh = cystM;
            drainRingMesh = ringM;
            cystMaterial = cystMat;
            drainRingMaterial = ringMat;
            if (sporeMat != null) sporeParticleMaterial = sporeMat;
            EnsureVisuals();
        }

        private void EnsureVisuals()
        {
            if (_cystGo != null) return;
            if (cystMesh == null) cystMesh = ProceduralMeshFactory.CreateCystSphereMesh(1.45f);
            if (drainRingMesh == null) drainRingMesh = ProceduralMeshFactory.CreateDiscMesh(1.0f, 48);
            if (cystMaterial == null) cystMaterial = new Material(Shader.Find("Primordia/MicrobeOrganism"));
            if (drainRingMaterial == null) drainRingMaterial = new Material(Shader.Find("Primordia/OrganicAura"));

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

                var spGo = new GameObject("MutagenicSporeTrail");
                spGo.transform.SetParent(_mutagenicGo.transform, false);
                spGo.transform.localPosition = Vector3.zero;
                _mutagenicSporesPs = spGo.AddComponent<ParticleSystem>();
                var main = _mutagenicSporesPs.main;
                main.loop = true;
                main.playOnAwake = true;
                main.startLifetime = 1.15f;
                main.startSpeed = 1.35f;
                main.startSize = 0.24f;
                main.maxParticles = 48;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.startColor = new ParticleSystem.MinMaxGradient(
                    PrimordiaPalette.AnomalocarisGold,
                    PrimordiaPalette.Hex("#FF6BF2"));
                var em = _mutagenicSporesPs.emission;
                em.rateOverTime = 24f;
                var sh = _mutagenicSporesPs.shape;
                sh.shapeType = ParticleSystemShapeType.Sphere;
                sh.radius = 0.55f;
                var vel = _mutagenicSporesPs.velocityOverLifetime;
                vel.enabled = true;
                vel.y = 1.65f;
                var psr = spGo.GetComponent<ParticleSystemRenderer>();
                if (_mutagenicSporeMat == null && sporeParticleMaterial != null)
                    _mutagenicSporeMat = sporeParticleMaterial;
                if (_mutagenicSporeMat == null)
                {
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
                if (_mutagenicSporeMat != null) psr.sharedMaterial = _mutagenicSporeMat;

                _mutagenicGo.SetActive(false);
            }
        }

        public void RestoreMutagenicStep(int step)
        {
            _mutagenicStepIndex = Mathf.Clamp(step, 0, MutagenicProbs.Length - 1);
            _mutagenicRollTimer = MutagenicRollInterval;
        }

        public void ResetForScale()
        {
            _activeType = EcosystemEventType.None;
            if (_cystGo != null) _cystGo.SetActive(false);
            _mutagenicActive = false;
            if (_mutagenicGo != null) _mutagenicGo.SetActive(false);
            _nextEventCooldown = UnityEngine.Random.Range(44f, 68f);
            _mutagenicRollTimer = MutagenicRollInterval;
        }

        private void Update()
        {
            if (PrimordiaGameController.Instance != null && PrimordiaGameController.Instance.Mode != PrimordiaMode.Playing)
                return;

            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            UpdateMutagenicLifecycle(dt);

            if (_activeType == EcosystemEventType.None)
            {
                float support = EconomyManager.Instance != null ? Mathf.Max(1.0f, EconomyManager.Instance.AdaptiveFoodSupportMultiplier) : 1.0f;
                _nextEventCooldown -= dt * support;
                if (_nextEventCooldown <= 0f)
                {
                    _nextEventCooldown = UnityEngine.Random.Range(44f, 68f);
                    if (UnityEngine.Random.value > 0.45f)
                        TriggerNutrientCystEvent();
                    else
                        TriggerSporeCurrentEvent();
                }
                return;
            }

            if (_activeType == EcosystemEventType.NutrientCyst)
                UpdateCystEvent(dt);
            else if (_activeType == EcosystemEventType.SporeCurrent)
                UpdateSporeCurrentEvent(dt);
        }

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
            _mutagenicStepIndex = 1; // Reinicia probabilidad en 20%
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

        public void TriggerNutrientCystEvent()
        {
            ScaleRig activeRig = ScaleSpaceManager.Instance != null ? ScaleSpaceManager.Instance.ActiveRig : null;
            ScaleConfig cfg = activeRig != null ? activeRig.Config : null;
            if (cfg == null) return;

            EnsureVisuals();
            float ang = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            float dist = UnityEngine.Random.Range(cfg.zone1Radius * 0.55f, cfg.zone2Radius * 0.92f);
            _cystPos = new Vector3(Mathf.Cos(ang) * dist, cfg.playPlaneHeight + 0.55f, Mathf.Sin(ang) * dist);
            _cystDrainTimer = 0f;
            _cystRemainingLife = 45f;
            _activeType = EcosystemEventType.NutrientCyst;

            _cystGo.transform.position = _cystPos;
            _cystGo.transform.localScale = Vector3.one * (cfg.scaleIndex >= 2 ? 1.35f : 1.0f);
            _cystGo.SetActive(true);

            PrimordiaAudio.Instance?.PlayEventAlert();
            BiologicalCodex.Discover("f_cyst");
            EventStarted?.Invoke(EcosystemEventType.NutrientCyst);
        }

        public void TriggerSporeCurrentEvent()
        {
            ScaleRig activeRig = ScaleSpaceManager.Instance != null ? ScaleSpaceManager.Instance.ActiveRig : null;
            ScaleConfig cfg = activeRig != null ? activeRig.Config : null;
            if (cfg == null) return;

            if (_cystGo != null) _cystGo.SetActive(false);

            float startAng = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            float endAng = startAng + UnityEngine.Random.Range(2.2f, 3.6f);
            float r = cfg.zone2Radius * 0.92f;
            _streamStart = new Vector3(Mathf.Cos(startAng) * r, cfg.playPlaneHeight, Mathf.Sin(startAng) * r);
            _streamEnd = new Vector3(Mathf.Cos(endAng) * r, cfg.playPlaneHeight, Mathf.Sin(endAng) * r);
            float midAng = (startAng + endAng) * 0.5f + 0.5f;
            _streamControl = new Vector3(Mathf.Cos(midAng) * (cfg.zone1Radius * 0.6f), cfg.playPlaneHeight, Mathf.Sin(midAng) * (cfg.zone1Radius * 0.6f));

            _streamElapsed = 0f;
            _streamSpawnTimer = 0f;
            _activeType = EcosystemEventType.SporeCurrent;

            PrimordiaAudio.Instance?.PlayEventAlert();
            BiologicalCodex.Discover("f_spore_current");
            EventStarted?.Invoke(EcosystemEventType.SporeCurrent);
        }

        private void UpdateCystEvent(float dt)
        {
            if (_cystGo == null) return;

            _cystRemainingLife -= dt;
            if (_cystRemainingLife <= 0f)
            {
                _activeType = EcosystemEventType.None;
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
                // Explosion de 20 nodos Tier 2 y Tier 3
                _activeType = EcosystemEventType.None;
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
                _activeType = EcosystemEventType.None;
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

        private static Vector3 EvaluateQuadratic(Vector3 a, Vector3 b, Vector3 c, float t)
        {
            float omt = 1f - t;
            return omt * omt * a + 2f * omt * t * b + t * t * c;
        }
    }
}
