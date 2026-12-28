using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Primordia.Audio;
using Primordia.Core;
using Primordia.Economy;
using Primordia.Gameplay;
using Primordia.Player;
using Primordia.Visuals;

namespace Primordia.Scales
{
    /// <summary>
    /// Escala 3 - III. Era Micorrizica:
    /// - Terreno PBR opaco (MycelialTerrain.shader) con relieve normal, charcos especulares y Desierto de Ceniza Seca exterior
    /// - Terraforming vivo (barren gris -> musgo verde vivo + venas iluminadas + helechos y esporas)
    /// - Red Micorrizica Viva: 7 Nodos Madre Fungicos conectados por venas luminosas que otorgan +22% velocidad y brotan nutrientes
    /// - Vegetacion reactiva al paso del jugador y de los Leviatanes
    /// </summary>
    public class Scale3MycorrhizalRig : ScaleRig
    {
        public static Scale3MycorrhizalRig Instance { get; private set; }

        [Serializable]
        public sealed class GiantMushroomCapData
        {
            public Vector2 centerXZ;
            public float capTopY;
            public float walkableRadius;
            public bool isActive = true;
            public bool isColossalCanopy;
            public bool isTrampoline;
            public int poolItemIndex = -1;
        }

        public enum Era3PropKind
        {
            GiantMushroom = 0,
            MossyRootArch = 1,
            MossyLog = 2,
            MushroomCluster = 3,
            FernCluster = 4
        }

        public enum Era3PropState
        {
            Intact = 0,
            Collapsing = 1,
            Broken = 2,
            Respawning = 3,
            Crushed = 4,
            Recovering = 5
        }

        private sealed class InteractivePropEntry
        {
            public Era3PropKind kind;
            public Era3PropState state;
            public Transform rootTf;
            public GameObject rootGo;
            public Vector3 baseLocalPos;
            public Quaternion baseLocalRot;
            public Vector3 baseLocalScale;
            public Vector2 worldXZ;
            public float propRadius;
            public Collider[] colliders;
            public int mushroomCapIndex = -1;
            public bool hasObstacleA;
            public Vector3 obstacleA;
            public bool hasObstacleB;
            public Vector3 obstacleB;
            public bool hasObb;
            public OrientedBoxObstacle obb;
            public float stateTimer;
            public float respawnWaitDuration;
            public Vector2 pushDirXZ;
            public float currentCrush01;
        }

        [Serializable]
        public sealed class MotherNodeData
        {
            public Vector3 position;
            public Transform nodeTf;
            public MeshRenderer nodeMr;
            public bool awake;
            public int neighborA = -1;
            public int neighborB = -1;
        }

        [Serializable]
        public sealed class VeinSegmentData
        {
            public int nodeFrom;
            public int nodeTo;
            public LineRenderer[] filaments;
            public Transform pulseOrbTf;
            public MeshRenderer pulseOrbMr;
            public Transform sproutGroup;
            public float pulsePhase;
            public float growthSpawnCooldown;
        }

        [SerializeField] private MeshRenderer terrainRenderer;
        [SerializeField] private Material terrainMaterial;
        [SerializeField] private Material veinMaterial;
        [SerializeField] private ParticleSystem ashEmberParticles;
        [SerializeField] private ParticleSystem livingSporeParticles;
        [SerializeField] private List<Transform> fernClusters = new List<Transform>();
        [SerializeField] private List<GiantMushroomCapData> mushroomCaps = new List<GiantMushroomCapData>();
        [SerializeField] private List<MotherNodeData> motherNodes = new List<MotherNodeData>();
        [SerializeField] private List<VeinSegmentData> veinSegments = new List<VeinSegmentData>();

        private MaterialPropertyBlock _terrainMpb;
        private MaterialPropertyBlock _nodeMpb;
        private MaterialPropertyBlock _orbMpb;
        private float _veinNutrientTimer = 3.5f;
        private bool _networkDiscovered;
        private bool _pbrPropsIntegrated;
        private readonly List<Transform> _rootArchTransforms = new List<Transform>(8);
        private readonly List<InteractivePropEntry> _interactiveProps = new List<InteractivePropEntry>(64);
        private readonly List<Vector3> _staticRockObstacles = new List<Vector3>(16);
        private readonly List<Vector3> _activeObstacles = new List<Vector3>(32);
        private readonly List<OrientedBoxObstacle> _activeObbObstacles = new List<OrientedBoxObstacle>(12);
        [Serializable]
        public struct EraBackdropConfig
        {
            public float ringInnerRadius;
            public float ringOuterRadius;
            public int ringCount;
            public float domeRadius;
            public float domeBottomY;
            public float domeTopY;
            public Color silhouetteColor;
            public Color zenithColor;
            public Color rimColor;
            public Color underGlowColor;
        }

        private ParticleSystem _footstepDustPool;
        private Material _footstepDustMat;
        private Texture2D _footstepDustTex;
        private ParticleSystem _airSporeVolume;
        private Material _airSporeMat;
        private Texture2D _airSporeTex;
        private ParticleSystem _neonSporeFireflies;
        private Material _neonSporeMat;
        private float _neonNodeEmitTimer;
        private bool _neonSporeFirefliesInstalled;
        private Material _backdropRingMat;
        private Material _backdropDomeMat;
        private Mesh _backdropDomeMesh;
        private Mesh _extendedTerrainMesh;
        private Material _motherNodeRuntimeMat;
        private Mesh _motherNodeRingMesh;
        private Material _motherNodeRingMat;
        private Material _motherNodeSporeMat;
        private readonly List<MeshRenderer[]> _pbrMotherNodeRenderers = new List<MeshRenderer[]>(8);
        private readonly List<Transform> _pbrMotherNodeTransforms = new List<Transform>(8);
        private readonly List<float> _pbrMotherNodeSinkOffsets = new List<float>(8);
        private readonly List<float> _motherNodeTrunkRadii = new List<float>(8);
        private readonly List<Transform> _motherNodeRingTransforms = new List<Transform>(8);
        private readonly List<MeshRenderer> _motherNodeRingRenderers = new List<MeshRenderer>(8);
        private readonly List<ParticleSystem> _motherNodeSporeSystems = new List<ParticleSystem>(8);
        private readonly List<ParticleSystem> _motherNodeMistSystems = new List<ParticleSystem>(8);
        private readonly List<ParticleSystem> _motherNodeRainSystems = new List<ParticleSystem>(8);
        private readonly float[] _motherNodeRainBlend = new float[8];
        private readonly float[] _motherNodeRainCooldown = new float[8];
        private Material _motherNodeRainMat;
        private readonly List<Mesh> _motherNodeRingMeshes = new List<Mesh>(8);
        private Material _motherNodeMistMat;

        public const float MotherNodeRainRadius = 15.5f;
        public const float MotherNodeRainCooldownSeconds = 40.0f;
        public float MaxActiveMotherNodeRainBlendDebug { get; private set; }
        public void StartMotherNodeRainCooldown(int nodeIndex)
        {
            if (nodeIndex >= 0 && nodeIndex < _motherNodeRainCooldown.Length)
                _motherNodeRainCooldown[nodeIndex] = MotherNodeRainCooldownSeconds;
        }
        public float GetMotherNodeRainCooldownDebug(int index)
        {
            if (index >= 0 && index < _motherNodeRainCooldown.Length)
                return _motherNodeRainCooldown[index];
            return 0f;
        }
        public void AdvanceMotherNodeRainCooldownForQADebug(int index, float seconds)
        {
            if (index >= 0 && index < _motherNodeRainCooldown.Length && seconds > 0f)
                _motherNodeRainCooldown[index] = Mathf.Max(0f, _motherNodeRainCooldown[index] - seconds);
        }
        public int ActiveMotherNodeRainParticleCountDebug
        {
            get
            {
                int total = 0;
                for (int i = 0; i < _motherNodeRainSystems.Count; i++)
                {
                    if (_motherNodeRainSystems[i] != null && _motherNodeRainSystems[i].gameObject.activeInHierarchy)
                        total += _motherNodeRainSystems[i].particleCount;
                }
                return total;
            }
        }
        private readonly Vector4[] _motherNodeShaderPositions = new Vector4[7];
        private MaterialPropertyBlock _ringMpb;
        private Transform _backdropDomeTf;
        private Vector2 _lastTerrainMeshSnapXZ = new Vector2(99999f, 99999f);
        private bool _extendedTerrainInstalled;
        private bool _backdropInstalled;
        private bool _airSporeVolumeInstalled;
        private Scale3ChunkManager _chunkManager;
        private Mesh _chunkTerrainMesh;
        private Vector3[] _chunkTerrainVerts;
        private Vector3[] _chunkTerrainNormals;
        private Vector2[] _chunkTerrainUVs;
        private float _baseEra3FogDensity = 0.0115f;
        private bool _baseFogCaptured;
        private float _lastRestoredFogRatio = -1f;
        private const int ChunkGridRes = 72;
        private const float ChunkTerrainSpan = 288f;
        private MaterialPropertyBlock _fernMpb;
        private readonly Vector4[] _activeVeinSegs = new Vector4[24];
        private readonly float[] _activeVeinPowers = new float[24];
        private readonly Dictionary<LineRenderer, AnimationCurve> _filamentWidthCurves = new Dictionary<LineRenderer, AnimationCurve>();
        private float[] _veinBaseWidths;
        private float _lastTerraApplied = -1f;
        private float _lastNetRatioApplied = -1f;
        private Color _lastFogColorApplied = new Color(-1f, -1f, -1f, -1f);
        private float _lastAppliedFernScale = -1f;
        private readonly bool[] _dormantNodePainted = new bool[16];

        private sealed class MushroomOcclusionEntry
        {
            public Transform rootTf;
            public Transform visualTf;
            public Vector3 baseVisualLocalPos;
            public Vector3 baseVisualLocalScale;
            public Vector3 capWorldCenter;
            public float capRadius;
            public int interactivePropIndex;
            public float occlude01;
            public bool wasOccluded;
        }

        private readonly List<MushroomOcclusionEntry> _giantMushroomOccluders = new List<MushroomOcclusionEntry>(64);
        private Camera _cachedMainCam;

        public ParticleSystem NeonSporeFirefliesDebug => _neonSporeFireflies;
        public int GiantMushroomOccluderCount => _giantMushroomOccluders.Count;
        public int ActiveOccludedMushroomCountDebug
        {
            get
            {
                int c = 0;
                for (int i = 0; i < _giantMushroomOccluders.Count; i++)
                    if (_giantMushroomOccluders[i].occlude01 > 0.08f) c++;
                return c;
            }
        }

        public int PbrGiantMushroomsCount { get; private set; }
        public int PbrRootArchesCount { get; private set; }
        public int PbrMushroomClustersCount { get; private set; }
        public int PbrMossyLogsCount { get; private set; }
        public int PbrMotherNodesCount { get; private set; }
        public int PbrStratifiedRocksCount { get; private set; }
        public int ProceduralFallbackCount { get; private set; }
        public int BackdropSilhouetteCount { get; private set; }
        public int TransitionFringeCount { get; private set; }
        public bool HasBackdropDome { get; private set; }
        public bool BackdropPanoramaBound { get; private set; }
        public int FlatUnlitBackdropRendererCountDebug { get; private set; }
        public bool HasAirSporeVolume => _airSporeVolume != null && _airSporeVolume.gameObject.activeInHierarchy;
        public bool HasFernOrganicVariationDebug { get; private set; }
        public IReadOnlyList<Transform> RootArchTransforms => _rootArchTransforms;
        public int InteractivePropCount => _interactiveProps.Count;
        public int TotalFootstepDustEmittedDebug { get; private set; }

        public const float VeinSpeedBonusRatio = 0.22f;
        public const float PurifiedSanctuaryRadius = 13.5f;
        private readonly int[] _motherNodePulseAccum = new int[16];
        public bool AreMotherNodesInteractiveForCurrentPathway
        {
            get
            {
                if (ScaleSpaceManager.Instance != null && ScaleSpaceManager.Instance.ActiveScaleIndex < 3)
                    return false;
                return PlayerOrganismController.ResolveEra3Pathway(EconomyManager.Instance) == EvolutionBranch.Symbiotic;
            }
        }
        public IReadOnlyList<GiantMushroomCapData> MushroomCaps => mushroomCaps;

        public int TotalMotherNodes => motherNodes.Count;
        public int AwakeMotherNodeCount
        {
            get
            {
                int c = 0;
                for (int i = 0; i < motherNodes.Count; i++)
                    if (motherNodes[i].awake) c++;
                return c;
            }
        }
        public float ActiveNodeRatio => TotalMotherNodes > 0 ? AwakeMotherNodeCount / (float)TotalMotherNodes : 0f;
        public float CurrentTerraformProgress
        {
            get
            {
                EconomyManager eco = EconomyManager.Instance;
                float ecoProg = eco != null ? eco.MasteryProgressNormalized : 0f;
                return Mathf.Clamp01(ecoProg * 0.65f + ActiveNodeRatio * 0.45f);
            }
        }

        public bool IsPlayerOnLitVeinNow { get; private set; }

        public bool TryGetMushroomCapAt(Vector2 xz, out float capTopY, out int capIndex)
        {
            for (int i = 0; i < mushroomCaps.Count; i++)
            {
                GiantMushroomCapData c = mushroomCaps[i];
                if (c == null || !c.isActive) continue;
                float r = Mathf.Max(0.4f, c.walkableRadius);
                float dx = xz.x - c.centerXZ.x;
                float dz = xz.y - c.centerXZ.y;
                if (dx * dx + dz * dz <= r * r)
                {
                    capTopY = c.capTopY;
                    capIndex = i;
                    return true;
                }
            }
            capTopY = 0f;
            capIndex = -1;
            return false;
        }

        public bool TryGetWalkableCapSurfaceAt(Vector2 xz, float currentPlayerY, float stepTolerance, out GiantMushroomCapData hitCap, out int capIndex)
        {
            hitCap = null;
            capIndex = -1;
            float bestY = float.MinValue;
            for (int i = 0; i < mushroomCaps.Count; i++)
            {
                GiantMushroomCapData c = mushroomCaps[i];
                if (c == null || !c.isActive) continue;
                if (currentPlayerY < c.capTopY - stepTolerance) continue;
                float r = Mathf.Max(0.4f, c.walkableRadius);
                float dx = xz.x - c.centerXZ.x;
                float dz = xz.y - c.centerXZ.y;
                if (dx * dx + dz * dz <= r * r && c.capTopY > bestY)
                {
                    bestY = c.capTopY;
                    hitCap = c;
                    capIndex = i;
                }
            }
            return hitCap != null;
        }

        public Vector3 GetMotherNodePosition(int index)
        {
            if (index < 0 || index >= motherNodes.Count) return Vector3.zero;
            return motherNodes[index].position;
        }

        public float GetMotherNodeTrunkRadius(int index)
        {
            if (index < 0 || index >= _motherNodeTrunkRadii.Count) return 1.65f;
            return _motherNodeTrunkRadii[index];
        }

        public static float ComputeBorderFogFactor01(Vector3 worldPos)
        {
            float boxDist = Mathf.Max(Mathf.Abs(worldPos.x), Mathf.Abs(worldPos.z));
            float t = Mathf.InverseLerp(Scale3ChunkManager.BorderFogStart, Scale3ChunkManager.PlayableHalfExtent, boxDist);
            return t * t * (3f - 2f * t);
        }

        public event Action<int, int> MotherNodeAwakened;

        public void BindRuntimeAssets(
            MeshRenderer terrainMr,
            Material tMat,
            Material vMat,
            ParticleSystem ashPs,
            ParticleSystem sporePs,
            List<Transform> ferns,
            List<MotherNodeData> nodes,
            List<VeinSegmentData> veins,
            List<GiantMushroomCapData> caps = null)
        {
            terrainRenderer = terrainMr;
            terrainMaterial = tMat;
            veinMaterial = vMat;
            ashEmberParticles = ashPs;
            livingSporeParticles = sporePs;
            fernClusters.Clear();
            if (ferns != null) fernClusters.AddRange(ferns);
            mushroomCaps.Clear();
            if (caps != null) mushroomCaps.AddRange(caps);
            motherNodes.Clear();
            if (nodes != null) motherNodes.AddRange(nodes);
            veinSegments.Clear();
            if (veins != null) veinSegments.AddRange(veins);
            RefreshVeinVisuals();
        }

        private void Awake()
        {
            Instance = this;
            _terrainMpb = new MaterialPropertyBlock();
            _nodeMpb = new MaterialPropertyBlock();
            _orbMpb = new MaterialPropertyBlock();
            _ringMpb = new MaterialPropertyBlock();
        }

        private void OnDisable()
        {
            Shader.SetGlobalInt("_PrimordiaActiveVeinCount", 0);
            Shader.SetGlobalInt("_PrimordiaMotherNodeCount", 0);
            Shader.SetGlobalVector("_PrimordiaWorldCenter", Vector4.zero);
        }

