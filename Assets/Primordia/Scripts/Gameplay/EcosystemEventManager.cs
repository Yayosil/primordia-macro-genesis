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

        [SerializeField] private Mesh cystMesh;
        [SerializeField] private Mesh drainRingMesh;
        [SerializeField] private Material cystMaterial;
        [SerializeField] private Material drainRingMaterial;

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

        public bool HasActiveEvent => _activeType != EcosystemEventType.None;
        public EcosystemEventType ActiveEventType => _activeType;

        public event Action<EcosystemEventType> EventStarted;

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
            _nextEventCooldown = UnityEngine.Random.Range(42f, 58f);
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        public void InitializeAssets(Mesh cystM, Mesh ringM, Material cystMat, Material ringMat)
        {
            cystMesh = cystM;
            drainRingMesh = ringM;
            cystMaterial = cystMat;
            drainRingMaterial = ringMat;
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
        }

        public void ResetForScale()
        {
            _activeType = EcosystemEventType.None;
            if (_cystGo != null) _cystGo.SetActive(false);
            _nextEventCooldown = UnityEngine.Random.Range(55f, 85f);
        }

        private void Update()
        {
            if (PrimordiaGameController.Instance != null && PrimordiaGameController.Instance.Mode != PrimordiaMode.Playing)
                return;

            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            if (_activeType == EcosystemEventType.None)
            {
                float support = EconomyManager.Instance != null ? Mathf.Max(1.0f, EconomyManager.Instance.AdaptiveFoodSupportMultiplier) : 1.0f;
                _nextEventCooldown -= dt * support;
                if (_nextEventCooldown <= 0f)
                {
                    _nextEventCooldown = UnityEngine.Random.Range(55f, 85f);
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
