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
        private const int MaxRadioactiveShards = 32;

        private sealed class RadioactiveShard
        {
            public bool active;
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
        public event Action<string, Vector3, Color> SpecialPopupRequested;

        private float GroundYAt(float x, float z)
        {
            float baseY = _cfg != null ? _cfg.playPlaneHeight : 0.35f;
            return baseY + TerrainRelief.GroundOffset(_scaleIndex, x, z);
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
                    _allies.Add(new SymbioticAlly
                    {
                        go = go,
                        mf = mf,
                        mr = mr,
                        flagellumPivot = tailGo.transform,
                        miteVisualRoot = miteVisualTf,
                        trail = trail,
                        mpb = mpb,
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
                _allies[i].appliedVisualTier = -1;

            int desired = EconomyManager.Instance != null ? EconomyManager.Instance.MaxActiveNodes : 64;
            desired = Mathf.Clamp(desired, _scaleIndex >= 3 ? 12 : 30, PoolSize);
            for (int i = 0; i < desired; i++)
                TrySpawnOneNode();

            if (_scaleIndex >= 3)
                EnsureCanopyTruffles(maxActive: 3);
            else
                DeactivateAllRadioactiveShards();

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

        public void SyncRadioactiveShardsForActiveChunks(List<Vector3> activeRuinCenters)
        {
            if (_scaleIndex < 3) return;
            EnsureRadioactiveShardsPool();
            DeactivateAllRadioactiveShards();
            if (activeRuinCenters == null || activeRuinCenters.Count == 0) return;

            int idx = 0;
            for (int r = 0; r < activeRuinCenters.Count; r++)
            {
                Vector3 rc = activeRuinCenters[r];
                int seed = (Mathf.RoundToInt(rc.x) * 73856093) ^ (Mathf.RoundToInt(rc.z) * 19349663) ^ 48271;
                var rng = new System.Random(seed);
                int count = 5 + rng.Next(0, 3); // 5-7 fragmentos en grupos asimétricos (sin collar circular)
                float rCol = Scale3ChunkManager.Instance != null
                    ? Scale3ChunkManager.Instance.GetRuinCollisionRadiusForWorldPos(rc)
                    : 4.5f;

                int clusterCount = rng.Next(2, 4); // 2 o 3 pequeños grupos irregulares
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
                    float dist = rCol + 2.0f + (float)rng.NextDouble() * 8.0f;
                    float wx = Mathf.Clamp(rc.x + Mathf.Cos(ang) * dist, -160f, 160f);
                    float wz = Mathf.Clamp(rc.z + Mathf.Sin(ang) * dist, -160f, 160f);
                    float wy = GroundYAt(wx, wz) + 0.55f;
                    s.active = true;
                    s.ruinCenter = rc;
                    s.homePos = new Vector3(wx, wy, wz);
                    s.respawnCooldown = 0f;
                    s.tf.position = s.homePos;
                    s.go.SetActive(true);
                }
            }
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
                            s.go.SetActive(true);
                        }
                    }
                    continue;
                }

                float bob = Mathf.Sin(t * 3.1f + s.phase) * 0.14f;
                s.tf.position = new Vector3(s.homePos.x, s.homePos.y + bob, s.homePos.z);
                s.tf.Rotate(Vector3.up, dt * 78f, Space.World);

                float dx = pPos.x - s.homePos.x;
                float dz = pPos.z - s.homePos.z;
                if (dx * dx + dz * dz <= absorbR * absorbR)
                {
                    s.active = false;
                    s.respawnCooldown = 35f;
                    s.go.SetActive(false);

                    if (eco != null)
                    {
                        eco.CollectResource(3, s.homePos, collectedByPlayer: true, extraMultiplier: 1.5, isColossalSource: false);
                        eco.AddTechAssimilation(1);
                    }
                    ShockwavePulseEffect.Instance?.SpawnCollectPop(s.homePos, new Color(0.56f, 1.00f, 0.24f, 1f));
                    PrimordiaAudio.Instance?.PlayCanopyTrufflePickup();
                    SpecialPopupRequested?.Invoke(LocalizationManager.Get("popup.radioactive_shard"), s.homePos + Vector3.up * 0.9f, new Color(0.56f, 1.00f, 0.24f, 1f));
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
        }

        /// <summary>
        /// Vortice de Absorcion (Era II): arrastra los nodos en una espiral tangencial que implosiona hacia el avatar.
        /// </summary>
        public void TriggerVortexPulse(Vector3 center, float vortexRadius, float pullPower = 1.0f)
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
                    n.pullSpeed = baseSpeed * Mathf.Lerp(0.85f, 1.35f, dist / Mathf.Max(0.1f, vortexRadius));
                    n.vortexSpiralTimer = 0.95f;
                    n.vortexSpiralSign = 1f;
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

                float maxPlayR = _cfg.playableRadius - 1.2f;
                Vector2 xz = new Vector2(targetPos.x, targetPos.z);
                if (xz.magnitude > maxPlayR)
                {
                    xz = xz.normalized * maxPlayR;
                    targetPos.x = xz.x;
                    targetPos.z = xz.y;
                    targetPos.y = GroundYAt(targetPos.x, targetPos.z) + (_scaleIndex >= 3 ? 0.16f : 0f);
                }

                ConfigureNodeAppearance(free, tier, center);
                free.burstTargetPos = targetPos;
                free.burstSlideTimer = 0.45f;
                free.homePos = targetPos;
            }
        }

        public void SpawnColossusDroppedTruffles(Vector3 center, int count)
        {
            if (_cfg == null || count <= 0) return;
            int clamped = Mathf.Clamp(count, 1, 5);
            for (int c = 0; c < clamped; c++)
            {
                PooledNode free = AcquireFreeNode();
                if (free == null) break;

                float ang = (c / (float)clamped) * Mathf.PI * 2f + UnityEngine.Random.Range(-0.25f, 0.25f);
                float r = UnityEngine.Random.Range(1.8f, 3.8f);
                float tx = center.x + Mathf.Cos(ang) * r;
                float tz = center.z + Mathf.Sin(ang) * r;
                float maxPlayR = _cfg.playableRadius - 1.4f;
                Vector2 xz = new Vector2(tx, tz);
                if (xz.magnitude > maxPlayR)
                {
                    xz = xz.normalized * maxPlayR;
                    tx = xz.x;
                    tz = xz.y;
                }
                Vector3 targetPos = new Vector3(tx, GroundYAt(tx, tz), tz);
                ConfigureNodeAppearance(free, 3, center + Vector3.up * 1.4f);
                free.isColossalGroundDrop = true;
                free.burstTargetPos = targetPos;
                free.burstSlideTimer = 0.52f;
                free.homePos = targetPos;
                free.baseScale = 1.42f;
                free.go.transform.localScale = Vector3.one * free.baseScale;
            }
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
                        EnsureCanopyTruffles(maxActive: 3);
                    }
                }
            }

            SyncSymbioticAllies();
            UpdateNodes(dt, eco);
            UpdateRadioactiveShards(dt, eco);
            UpdateAllies(dt, eco);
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
                        if (n.usingE3Pbr)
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

                    // Animacion de recolectables: en Era III PBR brotan del humus y respiran suavemente sin giro arcade
                    if (!n.isStreaming)
                    {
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
                            float breath = Mathf.Sin(Time.time * 2.2f + n.driftPhase) * 0.04f;
                            n.pbrHolderTf.localScale = new Vector3(
                                bounceScale * (1f - breath * 0.45f),
                                bounceScale * (1f + breath),
                                bounceScale * (1f - breath * 0.45f));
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
                        else
                        {
                            Vector3 step = toDest.normalized * Mathf.Min(dist, n.pullSpeed * dt);
                            if (n.vortexSpiralTimer > 0f)
                            {
                                // Trayectoria en espiral del Vortice: componente tangencial que decae al acercarse
                                n.vortexSpiralTimer = Mathf.Max(0f, n.vortexSpiralTimer - dt);
                                Vector3 flat = new Vector3(toDest.x, 0f, toDest.z).normalized;
                                Vector3 tangent = new Vector3(-flat.z, 0f, flat.x) * n.vortexSpiralSign;
                                float swirl = Mathf.Clamp01(dist / 4.5f) * n.pullSpeed * 0.85f * dt;
                                step += tangent * swirl;
                            }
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
                if (n.pulledByPlayer || n.tier >= 2)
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
            float baseAllySpeed = (eco != null ? eco.MoveSpeed : 6f) * 0.38f * resonanceSpeedMult;
            float allyAbsorbR = Mathf.Max(1.05f, (eco != null ? eco.AbsorptionRadius : 2.4f) * 0.22f);
            float resist = eco != null ? eco.ResistanceFactor : 0f;
            float pullSpeed = (eco != null ? eco.MagnetPullSpeed : 8.5f) * 0.9f;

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
                float allySpeed = baseAllySpeed * (isManta ? 1.15f : (isSpringtail ? 1.18f : 1.0f));

                Transform atf = ally.go.transform;
                if (ally.swarmBiteCooldown > 0f)
                    ally.swarmBiteCooldown = Mathf.Max(0f, ally.swarmBiteCooldown - dt);

                bool hasVenomSwarm = eco != null && eco.HasKeystone("ks_sym_venom_swarm");
                Vector3 swarmTargetPos = Vector3.zero;
                int swarmRegIdx = -1;
                int swarmLevIdx = -1;
                bool attackingMarked = hasVenomSwarm
                    && PredatorManager.Instance != null
                    && PredatorManager.Instance.TryFindSwarmMarkedTarget(atf.position, 18.0f, out swarmTargetPos, out swarmRegIdx, out swarmLevIdx);

                bool era3AfkOrbit = !attackingMarked && _scaleIndex >= 3 && _playerIdleSeconds >= 2.5f && PlayerOrganismController.Instance != null;
                int targetIdx = (attackingMarked || era3AfkOrbit) ? -1 : ally.targetNodeIndex;
                if (attackingMarked || era3AfkOrbit)
                {
                    ally.targetNodeIndex = -1;
                }
                else if (targetIdx < 0 || targetIdx >= _nodes.Count || !_nodes[targetIdx].active || _nodes[targetIdx].pulled)
                {
                    targetIdx = FindNearestNodeForAlly(atf.position, resist);
                    ally.targetNodeIndex = targetIdx;
                }

                Vector3 moveDir;
                if (attackingMarked)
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
                    Vector3 plPos = PlayerOrganismController.Instance.transform.position;
                    float orbitAng = Time.time * 0.95f + i * (Mathf.PI * 2f / Mathf.Max(1, count));
                    Vector3 orbitGoal = plPos + new Vector3(Mathf.Cos(orbitAng) * 3.0f, 0f, Mathf.Sin(orbitAng) * 3.0f);
                    Vector3 toGoal = orbitGoal - atf.position;
                    toGoal.y = 0f;
                    moveDir = toGoal.sqrMagnitude > 0.08f ? toGoal.normalized : ally.wanderDir;
                }
                else if (targetIdx >= 0)
                {
                    Vector3 toNode = _nodes[targetIdx].go.transform.position - atf.position;
                    toNode.y = 0f;
                    float dist = toNode.magnitude;
                    if (dist <= allyAbsorbR)
                    {
                        DetachNode(_nodes[targetIdx], atf, byPlayer: false, pullSpeed);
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
                Vector3 nextPos = atf.position + moveDir * (allySpeed * dt);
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
                    // Era III 7x7 chunks: spawn centrado en el jugador (anillo 12m - 44m, acotado a +-156m)
                    float nearDist = UnityEngine.Random.Range(12.0f, 44.0f);
                    float nearAng = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                    float cx = Mathf.Clamp(playerPos.x + Mathf.Cos(nearAng) * nearDist, -Primordia.Scales.Scale3ChunkManager.WorldSoftBorder, Primordia.Scales.Scale3ChunkManager.WorldSoftBorder);
                    float cz = Mathf.Clamp(playerPos.z + Mathf.Sin(nearAng) * nearDist, -Primordia.Scales.Scale3ChunkManager.WorldSoftBorder, Primordia.Scales.Scale3ChunkManager.WorldSoftBorder);
                    candidate = new Vector3(cx, GroundYAt(cx, cz) + 0.16f, cz);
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
                if (cap == null || !cap.isActive) continue;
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
    }
}