        private void OnDestroy()
        {
            Shader.SetGlobalInt("_PrimordiaActiveVeinCount", 0);
            Shader.SetGlobalInt("_PrimordiaMotherNodeCount", 0);
            Shader.SetGlobalVector("_PrimordiaWorldCenter", Vector4.zero);
            if (_footstepDustMat != null) Destroy(_footstepDustMat);
            if (_footstepDustTex != null) Destroy(_footstepDustTex);
            if (_airSporeMat != null) Destroy(_airSporeMat);
            if (_airSporeTex != null) Destroy(_airSporeTex);
            if (_neonSporeMat != null) Destroy(_neonSporeMat);
            if (_backdropRingMat != null) Destroy(_backdropRingMat);
            if (_backdropDomeMat != null) Destroy(_backdropDomeMat);
            if (_backdropDomeMesh != null) Destroy(_backdropDomeMesh);
            if (_extendedTerrainMesh != null) Destroy(_extendedTerrainMesh);
            if (_chunkTerrainMesh != null) Destroy(_chunkTerrainMesh);
            if (_motherNodeRuntimeMat != null) Destroy(_motherNodeRuntimeMat);
            if (_motherNodeRingMesh != null) Destroy(_motherNodeRingMesh);
            if (_motherNodeRingMat != null) Destroy(_motherNodeRingMat);
            if (_motherNodeSporeMat != null) Destroy(_motherNodeSporeMat);
            if (_motherNodeMistMat != null) Destroy(_motherNodeMistMat);
            if (_motherNodeRainMat != null) Destroy(_motherNodeRainMat);
            for (int i = 0; i < _motherNodeRingMeshes.Count; i++)
                if (_motherNodeRingMeshes[i] != null) Destroy(_motherNodeRingMeshes[i]);
            _motherNodeRingMeshes.Clear();
            if (Instance == this)
                Instance = null;
        }

        public bool TryGetNearbyDormantMotherNode(Vector3 playerPos, float maxDist, out float distMeters)
        {
            distMeters = float.MaxValue;
            if (!AreMotherNodesInteractiveForCurrentPathway) return false;
            bool found = false;
            float maxSq = maxDist * maxDist;
            for (int i = 0; i < motherNodes.Count; i++)
            {
                MotherNodeData node = motherNodes[i];
                if (node == null || node.awake) continue;
                float dx = playerPos.x - node.position.x;
                float dz = playerPos.z - node.position.z;
                float dSq = dx * dx + dz * dz;
                if (dSq <= maxSq && dSq < distMeters * distMeters)
                {
                    distMeters = Mathf.Sqrt(dSq);
                    found = true;
                }
            }
            return found;
        }

        public bool IsMotherNodeAwake(int index)
        {
            if (index < 0 || index >= motherNodes.Count) return false;
            return motherNodes[index] != null && motherNodes[index].awake;
        }

        public List<int> ExportPurifiedMotherNodeIndices()
        {
            var list = new List<int>(motherNodes.Count);
            for (int i = 0; i < motherNodes.Count; i++)
                if (motherNodes[i] != null && motherNodes[i].awake)
                    list.Add(i);
            return list;
        }

        public void RestorePurifiedMotherNodeIndices(List<int> indices)
        {
            if (motherNodes == null) return;
            for (int i = 0; i < motherNodes.Count; i++)
                if (motherNodes[i] != null) motherNodes[i].awake = false;
            if (indices != null)
            {
                for (int i = 0; i < indices.Count; i++)
                {
                    int idx = indices[i];
                    if (idx >= 0 && idx < motherNodes.Count && motherNodes[idx] != null)
                        motherNodes[idx].awake = true;
                }
            }
            _lastRestoredFogRatio = -1f;
            RefreshVeinVisuals();
            PushMotherNodesToTerrainShader();
            ApplyEcologicalRestorationFog(ActiveNodeRatio);
            _chunkManager?.RefreshBioluminescenceForRestoration(ActiveNodeRatio, force: true);
        }

        public void PushMotherNodesToTerrainShader()
        {
            int count = Mathf.Min(7, motherNodes != null ? motherNodes.Count : 0);
            for (int i = 0; i < 7; i++)
            {
                if (i < count && motherNodes[i] != null)
                {
                    Vector3 p = motherNodes[i].position;
                    _motherNodeShaderPositions[i] = new Vector4(p.x, p.y, p.z, motherNodes[i].awake ? 2.0f : 1.0f);
                }
                else
                {
                    _motherNodeShaderPositions[i] = Vector4.zero;
                }
            }
            Shader.SetGlobalVectorArray("_PrimordiaMotherNodes", _motherNodeShaderPositions);
            Shader.SetGlobalInt("_PrimordiaMotherNodeCount", count);
        }

        public void ApplyChunkObstaclesAndCaps(
            IReadOnlyList<Vector3> obstacles,
            IReadOnlyList<OrientedBoxObstacle> obbObstacles,
            IReadOnlyList<GiantMushroomCapData> caps)
        {
            _activeObstacles.Clear();
            if (obstacles != null)
                _activeObstacles.AddRange(obstacles);
            _activeObbObstacles.Clear();
            if (obbObstacles != null)
                _activeObbObstacles.AddRange(obbObstacles);
            mushroomCaps.Clear();
            if (caps != null)
                mushroomCaps.AddRange(caps);
            SetConfig(Config, _activeObstacles, _activeObbObstacles);
        }

        private void ApplyEcologicalRestorationFog(float ratio)
        {
            if (!_baseFogCaptured)
            {
                _baseEra3FogDensity = RenderSettings.fogDensity > 0.0005f ? RenderSettings.fogDensity : 0.0115f;
                _baseFogCaptured = true;
            }
            if (Mathf.Abs(ratio - _lastRestoredFogRatio) < 0.002f) return;
            _lastRestoredFogRatio = ratio;
            RenderSettings.fogDensity = _baseEra3FogDensity * Mathf.Lerp(1.0f, 0.68f, Mathf.Clamp01(ratio));
        }

        public override void OnScaleActivated()
        {
            base.OnScaleActivated();
            Instance = this;
            _baseFogCaptured = false;
            _lastRestoredFogRatio = -1f;
            _lastTerrainMeshSnapXZ = new Vector2(99999f, 99999f);
            EnsureExtendedTerrainMesh();
            EnsurePbrBiomePropsIntegrated();
            SyncMotherNodesToSanctuaries();
            PushMotherNodesToTerrainShader();
            EnsureEraBackdropInstalled();
            EnsureAtmosphericSporeVolume();
            EnsureNeonSporeFireflies();
            RefreshVeinVisuals();
            Vector3 pPos = PlayerOrganismController.Instance != null ? PlayerOrganismController.Instance.transform.position : Vector3.zero;
            Shader.SetGlobalVector("_PrimordiaWorldCenter", new Vector4(pPos.x, pPos.z, 1f, Scale3ChunkManager.WorldSoftBorder));
            SyncSlidingTerrainToPlayer(pPos, force: true);
            _chunkManager?.UpdateForPlayerPosition(pPos, forceRefresh: true);
            ApplyEcologicalRestorationFog(ActiveNodeRatio);
        }

        public void SyncSlidingTerrainToPlayer(Vector3 pPos, bool force = false)
        {
            float snapX = Mathf.Round(pPos.x / 48f) * 48f;
            float snapZ = Mathf.Round(pPos.z / 48f) * 48f;
            if (force || Mathf.Abs(snapX - _lastTerrainMeshSnapXZ.x) > 0.1f || Mathf.Abs(snapZ - _lastTerrainMeshSnapXZ.y) > 0.1f)
            {
                _lastTerrainMeshSnapXZ = new Vector2(snapX, snapZ);
                UpdateChunkTerrainMesh(new Vector3(snapX, 0f, snapZ));
            }
            if (_backdropDomeTf != null)
                _backdropDomeTf.position = new Vector3(pPos.x, 0f, pPos.z);
        }

        public void SyncMotherNodesToSanctuaries()
        {
            if (_chunkManager == null) return;
            for (int n = 0; n < motherNodes.Count; n++)
            {
                MotherNodeData node = motherNodes[n];
                if (node == null) continue;
                Vector3 np = _chunkManager.GetSanctuaryWorldPosition(n);
                node.position = np;
                if (node.nodeTf != null && node.nodeTf.gameObject.activeSelf)
                    node.nodeTf.gameObject.SetActive(false);
                if (n < _pbrMotherNodeTransforms.Count && _pbrMotherNodeTransforms[n] != null)
                {
                    float yOff = n < _pbrMotherNodeSinkOffsets.Count ? _pbrMotherNodeSinkOffsets[n] : -0.08f;
                    _pbrMotherNodeTransforms[n].position = new Vector3(np.x, np.y + yOff, np.z);
                }
                if (n < _motherNodeRingTransforms.Count && _motherNodeRingTransforms[n] != null)
                    _motherNodeRingTransforms[n].position = new Vector3(np.x, np.y, np.z);
                if (n < _motherNodeSporeSystems.Count && _motherNodeSporeSystems[n] != null)
                    _motherNodeSporeSystems[n].transform.position = new Vector3(np.x, np.y + 0.35f, np.z);
                if (n < _motherNodeMistSystems.Count && _motherNodeMistSystems[n] != null)
                    _motherNodeMistSystems[n].transform.position = new Vector3(np.x, np.y + 0.45f, np.z);
                if (n < _motherNodeRainSystems.Count && _motherNodeRainSystems[n] != null)
                    _motherNodeRainSystems[n].transform.position = new Vector3(np.x, np.y + 8.5f, np.z);
            }
            PushMotherNodesToTerrainShader();
        }

        public void EnsurePbrBiomePropsIntegrated()
        {
            if (_pbrPropsIntegrated) return;
            _pbrPropsIntegrated = true;

            Era3AssetRegistry reg = Era3AssetRegistry.Load();
            if (reg == null)
            {
                ProceduralFallbackCount = 4;
                return;
            }

            Vector3 savedRigScale = transform.localScale;
            transform.localScale = Vector3.one;

            var pbrContainer = transform.Find("__Era3PbrProps");
            if (pbrContainer == null)
            {
                var go = new GameObject("__Era3PbrProps");
                go.transform.SetParent(transform, false);
                pbrContainer = go.transform;
            }

            float groundBaseY = Config != null ? Config.playPlaneHeight : 0.25f;
            _interactiveProps.Clear();
            _giantMushroomOccluders.Clear();
            _staticRockObstacles.Clear();
            var rng = new System.Random(30329);

            // Recoger hijos procedurales existentes sin destruir la jerarquia serializada
            var oldMushrooms = new List<Transform>(10);
            var oldLogs = new List<Transform>(8);
            var oldRoots = new List<Transform>(8);
            var oldMiniMushrooms = new List<Transform>(24);
            var oldRocks = new List<Transform>(16);

            for (int i = 0; i < transform.childCount; i++)
            {
                Transform ch = transform.GetChild(i);
                string n = ch.name;
                if (n.StartsWith("GiantMushroom_", StringComparison.Ordinal))
                    oldMushrooms.Add(ch);
                else if (n.StartsWith("FallenMossyLog_", StringComparison.Ordinal))
                    oldLogs.Add(ch);
                else if (n.StartsWith("GnarledRoot_", StringComparison.Ordinal))
                    oldRoots.Add(ch);
                else if (n.StartsWith("MiniMushrooms_", StringComparison.Ordinal))
                    oldMiniMushrooms.Add(ch);
                else if (n.StartsWith("StratifiedRock_", StringComparison.Ordinal))
                {
                    oldRocks.Add(ch);
                }
            }

            // En Fase 2 (7x7 Chunks): ocultar props heredados de la arena cerrada y delegar al Scale3ChunkManager pooled
            for (int i = 0; i < oldMushrooms.Count; i++) oldMushrooms[i].gameObject.SetActive(false);
            for (int i = 0; i < oldLogs.Count; i++) oldLogs[i].gameObject.SetActive(false);
            for (int i = 0; i < oldRoots.Count; i++) oldRoots[i].gameObject.SetActive(false);
            for (int i = 0; i < oldMiniMushrooms.Count; i++) oldMiniMushrooms[i].gameObject.SetActive(false);
            for (int i = 0; i < oldRocks.Count; i++) oldRocks[i].gameObject.SetActive(false);
            for (int i = 0; i < fernClusters.Count; i++)
                if (fernClusters[i] != null) fernClusters[i].gameObject.SetActive(false);
            _rootArchTransforms.Clear();
            mushroomCaps.Clear();
            _staticRockObstacles.Clear();
            _interactiveProps.Clear();

            if (_chunkManager == null)
            {
                _chunkManager = GetComponent<Scale3ChunkManager>();
                if (_chunkManager == null) _chunkManager = gameObject.AddComponent<Scale3ChunkManager>();
            }
            _chunkManager.InitializeForRig(this, groundBaseY);

            PbrGiantMushroomsCount = reg.propGiantMushroom != null ? 1 : 0;
            PbrMossyLogsCount = reg.propMossyLog != null ? 1 : 0;
            PbrRootArchesCount = reg.propMossyRootArch != null ? 1 : 0;
            PbrMushroomClustersCount = reg.propMushroomCluster != null ? 1 : 0;
            PbrStratifiedRocksCount = reg.propStratifiedRock != null ? 1 : 0;

            // 5. Nodos Madre PBR colosales (Prop_E3_MotherNode_01, 10.8-12.2m) repartidos en los 7 Santuarios del mundo 7x7
            _pbrMotherNodeRenderers.Clear();
            _pbrMotherNodeTransforms.Clear();
            _pbrMotherNodeSinkOffsets.Clear();
            _motherNodeTrunkRadii.Clear();
            _motherNodeRingTransforms.Clear();
            _motherNodeRingRenderers.Clear();
            _motherNodeSporeSystems.Clear();
            _motherNodeMistSystems.Clear();
            _motherNodeRainSystems.Clear();
            Array.Clear(_motherNodeRainBlend, 0, _motherNodeRainBlend.Length);
            Array.Clear(_motherNodeRainCooldown, 0, _motherNodeRainCooldown.Length);
            EnsureMotherNodeVfxAssets();
            PbrMotherNodesCount = 0;
            if (reg.propMotherNode != null)
            {
                Bounds unitBounds = MeasurePrefabLocalBounds(reg.propMotherNode);
                float unitH = Mathf.Max(0.25f, unitBounds.size.y);
                float unitTrunkR = MeasureLowerTrunkRadius(reg.propMotherNode, unitBounds, 0.24f);

                for (int n = 0; n < motherNodes.Count; n++)
                {
                    MotherNodeData node = motherNodes[n];
                    if (node.nodeTf != null)
                        node.nodeTf.gameObject.SetActive(false);

                    Vector3 np = _chunkManager.GetSanctuaryWorldPosition(n);
                    node.position = np;
                    float targetH = 10.8f + (float)rng.NextDouble() * 1.4f;
                    float uniformScale = targetH / unitH;
                    float yOff = -0.25f - unitBounds.min.y * uniformScale;
                    float gy = np.y + yOff;
                    float yaw = (float)(rng.NextDouble() * 360.0);
                    float trunkR = Mathf.Clamp(unitTrunkR * uniformScale * 0.82f, 1.45f, 2.20f);

                    GameObject inst = Instantiate(reg.propMotherNode, pbrContainer);
                    inst.name = $"PBR_MotherNode_{n}";
                    inst.transform.localScale = Vector3.one * uniformScale;
                    inst.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                    inst.transform.position = new Vector3(np.x, gy, np.z);
                    EnableRealShadows(inst, castShadows: true);

                    Collider[] cols = inst.GetComponentsInChildren<Collider>(true);
                    for (int c = 0; c < cols.Length; c++)
                        if (cols[c] != null) Destroy(cols[c]);

                    MeshRenderer[] mrs = inst.GetComponentsInChildren<MeshRenderer>(true);
                    bool hasBakedEmissive = mrs.Length > 0 && mrs[0] != null && mrs[0].sharedMaterial != null
                        && mrs[0].sharedMaterial.GetTexture("_EmissionMap") != null
                        && mrs[0].sharedMaterial.IsKeywordEnabled("_EMISSION");
                    if (hasBakedEmissive)
                    {
                        if (!mrs[0].sharedMaterial.enableInstancing)
                            mrs[0].sharedMaterial.enableInstancing = true;
                    }
                    else
                    {
                        if (_motherNodeRuntimeMat == null && mrs.Length > 0 && mrs[0] != null && mrs[0].sharedMaterial != null)
                        {
                            _motherNodeRuntimeMat = new Material(mrs[0].sharedMaterial) { enableInstancing = true };
                            Texture emMap = _motherNodeRuntimeMat.GetTexture("_EmissionMap");
                            if (emMap == null)
                                emMap = _motherNodeRuntimeMat.GetTexture("_BaseMap");
                            if (emMap != null)
                                _motherNodeRuntimeMat.SetTexture("_EmissionMap", emMap);
                            _motherNodeRuntimeMat.SetColor("_EmissionColor", new Color(0.18f, 0.42f, 0.56f, 1f));
                            _motherNodeRuntimeMat.EnableKeyword("_EMISSION");
                        }
                        if (_motherNodeRuntimeMat != null)
                        {
                            for (int m = 0; m < mrs.Length; m++)
                                if (mrs[m] != null) mrs[m].sharedMaterial = _motherNodeRuntimeMat;
                        }
                    }
                    _pbrMotherNodeRenderers.Add(mrs);
                    _pbrMotherNodeTransforms.Add(inst.transform);
                    _pbrMotherNodeSinkOffsets.Add(yOff);
                    _motherNodeTrunkRadii.Add(trunkR);
                    AttachMotherNodeSanctuaryVfx(pbrContainer, n, np);
                    SpawnSanctuaryRootMicroMushrooms(pbrContainer, reg, n, np, rng);
                    PbrMotherNodesCount++;
                }
            }
            else
            {
                for (int n = 0; n < motherNodes.Count; n++)
                {
                    if (motherNodes[n].nodeTf != null)
                        motherNodes[n].nodeTf.gameObject.SetActive(false);
                    Vector3 np = _chunkManager.GetSanctuaryWorldPosition(n);
                    motherNodes[n].position = np;
                    _motherNodeTrunkRadii.Add(1.65f);
                    AttachMotherNodeSanctuaryVfx(pbrContainer, n, np);
                    SpawnSanctuaryRootMicroMushrooms(pbrContainer, reg, n, np, rng);
                }
            }

            PushMotherNodesToTerrainShader();
            _chunkManager?.RebuildObstaclesAndCaps();

            transform.localScale = savedRigScale;
            EnsureEraBackdropInstalled();
            EnsureAtmosphericSporeVolume();
            EnsureNeonSporeFireflies();
        }

