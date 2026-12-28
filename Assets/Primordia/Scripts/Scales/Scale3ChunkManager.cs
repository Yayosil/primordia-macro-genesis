using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Primordia.Core;

namespace Primordia.Scales
{
    public enum Era3SectorType
    {
        StarterClearing = 0,
        MycorrhizalForest = 1,
        MotherNodeSanctuary = 2,
        PostHumanRuins = 3,
        PredatorNest = 4
    }

    public enum PostHumanRuinArchetype
    {
        BatteryCell = 0,
        SolarPanel = 1,
        PipeDebris = 2
    }

    /// <summary>
    /// Mundo procedural determinista 7x7 chunks (48m x 48m por chunk -> 336m x 336m, +-168m)
    /// con ventana deslizante activa 3x3 100% pooled (0 Instantiate/Destroy al cruzar chunks).
    /// Incluye 7 Santuarios de Nodos Madre, 6 Ruinas Post-Humanas/Radiactivas y 8 Nidos de Depredadores.
    /// </summary>
    public class Scale3ChunkManager : MonoBehaviour
    {
        public static Scale3ChunkManager Instance { get; private set; }

        public const float ChunkSize = 48f;
        public const int GridMin = -3;
        public const int GridMax = 3;
        public const int GridSide = 7;
        public const float BorderFogStart = 136f;
        public const float BorderPushStart = 154f;
        public const float PlayableHalfExtent = 160f;
        public const float WorldSoftBorder = 144f;
        public const float WorldHalfExtent = 160f;
        public const float RuinCoreRadius = 15.2f;
        public const float RuinAcidSoilRadius = 26.8f;
        public const float BiomechRuinScaleMultiplier = 1.25f;
        public const float SolarPanelScaleMultiplier = 3.0f;
        public const int TargetAssimilatedRuins = 3;
        public const int ShardsRequiredPerRuin = 8;
        public const float PurifiedInfluenceRadius = 52.0f;

        public static bool IsBiomechActiveInEra3 =>
            ScaleSpaceManager.Instance != null && ScaleSpaceManager.Instance.ActiveScaleIndex >= 3
            && Primordia.Player.PlayerOrganismController.ResolveEra3Pathway(Primordia.Economy.EconomyManager.Instance) == Primordia.Economy.EvolutionBranch.TechRadioactive;
        public float EffectiveRuinCoreRadius => IsBiomechActiveInEra3 ? RuinCoreRadius * BiomechRuinScaleMultiplier : RuinCoreRadius;
        public float EffectiveRuinAcidSoilRadius => IsBiomechActiveInEra3 ? RuinAcidSoilRadius * BiomechRuinScaleMultiplier : RuinAcidSoilRadius;

        private readonly int[] _ruinShardsCollected = new int[6];
        private readonly bool[] _ruinAssimilated = new bool[6];
        public int AssimilatedRuinCount
        {
            get
            {
                int c = 0;
                for (int i = 0; i < _ruinAssimilated.Length; i++)
                    if (_ruinAssimilated[i]) c++;
                return c;
            }
        }
        public event Action<int, int> RuinAssimilated;
        private bool _lastBiomechZoneVisualState;

        private static readonly Vector2Int[] SanctuaryChunks =
        {
            new Vector2Int(0, 1),
            new Vector2Int(1, 0),
            new Vector2Int(-1, 1),
            new Vector2Int(1, -1),
            new Vector2Int(-2, 0),
            new Vector2Int(0, -2),
            new Vector2Int(2, 2)
        };

        private static readonly Vector2Int[] RuinChunks =
        {
            new Vector2Int(-1, -1),
            new Vector2Int(1, 1),
            new Vector2Int(2, -1),
            new Vector2Int(-2, 2),
            new Vector2Int(-1, -3),
            new Vector2Int(3, 0)
        };

        private static readonly Vector2Int[] NestChunks =
        {
            new Vector2Int(-2, -2),
            new Vector2Int(2, -2),
            new Vector2Int(-2, 1),
            new Vector2Int(2, 1),
            new Vector2Int(0, 3),
            new Vector2Int(0, -3),
            new Vector2Int(-3, 0),
            new Vector2Int(3, 2)
        };

        private enum PoolKind
        {
            GiantMushroom = 0,
            MossyLog = 1,
            StratifiedRock = 2,
            MossyRootArch = 3,
            MushroomCluster = 4,
            RuinBattery = 5,
            RuinSolar = 6,
            RuinPipe = 7,
            ColossalMushroom = 8,
            MicroRock = 9,
            MicroTwig = 10,
            FernCluster = 11,
            CreepingRoot = 12,
            TrampolineMushroom = 13
        }

        private sealed class PooledItem
        {
            public PoolKind kind;
            public GameObject go;
            public Transform tf;
            public bool inUse;
            public Vector2Int ownerChunk;
            public float unitH;
            public float unitMaxY;
            public float unitLen;
            public float unitSpanX;
            public float unitFoot;
            public float unitLowerStemR;
            public bool longAlongZ;
            public float unitShort;
            public Transform archPillarL;
            public Transform archPillarR;
            public float archPillarBaseRL;
            public float archPillarBaseRR;
            public CapsuleCollider stemOrLogCollider;
            public MeshRenderer[] renderers;
            public ParticleSystem ruinHazePs;
            public GameObject ruinBeaconGo;
            public Vector3 baseScale;
            public Vector2 worldXZ;
            public float bounceAnimTimer;
            public bool hasObsA;
            public Vector3 obsA;
            public bool hasObsB;
            public Vector3 obsB;
            public bool hasObb;
            public ScaleRig.OrientedBoxObstacle obb;
            public bool hasObbB;
            public ScaleRig.OrientedBoxObstacle obbB;
            public bool hasCap;
            public Scale3MycorrhizalRig.GiantMushroomCapData capData;
        }

        private enum MicroFaunaReactState
        {
            Idle = 0,
            Curious = 1,
            Flee = 2,
            ZapDart = 3
        }

        private sealed class MicroFaunaActor
        {
            public GameObject go;
            public Transform tf;
            public MeshRenderer mr;
            public Vector3 pos;
            public Vector3 vel;
            public float flutterPhase;
            public float stateTimer;
            public float orbitAngle;
            public float sparkCooldown;
            public MicroFaunaReactState reactState;
        }

        private const int MicroFaunaPoolSize = 14;
        private readonly List<MicroFaunaActor> _microFauna = new List<MicroFaunaActor>(MicroFaunaPoolSize);
        private Transform _microFaunaRoot;
        private Mesh _microFaunaMesh;
        private Material _microFaunaMat;
        private MaterialPropertyBlock _microFaunaMpb;
        private float _microFaunaNutrientCooldown;
        public int ActiveMicroFaunaCountDebug
        {
            get
            {
                int c = 0;
                for (int i = 0; i < _microFauna.Count; i++)
                    if (_microFauna[i].go != null && _microFauna[i].go.activeSelf) c++;
                return c;
            }
        }
        public int MicroFaunaSymCuriousCountDebug { get; private set; }
        public int MicroFaunaPredFleeCountDebug { get; private set; }
        public int MicroFaunaBioSparkCountDebug { get; private set; }
        public void ResetMicroFaunaDebugCounters()
        {
            MicroFaunaSymCuriousCountDebug = 0;
            MicroFaunaPredFleeCountDebug = 0;
            MicroFaunaBioSparkCountDebug = 0;
        }

        private Scale3MycorrhizalRig _rig;
        private Transform _poolRoot;
        private bool _initialized;
        private Vector2Int _currentChunk = new Vector2Int(999, 999);
        private readonly HashSet<Vector2Int> _activeChunks = new HashSet<Vector2Int>();
        private readonly List<PooledItem>[] _pools = new List<PooledItem>[14];
        private readonly List<Vector3> _activeObstacles = new List<Vector3>(128);
        private readonly List<ScaleRig.OrientedBoxObstacle> _activeObbObstacles = new List<ScaleRig.OrientedBoxObstacle>(32);
        private readonly List<Scale3MycorrhizalRig.GiantMushroomCapData> _activeCaps = new List<Scale3MycorrhizalRig.GiantMushroomCapData>(32);
        private readonly List<Vector3> _activeRuinWorldCenters = new List<Vector3>(6);
        private readonly Vector4[] _ruinShaderZones = new Vector4[6];
        private readonly List<Vector2Int> _chunkRemoveBuf = new List<Vector2Int>(9);
        private readonly List<Vector2Int> _chunkAddBuf = new List<Vector2Int>(9);

        private Material _matRuinSteel;
        private Material _matRuinConcrete;
        private Material _matRuinRust;
        private Material _matRuinGlow;
        private Material _matRuinHaze;
        private Texture2D _hazeTex;
        private Mesh _fernClusterMesh;
        private Material _fernClusterMat;
        private MaterialPropertyBlock _propMpb;
        private float _groundBaseY = 0.70f;
        private float _lastAppliedPurifyRatio = -1f;

        public int ActiveFernCountDebug => CountActiveInPool(PoolKind.FernCluster);
        public int ActiveCreepingRootCountDebug => CountActiveInPool(PoolKind.CreepingRoot);
        public int FernMeshTriCountDebug => _fernClusterMesh != null ? _fernClusterMesh.triangles.Length / 3 : 0;

        private int CountActiveInPool(PoolKind kind)
        {
            int c = 0;
            List<PooledItem> list = _pools[(int)kind];
            if (list == null) return 0;
            for (int i = 0; i < list.Count; i++)
                if (list[i].inUse) c++;
            return c;
        }

        public Vector2Int CurrentChunkCoords => _currentChunk;
        public int ActiveChunkCount => _activeChunks.Count;
        public int RuntimeChunkInstantiationsDebug { get; private set; }
        public int PoolReusesDebug { get; private set; }
        public int ActiveRuinCountDebug => _activeRuinWorldCenters.Count;
        public int TotalSanctuaryCount => SanctuaryChunks.Length;
        public int TotalRuinCount => RuinChunks.Length;
        public bool IsUsingPbrRuinPrefabsDebug { get; private set; }
        public bool[] RuinIsPbrByPool { get; private set; } = new bool[3];

        public event Action<Vector2Int, Era3SectorType> ChunkChanged;

        private void Awake()
        {
            Instance = this;
            _propMpb = new MaterialPropertyBlock();
            for (int i = 0; i < _pools.Length; i++)
                _pools[i] = new List<PooledItem>(16);
        }

        private void OnDestroy()
        {
            if (_matRuinSteel != null) Destroy(_matRuinSteel);
            if (_matRuinConcrete != null) Destroy(_matRuinConcrete);
            if (_matRuinRust != null) Destroy(_matRuinRust);
            if (_matRuinGlow != null) Destroy(_matRuinGlow);
            if (_matRuinHaze != null) Destroy(_matRuinHaze);
            if (_matRuinBeacon != null) Destroy(_matRuinBeacon);
            if (_ruinBeaconMesh != null) Destroy(_ruinBeaconMesh);
            foreach (var kv in _ruinEmissiveMatCache)
                if (kv.Value != null) Destroy(kv.Value);
            _ruinEmissiveMatCache.Clear();
            if (_hazeTex != null) Destroy(_hazeTex);
            if (_fernClusterMat != null) Destroy(_fernClusterMat);
            if (_fernClusterMesh != null) Destroy(_fernClusterMesh);
            if (_microFaunaMesh != null) Destroy(_microFaunaMesh);
            if (_microFaunaMat != null) Destroy(_microFaunaMat);
            if (_microFaunaRoot != null) Destroy(_microFaunaRoot.gameObject);
            if (Instance == this)
                Instance = null;
        }

        public static Vector2Int WorldToChunk(Vector3 pos)
        {
            int cx = Mathf.Clamp(Mathf.RoundToInt(pos.x / ChunkSize), GridMin, GridMax);
            int cz = Mathf.Clamp(Mathf.RoundToInt(pos.z / ChunkSize), GridMin, GridMax);
            return new Vector2Int(cx, cz);
        }

        public static Vector3 ChunkCenterWorld(Vector2Int c, float groundBaseY = 0.70f)
        {
            float wx = c.x * ChunkSize;
            float wz = c.y * ChunkSize;
            return new Vector3(wx, groundBaseY + TerrainRelief.SampleHeight(wx, wz), wz);
        }

        public Vector2Int GetSanctuaryChunkCoords(int index)
        {
            if (index < 0 || index >= SanctuaryChunks.Length) return Vector2Int.zero;
            return SanctuaryChunks[index];
        }

        public Vector3 GetSanctuaryWorldPosition(int index)
        {
            if (index < 0 || index >= SanctuaryChunks.Length) return Vector3.zero;
            return ChunkCenterWorld(SanctuaryChunks[index], _groundBaseY);
        }

        public Vector3 GetRuinWorldPosition(int index)
        {
            if (index < 0 || index >= RuinChunks.Length) return Vector3.zero;
            return ChunkCenterWorld(RuinChunks[index], _groundBaseY);
        }

        public static int FindSanctuaryIndex(Vector2Int c)
        {
            for (int i = 0; i < SanctuaryChunks.Length; i++)
                if (SanctuaryChunks[i] == c) return i;
            return -1;
        }

        public static int FindRuinIndex(Vector2Int c)
        {
            for (int i = 0; i < RuinChunks.Length; i++)
                if (RuinChunks[i] == c) return i;
            return -1;
        }

        public Era3SectorType GetSectorTypeForChunk(Vector2Int c)
        {
            if (c.x == 0 && c.y == 0) return Era3SectorType.StarterClearing;
            if (FindSanctuaryIndex(c) >= 0) return Era3SectorType.MotherNodeSanctuary;
            if (FindRuinIndex(c) >= 0) return Era3SectorType.PostHumanRuins;
            for (int i = 0; i < NestChunks.Length; i++)
                if (NestChunks[i] == c) return Era3SectorType.PredatorNest;
            return Era3SectorType.MycorrhizalForest;
        }

        public Era3SectorType GetSectorTypeAt(Vector3 worldPos) => GetSectorTypeForChunk(WorldToChunk(worldPos));

        public static string GetSectorLocalizationKey(Era3SectorType type)
        {
            return type switch
            {
                Era3SectorType.StarterClearing => "sector.starter_clearing",
                Era3SectorType.MotherNodeSanctuary => "sector.mother_sanctuary",
                Era3SectorType.PostHumanRuins => "sector.posthuman_ruins",
                Era3SectorType.PredatorNest => "sector.predator_nest",
                _ => "sector.mycorrhizal_forest"
            };
        }

        public void InitializeForRig(Scale3MycorrhizalRig rig, float groundBaseY)
        {
            if (_initialized) return;
            _initialized = true;
            _rig = rig;
            _groundBaseY = groundBaseY;
            Instance = this;

            var rootGo = new GameObject("__Era3ChunkPool");
            rootGo.transform.SetParent(rig.transform, false);
            _poolRoot = rootGo.transform;

            Era3AssetRegistry reg = Era3AssetRegistry.Load();
            EnsureRuinMaterials();
            BuildPools(reg);
            BuildTrampolinePool(reg);
            BuildMicroFaunaPool();

            // Actualizar zonas radiactivas globales para el shader MycelialTerrain
            RefreshRuinZoneVisualsForPathway(force: true);

            RuntimeChunkInstantiationsDebug = 0;
            PoolReusesDebug = 0;
            _currentChunk = new Vector2Int(999, 999);
            _activeChunks.Clear();
            UpdateForPlayerPosition(Vector3.zero, forceRefresh: true);
        }

        public void ResetRuntimeCountersForQA()
        {
            RuntimeChunkInstantiationsDebug = 0;
            PoolReusesDebug = 0;
        }

        private void EnsureRuinMaterials()
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null) lit = Shader.Find("Universal Render Pipeline/Simple Lit");
            if (lit != null)
            {
                _matRuinSteel = new Material(lit) { enableInstancing = true };
                _matRuinSteel.SetColor("_BaseColor", new Color(0.32f, 0.35f, 0.38f, 1f));
                _matRuinSteel.SetFloat("_Metallic", 0.72f);
                _matRuinSteel.SetFloat("_Smoothness", 0.34f);

                _matRuinConcrete = new Material(lit) { enableInstancing = true };
                _matRuinConcrete.SetColor("_BaseColor", new Color(0.36f, 0.34f, 0.31f, 1f));
                _matRuinConcrete.SetFloat("_Metallic", 0.05f);
                _matRuinConcrete.SetFloat("_Smoothness", 0.16f);

                _matRuinRust = new Material(lit) { enableInstancing = true };
                _matRuinRust.SetColor("_BaseColor", new Color(0.46f, 0.25f, 0.15f, 1f));
                _matRuinRust.SetFloat("_Metallic", 0.38f);
                _matRuinRust.SetFloat("_Smoothness", 0.22f);

                _matRuinGlow = new Material(lit) { enableInstancing = true };
                _matRuinGlow.SetColor("_BaseColor", new Color(0.40f, 0.92f, 0.22f, 1f));
                _matRuinGlow.SetColor("_EmissionColor", new Color(0.75f, 1.85f, 0.32f, 1f));
                _matRuinGlow.EnableKeyword("_EMISSION");
                _matRuinGlow.SetFloat("_Smoothness", 0.52f);
            }

