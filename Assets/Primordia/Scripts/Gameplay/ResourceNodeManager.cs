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
    /// Gestiona mediante Object Pooling los nodos recolectables (Joyas Biologicas Tier 1 ATP / Tier 2 ARN / Tier 3 Plasmidos),
    /// aliados simbioticos evolutivos (Tardigrados en Era I, Micro-Medusas y Mantarrayas Abisales en Era II),
    /// filamentos luminosos de succion y rafagas de micro-eventos.
    /// </summary>
    public class ResourceNodeManager : MonoBehaviour
    {
        public static ResourceNodeManager Instance { get; private set; }

        private class PooledNode
        {
            public GameObject go;
            public MeshFilter mf;
            public MeshRenderer mr;
            public Transform pbrHolderTf;
            public Transform pbrMeshTf;
            public MeshFilter pbrMf;
            public MeshRenderer pbrMr;
            public GameObject haloInnerGo;
            public GameObject haloOuterGo;
            public Transform orbitRig;
            public MaterialPropertyBlock mpb;
            public bool active;
            public bool usingE3Pbr;
            public int tier;
            public Vector3 homePos;
            public Vector3 driftDir;
            public float driftPhase;
            public Color baseColor;
            public float baseScale;
            public float sproutTimer;
            public float channelTimer;
            public bool pulled;
            public Vector3 pullStartPos;
            public float pullProgress;
            public Transform pullTarget;
            public bool pulledByPlayer;
            public float pullSpeed;
            public float vortexSpiralTimer;
            public float vortexSpiralSign;
            public float vortexInitialAngle;
            public float vortexInitialRadius;
            public float vortexElapsed;
            public float vortexArcDuration;

            public bool isStreaming;
            public Vector3 streamVelocity;
            public float streamLifeRemaining;
            public float burstSlideTimer;
            public Vector3 burstTargetPos;

            public bool isElevatedCanopy;
            public int canopyCapIndex = -1;
            public bool isDescendingFromBrokenCap;
            public float descendTargetY;
            public bool isColossalGroundDrop;
        }

        private class SymbioticAlly
        {
            public GameObject go;
            public MeshFilter mf;
            public MeshRenderer mr;
            public Transform flagellumPivot;
            public Transform miteVisualRoot;
            public TrailRenderer trail;
            public MaterialPropertyBlock mpb;
            public Vector3 wanderDir;
            public int targetNodeIndex = -1;
            public float phase;
            public float freqScale = 1f;
            public float bankRoll;
            public float prevYaw;
            public int appliedVisualTier = -1;
            public float swarmBiteCooldown;
            public bool carryingFood;
            public int carriedTier;
            public Color carriedColor;
            public double carriedExtraMult = 1.0;
            public bool carriedColossalSrc;
            public GameObject carryVisualGo;
            public MeshFilter carryMf;
            public MeshRenderer carryMr;
            public MaterialPropertyBlock carryMpb;
        }

        private readonly Mesh[] _e3PickupMeshes = new Mesh[3];
        private readonly Material[] _e3PickupMats = new Material[3];
        private readonly Vector3[] _e3PickupRelPos = new Vector3[3];
        private readonly Quaternion[] _e3PickupRelRot = new Quaternion[3];
        private readonly Vector3[] _e3PickupRelScale = new Vector3[3];
        private bool _e3PickupsCached;

        private const int PoolSize = 340;
        private const int MaxAllies = 14;
        private const int MaxFilaments = 24;
        private const int MaxRadioactiveShards = 48;
        private const int MaxMicroplastics = 16;
        private const int MaxBroodlings = 6;

        private sealed class BroodlingActor
        {
            public bool active;
            public int quotaRemaining;
            public float lifeRemaining;
            public int targetNodeIndex = -1;
            public float bobPhase;
            public Vector3 velocity;
            public float bankRoll;
            public float arcSign = 1f;
            public float prevYaw;
            public bool dissolving;
            public float dissolveTimer;
            public GameObject go;
            public Transform tf;
            public Transform visualRoot;
            public Renderer[] visualRenderers;
            public MaterialPropertyBlock mpb;
            public float baseScale = 0.90f;
            public TrailRenderer trail;
            public bool carryingFood;
            public int carriedTier;
            public Color carriedColor;
            public GameObject carryVisualGo;
            public MeshFilter carryMf;
            public MeshRenderer carryMr;
            public MaterialPropertyBlock carryMpb;
        }
        private readonly List<BroodlingActor> _broodlings = new List<BroodlingActor>(MaxBroodlings);
        private Transform _broodlingRoot;
        private Material _broodlingTrailMat;
        private float _allyDefendPulseCooldown;
        private float _colossusDropSparkleTimer;
        private MaterialPropertyBlock _colossusDropMpb;
        public int ActiveBroodlingCountDebug
        {
            get
            {
                int c = 0;
                for (int i = 0; i < _broodlings.Count; i++) if (_broodlings[i].active) c++;
                return c;
            }
        }
        public int TotalBroodlingsDispatchedDebug { get; private set; }
        public int TotalBroodlingNutrientsCollectedDebug { get; private set; }
        public double LastAllyDeliveryGainedDebug { get; private set; }
        public double LastBroodlingDeliveryGainedDebug { get; private set; }
        public int TotalAllyDeliveriesDebug { get; private set; }
        public int TotalBroodlingDeliveriesDebug { get; private set; }
        public int ActiveAllyCarryCountDebug
        {
            get
            {
                int c = 0;
                for (int i = 0; i < _allies.Count; i++)
                    if (_allies[i].go != null && _allies[i].go.activeSelf && _allies[i].carryingFood && _allies[i].carryVisualGo != null && _allies[i].carryVisualGo.activeSelf)
                        c++;
                return c;
            }
        }
        public int ActiveBroodlingCarryCountDebug
        {
            get
            {
                int c = 0;
                for (int i = 0; i < _broodlings.Count; i++)
                    if (_broodlings[i].active && _broodlings[i].carryingFood && _broodlings[i].carryVisualGo != null && _broodlings[i].carryVisualGo.activeSelf)
                        c++;
                return c;
            }
        }
        public void ResetWorkerDebugCounters()
        {
            LastAllyDeliveryGainedDebug = 0.0;
            LastBroodlingDeliveryGainedDebug = 0.0;
            TotalAllyDeliveriesDebug = 0;
            TotalBroodlingDeliveriesDebug = 0;
        }

        private sealed class MicroplasticNode
        {
            public bool active;
            public bool pulled;
            public float channelTimer;
            public float respawnCooldown;
            public float phase;
            public float pullSpeed;
            public float baseScale;
            public Vector3 homePos;
            public Vector3 spinAxis;
            public GameObject go;
            public Transform tf;
            public MeshFilter mf;
            public MeshRenderer mr;
        }
        private readonly List<MicroplasticNode> _microplastics = new List<MicroplasticNode>(MaxMicroplastics);
        private Transform _microplasticRoot;
        private Material _microplasticMat;
        private Texture2D _microplasticBaseTex;
        private Texture2D _microplasticEmissionTex;
        private readonly Mesh[] _microplasticMeshes = new Mesh[3];
        private bool _microplasticsBuilt;

        public int ActiveMicroplasticCountDebug
        {
            get
            {
                int c = 0;
                for (int i = 0; i < _microplastics.Count; i++)
                    if (_microplastics[i].active) c++;
                return c;
            }
        }
        public Material MicroplasticMaterialDebug => _microplasticMat;

        public Mesh GetMicroplasticMeshSampleDebug() => _microplasticMeshes[0];

        public void GetActiveMicroplasticPositionsDebug(List<Vector3> buffer)
        {
            if (buffer == null) return;
            buffer.Clear();
            for (int i = 0; i < _microplastics.Count; i++)
            {
                if (_microplastics[i].active && _microplastics[i].tf != null)
                    buffer.Add(_microplastics[i].tf.position);
            }
        }

        public bool TryGetNearestMicroplastic(Vector3 from, out Vector3 worldPos)
        {
            worldPos = Vector3.zero;
            float best = float.MaxValue;
            bool found = false;
            for (int i = 0; i < _microplastics.Count; i++)
            {
                MicroplasticNode m = _microplastics[i];
                if (!m.active || m.tf == null) continue;
                float d = Vector2.Distance(new Vector2(from.x, from.z), new Vector2(m.tf.position.x, m.tf.position.z));
                if (d < best)
                {
                    best = d;
                    worldPos = m.tf.position;
                    found = true;
                }
            }
            return found;
        }

        private sealed class RadioactiveShard
        {
            public bool active;
            public bool pulled;
            public float pullSpeed;
            public float baseScale = 0.68f;
            public Vector3 ruinCenter;
            public Vector3 homePos;
            public float respawnCooldown;
            public float phase;
            public GameObject go;
            public Transform tf;
        }
        private readonly List<RadioactiveShard> _radShards = new List<RadioactiveShard>(MaxRadioactiveShards);
        private Transform _radShardRoot;
        private Material _radShardMat;
        private Material _radShardHaloMat;
        private bool _radShardsBuilt;
        public int ActiveRadioactiveShardCountDebug
        {
            get
            {
                int c = 0;
                for (int i = 0; i < _radShards.Count; i++) if (_radShards[i].active) c++;
                return c;
            }
        }

        private readonly List<PooledNode> _nodes = new List<PooledNode>(PoolSize);
        private readonly List<SymbioticAlly> _allies = new List<SymbioticAlly>(MaxAllies);
        private readonly List<LineRenderer> _suctionFilaments = new List<LineRenderer>(MaxFilaments);

        [SerializeField] private Mesh sporeMesh;
        [SerializeField] private Mesh lipidMesh;
        [SerializeField] private Mesh rnaHelixMesh;
        [SerializeField] private Mesh crystalMesh;
        [SerializeField] private Mesh flagellumMesh;
        [SerializeField] private Mesh tardigradeMesh;
        [SerializeField] private Mesh jellyBellMesh;
        [SerializeField] private Mesh mantaMesh;
        [SerializeField] private Mesh cometSporeMesh;
        [SerializeField] private Mesh sporeClusterMesh;
        [SerializeField] private Mesh hyphaMesh;
        [SerializeField] private Mesh truffleMesh;
        [SerializeField] private Mesh springtailMesh;
        [SerializeField] private Mesh sporeBeetleMesh;
        [SerializeField] private Material nodeMaterial;
        [SerializeField] private Material solidNodeMaterial;
        [SerializeField] private Material mantaMaterial;
        [SerializeField] private Material haloSoftMaterial;
        [SerializeField] private Material trailMaterial;

        private Mesh _sporeMesh;
        private Mesh _lipidMesh;
        private Mesh _rnaHelixMesh;
        private Mesh _crystalMesh;
        private Mesh _flagellumMesh;
        private Mesh _tardigradeMesh;
        private Mesh _jellyBellMesh;
        private Mesh _mantaMesh;
        private Mesh _cometSporeMesh;
        private Mesh _sporeClusterMesh;
        private Mesh _hyphaMesh;
        private Mesh _truffleMesh;
        private Mesh _springtailMesh;
        private Mesh _sporeBeetleMesh;
        private Material _nodeMaterial;
        private Material _solidNodeMaterial;
        private Material _truffleMaterial;
        private Material _mantaMaterial;
        private Material _haloSoftMaterial;
        private Material _trailMaterial;
        private Transform _nodesRoot;
        private Transform _alliesRoot;

        private ScaleConfig _cfg;
        private int _scaleIndex = 1;
        private float _respawnTimer;
        private float _canopyRespawnTimer = 4f;
        private float _canopySporeTimer;
        private float _playerIdleSeconds;
        private float _chainHarvestTimer;
        private float _chainHarvestBonusRadius;
        private float _chainHarvestVisualThrottle;

        public bool IsChainHarvestActiveDebug => _chainHarvestTimer > 0f;

        public void TriggerChainHarvestPulse(Vector3 center, float extraRadius = 4.5f, float duration = 1.5f)
        {
            _chainHarvestBonusRadius = Mathf.Max(_chainHarvestBonusRadius, extraRadius);
            _chainHarvestTimer = Mathf.Max(_chainHarvestTimer, duration);
            if (Time.unscaledTime >= _chainHarvestVisualThrottle)
            {
                _chainHarvestVisualThrottle = Time.unscaledTime + 0.6f;
                ShockwavePulseEffect.Instance?.SpawnPulse(center, extraRadius + 1.5f);
            }
            TriggerAbsorptionPulse(center, (EconomyManager.Instance != null ? EconomyManager.Instance.AbsorptionRadius : 2.8f) + extraRadius);
        }

        public bool AutoSpawnsPaused { get; private set; }
        public int TotalCanopyTrufflesCollectedDebug { get; private set; }
        public event Action<double, Vector3, int> ResourcePopupRequested;
        public event Action<double, Vector3, int> BroodlingResourcePopupRequested;
        public event Action<string, Vector3, Color> SpecialPopupRequested;

        public void EmitExternalResourcePopup(double amount, Vector3 worldPos, int tier)
        {
            if (amount > 0.0)
                ResourcePopupRequested?.Invoke(amount, worldPos, tier);
        }

        private float GroundYAt(float x, float z)
        {
            float baseY = _cfg != null ? _cfg.playPlaneHeight : 0.35f;
            return baseY + TerrainRelief.GroundOffset(_scaleIndex, x, z);
        }

        private float SampleSurfaceY(float x, float z)
        {
            float reliefY = GroundYAt(x, z);
            if (_scaleIndex >= 3 && Physics.Raycast(new Vector3(x, reliefY + 8.0f, z), Vector3.down, out RaycastHit hit, 18.0f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider != null && (hit.normal.y > 0.6f || hit.collider.gameObject.name.IndexOf("Terrain", StringComparison.OrdinalIgnoreCase) >= 0))
                    return Mathf.Max(reliefY, hit.point.y);
            }
            return reliefY;
        }

        public float GetSurfaceYDebug(float x, float z) => SampleSurfaceY(x, z);

        public void GetActiveColossalGroundDropPositions(List<Vector3> outPositions)
        {
            if (outPositions == null) return;
            outPositions.Clear();
            for (int i = 0; i < _nodes.Count; i++)
            {
                PooledNode n = _nodes[i];
                if (n.active && n.isColossalGroundDrop && n.go != null)
                    outPositions.Add(n.go.transform.position);
            }
        }

        private static bool CanPlayerReachNodeVertically(PooledNode n, Vector3 nodePos, Vector3 playerPos)
        {
            if (n == null || !n.isElevatedCanopy) return true;
            return Mathf.Abs(nodePos.y - playerPos.y) <= 1.65f;
        }

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            if (_mantaMaterial != null && _mantaMaterial != mantaMaterial) Destroy(_mantaMaterial);
            if (_haloSoftMaterial != null && _haloSoftMaterial != haloSoftMaterial) Destroy(_haloSoftMaterial);
            if (_trailMaterial != null && _trailMaterial != trailMaterial) Destroy(_trailMaterial);
            if (_truffleMaterial != null) Destroy(_truffleMaterial);
            if (_radShardMat != null) Destroy(_radShardMat);
            if (_radShardHaloMat != null) Destroy(_radShardHaloMat);
            if (_microplasticMat != null) Destroy(_microplasticMat);
            if (_microplasticBaseTex != null) Destroy(_microplasticBaseTex);
            if (_microplasticEmissionTex != null) Destroy(_microplasticEmissionTex);
            for (int i = 0; i < _microplasticMeshes.Length; i++)
                if (_microplasticMeshes[i] != null) Destroy(_microplasticMeshes[i]);
            if (_broodlingTrailMat != null) Destroy(_broodlingTrailMat);
            if (Instance == this)
                Instance = null;
        }

        public void InitializeAssets(
            Mesh spMesh,
            Mesh lipMesh,
            Mesh rnaMesh,
            Mesh crysMesh,
            Mesh flagMesh,
            Mesh tardMesh,
            Mesh jellyMesh,
            Mesh mantMesh,
            Material nodeMat,
            Material mantaMat = null,
            Material haloMat = null,
            Material trailMat = null,
            Mesh cometM = null,
            Mesh sporeClusterM = null,
            Mesh hyphaM = null,
            Mesh truffleM = null,
            Mesh springtailM = null,
            Mesh beetleM = null,
            Material solidMat = null)
        {
            sporeMesh = spMesh; _sporeMesh = spMesh;
            lipidMesh = lipMesh; _lipidMesh = lipMesh;
            rnaHelixMesh = rnaMesh; _rnaHelixMesh = rnaMesh;
            crystalMesh = crysMesh; _crystalMesh = crysMesh;
            flagellumMesh = flagMesh; _flagellumMesh = flagMesh;
            tardigradeMesh = tardMesh; _tardigradeMesh = tardMesh;
            jellyBellMesh = jellyMesh; _jellyBellMesh = jellyMesh;
            mantaMesh = mantMesh; _mantaMesh = mantMesh;
            if (cometM != null) { cometSporeMesh = cometM; _cometSporeMesh = cometM; }
            else if (cometSporeMesh != null) { _cometSporeMesh = cometSporeMesh; }
            if (sporeClusterM != null) { sporeClusterMesh = sporeClusterM; _sporeClusterMesh = sporeClusterM; }
            else if (sporeClusterMesh != null) { _sporeClusterMesh = sporeClusterMesh; }
            if (hyphaM != null) { hyphaMesh = hyphaM; _hyphaMesh = hyphaM; }
            else if (hyphaMesh != null) { _hyphaMesh = hyphaMesh; }
            if (truffleM != null) { truffleMesh = truffleM; _truffleMesh = truffleM; }
            else if (truffleMesh != null) { _truffleMesh = truffleMesh; }
            if (springtailM != null) { springtailMesh = springtailM; _springtailMesh = springtailM; }
            else if (springtailMesh != null) { _springtailMesh = springtailMesh; }
            if (beetleM != null) { sporeBeetleMesh = beetleM; _sporeBeetleMesh = beetleM; }
            else if (sporeBeetleMesh != null) { _sporeBeetleMesh = sporeBeetleMesh; }
            nodeMaterial = nodeMat; _nodeMaterial = nodeMat;
            if (solidMat != null) { solidNodeMaterial = solidMat; _solidNodeMaterial = solidMat; }
            else if (solidNodeMaterial != null) { _solidNodeMaterial = solidNodeMaterial; }
            if (mantaMat != null) { mantaMaterial = mantaMat; _mantaMaterial = mantaMat; }
            else if (mantaMaterial != null) { _mantaMaterial = mantaMaterial; }
            if (haloMat != null) { haloSoftMaterial = haloMat; _haloSoftMaterial = haloMat; }
            else if (haloSoftMaterial != null) { _haloSoftMaterial = haloSoftMaterial; }
            if (trailMat != null) { trailMaterial = trailMat; _trailMaterial = trailMat; }
            else if (trailMaterial != null) { _trailMaterial = trailMaterial; }
            EnsureSupportMaterials();
            BuildPools();
        }

        private void EnsureSupportMaterials()
        {
            if (_cometSporeMesh == null)
                _cometSporeMesh = cometSporeMesh != null ? cometSporeMesh : ProceduralMeshFactory.CreateCometSporeMesh(1.05f, 0.18f);
            if (_mantaMaterial == null && mantaMaterial != null)
                _mantaMaterial = mantaMaterial;
            if (_haloSoftMaterial == null && haloSoftMaterial != null)
                _haloSoftMaterial = haloSoftMaterial;
            if (_trailMaterial == null && trailMaterial != null)
                _trailMaterial = trailMaterial;
            if (_mantaMaterial == null)
            {
                Shader org = Shader.Find("Primordia/MicrobeOrganism");
                if (org != null)
                {
                    _mantaMaterial = new Material(org) { enableInstancing = true };
                    _mantaMaterial.SetColor("_MembraneColor", new Color(0.02f, 0.34f, 0.46f, 0.82f));
                    _mantaMaterial.SetColor("_RimColor", new Color(0.56f, 0.28f, 0.98f, 1.0f));
                    _mantaMaterial.SetColor("_CoreColor", new Color(0.04f, 0.72f, 0.76f, 1.0f));
                    _mantaMaterial.SetColor("_WingTipColor", new Color(0.54f, 0.24f, 0.98f, 1.0f));
                    _mantaMaterial.SetFloat("_TintStrength", 0.18f);
                    _mantaMaterial.SetFloat("_EmissionGain", 0.42f);
                    _mantaMaterial.SetFloat("_MaxHdr", 1.05f);
                    _mantaMaterial.SetFloat("_WobbleAmp", 0.025f);
                }
            }
            if (_haloSoftMaterial == null)
            {
                Shader sp = Shader.Find("Primordia/SoftParticle");
                if (sp != null)
                {
                    _haloSoftMaterial = new Material(sp);
                    _haloSoftMaterial.SetTexture("_BaseMap", ProceduralTextureFactory.CreateSoftGlowCircleTexture(128));
                    _haloSoftMaterial.SetColor("_BaseColor", new Color(PrimordiaPalette.S1BioCyan.r, PrimordiaPalette.S1BioCyan.g, PrimordiaPalette.S1BioCyan.b, 0.36f));
                    _haloSoftMaterial.SetFloat("_HdrScale", 1.1f);
                    _haloSoftMaterial.SetFloat("_MaxHdr", 1.38f);
                    _haloSoftMaterial.SetFloat("_Softness", 3.6f);
                }
            }

            if (_trailMaterial == null)
            {
                Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
                if (unlit != null)
                {
                    _trailMaterial = new Material(unlit);
                    _trailMaterial.SetColor("_BaseColor", new Color(PrimordiaPalette.S1BioCyan.r, PrimordiaPalette.S1BioCyan.g, PrimordiaPalette.S1BioCyan.b, 0.35f));
                    _trailMaterial.SetFloat("_Surface", 1f);
                    _trailMaterial.SetOverrideTag("RenderType", "Transparent");
                    _trailMaterial.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                    _trailMaterial.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                    _trailMaterial.SetInt("_ZWrite", 0);
                    _trailMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    _trailMaterial.renderQueue = 3010;
                }
            }
        }

        private void CacheEra3PickupPrefabs()
        {
            if (_e3PickupsCached) return;
            _e3PickupsCached = true;
            Era3AssetRegistry reg = Era3AssetRegistry.Load();
            if (reg == null) return;

            ExtractPickupVisual(0, reg.pickupSporeCluster);
            ExtractPickupVisual(1, reg.pickupAmberDrop);
            ExtractPickupVisual(2, reg.pickupTruffleBulb);
        }

        private void ExtractPickupVisual(int index, GameObject prefab)
        {
            if (prefab == null) return;
            MeshFilter mf = prefab.GetComponentInChildren<MeshFilter>(true);
            MeshRenderer mr = prefab.GetComponentInChildren<MeshRenderer>(true);
            if (mf == null || mr == null || mf.sharedMesh == null || mr.sharedMaterial == null) return;

            Matrix4x4 rel = Matrix4x4.identity;
            Transform cur = mf.transform;
            while (cur != null && cur != prefab.transform)
            {
                rel = Matrix4x4.TRS(cur.localPosition, cur.localRotation, cur.localScale) * rel;
                cur = cur.parent;
            }

            _e3PickupMeshes[index] = mf.sharedMesh;
            mr.sharedMaterial.enableInstancing = true;
            _e3PickupMats[index] = mr.sharedMaterial;
            _e3PickupRelPos[index] = rel.MultiplyPoint3x4(Vector3.zero);
            _e3PickupRelRot[index] = rel.rotation;
            _e3PickupRelScale[index] = rel.lossyScale;
        }

        private void BuildPools()
        {
            CacheEra3PickupPrefabs();
            Era3AssetRegistry era3Reg = Era3AssetRegistry.Load();

            if (_nodesRoot == null)
            {
                Transform staleNodes = transform.Find("ResourceNodesPool");
                if (staleNodes != null) DestroyImmediate(staleNodes.gameObject);
                var nr = new GameObject("ResourceNodesPool");
                nr.transform.SetParent(transform, false);
                _nodesRoot = nr.transform;
            }
            if (_alliesRoot == null)
            {
                Transform staleAllies = transform.Find("SymbioticAlliesPool");
                if (staleAllies != null) DestroyImmediate(staleAllies.gameObject);
                var ar = new GameObject("SymbioticAlliesPool");
                ar.transform.SetParent(transform, false);
                _alliesRoot = ar.transform;
            }

            if (_nodes.Count == 0)
            {
                var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Mesh quadMesh = quad.GetComponent<MeshFilter>().sharedMesh;
                DestroyImmediate(quad);

                for (int i = 0; i < PoolSize; i++)
                {
                    var go = new GameObject($"Node_{i}");
                    go.transform.SetParent(_nodesRoot, false);
                    var mf = go.AddComponent<MeshFilter>();
                    var mr = go.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = _nodeMaterial;
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    mr.receiveShadows = false;

                    // Contenedor visual PBR Era III sin colliders (GPU Instancing, sin sombras)
                    var pbrHolder = new GameObject("PbrPickupHolder");
                    pbrHolder.transform.SetParent(go.transform, false);
                    var pbrMeshGo = new GameObject("PbrPickupMesh");
                    pbrMeshGo.transform.SetParent(pbrHolder.transform, false);
                    var pbrMf = pbrMeshGo.AddComponent<MeshFilter>();
                    var pbrMr = pbrMeshGo.AddComponent<MeshRenderer>();
                    pbrMf.sharedMesh = _e3PickupMeshes[0] != null ? _e3PickupMeshes[0] : _sporeMesh;
                    pbrMr.sharedMaterial = _e3PickupMats[0] != null ? _e3PickupMats[0] : (_solidNodeMaterial != null ? _solidNodeMaterial : _nodeMaterial);
                    pbrMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    pbrMr.receiveShadows = false;
                    pbrMr.enabled = false;
                    pbrHolder.SetActive(false);

                    // Doble halo concentrico suave para ATP Tier 1
                    var haloIn = CreateQuadChild("HaloInner", go.transform, quadMesh, _haloSoftMaterial, 2.2f);
                    var haloOut = CreateQuadChild("HaloOuter", go.transform, quadMesh, _haloSoftMaterial, 3.4f);

                    // 2 motas luminosas en orbita para Plasmidos Tier 3
                    var orbitRig = new GameObject("PlasmidOrbitRig");
                    orbitRig.transform.SetParent(go.transform, false);
                    for (int m = 0; m < 2; m++)
                    {
                        var mote = new GameObject($"OrbitMote_{m}");
                        mote.transform.SetParent(orbitRig.transform, false);
                        mote.transform.localPosition = new Vector3(m == 0 ? 0.65f : -0.65f, m == 0 ? 0.14f : -0.14f, 0f);
                        mote.transform.localScale = Vector3.one * 0.20f;
                        mote.AddComponent<MeshFilter>().sharedMesh = _sporeMesh;
                        var mmr = mote.AddComponent<MeshRenderer>();
                        mmr.sharedMaterial = _nodeMaterial;
                        mmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    }
                    orbitRig.SetActive(false);

                    go.SetActive(false);
                    _nodes.Add(new PooledNode
                    {
                        go = go,
                        mf = mf,
                        mr = mr,
                        pbrHolderTf = pbrHolder.transform,
                        pbrMeshTf = pbrMeshGo.transform,
                        pbrMf = pbrMf,
                        pbrMr = pbrMr,
                        haloInnerGo = haloIn,
                        haloOuterGo = haloOut,
                        orbitRig = orbitRig.transform,
                        mpb = new MaterialPropertyBlock()
                    });
                }
            }

            if (_allies.Count == 0)
            {
                for (int i = 0; i < MaxAllies; i++)
                {
                    var go = new GameObject($"SymbioticAlly_{i}");
                    go.transform.SetParent(_alliesRoot, false);
                    var mf = go.AddComponent<MeshFilter>();
                    mf.sharedMesh = _lipidMesh;
                    var mr = go.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = _nodeMaterial;
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

                    var mpb = new MaterialPropertyBlock();
                    mpb.SetColor("_InstanceTint", PrimordiaPalette.S1BioCyan);
                    mpb.SetFloat("_InstanceBoost", 0.42f);
                    mr.SetPropertyBlock(mpb);

                    var tailGo = new GameObject("AllyFlagellum");
                    tailGo.transform.SetParent(go.transform, false);
                    tailGo.transform.localPosition = new Vector3(0f, 0f, -0.34f);
                    tailGo.AddComponent<MeshFilter>().sharedMesh = _flagellumMesh;
                    var fmr = tailGo.AddComponent<MeshRenderer>();
                    fmr.sharedMaterial = _nodeMaterial;
                    fmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    fmr.SetPropertyBlock(mpb);

                    Transform miteVisualTf = null;
                    if (era3Reg != null && era3Reg.charSymbioticMite != null)
                    {
                        var miteGo = Instantiate(era3Reg.charSymbioticMite, go.transform);
                        miteGo.name = "MitePbrVisualRoot";
                        Collider[] mCols = miteGo.GetComponentsInChildren<Collider>(true);
                        for (int c = 0; c < mCols.Length; c++)
                            if (mCols[c] != null) DestroyImmediate(mCols[c]);
                        Animator[] anims = miteGo.GetComponentsInChildren<Animator>(true);
                        for (int a = 0; a < anims.Length; a++)
                            if (anims[a] != null) anims[a].enabled = false;
                        Renderer[] mRenderers = miteGo.GetComponentsInChildren<Renderer>(true);
                        for (int r = 0; r < mRenderers.Length; r++)
                        {
                            if (mRenderers[r] == null) continue;
                            mRenderers[r].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                            mRenderers[r].receiveShadows = true;
                            if (mRenderers[r] is SkinnedMeshRenderer smr)
                            {
                                smr.updateWhenOffscreen = false;
                                Bounds lb = smr.localBounds;
                                lb.Expand(0.35f);
                                smr.localBounds = lb;
                            }
                        }
                        miteGo.SetActive(false);
                        miteVisualTf = miteGo.transform;
                    }

                    var trail = go.AddComponent<TrailRenderer>();
                    trail.time = 0.58f;
                    trail.startWidth = 0.24f;
                    trail.endWidth = 0.02f;
                    trail.sharedMaterial = _trailMaterial;
                    trail.startColor = new Color(PrimordiaPalette.S1BioCyan.r, PrimordiaPalette.S1BioCyan.g, PrimordiaPalette.S1BioCyan.b, 0.34f);
                    trail.endColor = new Color(PrimordiaPalette.S1BioCyan.r, PrimordiaPalette.S1BioCyan.g, PrimordiaPalette.S1BioCyan.b, 0f);
                    trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

                    go.SetActive(false);
                    CreateCarryVisualProp(go.transform, out GameObject allyCarryGo, out MeshFilter allyCarryMf, out MeshRenderer allyCarryMr, out MaterialPropertyBlock allyCarryMpb);
                    _allies.Add(new SymbioticAlly
                    {
                        go = go,
                        mf = mf,
                        mr = mr,
                        flagellumPivot = tailGo.transform,
                        miteVisualRoot = miteVisualTf,
                        trail = trail,
                        mpb = mpb,
                        carryVisualGo = allyCarryGo,
                        carryMf = allyCarryMf,
                        carryMr = allyCarryMr,
                        carryMpb = allyCarryMpb,
                        wanderDir = UnityEngine.Random.onUnitSphere,
                        phase = UnityEngine.Random.Range(0f, Mathf.PI * 2f),
                        freqScale = UnityEngine.Random.Range(0.84f, 1.18f)
                    });
                }
            }

            if (_suctionFilaments.Count == 0 && _nodesRoot != null)
            {
                for (int i = 0; i < MaxFilaments; i++)
                {
                    var fGo = new GameObject($"SuctionFilament_{i}");
                    fGo.transform.SetParent(_nodesRoot, false);
                    var lr = fGo.AddComponent<LineRenderer>();
                    lr.positionCount = 6;
                    lr.useWorldSpace = true;
                    lr.startWidth = 0.11f;
                    lr.endWidth = 0.03f;
                    lr.sharedMaterial = _trailMaterial;
                    lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    lr.receiveShadows = false;
                    fGo.SetActive(false);
                    _suctionFilaments.Add(lr);
                }
            }

            // Pre-warm del pool de Crias 3D reales para 0 Instantiate en runtime
            EnsureBroodlingPool();
        }

        private static GameObject CreateQuadChild(string name, Transform parent, Mesh quadMesh, Material mat, float scale)
        {
            var hGo = new GameObject(name);
            hGo.transform.SetParent(parent, false);
            hGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            hGo.transform.localScale = Vector3.one * scale;
            hGo.AddComponent<MeshFilter>().sharedMesh = quadMesh;
            var hmr = hGo.AddComponent<MeshRenderer>();
            hmr.sharedMaterial = mat;
            hmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            hmr.receiveShadows = false;
            hGo.SetActive(false);
            return hGo;
        }

        public void SetAutoSpawnsPaused(bool paused, bool clearExisting = false)
        {
            AutoSpawnsPaused = paused;
            if (!clearExisting) return;

            for (int i = 0; i < _nodes.Count; i++)
            {
                _nodes[i].active = false;
                _nodes[i].pulled = false;
                _nodes[i].isStreaming = false;
                _nodes[i].isElevatedCanopy = false;
                _nodes[i].canopyCapIndex = -1;
                if (_nodes[i].go != null) _nodes[i].go.SetActive(false);
            }
            for (int f = 0; f < _suctionFilaments.Count; f++)
            {
                if (_suctionFilaments[f] != null && _suctionFilaments[f].gameObject.activeSelf)
                    _suctionFilaments[f].gameObject.SetActive(false);
            }
            for (int i = 0; i < _allies.Count; i++)
            {
                _allies[i].carryingFood = false;
                if (_allies[i].carryVisualGo != null) _allies[i].carryVisualGo.SetActive(false);
            }
            DeactivateAllMicroplastics();
            DeactivateAllBroodlings();
        }

        public void PopulateInitialNodesIfNeeded()
        {
            if (_cfg == null && ScaleSpaceManager.Instance != null && ScaleSpaceManager.Instance.ActiveRig != null)
                _cfg = ScaleSpaceManager.Instance.ActiveRig.Config;
            if (_cfg == null) return;
            EnsureInitializedFallback();

            int desired = EconomyManager.Instance != null ? EconomyManager.Instance.MaxActiveNodes : 48;
            desired = Mathf.Clamp(desired, 30, PoolSize);
            int cur = CountAmbientNodes();
            for (int i = cur; i < desired; i++)
                TrySpawnOneNode();
            if (_scaleIndex <= 2 && !AutoSpawnsPaused)
                SyncMicroplasticsForScale();
        }

        public int SpawnTutorialAtpRing(Vector3 center, int count = 5, float radius = 3.6f)
        {
            if (_cfg == null && ScaleSpaceManager.Instance != null && ScaleSpaceManager.Instance.ActiveRig != null)
                _cfg = ScaleSpaceManager.Instance.ActiveRig.Config;
            if (_cfg == null) return 0;
            EnsureInitializedFallback();

            int spawned = 0;
            float clampedR = Mathf.Clamp(radius, 2.0f, 7.5f);
            for (int i = 0; i < count; i++)
            {
                PooledNode free = AcquireFreeNode();
                if (free == null) break;
                float ang = (i / (float)Mathf.Max(1, count)) * Mathf.PI * 2f + 0.35f;
                Vector3 pos = new Vector3(center.x + Mathf.Cos(ang) * clampedR, _cfg.playPlaneHeight, center.z + Mathf.Sin(ang) * clampedR);
                Vector2 xz = new Vector2(pos.x, pos.z);
                if (xz.magnitude > 9.0f)
                {
                    xz = xz.normalized * 9.0f;
                    pos.x = xz.x;
                    pos.z = xz.y;
                }
                pos.y = GroundYAt(pos.x, pos.z);
                ConfigureNodeAppearance(free, 1, pos);
                spawned++;
            }
            return spawned;
        }

        /// <summary>
        /// Consulta sin alocaciones si existe comida recolectable (excluye Microplásticos y Fragmentos Radiactivos)
        /// dentro del cono frontal horizontal del jugador.
        /// </summary>
        public bool HasCollectibleFoodInForwardCone(Vector3 origin, Vector3 forwardDir, float maxRadius, float minDot = 0.65f)
        {
            float fx = forwardDir.x;
            float fz = forwardDir.z;
            float fLenSq = fx * fx + fz * fz;
            if (fLenSq < 0.0001f || maxRadius <= 0.01f)
                return false;
            float invFLen = 1f / Mathf.Sqrt(fLenSq);
            fx *= invFLen;
            fz *= invFLen;

            float maxRSq = maxRadius * maxRadius;
            for (int i = 0; i < _nodes.Count; i++)
            {
                PooledNode n = _nodes[i];
                if (!n.active || n.go == null) continue;
                Vector3 pos = n.go.transform.position;
                if (n.isElevatedCanopy && Mathf.Abs(pos.y - origin.y) > 2.2f)
                    continue;
                float dx = pos.x - origin.x;
                float dz = pos.z - origin.z;
                float dSq = dx * dx + dz * dz;
                if (dSq <= 0.0001f || dSq > maxRSq) continue;
                float dot = (dx * fx + dz * fz) / Mathf.Sqrt(dSq);
                if (dot >= minDot)
                    return true;
            }
            return false;
        }

        public void SampleActiveEra3FoodScalesDebug(List<Vector2> outIdAndRatio)
        {
            if (outIdAndRatio == null) return;
            outIdAndRatio.Clear();
            for (int i = 0; i < _nodes.Count; i++)
            {
                PooledNode n = _nodes[i];
                if (!n.active || n.go == null || n.pulled || n.isStreaming || n.baseScale <= 0.0001f) continue;
                outIdAndRatio.Add(new Vector2(i, n.go.transform.localScale.x / n.baseScale));
            }
        }

        public void SpawnDebugFoodNodeAt(Vector3 worldPos, int tier = 1)
        {
            if (_cfg == null && ScaleSpaceManager.Instance != null && ScaleSpaceManager.Instance.ActiveRig != null)
                _cfg = ScaleSpaceManager.Instance.ActiveRig.Config;
            if (_cfg == null) return;
            EnsureInitializedFallback();
            PooledNode free = AcquireFreeNode();
            if (free == null) return;
            worldPos.y = GroundYAt(worldPos.x, worldPos.z);
            ConfigureNodeAppearance(free, Mathf.Clamp(tier, 1, 3), worldPos);
        }

        public int CountActiveNodesByTier(int tier)
        {
            int c = 0;
            for (int i = 0; i < _nodes.Count; i++)
                if (_nodes[i].active && _nodes[i].tier == tier) c++;
            return c;
        }

        public void ConfigureForScale(int scaleIndex, ScaleConfig cfg)
        {
            _scaleIndex = Mathf.Clamp(scaleIndex, 1, 3);
            _cfg = cfg;
            TotalCanopyTrufflesCollectedDebug = 0;
            _canopyRespawnTimer = 3.5f;
            EnsureInitializedFallback();

            for (int i = 0; i < _nodes.Count; i++)
            {
                _nodes[i].active = false;
                _nodes[i].pulled = false;
                _nodes[i].isStreaming = false;
                _nodes[i].isElevatedCanopy = false;
                _nodes[i].canopyCapIndex = -1;
                _nodes[i].go.SetActive(false);
            }

            for (int i = 0; i < _allies.Count; i++)
            {
                _allies[i].appliedVisualTier = -1;
                _allies[i].carryingFood = false;
                if (_allies[i].carryVisualGo != null) _allies[i].carryVisualGo.SetActive(false);
            }

            int desired = EconomyManager.Instance != null ? EconomyManager.Instance.MaxActiveNodes : 64;
            desired = Mathf.Clamp(desired, _scaleIndex >= 3 ? 12 : 30, PoolSize);
            for (int i = 0; i < desired; i++)
                TrySpawnOneNode();

            if (_scaleIndex >= 3)
            {
                EnsureCanopyTruffles(maxActive: 5);
                DeactivateAllMicroplastics();
            }
            else
            {
                DeactivateAllRadioactiveShards();
                SyncMicroplasticsForScale();
            }

            DeactivateAllBroodlings();
            SyncSymbioticAllies();
        }

        private void EnsureRadioactiveShardsPool()
        {
            if (_radShardsBuilt) return;
            _radShardsBuilt = true;
            var rootGo = new GameObject("__RadioactiveShardPool");
            rootGo.transform.SetParent(transform, false);
            _radShardRoot = rootGo.transform;

            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null) lit = Shader.Find("Universal Render Pipeline/Simple Lit");
            if (lit != null)
            {
                _radShardMat = new Material(lit) { enableInstancing = true };
                _radShardMat.SetColor("_BaseColor", new Color(0.56f, 1.00f, 0.24f, 1f));
                _radShardMat.SetColor("_EmissionColor", new Color(0.85f, 2.15f, 0.35f, 1f));
                _radShardMat.EnableKeyword("_EMISSION");
                _radShardMat.SetFloat("_Metallic", 0.65f);
                _radShardMat.SetFloat("_Smoothness", 0.68f);

                _radShardHaloMat = new Material(lit) { enableInstancing = true };
                _radShardHaloMat.SetColor("_BaseColor", new Color(0.88f, 0.56f, 0.16f, 1f));
                _radShardHaloMat.SetColor("_EmissionColor", new Color(1.65f, 0.90f, 0.22f, 1f));
                _radShardHaloMat.EnableKeyword("_EMISSION");
            }

            Mesh shardMesh = _crystalMesh != null ? _crystalMesh : _sporeMesh;
            for (int i = 0; i < MaxRadioactiveShards; i++)
            {
                var go = new GameObject($"RadShard_{i}");
                go.transform.SetParent(_radShardRoot, false);
                var mf = go.AddComponent<MeshFilter>();
                mf.sharedMesh = shardMesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = _radShardMat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;

                // Anillo fino de cobre-radiactivo alrededor de la esquirla
                var coreRing = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(coreRing.GetComponent<Collider>());
                coreRing.name = "CopperBand";
                coreRing.transform.SetParent(go.transform, false);
                coreRing.transform.localScale = new Vector3(0.45f, 0.14f, 0.45f);
                coreRing.transform.localEulerAngles = new Vector3(0f, 45f, 18f);
                var cmr = coreRing.GetComponent<MeshRenderer>();
                if (cmr != null)
                {
                    cmr.sharedMaterial = _radShardHaloMat;
                    cmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    cmr.receiveShadows = false;
                }

                go.transform.localScale = Vector3.one * 0.68f;
                go.SetActive(false);
                _radShards.Add(new RadioactiveShard
                {
                    active = false,
                    phase = i * 1.37f,
                    go = go,
                    tf = go.transform
                });
            }
        }

        private void DeactivateAllRadioactiveShards()
        {
            for (int i = 0; i < _radShards.Count; i++)
            {
                _radShards[i].active = false;
                if (_radShards[i].go != null) _radShards[i].go.SetActive(false);
            }
        }

        private void EnsureMicroplasticsPool()
        {
            if (_microplasticsBuilt) return;
            _microplasticsBuilt = true;

            var rootGo = new GameObject("__MicroplasticsPool");
            rootGo.transform.SetParent(transform, false);
            _microplasticRoot = rootGo.transform;

            for (int v = 0; v < 3; v++)
                _microplasticMeshes[v] = CreateMicroplasticClusterMesh(v);

            BuildMicroplasticTextures();

            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null) lit = Shader.Find("Universal Render Pipeline/Simple Lit");
            if (lit != null)
            {
                _microplasticMat = new Material(lit)
                {
                    name = "Mat_MicroplasticPolymer",
                    enableInstancing = true
                };
                if (_microplasticBaseTex != null)
                    _microplasticMat.SetTexture("_BaseMap", _microplasticBaseTex);
                _microplasticMat.SetColor("_BaseColor", Color.white);
                _microplasticMat.SetFloat("_Smoothness", 0.78f);
                _microplasticMat.SetFloat("_Metallic", 0.14f);
                if (_microplasticEmissionTex != null)
                    _microplasticMat.SetTexture("_EmissionMap", _microplasticEmissionTex);
                _microplasticMat.SetColor("_EmissionColor", new Color(0.42f, 1.00f, 0.22f, 1f) * 1.25f);
                _microplasticMat.EnableKeyword("_EMISSION");
            }

            for (int i = 0; i < MaxMicroplastics; i++)
            {
                var go = new GameObject($"Microplastic_{i}");
                go.transform.SetParent(_microplasticRoot, false);
                var mf = go.AddComponent<MeshFilter>();
                mf.sharedMesh = _microplasticMeshes[i % 3];
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = _microplasticMat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
                float bScale = 1.12f + (i % 3) * 0.11f;
                go.transform.localScale = Vector3.one * bScale;
                go.SetActive(false);

                Vector3 axis = new Vector3(
                    ((i * 37) % 100) / 100f - 0.5f,
                    0.85f + ((i * 19) % 40) / 100f,
                    ((i * 53) % 100) / 100f - 0.5f).normalized;

                _microplastics.Add(new MicroplasticNode
                {
                    active = false,
                    pulled = false,
                    phase = i * 1.13f,
                    baseScale = bScale,
                    spinAxis = axis,
                    go = go,
                    tf = go.transform,
                    mf = mf,
                    mr = mr
                });
            }
        }

        private void BuildMicroplasticTextures()
        {
            const int size = 256;
            _microplasticBaseTex = new Texture2D(size, size, TextureFormat.RGBA32, true)
            {
                name = "Tex_MicroplasticPolymer_Base",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            _microplasticEmissionTex = new Texture2D(size, size, TextureFormat.RGBA32, true)
            {
                name = "Tex_MicroplasticPolymer_Emission",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            var basePixels = new Color32[size * size];
            var emisPixels = new Color32[size * size];
            Color32 polyLight = new Color32(198, 218, 214, 255);
            Color32 polyMid = new Color32(138, 168, 174, 255);
            Color32 polyDark = new Color32(82, 108, 114, 255);
            Color32 acidGreen = new Color32(107, 255, 56, 255);

            var rng = new System.Random(20261227);
            for (int y = 0; y < size; y++)
            {
                float v = y / (float)(size - 1);
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)(size - 1);
                    float edgeDist = Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v));

                    // Base polímero sintético desgastado con vetas sutiles y grano industrial
                    float grain = Mathf.PerlinNoise(u * 14f + 3.1f, v * 14f + 7.4f);
                    float streak = Mathf.PerlinNoise(u * 4f + 1.2f, v * 28f + 5.6f);
                    float t = Mathf.Clamp01(grain * 0.55f + streak * 0.45f);
                    Color c = Color.Lerp(polyDark, Color.Lerp(polyMid, polyLight, t), Mathf.Clamp01(t * 1.15f));

                    // Franja diagonal sutil tipo etiqueta/empaque reciclado opaco
                    float diag = Mathf.Abs((u + v) - 1.0f);
                    if (diag > 0.14f && diag < 0.21f)
                        c = Color.Lerp(c, new Color(0.55f, 0.78f, 0.76f, 1f), 0.35f);

                    float eIntensity = 0f;
                    // Ribete perimetral fino verde-ácido (#6BFF38) para lectura inmediata en Zona Tóxica
                    if (edgeDist < 0.065f)
                        eIntensity = Mathf.Clamp01(1f - edgeDist / 0.065f);

                    int idx = y * size + x;
                    basePixels[idx] = c;
                    emisPixels[idx] = new Color32(
                        (byte)(acidGreen.r * eIntensity),
                        (byte)(acidGreen.g * eIntensity),
                        (byte)(acidGreen.b * eIntensity),
                        255);
                }
            }

            // Rayaduras lineales y micro-fracturas sobre el polímero
            for (int s = 0; s < 42; s++)
            {
                float x0 = (float)rng.NextDouble() * size;
                float y0 = (float)rng.NextDouble() * size;
                float ang = (float)(rng.NextDouble() * Math.PI);
                float len = 28f + (float)rng.NextDouble() * 96f;
                float dx = Mathf.Cos(ang);
                float dy = Mathf.Sin(ang);
                bool glowCrack = s < 10;

                for (int step = 0; step < (int)len; step++)
                {
                    int px = Mathf.RoundToInt(x0 + dx * step);
                    int py = Mathf.RoundToInt(y0 + dy * step);
                    if (px < 1 || px >= size - 1 || py < 1 || py >= size - 1) continue;
                    int idx = py * size + px;
                    basePixels[idx] = glowCrack
                        ? new Color32(215, 240, 228, 255)
                        : new Color32(232, 242, 240, 255);
                    if (glowCrack)
                    {
                        emisPixels[idx] = new Color32(82, 225, 42, 255);
                        emisPixels[idx + 1] = new Color32(45, 130, 24, 255);
                    }
                }
            }

            // Motas sintéticas
            for (int d = 0; d < 180; d++)
            {
                int px = rng.Next(2, size - 2);
                int py = rng.Next(2, size - 2);
                Color32 speck = (d % 3 == 0) ? new Color32(66, 86, 90, 255) : new Color32(226, 236, 232, 255);
                basePixels[py * size + px] = speck;
            }

            _microplasticBaseTex.SetPixels32(basePixels);
            _microplasticBaseTex.Apply(updateMipmaps: true, makeNoLongerReadable: true);
            _microplasticEmissionTex.SetPixels32(emisPixels);
            _microplasticEmissionTex.Apply(updateMipmaps: true, makeNoLongerReadable: true);
        }

        private static Mesh CreateMicroplasticClusterMesh(int variant)
        {
            var verts = new List<Vector3>(180);
            var uvs = new List<Vector2>(180);
            var tris = new List<int>(240);

            int shardCount = variant == 2 ? 3 : 2;
            for (int s = 0; s < shardCount; s++)
            {
                Vector3 center;
                Quaternion rot;
                Vector2[] poly;
                float thickness;

                if (s == 0)
                {
                    center = Vector3.zero;
                    rot = Quaternion.Euler(18f + variant * 11f, variant * 42f, -14f);
                    thickness = 0.055f;
                    poly = variant == 0
                        ? new[] { new Vector2(-0.34f, -0.18f), new Vector2(0.08f, -0.32f), new Vector2(0.38f, -0.05f), new Vector2(0.22f, 0.28f), new Vector2(-0.26f, 0.22f) }
                        : new[] { new Vector2(-0.42f, -0.12f), new Vector2(0.16f, -0.24f), new Vector2(0.44f, 0.06f), new Vector2(0.08f, 0.22f), new Vector2(-0.32f, 0.14f) };
                }
                else if (s == 1)
                {
                    center = new Vector3(0.20f, 0.16f, -0.14f);
                    rot = Quaternion.Euler(-48f, 68f + variant * 28f, 32f);
                    thickness = 0.042f;
                    poly = new[] { new Vector2(-0.24f, -0.12f), new Vector2(0.28f, -0.18f), new Vector2(0.34f, 0.12f), new Vector2(-0.18f, 0.18f) };
                }
                else
                {
                    center = new Vector3(-0.22f, -0.08f, 0.18f);
                    rot = Quaternion.Euler(62f, -35f, 44f);
                    thickness = 0.038f;
                    poly = new[] { new Vector2(-0.22f, -0.14f), new Vector2(0.18f, -0.10f), new Vector2(0.26f, 0.16f), new Vector2(-0.08f, 0.22f), new Vector2(-0.28f, 0.04f) };
                }

                AddFlatFacetedPrismShard(verts, uvs, tris, center, rot, poly, thickness);
            }

            var mesh = new Mesh
            {
                name = $"MicroplasticShardCluster_{variant}"
            };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void AddFlatFacetedPrismShard(
            List<Vector3> verts,
            List<Vector2> uvs,
            List<int> tris,
            Vector3 center,
            Quaternion rot,
            Vector2[] poly,
            float thickness)
        {
            int n = poly.Length;
            float halfT = thickness * 0.5f;
            float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
            for (int i = 0; i < n; i++)
            {
                if (poly[i].x < minX) minX = poly[i].x;
                if (poly[i].x > maxX) maxX = poly[i].x;
                if (poly[i].y < minY) minY = poly[i].y;
                if (poly[i].y > maxY) maxY = poly[i].y;
            }

            Vector3 ToWorld(Vector2 p, float z) => center + rot * new Vector3(p.x, z, p.y);
            Vector2 ToUv(Vector2 p) => new Vector2(Mathf.InverseLerp(minX, maxX, p.x), Mathf.InverseLerp(minY, maxY, p.y));

            void PushTri(Vector3 a, Vector3 b, Vector3 c, Vector2 uva, Vector2 uvb, Vector2 uvc)
            {
                int start = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c);
                uvs.Add(uva); uvs.Add(uvb); uvs.Add(uvc);
                tris.Add(start); tris.Add(start + 1); tris.Add(start + 2);
            }

            // Cara superior (+halfT) y cara inferior (-halfT) sin vértices compartidos para normales duras
            Vector3 topCenter = ToWorld(Vector2.zero, halfT);
            Vector3 botCenter = ToWorld(Vector2.zero, -halfT);
            Vector2 midUv = new Vector2(0.5f, 0.5f);

            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                Vector3 ti = ToWorld(poly[i], halfT);
                Vector3 tj = ToWorld(poly[j], halfT);
                Vector3 bi = ToWorld(poly[i], -halfT);
                Vector3 bj = ToWorld(poly[j], -halfT);
                Vector2 uvi = ToUv(poly[i]);
                Vector2 uvj = ToUv(poly[j]);

                PushTri(topCenter, tj, ti, midUv, uvj, uvi);
                PushTri(botCenter, bi, bj, midUv, uvi, uvj);

                // Canto lateral con ribete emisivo en UV borde
                Vector2 e0 = new Vector2(0.01f, 0.01f);
                Vector2 e1 = new Vector2(0.99f, 0.01f);
                Vector2 e2 = new Vector2(0.99f, 0.05f);
                Vector2 e3 = new Vector2(0.01f, 0.05f);
                PushTri(ti, tj, bj, e0, e1, e2);
                PushTri(ti, bj, bi, e0, e2, e3);
            }
        }

        private void DeactivateAllMicroplastics()
        {
            for (int i = 0; i < _microplastics.Count; i++)
            {
                _microplastics[i].active = false;
                _microplastics[i].pulled = false;
                _microplastics[i].channelTimer = 0f;
                _microplastics[i].respawnCooldown = 0f;
                if (_microplastics[i].go != null)
                    _microplastics[i].go.SetActive(false);
            }
        }

        private void SyncMicroplasticsForScale()
        {
            if (_cfg == null || _scaleIndex >= 3)
            {
                DeactivateAllMicroplastics();
                return;
            }
            EnsureMicroplasticsPool();
            DeactivateAllMicroplastics();

            int targetCount = _scaleIndex == 2 ? 14 : 12;
            targetCount = Mathf.Clamp(targetCount, 0, _microplastics.Count);
            for (int i = 0; i < targetCount; i++)
                TryPlaceMicroplastic(_microplastics[i], i, targetCount);
        }

        private bool TryPlaceMicroplastic(MicroplasticNode node, int slotIndex = -1, int totalSlots = 12)
        {
            if (node == null || _cfg == null || _scaleIndex >= 3) return false;
            float rMin = _scaleIndex == 2 ? Mathf.Max(_cfg.zone2Radius + 2.5f, 25.5f) : Mathf.Max(_cfg.zone2Radius + 2.2f, 20.7f);
            float rMax = Mathf.Max(rMin + 1.0f, _cfg.playableRadius - 1.0f);
            const float minSpacingSqr = 3.0f * 3.0f;

            Vector3 chosen = Vector3.zero;
            bool ok = false;
            for (int attempt = 0; attempt < 16; attempt++)
            {
                float ang;
                if (slotIndex >= 0 && attempt == 0)
                    ang = (slotIndex / (float)Mathf.Max(1, totalSlots)) * Mathf.PI * 2f + UnityEngine.Random.Range(-0.18f, 0.18f);
                else
                    ang = UnityEngine.Random.Range(0f, Mathf.PI * 2f);

                float dist = UnityEngine.Random.Range(rMin, rMax);
                float cx = Mathf.Cos(ang) * dist;
                float cz = Mathf.Sin(ang) * dist;

                if (_scaleIndex >= 2 && ScaleSpaceManager.Instance != null && ScaleSpaceManager.Instance.ActiveRig != null)
                {
                    IReadOnlyList<Vector3> obsList = ScaleSpaceManager.Instance.ActiveRig.Obstacles;
                    bool blocked = false;
                    if (obsList != null)
                    {
                        for (int o = 0; o < obsList.Count; o++)
                        {
                            Vector3 obs = obsList[o];
                            float dxO = cx - obs.x;
                            float dzO = cz - obs.y;
                            float clearR = obs.z + 0.8f;
                            if (dxO * dxO + dzO * dzO < clearR * clearR) { blocked = true; break; }
                        }
                    }
                    if (blocked) continue;
                }

                bool spaced = true;
                for (int i = 0; i < _microplastics.Count; i++)
                {
                    MicroplasticNode other = _microplastics[i];
                    if (other == node || !other.active) continue;
                    float dx = cx - other.homePos.x;
                    float dz = cz - other.homePos.z;
                    if (dx * dx + dz * dz < minSpacingSqr) { spaced = false; break; }
                }
                if (!spaced) continue;

                chosen = new Vector3(cx, GroundYAt(cx, cz) + 0.18f, cz);
                ok = true;
                break;
            }

            if (!ok)
            {
                float ang = slotIndex >= 0 ? (slotIndex / (float)Mathf.Max(1, totalSlots)) * Mathf.PI * 2f : UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                float dist = Mathf.Lerp(rMin, rMax, 0.5f);
                float cx = Mathf.Cos(ang) * dist;
                float cz = Mathf.Sin(ang) * dist;
                chosen = new Vector3(cx, GroundYAt(cx, cz) + 0.18f, cz);
            }

            node.active = true;
            node.pulled = false;
            node.channelTimer = 0f;
            node.respawnCooldown = 0f;
            node.homePos = chosen;
            node.tf.position = chosen;
            node.tf.rotation = Quaternion.Euler(UnityEngine.Random.Range(-18f, 18f), UnityEngine.Random.Range(0f, 360f), UnityEngine.Random.Range(-18f, 18f));
            node.tf.localScale = Vector3.one * node.baseScale;
            node.go.SetActive(true);
            return true;
        }

        private void UpdateMicroplastics(float dt, EconomyManager eco)
        {
            if (_scaleIndex >= 3 || _microplastics.Count == 0) return;
            PlayerOrganismController pl = PlayerOrganismController.Instance;
            Transform pTf = pl != null ? pl.transform : null;
            Vector3 pPos = pTf != null ? pTf.position : Vector3.zero;
            float absR = eco != null ? eco.AbsorptionRadius : 2.4f;
            float resist = eco != null ? eco.ResistanceFactor : 0f;
            int resLvl = eco != null ? eco.ResistanceLevel : 0;
            float channelDelay = resLvl < 1 ? 0.65f : Mathf.Lerp(0.10f, 0.0f, resist);
            float basePull = (eco != null ? eco.MagnetPullSpeed : 8.5f) * Mathf.Lerp(0.85f, 1.55f, resist);
            float t = Time.time;

            int targetActive = _scaleIndex == 2 ? 14 : 12;
            for (int i = 0; i < _microplastics.Count; i++)
            {
                MicroplasticNode m = _microplastics[i];
                if (!m.active)
                {
                    if (!AutoSpawnsPaused && i < targetActive && m.respawnCooldown > 0f)
                    {
                        m.respawnCooldown -= dt;
                        if (m.respawnCooldown <= 0f)
                            TryPlaceMicroplastic(m);
                    }
                    continue;
                }

                if (!m.pulled)
                {
                    float bob = Mathf.Sin(t * 2.1f + m.phase) * 0.08f;
                    m.tf.position = new Vector3(m.homePos.x, m.homePos.y + bob, m.homePos.z);
                    m.tf.Rotate(m.spinAxis, dt * 36f, Space.World);

                    if (pTf != null)
                    {
                        float d = Vector2.Distance(new Vector2(m.tf.position.x, m.tf.position.z), new Vector2(pPos.x, pPos.z));
                        if (d <= absR)
                        {
                            if (channelDelay > 0.02f && m.channelTimer < channelDelay)
                            {
                                m.channelTimer += dt;
                                float jitter = 1f + Mathf.Sin(t * 26f) * 0.09f;
                                m.tf.localScale = Vector3.one * (m.baseScale * jitter);
                            }
                            else
                            {
                                m.pulled = true;
                                m.pullSpeed = basePull;
                            }
                        }
                        else if (m.channelTimer > 0f)
                        {
                            float decayRate = resLvl < 1 ? 2.5f : 2.0f;
                            m.channelTimer = Mathf.Max(0f, m.channelTimer - dt * decayRate);
                            m.tf.localScale = Vector3.one * m.baseScale;
                        }
                    }
                }
                else
                {
                    if (pTf == null)
                    {
                        m.pulled = false;
                        continue;
                    }
                    m.pullSpeed += dt * 16f;
                    Vector3 toDest = pPos - m.tf.position;
                    float dist = toDest.magnitude;
                    if (dist < 0.80f)
                    {
                        Vector3 collectPos = m.tf.position;
                        m.active = false;
                        m.pulled = false;
                        m.channelTimer = 0f;
                        m.respawnCooldown = 14f;
                        m.go.SetActive(false);

                        bool affGained = eco != null && eco.RecordMicroplasticCollected(collectPos);
                        Color acidCol = PrimordiaPalette.Hex("#6BFF38");
                        ShockwavePulseEffect.Instance?.SpawnCollectPop(collectPos, acidCol);
                        PrimordiaAudio.Instance?.PlayCanopyTrufflePickup();
                        string pKey = affGained ? "popup.microplastic_affinity" : "popup.microplastic";
                        SpecialPopupRequested?.Invoke(LocalizationManager.Get(pKey), collectPos + Vector3.up * 0.9f, acidCol);
                    }
                    else
                    {
                        m.tf.position += toDest.normalized * Mathf.Min(dist, m.pullSpeed * dt);
                        m.tf.Rotate(m.spinAxis, dt * 120f, Space.World);
                        float shrink = Mathf.Lerp(0.45f, 1.0f, Mathf.Clamp01(dist / 2.2f));
                        m.tf.localScale = Vector3.one * (m.baseScale * shrink);
                    }
                }
            }
        }

        public void SyncRadioactiveShardsForActiveChunks(List<Vector3> activeRuinCenters)
        {
            if (_scaleIndex < 3) return;
            EnsureRadioactiveShardsPool();
            DeactivateAllRadioactiveShards();
            if (activeRuinCenters == null || activeRuinCenters.Count == 0) return;

            bool bioMode = Scale3ChunkManager.IsBiomechActiveInEra3;
            int idx = 0;
            for (int r = 0; r < activeRuinCenters.Count; r++)
            {
                Vector3 rc = activeRuinCenters[r];
                int seed = (Mathf.RoundToInt(rc.x) * 73856093) ^ (Mathf.RoundToInt(rc.z) * 19349663) ^ 48271;
                var rng = new System.Random(seed);
                int count = bioMode ? 10 : (5 + rng.Next(0, 3));
                float rCol = Scale3ChunkManager.Instance != null
                    ? Scale3ChunkManager.Instance.GetRuinCollisionRadiusForWorldPos(rc)
                    : 4.5f;

                int clusterCount = rng.Next(2, 4);
                var clusterAngles = new float[clusterCount];
                float firstAng = (float)(rng.NextDouble() * Math.PI * 2.0);
                clusterAngles[0] = firstAng;
                for (int c = 1; c < clusterCount; c++)
                {
                    float gap = 1.15f + (float)rng.NextDouble() * 1.65f;
                    clusterAngles[c] = clusterAngles[c - 1] + gap;
                }

                for (int k = 0; k < count && idx < _radShards.Count; k++)
                {
                    RadioactiveShard s = _radShards[idx++];
                    float baseAng = clusterAngles[rng.Next(0, clusterCount)];
                    float jitter = ((float)rng.NextDouble() * 2f - 1f) * 0.48f;
                    float ang = baseAng + jitter;
                    float minDist = bioMode ? Mathf.Max(6.5f, rCol + 1.5f) : (rCol + 2.0f);
                    float maxDist = bioMode ? 17.5f : (rCol + 12.5f);
                    float dist = Mathf.Lerp(minDist, maxDist, (float)rng.NextDouble());
                    float wx = Mathf.Clamp(rc.x + Mathf.Cos(ang) * dist, -160f, 160f);
                    float wz = Mathf.Clamp(rc.z + Mathf.Sin(ang) * dist, -160f, 160f);
                    if (Scale3ChunkManager.Instance != null && Scale3ChunkManager.Instance.IsPointBlockedByRuinPillar(new Vector2(wx, wz), 1.4f))
                    {
                        dist += 3.6f;
                        wx = Mathf.Clamp(rc.x + Mathf.Cos(ang) * dist, -160f, 160f);
                        wz = Mathf.Clamp(rc.z + Mathf.Sin(ang) * dist, -160f, 160f);
                    }
                    float wy = SampleSurfaceY(wx, wz) + 0.58f;
                    s.active = true;
                    s.pulled = false;
                    s.pullSpeed = 0f;
                    s.ruinCenter = rc;
                    s.homePos = new Vector3(wx, wy, wz);
                    s.respawnCooldown = 0f;
                    s.tf.position = s.homePos;
                    s.go.SetActive(true);
                }
            }
        }

        public void GetActivePulledShardPositions(List<Vector3> outPositions)
        {
            if (outPositions == null) return;
            for (int i = 0; i < _radShards.Count; i++)
            {
                var s = _radShards[i];
                if (s != null && s.active && s.pulled && s.tf != null)
                    outPositions.Add(s.tf.position);
            }
        }

        public int TriggerRadioactiveShardMagnetPulse(Vector3 center, float radius)
        {
            if (_scaleIndex < 3 || _radShards.Count == 0) return 0;
            int pulledCount = 0;
            float baseSpd = (EconomyManager.Instance != null ? EconomyManager.Instance.MagnetPullSpeed : 9f) * 1.65f;
            Vector2 cXZ = new Vector2(center.x, center.z);
            for (int i = 0; i < _radShards.Count; i++)
            {
                RadioactiveShard s = _radShards[i];
                if (!s.active || s.pulled) continue;
                if (Vector2.Distance(new Vector2(s.tf.position.x, s.tf.position.z), cXZ) <= radius)
                {
                    s.pulled = true;
                    s.pullSpeed = baseSpd;
                    pulledCount++;
                }
            }
            return pulledCount;
        }

        public bool TryGetNearestRadioactiveShard(Vector3 from, out Vector3 worldPos)
        {
            worldPos = Vector3.zero;
            float best = float.MaxValue;
            bool found = false;
            for (int i = 0; i < _radShards.Count; i++)
            {
                RadioactiveShard s = _radShards[i];
                if (!s.active) continue;
                float d = Vector2.Distance(new Vector2(from.x, from.z), new Vector2(s.homePos.x, s.homePos.z));
                if (d < best)
                {
                    best = d;
                    worldPos = s.homePos;
                    found = true;
                }
            }
            return found;
        }

        private void UpdateRadioactiveShards(float dt, EconomyManager eco)
        {
            if (_scaleIndex < 3 || _radShards.Count == 0) return;
            PlayerOrganismController pl = PlayerOrganismController.Instance;
            if (pl == null) return;
            Vector3 pPos = pl.transform.position;
            float absorbR = Mathf.Max(2.4f, eco != null ? eco.AbsorptionRadius * 0.72f : 2.6f);
            float t = Time.time;

            for (int i = 0; i < _radShards.Count; i++)
            {
                RadioactiveShard s = _radShards[i];
                if (!s.active)
                {
                    if (s.respawnCooldown > 0f)
                    {
                        s.respawnCooldown -= dt;
                        if (s.respawnCooldown <= 0f && s.go != null)
                        {
                            s.active = true;
                            s.tf.position = s.homePos;
                            s.tf.localScale = Vector3.one * s.baseScale;
                            s.go.SetActive(true);
                        }
                    }
                    continue;
                }

                if (!s.pulled)
                {
                    float bob = Mathf.Sin(t * 3.1f + s.phase) * 0.14f;
                    s.tf.position = new Vector3(s.homePos.x, s.homePos.y + bob, s.homePos.z);
                    s.tf.Rotate(Vector3.up, dt * 78f, Space.World);
                    float pulse = 1.04f + 0.14f * Mathf.Sin(t * 2.8f + s.phase);
                    s.tf.localScale = Vector3.one * (s.baseScale * pulse);
                }
                else
                {
                    s.pullSpeed += dt * 16f;
                    Vector3 toP = (pPos + Vector3.up * 0.35f) - s.tf.position;
                    float d = toP.magnitude;
                    if (d > 0.05f)
                        s.tf.position += (toP / d) * Mathf.Min(d, s.pullSpeed * dt);
                    s.tf.Rotate(Vector3.up, dt * 180f, Space.World);
                }

                float dx = pPos.x - s.tf.position.x;
                float dz = pPos.z - s.tf.position.z;
                if (dx * dx + dz * dz <= absorbR * absorbR)
                {
                    Vector3 collectPos = s.tf.position;
                    s.active = false;
                    s.pulled = false;
                    s.respawnCooldown = 35f;
                    s.go.SetActive(false);

                    if (eco != null)
                    {
                        eco.CollectResource(3, collectPos, collectedByPlayer: true, extraMultiplier: 1.5, isColossalSource: false);
                        eco.AddTechAssimilation(1);
                    }
                    Scale3ChunkManager.Instance?.RecordRadioactiveShardAt(s.homePos);
                    ShockwavePulseEffect.Instance?.SpawnCollectPop(collectPos, new Color(0.56f, 1.00f, 0.24f, 1f));
                    PrimordiaAudio.Instance?.PlayCanopyTrufflePickup();
                    SpecialPopupRequested?.Invoke(LocalizationManager.Get("popup.radioactive_shard"), collectPos + Vector3.up * 0.9f, new Color(0.56f, 1.00f, 0.24f, 1f));
                }
            }
        }

        private void EnsureInitializedFallback()
        {
            if (_sporeMesh == null) _sporeMesh = sporeMesh;
            if (_lipidMesh == null) _lipidMesh = lipidMesh;
            if (_rnaHelixMesh == null) _rnaHelixMesh = rnaHelixMesh;
            if (_crystalMesh == null) _crystalMesh = crystalMesh;
            if (_flagellumMesh == null) _flagellumMesh = flagellumMesh;
            if (_tardigradeMesh == null) _tardigradeMesh = tardigradeMesh;
            if (_jellyBellMesh == null) _jellyBellMesh = jellyBellMesh;
            if (_mantaMesh == null) _mantaMesh = mantaMesh;
            if (_nodeMaterial == null) _nodeMaterial = nodeMaterial;

            if (_sporeMesh == null)
            {
                var tmp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                _sporeMesh = tmp.GetComponent<MeshFilter>().sharedMesh;
                DestroyImmediate(tmp);
            }
            if (_lipidMesh == null)
                _lipidMesh = ProceduralMeshFactory.CreateBacillusBodyMesh(0.20f, 0.34f, 12, 14);
            if (_rnaHelixMesh == null)
                _rnaHelixMesh = ProceduralMeshFactory.CreateRnaHelixRibbonMesh(0.66f, 0.18f);
            if (_crystalMesh == null)
                _crystalMesh = ProceduralMeshFactory.CreateResourceCrystalMesh();
            if (_flagellumMesh == null)
                _flagellumMesh = ProceduralMeshFactory.CreateTaperedFlagellumMesh(0.52f, 0.045f, 8, 6);
            if (_tardigradeMesh == null)
                _tardigradeMesh = ProceduralMeshFactory.CreateTardigradeAllyMesh();
            if (_jellyBellMesh == null)
                _jellyBellMesh = ProceduralMeshFactory.CreateJellyfishBellMesh(0.45f, 0.40f);
            if (_mantaMesh == null)
                _mantaMesh = ProceduralMeshFactory.CreateMantaRayAllyMesh();
            if (_sporeClusterMesh == null)
                _sporeClusterMesh = sporeClusterMesh != null ? sporeClusterMesh : ProceduralSculptMeshFactory.CreateGoldenSporeClusterMesh();
            if (_hyphaMesh == null)
                _hyphaMesh = hyphaMesh != null ? hyphaMesh : ProceduralSculptMeshFactory.CreateCrystallineHyphaMesh();
            if (_truffleMesh == null)
                _truffleMesh = truffleMesh != null ? truffleMesh : ProceduralSculptMeshFactory.CreateBiolumTruffleMesh();
            if (_springtailMesh == null)
                _springtailMesh = springtailMesh != null ? springtailMesh : ProceduralSculptMeshFactory.CreateSpringtailBodyMesh();
            if (_sporeBeetleMesh == null)
                _sporeBeetleMesh = sporeBeetleMesh != null ? sporeBeetleMesh : ProceduralSculptMeshFactory.CreateSporeBeetleMesh();
            if (_nodeMaterial == null)
                _nodeMaterial = new Material(Shader.Find("Primordia/MicrobeOrganism"));
            if (_solidNodeMaterial == null)
                _solidNodeMaterial = solidNodeMaterial != null ? solidNodeMaterial : new Material(Shader.Find("Primordia/SolidPBR"));
            if (_truffleMaterial == null)
            {
                Shader solidSh = _solidNodeMaterial != null ? _solidNodeMaterial.shader : Shader.Find("Primordia/SolidPBR");
                if (solidSh != null)
                {
                    _truffleMaterial = new Material(solidSh);
                    if (_solidNodeMaterial != null)
                    {
                        _truffleMaterial.SetTexture("_BaseMap", _solidNodeMaterial.GetTexture("_BaseMap"));
                        _truffleMaterial.SetTexture("_BumpMap", _solidNodeMaterial.GetTexture("_BumpMap"));
                    }
                    _truffleMaterial.SetColor("_BaseColor", PrimordiaPalette.Hex("#7A4B1C"));
                    _truffleMaterial.SetFloat("_BumpScale", 1.65f);
                    _truffleMaterial.SetFloat("_OrganicMicroBump", 0.78f);
                    _truffleMaterial.SetFloat("_Smoothness", 0.30f);
                    _truffleMaterial.SetFloat("_WetSpecStrength", 0.42f);
                    _truffleMaterial.SetFloat("_Metallic", 0.05f);
                    _truffleMaterial.SetFloat("_VeinPatternStrength", 0.88f);
                    _truffleMaterial.SetColor("_VeinColor", PrimordiaPalette.Hex("#F5A623"));
                    _truffleMaterial.SetColor("_EmissionColor", PrimordiaPalette.Hex("#D97706"));
                    _truffleMaterial.SetFloat("_EmissionGain", 0.24f);
                    _truffleMaterial.SetFloat("_GroundAOStrength", 0.35f);
                    _truffleMaterial.SetFloat("_MaxHdr", 1.18f);
                }
            }

            EnsureSupportMaterials();
            BuildPools();
        }

        public void GetActiveAllyPositions(List<Vector3> buffer)
        {
            buffer.Clear();
            for (int i = 0; i < _allies.Count; i++)
            {
                if (_allies[i].go != null && _allies[i].go.activeSelf)
                    buffer.Add(_allies[i].go.transform.position);
            }
        }

        public void TriggerAbsorptionPulse(Vector3 center, float pulseRadius)
        {
            Transform playerTf = PlayerOrganismController.Instance != null ? PlayerOrganismController.Instance.transform : null;
            if (playerTf == null) return;

            for (int i = 0; i < _nodes.Count; i++)
            {
                PooledNode n = _nodes[i];
                if (!n.active || n.pulled) continue;
                if (!CanPlayerReachNodeVertically(n, n.go.transform.position, playerTf.position)) continue;

                Vector2 d = new Vector2(n.go.transform.position.x - center.x, n.go.transform.position.z - center.z);
                if (d.magnitude <= pulseRadius)
                {
                    n.pulled = true;
                    n.isStreaming = false;
                    n.pullTarget = playerTf;
                    n.pulledByPlayer = true;
                    n.pullSpeed = (EconomyManager.Instance != null ? EconomyManager.Instance.MagnetPullSpeed : 9f) * 1.45f;
                }
            }
            if (_scaleIndex < 3)
            {
                float resist = EconomyManager.Instance != null ? EconomyManager.Instance.ResistanceFactor : 0f;
                float mSpeed = (EconomyManager.Instance != null ? EconomyManager.Instance.MagnetPullSpeed : 9f) * Mathf.Lerp(0.9f, 1.55f, resist);
                for (int i = 0; i < _microplastics.Count; i++)
                {
                    MicroplasticNode m = _microplastics[i];
                    if (!m.active || m.pulled) continue;
                    if (Vector2.Distance(new Vector2(m.tf.position.x, m.tf.position.z), new Vector2(center.x, center.z)) <= pulseRadius)
                    {
                        m.pulled = true;
                        m.pullSpeed = mSpeed;
                    }
                }
            }
        }

        /// <summary>
        /// Pulso Electrolitico (Era II Biomecanica): atrae microplasticos a gran radio acelerando su absorcion.
        /// </summary>
        public int TriggerMicroplasticMagnetPulse(Vector3 center, float radius)
        {
            if (_scaleIndex >= 3) return 0;
            int pulledCount = 0;
            float baseSpeed = (EconomyManager.Instance != null ? EconomyManager.Instance.MagnetPullSpeed : 9f) * 1.75f;
            Vector2 cXZ = new Vector2(center.x, center.z);
            for (int i = 0; i < _microplastics.Count; i++)
            {
                MicroplasticNode m = _microplastics[i];
                if (!m.active || m.pulled) continue;
                if (Vector2.Distance(new Vector2(m.tf.position.x, m.tf.position.z), cXZ) <= radius)
                {
                    m.pulled = true;
                    m.channelTimer = 99f;
                    m.pullSpeed = baseSpeed;
                    pulledCount++;
                }
            }
            return pulledCount;
        }

        /// <summary>
        /// Succion Nutritiva / Vortice de Absorcion (Era II): arrastra los nodos en una espiral tangencial que implosiona hacia el avatar.
        /// </summary>
        public void TriggerVortexPulse(Vector3 center, float vortexRadius, float pullPower = 1.0f, bool includeMicroplastics = true)
        {
            Transform playerTf = PlayerOrganismController.Instance != null ? PlayerOrganismController.Instance.transform : null;
            if (playerTf == null) return;

            float baseSpeed = (EconomyManager.Instance != null ? EconomyManager.Instance.MagnetPullSpeed : 9f) * Mathf.Max(0.75f, pullPower);
            for (int i = 0; i < _nodes.Count; i++)
            {
                PooledNode n = _nodes[i];
                if (!n.active || n.pulled) continue;
                if (!CanPlayerReachNodeVertically(n, n.go.transform.position, playerTf.position)) continue;

                Vector2 d = new Vector2(n.go.transform.position.x - center.x, n.go.transform.position.z - center.z);
                float dist = d.magnitude;
                if (dist <= vortexRadius)
                {
                    n.pulled = true;
                    n.isStreaming = false;
                    n.burstSlideTimer = 0f;
                    n.pullTarget = playerTf;
                    n.pulledByPlayer = true;
                    n.pullStartPos = n.go.transform.position;
                    n.pullProgress = 0f;
                    n.pullSpeed = baseSpeed * Mathf.Lerp(0.85f, 1.35f, dist / Mathf.Max(0.1f, vortexRadius));
                    n.vortexSpiralTimer = 1.05f;
                    n.vortexSpiralSign = (i % 2 == 0) ? 1f : -1f;
                    n.vortexInitialAngle = Mathf.Atan2(d.y, d.x);
                    n.vortexInitialRadius = Mathf.Max(0.4f, dist);
                    n.vortexElapsed = 0f;
                    n.vortexArcDuration = Mathf.Clamp(dist / Mathf.Max(4.5f, n.pullSpeed * 0.9f), 0.36f, 0.98f);
                }
            }
            if (includeMicroplastics && _scaleIndex < 3)
            {
                float resist = EconomyManager.Instance != null ? EconomyManager.Instance.ResistanceFactor : 0f;
                for (int i = 0; i < _microplastics.Count; i++)
                {
                    MicroplasticNode m = _microplastics[i];
                    if (!m.active || m.pulled) continue;
                    if (Vector2.Distance(new Vector2(m.tf.position.x, m.tf.position.z), new Vector2(center.x, center.z)) <= vortexRadius)
                    {
                        m.pulled = true;
                        m.pullSpeed = baseSpeed * Mathf.Lerp(0.9f, 1.45f, resist);
                    }
                }
            }
        }

        public void SpawnBurstNodesAround(Vector3 center, int count, int minTier, int maxTier, float spreadRadius, bool allowNearPlayer = false)
        {
            if (_cfg == null) return;
            Transform playerTf = PlayerOrganismController.Instance != null ? PlayerOrganismController.Instance.transform : null;
            Vector3 playerPos = playerTf != null ? playerTf.position : Vector3.zero;
            for (int c = 0; c < count; c++)
            {
                PooledNode free = AcquireFreeNode();
                if (free == null) break;

                int tier = UnityEngine.Random.Range(minTier, maxTier + 1);
                float ang = (c / (float)count) * Mathf.PI * 2f + UnityEngine.Random.Range(-0.2f, 0.2f);
                float r = UnityEngine.Random.Range(1.6f, spreadRadius);
                float tx = center.x + Mathf.Cos(ang) * r;
                float tz = center.z + Mathf.Sin(ang) * r;

                if (_scaleIndex >= 3 && !allowNearPlayer && playerTf != null)
                {
                    Vector2 fromPl = new Vector2(tx - playerPos.x, tz - playerPos.z);
                    if (fromPl.magnitude < 6.8f)
                    {
                        Vector2 pushDir = fromPl.sqrMagnitude > 0.01f ? fromPl.normalized : new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                        tx = playerPos.x + pushDir.x * 7.2f;
                        tz = playerPos.z + pushDir.y * 7.2f;
                    }
                }

                Vector3 targetPos = new Vector3(tx, GroundYAt(tx, tz) + (_scaleIndex >= 3 ? 0.16f : 0f), tz);

                if (_scaleIndex >= 3 && Scale3ChunkManager.Instance != null)
                {
                    float halfLim = Scale3ChunkManager.PlayableHalfExtent - 2.0f;
                    tx = Mathf.Clamp(tx, -halfLim, halfLim);
                    tz = Mathf.Clamp(tz, -halfLim, halfLim);
                    targetPos = new Vector3(tx, GroundYAt(tx, tz) + 0.16f, tz);
                }
                else
                {
                    float maxPlayR = _cfg.playableRadius - 1.2f;
                    Vector2 xz = new Vector2(targetPos.x, targetPos.z);
                    if (xz.magnitude > maxPlayR)
                    {
                        xz = xz.normalized * maxPlayR;
                        targetPos.x = xz.x;
                        targetPos.z = xz.y;
                        targetPos.y = GroundYAt(targetPos.x, targetPos.z);
                    }
                }

                ConfigureNodeAppearance(free, tier, center);
                free.sproutTimer = 0f;
                free.burstTargetPos = targetPos;
                free.burstSlideTimer = 0.45f;
                free.homePos = targetPos;
            }
        }

        public void SpawnColossusDroppedTruffles(Vector3 center, int count)
        {
            if (_cfg == null || count <= 0) return;
            int clamped = Mathf.Clamp(count, 1, 5);
            float centerSurfaceY = SampleSurfaceY(center.x, center.z);
            if (_colossusDropMpb == null) _colossusDropMpb = new MaterialPropertyBlock();

            for (int c = 0; c < clamped; c++)
            {
                PooledNode free = AcquireFreeNode();
                if (free == null) break;

                float ang = (c / (float)clamped) * Mathf.PI * 2f + UnityEngine.Random.Range(-0.20f, 0.20f);
                float r = UnityEngine.Random.Range(2.2f, 4.4f);
                float tx = center.x + Mathf.Cos(ang) * r;
                float tz = center.z + Mathf.Sin(ang) * r;
                float maxPlayR = _scaleIndex >= 3 && Scale3ChunkManager.Instance != null
                    ? Scale3ChunkManager.PlayableHalfExtent - 2.0f
                    : _cfg.playableRadius - 1.4f;
                if (_scaleIndex >= 3 && Scale3ChunkManager.Instance != null)
                {
                    tx = Mathf.Clamp(tx, -maxPlayR, maxPlayR);
                    tz = Mathf.Clamp(tz, -maxPlayR, maxPlayR);
                }
                else
                {
                    Vector2 xz = new Vector2(tx, tz);
                    if (xz.magnitude > maxPlayR)
                    {
                        xz = xz.normalized * maxPlayR;
                        tx = xz.x;
                        tz = xz.y;
                    }
                }
                float surfaceY = SampleSurfaceY(tx, tz);
                Vector3 targetPos = new Vector3(tx, surfaceY + 0.48f, tz);
                Vector3 spawnStart = new Vector3(center.x, centerSurfaceY + 0.95f, center.z);
                ConfigureNodeAppearance(free, 3, spawnStart);
                free.isColossalGroundDrop = true;
                free.sproutTimer = 0f;
                free.burstTargetPos = targetPos;
                free.burstSlideTimer = 0.48f;
                free.homePos = targetPos;
                free.baseScale = 1.65f;
                free.go.transform.position = spawnStart;
                free.go.transform.localScale = Vector3.one * free.baseScale;
                if (free.usingE3Pbr && free.pbrHolderTf != null)
                {
                    free.pbrHolderTf.localScale = Vector3.one;
                    if (free.pbrMr != null)
                    {
                        free.pbrMr.enabled = true;
                        _colossusDropMpb.Clear();
                        _colossusDropMpb.SetColor("_BaseColor", new Color(1.00f, 0.85f, 0.42f, 1f));
                        _colossusDropMpb.SetColor("_EmissionColor", new Color(1.45f, 0.95f, 0.25f, 1f));
                        free.pbrMr.SetPropertyBlock(_colossusDropMpb);
                    }
                }
                else if (free.mr != null)
                {
                    free.mr.enabled = true;
                    free.mpb.SetColor("_InstanceTint", PrimordiaPalette.Hex("#FDE047"));
                    free.mpb.SetFloat("_InstanceEmission", 1.15f);
                    free.mr.SetPropertyBlock(free.mpb);
                }
                free.go.SetActive(true);
            }
            ShockwavePulseEffect.Instance?.EmitOrganicAreaSpores(
                new Vector3(center.x, centerSurfaceY + 0.8f, center.z), 3.6f,
                PrimordiaPalette.Hex("#FDE047"), PrimordiaPalette.Hex("#D9534F"), 20, 2.2f, 6.5f);
        }

        public void SpawnCurrentSpore(Vector3 startPos, Vector3 velocity, float maxLifetime, int tier)
        {
            if (_cfg == null) return;
            PooledNode free = AcquireFreeNode();
            if (free == null) return;

            startPos.y = _cfg.playPlaneHeight;
            ConfigureNodeAppearance(free, tier, startPos);
            free.isStreaming = true;
            free.streamVelocity = velocity;
            free.streamLifeRemaining = maxLifetime;

            if (_cometSporeMesh == null)
                _cometSporeMesh = cometSporeMesh != null ? cometSporeMesh : ProceduralMeshFactory.CreateCometSporeMesh(1.05f, 0.18f);
            float scaleUnit = _scaleIndex >= 2 ? 1.35f : 1.0f;
            free.mf.sharedMesh = _cometSporeMesh;
            free.baseScale = (tier >= 2 ? 1.05f : 0.85f) * scaleUnit;
            free.go.transform.localScale = Vector3.one * free.baseScale;
            if (free.haloInnerGo != null) free.haloInnerGo.SetActive(false);
            if (free.haloOuterGo != null) free.haloOuterGo.SetActive(false);
            if (free.orbitRig != null) free.orbitRig.gameObject.SetActive(false);
            if (velocity.sqrMagnitude > 0.001f)
                free.go.transform.rotation = Quaternion.LookRotation(velocity.normalized, Vector3.up);
        }

        private void Update()
        {
            if (PrimordiaGameController.Instance != null && PrimordiaGameController.Instance.Mode != PrimordiaMode.Playing)
                return;
            if (ScaleSpaceManager.Instance != null && ScaleSpaceManager.Instance.IsTransitioning)
                return;

            float dt = Time.deltaTime;
            if (dt <= 0f || _cfg == null) return;

            PlayerOrganismController pl = PlayerOrganismController.Instance;
            if (pl != null && pl.CurrentSpeed < 0.25f && !pl.IsLeaping)
                _playerIdleSeconds += dt;
            else
                _playerIdleSeconds = 0f;

            EconomyManager eco = EconomyManager.Instance;
            float support = eco != null ? Mathf.Max(1.0f, eco.AdaptiveFoodSupportMultiplier) : 1.0f;
            int maxNodes = eco != null
                ? EconomyManager.ComputeMaxActiveNodes(_scaleIndex, eco.FecundityLevel, eco.EraLevel, eco.MutagenicFrenzyDensityMultiplier, support)
                : (_scaleIndex >= 2 ? 66 : 48);
            float respawnInterval = eco != null
                ? EconomyManager.ComputeNodeRespawnInterval(_scaleIndex, eco.FecundityLevel, eco.EraLevel, eco.MutagenicFrenzyDensityMultiplier, support)
                : (_scaleIndex >= 2 ? 0.68f : 0.85f);

            if (!AutoSpawnsPaused)
            {
                _respawnTimer += dt;
                if (_respawnTimer >= respawnInterval)
                {
                    _respawnTimer = 0f;
                    int curAmbient = CountAmbientNodes();
                    if (curAmbient < maxNodes)
                    {
                        TrySpawnOneNode();
                        if (curAmbient < maxNodes * 0.50f && CountAmbientNodes() < maxNodes)
                            TrySpawnOneNode();
                    }
                }

                if (_scaleIndex >= 3)
                {
                    _canopyRespawnTimer -= dt;
                    if (_canopyRespawnTimer <= 0f)
                    {
                        _canopyRespawnTimer = 14.0f;
                        EnsureCanopyTruffles(maxActive: 5);
                    }
                }
            }

            if (_workerCallCooldown > 0f)
                _workerCallCooldown = Mathf.Max(0f, _workerCallCooldown - dt);

            SyncSymbioticAllies();
            UpdateNodes(dt, eco);
            UpdateMicroplastics(dt, eco);
            UpdateRadioactiveShards(dt, eco);
            UpdateAllies(dt, eco);
            UpdateBroodlings(dt, eco);
        }

        public int ActiveAmbientNodeCount => CountAmbientNodes();

        private int CountAmbientNodes()
        {
            int c = 0;
            for (int i = 0; i < _nodes.Count; i++)
                if (_nodes[i].active && !_nodes[i].isStreaming) c++;
            return c;
        }

        private void UpdateNodes(float dt, EconomyManager eco)
        {
            Transform playerTf = PlayerOrganismController.Instance != null ? PlayerOrganismController.Instance.transform : null;
            Vector3 playerPos = playerTf != null ? playerTf.position : Vector3.zero;

            if (_chainHarvestTimer > 0f)
                _chainHarvestTimer = Mathf.Max(0f, _chainHarvestTimer - dt);
            float absRadius = eco != null ? eco.AbsorptionRadius : 2.4f;
            if (_chainHarvestTimer > 0f)
                absRadius += _chainHarvestBonusRadius;
            if (PlayerOrganismController.Instance != null && PlayerOrganismController.Instance.IsSlipstreaming)
                absRadius *= 1.28f;
            float pullSpeed = eco != null ? eco.MagnetPullSpeed : 8.5f;
            float tier3Delay = eco != null ? eco.Tier3ChannelDelay : 1.2f;

            for (int f = 0; f < _suctionFilaments.Count; f++)
            {
                if (_suctionFilaments[f] != null && _suctionFilaments[f].gameObject.activeSelf)
                    _suctionFilaments[f].gameObject.SetActive(false);
            }
            int usedFilaments = 0;

            for (int i = 0; i < _nodes.Count; i++)
            {
                PooledNode n = _nodes[i];
                if (!n.active) continue;

                Transform tf = n.go.transform;
                if (!n.pulled)
                {
                    // Mundo abierto Era III: reciclar nodos ambientales lejanos (> 68m del jugador)
                    if (_scaleIndex >= 3 && !n.isStreaming && !n.isElevatedCanopy && !n.isColossalGroundDrop && playerTf != null
                        && Primordia.Scales.Scale3ChunkManager.Instance != null)
                    {
                        float dxFar = tf.position.x - playerPos.x;
                        float dzFar = tf.position.z - playerPos.z;
                        if (dxFar * dxFar + dzFar * dzFar > 68f * 68f)
                        {
                            n.active = false;
                            n.go.SetActive(false);
                            continue;
                        }
                    }

                    if (n.sproutTimer > 0f)
                        n.sproutTimer = Mathf.Max(0f, n.sproutTimer - dt);

                    if (n.burstSlideTimer > 0f)
                    {
                        n.burstSlideTimer = Mathf.Max(0f, n.burstSlideTimer - dt);
                        Vector3 slid = Vector3.Lerp(tf.position, n.burstTargetPos, dt * 10f);
                        if (n.isColossalGroundDrop)
                        {
                            n.homePos = slid;
                            slid.y = Mathf.Max(SampleSurfaceY(slid.x, slid.z) + 0.45f, slid.y);
                        }
                        else if (n.usingE3Pbr)
                        {
                            n.homePos = slid;
                            slid.y = GroundYAt(slid.x, slid.z) - 0.03f;
                        }
                        tf.position = slid;
                    }
                    else if (n.isStreaming)
                    {
                        n.streamLifeRemaining -= dt;
                        if (n.streamLifeRemaining <= 0f)
                        {
                            n.active = false;
                            n.isStreaming = false;
                            n.go.SetActive(false);
                            continue;
                        }
                        Vector3 next = tf.position + n.streamVelocity * dt;
                        next.y = GroundYAt(next.x, next.z) + (_scaleIndex >= 3 ? 0.25f : 0f) + Mathf.Sin(Time.time * 3.4f + n.driftPhase) * 0.10f;
                        tf.position = next;
                        if (n.streamVelocity.sqrMagnitude > 0.001f)
                            tf.rotation = Quaternion.LookRotation(n.streamVelocity.normalized, Vector3.up);
                    }
                    else if (n.isElevatedCanopy)
                    {
                        if (n.usingE3Pbr)
                        {
                            tf.position = new Vector3(n.homePos.x, n.homePos.y - 0.04f, n.homePos.z);
                        }
                        else
                        {
                            float bob = Mathf.Sin(Time.time * 2.6f + n.driftPhase) * 0.10f;
                            tf.position = new Vector3(n.homePos.x, n.homePos.y + bob, n.homePos.z);
                        }
                    }
                    else if (n.isDescendingFromBrokenCap)
                    {
                        n.homePos.y = Mathf.MoveTowards(n.homePos.y, n.descendTargetY, dt * 4.8f);
                        tf.position = new Vector3(n.homePos.x, n.homePos.y, n.homePos.z);
                        if (Mathf.Abs(n.homePos.y - n.descendTargetY) <= 0.02f)
                        {
                            n.homePos.y = n.descendTargetY;
                            n.isDescendingFromBrokenCap = false;
                        }
                    }
                    else if (n.isColossalGroundDrop)
                    {
                        float bob = Mathf.Sin(Time.time * 3.0f + n.driftPhase) * 0.08f;
                        tf.position = new Vector3(n.homePos.x, SampleSurfaceY(n.homePos.x, n.homePos.z) + 0.48f + bob, n.homePos.z);
                        _colossusDropSparkleTimer += dt;
                        if (_colossusDropSparkleTimer >= 0.55f)
                        {
                            _colossusDropSparkleTimer = 0f;
                            ShockwavePulseEffect.Instance?.EmitOrganicAreaSpores(
                                tf.position + Vector3.up * 0.18f, 0.25f,
                                PrimordiaPalette.Hex("#FDE047"), PrimordiaPalette.Hex("#FEF08A"), 1, 1.0f, 2.2f);
                        }
                    }
                    else if (n.usingE3Pbr)
                    {
                        // Pickups PBR de Era III: enraizados al relieve de TerrainRelief, sin flotar ni vagar en bloque
                        tf.position = new Vector3(n.homePos.x, GroundYAt(n.homePos.x, n.homePos.z) - 0.03f, n.homePos.z);
                    }
                    else
                    {
                        float bob = Mathf.Sin(Time.time * 2.2f + n.driftPhase) * 0.08f;
                        if (n.tier == 2)
                        {
                            Vector3 next = tf.position + n.driftDir * (dt * 0.85f);
                            float r = new Vector2(next.x, next.z).magnitude;
                            if (r < _cfg.zone1Radius * 0.85f || r > _cfg.zone2Radius * 1.05f)
                                n.driftDir = -n.driftDir;
                            else
                                tf.position = new Vector3(next.x, GroundYAt(next.x, next.z) + (_scaleIndex >= 3 ? 0.16f : 0f) + bob, next.z);

                            if (n.driftDir.sqrMagnitude > 0.01f)
                                tf.Rotate(new Vector3(18f, 48f, 12f) * dt, Space.Self);
                        }
                        else
                        {
                            tf.position = new Vector3(n.homePos.x, GroundYAt(n.homePos.x, n.homePos.z) + (_scaleIndex >= 3 ? 0.16f : 0f) + bob, n.homePos.z);
                        }
                    }

                    // Columna sutil de esporas doradas ascendentes en Trufas de Dosel
                    if (n.isElevatedCanopy)
                    {
                        _canopySporeTimer += dt;
                        if (_canopySporeTimer >= 0.42f)
                        {
                            _canopySporeTimer = 0f;
                            ShockwavePulseEffect.Instance?.EmitOrganicAreaSpores(
                                tf.position + Vector3.up * 0.15f, 0.35f,
                                PrimordiaPalette.Hex("#FBBF24"), PrimordiaPalette.Hex("#FEF08A"), 2, 1.2f, 2.8f);
                        }
                    }

                    // Animacion de recolectables: en Era III PBR brotan del humus y pulsan suavemente (0.90x <-> 1.18x) con desfase unico por nodo
                    if (!n.isStreaming)
                    {
                        if (_scaleIndex >= 3 && n.channelTimer <= 0f)
                        {
                            float pulsePhase = n.driftPhase + i * 0.73f;
                            float pulse = 1.04f + 0.14f * Mathf.Sin(Time.time * 2.7f + pulsePhase);
                            tf.localScale = Vector3.one * (n.baseScale * pulse);
                        }
                        if (n.usingE3Pbr && n.pbrHolderTf != null)
                        {
                            float sproutU = 1f - Mathf.Clamp01(n.sproutTimer / 0.45f);
                            float bounceScale;
                            if (sproutU < 1f)
                            {
                                float inv = sproutU - 1f;
                                bounceScale = 1f + 2.15f * inv * inv * inv + 1.15f * inv * inv;
                            }
                            else
                            {
                                bounceScale = 1f;
                            }
                            n.pbrHolderTf.localScale = Vector3.one * bounceScale;
                        }
                        else if (n.tier == 3)
                        {
                            tf.Rotate(Vector3.up, dt * 62f, Space.World);
                            if (n.orbitRig != null)
                                n.orbitRig.Rotate(new Vector3(18f, 130f, 12f) * dt, Space.Self);
                        }
                        else if (n.tier == 1)
                        {
                            tf.Rotate(Vector3.up, dt * 24f, Space.World);
                            if (n.haloOuterGo != null)
                            {
                                float breath = 3.2f + 0.45f * Mathf.Sin(Time.time * 2.6f + n.driftPhase);
                                n.haloOuterGo.transform.localScale = Vector3.one * breath;
                            }
                        }
                    }

                    if (playerTf != null)
                    {
                        float d = Vector2.Distance(new Vector2(tf.position.x, tf.position.z), new Vector2(playerPos.x, playerPos.z));
                        if (!AutoSpawnsPaused && _scaleIndex <= 2 && !n.isStreaming && (n.tier == 2 || n.tier == 3))
                        {
                            float spotRange = n.tier == 2 ? 12.5f : 14.5f;
                            if (d <= spotRange)
                            {
                                string discId = n.tier == 2 ? "Node_Tier2_ARN" : "Node_Tier3_Plasmid";
                                DiscoverySpotlightManager.Instance?.RequestDiscovery(discId, tf);
                            }
                        }
                        bool reachY = CanPlayerReachNodeVertically(n, tf.position, playerPos);
                        if (d <= absRadius && reachY)
                        {
                            if (n.tier == 3 && !n.isStreaming && !n.isElevatedCanopy && n.burstSlideTimer <= 0f && tier3Delay > 0.05f)
                            {
                                n.channelTimer += dt;
                                float jitter = 1f + Mathf.Sin(Time.time * 28f) * 0.12f;
                                tf.localScale = Vector3.one * (n.baseScale * jitter);
                                if (n.channelTimer >= tier3Delay)
                                    DetachNode(n, playerTf, byPlayer: true, pullSpeed);
                            }
                            else
                            {
                                DetachNode(n, playerTf, byPlayer: true, pullSpeed);
                            }
                        }
                        else if (n.channelTimer > 0f)
                        {
                            n.channelTimer = Mathf.Max(0f, n.channelTimer - dt * 2f);
                            tf.localScale = Vector3.one * n.baseScale;
                        }
                    }
                }
                else
                {
                    if (n.pullTarget == null)
                    {
                        n.active = false;
                        n.go.SetActive(false);
                        continue;
                    }

                    n.pullSpeed += dt * 18.0f;
                    Vector3 dest = n.pullTarget.position;
                    if (n.usingE3Pbr)
                    {
                        // Se arranca del humus y vuela en arco parabolico limpio hacia el organismo
                        float totalSpan = Mathf.Max(0.8f, Vector3.Distance(n.pullStartPos, dest));
                        n.pullProgress = Mathf.Min(1f, n.pullProgress + (n.pullSpeed * dt) / totalSpan);
                        if (n.pullProgress >= 0.96f || Vector3.Distance(tf.position, dest) < 0.75f)
                        {
                            n.vortexSpiralTimer = 0f;
                            CompleteNodeCollection(n, dest);
                        }
                        else
                        {
                            Vector3 arcPos = Vector3.Lerp(n.pullStartPos, dest + Vector3.up * 0.25f, n.pullProgress);
                            arcPos.y += Mathf.Sin(n.pullProgress * Mathf.PI) * 1.45f;
                            tf.position = arcPos;
                            float shrink = Mathf.Lerp(1.0f, 0.48f, n.pullProgress);
                            tf.localScale = Vector3.one * (n.baseScale * shrink);
                        }
                    }
                    else
                    {
                        Vector3 toDest = dest - tf.position;
                        float dist = toDest.magnitude;
                        if (dist < 0.75f)
                        {
                            n.vortexSpiralTimer = 0f;
                            CompleteNodeCollection(n, dest);
                        }
                        else if (n.vortexSpiralTimer > 0f && n.vortexArcDuration > 0.05f)
                        {
                            // Espiral polar logaritmica suave (Succion Nutritiva) sin quiebre brusco a linea recta
                            n.vortexSpiralTimer = Mathf.Max(0f, n.vortexSpiralTimer - dt);
                            n.vortexElapsed += dt;
                            float u = Mathf.Clamp01(n.vortexElapsed / n.vortexArcDuration);
                            if (u >= 0.98f)
                            {
                                n.vortexSpiralTimer = 0f;
                                CompleteNodeCollection(n, dest);
                            }
                            else
                            {
                                float ease = u * u * (3f - 2f * u);
                                float rad = Mathf.Lerp(n.vortexInitialRadius, 0.15f, Mathf.Pow(ease, 1.18f));
                                float ang = n.vortexInitialAngle + n.vortexSpiralSign * ease * 2.55f;
                                float yArc = Mathf.Lerp(n.pullStartPos.y, dest.y + 0.12f, ease) + Mathf.Sin(ease * Mathf.PI) * 0.42f;
                                tf.position = new Vector3(dest.x + Mathf.Cos(ang) * rad, yArc, dest.z + Mathf.Sin(ang) * rad);
                                float shrink = Mathf.Lerp(1.0f, 0.48f, ease);
                                tf.localScale = Vector3.one * (n.baseScale * shrink);
                            }
                        }
                        else
                        {
                            Vector3 step = toDest.normalized * Mathf.Min(dist, n.pullSpeed * dt);
                            tf.position += step;
                            float shrink = Mathf.Lerp(0.55f, 1.0f, Mathf.Clamp01(dist / 2.2f));
                            tf.localScale = Vector3.one * (n.baseScale * shrink);
                        }
                    }
                }

                bool showTendril = _scaleIndex < 3 && n.active && playerTf != null &&
                    ((n.pulled && n.pulledByPlayer) || (n.tier == 3 && n.channelTimer > 0.02f));
                if (showTendril && usedFilaments < _suctionFilaments.Count)
                {
                    DrawSuctionFilament(_suctionFilaments[usedFilaments++], playerPos, tf.position, n.baseColor, i);
                }
            }
        }

        private static void DrawSuctionFilament(LineRenderer lr, Vector3 startPos, Vector3 endPos, Color nodeColor, int seedIdx)
        {
            if (lr == null) return;
            if (!lr.gameObject.activeSelf)
                lr.gameObject.SetActive(true);

            Vector3 diff = endPos - startPos;
            Vector3 perp = new Vector3(-diff.z, 0f, diff.x);
            if (perp.sqrMagnitude > 0.001f) perp.Normalize();

            float tBase = Time.time * 12.0f + seedIdx * 1.1f;
            for (int p = 0; p < 6; p++)
            {
                float u = p / 5f;
                Vector3 pos = Vector3.Lerp(startPos, endPos, u);
                float wave = Mathf.Sin(u * Mathf.PI) * Mathf.Sin(tBase + u * 6.0f) * 0.28f;
                pos += perp * wave;
                pos.y += Mathf.Sin(u * Mathf.PI) * 0.14f;
                lr.SetPosition(p, pos);
            }

            lr.startColor = new Color(nodeColor.r, nodeColor.g, nodeColor.b, 0.72f);
            lr.endColor = new Color(nodeColor.r, nodeColor.g, nodeColor.b, 0.22f);
        }

        private void DetachNode(PooledNode n, Transform target, bool byPlayer, float speed)
        {
            n.pulled = true;
            n.pullStartPos = n.go != null ? n.go.transform.position : Vector3.zero;
            n.pullProgress = 0f;
            n.isStreaming = false;
            n.pullTarget = target;
            n.pulledByPlayer = byPlayer;
            n.pullSpeed = speed;
            n.vortexSpiralTimer = 0f;
        }

        private void CompleteNodeCollection(PooledNode n, Vector3 collectWorldPos)
        {
            bool wasStreaming = n.isStreaming;
            bool wasCanopy = n.isElevatedCanopy;
            bool wasColossalDrop = n.isColossalGroundDrop;
            n.active = false;
            n.pulled = false;
            n.isStreaming = false;
            n.isElevatedCanopy = false;
            n.isColossalGroundDrop = false;
            n.canopyCapIndex = -1;
            n.channelTimer = 0f;
            n.go.SetActive(false);

            EconomyManager eco = EconomyManager.Instance;
            double extraMult = wasColossalDrop ? 6.0 : (wasCanopy ? 2.6 : 1.0);
            bool colossalSrc = wasColossalDrop || wasCanopy;
            double gained = eco != null
                ? eco.CollectResource(n.tier, collectWorldPos, n.pulledByPlayer, extraMult, isColossalSource: colossalSrc)
                : 1.0;

            if (n.pulledByPlayer)
            {
                PlayerOrganismController.Instance?.NotifyNodeAbsorbed(n.tier);
                PlayerOrganismController.Instance?.NotifyPlayerNutrientConsumed();
                string foodId = _scaleIndex >= 3
                    ? (n.tier >= 3 ? "f3_truffle" : (n.tier == 2 ? "f3_hypha" : "f3_spore"))
                    : (n.tier >= 3 ? "f_plasmid" : (n.tier == 2 ? "f_rna" : "f_atp"));
                BiologicalCodex.Discover(foodId);
                if (wasStreaming) BiologicalCodex.Discover("f_spore_current");
                if (wasCanopy)
                {
                    TotalCanopyTrufflesCollectedDebug++;
                    BiologicalCodex.Discover("g_vertical_truffles");
                }
            }

            if (n.tier >= 2 && n.pulledByPlayer && eco != null && eco.HasKeystone("ks_sym_chain_harvest"))
            {
                TriggerChainHarvestPulse(collectWorldPos, 4.5f, 1.5f);
            }

            if (n.tier >= 3 && n.pulledByPlayer && eco != null && eco.HasMilestoneChainCatalysis && PlayerOrganismController.Instance != null)
            {
                float chainRadius = eco.AbsorptionRadius * 1.65f;
                ShockwavePulseEffect.Instance?.SpawnPulse(collectWorldPos, chainRadius);
                Transform pTf = PlayerOrganismController.Instance.transform;
                float pullSpeed = eco.MagnetPullSpeed * 1.35f;
                for (int i = 0; i < _nodes.Count; i++)
                {
                    PooledNode other = _nodes[i];
                    if (!other.active || other.pulled || other == n) continue;
                    if (!CanPlayerReachNodeVertically(other, other.go.transform.position, pTf.position)) continue;
                    Vector2 d2 = new Vector2(other.go.transform.position.x - collectWorldPos.x, other.go.transform.position.z - collectWorldPos.z);
                    if (d2.magnitude <= chainRadius)
                        DetachNode(other, pTf, byPlayer: true, pullSpeed);
                }
            }

            ShockwavePulseEffect.Instance?.SpawnCollectPop(collectWorldPos, n.baseColor);
            bool highFlow = eco != null && eco.IsHighFlow;
            int comboStep = eco != null ? eco.CollectComboStep : 0;
            if (wasCanopy || wasColossalDrop)
            {
                PrimordiaAudio.Instance?.PlayCanopyTrufflePickup();
                string key = wasColossalDrop ? "popup.colossal_truffle" : "popup.canopy_truffle";
                string gainedStr = gained < 1000.0 ? System.Math.Round(gained).ToString("0") : NumberFormatter.Format(gained);
                SpecialPopupRequested?.Invoke(Primordia.Core.LocalizationManager.Format(key, gainedStr), collectWorldPos + Vector3.up * 0.95f, PrimordiaPalette.Hex("#FDE047"));
            }
            else
            {
                PrimordiaAudio.Instance?.PlayCollectPop(n.tier, highFlow, comboStep, n.pulledByPlayer);
                ResourcePopupRequested?.Invoke(gained, collectWorldPos, n.tier);
            }
        }

        private void SyncSymbioticAllies()
        {
            EconomyManager eco = EconomyManager.Instance;
            int count = eco != null ? Mathf.Clamp(eco.SymbioticAllyCount, 0, MaxAllies) : 0;
            int colLvl = eco != null ? eco.SymbioticColonyLevel : 0;
            int eraLvl = eco != null ? eco.EraLevel : 1;

            int allyLimit = Mathf.Min(MaxAllies, _allies.Count);
            for (int i = 0; i < allyLimit; i++)
            {
                SymbioticAlly ally = _allies[i];
                bool shouldBeActive = i < count;
                if (ally.go.activeSelf != shouldBeActive)
                {
                    ally.go.SetActive(shouldBeActive);
                    if (shouldBeActive && _cfg != null)
                    {
                        float ang = (i / (float)Mathf.Max(1, count)) * Mathf.PI * 2f;
                        float r = 2.8f;
                        ally.go.transform.position = new Vector3(Mathf.Cos(ang) * r, _cfg.playPlaneHeight + 0.16f, Mathf.Sin(ang) * r);
                        ally.targetNodeIndex = -1;
                        if (ally.trail != null) ally.trail.Clear();
                    }
                    else if (!shouldBeActive)
                    {
                        ally.carryingFood = false;
                        ally.targetNodeIndex = -1;
                        if (ally.carryVisualGo != null) ally.carryVisualGo.SetActive(false);
                    }
                }
                if (shouldBeActive)
                {
                    int speciesKind = ResolveAllySpeciesKind(i, colLvl, eraLvl);
                    int key = _scaleIndex * 10 + speciesKind;
                    float allyScale = _scaleIndex >= 2 ? (speciesKind == 2 ? 1.18f : 0.96f) : (speciesKind == 2 ? 0.90f : 0.74f);
                    if (ally.appliedVisualTier != key)
                    {
                        ally.appliedVisualTier = key;
                        ApplyAllyEvolutionAppearance(ally, speciesKind);
                    }
                    ally.go.transform.localScale = Vector3.one * allyScale;
                }
            }
        }

        private int ResolveAllySpeciesKind(int slotIndex, int colonyLvl, int eraLvl)
        {
            if (_scaleIndex == 1)
            {
                if (colonyLvl >= 4) return 2; // Todos Tardigrados
                if (eraLvl >= 12 && slotIndex >= 1) return 2; // Progreso natural desbloquea Tardigrado en Forma 3
                if (colonyLvl >= 2 || eraLvl >= 6) return 1;
                return 0;
            }
            else if (_scaleIndex == 2)
            {
                if (colonyLvl >= 4) return 2; // Todas Mantarrayas
                if (eraLvl >= 10 && (slotIndex % 2 == 1 || colonyLvl >= 3)) return 2; // Mantarrayas nativas en Era II
                if (eraLvl >= 2 || colonyLvl >= 2) return 1; // Micro-Medusas desde inicios de Era II
                return 0;
            }
            else
            {
                if (colonyLvl >= 3 || eraLvl >= 12) return 2; // Escarabajos Esporiferos
                if (eraLvl >= 6 && slotIndex % 2 == 1) return 2;
                return 1; // Colembolos Luminosos en Era III
            }
        }

        private void ApplyAllyEvolutionAppearance(SymbioticAlly ally, int visualTier)
        {
            if (_scaleIndex == 1)
            {
                if (ally.miteVisualRoot != null) ally.miteVisualRoot.gameObject.SetActive(false);
                ally.mr.enabled = true;
                if (ally.trail != null) ally.trail.enabled = true;
                ally.mr.sharedMaterial = _nodeMaterial;
                ally.mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                ally.mr.receiveShadows = false;
                if (visualTier == 0)
                {
                    ally.mf.sharedMesh = _sporeMesh;
                    if (ally.flagellumPivot != null) ally.flagellumPivot.gameObject.SetActive(false);
                    ally.mpb.SetColor("_InstanceTint", PrimordiaPalette.S1BioCyan);
                    BiologicalCodex.Discover("a_flagellate");
                }
                else if (visualTier == 1)
                {
                    ally.mf.sharedMesh = _lipidMesh;
                    if (ally.flagellumPivot != null) ally.flagellumPivot.gameObject.SetActive(true);
                    ally.mpb.SetColor("_InstanceTint", PrimordiaPalette.S1BioEmerald);
                    BiologicalCodex.Discover("a_flagellate");
                }
                else
                {
                    // Tardigrado bioluminiscente
                    ally.mf.sharedMesh = _tardigradeMesh;
                    if (ally.flagellumPivot != null) ally.flagellumPivot.gameObject.SetActive(false);
                    ally.mpb.SetColor("_InstanceTint", PrimordiaPalette.Hex("#38BDF8"));
                    BiologicalCodex.Discover("a_tardigrade");
                }
                ally.mpb.SetFloat("_InstanceBoost", 0.45f + visualTier * 0.22f);
            }
            else if (_scaleIndex == 2)
            {
                if (ally.miteVisualRoot != null) ally.miteVisualRoot.gameObject.SetActive(false);
                ally.mr.enabled = true;
                if (ally.trail != null) ally.trail.enabled = true;
                ally.mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                ally.mr.receiveShadows = false;
                if (visualTier == 0)
                {
                    ally.mr.sharedMaterial = _nodeMaterial;
                    ally.mf.sharedMesh = _lipidMesh;
                    if (ally.flagellumPivot != null) ally.flagellumPivot.gameObject.SetActive(true);
                    ally.mpb.SetColor("_InstanceTint", PrimordiaPalette.S2AlgaeBio);
                    ally.mpb.SetFloat("_InstanceBoost", 0.45f);
                }
                else if (visualTier == 1)
                {
                    // Micro-Medusa
                    ally.mr.sharedMaterial = _nodeMaterial;
                    ally.mf.sharedMesh = _jellyBellMesh;
                    if (ally.flagellumPivot != null) ally.flagellumPivot.gameObject.SetActive(false);
                    ally.mpb.SetColor("_InstanceTint", PrimordiaPalette.S1BioCyan);
                    ally.mpb.SetFloat("_InstanceBoost", 0.65f);
                    BiologicalCodex.Discover("a_micro_medusa");
                }
                else
                {
                    // Mantarraya Abisal bioluminiscente cian/turquesa translucida con puntas violeta-aguamarina
                    ally.mr.sharedMaterial = _mantaMaterial != null ? _mantaMaterial : _nodeMaterial;
                    ally.mf.sharedMesh = _mantaMesh;
                    if (ally.flagellumPivot != null) ally.flagellumPivot.gameObject.SetActive(false);
                    ally.mpb.SetColor("_InstanceTint", new Color(0.08f, 0.74f, 0.82f, 1f));
                    ally.mpb.SetFloat("_InstanceBoost", 0.12f);
                    if (ally.trail != null)
                    {
                        var g = new Gradient();
                        g.SetKeys(
                            new[] { new GradientColorKey(new Color(0.10f, 0.86f, 0.88f), 0f), new GradientColorKey(new Color(0.54f, 0.26f, 0.96f), 1f) },
                            new[] { new GradientAlphaKey(0.62f, 0f), new GradientAlphaKey(0f, 1f) });
                        ally.trail.colorGradient = g;
                    }
                    BiologicalCodex.Discover("a_manta");
                }
            }
            else
            {
                if (_scaleIndex >= 3 && ally.miteVisualRoot != null)
                {
                    ally.mr.enabled = false;
                    if (ally.flagellumPivot != null) ally.flagellumPivot.gameObject.SetActive(false);
                    ally.miteVisualRoot.gameObject.SetActive(true);
                    if (ally.trail != null)
                    {
                        ally.trail.Clear();
                        ally.trail.enabled = false;
                    }
                    BiologicalCodex.Discover(visualTier >= 2 ? "a3_beetle" : "a3_springtail");
                    return;
                }

                if (ally.miteVisualRoot != null) ally.miteVisualRoot.gameObject.SetActive(false);
                ally.mr.enabled = true;
                ally.mr.sharedMaterial = _solidNodeMaterial != null ? _solidNodeMaterial : _nodeMaterial;
                ally.mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                ally.mr.receiveShadows = true;
                if (ally.flagellumPivot != null) ally.flagellumPivot.gameObject.SetActive(false);
                if (ally.trail != null) ally.trail.enabled = true;
                if (visualTier >= 2)
                {
                    // Escarabajo Esporifero solido PBR
                    ally.mf.sharedMesh = _sporeBeetleMesh;
                    ally.mpb.SetColor("_InstanceTint", PrimordiaPalette.Hex("#1E9E6F"));
                    ally.mpb.SetFloat("_InstanceBoost", 0.28f);
                    ally.mpb.SetFloat("_InstanceEmission", 0.55f);
                    if (ally.trail != null)
                    {
                        var g = new Gradient();
                        g.SetKeys(
                            new[] { new GradientColorKey(new Color(0.95f, 0.72f, 0.22f), 0f), new GradientColorKey(new Color(0.22f, 0.85f, 0.55f), 1f) },
                            new[] { new GradientAlphaKey(0.42f, 0f), new GradientAlphaKey(0f, 1f) });
                        ally.trail.colorGradient = g;
                    }
                    BiologicalCodex.Discover("a3_beetle");
                }
                else
                {
                    // Colembolo Luminoso saltarin PBR
                    ally.mf.sharedMesh = _springtailMesh;
                    ally.mpb.SetColor("_InstanceTint", PrimordiaPalette.Hex("#38D9A9"));
                    ally.mpb.SetFloat("_InstanceBoost", 0.34f);
                    ally.mpb.SetFloat("_InstanceEmission", 0.62f);
                    BiologicalCodex.Discover("a3_springtail");
                }
            }
            ally.mr.SetPropertyBlock(ally.mpb);
        }

        private void UpdateAllies(float dt, EconomyManager eco)
        {
            int count = eco != null ? eco.SymbioticAllyCount : 0;
            int colLvl = eco != null ? eco.SymbioticColonyLevel : 0;
            int eraLvl = eco != null ? eco.EraLevel : 1;

            float resonanceSpeedMult = eco != null && eco.HasMilestonePrimordialResonance ? 1.12f : 1.0f;
            float allySpeedMult = (eco != null && eco.HasKeystone("ks_sym_venom_swarm")) ? 1.20f : 1.0f;
            float baseAllySpeed = (eco != null ? eco.MoveSpeed : 6f) * 0.38f * resonanceSpeedMult * allySpeedMult;
            float allyAbsorbR = Mathf.Max(1.05f, (eco != null ? eco.AbsorptionRadius : 2.4f) * 0.22f);
            float resist = eco != null ? eco.ResistanceFactor : 0f;
            bool pacifistSym = PlayerOrganismController.IsSymbioticPacifistNow(eco, _scaleIndex);
            Vector3 playerPosNow = PlayerOrganismController.Instance != null ? PlayerOrganismController.Instance.transform.position : Vector3.zero;
            float playerCurSpeed = PlayerOrganismController.Instance != null ? PlayerOrganismController.Instance.CurrentSpeed : 0f;
            float allyDeliverR = Mathf.Max(1.45f, (eco != null ? eco.AbsorptionRadius * 0.42f : 1.45f));
            if (_allyDefendPulseCooldown > 0f) _allyDefendPulseCooldown = Mathf.Max(0f, _allyDefendPulseCooldown - dt);

            if (pacifistSym && count > 0 && eco != null && eco.HasKeystone("ks_sym_venom_swarm") && _allyDefendPulseCooldown <= 0f && PlayerOrganismController.Instance != null)
            {
                Vector3 pPos = PlayerOrganismController.Instance.transform.position;
                int repelled = PredatorManager.Instance != null ? PredatorManager.Instance.ApplyPacifistRepelPulse(pPos, 5.8f, 7.5f) : 0;
                if (repelled > 0)
                {
                    _allyDefendPulseCooldown = 2.4f;
                    ShockwavePulseEffect.Instance?.SpawnPulse(pPos, 5.8f);
                }
            }

            for (int i = 0; i < _allies.Count && i < count; i++)
            {
                SymbioticAlly ally = _allies[i];
                if (!ally.go.activeSelf) continue;

                int speciesKind = ResolveAllySpeciesKind(i, colLvl, eraLvl);
                bool isManta = _scaleIndex == 2 && speciesKind >= 2;
                bool isMicroMedusa = _scaleIndex == 2 && speciesKind == 1;
                bool isTardigrade = _scaleIndex == 1 && speciesKind >= 2;
                bool isBeetle = _scaleIndex >= 3 && speciesKind >= 2;
                bool isSpringtail = _scaleIndex >= 3 && speciesKind < 2;
                float baseAllyScale = _scaleIndex >= 3
                    ? (isBeetle ? 0.96f : 0.88f)
                    : (_scaleIndex == 2 ? (speciesKind == 2 ? 1.18f : 0.96f) : (speciesKind == 2 ? 0.90f : 0.74f));
                float allySpeed = baseAllyScale * 0f + baseAllySpeed * (isManta ? 1.15f : (isSpringtail ? 1.18f : 1.0f));

                Transform atf = ally.go.transform;
                if (ally.swarmBiteCooldown > 0f)
                    ally.swarmBiteCooldown = Mathf.Max(0f, ally.swarmBiteCooldown - dt);

                bool hasVenomSwarm = eco != null && eco.HasKeystone("ks_sym_venom_swarm");
                Vector3 swarmTargetPos = Vector3.zero;
                int swarmRegIdx = -1;
                int swarmLevIdx = -1;
                // Enjambre Micelial reconvertido a 100% pacifista en Era II-III: nunca ataca ni hiere enemigos
                bool attackingMarked = !ally.carryingFood && !pacifistSym && hasVenomSwarm
                    && PredatorManager.Instance != null
                    && PredatorManager.Instance.TryFindSwarmMarkedTarget(atf.position, 18.0f, out swarmTargetPos, out swarmRegIdx, out swarmLevIdx);

                bool era3AfkOrbit = !ally.carryingFood && !attackingMarked && _scaleIndex >= 3 && _playerIdleSeconds >= 2.5f && PlayerOrganismController.Instance != null;
                int targetIdx = (ally.carryingFood || attackingMarked || era3AfkOrbit) ? -1 : ally.targetNodeIndex;
                if (ally.carryingFood || attackingMarked || era3AfkOrbit)
                {
                    ally.targetNodeIndex = -1;
                }
                else if (targetIdx < 0 || targetIdx >= _nodes.Count || !_nodes[targetIdx].active || _nodes[targetIdx].pulled)
                {
                    targetIdx = FindNearestNodeForAlly(atf.position, resist);
                    ally.targetNodeIndex = targetIdx;
                }

                float effectiveStepSpeed = allySpeed;
                Vector3 moveDir;
                if (ally.carryingFood)
                {
                    Vector3 toPlayer = playerPosNow - atf.position;
                    toPlayer.y = 0f;
                    float distPl = toPlayer.magnitude;
                    effectiveStepSpeed = Mathf.Max(5.5f, Mathf.Max(allySpeed * 1.25f, playerCurSpeed * 1.22f));
                    if (distPl <= allyDeliverR)
                    {
                        ally.carryingFood = false;
                        if (ally.carryVisualGo != null) ally.carryVisualGo.SetActive(false);
                        DeliverCarriedFoodToPlayer(ally.carriedTier, ally.carriedColor, ally.carriedExtraMult, ally.carriedColossalSrc, isBroodling: false, playerPosNow);
                        ally.targetNodeIndex = -1;
                        moveDir = ally.wanderDir.sqrMagnitude > 0.01f ? ally.wanderDir.normalized : Vector3.forward;
                    }
                    else
                    {
                        moveDir = toPlayer / distPl;
                    }
                }
                else if (attackingMarked)
                {
                    Vector3 toEnemy = swarmTargetPos - atf.position;
                    toEnemy.y = 0f;
                    float distEnemy = toEnemy.magnitude;
                    moveDir = distEnemy > 0.1f ? toEnemy / distEnemy : ally.wanderDir;
                    float biteRange = swarmLevIdx >= 0 ? 4.8f : 1.75f;
                    if (distEnemy <= biteRange && ally.swarmBiteCooldown <= 0f)
                    {
                        ally.swarmBiteCooldown = 0.65f;
                        float biteDmg = swarmLevIdx >= 0 ? 18f : 14f;
                        PredatorManager.Instance.ApplySymbioticSwarmBite(swarmRegIdx, swarmLevIdx, biteDmg);
                    }
                }
                else if (era3AfkOrbit)
                {
                    Vector3 plPos = playerPosNow;
                    float orbitAng = Time.time * 0.95f + i * (Mathf.PI * 2f / Mathf.Max(1, count));
                    Vector3 orbitGoal = plPos + new Vector3(Mathf.Cos(orbitAng) * 3.0f, 0f, Mathf.Sin(orbitAng) * 3.0f);
                    Vector3 toGoal = orbitGoal - atf.position;
                    toGoal.y = 0f;
                    moveDir = toGoal.sqrMagnitude > 0.08f ? toGoal.normalized : ally.wanderDir;
                }
                else if (targetIdx >= 0)
                {
                    if (_scaleIndex >= 3 && _nodes[targetIdx].tier >= 3)
                        TriggerWorkerCallToArea(_nodes[targetIdx].go.transform.position, 14.0f);
                    else if (_scaleIndex >= 3 && EcosystemEventManager.Instance != null && EcosystemEventManager.Instance.IsCystActiveDebug)
                    {
                        Vector3 cp = EcosystemEventManager.Instance.CurrentCystPosDebug;
                        float dxC = cp.x - atf.position.x;
                        float dzC = cp.z - atf.position.z;
                        if (dxC * dxC + dzC * dzC <= 14f * 14f)
                            TriggerWorkerCallToArea(cp, 14.0f);
                    }
                    Vector3 toNode = _nodes[targetIdx].go.transform.position - atf.position;
                    toNode.y = 0f;
                    float dist = toNode.magnitude;
                    if (dist <= allyAbsorbR)
                    {
                        PooledNode picked = _nodes[targetIdx];
                        ally.carryingFood = true;
                        ally.carriedTier = picked.tier;
                        ally.carriedColor = picked.baseColor;
                        ally.carriedExtraMult = picked.isColossalGroundDrop ? 6.0 : (picked.isElevatedCanopy ? 2.6 : 1.0);
                        ally.carriedColossalSrc = picked.isColossalGroundDrop || picked.isElevatedCanopy;
                        picked.active = false;
                        picked.pulled = false;
                        picked.isStreaming = false;
                        picked.isElevatedCanopy = false;
                        picked.isColossalGroundDrop = false;
                        picked.canopyCapIndex = -1;
                        picked.channelTimer = 0f;
                        picked.go.SetActive(false);
                        ConfigureCarryVisual(ally.carryVisualGo, ally.carryMf, ally.carryMr, ally.carryMpb, ally.carriedTier, ally.carriedColor);
                        ally.targetNodeIndex = -1;
                    }
                    moveDir = dist > 0.05f ? toNode / dist : ally.wanderDir;
                }
                else
                {
                    ally.wanderDir = ally.wanderDir + UnityEngine.Random.insideUnitSphere * (dt * 1.4f);
                    ally.wanderDir.y = 0f;
                    if (new Vector2(atf.position.x, atf.position.z).magnitude > _cfg.zone2Radius)
                        ally.wanderDir = new Vector3(-atf.position.x, 0f, -atf.position.z);
                    moveDir = ally.wanderDir.sqrMagnitude > 0.01f ? ally.wanderDir.normalized : Vector3.forward;
                }

                bool isE3Mite = _scaleIndex >= 3 && ally.miteVisualRoot != null;
                float tPhase = Time.time * ally.freqScale + ally.phase;
                Vector3 nextPos = atf.position + moveDir * (effectiveStepSpeed * dt);
                float gBase = GroundYAt(nextPos.x, nextPos.z);
                float miteHopPhase = 0f;
                if (isE3Mite)
                {
                    float s = Mathf.Sin(tPhase * 6.8f);
                    miteHopPhase = Mathf.Max(0f, s) * (targetIdx >= 0 ? 0.24f : 0.14f);
                    nextPos.y = gBase - 0.02f + miteHopPhase;
                }
                else if (isSpringtail)
                {
                    float hop = Mathf.Abs(Mathf.Sin(tPhase * 4.4f));
                    nextPos.y = gBase + 0.14f + hop * hop * 0.36f;
                }
                else if (isBeetle)
                {
                    nextPos.y = gBase + 0.15f + Mathf.Abs(Mathf.Sin(tPhase * 8.2f)) * 0.03f;
                }
                else
                {
                    float hoverAmp = isMicroMedusa ? 0.11f : 0.07f;
                    nextPos.y = gBase + 0.15f + Mathf.Sin(tPhase * 2.8f) * hoverAmp;
                }
                atf.position = nextPos;

                if (moveDir.sqrMagnitude > 0.01f)
                {
                    Quaternion desiredLook = Quaternion.LookRotation(moveDir, Vector3.up);
                    float targetYaw = desiredLook.eulerAngles.y;
                    float yawRate = Mathf.DeltaAngle(ally.prevYaw, targetYaw) / Mathf.Max(0.005f, dt);
                    ally.prevYaw = targetYaw;
                    float targetBank = Mathf.Clamp(-yawRate * 0.14f, -24f, 24f);
                    if (isManta) targetBank += Mathf.Sin(tPhase * 5.2f) * 14f;
                    else if (isTardigrade) targetBank += Mathf.Sin(tPhase * 7.0f) * 7f;
                    ally.bankRoll = Mathf.Lerp(ally.bankRoll, targetBank, 1f - Mathf.Exp(-7.5f * dt));
                    if (isE3Mite)
                    {
                        atf.rotation = Quaternion.Slerp(atf.rotation, desiredLook, 1f - Mathf.Exp(-9.5f * dt));
                        float hopPitch = -miteHopPhase * 42f + Mathf.Sin(tPhase * 15f) * 3.5f;
                        ally.miteVisualRoot.localRotation = Quaternion.Euler(hopPitch, 0f, ally.bankRoll);
                    }
                    else
                    {
                        Quaternion bankedLook = desiredLook * Quaternion.Euler(0f, 0f, ally.bankRoll);
                        atf.rotation = Quaternion.Slerp(atf.rotation, bankedLook, 1f - Mathf.Exp(-7.2f * dt));
                    }
                }

                if (isManta)
                {
                    float flap = Mathf.Sin(tPhase * 5.4f);
                    atf.localScale = new Vector3(
                        baseAllyScale * (1f + flap * 0.10f),
                        baseAllyScale * (1f - flap * 0.24f),
                        baseAllyScale * (1f - flap * 0.04f));
                }
                else if (isMicroMedusa)
                {
                    float pulse = Mathf.Sin(tPhase * 4.2f);
                    atf.localScale = new Vector3(
                        baseAllyScale * (1f + pulse * 0.15f),
                        baseAllyScale * (1f - pulse * 0.18f),
                        baseAllyScale * (1f + pulse * 0.15f));
                }
                else if (isTardigrade)
                {
                    float waddle = Mathf.Sin(tPhase * 6.5f) * 0.07f;
                    atf.localScale = new Vector3(
                        baseAllyScale * (1f + waddle),
                        baseAllyScale,
                        baseAllyScale * (1f - waddle));
                }
                else
                {
                    atf.localScale = Vector3.one * baseAllyScale;
                }

                if (ally.flagellumPivot != null && ally.flagellumPivot.gameObject.activeSelf)
                {
                    float swing = Mathf.Sin(tPhase * 11f) * 26f;
                    ally.flagellumPivot.localRotation = Quaternion.Euler(0f, swing, 0f);
                }
            }
        }

        private int FindNearestNodeForAlly(Vector3 fromPos, float resist)
        {
            int bestIdx = -1;
            float bestSqr = float.MaxValue;
            int maxTierAllowed = resist >= 0.65f ? 3 : 2;
            bool limitToPlayer = _scaleIndex >= 3 && PlayerOrganismController.Instance != null;
            Vector3 playerPos = limitToPlayer ? PlayerOrganismController.Instance.transform.position : Vector3.zero;
            const float maxPlayerRangeSqr = 14.0f * 14.0f;

            for (int i = 0; i < _nodes.Count; i++)
            {
                PooledNode n = _nodes[i];
                if (!n.active || n.pulled || n.isElevatedCanopy || n.isColossalGroundDrop || n.tier > maxTierAllowed) continue;
                Vector3 np = n.go.transform.position;
                if (limitToPlayer)
                {
                    float dxP = np.x - playerPos.x;
                    float dzP = np.z - playerPos.z;
                    if (dxP * dxP + dzP * dzP > maxPlayerRangeSqr) continue;
                }
                float sqr = (np - fromPos).sqrMagnitude;
                if (sqr < bestSqr)
                {
                    bestSqr = sqr;
                    bestIdx = i;
                }
            }
            return bestIdx;
        }

        private PooledNode AcquireFreeNode()
        {
            for (int i = 0; i < _nodes.Count; i++)
            {
                if (!_nodes[i].active)
                    return _nodes[i];
            }
            return null;
        }

        private void TrySpawnOneNode()
        {
            if (_cfg == null) return;
            PooledNode free = AcquireFreeNode();
            if (free == null) return;

            EconomyManager eco = EconomyManager.Instance;
            float highTierBonus = eco != null ? eco.HighTierBonusProbability : 0f;
            float roll = UnityEngine.Random.value;

            int tier;
            float rMin;
            float rMax;
            float tier3Chance = _scaleIndex >= 3
                ? (0.06f + highTierBonus * 0.16f)
                : (0.12f + highTierBonus * 0.35f);
            float tier2Cutoff = _scaleIndex >= 3
                ? (0.34f + highTierBonus * 0.45f)
                : (0.42f + highTierBonus * 0.80f);

            if (roll < tier3Chance)
            {
                tier = 3;
                rMin = _cfg.zone2Radius + 0.5f;
                rMax = _cfg.playableRadius - 1.3f;
            }
            else if (roll < tier2Cutoff)
            {
                tier = 2;
                rMin = _cfg.zone1Radius + 0.4f;
                rMax = _cfg.zone2Radius - 0.4f;
            }
            else
            {
                tier = 1;
                rMin = 1.6f;
                rMax = _cfg.zone1Radius - 0.4f;
            }

            Vector3 pos = Vector3.zero;
            float support = eco != null ? eco.AdaptiveFoodSupportMultiplier : 1.0f;
            bool frenzy = eco != null && eco.IsMutagenicFrenzyActive;
            float absR = eco != null ? eco.AbsorptionRadius : 3.6f;
            float nearBias = _scaleIndex >= 3
                ? (_playerIdleSeconds >= 2.0f ? 0f : ((support > 1.05f || frenzy) ? 0.16f : 0.08f))
                : (_scaleIndex == 2
                    ? ((support > 1.05f || frenzy) ? 0.38f : 0.22f)
                    : ((support > 1.05f || frenzy) ? 0.24f : 0.08f));

            float minNodeSpacing = _scaleIndex >= 2 ? 2.5f : 2.1f;
            float minSpacingSqr = minNodeSpacing * minNodeSpacing;
            float minPlayerDist = _scaleIndex >= 3
                ? Mathf.Max(13.5f, absR + 6.5f)
                : (_scaleIndex == 2 ? 7.0f : 5.5f);
            float minPlayerSqr = minPlayerDist * minPlayerDist;
            Vector3 playerPos = PlayerOrganismController.Instance != null ? PlayerOrganismController.Instance.transform.position : Vector3.zero;
            bool hasPlayer = PlayerOrganismController.Instance != null;

            bool accepted = false;
            Vector3 bestCandidate = Vector3.zero;
            float bestMinNeighborSqr = -1f;

            for (int attempt = 0; attempt < 8; attempt++)
            {
                Vector3 candidate;
                if (_scaleIndex >= 3 && hasPlayer && Primordia.Scales.Scale3ChunkManager.Instance != null)
                {
                    // Era III 7x7 chunks: spawn centrado en el jugador (y mas denso/valioso en zonas radiactivas para Biomecanica)
                    if (Scale3ChunkManager.IsBiomechActiveInEra3 && UnityEngine.Random.value < 0.36f
                        && Scale3ChunkManager.Instance.TryGetNearestRuin(playerPos, out Vector3 rPos, out float rDist) && rDist < 42f)
                    {
                        float rAng = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                        float rRad = UnityEngine.Random.Range(5.5f, Scale3ChunkManager.Instance.EffectiveRuinCoreRadius * 0.95f);
                        float cx = Mathf.Clamp(rPos.x + Mathf.Cos(rAng) * rRad, -Scale3ChunkManager.WorldSoftBorder, Scale3ChunkManager.WorldSoftBorder);
                        float cz = Mathf.Clamp(rPos.z + Mathf.Sin(rAng) * rRad, -Scale3ChunkManager.WorldSoftBorder, Scale3ChunkManager.WorldSoftBorder);
                        candidate = new Vector3(cx, GroundYAt(cx, cz) + 0.16f, cz);
                    }
                    else
                    {
                        float nearDist = UnityEngine.Random.Range(12.0f, 44.0f);
                        float nearAng = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                        float cx = Mathf.Clamp(playerPos.x + Mathf.Cos(nearAng) * nearDist, -Scale3ChunkManager.WorldSoftBorder, Scale3ChunkManager.WorldSoftBorder);
                        float cz = Mathf.Clamp(playerPos.z + Mathf.Sin(nearAng) * nearDist, -Scale3ChunkManager.WorldSoftBorder, Scale3ChunkManager.WorldSoftBorder);
                        candidate = new Vector3(cx, GroundYAt(cx, cz) + 0.16f, cz);
                    }
                }
                else if (attempt < 5 && UnityEngine.Random.value < nearBias && hasPlayer)
                {
                    float minRing = _scaleIndex >= 2 ? 11.0f : 7.5f;
                    float maxRing = _scaleIndex >= 2 ? 28.0f : 18.0f;
                    float nearDist = UnityEngine.Random.Range(minRing, maxRing);
                    float nearAng = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                    candidate = new Vector3(playerPos.x + Mathf.Cos(nearAng) * nearDist, GroundYAt(playerPos.x + Mathf.Cos(nearAng) * nearDist, playerPos.z + Mathf.Sin(nearAng) * nearDist) + (_scaleIndex >= 3 ? 0.16f : 0f), playerPos.z + Mathf.Sin(nearAng) * nearDist);
                    float maxAllowedR = Mathf.Max(4f, _cfg.playableRadius - 1.5f);
                    Vector2 xz = new Vector2(candidate.x, candidate.z);
                    if (xz.magnitude > maxAllowedR)
                    {
                        xz = xz.normalized * maxAllowedR;
                        candidate.x = xz.x;
                        candidate.z = xz.y;
                    }
                    candidate.y = GroundYAt(candidate.x, candidate.z) + (_scaleIndex >= 3 ? 0.16f : 0f);
                }
                else
                {
                    float ang = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                    float dist = Mathf.Sqrt(UnityEngine.Random.Range(rMin * rMin, Mathf.Max(rMin * rMin + 1f, rMax * rMax)));
                    float cx = Mathf.Cos(ang) * dist;
                    float cz = Mathf.Sin(ang) * dist;
                    candidate = new Vector3(cx, GroundYAt(cx, cz) + (_scaleIndex >= 3 ? 0.16f : 0f), cz);
                }

                if (hasPlayer)
                {
                    float dxP = candidate.x - playerPos.x;
                    float dzP = candidate.z - playerPos.z;
                    if (dxP * dxP + dzP * dzP < minPlayerSqr)
                        continue;
                }

                if (_scaleIndex >= 2 && ScaleSpaceManager.Instance != null && ScaleSpaceManager.Instance.ActiveRig != null)
                {
                    IReadOnlyList<Vector3> obsList = ScaleSpaceManager.Instance.ActiveRig.Obstacles;
                    bool blockedByObstacle = false;
                    if (obsList != null)
                    {
                        for (int o = 0; o < obsList.Count; o++)
                        {
                            Vector3 obs = obsList[o];
                            float dxO = candidate.x - obs.x;
                            float dzO = candidate.z - obs.y;
                            float clearR = obs.z + 0.65f;
                            if (dxO * dxO + dzO * dzO < clearR * clearR)
                            {
                                blockedByObstacle = true;
                                break;
                            }
                        }
                    }
                    if (blockedByObstacle)
                        continue;
                }

                float nearestSqr = float.MaxValue;
                for (int n = 0; n < _nodes.Count; n++)
                {
                    PooledNode other = _nodes[n];
                    if (!other.active || other.isStreaming) continue;
                    Vector3 op = other.go.transform.position;
                    float dx = candidate.x - op.x;
                    float dz = candidate.z - op.z;
                    float dSqr = dx * dx + dz * dz;
                    if (dSqr < nearestSqr) nearestSqr = dSqr;
                }

                if (nearestSqr > bestMinNeighborSqr)
                {
                    bestMinNeighborSqr = nearestSqr;
                    bestCandidate = candidate;
                }

                if (nearestSqr >= minSpacingSqr)
                {
                    pos = candidate;
                    accepted = true;
                    break;
                }
            }

            if (!accepted)
            {
                if (bestMinNeighborSqr >= minSpacingSqr * 0.55f)
                    pos = bestCandidate;
                else
                    return;
            }

            ConfigureNodeAppearance(free, tier, pos);
        }

        public void OnMushroomCapBroken(int capIndex)
        {
            for (int i = 0; i < _nodes.Count; i++)
            {
                PooledNode n = _nodes[i];
                if (!n.active || !n.isElevatedCanopy || n.canopyCapIndex != capIndex) continue;
                n.isElevatedCanopy = false;
                n.canopyCapIndex = -1;
                n.isDescendingFromBrokenCap = true;
                n.descendTargetY = GroundYAt(n.homePos.x, n.homePos.z) + 0.30f;
            }
        }

        public bool HasFloatingCanopyTruffleOnCapDebug(int capIndex)
        {
            for (int i = 0; i < _nodes.Count; i++)
            {
                PooledNode n = _nodes[i];
                if (n.active && n.isElevatedCanopy && n.canopyCapIndex == capIndex)
                    return true;
            }
            return false;
        }

        public int CountActiveCanopyTrufflesDebug()
        {
            int c = 0;
            for (int i = 0; i < _nodes.Count; i++)
                if (_nodes[i].active && _nodes[i].isElevatedCanopy) c++;
            return c;
        }

        private float _workerCallCooldown;
        public int TotalBloomNutrientsSpawnedDebug { get; private set; }
        public int TotalWorkerCallPulsesDebug { get; private set; }

        public bool TrySpawnSymbioticBloomNutrient(Vector3 worldPos)
        {
            if (_scaleIndex < 3 || _cfg == null) return false;
            if (ActiveAmbientNodeCount >= PoolSize - 24) return false;
            PooledNode free = AcquireFreeNode();
            if (free == null) return false;
            float lim = Scale3ChunkManager.Instance != null ? Scale3ChunkManager.PlayableHalfExtent - 2f : _cfg.playableRadius - 1.2f;
            float x = Mathf.Clamp(worldPos.x, -lim, lim);
            float z = Mathf.Clamp(worldPos.z, -lim, lim);
            Vector3 pos = new Vector3(x, GroundYAt(x, z) + 0.16f, z);
            int tier = UnityEngine.Random.value < 0.30f ? 2 : 1;
            ConfigureNodeAppearance(free, tier, pos);
            free.sproutTimer = 0.35f;
            TotalBloomNutrientsSpawnedDebug++;
            return true;
        }

        public bool TriggerWorkerCallToArea(Vector3 lootPos, float rallyRadius = 14.0f)
        {
            if (_workerCallCooldown > 0f) return false;
            _workerCallCooldown = 2.6f;
            ShockwavePulseEffect.Instance?.SpawnWorkerCallPulse(lootPos, 6.2f);
            float rSq = rallyRadius * rallyRadius;

            int bestIdx = -1;
            float bestDistSq = 7.5f * 7.5f;
            for (int i = 0; i < _nodes.Count; i++)
            {
                PooledNode n = _nodes[i];
                if (!n.active || n.pulled || n.isElevatedCanopy) continue;
                float dx = n.go.transform.position.x - lootPos.x;
                float dz = n.go.transform.position.z - lootPos.z;
                float dSq = dx * dx + dz * dz;
                if (dSq < bestDistSq) { bestDistSq = dSq; bestIdx = i; }
            }

            if (bestIdx >= 0)
            {
                for (int i = 0; i < _allies.Count; i++)
                {
                    SymbioticAlly a = _allies[i];
                    if (a.go == null || !a.go.activeSelf || a.carryingFood) continue;
                    float dx = a.go.transform.position.x - lootPos.x;
                    float dz = a.go.transform.position.z - lootPos.z;
                    if (dx * dx + dz * dz <= rSq) a.targetNodeIndex = bestIdx;
                }
                for (int i = 0; i < _broodlings.Count; i++)
                {
                    BroodlingActor b = _broodlings[i];
                    if (!b.active || b.dissolving || b.carryingFood) continue;
                    float dx = b.tf.position.x - lootPos.x;
                    float dz = b.tf.position.z - lootPos.z;
                    if (dx * dx + dz * dz <= rSq) b.targetNodeIndex = bestIdx;
                }
            }
            TotalWorkerCallPulsesDebug++;
            return true;
        }

        public bool TrySpawnTruffleOnCapForQADebug(Scale3MycorrhizalRig.GiantMushroomCapData cap, out Vector3 trufflePos)
        {
            trufflePos = Vector3.zero;
            if (cap == null || _cfg == null) return false;
            PooledNode free = AcquireFreeNode();
            if (free == null) return false;
            trufflePos = new Vector3(cap.centerXZ.x, cap.capTopY + 0.36f, cap.centerXZ.y);
            ConfigureNodeAppearance(free, 3, trufflePos);
            free.isElevatedCanopy = true;
            free.baseScale = free.usingE3Pbr ? 1.32f : 0.96f;
            free.go.transform.localScale = Vector3.one * free.baseScale;
            return true;
        }

        private void EnsureCanopyTruffles(int maxActive = 5)
        {
            if (_scaleIndex < 3) return;
            Scale3MycorrhizalRig rig = Scale3MycorrhizalRig.Instance;
            if (rig == null || rig.MushroomCaps == null || rig.MushroomCaps.Count == 0) return;

            int activeCanopyCount = 0;
            for (int i = 0; i < _nodes.Count; i++)
                if (_nodes[i].active && _nodes[i].isElevatedCanopy) activeCanopyCount++;
            if (activeCanopyCount >= maxActive) return;

            int capCount = rig.MushroomCaps.Count;
            int offset = UnityEngine.Random.Range(0, capCount);
            for (int step = 0; step < capCount && activeCanopyCount < maxActive; step++)
            {
                int capIdx = (offset + step) % capCount;
                var cap = rig.MushroomCaps[capIdx];
                if (cap == null || !cap.isActive || cap.isColossalCanopy || cap.isTrampoline) continue;
                bool occupied = false;
                for (int i = 0; i < _nodes.Count; i++)
                {
                    if (_nodes[i].active && _nodes[i].isElevatedCanopy && _nodes[i].canopyCapIndex == capIdx)
                    {
                        occupied = true;
                        break;
                    }
                }
                if (occupied) continue;

                PooledNode free = AcquireFreeNode();
                if (free == null) break;
                Vector3 canopyPos = new Vector3(cap.centerXZ.x, cap.capTopY + 0.36f, cap.centerXZ.y);
                ConfigureNodeAppearance(free, 3, canopyPos);
                free.isElevatedCanopy = true;
                free.canopyCapIndex = capIdx;
                if (free.usingE3Pbr)
                {
                    free.baseScale = 1.32f;
                }
                else
                {
                    free.mr.sharedMaterial = _truffleMaterial != null ? _truffleMaterial : _solidNodeMaterial;
                    free.baseScale = 0.96f;
                    free.baseColor = PrimordiaPalette.Hex("#B47228");
                    free.mpb.SetColor("_InstanceTint", free.baseColor);
                    free.mpb.SetFloat("_InstanceBoost", 0.22f);
                    free.mpb.SetFloat("_InstanceEmission", 0.24f);
                    free.mr.SetPropertyBlock(free.mpb);
                }
                free.go.transform.localScale = Vector3.one * free.baseScale;
                activeCanopyCount++;
            }
        }

        private void ConfigureNodeAppearance(PooledNode free, int tier, Vector3 pos)
        {
            float scaleUnit = _scaleIndex >= 2 ? 1.35f : 1.0f;
            free.active = true;
            free.usingE3Pbr = false;
            free.pulled = false;
            free.pullProgress = 0f;
            free.sproutTimer = 0.45f;
            free.isStreaming = false;
            free.isElevatedCanopy = false;
            free.isColossalGroundDrop = false;
            free.canopyCapIndex = -1;
            free.isDescendingFromBrokenCap = false;
            free.burstSlideTimer = 0f;
            free.pullTarget = null;
            free.pulledByPlayer = false;
            free.vortexSpiralTimer = 0f;
            free.vortexElapsed = 0f;
            free.channelTimer = 0f;
            free.tier = tier;
            free.homePos = pos;
            free.driftPhase = UnityEngine.Random.Range(0f, Mathf.PI * 2f);

            Vector2 d2 = UnityEngine.Random.insideUnitCircle.normalized;
            free.driftDir = new Vector3(d2.x, 0f, d2.y);

            if (_scaleIndex >= 3)
            {
                CacheEra3PickupPrefabs();
                int pIdx = tier >= 3 ? 2 : (tier == 2 ? 1 : 0);
                if (free.haloInnerGo != null) free.haloInnerGo.SetActive(false);
                if (free.haloOuterGo != null) free.haloOuterGo.SetActive(false);
                if (free.orbitRig != null) free.orbitRig.gameObject.SetActive(false);

                if (free.pbrHolderTf != null && _e3PickupMeshes[pIdx] != null && _e3PickupMats[pIdx] != null)
                {
                    free.usingE3Pbr = true;
                    free.mr.enabled = false;
                    free.pbrHolderTf.gameObject.SetActive(true);
                    free.pbrHolderTf.localScale = Vector3.one * 0.01f;
                    free.pbrMeshTf.localPosition = _e3PickupRelPos[pIdx];
                    free.pbrMeshTf.localRotation = _e3PickupRelRot[pIdx];
                    free.pbrMeshTf.localScale = _e3PickupRelScale[pIdx];
                    free.pbrMf.sharedMesh = _e3PickupMeshes[pIdx];
                    free.pbrMr.sharedMaterial = _e3PickupMats[pIdx];
                    free.pbrMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    free.pbrMr.receiveShadows = false;
                    free.pbrMr.SetPropertyBlock(null);
                    free.pbrMr.enabled = true;
                    free.baseScale = tier >= 3 ? 1.32f : (tier == 2 ? 1.09f : 0.86f);
                    free.baseColor = tier >= 3
                        ? PrimordiaPalette.Hex("#8B5A2B")
                        : (tier == 2 ? PrimordiaPalette.AnomalocarisGold : PrimordiaPalette.Hex("#34D399"));
                    free.go.transform.position = new Vector3(pos.x, GroundYAt(pos.x, pos.z) - 0.03f, pos.z);
                    free.go.transform.rotation = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f);
                    free.go.transform.localScale = Vector3.one * free.baseScale;
                    free.go.SetActive(true);
                    return;
                }

                if (free.pbrHolderTf != null) free.pbrHolderTf.gameObject.SetActive(false);
                free.mr.enabled = true;
                free.mr.sharedMaterial = (tier == 3 && _truffleMaterial != null)
                    ? _truffleMaterial
                    : (_solidNodeMaterial != null ? _solidNodeMaterial : _nodeMaterial);
                free.mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                free.mr.receiveShadows = false;
                if (tier == 3)
                {
                    free.mf.sharedMesh = _truffleMesh != null ? _truffleMesh : _crystalMesh;
                    free.baseScale = 0.74f;
                    free.baseColor = (UnityEngine.Random.value > 0.40f)
                        ? PrimordiaPalette.Hex("#3F7A52")
                        : PrimordiaPalette.Hex("#A86A22");
                    if (free.orbitRig != null) free.orbitRig.gameObject.SetActive(true);
                }
                else if (tier == 2)
                {
                    free.mf.sharedMesh = _hyphaMesh != null ? _hyphaMesh : _rnaHelixMesh;
                    free.baseScale = 0.78f;
                    free.baseColor = PrimordiaPalette.Hex("#2DD4BF");
                }
                else
                {
                    free.mf.sharedMesh = _sporeClusterMesh != null ? _sporeClusterMesh : _sporeMesh;
                    free.baseScale = 0.68f;
                    free.baseColor = PrimordiaPalette.Hex("#FBBF24");
                }
                free.mpb.SetColor("_InstanceTint", free.baseColor);
                free.mpb.SetFloat("_InstanceBoost", tier == 3 ? 0.36f : (tier == 2 ? 0.28f : 0.22f));
                free.mpb.SetFloat("_InstanceEmission", tier == 3 ? 0.85f : (tier == 2 ? 0.62f : 0.45f));
            }
            else
            {
                if (free.pbrHolderTf != null) free.pbrHolderTf.gameObject.SetActive(false);
                free.mr.enabled = true;
                free.mr.sharedMaterial = _nodeMaterial;
                free.mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                free.mr.receiveShadows = false;
                if (tier == 3)
                {
                    free.mf.sharedMesh = _crystalMesh;
                    free.baseScale = 0.88f * scaleUnit;
                    free.baseColor = (UnityEngine.Random.value > 0.45f)
                        ? PrimordiaPalette.Hex("#FFD166")
                        : PrimordiaPalette.Hex("#A855F7");
                    if (free.haloInnerGo != null) free.haloInnerGo.SetActive(false);
                    if (free.haloOuterGo != null) free.haloOuterGo.SetActive(false);
                    if (free.orbitRig != null) free.orbitRig.gameObject.SetActive(true);
                }
                else if (tier == 2)
                {
                    free.mf.sharedMesh = _rnaHelixMesh != null ? _rnaHelixMesh : _lipidMesh;
                    free.baseScale = 0.92f * scaleUnit;
                    free.baseColor = PrimordiaPalette.S1BioEmerald;
                    if (free.haloInnerGo != null) free.haloInnerGo.SetActive(false);
                    if (free.haloOuterGo != null) free.haloOuterGo.SetActive(false);
                    if (free.orbitRig != null) free.orbitRig.gameObject.SetActive(false);
                }
                else
                {
                    free.mf.sharedMesh = _sporeMesh;
                    free.baseScale = 0.40f * scaleUnit;
                    free.baseColor = PrimordiaPalette.S1BioCyan;
                    if (free.haloInnerGo != null) free.haloInnerGo.SetActive(true);
                    if (free.haloOuterGo != null) free.haloOuterGo.SetActive(true);
                    if (free.orbitRig != null) free.orbitRig.gameObject.SetActive(false);
                }

                free.mpb.SetColor("_InstanceTint", free.baseColor);
                free.mpb.SetFloat("_InstanceBoost", tier == 3 ? 0.58f : (tier == 2 ? 0.42f : 0.30f));
            }
            free.mr.SetPropertyBlock(free.mpb);

            free.go.transform.position = pos;
            free.go.transform.localScale = Vector3.one * free.baseScale;
            free.go.SetActive(true);
        }

        // ------------------------------------------------------------------ Crias Autonomas Simbioticas (Era III [ESPACIO])

        private void CreateCarryVisualProp(Transform parent, out GameObject go, out MeshFilter mf, out MeshRenderer mr, out MaterialPropertyBlock mpb)
        {
            go = new GameObject("CarriedFoodProp");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 0.24f, 0.36f);
            go.transform.localScale = Vector3.one * 0.44f;
            mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = _sporeMesh;
            mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = _nodeMaterial;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mpb = new MaterialPropertyBlock();
            go.SetActive(false);
        }

        private void ConfigureCarryVisual(GameObject carryGo, MeshFilter mf, MeshRenderer mr, MaterialPropertyBlock mpb, int tier, Color nodeColor)
        {
            if (carryGo == null || mf == null || mr == null || mpb == null) return;
            mpb.Clear();
            if (_scaleIndex >= 3 && _e3PickupsCached)
            {
                int idx = Mathf.Clamp(tier - 1, 0, 2);
                if (_e3PickupMeshes[idx] != null && _e3PickupMats[idx] != null)
                {
                    mf.sharedMesh = _e3PickupMeshes[idx];
                    mr.sharedMaterial = _e3PickupMats[idx];
                    Vector3 relS = _e3PickupRelScale[idx] * (tier >= 3 ? 0.56f : 0.48f);
                    float maxC = Mathf.Max(relS.x, Mathf.Max(relS.y, relS.z));
                    if (maxC < 0.36f && maxC > 0.001f) relS *= (0.36f / maxC);
                    else if (maxC > 0.72f) relS *= (0.72f / maxC);
                    carryGo.transform.localScale = relS;
                    carryGo.transform.localRotation = _e3PickupRelRot[idx];
                    carryGo.transform.localPosition = new Vector3(0f, 0.32f, 0.38f);
                    Color glow = Color.Lerp(nodeColor, Color.white, 0.35f) * 0.65f;
                    if (mr.sharedMaterial.HasProperty("_EmissionColor"))
                        mpb.SetColor("_EmissionColor", glow);
                    mr.SetPropertyBlock(mpb);
                    carryGo.SetActive(true);
                    return;
                }
            }

            mf.sharedMesh = tier >= 3 ? _crystalMesh : (tier == 2 ? _rnaHelixMesh : _sporeMesh);
            mr.sharedMaterial = (_scaleIndex >= 3 && _solidNodeMaterial != null) ? _solidNodeMaterial : _nodeMaterial;
            float sc = tier >= 3 ? 0.52f : (tier == 2 ? 0.46f : 0.42f);
            carryGo.transform.localScale = Vector3.one * sc;
            carryGo.transform.localRotation = Quaternion.identity;
            carryGo.transform.localPosition = new Vector3(0f, 0.26f, 0.36f);
            mpb.SetColor("_InstanceTint", nodeColor);
            mpb.SetFloat("_InstanceBoost", 0.78f);
            mr.SetPropertyBlock(mpb);
            carryGo.SetActive(true);
        }

        private void DeliverCarriedFoodToPlayer(int tier, Color color, double extraMult, bool colossalSrc, bool isBroodling, Vector3 playerPos)
        {
            EconomyManager eco = EconomyManager.Instance;
            double gained = eco != null
                ? eco.CollectResource(tier, playerPos, collectedByPlayer: false, extraMultiplier: extraMult, isColossalSource: colossalSrc)
                : extraMult;

            if (isBroodling)
            {
                LastBroodlingDeliveryGainedDebug = gained;
                TotalBroodlingDeliveriesDebug++;
            }
            else
            {
                LastAllyDeliveryGainedDebug = gained;
                TotalAllyDeliveriesDebug++;
            }

            ShockwavePulseEffect.Instance?.SpawnCollectPop(playerPos + Vector3.up * 0.25f, color);
            bool highFlow = eco != null && eco.IsHighFlow;
            int comboStep = eco != null ? eco.CollectComboStep : 0;
            PrimordiaAudio.Instance?.PlayCollectPop(tier, highFlow, comboStep, false);

            Vector3 popupPos = playerPos + Vector3.up * 0.45f;
            if (isBroodling)
                BroodlingResourcePopupRequested?.Invoke(gained, popupPos, tier);
            else
                ResourcePopupRequested?.Invoke(gained, popupPos, tier);
        }

        private void DeactivateAllBroodlings()
        {
            for (int i = 0; i < _broodlings.Count; i++)
            {
                BroodlingActor b = _broodlings[i];
                if (b == null) continue;
                b.active = false;
                b.dissolving = false;
                b.dissolveTimer = 0f;
                b.carryingFood = false;
                b.targetNodeIndex = -1;
                if (b.carryVisualGo != null) b.carryVisualGo.SetActive(false);
                if (b.trail != null) b.trail.Clear();
                if (b.go != null) b.go.SetActive(false);
            }
        }

        private void EnsureBroodlingPool()
        {
            if (_broodlingRoot != null) return;
            _broodlingRoot = new GameObject("__SymbioticBroodlingPool").transform;
            _broodlingRoot.SetParent(transform, false);
            Era3AssetRegistry era3Reg = Era3AssetRegistry.Load();
            Color cyan = PrimordiaPalette.Hex("#1FE0D4");
            Color cyanBright = PrimordiaPalette.Hex("#72FFF5");
            Color cyanTintTarget = PrimordiaPalette.Hex("#6FFBF0");

            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
            _broodlingTrailMat = new Material(unlit);
            _broodlingTrailMat.SetColor("_BaseColor", new Color(cyan.r, cyan.g, cyan.b, 0.45f));
            _broodlingTrailMat.SetFloat("_Surface", 1f);
            _broodlingTrailMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            _broodlingTrailMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            _broodlingTrailMat.SetInt("_ZWrite", 0);
            _broodlingTrailMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            _broodlingTrailMat.renderQueue = 3015;

            Gradient trailGrad = new Gradient();
            trailGrad.SetKeys(
                new[]
                {
                    new GradientColorKey(cyan, 0f),
                    new GradientColorKey(cyanBright, 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0.35f, 0f),
                    new GradientAlphaKey(0.14f, 0.55f),
                    new GradientAlphaKey(0f, 1f)
                });

            for (int i = 0; i < MaxBroodlings; i++)
            {
                var go = new GameObject($"Broodling_{i}");
                go.transform.SetParent(_broodlingRoot, false);
                float baseScale = 0.85f + (i % 3) * 0.06f;

                Transform visualTf = null;
                Renderer[] visRenderers = null;
                var mpb = new MaterialPropertyBlock();

                if (era3Reg != null && era3Reg.charSymbioticMite != null)
                {
                    var miteGo = Instantiate(era3Reg.charSymbioticMite, go.transform);
                    miteGo.name = "BroodMite3DVisual";
                    Collider[] mCols = miteGo.GetComponentsInChildren<Collider>(true);
                    for (int c = 0; c < mCols.Length; c++)
                        if (mCols[c] != null) DestroyImmediate(mCols[c]);
                    Animator[] anims = miteGo.GetComponentsInChildren<Animator>(true);
                    for (int a = 0; a < anims.Length; a++)
                        if (anims[a] != null) anims[a].enabled = false;
                    visRenderers = miteGo.GetComponentsInChildren<Renderer>(true);
                    for (int r = 0; r < visRenderers.Length; r++)
                    {
                        Renderer rend = visRenderers[r];
                        if (rend == null) continue;
                        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        rend.receiveShadows = true;
                        if (rend is SkinnedMeshRenderer smr)
                        {
                            smr.updateWhenOffscreen = false;
                            Bounds lb = smr.localBounds;
                            lb.Expand(0.35f);
                            smr.localBounds = lb;
                        }
                        Material sm = rend.sharedMaterial;
                        mpb.Clear();
                        if (sm != null && sm.HasProperty("_BaseColor"))
                            mpb.SetColor("_BaseColor", Color.Lerp(sm.GetColor("_BaseColor"), cyanTintTarget, 0.20f));
                        if (sm != null && sm.HasProperty("_EmissionColor"))
                            mpb.SetColor("_EmissionColor", cyan * 0.35f);
                        rend.SetPropertyBlock(mpb);
                    }
                    visualTf = miteGo.transform;
                }
                else
                {
                    var fbGo = new GameObject("BroodMite3DVisual");
                    fbGo.transform.SetParent(go.transform, false);
                    Mesh fallbackMesh = _springtailMesh != null ? _springtailMesh : ProceduralMeshFactory.CreateBacillusBodyMesh(0.24f, 0.42f, 10, 12);
                    fbGo.AddComponent<MeshFilter>().sharedMesh = fallbackMesh;
                    var mr = fbGo.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = _solidNodeMaterial != null ? _solidNodeMaterial : _nodeMaterial;
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    mr.receiveShadows = true;
                    mpb.Clear();
                    mpb.SetColor("_InstanceTint", Color.Lerp(PrimordiaPalette.Hex("#38D9A9"), cyanTintTarget, 0.35f));
                    mpb.SetFloat("_InstanceEmission", 0.45f);
                    mr.SetPropertyBlock(mpb);
                    visualTf = fbGo.transform;
                    visRenderers = new Renderer[] { mr };
                }

                var trailAnchor = new GameObject("TrailAnchor");
                trailAnchor.transform.SetParent(go.transform, false);
                trailAnchor.transform.localPosition = new Vector3(0f, 0.16f, -0.14f);
                var tr = trailAnchor.AddComponent<TrailRenderer>();
                tr.sharedMaterial = _broodlingTrailMat;
                tr.colorGradient = trailGrad;
                tr.minVertexDistance = 0.06f;
                tr.time = 0.22f;
                tr.startWidth = 0.07f;
                tr.endWidth = 0.0f;
                tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                tr.receiveShadows = false;

                go.SetActive(false);
                CreateCarryVisualProp(go.transform, out GameObject brCarryGo, out MeshFilter brCarryMf, out MeshRenderer brCarryMr, out MaterialPropertyBlock brCarryMpb);
                _broodlings.Add(new BroodlingActor
                {
                    go = go,
                    tf = go.transform,
                    visualRoot = visualTf,
                    visualRenderers = visRenderers,
                    mpb = mpb,
                    baseScale = baseScale,
                    trail = tr,
                    carryVisualGo = brCarryGo,
                    carryMf = brCarryMf,
                    carryMr = brCarryMr,
                    carryMpb = brCarryMpb,
                    bobPhase = i * 1.3f,
                    arcSign = (i % 2 == 0) ? 1f : -1f
                });
            }
        }

        public int SpawnSymbioticBroodlings(Vector3 origin, int abilityLevel)
        {
            EnsureBroodlingPool();
            int desired = Mathf.Clamp(3 + Mathf.Max(0, abilityLevel - 1) / 2, 3, 5);
            int spawned = 0;
            for (int i = 0; i < _broodlings.Count && spawned < desired; i++)
            {
                BroodlingActor b = _broodlings[i];
                if (b.active) continue;
                float ang = (spawned / (float)desired) * Mathf.PI * 2f;
                Vector3 radial = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                Vector3 tangent = new Vector3(-radial.z, 0f, radial.x) * b.arcSign;
                Vector3 pos = origin + radial * 1.25f;
                pos.y = GroundYAt(pos.x, pos.z) + 0.02f;
                b.active = true;
                b.dissolving = false;
                b.dissolveTimer = 0f;
                b.quotaRemaining = 4;
                b.lifeRemaining = 12.5f;
                b.carryingFood = false;
                if (b.carryVisualGo != null) b.carryVisualGo.SetActive(false);
                b.targetNodeIndex = -1;
                b.bankRoll = 0f;
                b.velocity = (radial * 8.0f + tangent * 8.5f);
                b.prevYaw = Mathf.Atan2(b.velocity.x, b.velocity.z) * Mathf.Rad2Deg;
                b.tf.position = pos;
                b.tf.rotation = Quaternion.LookRotation(b.velocity.normalized, Vector3.up);
                if (b.visualRoot != null) b.visualRoot.localRotation = Quaternion.identity;
                b.tf.localScale = Vector3.one * b.baseScale;
                if (b.trail != null) b.trail.Clear();
                b.go.SetActive(true);
                spawned++;
            }
            TotalBroodlingsDispatchedDebug += spawned;
            return spawned;
        }

        private int FindDistantNodeForBroodling(Vector3 fromPos, int selfIdx)
        {
            int bestIdx = -1;
            float bestScore = -1f;
            for (int i = 0; i < _nodes.Count; i++)
            {
                PooledNode n = _nodes[i];
                if (!n.active || n.pulled || n.isElevatedCanopy) continue;
                bool taken = false;
                for (int b = 0; b < _broodlings.Count; b++)
                    if (b != selfIdx && _broodlings[b].active && _broodlings[b].targetNodeIndex == i) { taken = true; break; }
                if (taken) continue;
                float d = Vector2.Distance(new Vector2(fromPos.x, fromPos.z), new Vector2(n.go.transform.position.x, n.go.transform.position.z));
                if (d > 38f) continue;
                float score = n.tier * 6.0f + Mathf.Min(d, 22f) * 0.35f - Mathf.Max(0f, d - 22f) * 0.25f;
                if (score > bestScore) { bestScore = score; bestIdx = i; }
            }
            return bestIdx;
        }

        private void UpdateBroodlings(float dt, EconomyManager eco)
        {
            if (_broodlings.Count == 0) return;
            float speedMult = (eco != null && eco.HasKeystone("ks_sym_venom_swarm")) ? 1.20f : 1.0f;
            bool hasSporeBurst = eco != null && eco.HasKeystone("ks_sym_spore_burst");
            float speed = 14.5f * speedMult;
            Vector3 playerPos = PlayerOrganismController.Instance != null ? PlayerOrganismController.Instance.transform.position : Vector3.zero;
            float playerCurSpeed = PlayerOrganismController.Instance != null ? PlayerOrganismController.Instance.CurrentSpeed : 0f;

            for (int i = 0; i < _broodlings.Count; i++)
            {
                BroodlingActor b = _broodlings[i];
                if (!b.active) continue;

                // Fase suave de encogimiento rapido (0.22s) + motas cian discretas al terminar cuota o tiempo
                if (b.dissolving)
                {
                    b.dissolveTimer -= dt;
                    float u = Mathf.Clamp01(b.dissolveTimer / 0.22f);
                    float s = b.baseScale * u * u;
                    b.tf.localScale = Vector3.one * s;
                    if (b.dissolveTimer <= 0f)
                    {
                        b.active = false;
                        b.dissolving = false;
                        b.carryingFood = false;
                        b.targetNodeIndex = -1;
                        if (b.carryVisualGo != null) b.carryVisualGo.SetActive(false);
                        if (b.trail != null) b.trail.Clear();
                        b.go.SetActive(false);
                    }
                    continue;
                }

                b.lifeRemaining -= dt;
                if (b.lifeRemaining <= 0f || b.quotaRemaining <= 0)
                {
                    if (b.carryingFood)
                    {
                        b.carryingFood = false;
                        if (b.carryVisualGo != null) b.carryVisualGo.SetActive(false);
                        DeliverCarriedFoodToPlayer(b.carriedTier, b.carriedColor, extraMult: 2.0, colossalSrc: false, isBroodling: true, playerPos);
                        TotalBroodlingNutrientsCollectedDebug++;
                    }
                    Vector3 endPos = b.tf.position;
                    b.dissolving = true;
                    b.dissolveTimer = 0.22f;
                    b.targetNodeIndex = -1;
                    ShockwavePulseEffect.Instance?.EmitOrganicAreaSpores(
                        endPos + Vector3.up * 0.18f, 0.55f,
                        PrimordiaPalette.Hex("#1FE0D4"), PrimordiaPalette.Hex("#72FFF5"),
                        7, 0.9f, 2.6f);
                    if (hasSporeBurst)
                    {
                        TriggerVortexPulse(endPos, 4.5f, 1.35f, includeMicroplastics: false);
                        Scale3MycorrhizalRig.Instance?.AccelerateNearestMotherNodePurification(endPos);
                    }
                    continue;
                }

                if (!b.carryingFood && (b.targetNodeIndex < 0 || b.targetNodeIndex >= _nodes.Count || !_nodes[b.targetNodeIndex].active || _nodes[b.targetNodeIndex].pulled))
                    b.targetNodeIndex = FindDistantNodeForBroodling(b.tf.position, i);

                Vector3 moveTarget;
                float stepSpeed = speed;
                if (b.carryingFood)
                {
                    moveTarget = playerPos;
                    stepSpeed = Mathf.Max(speed * 1.25f, playerCurSpeed * 1.22f);
                }
                else if (b.targetNodeIndex >= 0)
                {
                    if (_nodes[b.targetNodeIndex].tier >= 3)
                        TriggerWorkerCallToArea(_nodes[b.targetNodeIndex].go.transform.position, 14.0f);
                    moveTarget = _nodes[b.targetNodeIndex].go.transform.position;
                }
                else
                {
                    float a = Time.time * 2.2f + b.bobPhase;
                    moveTarget = playerPos + new Vector3(Mathf.Cos(a) * 5.2f, 0.5f, Mathf.Sin(a) * 5.2f);
                }

                Vector3 to = moveTarget - b.tf.position;
                to.y = 0f;
                float dist = to.magnitude;
                if (dist > 0.05f)
                {
                    Vector3 targetDir = to / dist;
                    // Curvatura lateral organica que decae cerca del objetivo para arcos fluidos
                    Vector3 perp = new Vector3(-targetDir.z, 0f, targetDir.x) * b.arcSign;
                    float curveStrength = b.carryingFood
                        ? Mathf.Clamp01((dist - 4.0f) / 8.0f) * 0.24f
                        : Mathf.Clamp01((dist - 1.5f) / 6.0f) * 0.42f;
                    Vector3 desiredVel = (targetDir + perp * curveStrength).normalized * stepSpeed;
                    b.velocity = Vector3.Lerp(b.velocity, desiredVel, 1f - Mathf.Exp(-6.8f * dt));
                    Vector3 step = b.velocity * dt;
                    Vector3 next = b.tf.position + (step.sqrMagnitude > dist * dist ? to : step);
                    float gY = GroundYAt(next.x, next.z);
                    float hopWave = Mathf.Max(0f, Mathf.Sin(Time.time * 8.4f + b.bobPhase));
                    float hopH = hopWave * 0.22f;
                    next.y = gY - 0.01f + hopH;
                    b.tf.position = next;

                    Vector3 flatVel = new Vector3(b.velocity.x, 0f, b.velocity.z);
                    if (flatVel.sqrMagnitude > 0.04f)
                    {
                        Quaternion desiredLook = Quaternion.LookRotation(flatVel.normalized, Vector3.up);
                        float yaw = desiredLook.eulerAngles.y;
                        float turnRate = Mathf.DeltaAngle(b.prevYaw, yaw) / Mathf.Max(0.004f, dt);
                        b.prevYaw = yaw;
                        float targetBank = Mathf.Clamp(-turnRate * 0.14f, -22f, 22f);
                        b.bankRoll = Mathf.Lerp(b.bankRoll, targetBank, 1f - Mathf.Exp(-9.0f * dt));
                        b.tf.rotation = Quaternion.Slerp(b.tf.rotation, desiredLook, 1f - Mathf.Exp(-10.0f * dt));
                        if (b.visualRoot != null)
                            b.visualRoot.localRotation = Quaternion.Euler(-hopH * 38f, 0f, b.bankRoll);
                    }
                }

                if (b.carryingFood)
                {
                    if (dist <= 1.65f)
                    {
                        b.carryingFood = false;
                        if (b.carryVisualGo != null) b.carryVisualGo.SetActive(false);
                        DeliverCarriedFoodToPlayer(b.carriedTier, b.carriedColor, extraMult: 2.0, colossalSrc: false, isBroodling: true, playerPos);
                        b.targetNodeIndex = -1;
                        b.arcSign = -b.arcSign;
                        b.quotaRemaining--;
                        TotalBroodlingNutrientsCollectedDebug++;
                    }
                }
                else if (b.targetNodeIndex >= 0 && dist <= 1.25f)
                {
                    PooledNode targetNode = _nodes[b.targetNodeIndex];
                    b.carryingFood = true;
                    b.carriedTier = targetNode.tier;
                    b.carriedColor = targetNode.baseColor;
                    targetNode.active = false;
                    targetNode.pulled = false;
                    targetNode.isStreaming = false;
                    targetNode.isElevatedCanopy = false;
                    targetNode.isColossalGroundDrop = false;
                    targetNode.canopyCapIndex = -1;
                    targetNode.channelTimer = 0f;
                    targetNode.go.SetActive(false);
                    ConfigureCarryVisual(b.carryVisualGo, b.carryMf, b.carryMr, b.carryMpb, b.carriedTier, b.carriedColor);
                    b.targetNodeIndex = -1;
                    b.arcSign = -b.arcSign;
                }
            }
        }
    }
}