        private void SpawnSanctuaryRootMicroMushrooms(Transform parent, Era3AssetRegistry reg, int index, Vector3 np, System.Random rng)
        {
            if (reg == null || reg.propMushroomCluster == null) return;
            Bounds mb = MeasurePrefabLocalBounds(reg.propMushroomCluster);
            float unitH = Mathf.Max(0.25f, mb.size.y);
            float groundBaseY = Config != null ? Config.playPlaneHeight : 0.70f;
            var group = new GameObject($"MotherNodeMicroMushrooms_{index}");
            group.transform.SetParent(parent, false);
            group.transform.position = np;

            for (int k = 0; k < 2; k++)
            {
                float ang = (k / 2f) * Mathf.PI * 2f + (float)(rng.NextDouble() * 0.65 - 0.325);
                float dist = Mathf.Lerp(2.15f, 4.35f, (float)rng.NextDouble());
                float wx = np.x + Mathf.Cos(ang) * dist;
                float wz = np.z + Mathf.Sin(ang) * dist;
                float gy = groundBaseY + TerrainRelief.SampleHeight(wx, wz) - 0.04f;
                float targetH = Mathf.Lerp(0.32f, 0.62f, (float)rng.NextDouble());
                float sc = targetH / unitH;

                GameObject cl = Instantiate(reg.propMushroomCluster, group.transform);
                cl.name = $"MN_MicroCluster_{index}_{k}";
                cl.transform.position = new Vector3(wx, gy, wz);
                cl.transform.rotation = Quaternion.Euler(0f, (float)(rng.NextDouble() * 360.0), 0f);
                cl.transform.localScale = Vector3.one * sc;
                Collider[] cols = cl.GetComponentsInChildren<Collider>(true);
                for (int c = 0; c < cols.Length; c++)
                    if (cols[c] != null) Destroy(cols[c]);
                MeshRenderer[] mrs = cl.GetComponentsInChildren<MeshRenderer>(true);
                for (int m = 0; m < mrs.Length; m++)
                {
                    if (mrs[m] == null) continue;
                    mrs[m].shadowCastingMode = ShadowCastingMode.Off;
                    mrs[m].receiveShadows = true;
                    if (mrs[m].sharedMaterial != null && !mrs[m].sharedMaterial.enableInstancing)
                        mrs[m].sharedMaterial.enableInstancing = true;
                }
            }
        }

        private void EnsureMotherNodeVfxAssets()
        {
            if (_motherNodeRingMesh == null)
                _motherNodeRingMesh = ProceduralMeshFactory.CreateShockwaveRingMesh(0.45f, 1.32f, 96);

            if (_motherNodeRingMat == null)
            {
                Shader bioSh = Shader.Find("Primordia/BioInteractiveRing");
                if (bioSh != null)
                {
                    _motherNodeRingMat = new Material(bioSh) { enableInstancing = true };
                    _motherNodeRingMat.SetColor("_BaseColor", new Color(0.14f, 0.96f, 0.88f, 0.92f));
                    _motherNodeRingMat.SetColor("_SecondaryColor", new Color(0.06f, 0.56f, 0.64f, 0.85f));
                    _motherNodeRingMat.SetFloat("_Intensity", 1.48f);
                    _motherNodeRingMat.SetFloat("_PulseSpeed", 2.2f);
                    _motherNodeRingMat.SetFloat("_AwakeFactor", 0f);
                }
                else
                {
                    Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
                    if (unlit != null)
                    {
                        _motherNodeRingMat = new Material(unlit) { enableInstancing = true };
                        _motherNodeRingMat.SetColor("_BaseColor", new Color(0.16f, 0.94f, 0.88f, 0.78f));
                        _motherNodeRingMat.SetFloat("_Surface", 1f);
                        _motherNodeRingMat.SetOverrideTag("RenderType", "Transparent");
                        _motherNodeRingMat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                        _motherNodeRingMat.SetInt("_DstBlend", (int)BlendMode.One);
                        _motherNodeRingMat.SetInt("_ZWrite", 0);
                        _motherNodeRingMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                        _motherNodeRingMat.renderQueue = 3016;
                    }
                }
            }

            if (_motherNodeSporeMat == null || _motherNodeMistMat == null)
            {
                if (_airSporeTex == null)
                {
                    const int sz = 64;
                    _airSporeTex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
                    float half = (sz - 1) * 0.5f;
                    for (int y = 0; y < sz; y++)
                        for (int x = 0; x < sz; x++)
                        {
                            float nx = (x - half) / half;
                            float ny = (y - half) / half;
                            float r2 = nx * nx + ny * ny;
                            float a = r2 < 1f ? Mathf.Exp(-3.4f * r2) * (1f - r2) : 0f;
                            _airSporeTex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                        }
                    _airSporeTex.Apply(false, true);
                }
                Shader psSh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Universal Render Pipeline/Unlit");
                if (psSh != null)
                {
                    if (_motherNodeSporeMat == null)
                    {
                        _motherNodeSporeMat = new Material(psSh);
                        _motherNodeSporeMat.SetTexture("_BaseMap", _airSporeTex);
                        _motherNodeSporeMat.SetColor("_BaseColor", new Color(0.28f, 1.00f, 0.92f, 0.95f));
                        _motherNodeSporeMat.SetFloat("_Surface", 1f);
                        _motherNodeSporeMat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                        _motherNodeSporeMat.SetInt("_DstBlend", (int)BlendMode.One);
                        _motherNodeSporeMat.SetInt("_ZWrite", 0);
                        _motherNodeSporeMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                        _motherNodeSporeMat.renderQueue = 3022;
                    }
                    if (_motherNodeMistMat == null)
                    {
                        _motherNodeMistMat = new Material(psSh);
                        _motherNodeMistMat.SetTexture("_BaseMap", _airSporeTex);
                        _motherNodeMistMat.SetColor("_BaseColor", new Color(0.20f, 0.88f, 0.82f, 0.24f));
                        _motherNodeMistMat.SetFloat("_Surface", 1f);
                        _motherNodeMistMat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                        _motherNodeMistMat.SetInt("_DstBlend", (int)BlendMode.One);
                        _motherNodeMistMat.SetInt("_ZWrite", 0);
                        _motherNodeMistMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                        _motherNodeMistMat.renderQueue = 3012;
                    }
                    if (_motherNodeRainMat == null)
                    {
                        _motherNodeRainMat = new Material(psSh);
                        _motherNodeRainMat.SetTexture("_BaseMap", _airSporeTex);
                        _motherNodeRainMat.SetColor("_BaseColor", Color.white);
                        _motherNodeRainMat.SetFloat("_Surface", 1f);
                        _motherNodeRainMat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                        _motherNodeRainMat.SetInt("_DstBlend", (int)BlendMode.One);
                        _motherNodeRainMat.SetInt("_ZWrite", 0);
                        _motherNodeRainMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                        _motherNodeRainMat.renderQueue = 3024;
                    }
                }
            }
        }