            const int sz = 64;
            _hazeTex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            float half = (sz - 1) * 0.5f;
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float nx = (x - half) / half;
                    float ny = (y - half) / half;
                    float r2 = nx * nx + ny * ny;
                    float a = r2 < 1f ? Mathf.Pow(1f - r2, 2.2f) : 0f;
                    _hazeTex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            _hazeTex.Apply(false, true);

            Shader psSh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (psSh == null) psSh = Shader.Find("Universal Render Pipeline/Unlit");
            if (psSh != null)
            {
                _matRuinHaze = new Material(psSh);
                _matRuinHaze.SetTexture("_BaseMap", _hazeTex);
                _matRuinHaze.SetColor("_BaseColor", new Color(0.55f, 0.98f, 0.28f, 0.72f));
                _matRuinHaze.SetFloat("_Surface", 1f);
                _matRuinHaze.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                _matRuinHaze.SetInt("_DstBlend", (int)BlendMode.One);
                _matRuinHaze.SetInt("_ZWrite", 0);
                _matRuinHaze.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                _matRuinHaze.renderQueue = 3018;
            }
        }

        private void BuildPools(Era3AssetRegistry reg)
        {
            if (reg != null)
            {
                if (reg.propGiantMushroom != null)
                {
                    Bounds b = MeasureLocalBounds(reg.propGiantMushroom);
                    float lowerStemR = MeasureLowerStemRadiusNormalized(reg.propGiantMushroom, 0.28f);
                    for (int i = 0; i < 22; i++)
                    {
                        GameObject go = Instantiate(reg.propGiantMushroom, _poolRoot);
                        go.name = $"Pool_GiantMushroom_{i}";
                        SetShadows(go, true);
                        EnsureMaterialsInstancing(go);
                        go.SetActive(false);
                        _pools[(int)PoolKind.GiantMushroom].Add(new PooledItem
                        {
                            kind = PoolKind.GiantMushroom,
                            go = go,
                            tf = go.transform,
                            unitH = Mathf.Max(0.25f, b.size.y),
                            unitLowerStemR = lowerStemR,
                            stemOrLogCollider = go.GetComponent<CapsuleCollider>(),
                            renderers = go.GetComponentsInChildren<MeshRenderer>(true)
                        });
                    }
                }

                if (reg.propMossyLog != null)
                {
                    Bounds b = MeasureLocalBounds(reg.propMossyLog);
                    bool alongZ = b.size.z >= b.size.x;
                    for (int i = 0; i < 12; i++)
                    {
                        GameObject go = Instantiate(reg.propMossyLog, _poolRoot);
                        go.name = $"Pool_MossyLog_{i}";
                        SetShadows(go, false);
                        EnsureMaterialsInstancing(go);
                        // Deshabilitar colliders fisicos para que OBB exacto gobierne sin bloqueos fantasma
                        Collider[] cols = go.GetComponentsInChildren<Collider>(true);
                        for (int c = 0; c < cols.Length; c++) if (cols[c] != null) cols[c].enabled = false;
                        go.SetActive(false);
                        _pools[(int)PoolKind.MossyLog].Add(new PooledItem
                        {
                            kind = PoolKind.MossyLog,
                            go = go,
                            tf = go.transform,
                            unitLen = Mathf.Max(0.25f, alongZ ? b.size.z : b.size.x),
                            unitShort = Mathf.Max(0.15f, alongZ ? b.size.x : b.size.z),
                            longAlongZ = alongZ,
                            renderers = go.GetComponentsInChildren<MeshRenderer>(true)
                        });
                    }
                }

                if (reg.propStratifiedRock != null)
                {
                    Bounds b = MeasureLocalBounds(reg.propStratifiedRock);
                    for (int i = 0; i < 20; i++)
                    {
                        GameObject go = Instantiate(reg.propStratifiedRock, _poolRoot);
                        go.name = $"Pool_StratifiedRock_{i}";
                        SetShadows(go, false);
                        EnsureMaterialsInstancing(go);
                        Collider[] cols = go.GetComponentsInChildren<Collider>(true);
                        for (int c = 0; c < cols.Length; c++) if (cols[c] != null) Destroy(cols[c]);
                        go.SetActive(false);
                        _pools[(int)PoolKind.StratifiedRock].Add(new PooledItem
                        {
                            kind = PoolKind.StratifiedRock,
                            go = go,
                            tf = go.transform,
                            unitFoot = Mathf.Max(0.25f, Mathf.Max(b.size.x, b.size.z)),
                            renderers = go.GetComponentsInChildren<MeshRenderer>(true)
                        });
                    }
                }

                if (reg.propMossyRootArch != null)
                {
                    Bounds b = MeasureLocalBounds(reg.propMossyRootArch);
                    for (int i = 0; i < 9; i++)
                    {
                        GameObject go = Instantiate(reg.propMossyRootArch, _poolRoot);
                        go.name = $"Pool_MossyRootArch_{i}";
                        SetShadows(go, true);
                        EnsureMaterialsInstancing(go);
                        Transform pL = go.transform.Find("PillarCollider_L");
                        Transform pR = go.transform.Find("PillarCollider_R");
                        float rL = 0.48f, rR = 0.48f;
                        if (pL != null)
                        {
                            CapsuleCollider cL = pL.GetComponent<CapsuleCollider>();
                            if (cL != null) { rL = cL.radius * 0.72f; cL.radius = rL; }
                        }
                        if (pR != null)
                        {
                            CapsuleCollider cR = pR.GetComponent<CapsuleCollider>();
                            if (cR != null) { rR = cR.radius * 0.72f; cR.radius = rR; }
                        }
                        go.SetActive(false);
                        _pools[(int)PoolKind.MossyRootArch].Add(new PooledItem
                        {
                            kind = PoolKind.MossyRootArch,
                            go = go,
                            tf = go.transform,
                            unitSpanX = Mathf.Max(0.25f, b.size.x),
                            archPillarL = pL,
                            archPillarR = pR,
                            archPillarBaseRL = rL,
                            archPillarBaseRR = rR,
                            renderers = go.GetComponentsInChildren<MeshRenderer>(true)
                        });
                    }
                }

                if (reg.propMushroomCluster != null)
                {
                    Bounds b = MeasureLocalBounds(reg.propMushroomCluster);
                    for (int i = 0; i < 56; i++)
                    {
                        GameObject go = Instantiate(reg.propMushroomCluster, _poolRoot);
                        go.name = $"Pool_MushroomCluster_{i}";
                        SetShadows(go, false);
                        Collider[] cols = go.GetComponentsInChildren<Collider>(true);
                        for (int c = 0; c < cols.Length; c++) if (cols[c] != null) Destroy(cols[c]);
                        MeshRenderer[] mrs = go.GetComponentsInChildren<MeshRenderer>(true);
                        for (int m = 0; m < mrs.Length; m++)
                            if (mrs[m] != null && mrs[m].sharedMaterial != null && !mrs[m].sharedMaterial.enableInstancing)
                                mrs[m].sharedMaterial.enableInstancing = true;
                        go.SetActive(false);
                        _pools[(int)PoolKind.MushroomCluster].Add(new PooledItem
                        {
                            kind = PoolKind.MushroomCluster,
                            go = go,
                            tf = go.transform,
                            unitH = Mathf.Max(0.25f, b.size.y),
                            renderers = mrs
                        });
                    }
                }

                // Micro-dressing 3D GPU-instanciado (0 colisiones, 0 sombras): guijarros musgosos y detritus/raices
                if (reg.propStratifiedRock != null)
                {
                    Bounds b = MeasureLocalBounds(reg.propStratifiedRock);
                    for (int i = 0; i < 40; i++)
                    {
                        GameObject go = Instantiate(reg.propStratifiedRock, _poolRoot);
                        go.name = $"Pool_MicroRock_{i}";
                        SetShadows(go, false);
                        Collider[] cols = go.GetComponentsInChildren<Collider>(true);
                        for (int c = 0; c < cols.Length; c++) if (cols[c] != null) Destroy(cols[c]);
                        MeshRenderer[] mrs = go.GetComponentsInChildren<MeshRenderer>(true);
                        for (int m = 0; m < mrs.Length; m++)
                            if (mrs[m] != null && mrs[m].sharedMaterial != null && !mrs[m].sharedMaterial.enableInstancing)
                                mrs[m].sharedMaterial.enableInstancing = true;
                        go.SetActive(false);
                        _pools[(int)PoolKind.MicroRock].Add(new PooledItem
                        {
                            kind = PoolKind.MicroRock,
                            go = go,
                            tf = go.transform,
                            unitFoot = Mathf.Max(0.25f, Mathf.Max(b.size.x, b.size.z)),
                            renderers = mrs
                        });
                    }
                }

                if (reg.propMossyLog != null)
                {
                    Bounds b = MeasureLocalBounds(reg.propMossyLog);
                    bool alongZ = b.size.z >= b.size.x;
                    for (int i = 0; i < 24; i++)
                    {
                        GameObject go = Instantiate(reg.propMossyLog, _poolRoot);
                        go.name = $"Pool_MicroTwig_{i}";
                        SetShadows(go, false);
                        Collider[] cols = go.GetComponentsInChildren<Collider>(true);
                        for (int c = 0; c < cols.Length; c++) if (cols[c] != null) Destroy(cols[c]);
                        MeshRenderer[] mrs = go.GetComponentsInChildren<MeshRenderer>(true);
                        for (int m = 0; m < mrs.Length; m++)
                            if (mrs[m] != null && mrs[m].sharedMaterial != null && !mrs[m].sharedMaterial.enableInstancing)
                                mrs[m].sharedMaterial.enableInstancing = true;
                        go.SetActive(false);
                        _pools[(int)PoolKind.MicroTwig].Add(new PooledItem
                        {
                            kind = PoolKind.MicroTwig,
                            go = go,
                            tf = go.transform,
                            unitLen = Mathf.Max(0.25f, alongZ ? b.size.z : b.size.x),
                            renderers = mrs
                        });
                    }
                }

                // Pool dedicado de Hongos Colosales PBR (10-16m dentro del bosque jugable, GPU Instancing real)
                if (reg.propGiantMushroom != null)
                {
                    Bounds b = MeasureLocalBounds(reg.propGiantMushroom);
                    float lowerStemR = MeasureLowerStemRadiusNormalized(reg.propGiantMushroom, 0.28f);
                    for (int i = 0; i < 14; i++)
                    {
                        GameObject go = Instantiate(reg.propGiantMushroom, _poolRoot);
                        go.name = $"Pool_ColossalMushroom_{i}";
                        SetShadows(go, true);
                        MeshRenderer[] cmrs = go.GetComponentsInChildren<MeshRenderer>(true);
                        for (int m = 0; m < cmrs.Length; m++)
                            if (cmrs[m] != null && cmrs[m].sharedMaterial != null && !cmrs[m].sharedMaterial.enableInstancing)
                                cmrs[m].sharedMaterial.enableInstancing = true;
                        go.SetActive(false);
                        _pools[(int)PoolKind.ColossalMushroom].Add(new PooledItem
                        {
                            kind = PoolKind.ColossalMushroom,
                            go = go,
                            tf = go.transform,
                            unitH = Mathf.Max(0.25f, b.size.y),
                            unitLowerStemR = lowerStemR,
                            stemOrLogCollider = go.GetComponent<CapsuleCollider>(),
                            renderers = cmrs
                        });
                    }
                }

                // Pool de Raices Rastreras semienterradas (reutiliza MossyLog, hundidas 75-85%, 0 colision, 0 sombras, GPU Instancing)
                if (reg.propMossyLog != null)
                {
                    Bounds b = MeasureLocalBounds(reg.propMossyLog);
                    bool alongZ = b.size.z >= b.size.x;
                    for (int i = 0; i < 36; i++)
                    {
                        GameObject go = Instantiate(reg.propMossyLog, _poolRoot);
                        go.name = $"Pool_CreepingRoot_{i}";
                        SetShadows(go, false);
                        EnsureMaterialsInstancing(go);
                        Collider[] cols = go.GetComponentsInChildren<Collider>(true);
                        for (int c = 0; c < cols.Length; c++) if (cols[c] != null) Destroy(cols[c]);
                        go.SetActive(false);
                        _pools[(int)PoolKind.CreepingRoot].Add(new PooledItem
                        {
                            kind = PoolKind.CreepingRoot,
                            go = go,
                            tf = go.transform,
                            unitH = Mathf.Max(0.15f, b.size.y),
                            unitMaxY = b.max.y,
                            unitLen = Mathf.Max(0.25f, alongZ ? b.size.z : b.size.x),
                            longAlongZ = alongZ,
                            renderers = go.GetComponentsInChildren<MeshRenderer>(true)
                        });
                    }
                }
            }

            // Pool de Helechos y matas micorrizicas (crossed-cards 24 tris, AlphaClip SDF + viento + GPU Instancing)
            BuildFernClusterPool(116);

            // Pools de Ruinas Post-Humanas (2 de cada arquetipo = 6 pre-alocadas)
            RuinIsPbrByPool[0] = reg != null && reg.ruinBatteryCellPrefab != null;
            RuinIsPbrByPool[1] = reg != null && reg.ruinSolarPanelPrefab != null;
            RuinIsPbrByPool[2] = reg != null && reg.ruinPipeDebrisPrefab != null;
            IsUsingPbrRuinPrefabsDebug = RuinIsPbrByPool[0] && RuinIsPbrByPool[1] && RuinIsPbrByPool[2];

            BuildRuinPool(PoolKind.RuinBattery, PostHumanRuinArchetype.BatteryCell, reg != null ? reg.ruinBatteryCellPrefab : null, 2);
            BuildRuinPool(PoolKind.RuinSolar, PostHumanRuinArchetype.SolarPanel, reg != null ? reg.ruinSolarPanelPrefab : null, 2);
            BuildRuinPool(PoolKind.RuinPipe, PostHumanRuinArchetype.PipeDebris, reg != null ? reg.ruinPipeDebrisPrefab : null, 2);
        }

        private void BuildFernClusterPool(int count)
        {
            if (_fernClusterMesh == null)
                _fernClusterMesh = CreateFernClusterMesh();

            if (_fernClusterMat == null)
            {
                Shader sh = Shader.Find("Primordia/BioFoliageWind");
                if (sh != null)
                {
                    _fernClusterMat = new Material(sh) { enableInstancing = true };
                    _fernClusterMat.SetColor("_BaseColor", new Color(0.11f, 0.24f, 0.14f, 1f));
                    _fernClusterMat.SetColor("_TipColor", new Color(0.24f, 0.44f, 0.24f, 1f));
                    _fernClusterMat.SetColor("_GlowColor", new Color(0.14f, 0.88f, 0.78f, 1f));
                    _fernClusterMat.SetFloat("_GlowStrength", 0.15f);
                    _fernClusterMat.SetFloat("_WindSpeed", 1.45f);
                    _fernClusterMat.SetFloat("_WindStrength", 0.13f);
                    _fernClusterMat.SetFloat("_Cutoff", 0.44f);
                }
            }
            if (_fernClusterMat == null) return;

            for (int i = 0; i < count; i++)
            {
                var go = new GameObject($"Pool_FernCluster_{i}");
                go.transform.SetParent(_poolRoot, false);
                var mf = go.AddComponent<MeshFilter>();
                mf.sharedMesh = _fernClusterMesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = _fernClusterMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = true;
                go.SetActive(false);
                _pools[(int)PoolKind.FernCluster].Add(new PooledItem
                {
                    kind = PoolKind.FernCluster,
                    go = go,
                    tf = go.transform,
                    unitH = 1.0f,
                    renderers = new[] { mr }
                });
            }
        }

        /// <summary>
        /// Crea un abanico de 4 frondas arqueadas (3 segmentos = 6 tris c/u -> 24 tris exactos).
        /// Base en y = -0.04 m para enraizar en suelo y puntas hasta y ~ 1.0 m.
        /// </summary>
        private static Mesh CreateFernClusterMesh()
        {
            const int frondCount = 4;
            const int segs = 3;
            int vertsPerFrond = (segs + 1) * 2;
            var verts = new Vector3[frondCount * vertsPerFrond];
            var norms = new Vector3[verts.Length];
            var uvs = new Vector2[verts.Length];
            var cols = new Color[verts.Length];
            var tris = new int[frondCount * segs * 6];

            float[] yaws = { 0f, 88f, 178f, 266f };
            float[] reachOut = { 1.06f, 0.96f, 1.12f, 0.92f };
            float[] archHeights = { 1.18f, 1.28f, 1.06f, 1.12f };
            float[] halfWidths = { 0.35f, 0.31f, 0.37f, 0.30f };
            float[] frondVars = { 0.12f, 0.39f, 0.68f, 0.91f };
            float[] brightVars = { 0.35f, 0.72f, 0.50f, 0.88f };

            int vBase = 0;
            int tIdx = 0;
            for (int f = 0; f < frondCount; f++)
            {
                Quaternion rotY = Quaternion.Euler(0f, yaws[f], 0f);
                float rOut = reachOut[f];
                float aH = archHeights[f];
                float hw = halfWidths[f];
                Color c = new Color(frondVars[f], brightVars[f], 0f, 1f);

                for (int s = 0; s <= segs; s++)
                {
                    float t = s / (float)segs;
                    // Curva en arco natural: nace vertical en el centro y se inclina hacia afuera
                    float z = Mathf.Pow(t, 1.35f) * rOut;
                    float y = -0.04f + Mathf.Sin(t * Mathf.PI * 0.68f) * aH;
                    Vector3 center = new Vector3(0f, y, z);

                    // Normal ligeramente inclinada hacia arriba/afuera para captar luz lunar y sombreado de 2 caras
                    Vector3 nLocal = new Vector3(0f, Mathf.Lerp(0.65f, 0.92f, t), Mathf.Lerp(-0.76f, 0.38f, t)).normalized;
                    Vector3 nWorld = rotY * nLocal;

                    float w = hw * Mathf.Lerp(0.75f, 1.0f, Mathf.Sin(Mathf.Clamp01(t * 0.95f) * Mathf.PI * 0.78f));
                    verts[vBase + s * 2 + 0] = rotY * (center + new Vector3(-w, 0f, 0f));
                    verts[vBase + s * 2 + 1] = rotY * (center + new Vector3(w, 0f, 0f));
                    norms[vBase + s * 2 + 0] = nWorld;
                    norms[vBase + s * 2 + 1] = nWorld;
                    uvs[vBase + s * 2 + 0] = new Vector2(0f, t);
                    uvs[vBase + s * 2 + 1] = new Vector2(1f, t);
                    cols[vBase + s * 2 + 0] = c;
                    cols[vBase + s * 2 + 1] = c;
                }

                for (int s = 0; s < segs; s++)
                {
                    int i0 = vBase + s * 2;
                    int i1 = i0 + 1;
                    int i2 = i0 + 2;
                    int i3 = i0 + 3;
                    tris[tIdx++] = i0; tris[tIdx++] = i2; tris[tIdx++] = i1;
                    tris[tIdx++] = i1; tris[tIdx++] = i2; tris[tIdx++] = i3;
                }
                vBase += vertsPerFrond;
            }

            var mesh = new Mesh { name = "Mesh_Era3FernCluster_24tris" };
            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.uv = uvs;
            mesh.colors = cols;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void EnsureMaterialsInstancing(GameObject go)
        {
            MeshRenderer[] mrs = go.GetComponentsInChildren<MeshRenderer>(true);
            for (int m = 0; m < mrs.Length; m++)
                if (mrs[m] != null && mrs[m].sharedMaterial != null && !mrs[m].sharedMaterial.enableInstancing)
                    mrs[m].sharedMaterial.enableInstancing = true;
        }

        private static float SampleMinHeightAround(float x, float z, float radius)
        {
            float h = TerrainRelief.SampleHeight(x, z);
            h = Mathf.Min(h, TerrainRelief.SampleHeight(x + radius, z));
            h = Mathf.Min(h, TerrainRelief.SampleHeight(x - radius, z));
            h = Mathf.Min(h, TerrainRelief.SampleHeight(x, z + radius));
            h = Mathf.Min(h, TerrainRelief.SampleHeight(x, z - radius));
            return h;
        }

        private Material _matRuinBeacon;
        private Mesh _ruinBeaconMesh;
        private readonly Dictionary<Material, Material> _ruinEmissiveMatCache = new Dictionary<Material, Material>();

        private void EnsureRuinBeaconAssets()
        {
            if (_ruinBeaconMesh == null)
                _ruinBeaconMesh = Primordia.Visuals.ProceduralMeshFactory.CreateDiscMesh(1.0f, 24);
            if (_matRuinBeacon == null)
            {
                Shader sh = Shader.Find("Primordia/ShockwavePulse");
                if (sh == null) sh = Shader.Find("Universal Render Pipeline/Unlit");
                _matRuinBeacon = new Material(sh) { enableInstancing = true };
                if (_matRuinBeacon.HasProperty("_Color"))
                {
                    _matRuinBeacon.SetColor("_Color", PrimordiaPalette.Hex("#6BFF38"));
                    _matRuinBeacon.SetFloat("_Alpha", 0.55f);
                }
                else
                {
                    _matRuinBeacon.SetColor("_BaseColor", new Color(0.42f, 1.0f, 0.22f, 0.45f));
                }
                _matRuinBeacon.renderQueue = 3010;
            }
        }

        private void ApplyRuinAssimilatedVisual(PooledItem ruin, bool assimilated)
        {
            if (ruin == null) return;
            if (ruin.ruinBeaconGo != null)
            {
                ruin.ruinBeaconGo.SetActive(assimilated);
                if (assimilated && ruin.tf != null)
                {
                    float invSX = 1f / Mathf.Max(0.1f, ruin.tf.localScale.x);
                    float invSY = 1f / Mathf.Max(0.1f, ruin.tf.localScale.y);
                    ruin.ruinBeaconGo.transform.localScale = new Vector3(invSX * 7.8f, invSY * 0.22f, invSX * 7.8f);
                    ruin.ruinBeaconGo.transform.localPosition = new Vector3(0f, 0.35f * invSY, 0f);
                }
            }
            if (ruin.renderers != null)
            {
                if (assimilated)
                {
                    Color neon = Color.Lerp(PrimordiaPalette.Hex("#6BFF38"), PrimordiaPalette.Hex("#38E8FF"), 0.42f);
                    _propMpb.Clear();
                    _propMpb.SetColor("_EmissionColor", neon * 1.65f);
                    for (int i = 0; i < ruin.renderers.Length; i++)
                    {
                        if (ruin.renderers[i] != null && ruin.renderers[i].gameObject != ruin.ruinBeaconGo)
                            ruin.renderers[i].SetPropertyBlock(_propMpb);
                    }
                }
                else
                {
                    for (int i = 0; i < ruin.renderers.Length; i++)
                    {
                        if (ruin.renderers[i] != null && ruin.renderers[i].gameObject != ruin.ruinBeaconGo)
                            ruin.renderers[i].SetPropertyBlock(null);
                    }
                }
            }
            if (ruin.ruinHazePs != null)
            {
                var main = ruin.ruinHazePs.main;
                main.startColor = assimilated
                    ? new ParticleSystem.MinMaxGradient(new Color(0.42f, 1.0f, 0.22f, 0.42f), new Color(0.22f, 0.91f, 1.0f, 0.46f))
                    : new ParticleSystem.MinMaxGradient(new Color(0.42f, 0.92f, 0.24f, 0.20f), new Color(0.22f, 0.78f, 0.52f, 0.18f));
                var em = ruin.ruinHazePs.emission;
                em.rateOverTime = assimilated ? 9.5f : 3.5f;
            }
        }

        private void RefreshActiveRuinVisuals()
        {
            for (int p = (int)PoolKind.RuinBattery; p <= (int)PoolKind.RuinPipe; p++)
            {
                List<PooledItem> list = _pools[p];
                for (int i = 0; i < list.Count; i++)
                {
                    PooledItem item = list[i];
                    if (!item.inUse) continue;
                    int rIdx = FindRuinIndex(item.ownerChunk);
                    bool assimilated = rIdx >= 0 && rIdx < _ruinAssimilated.Length && _ruinAssimilated[rIdx];
                    ApplyRuinAssimilatedVisual(item, assimilated);
                }
            }
        }

        private void BuildRuinPool(PoolKind kind, PostHumanRuinArchetype archetype, GameObject optionalPrefab, int count)
        {
            EnsureRuinBeaconAssets();
            Bounds measured = optionalPrefab != null ? MeasureLocalBounds(optionalPrefab) : new Bounds(Vector3.zero, Vector3.one);
            bool alongZ = measured.size.z >= measured.size.x;
            float uH = Mathf.Max(0.25f, measured.size.y);
            float uLen = Mathf.Max(0.25f, alongZ ? measured.size.z : measured.size.x);
            float uShort = Mathf.Max(0.20f, alongZ ? measured.size.x : measured.size.z);
            float uFoot = Mathf.Max(0.25f, Mathf.Max(measured.size.x, measured.size.z));

            for (int i = 0; i < count; i++)
            {
                GameObject go;
                ParticleSystem hazePs = null;
                if (optionalPrefab != null)
                {
                    go = Instantiate(optionalPrefab, _poolRoot);
                    SetShadows(go, true);
                    Collider[] cols = go.GetComponentsInChildren<Collider>(true);
                    for (int c = 0; c < cols.Length; c++) if (cols[c] != null) Destroy(cols[c]);
                    MeshRenderer[] mrs = go.GetComponentsInChildren<MeshRenderer>(true);
                    for (int m = 0; m < mrs.Length; m++)
                    {
                        if (mrs[m] != null && mrs[m].sharedMaterial != null)
                        {
                            Material src = mrs[m].sharedMaterial;
                            if (!src.IsKeywordEnabled("_EMISSION") && src.HasProperty("_EmissionColor"))
                            {
                                if (!_ruinEmissiveMatCache.TryGetValue(src, out Material cloned))
                                {
                                    cloned = new Material(src) { enableInstancing = true };
                                    cloned.EnableKeyword("_EMISSION");
                                    cloned.SetColor("_EmissionColor", Color.black);
                                    _ruinEmissiveMatCache[src] = cloned;
                                }
                                mrs[m].sharedMaterial = cloned;
                            }
                            else if (!src.enableInstancing)
                            {
                                src.enableInstancing = true;
                            }
                        }
                    }
                    hazePs = AttachRadioactiveHaze(go.transform);
                }
                else
                {
                    go = BuildProceduralRuin(archetype, out hazePs);
                    go.transform.SetParent(_poolRoot, false);
                }
                GameObject beaconGo = new GameObject("AssimilatedBeacon");
                beaconGo.transform.SetParent(go.transform, false);
                beaconGo.AddComponent<MeshFilter>().sharedMesh = _ruinBeaconMesh;
                MeshRenderer beaconMr = beaconGo.AddComponent<MeshRenderer>();
                beaconMr.sharedMaterial = _matRuinBeacon;
                beaconMr.shadowCastingMode = ShadowCastingMode.Off;
                beaconMr.receiveShadows = false;
                beaconGo.SetActive(false);

                go.name = $"Pool_{kind}_{i}";
                go.SetActive(false);
                _pools[(int)kind].Add(new PooledItem
                {
                    kind = kind,
                    go = go,
                    tf = go.transform,
                    unitH = uH,
                    unitLen = uLen,
                    unitShort = uShort,
                    unitFoot = uFoot,
                    longAlongZ = alongZ,
                    renderers = go.GetComponentsInChildren<MeshRenderer>(true),
                    ruinHazePs = hazePs,
                    ruinBeaconGo = beaconGo
                });
            }
        }

        private GameObject BuildProceduralRuin(PostHumanRuinArchetype archetype, out ParticleSystem hazePs)
        {
            var root = new GameObject($"Ruin_{archetype}");

            GameObject MakePart(PrimitiveType type, string name, Vector3 pos, Vector3 rot, Vector3 scale, Material mat, bool castShadows = true)
            {
                GameObject p = GameObject.CreatePrimitive(type);
                p.name = name;
                Collider col = p.GetComponent<Collider>();
                if (col != null) Destroy(col);
                p.transform.SetParent(root.transform, false);
                p.transform.localPosition = pos;
                p.transform.localEulerAngles = rot;
                p.transform.localScale = scale;
                var mr = p.GetComponent<MeshRenderer>();
                if (mr != null)
                {
                    mr.sharedMaterial = mat;
                    mr.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                    mr.receiveShadows = true;
                }
                return p;
            }

            switch (archetype)
            {
                case PostHumanRuinArchetype.BatteryCell:
                    // Base de concreto fracturado + cilindro metalico corroído inclinado + fisura emisiva verde-acido
                    MakePart(PrimitiveType.Cylinder, "Pad", new Vector3(0f, 0.25f, 0f), Vector3.zero, new Vector3(4.8f, 0.35f, 4.8f), _matRuinConcrete);
                    MakePart(PrimitiveType.Cylinder, "CellBody", new Vector3(0f, 2.0f, 0.15f), new Vector3(11f, 0f, -8f), new Vector3(3.1f, 2.2f, 3.1f), _matRuinSteel);
                    MakePart(PrimitiveType.Cylinder, "RustBand", new Vector3(0.18f, 2.55f, 0.22f), new Vector3(11f, 0f, -8f), new Vector3(3.22f, 0.42f, 3.22f), _matRuinRust);
                    MakePart(PrimitiveType.Cube, "AcidCrackA", new Vector3(0.25f, 1.85f, 1.48f), new Vector3(11f, 12f, -8f), new Vector3(0.24f, 2.35f, 0.26f), _matRuinGlow, castShadows: false);
                    MakePart(PrimitiveType.Cube, "AcidCrackB", new Vector3(-0.95f, 1.45f, -0.95f), new Vector3(11f, 42f, -8f), new Vector3(0.20f, 1.55f, 0.22f), _matRuinGlow, castShadows: false);
                    break;

                case PostHumanRuinArchetype.SolarPanel:
                    // Pedestal de concreto + marco de acero inclinado + placa oscura agrietada + venas de fuga cobre/verde
                    MakePart(PrimitiveType.Cube, "Pedestal", new Vector3(0f, 0.65f, 0f), new Vector3(0f, 0f, 0f), new Vector3(2.8f, 1.4f, 2.2f), _matRuinConcrete);
                    MakePart(PrimitiveType.Cylinder, "Post", new Vector3(0f, 1.65f, -0.2f), new Vector3(14f, 0f, 6f), new Vector3(0.7f, 1.4f, 0.7f), _matRuinRust);
                    MakePart(PrimitiveType.Cube, "PanelFrame", new Vector3(0f, 2.65f, 0.25f), new Vector3(36f, 0f, -12f), new Vector3(5.6f, 0.24f, 3.8f), _matRuinSteel);
                    MakePart(PrimitiveType.Cube, "PanelSeam1", new Vector3(-1.1f, 2.74f, 0.25f), new Vector3(36f, 0f, -12f), new Vector3(0.14f, 0.14f, 3.65f), _matRuinGlow, castShadows: false);
                    MakePart(PrimitiveType.Cube, "PanelSeam2", new Vector3(1.1f, 2.74f, 0.25f), new Vector3(36f, 0f, -12f), new Vector3(0.14f, 0.14f, 3.65f), _matRuinRust, castShadows: false);
                    break;

                case PostHumanRuinArchetype.PipeDebris:
                    // Tuberia industrial semienterrada + viga oxidada cruzada + residuo brillante en la boca
                    MakePart(PrimitiveType.Cube, "SlabBase", new Vector3(0f, 0.35f, 0f), new Vector3(4f, 18f, -5f), new Vector3(5.4f, 0.75f, 3.6f), _matRuinConcrete);
                    MakePart(PrimitiveType.Cylinder, "MainPipe", new Vector3(-0.3f, 1.45f, 0f), new Vector3(0f, 18f, 82f), new Vector3(2.2f, 2.9f, 2.2f), _matRuinRust);
                    MakePart(PrimitiveType.Cube, "IBeam", new Vector3(1.1f, 2.05f, 0.35f), new Vector3(-18f, -30f, 24f), new Vector3(0.55f, 3.8f, 0.95f), _matRuinSteel);
                    MakePart(PrimitiveType.Cylinder, "GlowCore", new Vector3(-2.75f, 1.05f, 0.78f), new Vector3(0f, 18f, 82f), new Vector3(1.45f, 0.28f, 1.45f), _matRuinGlow, castShadows: false);
                    break;
            }

            hazePs = AttachRadioactiveHaze(root.transform);
            return root;
        }

        private ParticleSystem AttachRadioactiveHaze(Transform parent)
        {
            var go = new GameObject("RadioactiveHaze");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 0.55f, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 32;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.2f, 3.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.65f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.55f, 1.25f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.42f, 1.00f, 0.22f, 0.48f),
                new Color(0.92f, 0.56f, 0.16f, 0.38f));

            var em = ps.emission;
            em.enabled = true;
            em.rateOverTime = 5.5f;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 8.5f;
            shape.radiusThickness = 0.35f;
            shape.rotation = new Vector3(-90f, 0f, 0f);

            var colLife = ps.colorOverLifetime;
            colLife.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.75f, 0.3f), new GradientAlphaKey(0f, 1f) });
            colLife.color = g;

            var pr = go.GetComponent<ParticleSystemRenderer>();
            if (pr != null)
            {
                pr.shadowCastingMode = ShadowCastingMode.Off;
                pr.receiveShadows = false;
                if (_matRuinHaze != null) pr.sharedMaterial = _matRuinHaze;
            }
            return ps;
        }

        private PooledItem RentFromPool(PoolKind kind, Vector2Int owner)
        {
            List<PooledItem> list = _pools[(int)kind];
            for (int i = 0; i < list.Count; i++)
            {
                if (!list[i].inUse)
                {
                    PooledItem item = list[i];
                    item.inUse = true;
                    item.ownerChunk = owner;
                    item.hasObsA = false;
                    item.hasObsB = false;
                    item.hasObb = false;
                    item.hasObbB = false;
                    item.hasCap = false;
                    PoolReusesDebug++;
                    return item;
                }
            }
            return null;
        }

        private void ReleaseChunkItems(Vector2Int chunk)
        {
            for (int p = 0; p < _pools.Length; p++)
            {
                List<PooledItem> list = _pools[p];
                for (int i = 0; i < list.Count; i++)
                {
                    PooledItem item = list[i];
                    if (item.inUse && item.ownerChunk == chunk)
                    {
                        item.inUse = false;
                        item.hasObsA = false;
                        item.hasObsB = false;
                        item.hasObb = false;
                        item.hasObbB = false;
                        item.hasCap = false;
                        if (item.ruinHazePs != null) item.ruinHazePs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                        if (item.ruinBeaconGo != null) item.ruinBeaconGo.SetActive(false);
                        if (p >= (int)PoolKind.RuinBattery && p <= (int)PoolKind.RuinPipe)
                            ApplyRuinAssimilatedVisual(item, false);
                        item.go.SetActive(false);
                    }
                }
            }
        }

        public void UpdateForPlayerPosition(Vector3 playerPos, bool forceRefresh = false)
        {
            if (!_initialized) return;
            Vector2Int targetChunk = WorldToChunk(playerPos);
            if (!forceRefresh && targetChunk == _currentChunk)
                return;

            _currentChunk = targetChunk;

            // Calcular ventana 3x3 dentro de [-3, +3]
            _chunkRemoveBuf.Clear();
            foreach (Vector2Int existing in _activeChunks)
            {
                if (Mathf.Abs(existing.x - targetChunk.x) > 1 || Mathf.Abs(existing.y - targetChunk.y) > 1)
                    _chunkRemoveBuf.Add(existing);
            }
            for (int i = 0; i < _chunkRemoveBuf.Count; i++)
            {
                Vector2Int rc = _chunkRemoveBuf[i];
                ReleaseChunkItems(rc);
                _activeChunks.Remove(rc);
            }

            _chunkAddBuf.Clear();
            for (int dz = -1; dz <= 1; dz++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    int cx = targetChunk.x + dx;
                    int cz = targetChunk.y + dz;
                    if (cx < GridMin || cx > GridMax || cz < GridMin || cz > GridMax) continue;
                    var nc = new Vector2Int(cx, cz);
                    if (!_activeChunks.Contains(nc))
                    {
                        _activeChunks.Add(nc);
                        _chunkAddBuf.Add(nc);
                    }
                }
            }
            for (int i = 0; i < _chunkAddBuf.Count; i++)
                PopulateChunk(_chunkAddBuf[i]);

            // La malla deslizante del terreno la centra Scale3MycorrhizalRig alrededor del jugador (sin clamp en bordes)
            if (_rig != null)
                _rig.SyncSlidingTerrainToPlayer(playerPos);

            // Recopilar centros de ruinas activas para sincronizar particulas radiactivas
            _activeRuinWorldCenters.Clear();
            foreach (Vector2Int ac in _activeChunks)
            {
                if (FindRuinIndex(ac) >= 0)
                    _activeRuinWorldCenters.Add(ChunkCenterWorld(ac, _groundBaseY));
            }
            Primordia.Gameplay.ResourceNodeManager.Instance?.SyncRadioactiveShardsForActiveChunks(_activeRuinWorldCenters);

            RebuildObstaclesAndCaps();
            RefreshBioluminescenceForRestoration(_rig != null ? _rig.ActiveNodeRatio : 0f, force: true);

            ChunkChanged?.Invoke(targetChunk, GetSectorTypeForChunk(targetChunk));
        }

        private void PopulateChunk(Vector2Int chunk)
        {
            Era3SectorType sector = GetSectorTypeForChunk(chunk);
            int seed = (chunk.x * 73856093) ^ (chunk.y * 19349663) ^ 30329;
            var rng = new System.Random(seed);
            Vector3 center = ChunkCenterWorld(chunk, _groundBaseY);

            // Ruina Post-Humana en el centro del chunk (Prefabs PBR colosales con colisiones exactas)
            int ruinIdx = FindRuinIndex(chunk);
            if (ruinIdx >= 0)
            {
                int slot = ruinIdx % 3;
                PoolKind rKind = slot switch
                {
                    0 => PoolKind.RuinBattery,
                    1 => PoolKind.RuinSolar,
                    _ => PoolKind.RuinPipe
                };
                PooledItem ruin = RentFromPool(rKind, chunk);
                if (ruin != null)
                {
                    bool isPbr = RuinIsPbrByPool[slot];
                    float yaw = (float)(rng.NextDouble() * 360.0);
                    float sink = slot == 0 ? 0.25f : (slot == 1 ? 0.20f : 0.15f);
                    float ry = _groundBaseY + SampleMinHeightAround(center.x, center.z, 8.0f) - sink;
                    ruin.tf.position = new Vector3(center.x, ry, center.z);
                    ruin.tf.rotation = Quaternion.Euler(0f, yaw, 0f);
                    ruin.worldXZ = new Vector2(center.x, center.z);

                    if (!isPbr)
                    {
                        ruin.tf.localScale = Vector3.one * (slot == 1 ? SolarPanelScaleMultiplier : 1.0f);
                        ruin.hasObsA = true;
                        ruin.obsA = new Vector3(center.x, center.z, slot == 1 ? 3.2f : 2.4f);
                    }
                    else if (slot == 0) // BatteryCell COLOSAL: altura ~12.2m, colisión estrictamente en el tambor metálico central (4.60-5.05m)
                    {
                        float sc = 12.20f / Mathf.Max(0.25f, ruin.unitH);
                        ruin.tf.localScale = Vector3.one * sc;
                        float baseR = Mathf.Min(ruin.unitFoot, ruin.unitLen) * 0.5f * sc;
                        float colR = Mathf.Clamp(baseR * 0.34f, 4.60f, 5.05f);
                        ruin.hasObsA = true;
                        ruin.obsA = new Vector3(center.x, center.z, colR);
                    }
                    else if (slot == 1) // SolarPanel 3.0x COLOSAL: ancho ~60m, pilares asentados en pendientes, area bajo el panel navegable
                    {
                        float baseSc = 20.0f / Mathf.Max(0.25f, ruin.unitLen);
                        float baseH = ruin.unitH * baseSc;
                        if (baseH > 11.50f) baseSc *= (11.50f / baseH);
                        float sc = baseSc * SolarPanelScaleMultiplier;
                        ruin.tf.localScale = Vector3.one * sc;
                        float worldWidth = ruin.unitLen * sc;
                        float worldDepth = ruin.unitShort * sc;
                        Vector3 widthAxis3 = ruin.longAlongZ ? ruin.tf.forward : ruin.tf.right;
                        Vector3 depthAxis3 = ruin.longAlongZ ? ruin.tf.right : ruin.tf.forward;
                        Vector2 wAxis = new Vector2(widthAxis3.x, widthAxis3.z).normalized;
                        Vector2 dAxis = new Vector2(depthAxis3.x, depthAxis3.z).normalized;
                        Vector2 legOffset = wAxis * (worldWidth * 0.35f);
                        Vector2 backOffset = -dAxis * (worldDepth * 0.16f);
                        Vector2 pA = new Vector2(center.x - legOffset.x + backOffset.x, center.z - legOffset.y + backOffset.y);
                        Vector2 pB = new Vector2(center.x + legOffset.x + backOffset.x, center.z + legOffset.y + backOffset.y);
                        float minSupportH = Mathf.Min(
                            SampleMinHeightAround(center.x, center.z, 20.0f),
                            Mathf.Min(TerrainRelief.SampleHeight(pA.x, pA.y), TerrainRelief.SampleHeight(pB.x, pB.y)));
                        ruin.tf.position = new Vector3(center.x, _groundBaseY + minSupportH - 0.65f, center.z);
                        float legR = Mathf.Clamp(worldWidth * 0.048f, 2.20f, 3.80f);
                        ruin.hasObsA = true;
                        ruin.obsA = new Vector3(pA.x, pA.y, legR);
                        ruin.hasObsB = true;
                        ruin.obsB = new Vector3(pB.x, pB.y, legR);
                    }
                    else // PipeDebris COLOSAL: largo ~22.0m, alto ~4.90m (plano en XZ), 2 OBBs cruzados fieles al cuerpo de tuberías
                    {
                        float sc = 22.0f / Mathf.Max(0.25f, ruin.unitLen);
                        float scY = sc;
                        float hScaled = ruin.unitH * sc;
                        if (hScaled > 5.40f || hScaled < 4.50f)
                            scY = 4.90f / Mathf.Max(0.25f, ruin.unitH);
                        ruin.tf.localScale = new Vector3(sc, scY, sc);
                        Vector3 longDir = ruin.longAlongZ ? ruin.tf.forward : ruin.tf.right;
                        Vector2 axisXZ = new Vector2(longDir.x, longDir.z);
                        if (axisXZ.sqrMagnitude < 0.0001f) axisXZ = Vector2.up;
                        axisXZ.Normalize();
                        Vector2 perpXZ = new Vector2(-axisXZ.y, axisXZ.x);
                        ruin.hasObb = true;
                        ruin.obb = new ScaleRig.OrientedBoxObstacle
                        {
                            centerXZ = new Vector2(center.x, center.z),
                            axisXZ = axisXZ,
                            halfLength = Mathf.Clamp(ruin.unitLen * sc * 0.43f, 7.50f, 10.20f),
                            halfWidth = Mathf.Clamp(ruin.unitShort * sc * 0.24f, 2.30f, 3.60f)
                        };
                        ruin.hasObbB = true;
                        ruin.obbB = new ScaleRig.OrientedBoxObstacle
                        {
                            centerXZ = new Vector2(center.x, center.z),
                            axisXZ = perpXZ,
                            halfLength = Mathf.Clamp(ruin.unitShort * sc * 0.41f, 6.20f, 9.20f),
                            halfWidth = Mathf.Clamp(ruin.unitLen * sc * 0.20f, 2.10f, 3.40f)
                        };
                    }

                    ruin.go.SetActive(true);
                    ApplyRuinAssimilatedVisual(ruin, ruinIdx >= 0 && ruinIdx < _ruinAssimilated.Length && _ruinAssimilated[ruinIdx]);
                    // Posicionar emisor de bruma radiactiva en escala mundo estable fuera de la malla solida
                    if (ruin.ruinHazePs != null)
                    {
                        float invSX = 1f / Mathf.Max(0.1f, ruin.tf.localScale.x);
                        float invSY = 1f / Mathf.Max(0.1f, ruin.tf.localScale.y);
                        ruin.ruinHazePs.transform.localScale = new Vector3(invSX, invSY, invSX);
                        ruin.ruinHazePs.transform.localPosition = new Vector3(0f, 0.70f * invSY, 0f);
                        var sh = ruin.ruinHazePs.shape;
                        float baseHazeR = slot == 0 ? 8.2f : (slot == 1 ? 9.2f : 10.6f);
                        sh.radius = IsBiomechActiveInEra3 ? baseHazeR * BiomechRuinScaleMultiplier : baseHazeR;
                        ruin.ruinHazePs.Play();
                    }

                    // Vegetacion de contacto brotando desde el borde exterior de losa/pilares/flancos de las 3 Ruinas Colosales PBR (tintMode=2 acido sutil)
                    if (slot == 0) // BatteryCell: perimetro exterior de la losa de concreto (radio real ~7.5m)
                    {
                        SpawnPropContactFoliage(chunk, ruin.worldXZ, 7.2f, 9.6f, 6, rng, 0.85f, 1.48f, 10f, 18f, tintMode: 2);
                        SpawnPropContactMicroMushrooms(chunk, ruin.worldXZ, 7.3f, 9.5f, 2, rng);
                    }
                    else if (slot == 1) // SolarPanel: alrededor de ambos pilares traseros y base del bastidor
                    {
                        if (ruin.hasObsA) SpawnPropContactFoliage(chunk, new Vector2(ruin.obsA.x, ruin.obsA.y), 1.45f, 3.10f, 2, rng, 0.65f, 1.25f, 10f, 18f, tintMode: 2);
                        if (ruin.hasObsB) SpawnPropContactFoliage(chunk, new Vector2(ruin.obsB.x, ruin.obsB.y), 1.45f, 3.10f, 2, rng, 0.65f, 1.25f, 10f, 18f, tintMode: 2);
                        SpawnPropContactFoliage(chunk, ruin.worldXZ, 3.8f, 6.8f, 2, rng, 0.65f, 1.25f, 8f, 16f, tintMode: 2);
                        SpawnPropContactMicroMushrooms(chunk, ruin.worldXZ, 3.2f, 6.5f, 2, rng);
                    }
                    else // PipeDebris: a lo largo de los flancos de los 2 OBB de tuberias
                    {
                        SpawnObbFlankFoliage(chunk, ruin.obb, 4, rng, 0.68f, 1.32f, tintMode: 2);
                        if (ruin.hasObbB) SpawnObbFlankFoliage(chunk, ruin.obbB, 2, rng, 0.62f, 1.20f, tintMode: 2);
                        SpawnPropContactMicroMushrooms(chunk, ruin.worldXZ, 5.0f, 9.2f, 2, rng);
                    }
                }
            }

            // Presupuesto acotado por chunk para sostener >= 80-90 FPS con 9 chunks simultaneos
            int mushCount = sector == Era3SectorType.StarterClearing ? 1 : (sector == Era3SectorType.PostHumanRuins ? 1 : (sector == Era3SectorType.MotherNodeSanctuary ? 2 : 2));
            int logCount = sector == Era3SectorType.StarterClearing ? 0 : 1;
            int rockCount = sector == Era3SectorType.PredatorNest ? 2 : 1;
            int archCount = sector == Era3SectorType.MycorrhizalForest ? (rng.Next(0, 100) < 55 ? 1 : 0) : (sector == Era3SectorType.MotherNodeSanctuary ? 1 : 0);
            int clusterCount = 1;
            int microRockCount = 0;
            int microTwigCount = 0;
            int colossalCount = (sector == Era3SectorType.MycorrhizalForest || sector == Era3SectorType.PredatorNest)
                ? (rng.Next(0, 100) < 55 ? 2 : 1)
                : 0;

            float clearCenterR = sector == Era3SectorType.StarterClearing ? 13.5f
                : (sector == Era3SectorType.PostHumanRuins ? 17.5f
                : (sector == Era3SectorType.MotherNodeSanctuary ? 14.0f : 5.5f));

            Vector2 PickOffset(float minEdgeDist)
            {
                const float maxPlayablePropCoord = 152f;
                for (int t = 0; t < 12; t++)
                {
                    float ox = (float)(rng.NextDouble() * 2.0 - 1.0) * (ChunkSize * 0.42f);
                    float oz = (float)(rng.NextDouble() * 2.0 - 1.0) * (ChunkSize * 0.42f);
                    if (ox * ox + oz * oz >= minEdgeDist * minEdgeDist)
                        return new Vector2(
                            Mathf.Clamp(center.x + ox, -maxPlayablePropCoord, maxPlayablePropCoord),
                            Mathf.Clamp(center.z + oz, -maxPlayablePropCoord, maxPlayablePropCoord));
                }
                float a = (float)(rng.NextDouble() * Math.PI * 2.0);
                return new Vector2(
                    Mathf.Clamp(center.x + Mathf.Cos(a) * (minEdgeDist + 4f), -maxPlayablePropCoord, maxPlayablePropCoord),
                    Mathf.Clamp(center.z + Mathf.Sin(a) * (minEdgeDist + 4f), -maxPlayablePropCoord, maxPlayablePropCoord));
            }

            for (int i = 0; i < mushCount; i++)
            {
                PooledItem m = RentFromPool(PoolKind.GiantMushroom, chunk);
                if (m == null) break;
                Vector2 wp = PickOffset(clearCenterR);
                float gy = _groundBaseY + SampleMinHeightAround(wp.x, wp.y, 0.75f) - 0.08f;
                float targetH = 2.45f + (float)rng.NextDouble() * 0.95f;
                float sc = targetH / m.unitH;
                m.tf.position = new Vector3(wp.x, gy, wp.y);
                m.tf.rotation = Quaternion.Euler(0f, (float)(rng.NextDouble() * 360.0), 0f);
                m.tf.localScale = Vector3.one * sc;
                m.baseScale = m.tf.localScale;
                m.worldXZ = wp;
                float stemR = Mathf.Clamp(m.unitLowerStemR * sc * 0.85f, 0.38f, 0.70f);
                if (m.stemOrLogCollider != null)
                {
                    float invS = 1f / Mathf.Max(0.01f, sc);
                    m.stemOrLogCollider.radius = stemR * invS;
                    m.stemOrLogCollider.height = Mathf.Max(m.stemOrLogCollider.radius * 2f, m.unitH * 0.65f);
                    m.stemOrLogCollider.center = new Vector3(0f, m.stemOrLogCollider.height * 0.5f, 0f);
                }
                m.hasObsA = true;
                m.obsA = new Vector3(wp.x, wp.y, stemR);
                m.hasCap = true;
                m.capData = new Scale3MycorrhizalRig.GiantMushroomCapData
                {
                    centerXZ = wp,
                    capTopY = gy + targetH,
                    walkableRadius = Mathf.Clamp(targetH * 0.72f, 1.65f, 2.65f),
                    isActive = true,
                    isColossalCanopy = false,
                    isTrampoline = false
                };
                m.go.SetActive(true);
                SpawnPropContactFoliage(chunk, wp, stemR * 1.25f, stemR * 2.00f, 2, rng, 0.65f, 1.18f, 8f, 16f, tintMode: 0);
            }

            for (int i = 0; i < logCount; i++)
            {
                PooledItem l = RentFromPool(PoolKind.MossyLog, chunk);
                if (l == null) break;
                Vector2 wp = PickOffset(clearCenterR + 2f);
                float gy = _groundBaseY + TerrainRelief.SampleHeight(wp.x, wp.y) - 0.06f;
                Vector3 norm = TerrainRelief.SampleNormal(wp.x, wp.y);
                float targetLen = 4.0f + (float)rng.NextDouble() * 0.65f;
                float sc = targetLen / l.unitLen;
                Quaternion rot = Quaternion.FromToRotation(Vector3.up, Vector3.Slerp(Vector3.up, norm, 0.65f))
                    * Quaternion.Euler(0f, (float)(rng.NextDouble() * 360.0), 0f);
                l.tf.position = new Vector3(wp.x, gy, wp.y);
                l.tf.rotation = rot;
                l.tf.localScale = Vector3.one * sc;
                l.worldXZ = wp;
                Vector3 longDir = l.longAlongZ ? l.tf.forward : l.tf.right;
                Vector2 axisXZ = new Vector2(longDir.x, longDir.z);
                if (axisXZ.sqrMagnitude < 0.0001f) axisXZ = Vector2.up;
                axisXZ.Normalize();
                l.hasObb = true;
                l.obb = new ScaleRig.OrientedBoxObstacle
                {
                    centerXZ = wp,
                    axisXZ = axisXZ,
                    halfLength = Mathf.Clamp(targetLen * 0.41f, 1.05f, 2.10f),
                    halfWidth = Mathf.Clamp(l.unitShort * sc * 0.38f, 0.30f, 0.68f)
                };
                l.go.SetActive(true);
                SpawnObbFlankFoliage(chunk, l.obb, 2, rng, 0.56f, 1.08f, tintMode: 0);
            }

            for (int i = 0; i < rockCount; i++)
            {
                PooledItem r = RentFromPool(PoolKind.StratifiedRock, chunk);
                if (r == null) break;
                Vector2 wp = PickOffset(clearCenterR + 1.5f);
                float gy = _groundBaseY + TerrainRelief.SampleHeight(wp.x, wp.y) - 0.12f;
                Vector3 norm = TerrainRelief.SampleNormal(wp.x, wp.y);
                float diameter = 2.0f + (float)rng.NextDouble() * 1.4f;
                float sc = diameter / r.unitFoot;
                r.tf.position = new Vector3(wp.x, gy, wp.y);
                r.tf.rotation = Quaternion.FromToRotation(Vector3.up, Vector3.Slerp(Vector3.up, norm, 0.55f))
                    * Quaternion.Euler(0f, (float)(rng.NextDouble() * 360.0), 0f);
                r.tf.localScale = Vector3.one * sc;
                r.worldXZ = wp;
                r.hasObsA = true;
                r.obsA = new Vector3(wp.x, wp.y, Mathf.Clamp(diameter * 0.36f, 0.65f, 1.40f));
                r.go.SetActive(true);
                SpawnPropContactFoliage(chunk, wp, diameter * 0.52f, diameter * 0.78f, 2, rng, 0.55f, 1.05f, 10f, 18f, tintMode: 0);
            }

            for (int i = 0; i < archCount; i++)
            {
                PooledItem a = RentFromPool(PoolKind.MossyRootArch, chunk);
                if (a == null) break;
                Vector2 wp = PickOffset(clearCenterR + 3.0f);
                float targetSpan = 7.4f + (float)rng.NextDouble() * 1.0f;
                float sc = targetSpan / a.unitSpanX;
                float yaw = (float)(rng.NextDouble() * 360.0);
                a.tf.rotation = Quaternion.Euler(0f, yaw, 0f);
                a.tf.localScale = Vector3.one * sc;
                a.tf.position = new Vector3(wp.x, _groundBaseY, wp.y);
                float hCenter = TerrainRelief.SampleHeight(wp.x, wp.y);
                float hMin = hCenter;
                if (a.archPillarL != null && a.archPillarR != null)
                {
                    Vector3 wL = a.archPillarL.position;
                    Vector3 wR = a.archPillarR.position;
                    hMin = Mathf.Min(hMin, Mathf.Min(TerrainRelief.SampleHeight(wL.x, wL.z), TerrainRelief.SampleHeight(wR.x, wR.z)));
                }
                else
                {
                    Vector3 right = a.tf.right;
                    float off = targetSpan * 0.38f;
                    hMin = Mathf.Min(hMin, Mathf.Min(
                        TerrainRelief.SampleHeight(wp.x - right.x * off, wp.y - right.z * off),
                        TerrainRelief.SampleHeight(wp.x + right.x * off, wp.y + right.z * off)));
                }
                float gy = _groundBaseY + hMin - 0.14f;
                a.tf.position = new Vector3(wp.x, gy, wp.y);
                a.worldXZ = wp;
                if (a.archPillarL != null && a.archPillarR != null)
                {
                    Vector3 wL = a.archPillarL.position;
                    Vector3 wR = a.archPillarR.position;
                    a.hasObsA = true;
                    a.obsA = new Vector3(wL.x, wL.z, Mathf.Clamp(a.archPillarBaseRL * sc, 0.30f, 0.72f));
                    a.hasObsB = true;
                    a.obsB = new Vector3(wR.x, wR.z, Mathf.Clamp(a.archPillarBaseRR * sc, 0.30f, 0.72f));
                }
                else
                {
                    Vector3 right = a.tf.right;
                    float off = targetSpan * 0.38f;
                    float pr = Mathf.Clamp(targetSpan * 0.11f, 0.45f, 0.85f);
                    a.hasObsA = true;
                    a.obsA = new Vector3(wp.x - right.x * off, wp.y - right.z * off, pr);
                    a.hasObsB = true;
                    a.obsB = new Vector3(wp.x + right.x * off, wp.y + right.z * off, pr);
                }
                a.go.SetActive(true);
                // 2 helechos por pilar sin obstruir el paso central del arco
                if (a.hasObsA) SpawnPropContactFoliage(chunk, new Vector2(a.obsA.x, a.obsA.y), 0.70f, 1.50f, 2, rng, 0.62f, 1.18f, 10f, 18f, tintMode: 0);
                if (a.hasObsB) SpawnPropContactFoliage(chunk, new Vector2(a.obsB.x, a.obsB.y), 0.70f, 1.50f, 2, rng, 0.62f, 1.18f, 10f, 18f, tintMode: 0);
            }

            for (int i = 0; i < clusterCount; i++)
            {
                PooledItem cl = RentFromPool(PoolKind.MushroomCluster, chunk);
                if (cl == null) break;
                Vector2 wp = PickOffset(sector == Era3SectorType.MotherNodeSanctuary ? 9.5f : (sector == Era3SectorType.PostHumanRuins ? 14.5f : 4.0f));
                float gy = _groundBaseY + TerrainRelief.SampleHeight(wp.x, wp.y) - 0.03f;
                float targetH = 0.68f + (float)rng.NextDouble() * 0.48f;
                cl.tf.position = new Vector3(wp.x, gy, wp.y);
                cl.tf.rotation = Quaternion.Euler(0f, (float)(rng.NextDouble() * 360.0), 0f);
                cl.tf.localScale = Vector3.one * (targetH / cl.unitH);
                cl.worldXZ = wp;
                cl.go.SetActive(true);
            }

            // Hongos Colosales PBR (10.5-15.7m) dentro del bosque jugable y nidos; colisión solo en el tallo inferior
            for (int i = 0; i < colossalCount; i++)
            {
                PooledItem cm = RentFromPool(PoolKind.ColossalMushroom, chunk);
                if (cm == null) break;
                Vector2 wp = PickOffset(clearCenterR + 4.5f);
                float gy = _groundBaseY + SampleMinHeightAround(wp.x, wp.y, 2.0f) - 0.30f;
                float targetH = 10.5f + (float)rng.NextDouble() * 5.2f;
                float sc = targetH / cm.unitH;
                cm.tf.position = new Vector3(wp.x, gy, wp.y);
                cm.tf.rotation = Quaternion.Euler(0f, (float)(rng.NextDouble() * 360.0), 0f);
                cm.tf.localScale = Vector3.one * sc;
                cm.baseScale = cm.tf.localScale;
                cm.worldXZ = wp;
                float stemR = Mathf.Clamp(cm.unitLowerStemR * sc * 0.84f, 1.55f, 2.35f);
                if (cm.stemOrLogCollider != null)
                {
                    float invS = 1f / Mathf.Max(0.01f, sc);
                    cm.stemOrLogCollider.radius = stemR * invS;
                    cm.stemOrLogCollider.height = Mathf.Max(cm.stemOrLogCollider.radius * 2f, cm.unitH * 0.65f);
                    cm.stemOrLogCollider.center = new Vector3(0f, cm.stemOrLogCollider.height * 0.5f, 0f);
                }
                cm.hasObsA = true;
                cm.obsA = new Vector3(wp.x, wp.y, stemR);
                cm.hasCap = true; // Plataforma one-way: libre por debajo, aterrizable al volar con Apice [E]
                cm.capData = new Scale3MycorrhizalRig.GiantMushroomCapData
                {
                    centerXZ = wp,
                    capTopY = gy + targetH,
                    walkableRadius = Mathf.Clamp(targetH * 0.42f, 4.2f, 6.8f),
                    isActive = true,
                    isColossalCanopy = true,
                    isTrampoline = false
                };
                cm.go.SetActive(true);

                // Raices rastreras semienterradas (75-85% hundidas) y anillo organico de vegetacion visible fuera de los contrafuertes
                SpawnCreepingRootsAround(chunk, wp, 2.6f, 5.4f, 1 + rng.Next(0, 2), rng);
                SpawnPropContactFoliage(chunk, wp, stemR * 1.32f, stemR * 2.05f, 3, rng, 0.85f, 1.50f, 10f, 18f, tintMode: 0);
                SpawnPropContactMicroMushrooms(chunk, wp, stemR * 1.38f, stemR * 2.10f, 1, rng);
            }

            // Micro-dressing 3D: pequenas rocas musgosas y detritus/raices rasantes (0 colision, 0 sombras)
            float microMinR = sector == Era3SectorType.PostHumanRuins ? 14.5f : (sector == Era3SectorType.MotherNodeSanctuary ? 8.2f : 3.5f);
            for (int i = 0; i < microRockCount; i++)
            {
                PooledItem mr = RentFromPool(PoolKind.MicroRock, chunk);
                if (mr == null) break;
                Vector2 wp = PickOffset(microMinR);
                float gy = _groundBaseY + TerrainRelief.SampleHeight(wp.x, wp.y) - 0.10f;
                Vector3 norm = TerrainRelief.SampleNormal(wp.x, wp.y);
                float diam = Mathf.Lerp(0.55f, 1.15f, (float)rng.NextDouble());
                mr.tf.position = new Vector3(wp.x, gy, wp.y);
                mr.tf.rotation = Quaternion.FromToRotation(Vector3.up, Vector3.Slerp(Vector3.up, norm, 0.65f))
                    * Quaternion.Euler(0f, (float)(rng.NextDouble() * 360.0), 0f);
                mr.tf.localScale = Vector3.one * (diam / mr.unitFoot);
                mr.worldXZ = wp;
                mr.go.SetActive(true);
            }

            // Hongo Trampolin elastico (bio-ambar/esmeralda suave)
            if (sector != Era3SectorType.PostHumanRuins)
            {
                List<PooledItem> trPool = _pools[(int)PoolKind.TrampolineMushroom];
                if (trPool != null)
                {
                    int poolIdx = -1;
                    PooledItem tr = null;
                    for (int ti = 0; ti < trPool.Count; ti++)
                    {
                        if (!trPool[ti].inUse) { tr = trPool[ti]; poolIdx = ti; break; }
                    }
                    if (tr != null)
                    {
                        tr.inUse = true;
                        tr.ownerChunk = chunk;
                        tr.hasObsA = false;
                        tr.hasObsB = false;
                        tr.hasObb = false;
                        tr.hasObbB = false;
                        tr.hasCap = false;
                        tr.bounceAnimTimer = 0f;
                        PoolReusesDebug++;
                        Vector2 wp = PickOffset(sector == Era3SectorType.StarterClearing ? 9.5f : clearCenterR + 1.5f);
                        float gy = _groundBaseY + SampleMinHeightAround(wp.x, wp.y, 0.75f) - 0.06f;
                        float targetH = 1.60f + (float)rng.NextDouble() * 0.35f;
                        float sc = targetH / Mathf.Max(0.25f, tr.unitH);
                        tr.tf.position = new Vector3(wp.x, gy, wp.y);
                        tr.tf.rotation = Quaternion.Euler(0f, (float)(rng.NextDouble() * 360.0), 0f);
                        tr.baseScale = new Vector3(sc * 1.42f, sc * 0.72f, sc * 1.42f);
                        tr.tf.localScale = tr.baseScale;
                        tr.worldXZ = wp;
                        float stemR = Mathf.Clamp(tr.unitLowerStemR * sc * 0.65f, 0.36f, 0.54f);
                        tr.hasObsA = true;
                        tr.obsA = new Vector3(wp.x, wp.y, stemR);
                        tr.hasCap = true;
                        tr.capData = new Scale3MycorrhizalRig.GiantMushroomCapData
                        {
                            centerXZ = wp,
                            capTopY = gy + targetH * 0.72f,
                            walkableRadius = Mathf.Clamp(targetH * 1.05f, 1.95f, 2.55f),
                            isActive = true,
                            isColossalCanopy = false,
                            isTrampoline = true,
                            poolItemIndex = poolIdx
                        };
                        if (_propMpb == null) _propMpb = new MaterialPropertyBlock();
                        _propMpb.Clear();
                        _propMpb.SetColor("_BaseColor", PrimordiaPalette.Hex("#D9B84A"));
                        if (tr.renderers != null)
                        {
                            for (int r = 0; r < tr.renderers.Length; r++)
                            {
                                MeshRenderer tmr = tr.renderers[r];
                                if (tmr == null) continue;
                                if (tmr.sharedMaterial != null && tmr.sharedMaterial.HasProperty("_EmissionColor"))
                                    _propMpb.SetColor("_EmissionColor", PrimordiaPalette.Hex("#38D98A") * 0.65f);
                                tmr.SetPropertyBlock(_propMpb);
                            }
                        }
                        tr.go.SetActive(true);
                    }
                }
            }

            for (int i = 0; i < microTwigCount; i++)
            {
                PooledItem mt = RentFromPool(PoolKind.MicroTwig, chunk);
                if (mt == null) break;
                Vector2 wp = PickOffset(microMinR + 1.0f);
                float gy = _groundBaseY + TerrainRelief.SampleHeight(wp.x, wp.y) - 0.12f;
                Vector3 norm = TerrainRelief.SampleNormal(wp.x, wp.y);
                float len = Mathf.Lerp(0.85f, 1.55f, (float)rng.NextDouble());
                mt.tf.position = new Vector3(wp.x, gy, wp.y);
                mt.tf.rotation = Quaternion.FromToRotation(Vector3.up, Vector3.Slerp(Vector3.up, norm, 0.72f))
                    * Quaternion.Euler(0f, (float)(rng.NextDouble() * 360.0), 0f);
                mt.tf.localScale = Vector3.one * (len / mt.unitLen);
                mt.worldXZ = wp;
                mt.go.SetActive(true);
            }

            // Capa media (0.45m - 1.65m): manchones organicos de helechos y raices rastreras por sector
            Vector2 cXZ = new Vector2(center.x, center.z);
            if (sector == Era3SectorType.MotherNodeSanctuary)
            {
                SpawnCreepingRootsAround(chunk, cXZ, 5.5f, 12.5f, 3, rng);
                // Follaje bajo pegado entre las raices del Nodo Madre (estrictamente dentro del BioInteractiveRing, sin taparlo)
                SpawnPropContactFoliage(chunk, cXZ, 2.35f, 3.55f, 3, rng, 0.55f, 0.92f, 10f, 18f, tintMode: 1);
                // 2 manchones agrupados en el borde exterior (sin tapar el claro central r < 9.2m)
                for (int cl = 0; cl < 2; cl++)
                {
                    float ang = (cl / 2f) * Mathf.PI * 2f + (float)(rng.NextDouble() * 0.85);
                    float dist = Mathf.Lerp(10.6f, 15.2f, (float)rng.NextDouble());
                    Vector2 anchor = new Vector2(
                        Mathf.Clamp(cXZ.x + Mathf.Cos(ang) * dist, -152f, 152f),
                        Mathf.Clamp(cXZ.y + Mathf.Sin(ang) * dist, -152f, 152f));
                    SpawnFernPatchAround(chunk, anchor, 0.35f, 1.85f, 1, rng, 0.68f, 1.32f);
                }
            }
            else if (sector == Era3SectorType.PostHumanRuins)
            {
                // Toda la vegetacion del chunk de ruina se concentra en contacto con las grietas/flancos PBR
            }
            else if (sector == Era3SectorType.StarterClearing)
            {
                for (int cl = 0; cl < 2; cl++)
                {
                    Vector2 anchor = PickOffset(10.2f);
                    SpawnFernPatchAround(chunk, anchor, 0.4f, 1.9f, 1, rng, 0.62f, 1.30f);
                }
            }
            else // MycorrhizalForest / PredatorNest
            {
                SpawnCreepingRootsAround(chunk, cXZ, 6.0f, 18.0f, 1 + rng.Next(0, 2), rng);
                Vector2 anchor = PickOffset(5.2f);
                SpawnFernPatchAround(chunk, anchor, 0.45f, 2.2f, 2, rng, 0.58f, 1.48f);
            }
        }

        private bool IsTooCloseToClearings(Vector2 wp)
        {
            // Claro inicial (r < 9.5 m)
            if (wp.sqrMagnitude < 9.5f * 9.5f) return true;
            // Claro central de Nodos Madre (r < 9.2 m)
            for (int i = 0; i < SanctuaryChunks.Length; i++)
            {
                float dx = wp.x - SanctuaryChunks[i].x * ChunkSize;
                float dz = wp.y - SanctuaryChunks[i].y * ChunkSize;
                if (dx * dx + dz * dz < 9.2f * 9.2f) return true;
            }
            // Nucleo de Ruinas PBR (r < 14.2 m)
            for (int i = 0; i < RuinChunks.Length; i++)
            {
                float dx = wp.x - RuinChunks[i].x * ChunkSize;
                float dz = wp.y - RuinChunks[i].y * ChunkSize;
                if (dx * dx + dz * dz < 14.2f * 14.2f) return true;
            }
            return false;
        }

        private void SpawnFernPatchAround(
            Vector2Int chunk,
            Vector2 anchorXZ,
            float minR,
            float maxR,
            int count,
            System.Random rng,
            float minScale,
            float maxScale)
        {
            if (_propMpb == null) _propMpb = new MaterialPropertyBlock();
            for (int i = 0; i < count; i++)
            {
                float ang = (float)(rng.NextDouble() * Math.PI * 2.0);
                float dist = Mathf.Lerp(minR, maxR, (float)rng.NextDouble());
                Vector2 wp = new Vector2(
                    Mathf.Clamp(anchorXZ.x + Mathf.Cos(ang) * dist, -152f, 152f),
                    Mathf.Clamp(anchorXZ.y + Mathf.Sin(ang) * dist, -152f, 152f));
                if (IsTooCloseToClearings(wp)) continue;

                PooledItem f = RentFromPool(PoolKind.FernCluster, chunk);
                if (f == null) return;

                float gy = _groundBaseY + TerrainRelief.SampleHeight(wp.x, wp.y) - 0.03f;
                Vector3 norm = TerrainRelief.SampleNormal(wp.x, wp.y);
                float baseS = Mathf.Lerp(minScale, maxScale, (float)rng.NextDouble());
                float sxz = baseS * Mathf.Lerp(0.88f, 1.14f, (float)rng.NextDouble());
                float sy = baseS * Mathf.Lerp(0.88f, 1.14f, (float)rng.NextDouble());

                f.tf.position = new Vector3(wp.x, gy, wp.y);
                f.tf.rotation = Quaternion.FromToRotation(Vector3.up, Vector3.Slerp(Vector3.up, norm, 0.45f))
                    * Quaternion.Euler(0f, (float)(rng.NextDouble() * 360.0), 0f);
                f.tf.localScale = new Vector3(sxz, sy, sxz);
                f.worldXZ = wp;

                // Paleta organica variada (verde bosque oscuro a puntas esmeralda lunar + toque bioluminiscente)
                float v = (float)rng.NextDouble();
                Color baseCol = Color.Lerp(new Color(0.08f, 0.22f, 0.13f, 1f), new Color(0.14f, 0.30f, 0.16f, 1f), v);
                Color tipCol = Color.Lerp(new Color(0.26f, 0.54f, 0.30f, 1f), new Color(0.36f, 0.62f, 0.34f, 1f), v);
                Color glowCol = Color.Lerp(new Color(0.14f, 0.90f, 0.80f, 1f), new Color(0.28f, 0.95f, 0.66f, 1f), (float)rng.NextDouble());
                _propMpb.Clear();
                _propMpb.SetColor("_BaseColor", baseCol);
                _propMpb.SetColor("_TipColor", tipCol);
                _propMpb.SetColor("_GlowColor", glowCol);
                _propMpb.SetFloat("_WindPhase", (float)(rng.NextDouble() * 6.28318));
                _propMpb.SetFloat("_GlowStrength", Mathf.Lerp(0.12f, 0.28f, (float)rng.NextDouble()));
                if (f.renderers != null)
                {
                    for (int r = 0; r < f.renderers.Length; r++)
                        if (f.renderers[r] != null) f.renderers[r].SetPropertyBlock(_propMpb);
                }
                f.go.SetActive(true);
            }
        }

        private void PlaceFernInstance(
            Vector2Int chunk,
            Vector2 wp,
            Vector2 tiltOutDir,
            float tiltDeg,
            float baseScale,
            int tintMode,
            System.Random rng)
        {
            PooledItem f = RentFromPool(PoolKind.FernCluster, chunk);
            if (f == null) return;
            if (_propMpb == null) _propMpb = new MaterialPropertyBlock();

            float gy = _groundBaseY + TerrainRelief.SampleHeight(wp.x, wp.y) - 0.04f;
            Vector3 norm = TerrainRelief.SampleNormal(wp.x, wp.y);
            float sxz = baseScale * Mathf.Lerp(0.88f, 1.14f, (float)rng.NextDouble());
            float sy = baseScale * Mathf.Lerp(0.88f, 1.14f, (float)rng.NextDouble());

            Vector3 leanAxis = tiltOutDir.sqrMagnitude > 0.001f
                ? new Vector3(tiltOutDir.y, 0f, -tiltOutDir.x).normalized
                : Vector3.right;
            Quaternion tiltRot = Quaternion.AngleAxis(tiltDeg, leanAxis);
            f.tf.position = new Vector3(wp.x, gy, wp.y);
            f.tf.rotation = tiltRot * Quaternion.FromToRotation(Vector3.up, Vector3.Slerp(Vector3.up, norm, 0.40f))
                * Quaternion.Euler(0f, (float)(rng.NextDouble() * 360.0), 0f);
            f.tf.localScale = new Vector3(sxz, sy, sxz);
            f.worldXZ = wp;

            float v = (float)rng.NextDouble();
            Color baseCol, tipCol, glowCol;
            float glowStr;
            if (tintMode == 1) // Nodo Madre: verde-cian humedo
            {
                baseCol = Color.Lerp(new Color(0.10f, 0.34f, 0.30f, 1f), new Color(0.16f, 0.44f, 0.36f, 1f), v);
                tipCol = Color.Lerp(new Color(0.28f, 0.78f, 0.68f, 1f), new Color(0.40f, 0.88f, 0.76f, 1f), v);
                glowCol = new Color(0.14f, 0.96f, 0.86f, 1f);
                glowStr = Mathf.Lerp(0.26f, 0.42f, v);
            }
            else if (tintMode == 2) // Ruinas PBR: musgo-oliva con acento acido sutil
            {
                baseCol = Color.Lerp(new Color(0.18f, 0.36f, 0.14f, 1f), new Color(0.28f, 0.46f, 0.16f, 1f), v);
                tipCol = Color.Lerp(new Color(0.46f, 0.78f, 0.26f, 1f), new Color(0.60f, 0.90f, 0.30f, 1f), v);
                glowCol = new Color(0.44f, 1.00f, 0.24f, 1f);
                glowStr = Mathf.Lerp(0.24f, 0.38f, v);
            }
            else // Bosque: verde musgo oscuro
            {
                baseCol = Color.Lerp(new Color(0.14f, 0.35f, 0.21f, 1f), new Color(0.22f, 0.46f, 0.25f, 1f), v);
                tipCol = Color.Lerp(new Color(0.36f, 0.74f, 0.42f, 1f), new Color(0.48f, 0.84f, 0.48f, 1f), v);
                glowCol = Color.Lerp(new Color(0.14f, 0.90f, 0.80f, 1f), new Color(0.28f, 0.95f, 0.66f, 1f), (float)rng.NextDouble());
                glowStr = Mathf.Lerp(0.20f, 0.34f, (float)rng.NextDouble());
            }

            _propMpb.Clear();
            _propMpb.SetColor("_BaseColor", baseCol);
            _propMpb.SetColor("_TipColor", tipCol);
            _propMpb.SetColor("_GlowColor", glowCol);
            _propMpb.SetFloat("_WindPhase", (float)(rng.NextDouble() * 6.28318));
            _propMpb.SetFloat("_GlowStrength", glowStr);
            if (f.renderers != null)
            {
                for (int r = 0; r < f.renderers.Length; r++)
                    if (f.renderers[r] != null) f.renderers[r].SetPropertyBlock(_propMpb);
            }
            f.go.SetActive(true);
        }

        private void SpawnPropContactFoliage(
            Vector2Int chunk,
            Vector2 centerXZ,
            float innerR,
            float outerR,
            int count,
            System.Random rng,
            float minScale,
            float maxScale,
            float tiltMinDeg,
            float tiltMaxDeg,
            int tintMode)
        {
            for (int i = 0; i < count; i++)
            {
                float ang = (i / (float)Mathf.Max(1, count)) * Mathf.PI * 2f + (float)(rng.NextDouble() * 0.72 - 0.36);
                float dist = Mathf.Lerp(innerR, outerR, (float)rng.NextDouble());
                Vector2 dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                Vector2 wp = new Vector2(
                    Mathf.Clamp(centerXZ.x + dir.x * dist, -152f, 152f),
                    Mathf.Clamp(centerXZ.y + dir.y * dist, -152f, 152f));
                float scale = Mathf.Lerp(minScale, maxScale, (float)rng.NextDouble());
                float tilt = Mathf.Lerp(tiltMinDeg, tiltMaxDeg, (float)rng.NextDouble());
                PlaceFernInstance(chunk, wp, dir, tilt, scale, tintMode, rng);
            }
        }

        private void SpawnObbFlankFoliage(
            Vector2Int chunk,
            ScaleRig.OrientedBoxObstacle obb,
            int count,
            System.Random rng,
            float minScale,
            float maxScale,
            int tintMode)
        {
            Vector2 axis = obb.axisXZ.sqrMagnitude > 0.001f ? obb.axisXZ.normalized : Vector2.up;
            Vector2 perp = new Vector2(-axis.y, axis.x);
            for (int i = 0; i < count; i++)
            {
                float side = (i % 2 == 0) ? 1f : -1f;
                float along = Mathf.Lerp(-obb.halfLength * 0.92f, obb.halfLength * 0.92f, (float)rng.NextDouble());
                float outOff = obb.halfWidth + Mathf.Lerp(0.35f, 1.05f, (float)rng.NextDouble());
                Vector2 wp = obb.centerXZ + axis * along + perp * (side * outOff);
                wp.x = Mathf.Clamp(wp.x, -152f, 152f);
                wp.y = Mathf.Clamp(wp.y, -152f, 152f);
                float scale = Mathf.Lerp(minScale, maxScale, (float)rng.NextDouble());
                float tilt = Mathf.Lerp(10f, 18f, (float)rng.NextDouble());
                PlaceFernInstance(chunk, wp, perp * side, tilt, scale, tintMode, rng);
            }
        }

        private void SpawnPropContactMicroMushrooms(
            Vector2Int chunk,
            Vector2 centerXZ,
            float innerR,
            float outerR,
            int count,
            System.Random rng)
        {
            for (int i = 0; i < count; i++)
            {
                PooledItem mcl = RentFromPool(PoolKind.MushroomCluster, chunk);
                if (mcl == null) return;
                float ang = (i / (float)Mathf.Max(1, count)) * Mathf.PI * 2f + (float)(rng.NextDouble() * 1.1);
                float dist = Mathf.Lerp(innerR, outerR, (float)rng.NextDouble());
                float mx = Mathf.Clamp(centerXZ.x + Mathf.Cos(ang) * dist, -152f, 152f);
                float mz = Mathf.Clamp(centerXZ.y + Mathf.Sin(ang) * dist, -152f, 152f);
                float mgy = _groundBaseY + TerrainRelief.SampleHeight(mx, mz) - 0.03f;
                float mH = Mathf.Lerp(0.24f, 0.52f, (float)rng.NextDouble());
                mcl.tf.position = new Vector3(mx, mgy, mz);
                mcl.tf.rotation = Quaternion.Euler(0f, (float)(rng.NextDouble() * 360.0), 0f);
                mcl.tf.localScale = Vector3.one * (mH / mcl.unitH);
                mcl.worldXZ = new Vector2(mx, mz);
                mcl.go.SetActive(true);
            }
        }

        private void SpawnCreepingRootsAround(
            Vector2Int chunk,
            Vector2 centerXZ,
            float minR,
            float maxR,
            int count,
            System.Random rng)
        {
            for (int i = 0; i < count; i++)
            {
                float ang = (i / (float)Mathf.Max(1, count)) * Mathf.PI * 2f + (float)(rng.NextDouble() * 1.15);
                float dist = Mathf.Lerp(minR, maxR, (float)rng.NextDouble());
                Vector2 wp = new Vector2(
                    Mathf.Clamp(centerXZ.x + Mathf.Cos(ang) * dist, -152f, 152f),
                    Mathf.Clamp(centerXZ.y + Mathf.Sin(ang) * dist, -152f, 152f));
                // Permitir raices cerca del borde del Santuario (r >= 5.2 m), nunca bajo ruinas ni centro inicial
                if (wp.sqrMagnitude < 9.5f * 9.5f) continue;
                bool inRuin = false;
                for (int r = 0; r < RuinChunks.Length; r++)
                {
                    float dx = wp.x - RuinChunks[r].x * ChunkSize;
                    float dz = wp.y - RuinChunks[r].y * ChunkSize;
                    if (dx * dx + dz * dz < 14.5f * 14.5f) { inRuin = true; break; }
                }
                if (inRuin) continue;

                PooledItem rt = RentFromPool(PoolKind.CreepingRoot, chunk);
                if (rt == null) return;

                float targetLen = Mathf.Lerp(4.8f, 7.2f, (float)rng.NextDouble());
                float sc = targetLen / rt.unitLen;
                // Hundida 75-85% dentro del suelo: sobresale unicamente 0.25m - 0.65m
                float protrudeH = Mathf.Lerp(0.28f, 0.58f, (float)rng.NextDouble());
                float gy = _groundBaseY + TerrainRelief.SampleHeight(wp.x, wp.y);
                float rootY = gy + protrudeH - rt.unitMaxY * sc;
                Vector3 norm = TerrainRelief.SampleNormal(wp.x, wp.y);
                float radialYaw = Mathf.Atan2(Mathf.Cos(ang), Mathf.Sin(ang)) * Mathf.Rad2Deg + (float)(rng.NextDouble() * 64.0 - 32.0);
                rt.tf.position = new Vector3(wp.x, rootY, wp.y);
                rt.tf.rotation = Quaternion.FromToRotation(Vector3.up, Vector3.Slerp(Vector3.up, norm, 0.85f))
                    * Quaternion.Euler(0f, radialYaw, 0f);
                rt.tf.localScale = Vector3.one * sc;
                rt.worldXZ = wp;
                rt.go.SetActive(true);
            }
        }

        public void RebuildObstaclesAndCaps()
        {
            if (_rig == null) return;
            _activeObstacles.Clear();
            _activeObbObstacles.Clear();
            _activeCaps.Clear();

            for (int p = 0; p < _pools.Length; p++)
            {
                List<PooledItem> list = _pools[p];
                for (int i = 0; i < list.Count; i++)
                {
                    PooledItem item = list[i];
                    if (!item.inUse) continue;
                    if (item.hasObsA) _activeObstacles.Add(item.obsA);
                    if (item.hasObsB) _activeObstacles.Add(item.obsB);
                    if (item.hasObb) _activeObbObstacles.Add(item.obb);
                    if (item.hasObbB) _activeObbObstacles.Add(item.obbB);
                    if (item.hasCap && item.capData != null) _activeCaps.Add(item.capData);
                }
            }

            // Registrar colisión circular estricta en el tronco central de los 7 Nodos Madre colosales
            for (int i = 0; i < SanctuaryChunks.Length; i++)
            {
                Vector3 sp = GetSanctuaryWorldPosition(i);
                float trunkR = _rig.GetMotherNodeTrunkRadius(i);
                _activeObstacles.Add(new Vector3(sp.x, sp.z, trunkR));
            }

            _rig.ApplyChunkObstaclesAndCaps(_activeObstacles, _activeObbObstacles, _activeCaps);
        }

        public void RefreshBioluminescenceForRestoration(float ratio, bool force = false)
        {
            if (!force && Mathf.Abs(ratio - _lastAppliedPurifyRatio) < 0.01f) return;
            _lastAppliedPurifyRatio = ratio;
            if (_propMpb == null) return;

            // Sutil realce bioluminiscente en cumulos y hongos de sectores purificados (vía MPB, sin instanciar materiales)
            float boost = Mathf.Lerp(1.0f, 1.32f, ratio);
            for (int p = 0; p < _pools.Length; p++)
            {
                if ((p >= 5 && p <= 7) || p == (int)PoolKind.FernCluster || p == (int)PoolKind.CreepingRoot || p == (int)PoolKind.TrampolineMushroom) continue; // No sobrescribir MPB de ruinas, helechos, raices ni trampolines
                List<PooledItem> list = _pools[p];
                for (int i = 0; i < list.Count; i++)
                {
                    PooledItem item = list[i];
                    if (!item.inUse || item.renderers == null) continue;
                    bool purified = IsPositionInPurifiedInfluence(new Vector3(item.worldXZ.x, 0f, item.worldXZ.y));
                    if (!purified) continue;

                    Color tint = Color.Lerp(Color.white, new Color(0.84f, 1.08f, 1.04f, 1f), ratio * 0.65f);
                    _propMpb.Clear();
                    _propMpb.SetColor("_BaseColor", tint);
                    if (p == (int)PoolKind.MushroomCluster || p == (int)PoolKind.GiantMushroom || p == (int)PoolKind.ColossalMushroom)
                        _propMpb.SetColor("_EmissionColor", new Color(0.08f * boost, 0.34f * boost, 0.38f * boost, 1f));
                    for (int r = 0; r < item.renderers.Length; r++)
                        if (item.renderers[r] != null) item.renderers[r].SetPropertyBlock(_propMpb);
                }
            }
        }

        public void RefreshRuinZoneVisualsForPathway(bool force = false)
        {
            bool bio = IsBiomechActiveInEra3;
            if (!force && bio == _lastBiomechZoneVisualState) return;
            _lastBiomechZoneVisualState = bio;
            float acidR = EffectiveRuinAcidSoilRadius;
            for (int i = 0; i < RuinChunks.Length && i < 6; i++)
            {
                Vector3 rp = GetRuinWorldPosition(i);
                _ruinShaderZones[i] = new Vector4(rp.x, rp.z, acidR, 1f);
            }
            Shader.SetGlobalVectorArray("_PrimordiaRuinZones", _ruinShaderZones);
            for (int slot = 0; slot < 3; slot++)
            {
                PoolKind kind = slot switch { 0 => PoolKind.RuinBattery, 1 => PoolKind.RuinSolar, _ => PoolKind.RuinPipe };
                List<PooledItem> list = _pools[(int)kind];
                if (list == null) continue;
                float baseHazeR = slot == 0 ? 8.2f : (slot == 1 ? 9.2f : 10.6f);
                for (int i = 0; i < list.Count; i++)
                {
                    if (list[i].ruinHazePs == null) continue;
                    var sh = list[i].ruinHazePs.shape;
                    sh.radius = bio ? baseHazeR * BiomechRuinScaleMultiplier : baseHazeR;
                }
            }
            Primordia.Gameplay.ResourceNodeManager.Instance?.SyncRadioactiveShardsForActiveChunks(_activeRuinWorldCenters);
        }

        public bool IsRuinAssimilated(int ruinIndex) => ruinIndex >= 0 && ruinIndex < _ruinAssimilated.Length && _ruinAssimilated[ruinIndex];
        public int GetRuinShardProgress(int ruinIndex) => (ruinIndex >= 0 && ruinIndex < _ruinShardsCollected.Length) ? _ruinShardsCollected[ruinIndex] : 0;

        public int GetNearestRuinIndex(Vector3 worldPos)
        {
            int bestIdx = -1;
            float bestD = float.MaxValue;
            for (int i = 0; i < RuinChunks.Length; i++)
            {
                Vector3 p = GetRuinWorldPosition(i);
                float d = Vector2.Distance(new Vector2(worldPos.x, worldPos.z), new Vector2(p.x, p.z));
                if (d < bestD) { bestD = d; bestIdx = i; }
            }
            return bestIdx;
        }

        public bool RecordRadioactiveShardAt(Vector3 worldPos)
        {
            int idx = GetNearestRuinIndex(worldPos);
            if (idx < 0 || idx >= _ruinShardsCollected.Length) return false;
            if (_ruinAssimilated[idx]) return false;
            _ruinShardsCollected[idx] = Mathf.Min(ShardsRequiredPerRuin, _ruinShardsCollected[idx] + 1);
            if (_ruinShardsCollected[idx] >= ShardsRequiredPerRuin)
            {
                _ruinAssimilated[idx] = true;
                int total = AssimilatedRuinCount;
                Vector3 rp = GetRuinWorldPosition(idx);
                Primordia.Visuals.ShockwavePulseEffect.Instance?.SpawnPulse(rp, 14f);
                Primordia.Visuals.ShockwavePulseEffect.Instance?.EmitOrganicAreaSpores(
                    rp + Vector3.up * 1.2f, 5.5f,
                    PrimordiaPalette.Hex("#6BFF38"), PrimordiaPalette.Hex("#38E8FF"), 28, 3.0f, 9.5f);
                Primordia.UI.PrimordiaHUD.Instance?.ShowCombatBanner(
                    LocalizationManager.Format("era3.banner.ruin_assimilated", Mathf.Min(total, TargetAssimilatedRuins), TargetAssimilatedRuins),
                    PrimordiaPalette.Hex("#6BFF38"));
                RefreshActiveRuinVisuals();
                RuinAssimilated?.Invoke(idx, total);
                return true;
            }
            return false;
        }

        public void ForceAssimilateRuinForQA(int ruinIndex)
        {
            if (ruinIndex < 0 || ruinIndex >= _ruinAssimilated.Length || _ruinAssimilated[ruinIndex]) return;
            _ruinShardsCollected[ruinIndex] = ShardsRequiredPerRuin;
            _ruinAssimilated[ruinIndex] = true;
            RefreshActiveRuinVisuals();
            RuinAssimilated?.Invoke(ruinIndex, AssimilatedRuinCount);
        }

        public void ResetRuinAssimilation()
        {
            Array.Clear(_ruinShardsCollected, 0, _ruinShardsCollected.Length);
            Array.Clear(_ruinAssimilated, 0, _ruinAssimilated.Length);
            RefreshActiveRuinVisuals();
        }

        public List<int> ExportAssimilatedRuinIndices()
        {
            var list = new List<int>(6);
            for (int i = 0; i < _ruinAssimilated.Length; i++)
                if (_ruinAssimilated[i]) list.Add(i);
            return list;
        }

        public void RestoreAssimilatedRuinIndices(List<int> indices)
        {
            ResetRuinAssimilation();
            if (indices == null) return;
            for (int i = 0; i < indices.Count; i++)
            {
                int idx = indices[i];
                if (idx >= 0 && idx < _ruinAssimilated.Length)
                {
                    _ruinAssimilated[idx] = true;
                    _ruinShardsCollected[idx] = ShardsRequiredPerRuin;
                }
            }
            RefreshActiveRuinVisuals();
        }

        public bool TryGetNearestUnassimilatedRuin(Vector3 fromPos, out Vector3 worldPos, out float dist, out int ruinIdx)
        {
            worldPos = Vector3.zero;
            dist = float.MaxValue;
            ruinIdx = -1;
            for (int i = 0; i < RuinChunks.Length; i++)
            {
                if (_ruinAssimilated[i]) continue;
                Vector3 p = GetRuinWorldPosition(i);
                float d = Vector2.Distance(new Vector2(fromPos.x, fromPos.z), new Vector2(p.x, p.z));
                if (d < dist) { dist = d; worldPos = p; ruinIdx = i; }
            }
            return ruinIdx >= 0;
        }

        public bool TryGetNearestRadioactiveZoneInfo(
            Vector3 worldPos,
            Vector3 moveDir,
            out Vector3 nearestCenter,
            out float distToCenter,
            out float effectiveAcidRadius,
            out float effectiveCoreRadius,
            out bool isNearPerimeter,
            out bool isHeadingToward)
        {
            nearestCenter = Vector3.zero;
            distToCenter = float.MaxValue;
            effectiveAcidRadius = EffectiveRuinAcidSoilRadius;
            effectiveCoreRadius = EffectiveRuinCoreRadius;
            isNearPerimeter = false;
            isHeadingToward = false;

            bool found = false;
            for (int i = 0; i < RuinChunks.Length; i++)
            {
                Vector3 rp = ChunkCenterWorld(RuinChunks[i], _groundBaseY);
                float dx = rp.x - worldPos.x;
                float dz = rp.z - worldPos.z;
                float dSq = dx * dx + dz * dz;
                if (dSq < distToCenter * distToCenter)
                {
                    distToCenter = Mathf.Sqrt(dSq);
                    nearestCenter = rp;
                    found = true;
                }
            }
            if (!found) return false;

            isNearPerimeter = distToCenter <= effectiveAcidRadius + 14.0f;
            float distFromEdge = Mathf.Max(0f, distToCenter - effectiveAcidRadius);
            if (moveDir.sqrMagnitude > 0.04f && distFromEdge <= 40.0f)
            {
                float toX = nearestCenter.x - worldPos.x;
                float toZ = nearestCenter.z - worldPos.z;
                float toLen = Mathf.Sqrt(toX * toX + toZ * toZ);
                float mLen = Mathf.Sqrt(moveDir.x * moveDir.x + moveDir.z * moveDir.z);
                if (toLen > 0.001f && mLen > 0.001f)
                {
                    float dot = (moveDir.x * toX + moveDir.z * toZ) / (mLen * toLen);
                    isHeadingToward = dot >= 0.65f;
                }
            }
            return true;
        }

        public bool IsInRadioactiveCore(Vector3 worldPos, out float intensity01)
            => IsInRadioactiveCore(worldPos, out intensity01, out _, out _);

        public bool IsInRadioactiveCore(Vector3 worldPos, out float intensity01, out Vector3 nearestRuinCenter, out int nearestRuinIndex)
        {
            intensity01 = 0f;
            nearestRuinCenter = Vector3.zero;
            nearestRuinIndex = -1;
            float effR = EffectiveRuinCoreRadius;
            float rSq = effR * effR;
            for (int i = 0; i < RuinChunks.Length; i++)
            {
                Vector3 rp = ChunkCenterWorld(RuinChunks[i], _groundBaseY);
                float dx = worldPos.x - rp.x;
                float dz = worldPos.z - rp.z;
                float dSq = dx * dx + dz * dz;
                if (dSq < rSq)
                {
                    float t = 1f - Mathf.Sqrt(dSq) / effR;
                    if (t > intensity01)
                    {
                        intensity01 = t;
                        nearestRuinCenter = rp;
                        nearestRuinIndex = i;
                    }
                }
            }
            return intensity01 > 0f;
        }

        public bool IsPositionInPurifiedInfluence(Vector3 worldPos)
        {
            if (_rig == null || _rig.AwakeMotherNodeCount == 0) return false;
            float rSq = PurifiedInfluenceRadius * PurifiedInfluenceRadius;
            for (int i = 0; i < SanctuaryChunks.Length; i++)
            {
                if (!_rig.IsMotherNodeAwake(i)) continue;
                Vector3 sp = ChunkCenterWorld(SanctuaryChunks[i], 0f);
                float dx = worldPos.x - sp.x;
                float dz = worldPos.z - sp.z;
                if (dx * dx + dz * dz <= rSq) return true;
            }
            return false;
        }

        public float GetRuinCollisionRadiusForWorldPos(Vector3 ruinCenter)
        {
            Vector2Int chunk = WorldToChunk(ruinCenter);
            int ruinIdx = FindRuinIndex(chunk);
            if (ruinIdx < 0) return 2.6f;
            int slot = ruinIdx % 3;
            PoolKind kind = slot switch
            {
                0 => PoolKind.RuinBattery,
                1 => PoolKind.RuinSolar,
                _ => PoolKind.RuinPipe
            };
            List<PooledItem> list = _pools[(int)kind];
            if (slot == 1) return 6.2f; // SolarPanel 3x: fragmentos accesibles bajo el panel y cerca de pilares
            for (int i = 0; i < list.Count; i++)
            {
                PooledItem item = list[i];
                if (!item.inUse || item.ownerChunk != chunk) continue;
                if (item.hasObsA && !item.hasObsB) return Mathf.Max(3.2f, item.obsA.z);
                if (item.hasObsA && item.hasObsB)
                {
                    float halfSpan = Vector2.Distance(new Vector2(item.obsA.x, item.obsA.y), new Vector2(item.obsB.x, item.obsB.y)) * 0.5f;
                    return Mathf.Max(3.8f, halfSpan * 0.72f);
                }
                if (item.hasObb) return Mathf.Max(4.2f, Mathf.Max(item.obb.halfLength, item.obb.halfWidth));
            }
            return slot == 0 ? 4.40f : (slot == 1 ? 5.20f : 8.80f);
        }

        public bool TryGetNearestUnpurifiedMotherNode(Vector3 fromPos, out Vector3 worldPos, out float dist)
        {
            worldPos = Vector3.zero;
            dist = float.MaxValue;
            bool found = false;
            for (int i = 0; i < SanctuaryChunks.Length; i++)
            {
                if (_rig != null && _rig.IsMotherNodeAwake(i)) continue;
                Vector3 p = (_rig != null && i < _rig.TotalMotherNodes)
                    ? _rig.GetMotherNodePosition(i)
                    : GetSanctuaryWorldPosition(i);
                float d = Vector2.Distance(new Vector2(fromPos.x, fromPos.z), new Vector2(p.x, p.z));
                if (d < dist)
                {
                    dist = d;
                    worldPos = p;
                    found = true;
                }
            }
            return found;
        }

        public bool TryGetActiveRuinWorldBounds(int ruinIndex, out Bounds wb, out bool isPbr, out bool instancingOk)
        {
            wb = default;
            isPbr = false;
            instancingOk = false;
            if (ruinIndex < 0 || ruinIndex >= RuinChunks.Length) return false;
            Vector2Int chunk = RuinChunks[ruinIndex];
            int slot = ruinIndex % 3;
            PoolKind kind = slot switch
            {
                0 => PoolKind.RuinBattery,
                1 => PoolKind.RuinSolar,
                _ => PoolKind.RuinPipe
            };
            List<PooledItem> list = _pools[(int)kind];
            for (int i = 0; i < list.Count; i++)
            {
                PooledItem item = list[i];
                if (!item.inUse || item.ownerChunk != chunk || item.renderers == null || item.renderers.Length == 0) continue;
                bool hasB = false;
                instancingOk = true;
                for (int r = 0; r < item.renderers.Length; r++)
                {
                    MeshRenderer mr = item.renderers[r];
                    if (mr == null) continue;
                    if (mr.sharedMaterial == null || !mr.sharedMaterial.enableInstancing) instancingOk = false;
                    if (!hasB) { wb = mr.bounds; hasB = true; }
                    else wb.Encapsulate(mr.bounds);
                }
                isPbr = RuinIsPbrByPool[slot];
                return hasB;
            }
            return false;
        }

        public bool TryGetNearestRuin(Vector3 fromPos, out Vector3 worldPos, out float dist)
        {
            worldPos = Vector3.zero;
            dist = float.MaxValue;
            bool found = false;
            for (int i = 0; i < RuinChunks.Length; i++)
            {
                Vector3 p = GetRuinWorldPosition(i);
                float d = Vector2.Distance(new Vector2(fromPos.x, fromPos.z), new Vector2(p.x, p.z));
                if (d < dist)
                {
                    dist = d;
                    worldPos = p;
                    found = true;
                }
            }
            return found;
        }

        private void BuildTrampolinePool(Era3AssetRegistry reg)
        {
            if (_pools[(int)PoolKind.TrampolineMushroom] == null)
                _pools[(int)PoolKind.TrampolineMushroom] = new List<PooledItem>(18);

            GameObject srcPrefab = reg != null ? reg.propGiantMushroom : null;
            Bounds b = srcPrefab != null ? MeasureLocalBounds(srcPrefab) : new Bounds(new Vector3(0f, 0.5f, 0f), new Vector3(1.4f, 1.0f, 1.4f));
            float lowerStemR = srcPrefab != null ? MeasureLowerStemRadiusNormalized(srcPrefab, 0.28f) : 0.22f;

            for (int i = 0; i < 18; i++)
            {
                GameObject go;
                if (srcPrefab != null)
                {
                    go = Instantiate(srcPrefab, _poolRoot);
                    go.name = $"Pool_TrampolineMushroom_{i}";
                    SetShadows(go, false);
                    EnsureMaterialsInstancing(go);
                    Collider[] cols = go.GetComponentsInChildren<Collider>(true);
                    for (int c = 0; c < cols.Length; c++) if (cols[c] != null) Destroy(cols[c]);
                }
                else
                {
                    go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    go.name = $"Pool_TrampolineMushroom_{i}";
                    go.transform.SetParent(_poolRoot, false);
                    Destroy(go.GetComponent<Collider>());
                }
                go.SetActive(false);
                _pools[(int)PoolKind.TrampolineMushroom].Add(new PooledItem
                {
                    kind = PoolKind.TrampolineMushroom,
                    go = go,
                    tf = go.transform,
                    unitH = Mathf.Max(0.25f, b.size.y),
                    unitLowerStemR = lowerStemR,
                    renderers = go.GetComponentsInChildren<MeshRenderer>(true)
                });
            }
        }

        private void BuildMicroFaunaPool()
        {
            if (_microFaunaRoot != null) return;
            var rootGo = new GameObject("__Era3MicroFaunaPool");
            rootGo.transform.SetParent(_rig != null ? _rig.transform : transform, false);
            _microFaunaRoot = rootGo.transform;

            // Polilla / micro-insecto ligero de 2 alas (4 tris por ala = 8 tris)
            _microFaunaMesh = new Mesh { name = "Mesh_MicroFaunaMoth_8tris" };
            _microFaunaMesh.vertices = new[]
            {
                new Vector3(0f, 0f, 0.14f),
                new Vector3(0f, 0f, -0.14f),
                new Vector3(-0.22f, 0.06f, 0.10f),
                new Vector3(-0.18f, 0.02f, -0.12f),
                new Vector3(0.22f, 0.06f, 0.10f),
                new Vector3(0.18f, 0.02f, -0.12f)
            };
            _microFaunaMesh.triangles = new[]
            {
                0, 2, 1, 1, 2, 3,
                0, 1, 4, 1, 5, 4
            };
            _microFaunaMesh.RecalculateNormals();
            _microFaunaMesh.RecalculateBounds();

            Shader sh = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            _microFaunaMat = new Material(sh) { enableInstancing = true };
            _microFaunaMat.SetColor("_BaseColor", new Color(0.75f, 0.96f, 0.92f, 1f));
            _microFaunaMpb = new MaterialPropertyBlock();

            _microFauna.Clear();
            for (int i = 0; i < MicroFaunaPoolSize; i++)
            {
                var go = new GameObject($"MicroFauna_{i}");
                go.transform.SetParent(_microFaunaRoot, false);
                var mf = go.AddComponent<MeshFilter>();
                mf.sharedMesh = _microFaunaMesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = _microFaunaMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                go.SetActive(false);
                _microFauna.Add(new MicroFaunaActor
                {
                    go = go,
                    tf = go.transform,
                    mr = mr,
                    flutterPhase = i * 1.17f,
                    orbitAngle = i * (Mathf.PI * 2f / MicroFaunaPoolSize)
                });
            }
        }

        public void TriggerTrampolineBounceAnim(int poolItemIndex)
        {
            List<PooledItem> trPool = _pools[(int)PoolKind.TrampolineMushroom];
            if (trPool == null || poolItemIndex < 0 || poolItemIndex >= trPool.Count) return;
            trPool[poolItemIndex].bounceAnimTimer = 0.65f;
        }

        public bool IsPointBlockedByRuinPillar(Vector2 xz, float clearance)
        {
            for (int slot = 0; slot < 3; slot++)
            {
                PoolKind kind = slot switch { 0 => PoolKind.RuinBattery, 1 => PoolKind.RuinSolar, _ => PoolKind.RuinPipe };
                List<PooledItem> list = _pools[(int)kind];
                if (list == null) continue;
                for (int i = 0; i < list.Count; i++)
                {
                    PooledItem item = list[i];
                    if (!item.inUse) continue;
                    if (item.hasObsA)
                    {
                        float r = item.obsA.z + clearance;
                        float dx = xz.x - item.obsA.x;
                        float dz = xz.y - item.obsA.y;
                        if (dx * dx + dz * dz <= r * r) return true;
                    }
                    if (item.hasObsB)
                    {
                        float r = item.obsB.z + clearance;
                        float dx = xz.x - item.obsB.x;
                        float dz = xz.y - item.obsB.y;
                        if (dx * dx + dz * dz <= r * r) return true;
                    }
                }
            }
            return false;
        }

        public bool IsBrushingEra3VegetationOrMushroom(Vector3 worldPos, float radius)
        {
            float rSq = radius * radius;
            for (int k = 0; k < 4; k++)
            {
                PoolKind pk = k switch
                {
                    0 => PoolKind.FernCluster,
                    1 => PoolKind.MushroomCluster,
                    2 => PoolKind.GiantMushroom,
                    _ => PoolKind.TrampolineMushroom
                };
                List<PooledItem> list = _pools[(int)pk];
                if (list == null) continue;
                for (int i = 0; i < list.Count; i++)
                {
                    PooledItem item = list[i];
                    if (!item.inUse) continue;
                    float dx = worldPos.x - item.worldXZ.x;
                    float dz = worldPos.z - item.worldXZ.y;
                    if (dx * dx + dz * dz <= rSq) return true;
                }
            }
            return false;
        }

        public bool TryGetActiveWalkableCapForQADebug(bool colossal, bool trampoline, out Scale3MycorrhizalRig.GiantMushroomCapData cap)
        {
            cap = null;
            for (int i = 0; i < _activeCaps.Count; i++)
            {
                var c = _activeCaps[i];
                if (c == null || !c.isActive) continue;
                if (c.isColossalCanopy == colossal && c.isTrampoline == trampoline)
                {
                    cap = c;
                    return true;
                }
            }
            return false;
        }

        public bool TryGetActiveSolarPanelInfoDebug(out Vector3 center, out Vector3 boundsSize, out Vector3 pillarA, out Vector3 pillarB, out float appliedScale)
        {
            center = Vector3.zero;
            boundsSize = Vector3.zero;
            pillarA = Vector3.zero;
            pillarB = Vector3.zero;
            appliedScale = 0f;
            List<PooledItem> list = _pools[(int)PoolKind.RuinSolar];
            if (list == null) return false;
            for (int i = 0; i < list.Count; i++)
            {
                PooledItem item = list[i];
                if (!item.inUse) continue;
                center = item.tf.position;
                pillarA = item.hasObsA ? new Vector3(item.obsA.x, _groundBaseY, item.obsA.y) : center;
                pillarB = item.hasObsB ? new Vector3(item.obsB.x, _groundBaseY, item.obsB.y) : center;
                appliedScale = SolarPanelScaleMultiplier;
                if (item.renderers != null && item.renderers.Length > 0)
                {
                    Bounds b = item.renderers[0].bounds;
                    for (int r = 1; r < item.renderers.Length; r++)
                        if (item.renderers[r] != null) b.Encapsulate(item.renderers[r].bounds);
                    boundsSize = b.size;
                }
                return true;
            }
            return false;
        }

        private void Update()
        {
            if (!_initialized) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            // Animacion elastica de Hongos Trampolin
            List<PooledItem> trPool = _pools[(int)PoolKind.TrampolineMushroom];
            if (trPool != null)
            {
                for (int i = 0; i < trPool.Count; i++)
                {
                    PooledItem tr = trPool[i];
                    if (!tr.inUse || tr.bounceAnimTimer <= 0f) continue;
                    tr.bounceAnimTimer = Mathf.Max(0f, tr.bounceAnimTimer - dt);
                    float elapsed = 0.65f - tr.bounceAnimTimer;
                    float osc = Mathf.Sin(elapsed * 20f) * Mathf.Exp(-4.5f * elapsed);
                    float sy = tr.baseScale.y * (1f - 0.36f * osc);
                    float sxz = tr.baseScale.x * (1f + 0.24f * osc);
                    tr.tf.localScale = new Vector3(sxz, sy, sxz);
                    if (tr.bounceAnimTimer <= 0f)
                        tr.tf.localScale = tr.baseScale;
                }
            }

            // Micro-fauna ambiental reactiva (0 PointLights, 0 allocs)
            if (_microFauna.Count == 0 || Primordia.Player.PlayerOrganismController.Instance == null) return;
            if (_microFaunaNutrientCooldown > 0f) _microFaunaNutrientCooldown = Mathf.Max(0f, _microFaunaNutrientCooldown - dt);
            Vector3 pPos = Primordia.Player.PlayerOrganismController.Instance.transform.position;
            Primordia.Economy.EvolutionBranch path = Primordia.Player.PlayerOrganismController.ResolveEra3Pathway(Primordia.Economy.EconomyManager.Instance);
            float tNow = Time.time;

            for (int i = 0; i < _microFauna.Count; i++)
            {
                MicroFaunaActor m = _microFauna[i];
                if (!m.go.activeSelf)
                {
                    float ang = (i / (float)MicroFaunaPoolSize) * Mathf.PI * 2f;
                    float dist = 9.0f + (i % 4) * 3.8f;
                    m.pos = new Vector3(
                        Mathf.Clamp(pPos.x + Mathf.Cos(ang) * dist, -152f, 152f),
                        _groundBaseY + TerrainRelief.SampleHeight(pPos.x, pPos.z) + 1.25f + (i % 3) * 0.45f,
                        Mathf.Clamp(pPos.z + Mathf.Sin(ang) * dist, -152f, 152f));
                    m.vel = Vector3.zero;
                    m.reactState = MicroFaunaReactState.Idle;
                    m.stateTimer = 0f;
                    m.tf.position = m.pos;
                    m.go.SetActive(true);
                }

                float dx = m.pos.x - pPos.x;
                float dz = m.pos.z - pPos.z;
                float dSq = dx * dx + dz * dz;
                if (dSq > 34f * 34f)
                {
                    float ang = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                    float dist = UnityEngine.Random.Range(10f, 22f);
                    m.pos = new Vector3(
                        Mathf.Clamp(pPos.x + Mathf.Cos(ang) * dist, -152f, 152f),
                        _groundBaseY + TerrainRelief.SampleHeight(pPos.x, pPos.z) + 1.4f,
                        Mathf.Clamp(pPos.z + Mathf.Sin(ang) * dist, -152f, 152f));
                    m.reactState = MicroFaunaReactState.Idle;
                    m.stateTimer = 0f;
                }

                if (m.sparkCooldown > 0f) m.sparkCooldown = Mathf.Max(0f, m.sparkCooldown - dt);

                if (m.stateTimer > 0f)
                {
                    m.stateTimer -= dt;
                    if (m.stateTimer <= 0f) m.reactState = MicroFaunaReactState.Idle;
                }
                else if (dSq <= 7.5f * 7.5f)
                {
                    if (path == Primordia.Economy.EvolutionBranch.Symbiotic)
                    {
                        m.reactState = MicroFaunaReactState.Curious;
                        m.stateTimer = 4.0f;
                        MicroFaunaSymCuriousCountDebug++;
                        if (_microFaunaNutrientCooldown <= 0f)
                        {
                            _microFaunaNutrientCooldown = 14.0f;
                            Primordia.Gameplay.ResourceNodeManager.Instance?.TrySpawnSymbioticBloomNutrient(m.pos);
                        }
                    }
                    else if (path == Primordia.Economy.EvolutionBranch.Seismic)
                    {
                        m.reactState = MicroFaunaReactState.Flee;
                        m.stateTimer = 2.2f;
                        MicroFaunaPredFleeCountDebug++;
                    }
                    else if (path == Primordia.Economy.EvolutionBranch.TechRadioactive)
                    {
                        m.reactState = MicroFaunaReactState.ZapDart;
                        m.stateTimer = 1.6f;
                        MicroFaunaBioSparkCountDebug++;
                        if (m.sparkCooldown <= 0f)
                        {
                            m.sparkCooldown = 0.35f;
                            Primordia.Visuals.ShockwavePulseEffect.Instance?.SpawnIonizedBrushSparks(m.pos, 2);
                        }
                    }
                }

                Vector3 desiredVel;
                if (m.reactState == MicroFaunaReactState.Curious)
                {
                    m.orbitAngle += dt * 2.4f;
                    Vector3 goal = pPos + new Vector3(Mathf.Cos(m.orbitAngle) * 2.9f, 1.45f + Mathf.Sin(tNow * 3f + m.flutterPhase) * 0.45f, Mathf.Sin(m.orbitAngle) * 2.9f);
                    desiredVel = (goal - m.pos) * 3.2f;
                }
                else if (m.reactState == MicroFaunaReactState.Flee)
                {
                    Vector3 away = new Vector3(dx, 0.35f, dz);
                    if (away.sqrMagnitude < 0.01f) away = Vector3.right;
                    desiredVel = away.normalized * 11.5f;
                }
                else if (m.reactState == MicroFaunaReactState.ZapDart)
                {
                    Vector3 away = new Vector3(dx, 0.25f, dz);
                    if (away.sqrMagnitude < 0.01f) away = Vector3.right;
                    away.Normalize();
                    Vector3 side = new Vector3(-away.z, 0f, away.x) * ((i % 2 == 0) ? 1f : -1f);
                    desiredVel = (away * 0.65f + side * 0.75f).normalized * 10.5f;
                }
                else
                {
                    float swayX = Mathf.Cos(tNow * 0.85f + m.flutterPhase) * 1.4f;
                    float swayZ = Mathf.Sin(tNow * 1.15f + m.flutterPhase * 1.3f) * 1.4f;
                    float targetY = _groundBaseY + TerrainRelief.SampleHeight(m.pos.x, m.pos.z) + 1.35f + Mathf.Sin(tNow * 2.1f + m.flutterPhase) * 0.35f;
                    desiredVel = new Vector3(swayX, (targetY - m.pos.y) * 2.0f, swayZ);
                }

                m.vel = Vector3.Lerp(m.vel, desiredVel, 1f - Mathf.Exp(-5.5f * dt));
                m.pos += m.vel * dt;
                m.tf.position = m.pos;
                float flap = 0.70f + 0.45f * Mathf.Sin(tNow * (m.reactState == MicroFaunaReactState.Idle ? 14f : 24f) + m.flutterPhase);
                m.tf.localScale = new Vector3(1.1f, flap, 1.1f);
                if (m.vel.sqrMagnitude > 0.04f)
                {
                    Vector3 flat = new Vector3(m.vel.x, 0f, m.vel.z);
                    if (flat.sqrMagnitude > 0.01f)
                        m.tf.rotation = Quaternion.LookRotation(flat.normalized, Vector3.up);
                }
            }
        }

        private static void SetShadows(GameObject go, bool cast)
        {
            Renderer[] rends = go.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < rends.Length; i++)
            {
                if (rends[i] == null) continue;
                rends[i].shadowCastingMode = cast ? ShadowCastingMode.On : ShadowCastingMode.Off;
                rends[i].receiveShadows = true;
            }
        }

        private static Bounds MeasureLocalBounds(GameObject prefab)
        {
            GameObject tmp = Instantiate(prefab, new Vector3(0f, -500f, 0f), Quaternion.identity);
            tmp.transform.localScale = Vector3.one;
            Renderer[] rends = tmp.GetComponentsInChildren<Renderer>(true);
            Bounds b = rends.Length > 0 ? rends[0].bounds : new Bounds(tmp.transform.position, Vector3.one);
            for (int i = 1; i < rends.Length; i++) if (rends[i] != null) b.Encapsulate(rends[i].bounds);
            b.center -= tmp.transform.position;
            DestroyImmediate(tmp);
            return b;
        }

        private static float MeasureLowerStemRadiusNormalized(GameObject prefab, float maxHeightFrac)
        {
            if (prefab == null) return 0.16f;
            GameObject tmp = Instantiate(prefab, new Vector3(0f, -500f, 0f), Quaternion.identity);
            tmp.transform.localScale = Vector3.one;
            Renderer[] rends = tmp.GetComponentsInChildren<Renderer>(true);
            Bounds wb = rends.Length > 0 ? rends[0].bounds : new Bounds(tmp.transform.position, Vector3.one);
            for (int i = 1; i < rends.Length; i++) if (rends[i] != null) wb.Encapsulate(rends[i].bounds);
            float yCut = wb.min.y + wb.size.y * Mathf.Clamp01(maxHeightFrac);
            float minX = float.MaxValue, maxX = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
            int cnt = 0;
            MeshFilter[] mfs = tmp.GetComponentsInChildren<MeshFilter>(true);
            for (int i = 0; i < mfs.Length; i++)
            {
                Mesh m = mfs[i] != null ? mfs[i].sharedMesh : null;
                if (m == null || !m.isReadable) continue;
                Vector3[] v = m.vertices;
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
            DestroyImmediate(tmp);
            if (cnt > 8)
                return Mathf.Max(0.12f, Mathf.Max(maxX - minX, maxZ - minZ) * 0.5f);
            return Mathf.Max(0.12f, Mathf.Min(wb.size.x, wb.size.z) * 0.22f);
        }
    }
}