        private Mesh BuildTerrainConformedRingMesh(Vector3 centerWorld, float nominalScale, float innerNorm = 0.45f, float outerNorm = 1.32f, int radialSteps = 6, int segments = 96)
        {
            float groundBaseY = Config != null ? Config.playPlaneHeight : 0.70f;
            float baseCenterY = centerWorld.y;
            int rows = radialSteps + 1;
            int stride = segments + 1;
            var verts = new Vector3[rows * stride];
            var uvs = new Vector2[rows * stride];
            var tris = new int[radialSteps * segments * 6];

            for (int r = 0; r < rows; r++)
            {
                float v = r / (float)radialSteps;
                float radiusWorld = Mathf.Lerp(innerNorm, outerNorm, v) * nominalScale;
                for (int s = 0; s <= segments; s++)
                {
                    float u = s / (float)segments;
                    float ang = u * Mathf.PI * 2f;
                    float cx = Mathf.Cos(ang);
                    float sz = Mathf.Sin(ang);
                    float lx = cx * radiusWorld;
                    float lz = sz * radiusWorld;
                    float terrainY = groundBaseY + TerrainRelief.SampleHeight(centerWorld.x + lx, centerWorld.z + lz);
                    float ly = (terrainY - baseCenterY) + 0.16f;
                    int idx = r * stride + s;
                    verts[idx] = new Vector3(lx / nominalScale, ly, lz / nominalScale);
                    uvs[idx] = new Vector2(u, v);
                }
            }

            int t = 0;
            for (int r = 0; r < radialSteps; r++)
            {
                for (int s = 0; s < segments; s++)
                {
                    int a = r * stride + s;
                    int b = a + 1;
                    int c = a + stride;
                    int d = c + 1;
                    tris[t++] = a; tris[t++] = d; tris[t++] = c;
                    tris[t++] = a; tris[t++] = b; tris[t++] = d;
                }
            }

            var mesh = new Mesh { name = "Mesh_MotherNodeBioRing" };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private void AttachMotherNodeSanctuaryVfx(Transform parent, int index, Vector3 np)
        {
            var ringGo = new GameObject($"MotherNodeRing_{index}");
            ringGo.transform.SetParent(parent, false);
            ringGo.transform.position = new Vector3(np.x, np.y, np.z);
            ringGo.transform.rotation = Quaternion.identity;
            ringGo.transform.localScale = new Vector3(6.9f, 1f, 6.9f);
            Mesh conformedMesh = BuildTerrainConformedRingMesh(np, 6.9f);
            _motherNodeRingMeshes.Add(conformedMesh);
            ringGo.AddComponent<MeshFilter>().sharedMesh = conformedMesh;
            var rmr = ringGo.AddComponent<MeshRenderer>();
            if (_motherNodeRingMat != null) rmr.sharedMaterial = _motherNodeRingMat;
            rmr.shadowCastingMode = ShadowCastingMode.Off;
            rmr.receiveShadows = false;
            _motherNodeRingTransforms.Add(ringGo.transform);
            _motherNodeRingRenderers.Add(rmr);

            // Corona de vapor y micro-esporas alrededor del perimetro completo del anillo
            var sporeGo = new GameObject($"MotherNodeSpores_{index}");
            sporeGo.transform.SetParent(parent, false);
            sporeGo.transform.position = new Vector3(np.x, np.y + 0.35f, np.z);
            var ps = sporeGo.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 20;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.6f, 4.0f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.85f, 1.75f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.32f, 0.72f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.16f, 0.96f, 0.88f, 0.82f),
                new Color(0.28f, 1.00f, 0.62f, 0.65f));
            var em = ps.emission;
            em.enabled = true;
            em.rateOverTime = 6.5f;
            var sh = ps.shape;
            sh.enabled = true;
            sh.shapeType = ParticleSystemShapeType.Circle;
            sh.radius = 6.8f;
            sh.radiusThickness = 0.08f;
            sh.rotation = new Vector3(-90f, 0f, 0f);
            var colLife = ps.colorOverLifetime;
            colLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.85f, 0.25f), new GradientAlphaKey(0f, 1f) });
            colLife.color = grad;
            var pr = sporeGo.GetComponent<ParticleSystemRenderer>();
            if (pr != null)
            {
                pr.shadowCastingMode = ShadowCastingMode.Off;
                pr.receiveShadows = false;
                if (_motherNodeSporeMat != null) pr.sharedMaterial = _motherNodeSporeMat;
            }
            _motherNodeSporeSystems.Add(ps);

            // Bruma baja rasante del Santuario (<= 16 particulas grandes y muy translucidas, sin sombras)
            var mistGo = new GameObject($"MotherNodeMist_{index}");
            mistGo.transform.SetParent(parent, false);
            mistGo.transform.position = new Vector3(np.x, np.y + 0.45f, np.z);
            var mps = mistGo.AddComponent<ParticleSystem>();
            var mMain = mps.main;
            mMain.loop = true;
            mMain.playOnAwake = true;
            mMain.simulationSpace = ParticleSystemSimulationSpace.World;
            mMain.maxParticles = 12;
            mMain.startLifetime = new ParticleSystem.MinMaxCurve(4.2f, 5.8f);
            mMain.startSpeed = new ParticleSystem.MinMaxCurve(0.06f, 0.16f);
            mMain.startSize = new ParticleSystem.MinMaxCurve(2.4f, 3.8f);
            mMain.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.14f, 0.88f, 0.84f, 0.14f),
                new Color(0.22f, 0.96f, 0.68f, 0.10f));
            var mEm = mps.emission;
            mEm.enabled = true;
            mEm.rateOverTime = 2.6f;
            var mSh = mps.shape;
            mSh.enabled = true;
            mSh.shapeType = ParticleSystemShapeType.Circle;
            mSh.radius = 6.2f;
            mSh.radiusThickness = 0.72f;
            mSh.rotation = new Vector3(-90f, 0f, 0f);
            var mColLife = mps.colorOverLifetime;
            mColLife.enabled = true;
            var mGrad = new Gradient();
            mGrad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.82f, 0.30f), new GradientAlphaKey(0.65f, 0.72f), new GradientAlphaKey(0f, 1f) });
            mColLife.color = mGrad;
            var mpr = mistGo.GetComponent<ParticleSystemRenderer>();
            if (mpr != null)
            {
                mpr.shadowCastingMode = ShadowCastingMode.Off;
                mpr.receiveShadows = false;
                if (_motherNodeMistMat != null) mpr.sharedMaterial = _motherNodeMistMat;
            }
            _motherNodeMistSystems.Add(mps);

            // Lluvia suave de brillos azules (#4DC9FF) y plateados (#E4F0FF) exclusiva para Simbiotica cercana (0 PointLights)
            var rainGo = new GameObject($"MotherNodeRain_{index}");
            rainGo.transform.SetParent(parent, false);
            rainGo.transform.position = new Vector3(np.x, np.y + 8.5f, np.z);
            var rps = rainGo.AddComponent<ParticleSystem>();
            var rMain = rps.main;
            rMain.loop = true;
            rMain.playOnAwake = true;
            rMain.simulationSpace = ParticleSystemSimulationSpace.World;
            rMain.maxParticles = 72;
            rMain.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 2.5f);
            rMain.startSpeed = new ParticleSystem.MinMaxCurve(2.8f, 4.4f);
            rMain.startSize = new ParticleSystem.MinMaxCurve(0.16f, 0.34f);
            var rainColorMinMax = new ParticleSystem.MinMaxGradient(
                new Color(0.302f, 0.788f, 1.0f, 0.92f),
                new Color(0.894f, 0.941f, 1.0f, 0.92f));
            rainColorMinMax.mode = ParticleSystemGradientMode.TwoColors;
            rMain.startColor = rainColorMinMax;
            var rEm = rps.emission;
            rEm.enabled = true;
            rEm.rateOverTime = 0f;
            var rSh = rps.shape;
            rSh.enabled = true;
            rSh.shapeType = ParticleSystemShapeType.Circle;
            rSh.radius = 10.2f;
            rSh.radiusThickness = 0.85f;
            rSh.rotation = new Vector3(90f, 0f, 0f);
            var rNoise = rps.noise;
            rNoise.enabled = true;
            rNoise.strength = 0.35f;
            rNoise.frequency = 0.75f;
            rNoise.scrollSpeed = 0.40f;
            var rColLife = rps.colorOverLifetime;
            rColLife.enabled = true;
            var rGrad = new Gradient();
            rGrad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.84f, 0.93f, 1.0f), 0.55f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.95f, 0.18f), new GradientAlphaKey(1.0f, 0.55f), new GradientAlphaKey(0f, 1f) });
            rColLife.color = rGrad;
            var rpr = rainGo.GetComponent<ParticleSystemRenderer>();
            if (rpr != null)
            {
                rpr.shadowCastingMode = ShadowCastingMode.Off;
                rpr.receiveShadows = false;
                if (_motherNodeRainMat != null) rpr.sharedMaterial = _motherNodeRainMat;
            }
            rainGo.SetActive(false);
            _motherNodeRainSystems.Add(rps);
        }

        private static readonly Color[] DesaturatedFernTints =
        {
            new Color(0.24f, 0.31f, 0.17f, 1f),
            new Color(0.18f, 0.26f, 0.15f, 1f),
            new Color(0.30f, 0.32f, 0.18f, 1f),
            new Color(0.16f, 0.22f, 0.14f, 1f),
            new Color(0.26f, 0.29f, 0.18f, 1f)
        };

        private void RegisterFernPropsIfMissing()
        {
            if (_fernMpb == null)
                _fernMpb = new MaterialPropertyBlock();

            for (int i = 0; i < fernClusters.Count; i++)
            {
                Transform f = fernClusters[i];
                if (f == null) continue;
                bool already = false;
                for (int j = 0; j < _interactiveProps.Count; j++)
                {
                    if (_interactiveProps[j].rootTf == f) { already = true; break; }
                }
                if (already) continue;

                float h0 = Mathf.Abs(Mathf.Sin((i + 1) * 12.9898f) * 43758.5453f) % 1f;
                float h1 = Mathf.Abs(Mathf.Sin((i + 1) * 78.233f) * 19341.123f) % 1f;
                float h2 = Mathf.Abs(Mathf.Sin((i + 1) * 39.425f) * 29711.731f) % 1f;

                float sxz = Mathf.Lerp(0.84f, 1.22f, h0);
                float sy = Mathf.Lerp(0.78f, 1.28f, h1);
                Vector3 variedScale = new Vector3(sxz, sy, sxz);
                Quaternion variedRot = Quaternion.Euler(
                    Mathf.Lerp(-5f, 5f, h1),
                    h0 * 360f,
                    Mathf.Lerp(-5f, 5f, h2)) * f.localRotation;

                f.localRotation = variedRot;
                f.localScale = variedScale;

                Color tint = Color.Lerp(
                    DesaturatedFernTints[i % DesaturatedFernTints.Length],
                    DesaturatedFernTints[(i + 2) % DesaturatedFernTints.Length],
                    h2 * 0.55f);
                MeshRenderer[] mrs = f.GetComponentsInChildren<MeshRenderer>(true);
                for (int m = 0; m < mrs.Length; m++)
                {
                    if (mrs[m] == null) continue;
                    _fernMpb.SetColor("_InstanceTint", tint);
                    _fernMpb.SetFloat("_InstanceBoost", 0.0f);
                    _fernMpb.SetFloat("_InstanceEmission", 0.0f);
                    mrs[m].SetPropertyBlock(_fernMpb);
                    mrs[m].shadowCastingMode = ShadowCastingMode.Off;
                    HasFernOrganicVariationDebug = true;
                }

                _interactiveProps.Add(new InteractivePropEntry
                {
                    kind = Era3PropKind.FernCluster,
                    state = Era3PropState.Intact,
                    rootTf = f,
                    rootGo = f.gameObject,
                    baseLocalPos = f.localPosition,
                    baseLocalRot = variedRot,
                    baseLocalScale = variedScale,
                    worldXZ = new Vector2(f.position.x, f.position.z),
                    propRadius = 0.75f,
                    colliders = f.GetComponentsInChildren<Collider>(true)
                });
            }
        }

        private void RebuildActiveObstacles()
        {
            if (_chunkManager != null) return;
            _activeObstacles.Clear();
            _activeObbObstacles.Clear();
            _activeObstacles.AddRange(_staticRockObstacles);

            for (int i = 0; i < _interactiveProps.Count; i++)
            {
                InteractivePropEntry prop = _interactiveProps[i];
                if (prop.state != Era3PropState.Intact) continue;
                if (prop.hasObstacleA) _activeObstacles.Add(prop.obstacleA);
                if (prop.hasObstacleB) _activeObstacles.Add(prop.obstacleB);
                if (prop.hasObb) _activeObbObstacles.Add(prop.obb);
            }

            SetConfig(Config, _activeObstacles, _activeObbObstacles);
        }

        private void SpawnMushroomClusterInstance(
            GameObject prefab,
            Transform parent,
            float unitH,
            float x,
            float z,
            float groundBaseY,
            System.Random rng)
        {
            float gy = groundBaseY + TerrainRelief.SampleHeight(x, z) - 0.03f;
            float targetH = 0.68f + (float)rng.NextDouble() * 0.48f;
            float uniformScale = targetH / unitH;
            float yaw = (float)(rng.NextDouble() * 360.0);

            // Solo rotacion Y en root para que la base de musgo apoye plana y las 5 copas apunten a +Y
            GameObject inst = Instantiate(prefab, parent);
            inst.name = $"PBR_MushroomCluster_{PbrMushroomClustersCount}";
            inst.transform.localPosition = new Vector3(x, gy, z);
            inst.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            inst.transform.localScale = Vector3.one * uniformScale;
            EnableRealShadows(inst, castShadows: false);
            Collider[] mcCols = inst.GetComponentsInChildren<Collider>(true);
            for (int c = 0; c < mcCols.Length; c++)
                if (mcCols[c] != null) Destroy(mcCols[c]);
            _interactiveProps.Add(new InteractivePropEntry
            {
                kind = Era3PropKind.MushroomCluster,
                state = Era3PropState.Intact,
                rootTf = inst.transform,
                rootGo = inst,
                baseLocalPos = inst.transform.localPosition,
                baseLocalRot = inst.transform.localRotation,
                baseLocalScale = inst.transform.localScale,
                worldXZ = new Vector2(x, z),
                propRadius = 0.95f,
                colliders = null
            });
            PbrMushroomClustersCount++;
        }

        private static void ComputeUpperCapCenterAndRadius(GameObject mushroomGo, Bounds wb, out Vector2 centerXZ, out float capRadius)
        {
            centerXZ = new Vector2(wb.center.x, wb.center.z);
            capRadius = Mathf.Clamp(Mathf.Max(wb.extents.x, wb.extents.z) * 0.86f, 1.55f, 3.05f);

            float yCut = wb.min.y + wb.size.y * 0.60f;
            MeshFilter[] mfs = mushroomGo.GetComponentsInChildren<MeshFilter>(true);
            float minX = float.MaxValue, maxX = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
            int cnt = 0;
            for (int i = 0; i < mfs.Length; i++)
            {
                if (mfs[i] == null || mfs[i].sharedMesh == null || !mfs[i].sharedMesh.isReadable) continue;
                Vector3[] v = mfs[i].sharedMesh.vertices;
                Matrix4x4 l2w = mfs[i].transform.localToWorldMatrix;
                for (int k = 0; k < v.Length; k++)
                {
                    Vector3 wp = l2w.MultiplyPoint3x4(v[k]);
                    if (wp.y >= yCut)
                    {
                        cnt++;
                        if (wp.x < minX) minX = wp.x; if (wp.x > maxX) maxX = wp.x;
                        if (wp.z < minZ) minZ = wp.z; if (wp.z > maxZ) maxZ = wp.z;
                    }
                }
            }
            if (cnt > 10)
            {
                centerXZ = new Vector2((minX + maxX) * 0.5f, (minZ + maxZ) * 0.5f);
                capRadius = Mathf.Clamp(Mathf.Max(maxX - minX, maxZ - minZ) * 0.44f, 1.55f, 3.05f);
            }
        }

        private static void ComputeLowerStemCenterAndRadius(GameObject go, Bounds wb, float yFraction, out Vector2 centerXZ, out float radius)
        {
            centerXZ = new Vector2(wb.center.x, wb.center.z);
            radius = Mathf.Max(0.25f, Mathf.Min(wb.extents.x, wb.extents.z) * 0.28f);

            float yCut = wb.min.y + wb.size.y * Mathf.Clamp01(yFraction);
            MeshFilter[] mfs = go.GetComponentsInChildren<MeshFilter>(true);
            float minX = float.MaxValue, maxX = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
            int cnt = 0;
            for (int i = 0; i < mfs.Length; i++)
            {
                if (mfs[i] == null || mfs[i].sharedMesh == null || !mfs[i].sharedMesh.isReadable) continue;
                Vector3[] v = mfs[i].sharedMesh.vertices;
                Matrix4x4 l2w = mfs[i].transform.localToWorldMatrix;
                for (int k = 0; k < v.Length; k++)
                {
                    Vector3 wp = l2w.MultiplyPoint3x4(v[k]);
                    if (wp.y <= yCut)
                    {
                        cnt++;
                        if (wp.x < minX) minX = wp.x; if (wp.x > maxX) maxX = wp.x;
                        if (wp.z < minZ) minZ = wp.z; if (wp.z > maxZ) maxZ = wp.z;
                    }
                }
            }
            if (cnt > 8)
            {
                centerXZ = new Vector2((minX + maxX) * 0.5f, (minZ + maxZ) * 0.5f);
                radius = Mathf.Max(0.20f, Mathf.Max(maxX - minX, maxZ - minZ) * 0.5f);
            }
        }

        private static void EnableRealShadows(GameObject go, bool castShadows)
        {
            Renderer[] rends = go.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < rends.Length; i++)
            {
                if (rends[i] == null) continue;
                rends[i].shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                rends[i].receiveShadows = true;
            }
        }

        private static Bounds MeasurePrefabLocalBounds(GameObject prefab)
        {
            if (prefab == null) return new Bounds(Vector3.zero, Vector3.one);
            GameObject tmp = Instantiate(prefab, new Vector3(0f, -500f, 0f), Quaternion.identity);
            tmp.transform.localScale = Vector3.one;
            Bounds b = ComputeCombinedRendererBounds(tmp);
            b.center -= tmp.transform.position;
            DestroyImmediate(tmp);
            return b;
        }

        private static float MeasureLowerTrunkRadius(GameObject prefab, Bounds unitBounds, float yFraction)
        {
            if (prefab == null) return 0.16f;
            GameObject tmp = Instantiate(prefab, new Vector3(0f, -500f, 0f), Quaternion.identity);
            tmp.transform.localScale = Vector3.one;
            Bounds wb = ComputeCombinedRendererBounds(tmp);
            ComputeLowerStemCenterAndRadius(tmp, wb, yFraction, out _, out float radius);
            DestroyImmediate(tmp);
            return radius;
        }

        private static Bounds ComputeCombinedRendererBounds(GameObject root)
        {
            Renderer[] rends = root.GetComponentsInChildren<Renderer>(true);
            if (rends == null || rends.Length == 0)
                return new Bounds(root.transform.position, Vector3.one);

            Bounds b = rends[0].bounds;
            for (int i = 1; i < rends.Length; i++)
                if (rends[i] != null) b.Encapsulate(rends[i].bounds);
            return b;
        }

        public void ResetNetworkForScale()
        {
            for (int i = 0; i < motherNodes.Count; i++)
                motherNodes[i].awake = false;
            Array.Clear(_motherNodePulseAccum, 0, _motherNodePulseAccum.Length);
            Array.Clear(_motherNodeRainCooldown, 0, _motherNodeRainCooldown.Length);
            _networkDiscovered = false;
            IsPlayerOnLitVeinNow = false;
            RefreshVeinVisuals();
        }

        public bool TryGetNearestMotherNodeProximityForSymbiotic(Vector3 worldPos, float maxRadius, out Vector3 nodeCenter, out float proximity01)
            => TryGetNearestMotherNodeProximityForSymbiotic(worldPos, maxRadius, out nodeCenter, out proximity01, out _);

        public bool TryGetNearestMotherNodeProximityForSymbiotic(Vector3 worldPos, float maxRadius, out Vector3 nodeCenter, out float proximity01, out int nodeIndex)
        {
            nodeCenter = Vector3.zero;
            proximity01 = 0f;
            nodeIndex = -1;
            if (!AreMotherNodesInteractiveForCurrentPathway) return false;
            float bestDist = float.MaxValue;
            float maxSq = maxRadius * maxRadius;
            for (int i = 0; i < motherNodes.Count; i++)
            {
                if (i < _motherNodeRainCooldown.Length && _motherNodeRainCooldown[i] > 0f) continue;
                MotherNodeData node = motherNodes[i];
                if (node == null) continue;
                float dx = worldPos.x - node.position.x;
                float dz = worldPos.z - node.position.z;
                float dSq = dx * dx + dz * dz;
                if (dSq <= maxSq && dSq < bestDist * bestDist)
                {
                    bestDist = Mathf.Sqrt(dSq);
                    nodeCenter = node.position;
                    nodeIndex = i;
                }
            }
            if (nodeIndex < 0 || bestDist > maxRadius) return false;
            proximity01 = Mathf.Clamp01(1f - Mathf.Max(0f, bestDist - 4.0f) / Mathf.Max(0.1f, maxRadius - 4.0f));
            return true;
        }

        public bool IsPositionInPurifiedSanctuary(Vector3 worldPos, out Vector3 sanctuaryCenter, out float sanctuaryRadius)
        {
            sanctuaryCenter = Vector3.zero;
            sanctuaryRadius = PurifiedSanctuaryRadius;
            if (!AreMotherNodesInteractiveForCurrentPathway) return false;
            float rSq = PurifiedSanctuaryRadius * PurifiedSanctuaryRadius;
            for (int i = 0; i < motherNodes.Count; i++)
            {
                MotherNodeData node = motherNodes[i];
                if (node == null || !node.awake) continue;
                float dx = worldPos.x - node.position.x;
                float dz = worldPos.z - node.position.z;
                if (dx * dx + dz * dz <= rSq)
                {
                    sanctuaryCenter = node.position;
                    return true;
                }
            }
            return false;
        }

        public bool AccelerateNearestMotherNodePurification(Vector3 fromPos)
        {
            if (!AreMotherNodesInteractiveForCurrentPathway) return false;
            int bestIdx = -1;
            float bestDist = 32f;
            for (int i = 0; i < motherNodes.Count; i++)
            {
                MotherNodeData node = motherNodes[i];
                if (node == null || node.awake) continue;
                float d = Vector2.Distance(new Vector2(fromPos.x, fromPos.z), new Vector2(node.position.x, node.position.z));
                if (d < bestDist)
                {
                    bestDist = d;
                    bestIdx = i;
                }
            }
            if (bestIdx < 0) return false;
            Vector3 np = motherNodes[bestIdx].position;
            ShockwavePulseEffect.Instance?.EmitOrganicAreaSpores(
                np + Vector3.up * 0.8f, 3.2f,
                PrimordiaPalette.Hex("#1FE0D4"), PrimordiaPalette.SovereignCrest, 10, 1.8f, 4.5f);
            if (bestDist <= 16f)
                return AwakenMotherNode(bestIdx);
            if (bestIdx < _motherNodePulseAccum.Length)
            {
                _motherNodePulseAccum[bestIdx]++;
                if (_motherNodePulseAccum[bestIdx] >= 2)
                {
                    _motherNodePulseAccum[bestIdx] = 0;
                    return AwakenMotherNode(bestIdx);
                }
            }
            return true;
        }

        public int AwakenNodesInRadius(Vector3 worldPos, float radius)
        {
            if (!AreMotherNodesInteractiveForCurrentPathway) return 0;
            int count = 0;
            float rSqr = radius * radius;
            for (int i = 0; i < motherNodes.Count; i++)
            {
                MotherNodeData node = motherNodes[i];
                if (node.awake) continue;
                float dx = worldPos.x - node.position.x;
                float dz = worldPos.z - node.position.z;
                if (dx * dx + dz * dz <= rSqr)
                {
                    if (AwakenMotherNode(i))
                        count++;
                }
            }
            return count;
        }

        public bool AwakenMotherNode(int index)
        {
            if (!AreMotherNodesInteractiveForCurrentPathway) return false;
            if (index < 0 || index >= motherNodes.Count) return false;
            MotherNodeData node = motherNodes[index];
            if (node.awake) return false;

            node.awake = true;
            if (!_networkDiscovered)
            {
                _networkDiscovered = true;
                BiologicalCodex.Discover("g_mycorrhizal_network");
            }

            PrimordiaAudio.Instance?.PlayMotherNodeAwaken();
            PrimordiaAudio.Instance?.PlaySanctuaryBloomChime();
            ShockwavePulseEffect.Instance?.SpawnPulse(node.position, 8.2f);
            ShockwavePulseEffect.Instance?.EmitOrganicAreaSpores(
                node.position + Vector3.up * 0.4f, 4.5f,
                PrimordiaPalette.MycelialVein, PrimordiaPalette.SovereignCrest, 28, 2.5f, 8.5f);

            // Brotar nutrientes ricos alrededor del nodo purificado
            ResourceNodeManager.Instance?.SpawnBurstNodesAround(node.position, 5, minTier: 2, maxTier: 3, spreadRadius: 4.5f);

            ApplyEcologicalRestorationFog(ActiveNodeRatio);
            PushMotherNodesToTerrainShader();
            _chunkManager?.RefreshBioluminescenceForRestoration(ActiveNodeRatio, force: true);
            Primordia.UI.PrimordiaHUD.Instance?.ShowCombatBanner(
                LocalizationManager.Format("era3.banner.node_purified", AwakeMotherNodeCount, TotalMotherNodes),
                PrimordiaPalette.MycelialVein);

            RefreshVeinVisuals();
            MotherNodeAwakened?.Invoke(index, AwakeMotherNodeCount);
            return true;
        }

        private void Update()
        {
            if (!gameObject.activeInHierarchy) return;

            float terra = CurrentTerraformProgress;
            float netRatio = ActiveNodeRatio;

            if (Mathf.Abs(terra - _lastTerraApplied) > 0.001f || Mathf.Abs(netRatio - _lastNetRatioApplied) > 0.001f)
            {
                _lastTerraApplied = terra;
                _lastNetRatioApplied = netRatio;

                // SOLO MaterialPropertyBlock (cero mutacion de Mat_MycelialTerrain.mat en disco)
                if (terrainRenderer != null && _terrainMpb != null)
                {
                    _terrainMpb.SetFloat("_TerraformProgress", terra);
                    _terrainMpb.SetFloat("_ActiveNodeRatio", netRatio);
                    terrainRenderer.SetPropertyBlock(_terrainMpb);
                }

                ApplyEcologicalRestorationFog(netRatio);
                _chunkManager?.RefreshBioluminescenceForRestoration(netRatio);

                if (livingSporeParticles != null)
                {
                    var em = livingSporeParticles.emission;
                    em.rateOverTime = Mathf.Lerp(4f, 36f, terra);
                }
                if (ashEmberParticles != null)
                {
                    var em = ashEmberParticles.emission;
                    em.rateOverTime = Mathf.Lerp(28f, 14f, terra);
                }
            }

            Color fogCol = RenderSettings.fogColor;
            if (fogCol != _lastFogColorApplied)
            {
                _lastFogColorApplied = fogCol;
                if (_backdropRingMat != null) _backdropRingMat.SetColor("_FogColor", fogCol);
                if (_backdropDomeMat != null) _backdropDomeMat.SetColor("_FogColor", fogCol);
            }

            // Pausar animaciones ambientales y consultas de proximidad cuando timeScale == 0 (Pausa/Bichopedia/Modales)
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            bool nodesInteractive = AreMotherNodesInteractiveForCurrentPathway;

            // Actualizar vectores globales de vegetacion reactiva (_PrimordiaBendActor0..2) y chunks 7x7
            PlayerOrganismController player = PlayerOrganismController.Instance;
            Vector3 pPos = player != null ? player.transform.position : Vector3.zero;
            Shader.SetGlobalVector("_PrimordiaWorldCenter", new Vector4(pPos.x, pPos.z, 1f, Scale3ChunkManager.WorldSoftBorder));
            SyncSlidingTerrainToPlayer(pPos);
            _chunkManager?.UpdateForPlayerPosition(pPos);
            if (_airSporeVolume != null)
                _airSporeVolume.transform.position = new Vector3(pPos.x, 4.8f, pPos.z);
            Shader.SetGlobalVector("_PrimordiaBendActor0", new Vector4(pPos.x, pPos.z, player != null ? 2.6f : 0f, player != null && player.IsLeaping ? 0.35f : 1.0f));

            var levBuffer = _sharedActorBuffer;
            levBuffer.Clear();
            PredatorManager.Instance?.GetActiveLeviathanPositions(levBuffer);

            var predBuffer = _sharedPredatorBuffer;
            predBuffer.Clear();
            PredatorManager.Instance?.GetActiveRegularPredatorPositions(predBuffer);

            Vector4 a1 = levBuffer.Count > 0
                ? new Vector4(levBuffer[0].x, levBuffer[0].z, 4.4f, 1.35f)
                : (predBuffer.Count > 0 ? new Vector4(predBuffer[0].x, predBuffer[0].z, 2.2f, 0.9f) : Vector4.zero);
            Vector4 a2 = levBuffer.Count > 1
                ? new Vector4(levBuffer[1].x, levBuffer[1].z, 4.4f, 1.35f)
                : (predBuffer.Count > (levBuffer.Count > 0 ? 0 : 1)
                    ? new Vector4(predBuffer[levBuffer.Count > 0 ? 0 : 1].x, predBuffer[levBuffer.Count > 0 ? 0 : 1].z, 2.2f, 0.9f)
                    : Vector4.zero);
            Shader.SetGlobalVector("_PrimordiaBendActor1", a1);
            Shader.SetGlobalVector("_PrimordiaBendActor2", a2);

            // Crecimiento vivo de helechos con terraformacion e interaccion fisica de props (aplastamiento/rotura/regeneracion)
            float fernScale = Mathf.Lerp(0.42f, 1.35f, terra);
            UpdateInteractiveProps(dt, fernScale);

            // Despertar nodos madre al pasar cerca en modo Jugando (solo Via Simbiotica)
            if (nodesInteractive && player != null && !player.IsRespawning && (PrimordiaGameController.Instance == null || PrimordiaGameController.Instance.Mode == PrimordiaMode.Playing))
            {
                AwakenNodesInRadius(pPos, 6.8f);
                IsPlayerOnLitVeinNow = !player.IsLeaping && IsPositionOnLitVein(pPos);
            }
            else
            {
                IsPlayerOnLitVeinNow = false;
            }

            // Generacion periodica y moderada de nutrientes sobre venas encendidas (no gratuita si el jugador esta inmovil)
            if (AwakeMotherNodeCount > 0 && (PrimordiaGameController.Instance == null || PrimordiaGameController.Instance.Mode == PrimordiaMode.Playing))
            {
                _veinNutrientTimer -= dt;
                if (_veinNutrientTimer <= 0f)
                {
                    _veinNutrientTimer = Mathf.Lerp(24.0f, 15.0f, netRatio);
                    SpawnNutrientAlongLitVein();
                }
            }

            // Actualizar brillo pulsante en nodos madre y venas
            UpdateNodeGlowVisuals();

            // Actualizar esporas/luciernagas azul neon alrededor del jugador y nodos madre despiertos
            UpdateNeonSporeFireflies(dt, pPos);

            // Hundimiento/encogimiento dinamico de hongos eliminado: la altura interior se limita estaticamente al instanciar.
        }

        public void EnsureExtendedTerrainMesh()
        {
            if (_extendedTerrainInstalled) return;
            _extendedTerrainInstalled = true;
            UpdateChunkTerrainMesh(Vector3.zero);
        }

        public void UpdateChunkTerrainMesh(Vector3 centerChunkWorldPos)
        {
            if (terrainRenderer == null) return;
            MeshFilter mf = terrainRenderer.GetComponent<MeshFilter>();
            if (mf == null) return;

            int side = ChunkGridRes + 1;
            int vertCount = side * side;
            if (_chunkTerrainMesh == null)
            {
                _chunkTerrainVerts = new Vector3[vertCount];
                _chunkTerrainNormals = new Vector3[vertCount];
                _chunkTerrainUVs = new Vector2[vertCount];
                var tris = new int[ChunkGridRes * ChunkGridRes * 6];
                int t = 0;
                for (int z = 0; z < ChunkGridRes; z++)
                {
                    for (int x = 0; x < ChunkGridRes; x++)
                    {
                        int i0 = z * side + x;
                        int i1 = i0 + 1;
                        int i2 = i0 + side;
                        int i3 = i2 + 1;
                        tris[t++] = i0; tris[t++] = i2; tris[t++] = i1;
                        tris[t++] = i1; tris[t++] = i2; tris[t++] = i3;
                    }
                }
                _chunkTerrainMesh = new Mesh { name = "Mesh_Era3ChunkTerrain192" };
                _chunkTerrainMesh.MarkDynamic();
                _chunkTerrainMesh.vertices = _chunkTerrainVerts;
                _chunkTerrainMesh.triangles = tris;
                mf.sharedMesh = _chunkTerrainMesh;
            }

            float groundBaseY = Config != null ? Config.playPlaneHeight : 0.70f;
            float halfSpan = ChunkTerrainSpan * 0.5f;
            float cellStep = ChunkTerrainSpan / ChunkGridRes;
            Matrix4x4 worldToLocal = terrainRenderer.transform.worldToLocalMatrix;
            Matrix4x4 normalToLocal = terrainRenderer.transform.localToWorldMatrix.transpose;

            for (int z = 0; z < side; z++)
            {
                float lz = (z / (float)ChunkGridRes) * ChunkTerrainSpan - halfSpan;
                float wz = centerChunkWorldPos.z + lz;
                for (int x = 0; x < side; x++)
                {
                    float lx = (x / (float)ChunkGridRes) * ChunkTerrainSpan - halfSpan;
                    float wx = centerChunkWorldPos.x + lx;
                    float wy = groundBaseY + TerrainRelief.SampleHeight(wx, wz);
                    int idx = z * side + x;
                    _chunkTerrainVerts[idx] = worldToLocal.MultiplyPoint3x4(new Vector3(wx, wy, wz));
                    _chunkTerrainUVs[idx] = new Vector2(wx * 0.05f, wz * 0.05f);
                }
            }

            // Calcular normales por diferencias finitas sobre la grilla ya muestreada (evita 4x SampleHeight extra por vertice)
            float invTwoStep = 1f / (2f * cellStep);
            for (int z = 0; z < side; z++)
            {
                int zPrev = z > 0 ? z - 1 : 0;
                int zNext = z < ChunkGridRes ? z + 1 : ChunkGridRes;
                float dzScale = (z == 0 || z == ChunkGridRes) ? (1f / cellStep) : invTwoStep;
                for (int x = 0; x < side; x++)
                {
                    int xPrev = x > 0 ? x - 1 : 0;
                    int xNext = x < ChunkGridRes ? x + 1 : ChunkGridRes;
                    float dxScale = (x == 0 || x == ChunkGridRes) ? (1f / cellStep) : invTwoStep;
                    float hL = _chunkTerrainVerts[z * side + xPrev].y;
                    float hR = _chunkTerrainVerts[z * side + xNext].y;
                    float hD = _chunkTerrainVerts[zPrev * side + x].y;
                    float hU = _chunkTerrainVerts[zNext * side + x].y;
                    Vector3 nW = new Vector3((hL - hR) * dxScale, 1f, (hD - hU) * dzScale).normalized;
                    _chunkTerrainNormals[z * side + x] = normalToLocal.MultiplyVector(nW).normalized;
                }
            }

            _chunkTerrainMesh.vertices = _chunkTerrainVerts;
            _chunkTerrainMesh.normals = _chunkTerrainNormals;
            _chunkTerrainMesh.uv = _chunkTerrainUVs;
            _chunkTerrainMesh.RecalculateBounds();
        }

        public void EnsureEraBackdropInstalled()
        {
            if (_backdropInstalled) return;
            _backdropInstalled = true;
            EnsureExtendedTerrainMesh();

            Era3AssetRegistry reg = Era3AssetRegistry.Load();
            Shader backdropSh = (reg != null && reg.backdropSilhouetteShader != null)
                ? reg.backdropSilhouetteShader
                : Shader.Find("Primordia/EraBackdropSilhouette");
            if (backdropSh == null) return;

            var cfg = new EraBackdropConfig
            {
                ringInnerRadius = 166f,
                ringOuterRadius = 192f,
                ringCount = 36,
                domeRadius = 360f,
                domeBottomY = -85f,
                domeTopY = 128f,
                silhouetteColor = new Color(0.040f, 0.082f, 0.096f, 1f),
                zenithColor = new Color(0.068f, 0.145f, 0.172f, 1f),
                rimColor = new Color(0.18f, 0.56f, 0.52f, 1f),
                underGlowColor = new Color(0.58f, 0.36f, 0.14f, 1f)
            };

            BuildBackdropDoubleLayer(cfg, backdropSh, reg);
        }

        private static void AnchorBackdropPropToTerrain(
            GameObject inst,
            float px,
            float pz,
            float groundBaseY,
            float probeRadius,
            float sinkDepth,
            float prefabMinY,
            float finalScale)
        {
            float hCenter = TerrainRelief.SampleHeight(px, pz);
            float h0 = TerrainRelief.SampleHeight(px + probeRadius, pz);
            float h1 = TerrainRelief.SampleHeight(px - probeRadius, pz);
            float h2 = TerrainRelief.SampleHeight(px, pz + probeRadius);
            float h3 = TerrainRelief.SampleHeight(px, pz - probeRadius);
            float minH = Mathf.Min(hCenter, Mathf.Min(Mathf.Min(h0, h1), Mathf.Min(h2, h3)));

            float targetY = groundBaseY + minH - sinkDepth - prefabMinY * finalScale;
            inst.transform.localPosition = new Vector3(px, targetY, pz);

            Bounds wb = ComputeCombinedRendererBounds(inst);
            float maxAllowedMinY = groundBaseY + Mathf.Min(minH, hCenter) - Mathf.Min(sinkDepth * 0.55f, 0.55f);
            if (wb.min.y > maxAllowedMinY)
            {
                Vector3 lp = inst.transform.localPosition;
                lp.y -= (wb.min.y - maxAllowedMinY);
                inst.transform.localPosition = lp;
            }
        }

        private void BuildBackdropDoubleLayer(EraBackdropConfig cfg, Shader backdropSh, Era3AssetRegistry reg)
        {
            Vector3 savedScale = transform.localScale;
            transform.localScale = Vector3.one;

            float groundBaseY = Config != null ? Config.playPlaneHeight : 0.70f;
            Color fogCol = RenderSettings.fogColor.a > 0.01f ? RenderSettings.fogColor : new Color(0.17f, 0.36f, 0.40f, 1f);

            // Capa 1: Anillo 3D con paralaje real reutilizando siluetas colosales (3.4x-7.4x) ancladas al relieve real
            if (_backdropRingMat == null)
            {
                _backdropRingMat = new Material(backdropSh) { enableInstancing = true };
                _backdropRingMat.SetFloat("_PanoramaMode", 0f);
                _backdropRingMat.SetColor("_SilhouetteColor", cfg.silhouetteColor);
                _backdropRingMat.SetColor("_FogColor", fogCol);
                _backdropRingMat.SetColor("_RimColor", cfg.rimColor);
                _backdropRingMat.SetFloat("_RimPower", 2.8f);
                _backdropRingMat.SetFloat("_RimStrength", 0.42f);
                _backdropRingMat.SetColor("_UnderGlowColor", cfg.underGlowColor);
                _backdropRingMat.SetFloat("_UnderGlowStrength", 0.38f);
                _backdropRingMat.SetFloat("_FogStartDist", 56f);
                _backdropRingMat.SetFloat("_FogEndDist", 162f);
                _backdropRingMat.SetFloat("_MaxHdr", 1.22f);
            }

            if (reg != null && (reg.propGiantMushroom != null || reg.propMossyRootArch != null))
            {
                var ringContainer = transform.Find("__Era3BackdropRing");
                if (ringContainer == null)
                {
                    var go = new GameObject("__Era3BackdropRing");
                    go.transform.SetParent(transform, false);
                    ringContainer = go.transform;
                }

                Bounds mushBounds = reg.propGiantMushroom != null ? MeasurePrefabLocalBounds(reg.propGiantMushroom) : new Bounds(Vector3.zero, Vector3.one);
                Bounds archBounds = reg.propMossyRootArch != null ? MeasurePrefabLocalBounds(reg.propMossyRootArch) : new Bounds(Vector3.zero, Vector3.one);
                Bounds logBounds = reg.propMossyLog != null ? MeasurePrefabLocalBounds(reg.propMossyLog) : new Bounds(Vector3.zero, Vector3.one);
                Bounds clusterBounds = reg.propMushroomCluster != null ? MeasurePrefabLocalBounds(reg.propMushroomCluster) : new Bounds(Vector3.zero, Vector3.one);

                float mushUnitH = Mathf.Max(0.25f, mushBounds.size.y);
                float archUnitX = Mathf.Max(0.25f, archBounds.size.x);
                float logUnitLen = Mathf.Max(0.25f, Mathf.Max(logBounds.size.z, logBounds.size.x));
                float clusterUnitH = Mathf.Max(0.25f, clusterBounds.size.y);

                var rng = new System.Random(30881);
                var mpb = new MaterialPropertyBlock();
                BackdropSilhouetteCount = 0;
                TransitionFringeCount = 0;

                for (int i = 0; i < cfg.ringCount; i++)
                {
                    bool useArch = reg.propMossyRootArch != null && (reg.propGiantMushroom == null || i % 4 == 3);
                    GameObject srcPrefab = useArch ? reg.propMossyRootArch : reg.propGiantMushroom;
                    if (srcPrefab == null) continue;

                    float bandT = i / (float)Mathf.Max(1, cfg.ringCount - 1);
                    float angle = (i * 2.3999632f) + ((float)rng.NextDouble() - 0.5f) * 0.22f; // golden angle spacing
                    float cosA = Mathf.Cos(angle);
                    float sinA = Mathf.Sin(angle);
                    float boxNorm = Mathf.Max(Mathf.Abs(cosA), Mathf.Abs(sinA));
                    float distToSquare = 1f / Mathf.Max(0.001f, boxNorm);
                    float boxR = Mathf.Lerp(cfg.ringInnerRadius, cfg.ringOuterRadius, bandT) + ((float)rng.NextDouble() - 0.5f) * 10f;
                    boxR = Mathf.Clamp(boxR, 164f, 194f);

                    float scaleMult = Mathf.Lerp(2.0f, 3.5f, (float)rng.NextDouble() * 0.65f + bandT * 0.35f);
                    float baseSizeScale = useArch ? (7.5f / archUnitX) : (3.4f / mushUnitH);
                    float finalScale = baseSizeScale * scaleMult;

                    float px = cosA * distToSquare * boxR;
                    float pz = sinA * distToSquare * boxR;

                    GameObject inst = Instantiate(srcPrefab, ringContainer);
                    inst.name = useArch ? $"BackdropArch_{i}" : $"BackdropMushroom_{i}";
                    inst.transform.localRotation = Quaternion.Euler(
                        ((float)rng.NextDouble() - 0.5f) * 4.0f,
                        (float)(rng.NextDouble() * 360.0),
                        ((float)rng.NextDouble() - 0.5f) * 4.0f);
                    inst.transform.localScale = Vector3.one * finalScale;

                    float sinkDepth = Mathf.Lerp(1.6f, 2.6f, Mathf.InverseLerp(2.0f, 3.5f, scaleMult));
                    float probeRadius = useArch ? (7.5f * scaleMult * 0.42f) : (3.4f * scaleMult * 0.16f);
                    float prefabMinY = useArch ? archBounds.min.y : mushBounds.min.y;
                    AnchorBackdropPropToTerrain(inst, px, pz, groundBaseY, probeRadius, sinkDepth, prefabMinY, finalScale);

                    Collider[] cols = inst.GetComponentsInChildren<Collider>(true);
                    for (int c = 0; c < cols.Length; c++)
                    {
                        if (cols[c] != null) Destroy(cols[c]);
                    }

                    // Conservar materiales PBR URP/Lit reales con GPU Instancing y atenuar emision via MPB (~0.14x) para fusion sombria con la niebla
                    MeshRenderer[] mrs = inst.GetComponentsInChildren<MeshRenderer>(true);
                    for (int m = 0; m < mrs.Length; m++)
                    {
                        if (mrs[m] == null) continue;
                        Material sm = mrs[m].sharedMaterial;
                        if (sm != null && !sm.enableInstancing)
                            sm.enableInstancing = true;
                        Color origEm = (sm != null && sm.HasProperty("_EmissionColor")) ? sm.GetColor("_EmissionColor") : Color.black;
                        mpb.Clear();
                        mpb.SetColor("_EmissionColor", origEm * 0.14f);
                        mpb.SetColor("_BaseColor", new Color(0.36f, 0.46f, 0.48f, 1f));
                        mrs[m].SetPropertyBlock(mpb);
                        mrs[m].shadowCastingMode = ShadowCastingMode.Off;
                        mrs[m].receiveShadows = true;
                    }
                    BackdropSilhouetteCount++;
                }
                FlatUnlitBackdropRendererCountDebug = 0;

                // Franja de transicion interior omitida en Fase 2 (mundo abierto 7x7 chunks ±168m)
                TransitionFringeCount = 0;
            }

            // Capa 2: Cupula / Cilindro Panoramico 360 envolvente (cero vacios negros)
            Texture2D panoTex = reg != null ? reg.backdropPanorama : null;
            if (_backdropDomeMat == null)
            {
                _backdropDomeMat = new Material(backdropSh) { enableInstancing = false };
                _backdropDomeMat.SetFloat("_PanoramaMode", 1f);
                _backdropDomeMat.SetFloat("_UseMirrorU", 1f);
                _backdropDomeMat.SetFloat("_PanoramaRepeats", 2f);
                _backdropDomeMat.SetColor("_SilhouetteColor", cfg.silhouetteColor);
                _backdropDomeMat.SetColor("_FogColor", fogCol);
                _backdropDomeMat.SetColor("_ZenithColor", cfg.zenithColor);
                _backdropDomeMat.SetFloat("_MaxHdr", 1.20f);
                if (panoTex != null)
                {
                    _backdropDomeMat.SetTexture("_BaseMap", panoTex);
                    _backdropDomeMat.SetFloat("_HasPanoramaTex", 1f);
                    BackdropPanoramaBound = true;
                }
                else
                {
                    _backdropDomeMat.SetFloat("_HasPanoramaTex", 0f);
                }
            }

            var domeGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(domeGo.GetComponent<Collider>());
            domeGo.name = "__Era3BackdropDome";
            domeGo.transform.SetParent(transform, false);
            domeGo.transform.localPosition = Vector3.zero;
            domeGo.transform.localRotation = Quaternion.identity;
            domeGo.transform.localScale = Vector3.one;
            _backdropDomeTf = domeGo.transform;

            if (_backdropDomeMesh == null)
                _backdropDomeMesh = CreateEnclosingBackdropDomeMesh(cfg.domeRadius, cfg.domeBottomY, cfg.domeTopY, 64);

            MeshFilter domeMf = domeGo.GetComponent<MeshFilter>();
            if (domeMf != null) domeMf.sharedMesh = _backdropDomeMesh;

            MeshRenderer domeMr = domeGo.GetComponent<MeshRenderer>();
            if (domeMr != null)
            {
                domeMr.sharedMaterial = _backdropDomeMat;
                domeMr.shadowCastingMode = ShadowCastingMode.Off;
                domeMr.receiveShadows = false;
            }
            HasBackdropDome = true;

            transform.localScale = savedScale;
        }

        private static Mesh CreateEnclosingBackdropDomeMesh(float radius, float bottomY, float topY, int radialSegments)
        {
            const int rings = 7;
            float[] ringY = { bottomY, -24f, 0f, 18f, 46f, 74f, topY };
            float[] ringR = { radius * 0.30f, radius * 0.96f, radius, radius, radius * 0.97f, radius * 0.72f, radius * 0.20f };

            int vertRows = rings;
            int stride = radialSegments + 1;
            var verts = new Vector3[vertRows * stride + 2];
            var uvs = new Vector2[verts.Length];

            for (int r = 0; r < vertRows; r++)
            {
                float v = r / (float)(vertRows - 1);
                for (int s = 0; s <= radialSegments; s++)
                {
                    float u = s / (float)radialSegments;
                    float ang = u * Mathf.PI * 2f;
                    int idx = r * stride + s;
                    verts[idx] = new Vector3(Mathf.Cos(ang) * ringR[r], ringY[r], Mathf.Sin(ang) * ringR[r]);
                    uvs[idx] = new Vector2(u, v);
                }
            }

            int bottomCenterIdx = vertRows * stride;
            int topCenterIdx = bottomCenterIdx + 1;
            verts[bottomCenterIdx] = new Vector3(0f, bottomY, 0f);
            verts[topCenterIdx] = new Vector3(0f, topY, 0f);
            uvs[bottomCenterIdx] = new Vector2(0.5f, 0f);
            uvs[topCenterIdx] = new Vector2(0.5f, 1f);

            var tris = new List<int>((vertRows - 1) * radialSegments * 6 + radialSegments * 6);
            for (int r = 0; r < vertRows - 1; r++)
            {
                for (int s = 0; s < radialSegments; s++)
                {
                    int i0 = r * stride + s;
                    int i1 = i0 + 1;
                    int i2 = (r + 1) * stride + s;
                    int i3 = i2 + 1;

                    // Inward-facing winding
                    tris.Add(i0); tris.Add(i1); tris.Add(i2);
                    tris.Add(i1); tris.Add(i3); tris.Add(i2);
                }
            }

            // Cap bottom abyss and zenith dome (inward-facing)
            for (int s = 0; s < radialSegments; s++)
            {
                int b0 = s;
                int b1 = s + 1;
                tris.Add(bottomCenterIdx); tris.Add(b1); tris.Add(b0);

                int t0 = (vertRows - 1) * stride + s;
                int t1 = t0 + 1;
                tris.Add(topCenterIdx); tris.Add(t0); tris.Add(t1);
            }

            var mesh = new Mesh { name = "Mesh_Era3BackdropDome" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        public void EnsureAtmosphericSporeVolume()
        {
            if (_airSporeVolumeInstalled) return;
            _airSporeVolumeInstalled = true;

            if (_airSporeTex == null)
            {
                const int sz = 64;
                _airSporeTex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
                float half = (sz - 1) * 0.5f;
                for (int y = 0; y < sz; y++)
                {
                    for (int x = 0; x < sz; x++)
                    {
                        float nx = (x - half) / half;
                        float ny = (y - half) / half;
                        float r2 = nx * nx + ny * ny;
                        float a = r2 < 1f ? Mathf.Exp(-3.4f * r2) * (1f - r2) : 0f;
                        _airSporeTex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                    }
                }
                _airSporeTex.Apply(false, true);
            }

            if (_airSporeMat == null)
            {
                Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                if (sh == null) sh = Shader.Find("Universal Render Pipeline/Unlit");
                if (sh != null)
                {
                    _airSporeMat = new Material(sh);
                    _airSporeMat.SetTexture("_BaseMap", _airSporeTex);
                    _airSporeMat.SetColor("_BaseColor", Color.white);
                    _airSporeMat.SetFloat("_Surface", 1f);
                    _airSporeMat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                    _airSporeMat.SetInt("_DstBlend", (int)BlendMode.One);
                    _airSporeMat.SetInt("_ZWrite", 0);
                    _airSporeMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    _airSporeMat.renderQueue = 3020;
                }
            }

            var go = new GameObject("__Era3AirSporeVolume");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 4.8f, 0f);
            _airSporeVolume = go.AddComponent<ParticleSystem>();

            var main = _airSporeVolume.main;
            main.loop = true;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 65;
            main.startLifetime = new ParticleSystem.MinMaxCurve(6.0f, 10.0f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.08f, 0.24f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.30f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.88f, 0.68f, 0.26f, 0.44f),
                new Color(0.20f, 0.85f, 0.68f, 0.40f));

            var em = _airSporeVolume.emission;
            em.enabled = true;
            em.rateOverTime = 7f;

            var shape = _airSporeVolume.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(76f, 11f, 76f);

            var noise = _airSporeVolume.noise;
            noise.enabled = true;
            noise.strength = 0.35f;
            noise.frequency = 0.22f;

            var colLife = _airSporeVolume.colorOverLifetime;
            colLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.65f, 0.25f), new GradientAlphaKey(0.55f, 0.72f), new GradientAlphaKey(0f, 1f) });
            colLife.color = grad;

            var pr = go.GetComponent<ParticleSystemRenderer>();
            if (pr != null && _airSporeMat != null)
                pr.sharedMaterial = _airSporeMat;

            _airSporeVolume.Play();
        }

        public void EnsureNeonSporeFireflies()
        {
            if (_neonSporeFirefliesInstalled && _neonSporeFireflies != null)
                return;
            _neonSporeFirefliesInstalled = true;

            if (_airSporeTex == null)
            {
                const int sz = 64;
                _airSporeTex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
                float half = (sz - 1) * 0.5f;
                for (int y = 0; y < sz; y++)
                {
                    for (int x = 0; x < sz; x++)
                    {
                        float nx = (x - half) / half;
                        float ny = (y - half) / half;
                        float r2 = nx * nx + ny * ny;
                        float a = r2 < 1f ? Mathf.Exp(-3.8f * r2) * (1f - r2) : 0f;
                        _airSporeTex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                    }
                }
                _airSporeTex.Apply(false, true);
            }

            if (_neonSporeMat == null)
            {
                Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                if (sh == null) sh = Shader.Find("Universal Render Pipeline/Unlit");
                if (sh != null)
                {
                    _neonSporeMat = new Material(sh);
                    _neonSporeMat.SetTexture("_BaseMap", _airSporeTex);
                    _neonSporeMat.SetColor("_BaseColor", new Color(1.45f, 1.45f, 1.45f, 1f));
                    _neonSporeMat.SetFloat("_Surface", 1f);
                    _neonSporeMat.SetFloat("_Blend", 2f);
                    _neonSporeMat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                    _neonSporeMat.SetInt("_DstBlend", (int)BlendMode.One);
                    _neonSporeMat.SetInt("_ZWrite", 0);
                    _neonSporeMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    _neonSporeMat.renderQueue = 3025;
                }
            }

            var go = new GameObject("__Era3NeonSporeFireflies");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 1.15f, 0f);
            _neonSporeFireflies = go.AddComponent<ParticleSystem>();

            var main = _neonSporeFireflies.main;
            main.loop = true;
            main.playOnAwake = true;
            main.prewarm = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 52;
            main.startLifetime = new ParticleSystem.MinMaxCurve(4.0f, 6.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.06f, 0.20f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.11f, 0.24f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.157f, 0.847f, 1.0f, 0.82f),
                new Color(0.094f, 0.596f, 1.0f, 0.72f));

            var em = _neonSporeFireflies.emission;
            em.enabled = true;
            em.rateOverTime = 7.5f;

            var shape = _neonSporeFireflies.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(28f, 1.4f, 28f);

            var vel = _neonSporeFireflies.velocityOverLifetime;
            vel.enabled = true;
            vel.x = 0f;
            vel.y = 0.16f;
            vel.z = 0f;

            var noise = _neonSporeFireflies.noise;
            noise.enabled = true;
            noise.strength = 0.28f;
            noise.frequency = 0.35f;

            var colLife = _neonSporeFireflies.colorOverLifetime;
            colLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.85f, 0.22f), new GradientAlphaKey(0.68f, 0.74f), new GradientAlphaKey(0f, 1f) });
            colLife.color = new ParticleSystem.MinMaxGradient(grad);

            var pr = go.GetComponent<ParticleSystemRenderer>();
            if (pr != null)
            {
                pr.shadowCastingMode = ShadowCastingMode.Off;
                pr.receiveShadows = false;
                if (_neonSporeMat != null)
                    pr.sharedMaterial = _neonSporeMat;
            }

            _neonSporeFireflies.Play();
        }

        private void UpdateNeonSporeFireflies(float dt, Vector3 playerPos)
        {
            if (_neonSporeFireflies == null) return;

            if (_cachedMainCam == null || !_cachedMainCam.isActiveAndEnabled)
                _cachedMainCam = Camera.main;

            Vector3 followPos = playerPos.sqrMagnitude < 4000000f
                ? playerPos
                : (_cachedMainCam != null ? _cachedMainCam.transform.position : Vector3.zero);
            float groundBaseY = Config != null ? Config.playPlaneHeight : 0.70f;
            float gy = groundBaseY + TerrainRelief.SampleHeight(followPos.x, followPos.z) + 1.05f;
            _neonSporeFireflies.transform.position = new Vector3(followPos.x, gy, followPos.z);

            float netRatio = ActiveNodeRatio;
            var fireflyEm = _neonSporeFireflies.emission;
            fireflyEm.rateOverTime = Mathf.Lerp(7.5f, 18.5f, netRatio);

            if (motherNodes.Count == 0 || _neonSporeFireflies.particleCount >= 52)
                return;

            _neonNodeEmitTimer -= dt;
            if (_neonNodeEmitTimer > 0f)
                return;
            _neonNodeEmitTimer = Mathf.Lerp(0.42f, 0.16f, netRatio);

            int startIdx = UnityEngine.Random.Range(0, motherNodes.Count);
            for (int k = 0; k < motherNodes.Count; k++)
            {
                int idx = (startIdx + k) % motherNodes.Count;
                MotherNodeData node = motherNodes[idx];
                if (node == null || !node.awake) continue;

                float ang = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                float rad = UnityEngine.Random.Range(0.45f, 2.25f);
                Vector3 emitPos = node.position + new Vector3(Mathf.Cos(ang) * rad, UnityEngine.Random.Range(0.35f, 1.35f), Mathf.Sin(ang) * rad);
                var ep = new ParticleSystem.EmitParams
                {
                    position = emitPos,
                    velocity = new Vector3(Mathf.Cos(ang + 1.2f) * 0.14f, UnityEngine.Random.Range(0.28f, 0.56f), Mathf.Sin(ang + 1.2f) * 0.14f),
                    startSize = UnityEngine.Random.Range(0.15f, 0.27f),
                    startLifetime = UnityEngine.Random.Range(3.6f, 5.4f),
                    startColor = Color.Lerp(
                        new Color(0.122f, 0.878f, 0.831f, 0.90f),
                        new Color(0.204f, 0.961f, 0.698f, 0.82f),
                        UnityEngine.Random.value * (0.4f + 0.6f * netRatio))
                };
                _neonSporeFireflies.Emit(ep, 1);
                break;
            }
        }

        private void RegisterGiantMushroomOccluder(GameObject inst, Bounds worldBounds, float capRadius, int interactivePropIndex)
        {
            // Desactivado intencionalmente: ningun hongo debe hundirse ni encogerse al acercarse jugador o camara.
        }

        private void UpdateGiantMushroomCameraOcclusion(float dt, Vector3 playerPos)
        {
            // Desactivado intencionalmente: los hongos mantienen localScale y localPosition.y 100% constantes.
        }

        private static readonly List<Vector3> _sharedActorBuffer = new List<Vector3>(4);
        private static readonly List<Vector3> _sharedPredatorBuffer = new List<Vector3>(12);

        public void EmitFootstepDust(Vector3 worldPos, bool heavy = false)
        {
            EnsureFootstepDustPool();
            if (_footstepDustPool == null) return;

            float groundBaseY = Config != null ? Config.playPlaneHeight : 0.25f;
            float gy = groundBaseY + TerrainRelief.SampleHeight(worldPos.x, worldPos.z) + 0.05f;
            Vector3 emitOrigin = new Vector3(worldPos.x, gy, worldPos.z);

            int count = heavy ? 5 : 2;
            float baseSize = heavy ? 0.62f : 0.24f;
            for (int i = 0; i < count; i++)
            {
                Color c = (i % 3 == 0)
                    ? (heavy ? PrimordiaPalette.Leviathan3Glow : PrimordiaPalette.MycelialVein)
                    : PrimordiaPalette.Hex(heavy ? "#5C4730" : "#7A6347");
                c.a = heavy ? 0.62f : 0.45f;

                var ep = new ParticleSystem.EmitParams
                {
                    position = emitOrigin + UnityEngine.Random.insideUnitSphere * (heavy ? 0.35f : 0.14f),
                    velocity = new Vector3(UnityEngine.Random.Range(-1.3f, 1.3f), UnityEngine.Random.Range(0.45f, heavy ? 1.85f : 1.1f), UnityEngine.Random.Range(-1.3f, 1.3f)),
                    startSize = UnityEngine.Random.Range(baseSize * 0.75f, baseSize * 1.35f),
                    startLifetime = UnityEngine.Random.Range(0.32f, heavy ? 0.72f : 0.48f),
                    startColor = c
                };
                _footstepDustPool.Emit(ep, 1);
            }
            TotalFootstepDustEmittedDebug += count;
        }

        private void EnsureFootstepDustPool()
        {
            if (_footstepDustPool != null) return;

            if (_footstepDustTex == null)
            {
                const int sz = 64;
                _footstepDustTex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
                float half = (sz - 1) * 0.5f;
                for (int y = 0; y < sz; y++)
                {
                    for (int x = 0; x < sz; x++)
                    {
                        float nx = (x - half) / half;
                        float ny = (y - half) / half;
                        float r2 = nx * nx + ny * ny;
                        float a = r2 < 1f ? Mathf.Pow(1f - r2, 2.2f) : 0f;
                        _footstepDustTex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                    }
                }
                _footstepDustTex.Apply(false, true);
            }

            if (_footstepDustMat == null)
            {
                Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                if (sh == null) sh = Shader.Find("Universal Render Pipeline/Unlit");
                if (sh != null)
                {
                    _footstepDustMat = new Material(sh);
                    _footstepDustMat.SetTexture("_BaseMap", _footstepDustTex);
                    _footstepDustMat.SetColor("_BaseColor", Color.white);
                    _footstepDustMat.SetFloat("_Surface", 1f);
                    _footstepDustMat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                    _footstepDustMat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                    _footstepDustMat.SetInt("_ZWrite", 0);
                    _footstepDustMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    _footstepDustMat.renderQueue = 3015;
                }
            }

            var go = new GameObject("__Era3FootstepDustPool");
            go.transform.SetParent(transform, false);
            _footstepDustPool = go.AddComponent<ParticleSystem>();
            _footstepDustPool.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = _footstepDustPool.main;
            main.playOnAwake = false;
            main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 320;
            main.gravityModifier = 0.25f;

            var em = _footstepDustPool.emission;
            em.enabled = false;

            var szLife = _footstepDustPool.sizeOverLifetime;
            szLife.enabled = true;
            szLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.55f), new Keyframe(0.45f, 1.15f), new Keyframe(1f, 1.45f)));

            var colLife = _footstepDustPool.colorOverLifetime;
            colLife.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.85f, 0.16f), new GradientAlphaKey(0f, 1f) });
            colLife.color = g;

            var pr = go.GetComponent<ParticleSystemRenderer>();
            if (pr != null && _footstepDustMat != null)
                pr.sharedMaterial = _footstepDustMat;
        }

        public void ProcessColossusInteractionAt(Vector3 colossusPos, float colossusRadius = 3.6f)
        {
            Vector2 cXZ = new Vector2(colossusPos.x, colossusPos.z);
            for (int i = 0; i < _interactiveProps.Count; i++)
            {
                InteractivePropEntry prop = _interactiveProps[i];
                if (prop.rootTf == null) continue;

                float dx = cXZ.x - prop.worldXZ.x;
                float dz = cXZ.y - prop.worldXZ.y;
                float distSq = dx * dx + dz * dz;

                if (prop.kind == Era3PropKind.GiantMushroom || prop.kind == Era3PropKind.MossyRootArch || prop.kind == Era3PropKind.MossyLog)
                {
                    if (prop.state != Era3PropState.Intact) continue;
                    float hitR = colossusRadius + prop.propRadius * 0.65f;
                    if (distSq <= hitR * hitR)
                        TriggerRigidPropBreak(prop, colossusPos);
                }
                else
                {
                    float hitR = colossusRadius + prop.propRadius;
                    if (distSq <= hitR * hitR)
                        TriggerFlexiblePropCrush(prop, colossusPos);
                }
            }
        }

        public void CrushFlexiblePropsAt(Vector3 actorPos, float impactRadius)
        {
            Vector2 aXZ = new Vector2(actorPos.x, actorPos.z);
            for (int i = 0; i < _interactiveProps.Count; i++)
            {
                InteractivePropEntry prop = _interactiveProps[i];
                if (prop.rootTf == null) continue;
                if (prop.kind != Era3PropKind.MushroomCluster && prop.kind != Era3PropKind.FernCluster) continue;

                float hitR = impactRadius + prop.propRadius;
                float dx = aXZ.x - prop.worldXZ.x;
                float dz = aXZ.y - prop.worldXZ.y;
                if (dx * dx + dz * dz <= hitR * hitR)
                    TriggerFlexiblePropCrush(prop, actorPos);
            }
        }

        public void TickInteractivePropsDebug(float dt)
        {
            float fernScale = Mathf.Lerp(0.42f, 1.35f, CurrentTerraformProgress);
            UpdateInteractiveProps(dt, fernScale);
        }

        public bool TryGetInteractivePropDebug(
            Era3PropKind kind,
            int indexWithinKind,
            out Transform tf,
            out Era3PropState state,
            out Vector3 worldPos,
            out bool anyColliderEnabled,
            out int capIndex)
        {
            int seen = 0;
            for (int i = 0; i < _interactiveProps.Count; i++)
            {
                InteractivePropEntry p = _interactiveProps[i];
                if (p.kind != kind) continue;
                if (seen == indexWithinKind)
                {
                    tf = p.rootTf;
                    state = p.state;
                    worldPos = p.rootTf != null ? p.rootTf.position : new Vector3(p.worldXZ.x, 0f, p.worldXZ.y);
                    capIndex = p.mushroomCapIndex;
                    anyColliderEnabled = false;
                    if (p.colliders != null)
                    {
                        for (int c = 0; c < p.colliders.Length; c++)
                        {
                            if (p.colliders[c] != null && p.colliders[c].enabled)
                            {
                                anyColliderEnabled = true;
                                break;
                            }
                        }
                    }
                    return true;
                }
                seen++;
            }
            tf = null;
            state = Era3PropState.Intact;
            worldPos = Vector3.zero;
            anyColliderEnabled = false;
            capIndex = -1;
            return false;
        }

        private void TriggerRigidPropBreak(InteractivePropEntry prop, Vector3 actorPos)
        {
            prop.state = Era3PropState.Collapsing;
            prop.stateTimer = 0.45f;
            prop.respawnWaitDuration = UnityEngine.Random.Range(20f, 28f);

            Vector2 away = prop.worldXZ - new Vector2(actorPos.x, actorPos.z);
            prop.pushDirXZ = away.sqrMagnitude > 0.0001f ? away.normalized : Vector2.up;

            SetPropCollidersEnabled(prop, false);

            if (prop.kind == Era3PropKind.GiantMushroom && prop.mushroomCapIndex >= 0 && prop.mushroomCapIndex < mushroomCaps.Count)
            {
                mushroomCaps[prop.mushroomCapIndex].isActive = false;
                ResourceNodeManager.Instance?.OnMushroomCapBroken(prop.mushroomCapIndex);
            }

            RebuildActiveObstacles();

            PlayerOrganismController pl = PlayerOrganismController.Instance;
            float distPl = pl != null
                ? Vector2.Distance(new Vector2(pl.transform.position.x, pl.transform.position.z), prop.worldXZ)
                : 0f;
            float atten = pl != null ? Mathf.Clamp01(1f - distPl / 36f) : 1f;
            PrimordiaAudio.Instance?.PlayPropCrush(Mathf.Max(0.35f, atten));

            Vector3 burstPos = prop.rootTf != null ? prop.rootTf.position + Vector3.up * 0.65f : new Vector3(prop.worldXZ.x, 0.8f, prop.worldXZ.y);
            ShockwavePulseEffect.Instance?.EmitOrganicAreaSpores(
                burstPos,
                Mathf.Clamp(prop.propRadius * 0.75f, 1.0f, 2.6f),
                PrimordiaPalette.Hex("#6B4E35"),
                PrimordiaPalette.Leviathan3Moss,
                22,
                2.2f,
                7.2f);
        }

        private void TriggerFlexiblePropCrush(InteractivePropEntry prop, Vector3 actorPos)
        {
            bool newlyCrushed = prop.state != Era3PropState.Crushed;
            prop.state = Era3PropState.Crushed;
            prop.stateTimer = UnityEngine.Random.Range(6.0f, 9.0f);

            Vector2 away = prop.worldXZ - new Vector2(actorPos.x, actorPos.z);
            prop.pushDirXZ = away.sqrMagnitude > 0.0001f ? away.normalized : Vector2.up;

            if (newlyCrushed)
            {
                Vector3 burstPos = prop.rootTf != null ? prop.rootTf.position + Vector3.up * 0.25f : new Vector3(prop.worldXZ.x, 0.4f, prop.worldXZ.y);
                ShockwavePulseEffect.Instance?.EmitOrganicAreaSpores(
                    burstPos,
                    0.85f,
                    PrimordiaPalette.Leviathan3Glow,
                    PrimordiaPalette.Hex("#7A6845"),
                    8,
                    1.2f,
                    3.8f);
            }
        }

        private static void SetPropCollidersEnabled(InteractivePropEntry prop, bool enabled)
        {
            if (prop.colliders == null) return;
            for (int c = 0; c < prop.colliders.Length; c++)
            {
                if (prop.colliders[c] != null)
                    prop.colliders[c].enabled = enabled;
            }
        }

        private bool IsAnyLeviathanNearProp(InteractivePropEntry prop, float extraClearance)
        {
            float r = prop.propRadius + extraClearance;
            float rSq = r * r;
            for (int l = 0; l < _sharedActorBuffer.Count; l++)
            {
                Vector3 lp = _sharedActorBuffer[l];
                float dx = lp.x - prop.worldXZ.x;
                float dz = lp.z - prop.worldXZ.y;
                if (dx * dx + dz * dz <= rSq)
                    return true;
            }
            return false;
        }

        private void UpdateInteractiveProps(float dt, float fernTerraScale)
        {
            RegisterFernPropsIfMissing();

            _sharedActorBuffer.Clear();
            PredatorManager.Instance?.GetActiveLeviathanPositions(_sharedActorBuffer);
            for (int l = 0; l < _sharedActorBuffer.Count; l++)
                ProcessColossusInteractionAt(_sharedActorBuffer[l], 3.6f);

            _sharedPredatorBuffer.Clear();
            PredatorManager.Instance?.GetActiveRegularPredatorPositions(_sharedPredatorBuffer);

            PlayerOrganismController pl = PlayerOrganismController.Instance;
            if (pl != null && pl.IsDashing)
                CrushFlexiblePropsAt(pl.transform.position, 1.65f);

            bool obstaclesDirty = false;
            float clampedDt = Mathf.Max(0f, dt);
            float windT = Time.time;

            bool fernScaleDirty = Mathf.Abs(fernTerraScale - _lastAppliedFernScale) > 0.002f;
            if (fernScaleDirty)
                _lastAppliedFernScale = fernTerraScale;

            for (int i = 0; i < _interactiveProps.Count; i++)
            {
                InteractivePropEntry prop = _interactiveProps[i];
                if (prop.rootTf == null) continue;

                if (prop.state == Era3PropState.Intact)
                {
                    // GiantMushrooms llevan colliders: no rotar su root cada frame (evita re-sincronizacion PhysX cada frame)
                    if (prop.kind == Era3PropKind.GiantMushroom)
                        continue;

                    if (prop.kind == Era3PropKind.FernCluster || prop.kind == Era3PropKind.MushroomCluster)
                    {
                        if (fernScaleDirty && prop.kind == Era3PropKind.FernCluster)
                            prop.rootTf.localScale = prop.baseLocalScale * fernTerraScale;
                        ApplyIntactFloraWindAndActorBend(prop, pl, windT, i);
                        continue;
                    }
                }

                switch (prop.state)
                {
                    case Era3PropState.Collapsing:
                    {
                        prop.stateTimer -= clampedDt;
                        float u = 1f - Mathf.Clamp01(prop.stateTimer / 0.45f);
                        float ease = u * u;
                        Vector3 tiltAxis = new Vector3(-prop.pushDirXZ.y, 0f, prop.pushDirXZ.x);
                        if (tiltAxis.sqrMagnitude < 0.0001f) tiltAxis = Vector3.right;
                        tiltAxis.Normalize();
                        Quaternion fallRot = Quaternion.AngleAxis(ease * 78f, tiltAxis);
                        prop.rootTf.localRotation = fallRot * prop.baseLocalRot;
                        prop.rootTf.localScale = new Vector3(
                            prop.baseLocalScale.x * Mathf.Lerp(1f, 0.35f, ease),
                            prop.baseLocalScale.y * Mathf.Lerp(1f, 0.14f, ease),
                            prop.baseLocalScale.z * Mathf.Lerp(1f, 0.35f, ease));
                        prop.rootTf.localPosition = prop.baseLocalPos + new Vector3(prop.pushDirXZ.x * ease * 0.55f, -ease * 0.25f, prop.pushDirXZ.y * ease * 0.55f);

                        if (prop.stateTimer <= 0f)
                        {
                            prop.state = Era3PropState.Broken;
                            prop.stateTimer = prop.respawnWaitDuration;
                            if (prop.rootGo != null) prop.rootGo.SetActive(false);
                        }
                        break;
                    }
                    case Era3PropState.Broken:
                    {
                        prop.stateTimer -= clampedDt;
                        if (prop.stateTimer <= 0f && !IsAnyLeviathanNearProp(prop, 4.0f))
                        {
                            prop.state = Era3PropState.Respawning;
                            prop.stateTimer = 1.8f;
                            if (prop.rootGo != null) prop.rootGo.SetActive(true);
                            prop.rootTf.localPosition = prop.baseLocalPos;
                            prop.rootTf.localRotation = prop.baseLocalRot;
                            prop.rootTf.localScale = prop.baseLocalScale * 0.05f;

                            Vector3 sproutPos = prop.rootTf.position + Vector3.up * 0.2f;
                            ShockwavePulseEffect.Instance?.EmitOrganicAreaSpores(
                                sproutPos, 1.1f, PrimordiaPalette.MycelialVein, PrimordiaPalette.Leviathan3Glow, 10, 1.0f, 3.6f);
                        }
                        break;
                    }
                    case Era3PropState.Respawning:
                    {
                        prop.stateTimer -= clampedDt;
                        float u = 1f - Mathf.Clamp01(prop.stateTimer / 1.8f);
                        float easeOut = 1f - Mathf.Pow(1f - u, 3f);
                        float s = Mathf.Lerp(0.05f, 1.0f, easeOut);
                        prop.rootTf.localPosition = prop.baseLocalPos;
                        prop.rootTf.localRotation = prop.baseLocalRot;
                        prop.rootTf.localScale = prop.baseLocalScale * s;

                        if (prop.stateTimer <= 0f)
                        {
                            prop.state = Era3PropState.Intact;
                            prop.rootTf.localPosition = prop.baseLocalPos;
                            prop.rootTf.localRotation = prop.baseLocalRot;
                            prop.rootTf.localScale = prop.baseLocalScale;
                            SetPropCollidersEnabled(prop, true);
                            if (prop.kind == Era3PropKind.GiantMushroom && prop.mushroomCapIndex >= 0 && prop.mushroomCapIndex < mushroomCaps.Count)
                                mushroomCaps[prop.mushroomCapIndex].isActive = true;
                            obstaclesDirty = true;
                        }
                        break;
                    }
                    case Era3PropState.Crushed:
                    {
                        prop.currentCrush01 = Mathf.MoveTowards(prop.currentCrush01, 1f, clampedDt * 8.5f);
                        ApplyFlexibleCrushTransform(prop, prop.kind == Era3PropKind.FernCluster ? fernTerraScale : 1f);
                        if (!IsAnyLeviathanNearProp(prop, 0.4f))
                        {
                            prop.stateTimer -= clampedDt;
                            if (prop.stateTimer <= 0f)
                            {
                                prop.state = Era3PropState.Recovering;
                                prop.stateTimer = 1.4f;
                            }
                        }
                        break;
                    }
                    case Era3PropState.Recovering:
                    {
                        prop.stateTimer -= clampedDt;
                        float u = Mathf.Clamp01(prop.stateTimer / 1.4f);
                        prop.currentCrush01 = u * u;
                        ApplyFlexibleCrushTransform(prop, prop.kind == Era3PropKind.FernCluster ? fernTerraScale : 1f);
                        if (prop.stateTimer <= 0f)
                        {
                            prop.currentCrush01 = 0f;
                            prop.state = Era3PropState.Intact;
                            prop.rootTf.localRotation = prop.baseLocalRot;
                            prop.rootTf.localScale = prop.baseLocalScale * (prop.kind == Era3PropKind.FernCluster ? fernTerraScale : 1f);
                        }
                        break;
                    }
                }
            }

            if (obstaclesDirty)
                RebuildActiveObstacles();
        }

        private static void ApplyFlexibleCrushTransform(InteractivePropEntry prop, float extraScale)
        {
            float c = prop.currentCrush01;
            float sy = Mathf.Lerp(1f, 0.28f, c);
            float sxz = Mathf.Lerp(1f, 1.16f, c);
            prop.rootTf.localScale = new Vector3(
                prop.baseLocalScale.x * sxz * extraScale,
                prop.baseLocalScale.y * sy * extraScale,
                prop.baseLocalScale.z * sxz * extraScale);

            Vector3 tiltAxis = new Vector3(-prop.pushDirXZ.y, 0f, prop.pushDirXZ.x);
            if (tiltAxis.sqrMagnitude < 0.0001f) tiltAxis = Vector3.right;
            tiltAxis.Normalize();
            prop.rootTf.localRotation = Quaternion.AngleAxis(36f * c, tiltAxis) * prop.baseLocalRot;
        }

        private void ApplyIntactFloraWindAndActorBend(InteractivePropEntry prop, PlayerOrganismController pl, float windT, int seed)
        {
            Vector2 bestPush = Vector2.zero;
            float bestBend01 = 0f;
            float playerDistSq = 99999f;

            if (pl != null && !pl.IsLeaping && !pl.IsRespawning)
            {
                Vector3 pp = pl.transform.position;
                Vector2 diff = prop.worldXZ - new Vector2(pp.x, pp.z);
                playerDistSq = diff.sqrMagnitude;
                float reactR = 1.95f + prop.propRadius;
                if (playerDistSq < reactR * reactR)
                {
                    float d = Mathf.Sqrt(playerDistSq);
                    bestBend01 = 1f - (d / reactR);
                    bestPush = d > 0.001f ? diff / d : Vector2.right;
                }
            }

            // Omitir oscilacion por viento en helechos lejanos fuera del area visible del jugador si no estan inclinados
            if (playerDistSq > 1156f && bestBend01 <= 0.01f && _sharedPredatorBuffer.Count == 0)
                return;

            for (int r = 0; r < _sharedPredatorBuffer.Count; r++)
            {
                Vector3 rp = _sharedPredatorBuffer[r];
                Vector2 diff = prop.worldXZ - new Vector2(rp.x, rp.z);
                float dSq = diff.sqrMagnitude;
                float reactR = 1.85f + prop.propRadius;
                if (dSq < reactR * reactR)
                {
                    float d = Mathf.Sqrt(dSq);
                    float b01 = 1f - (d / reactR);
                    if (b01 > bestBend01)
                    {
                        bestBend01 = b01;
                        bestPush = d > 0.001f ? diff / d : Vector2.right;
                    }
                }
            }

            if (playerDistSq > 1156f && bestBend01 <= 0.01f)
                return;

            float windX = prop.kind == Era3PropKind.FernCluster ? Mathf.Sin(windT * 1.15f + seed * 0.9f) * 1.45f : 0f;
            float windZ = prop.kind == Era3PropKind.FernCluster ? Mathf.Cos(windT * 0.95f + seed * 1.3f) * 1.25f : 0f;
            Quaternion targetRot = Quaternion.Euler(windX, 0f, windZ) * prop.baseLocalRot;

            if (bestBend01 > 0.01f)
            {
                Vector3 bendAxis = new Vector3(-bestPush.y, 0f, bestPush.x);
                if (bendAxis.sqrMagnitude < 0.0001f) bendAxis = Vector3.right;
                bendAxis.Normalize();
                targetRot = Quaternion.AngleAxis(bestBend01 * 22f, bendAxis) * targetRot;
            }

            prop.rootTf.localRotation = Quaternion.Slerp(prop.rootTf.localRotation, targetRot, 1f - Mathf.Exp(-10f * Time.deltaTime));
        }

        public bool IsPositionOnLitVein(Vector3 worldPos)
        {
            Vector2 p = new Vector2(worldPos.x, worldPos.z);
            for (int i = 0; i < veinSegments.Count; i++)
            {
                VeinSegmentData seg = veinSegments[i];
                if (!IsVeinLit(seg)) continue;
                Vector3 a3 = motherNodes[seg.nodeFrom].position;
                Vector3 b3 = motherNodes[seg.nodeTo].position;
                Vector2 a = new Vector2(a3.x, a3.z);
                Vector2 b = new Vector2(b3.x, b3.z);
                if (DistancePointToSegmentSq(p, a, b) <= 4.4f) // <= ~2.1m de ancho de vena
                    return true;
            }
            return false;
        }

        private bool IsVeinLit(VeinSegmentData seg)
        {
            if (seg == null) return false;
            if (seg.nodeFrom < 0 || seg.nodeFrom >= motherNodes.Count || seg.nodeTo < 0 || seg.nodeTo >= motherNodes.Count)
                return false;
            return motherNodes[seg.nodeFrom].awake || motherNodes[seg.nodeTo].awake;
        }

        private void SpawnNutrientAlongLitVein()
        {
            PlayerOrganismController pl = PlayerOrganismController.Instance;
            if (pl != null && pl.CurrentSpeed < 0.25f)
                return;
            ResourceNodeManager rnm = ResourceNodeManager.Instance;
            EconomyManager eco = EconomyManager.Instance;
            if (rnm == null) return;
            if (eco != null && rnm.ActiveAmbientNodeCount >= eco.MaxActiveNodes)
                return;

            for (int attempt = 0; attempt < veinSegments.Count; attempt++)
            {
                int idx = UnityEngine.Random.Range(0, veinSegments.Count);
                VeinSegmentData seg = veinSegments[idx];
                if (!IsVeinLit(seg)) continue;
                Vector3 a = motherNodes[seg.nodeFrom].position;
                Vector3 b = motherNodes[seg.nodeTo].position;
                Vector3 pt = Vector3.Lerp(a, b, UnityEngine.Random.Range(0.18f, 0.82f));
                rnm.SpawnBurstNodesAround(pt, 1, minTier: 2, maxTier: 3, spreadRadius: 1.8f, allowNearPlayer: false);
                return;
            }
        }

        private AnimationCurve GetOrCreateFilamentWidthCurve(LineRenderer lr, int segIdx, int filIdx)
        {
            if (_filamentWidthCurves.TryGetValue(lr, out AnimationCurve existing))
                return existing;

            float phase = segIdx * 1.73f + filIdx * 2.41f;
            var curve = new AnimationCurve(
                new Keyframe(0.00f, 1.28f),
                new Keyframe(0.16f, 0.92f + 0.14f * Mathf.Sin(phase + 0.8f)),
                new Keyframe(0.34f, 0.78f + 0.16f * Mathf.Cos(phase + 1.5f)),
                new Keyframe(0.50f, 1.06f + 0.10f * Mathf.Sin(phase + 2.3f)),
                new Keyframe(0.68f, 0.76f + 0.16f * Mathf.Cos(phase + 3.1f)),
                new Keyframe(0.84f, 0.94f + 0.14f * Mathf.Sin(phase + 4.0f)),
                new Keyframe(1.00f, 1.26f)
            );
            _filamentWidthCurves[lr] = curve;
            return curve;
        }

        private void RefreshVeinVisuals()
        {
            for (int i = 0; i < veinSegments.Count; i++)
            {
                VeinSegmentData seg = veinSegments[i];
                bool lit = IsVeinLit(seg);

                if (seg.filaments != null)
                {
                    for (int f = 0; f < seg.filaments.Length; f++)
                    {
                        LineRenderer lr = seg.filaments[f];
                        if (lr == null) continue;
                        lr.enabled = false;
                    }
                }
                if (seg.pulseOrbTf != null)
                    seg.pulseOrbTf.gameObject.SetActive(false);
                if (seg.sproutGroup != null)
                    seg.sproutGroup.gameObject.SetActive(lit && _chunkManager == null);
            }

            Shader.SetGlobalInt("_PrimordiaActiveVeinCount", 0);
        }

        private void UpdateNodeGlowVisuals()
        {
            if (_nodeMpb == null) return;
            float t = Time.time;
            float dt = Time.deltaTime;
            bool nodesInteractive = AreMotherNodesInteractiveForCurrentPathway;
            Vector3 playerPos = PlayerOrganismController.Instance != null ? PlayerOrganismController.Instance.transform.position : Vector3.zero;
            bool hasPlayer = PlayerOrganismController.Instance != null;
            float maxRainBlend = 0f;
            for (int i = 0; i < motherNodes.Count; i++)
            {
                MotherNodeData node = motherNodes[i];
                float pulse = 0.5f + 0.5f * Mathf.Sin(t * (node.awake ? 2.4f : 1.8f) + i * 1.1f);

                if (i < _motherNodeRainCooldown.Length && _motherNodeRainCooldown[i] > 0f)
                    _motherNodeRainCooldown[i] = Mathf.Max(0f, _motherNodeRainCooldown[i] - Mathf.Max(0f, dt));

                if (i < _motherNodeRainSystems.Count && _motherNodeRainSystems[i] != null && i < _motherNodeRainBlend.Length)
                {
                    bool onCooldown = i < _motherNodeRainCooldown.Length && _motherNodeRainCooldown[i] > 0f;
                    float targetBlend = 0f;
                    if (nodesInteractive && hasPlayer && !onCooldown)
                    {
                        float dx = playerPos.x - node.position.x;
                        float dz = playerPos.z - node.position.z;
                        float distSq = dx * dx + dz * dz;
                        if (distSq <= MotherNodeRainRadius * MotherNodeRainRadius)
                        {
                            float dist = Mathf.Sqrt(distSq);
                            targetBlend = Mathf.Clamp01(1f - Mathf.Max(0f, dist - 4.0f) / (MotherNodeRainRadius - 4.0f));
                        }
                    }
                    _motherNodeRainBlend[i] = Mathf.MoveTowards(_motherNodeRainBlend[i], targetBlend, Mathf.Max(0.001f, dt) * 1.8f);
                    if (_motherNodeRainBlend[i] > maxRainBlend) maxRainBlend = _motherNodeRainBlend[i];
                    ParticleSystem rps = _motherNodeRainSystems[i];
                    bool shouldRun = _motherNodeRainBlend[i] > 0.001f || rps.particleCount > 0;
                    if (rps.gameObject.activeSelf != shouldRun)
                        rps.gameObject.SetActive(shouldRun);
                    if (shouldRun)
                    {
                        var rEm = rps.emission;
                        rEm.rateOverTime = _motherNodeRainBlend[i] * 30f;
                    }
                }

                // Anillo bioluminiscente organico pulsante y esporas del Santuario (solo interactivo en Via Simbiotica)
                if (i < _motherNodeRingTransforms.Count && _motherNodeRingTransforms[i] != null)
                {
                    if (_motherNodeRingTransforms[i].gameObject.activeSelf != nodesInteractive)
                        _motherNodeRingTransforms[i].gameObject.SetActive(nodesInteractive);
                    if (nodesInteractive)
                    {
                        float rs = node.awake ? Mathf.Lerp(10.8f, 11.4f, pulse) : Mathf.Lerp(6.75f, 7.15f, pulse);
                        _motherNodeRingTransforms[i].localScale = new Vector3(rs, 1f, rs);
                        if (i < _motherNodeRingRenderers.Count && _motherNodeRingRenderers[i] != null && _ringMpb != null)
                        {
                            Color primary = node.awake
                                ? new Color(0.12f, 0.96f, 0.88f, 0.95f)
                                : new Color(0.14f, 0.96f, 0.88f, 0.90f);
                            Color secondary = node.awake
                                ? new Color(0.28f, 1.00f, 0.72f, 0.85f)
                                : new Color(0.06f, 0.56f, 0.64f, 0.85f);
                            _ringMpb.Clear();
                            _ringMpb.SetColor("_BaseColor", primary);
                            _ringMpb.SetColor("_SecondaryColor", secondary);
                            _ringMpb.SetFloat("_Intensity", node.awake ? (1.58f + pulse * 0.28f) : (1.38f + pulse * 0.24f));
                            _ringMpb.SetFloat("_PulseSpeed", node.awake ? 2.5f : 2.1f);
                            _ringMpb.SetFloat("_AwakeFactor", node.awake ? 1.0f : 0.0f);
                            _motherNodeRingRenderers[i].SetPropertyBlock(_ringMpb);
                        }
                    }
                }
                if (i < _motherNodeSporeSystems.Count && _motherNodeSporeSystems[i] != null && _motherNodeSporeSystems[i].gameObject.activeSelf != nodesInteractive)
                    _motherNodeSporeSystems[i].gameObject.SetActive(nodesInteractive);
                if (i < _motherNodeMistSystems.Count && _motherNodeMistSystems[i] != null && _motherNodeMistSystems[i].gameObject.activeSelf != nodesInteractive)
                    _motherNodeMistSystems[i].gameObject.SetActive(nodesInteractive);

                if (!node.awake && i < _dormantNodePainted.Length && _dormantNodePainted[i])
                    continue;
                if (node.awake && i < _dormantNodePainted.Length)
                    _dormantNodePainted[i] = false;
                else if (!node.awake && i < _dormantNodePainted.Length)
                    _dormantNodePainted[i] = true;

                if (i < _pbrMotherNodeRenderers.Count && _pbrMotherNodeRenderers[i] != null && _pbrMotherNodeRenderers[i].Length > 0)
                {
                    Color baseCol = node.awake
                        ? Color.white
                        : new Color(0.85f, 0.90f, 0.94f, 1f);
                    Color emCol = node.awake
                        ? Color.Lerp(new Color(2.05f, 2.55f, 2.75f, 1f), new Color(2.45f, 2.85f, 3.00f, 1f), pulse)
                        : new Color(0.45f, 0.75f, 0.92f, 1f);
                    _nodeMpb.Clear();
                    _nodeMpb.SetColor("_BaseColor", baseCol);
                    _nodeMpb.SetColor("_EmissionColor", emCol);
                    MeshRenderer[] mrs = _pbrMotherNodeRenderers[i];
                    for (int m = 0; m < mrs.Length; m++)
                        if (mrs[m] != null) mrs[m].SetPropertyBlock(_nodeMpb);
                    continue;
                }

                if (node.nodeMr == null) continue;
                Color col = node.awake
                    ? Color.Lerp(PrimordiaPalette.MycelialVein, PrimordiaPalette.SovereignCrest, pulse * 0.45f)
                    : new Color(0.32f, 0.36f, 0.34f, 1f);
                _nodeMpb.SetColor("_InstanceTint", col);
                _nodeMpb.SetFloat("_InstanceBoost", node.awake ? (0.85f + pulse * 0.45f) : 0.10f);
                _nodeMpb.SetFloat("_InstanceEmission", node.awake ? 0.90f : 0.04f);
                node.nodeMr.SetPropertyBlock(_nodeMpb);
            }
            MaxActiveMotherNodeRainBlendDebug = maxRainBlend;

            // Brotes organicos suaves en segmentos micorrizicos despiertos (sin cables laser ni orbes de pista)
            for (int i = 0; i < veinSegments.Count; i++)
            {
                VeinSegmentData seg = veinSegments[i];
                if (!IsVeinLit(seg)) continue;

                if (seg.sproutGroup != null)
                {
                    bool both = motherNodes[seg.nodeFrom].awake && motherNodes[seg.nodeTo].awake;
                    float targetS = both ? 1.05f : 0.68f;
                    seg.sproutGroup.localScale = Vector3.Lerp(seg.sproutGroup.localScale, Vector3.one * targetS, 1f - Mathf.Exp(-2.5f * Time.deltaTime));
                }
            }
        }

        private static float DistancePointToSegmentSq(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float lenSq = Vector2.Dot(ab, ab);
            if (lenSq < 0.0001f) return Vector2.SqrMagnitude(p - a);
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / lenSq);
            Vector2 proj = a + ab * t;
            return Vector2.SqrMagnitude(p - proj);
        }

        public override void OnUpgradePurchased(UpgradeBranchId id, int newLevel)
        {
        }
    }
}
