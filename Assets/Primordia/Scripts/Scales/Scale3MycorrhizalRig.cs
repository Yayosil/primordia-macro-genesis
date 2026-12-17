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
        private ParticleSystem _footstepDustPool;
        private Material _footstepDustMat;
        private Texture2D _footstepDustTex;

        public int PbrGiantMushroomsCount { get; private set; }
        public int PbrRootArchesCount { get; private set; }
        public int PbrMushroomClustersCount { get; private set; }
        public int PbrMossyLogsCount { get; private set; }
        public int ProceduralFallbackCount { get; private set; }
        public IReadOnlyList<Transform> RootArchTransforms => _rootArchTransforms;
        public int InteractivePropCount => _interactiveProps.Count;
        public int TotalFootstepDustEmittedDebug { get; private set; }

        public const float VeinSpeedBonusRatio = 0.22f;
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

        public Vector3 GetMotherNodePosition(int index)
        {
            if (index < 0 || index >= motherNodes.Count) return Vector3.zero;
            return motherNodes[index].position;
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
        }

        private void OnDestroy()
        {
            if (_footstepDustMat != null) Destroy(_footstepDustMat);
            if (_footstepDustTex != null) Destroy(_footstepDustTex);
            if (Instance == this)
                Instance = null;
        }

        public override void OnScaleActivated()
        {
            base.OnScaleActivated();
            Instance = this;
            EnsurePbrBiomePropsIntegrated();
            RefreshVeinVisuals();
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
            _staticRockObstacles.Clear();
            var rng = new System.Random(30329);

            // Recoger hijos procedurales existentes sin destruir la jerarquia serializada
            var oldMushrooms = new List<Transform>(10);
            var oldLogs = new List<Transform>(8);
            var oldRoots = new List<Transform>(8);
            var oldMiniMushrooms = new List<Transform>(24);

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
                    float approxR = Mathf.Clamp(ch.localScale.x * 1.25f, 0.8f, 2.1f);
                    _staticRockObstacles.Add(new Vector3(ch.localPosition.x, ch.localPosition.z, approxR));
                }
            }

            // 1. Hongos Gigantes PBR (Prop_E3_GiantMushroom_01) con Trufas de Dosel sobre bounds.max.y
            if (reg.propGiantMushroom != null)
            {
                Bounds unitBounds = MeasurePrefabLocalBounds(reg.propGiantMushroom);
                float unitH = Mathf.Max(0.25f, unitBounds.size.y);
                mushroomCaps.Clear();

                for (int i = 0; i < oldMushrooms.Count; i++)
                {
                    Transform old = oldMushrooms[i];
                    old.gameObject.SetActive(false);

                    Vector3 lp = old.localPosition;
                    float gy = groundBaseY + TerrainRelief.SampleHeight(lp.x, lp.z) - 0.04f;
                    float targetHeight = 3.20f + (float)rng.NextDouble() * 0.75f;
                    float uniformScale = targetHeight / unitH;
                    float yaw = old.localEulerAngles.y;

                    // Solo rotacion Y en root para conservar sombrero horizontal y tallo vertical
                    GameObject inst = Instantiate(reg.propGiantMushroom, pbrContainer);
                    inst.name = $"PBR_GiantMushroom_{i}";
                    inst.transform.localPosition = new Vector3(lp.x, gy, lp.z);
                    inst.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
                    inst.transform.localScale = Vector3.one * uniformScale;
                    EnableRealShadows(inst, castShadows: true);

                    Bounds wb = ComputeCombinedRendererBounds(inst);
                    ComputeUpperCapCenterAndRadius(inst, wb, out Vector2 capCenterXZ, out float capR);
                    int capIdx = mushroomCaps.Count;
                    mushroomCaps.Add(new GiantMushroomCapData
                    {
                        centerXZ = capCenterXZ,
                        capTopY = wb.max.y,
                        walkableRadius = capR,
                        isActive = true
                    });
                    Vector3 stemObs = new Vector3(lp.x, lp.z, Mathf.Clamp(capR * 0.34f, 0.55f, 0.95f));
                    _interactiveProps.Add(new InteractivePropEntry
                    {
                        kind = Era3PropKind.GiantMushroom,
                        state = Era3PropState.Intact,
                        rootTf = inst.transform,
                        rootGo = inst,
                        baseLocalPos = inst.transform.localPosition,
                        baseLocalRot = inst.transform.localRotation,
                        baseLocalScale = inst.transform.localScale,
                        worldXZ = new Vector2(lp.x, lp.z),
                        propRadius = Mathf.Clamp(capR * 0.72f, 1.35f, 2.20f),
                        colliders = inst.GetComponentsInChildren<Collider>(true),
                        mushroomCapIndex = capIdx,
                        hasObstacleA = true,
                        obstacleA = stemObs
                    });
                    PbrGiantMushroomsCount++;
                }
            }
            else
            {
                ProceduralFallbackCount++;
                // Conservar obstaculos procedurales de hongos si faltara el prefab
                for (int i = 0; i < oldMushrooms.Count; i++)
                {
                    Vector3 lp = oldMushrooms[i].localPosition;
                    _staticRockObstacles.Add(new Vector3(lp.x, lp.z, 0.85f));
                }
            }

            // 2. Troncos Caidos Musgosos PBR (Prop_E3_MossyLog_01) inclinados al relieve y saltables con [E]
            if (reg.propMossyLog != null)
            {
                Bounds unitBounds = MeasurePrefabLocalBounds(reg.propMossyLog);
                float unitLen = Mathf.Max(0.25f, Mathf.Max(unitBounds.size.z, unitBounds.size.x));

                for (int i = 0; i < oldLogs.Count; i++)
                {
                    Transform old = oldLogs[i];
                    old.gameObject.SetActive(false);

                    Vector3 lp = old.localPosition;
                    float gy = groundBaseY + TerrainRelief.SampleHeight(lp.x, lp.z) - 0.06f;
                    Vector3 normal = TerrainRelief.SampleNormal(lp.x, lp.z);
                    float yaw = old.localEulerAngles.y;
                    float targetLen = 4.0f + (float)rng.NextDouble() * 0.65f;
                    float uniformScale = targetLen / unitLen;

                    Quaternion yawRot = Quaternion.Euler(0f, yaw, 0f);
                    Quaternion slopeTilt = Quaternion.FromToRotation(Vector3.up, Vector3.Slerp(Vector3.up, normal, 0.72f));

                    GameObject inst = Instantiate(reg.propMossyLog, pbrContainer);
                    inst.name = $"PBR_MossyLog_{i}";
                    inst.transform.localPosition = new Vector3(lp.x, gy, lp.z);
                    inst.transform.localRotation = slopeTilt * yawRot;
                    inst.transform.localScale = Vector3.one * uniformScale;
                    EnableRealShadows(inst, castShadows: true);

                    Bounds wb = ComputeCombinedRendererBounds(inst);
                    Vector3 fwd = inst.transform.forward;
                    Vector2 fwdXZ = new Vector2(fwd.x, fwd.z);
                    if (fwdXZ.sqrMagnitude < 0.0001f) fwdXZ = Vector2.up;
                    fwdXZ.Normalize();

                    float halfLen = Mathf.Clamp(unitBounds.size.z * uniformScale * 0.44f, 1.3f, 2.3f);
                    float halfWid = Mathf.Clamp(unitBounds.size.x * uniformScale * 0.40f, 0.42f, 0.85f);
                    var logObb = new OrientedBoxObstacle
                    {
                        centerXZ = new Vector2(wb.center.x, wb.center.z),
                        axisXZ = fwdXZ,
                        halfLength = halfLen,
                        halfWidth = halfWid
                    };
                    _interactiveProps.Add(new InteractivePropEntry
                    {
                        kind = Era3PropKind.MossyLog,
                        state = Era3PropState.Intact,
                        rootTf = inst.transform,
                        rootGo = inst,
                        baseLocalPos = inst.transform.localPosition,
                        baseLocalRot = inst.transform.localRotation,
                        baseLocalScale = inst.transform.localScale,
                        worldXZ = new Vector2(wb.center.x, wb.center.z),
                        propRadius = Mathf.Clamp(halfLen * 0.95f, 1.50f, 2.30f),
                        colliders = inst.GetComponentsInChildren<Collider>(true),
                        hasObb = true,
                        obb = logObb
                    });
                    PbrMossyLogsCount++;
                }
            }
            else
            {
                ProceduralFallbackCount++;
                for (int i = 0; i < oldLogs.Count; i++)
                {
                    Vector3 lp = oldLogs[i].localPosition;
                    _staticRockObstacles.Add(new Vector3(lp.x, lp.z, 1.0f));
                }
            }

            // 3. Arcos de Raices Musgosas PBR (Prop_E3_MossyRootArch_01) enmarcando rutas micorrizicas con paso central libre
            _rootArchTransforms.Clear();
            if (reg.propMossyRootArch != null)
            {
                for (int i = 0; i < oldRoots.Count; i++)
                    oldRoots[i].gameObject.SetActive(false);

                Bounds unitBounds = MeasurePrefabLocalBounds(reg.propMossyRootArch);
                float unitSpanX = Mathf.Max(0.25f, unitBounds.size.x);

                int archCount = Mathf.Min(5, veinSegments.Count);
                var usedArchSpots = new List<Vector2>(archCount);
                for (int v = 0; v < veinSegments.Count && _rootArchTransforms.Count < archCount; v++)
                {
                    VeinSegmentData seg = veinSegments[(v * 2) % veinSegments.Count];
                    if (seg.nodeFrom < 0 || seg.nodeFrom >= motherNodes.Count || seg.nodeTo < 0 || seg.nodeTo >= motherNodes.Count)
                        continue;

                    Vector3 a = motherNodes[seg.nodeFrom].position;
                    Vector3 b = motherNodes[seg.nodeTo].position;
                    Vector3 mid = Vector3.Lerp(a, b, 0.5f);
                    Vector2 midXZ = new Vector2(mid.x, mid.z);

                    bool tooClose = false;
                    for (int u = 0; u < usedArchSpots.Count; u++)
                    {
                        if (Vector2.Distance(midXZ, usedArchSpots[u]) < 7.5f) { tooClose = true; break; }
                    }
                    if (tooClose) continue;
                    usedArchSpots.Add(midXZ);

                    Vector3 dir = b - a;
                    dir.y = 0f;
                    if (dir.sqrMagnitude < 0.001f) dir = Vector3.forward;
                    dir.Normalize();

                    float targetSpan = 7.4f + (float)rng.NextDouble() * 1.0f;
                    float uniformScale = targetSpan / unitSpanX;
                    float gy = groundBaseY + TerrainRelief.SampleHeight(mid.x, mid.z) - 0.08f;

                    GameObject inst = Instantiate(reg.propMossyRootArch, pbrContainer);
                    inst.name = $"PBR_MossyRootArch_{_rootArchTransforms.Count}";
                    inst.transform.localPosition = new Vector3(mid.x, gy, mid.z);
                    inst.transform.localRotation = Quaternion.LookRotation(dir, Vector3.up);
                    inst.transform.localScale = Vector3.one * uniformScale;
                    EnableRealShadows(inst, castShadows: true);

                    // Leer posiciones reales de PillarCollider_L/R del prefab para dejar paso central libre
                    Transform pLCol = inst.transform.Find("PillarCollider_L");
                    Transform pRCol = inst.transform.Find("PillarCollider_R");
                    Vector3 pillarObsL;
                    Vector3 pillarObsR;
                    if (pLCol != null && pRCol != null)
                    {
                        CapsuleCollider cL = pLCol.GetComponent<CapsuleCollider>();
                        CapsuleCollider cR = pRCol.GetComponent<CapsuleCollider>();
                        Vector3 wL = pLCol.position;
                        Vector3 wR = pRCol.position;
                        float rL = cL != null ? Mathf.Clamp(cL.radius * uniformScale, 0.40f, 0.95f) : 0.60f;
                        float rR = cR != null ? Mathf.Clamp(cR.radius * uniformScale, 0.40f, 0.95f) : 0.60f;
                        pillarObsL = new Vector3(wL.x, wL.z, rL);
                        pillarObsR = new Vector3(wR.x, wR.z, rR);
                    }
                    else
                    {
                        Vector3 right = inst.transform.right;
                        float pillarOffset = targetSpan * 0.38f;
                        float pillarRadius = Mathf.Clamp(targetSpan * 0.11f, 0.45f, 0.90f);
                        Vector3 pL = inst.transform.position - right * pillarOffset;
                        Vector3 pR = inst.transform.position + right * pillarOffset;
                        pillarObsL = new Vector3(pL.x, pL.z, pillarRadius);
                        pillarObsR = new Vector3(pR.x, pR.z, pillarRadius);
                    }

                    _interactiveProps.Add(new InteractivePropEntry
                    {
                        kind = Era3PropKind.MossyRootArch,
                        state = Era3PropState.Intact,
                        rootTf = inst.transform,
                        rootGo = inst,
                        baseLocalPos = inst.transform.localPosition,
                        baseLocalRot = inst.transform.localRotation,
                        baseLocalScale = inst.transform.localScale,
                        worldXZ = new Vector2(mid.x, mid.z),
                        propRadius = Mathf.Clamp(targetSpan * 0.42f, 2.50f, 3.60f),
                        colliders = inst.GetComponentsInChildren<Collider>(true),
                        hasObstacleA = true,
                        obstacleA = pillarObsL,
                        hasObstacleB = true,
                        obstacleB = pillarObsR
                    });

                    _rootArchTransforms.Add(inst.transform);
                    PbrRootArchesCount++;
                }
            }
            else
            {
                ProceduralFallbackCount++;
                for (int i = 0; i < oldRoots.Count; i++)
                {
                    Vector3 lp = oldRoots[i].localPosition;
                    _staticRockObstacles.Add(new Vector3(lp.x, lp.z, 0.95f));
                }
            }

            // 4. Cumulos Fungicos PBR (Prop_E3_MushroomCluster_01) con GPU Instancing alrededor de Nodos Madre y perimetro
            if (reg.propMushroomCluster != null)
            {
                for (int i = 0; i < oldMiniMushrooms.Count; i++)
                    oldMiniMushrooms[i].gameObject.SetActive(false);

                Bounds unitBounds = MeasurePrefabLocalBounds(reg.propMushroomCluster);
                float unitH = Mathf.Max(0.25f, unitBounds.size.y);

                for (int n = 0; n < motherNodes.Count; n++)
                {
                    Vector3 nodePos = motherNodes[n].position;
                    for (int c = 0; c < 2; c++)
                    {
                        float ang = (n * 1.15f + c * Mathf.PI + (float)rng.NextDouble() * 0.7f);
                        float dist = 2.25f + (float)rng.NextDouble() * 1.45f;
                        float cx = nodePos.x + Mathf.Cos(ang) * dist;
                        float cz = nodePos.z + Mathf.Sin(ang) * dist;
                        SpawnMushroomClusterInstance(reg.propMushroomCluster, pbrContainer, unitH, cx, cz, groundBaseY, rng);
                    }
                }

                for (int p = 0; p < 8; p++)
                {
                    float ang = (p / 8f) * Mathf.PI * 2f + 0.35f;
                    float dist = 24.5f + (float)rng.NextDouble() * 6.5f;
                    float cx = Mathf.Cos(ang) * dist;
                    float cz = Mathf.Sin(ang) * dist;
                    SpawnMushroomClusterInstance(reg.propMushroomCluster, pbrContainer, unitH, cx, cz, groundBaseY, rng);
                }
            }
            else
            {
                ProceduralFallbackCount++;
            }

            RegisterFernPropsIfMissing();
            RebuildActiveObstacles();
            transform.localScale = savedRigScale;
        }

        private void RegisterFernPropsIfMissing()
        {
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

                _interactiveProps.Add(new InteractivePropEntry
                {
                    kind = Era3PropKind.FernCluster,
                    state = Era3PropState.Intact,
                    rootTf = f,
                    rootGo = f.gameObject,
                    baseLocalPos = f.localPosition,
                    baseLocalRot = f.localRotation,
                    baseLocalScale = Vector3.one,
                    worldXZ = new Vector2(f.position.x, f.position.z),
                    propRadius = 0.75f,
                    colliders = f.GetComponentsInChildren<Collider>(true)
                });
            }
        }

        private void RebuildActiveObstacles()
        {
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
            EnableRealShadows(inst, castShadows: true);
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
                colliders = inst.GetComponentsInChildren<Collider>(true)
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
            _networkDiscovered = false;
            IsPlayerOnLitVeinNow = false;
            RefreshVeinVisuals();
        }

        public int AwakenNodesInRadius(Vector3 worldPos, float radius)
        {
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
            ShockwavePulseEffect.Instance?.SpawnPulse(node.position, 8.2f);
            ShockwavePulseEffect.Instance?.EmitOrganicAreaSpores(
                node.position + Vector3.up * 0.4f, 4.5f,
                PrimordiaPalette.MycelialVein, PrimordiaPalette.SovereignCrest, 32, 2.5f, 8.5f);

            // Brotar nutrientes ricos en los tramos conectados al nodo recién despertado
            for (int v = 0; v < veinSegments.Count; v++)
            {
                VeinSegmentData seg = veinSegments[v];
                if (seg.nodeFrom == index || seg.nodeTo == index)
                {
                    Vector3 a = motherNodes[seg.nodeFrom].position;
                    Vector3 b = motherNodes[seg.nodeTo].position;
                    Vector3 mid = Vector3.Lerp(a, b, 0.5f);
                    ResourceNodeManager.Instance?.SpawnBurstNodesAround(mid, 4, minTier: 2, maxTier: 3, spreadRadius: 2.8f);
                }
            }

            RefreshVeinVisuals();
            MotherNodeAwakened?.Invoke(index, AwakeMotherNodeCount);
            return true;
        }

        private void Update()
        {
            if (!gameObject.activeInHierarchy) return;

            float terra = CurrentTerraformProgress;
            float netRatio = ActiveNodeRatio;

            if (terrainRenderer != null && _terrainMpb != null)
            {
                _terrainMpb.SetFloat("_TerraformProgress", terra);
                _terrainMpb.SetFloat("_ActiveNodeRatio", netRatio);
                terrainRenderer.SetPropertyBlock(_terrainMpb);
            }

            if (terrainMaterial != null)
            {
                terrainMaterial.SetFloat("_TerraformProgress", terra);
                terrainMaterial.SetFloat("_ActiveNodeRatio", netRatio);
            }

            // Actualizar vectores globales de vegetacion reactiva (_PrimordiaBendActor0..2)
            PlayerOrganismController player = PlayerOrganismController.Instance;
            Vector3 pPos = player != null ? player.transform.position : new Vector3(9999f, 0f, 9999f);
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
            UpdateInteractiveProps(Time.deltaTime, fernScale);

            // Despertar nodos madre al pasar cerca en modo Jugando
            if (player != null && !player.IsRespawning && (PrimordiaGameController.Instance == null || PrimordiaGameController.Instance.Mode == PrimordiaMode.Playing))
            {
                AwakenNodesInRadius(pPos, 3.4f);
                IsPlayerOnLitVeinNow = !player.IsLeaping && IsPositionOnLitVein(pPos);
            }
            else
            {
                IsPlayerOnLitVeinNow = false;
            }

            // Generacion periodica de nutrientes valiosos sobre venas encendidas
            if (AwakeMotherNodeCount > 0 && (PrimordiaGameController.Instance == null || PrimordiaGameController.Instance.Mode == PrimordiaMode.Playing))
            {
                _veinNutrientTimer -= Time.deltaTime;
                if (_veinNutrientTimer <= 0f)
                {
                    _veinNutrientTimer = Mathf.Lerp(5.5f, 2.8f, netRatio);
                    SpawnNutrientAlongLitVein();
                }
            }

            // Actualizar brillo pulsante en nodos madre y venas
            UpdateNodeGlowVisuals();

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

            for (int i = 0; i < _interactiveProps.Count; i++)
            {
                InteractivePropEntry prop = _interactiveProps[i];
                if (prop.rootTf == null) continue;

                if (prop.state == Era3PropState.Intact)
                {
                    // Balanceo ambiental sutil por viento en hongos gigantes y helechos + flora reactiva al paso de cualquier criatura
                    if (prop.kind == Era3PropKind.GiantMushroom)
                    {
                        float wx = Mathf.Sin(windT * 0.72f + i * 1.13f) * 1.35f;
                        float wz = Mathf.Cos(windT * 0.58f + i * 0.87f) * 1.15f;
                        prop.rootTf.localRotation = Quaternion.Euler(wx, 0f, wz) * prop.baseLocalRot;
                        continue;
                    }
                    if (prop.kind == Era3PropKind.FernCluster || prop.kind == Era3PropKind.MushroomCluster)
                    {
                        float extraScale = prop.kind == Era3PropKind.FernCluster ? fernTerraScale : 1f;
                        prop.rootTf.localScale = prop.baseLocalScale * extraScale;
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
            float windX = prop.kind == Era3PropKind.FernCluster ? Mathf.Sin(windT * 1.15f + seed * 0.9f) * 1.45f : 0f;
            float windZ = prop.kind == Era3PropKind.FernCluster ? Mathf.Cos(windT * 0.95f + seed * 1.3f) * 1.25f : 0f;
            Quaternion targetRot = Quaternion.Euler(windX, 0f, windZ) * prop.baseLocalRot;

            Vector2 bestPush = Vector2.zero;
            float bestBend01 = 0f;

            if (pl != null && !pl.IsLeaping && !pl.IsRespawning)
            {
                Vector3 pp = pl.transform.position;
                Vector2 diff = prop.worldXZ - new Vector2(pp.x, pp.z);
                float d = diff.magnitude;
                float reactR = 1.95f + prop.propRadius;
                if (d < reactR)
                {
                    bestBend01 = 1f - (d / reactR);
                    bestPush = d > 0.001f ? diff / d : Vector2.right;
                }
            }

            for (int r = 0; r < _sharedPredatorBuffer.Count; r++)
            {
                Vector3 rp = _sharedPredatorBuffer[r];
                Vector2 diff = prop.worldXZ - new Vector2(rp.x, rp.z);
                float d = diff.magnitude;
                float reactR = 1.85f + prop.propRadius;
                if (d < reactR)
                {
                    float b01 = 1f - (d / reactR);
                    if (b01 > bestBend01)
                    {
                        bestBend01 = b01;
                        bestPush = d > 0.001f ? diff / d : Vector2.right;
                    }
                }
            }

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
            for (int attempt = 0; attempt < veinSegments.Count; attempt++)
            {
                int idx = UnityEngine.Random.Range(0, veinSegments.Count);
                VeinSegmentData seg = veinSegments[idx];
                if (!IsVeinLit(seg)) continue;
                Vector3 a = motherNodes[seg.nodeFrom].position;
                Vector3 b = motherNodes[seg.nodeTo].position;
                Vector3 pt = Vector3.Lerp(a, b, UnityEngine.Random.Range(0.18f, 0.82f));
                ResourceNodeManager.Instance?.SpawnBurstNodesAround(pt, 2, minTier: 2, maxTier: 3, spreadRadius: 1.8f);
                return;
            }
        }

        private void RefreshVeinVisuals()
        {
            for (int i = 0; i < veinSegments.Count; i++)
            {
                VeinSegmentData seg = veinSegments[i];
                bool lit = IsVeinLit(seg);
                bool both = lit && motherNodes[seg.nodeFrom].awake && motherNodes[seg.nodeTo].awake;

                if (seg.filaments != null)
                {
                    for (int f = 0; f < seg.filaments.Length; f++)
                    {
                        LineRenderer lr = seg.filaments[f];
                        if (lr == null) continue;
                        // Dormant tendrils remain faintly visible as organic golden-brown rootlets so the network feels natural, never blank white debug lines
                        lr.enabled = true;
                        float baseW = f == 0 ? (both ? 0.30f : (lit ? 0.22f : 0.09f)) : (both ? 0.16f : (lit ? 0.11f : 0.05f));
                        lr.widthMultiplier = baseW;
                        Color cStart = both
                            ? new Color(0.14f, 0.92f, 0.58f, f == 0 ? 0.72f : 0.48f)
                            : (lit
                                ? new Color(0.95f, 0.68f, 0.18f, f == 0 ? 0.58f : 0.36f)
                                : new Color(0.38f, 0.28f, 0.16f, f == 0 ? 0.26f : 0.16f));
                        Color cEnd = both
                            ? new Color(0.96f, 0.72f, 0.22f, f == 0 ? 0.62f : 0.36f)
                            : (lit
                                ? new Color(0.22f, 0.84f, 0.56f, f == 0 ? 0.44f : 0.24f)
                                : new Color(0.30f, 0.22f, 0.12f, 0.14f));
                        lr.startColor = cStart;
                        lr.endColor = cEnd;
                    }
                }
                if (seg.pulseOrbTf != null)
                    seg.pulseOrbTf.gameObject.SetActive(lit);
                if (seg.sproutGroup != null)
                    seg.sproutGroup.gameObject.SetActive(lit);
            }
        }

        private void UpdateNodeGlowVisuals()
        {
            if (_nodeMpb == null) return;
            float t = Time.time;
            for (int i = 0; i < motherNodes.Count; i++)
            {
                MotherNodeData node = motherNodes[i];
                if (node.nodeMr == null) continue;
                float pulse = 0.5f + 0.5f * Mathf.Sin(t * (node.awake ? 4.2f : 1.6f) + i);
                Color col = node.awake
                    ? Color.Lerp(PrimordiaPalette.MycelialVein, PrimordiaPalette.SovereignCrest, pulse * 0.45f)
                    : new Color(0.32f, 0.36f, 0.34f, 1f);
                _nodeMpb.SetColor("_InstanceTint", col);
                _nodeMpb.SetFloat("_InstanceBoost", node.awake ? (0.85f + pulse * 0.45f) : 0.10f);
                _nodeMpb.SetFloat("_InstanceEmission", node.awake ? 0.90f : 0.04f);
                node.nodeMr.SetPropertyBlock(_nodeMpb);
            }

            // Ondas de luz viajeras a lo largo de los filamentos micorrizicos despiertos
            for (int i = 0; i < veinSegments.Count; i++)
            {
                VeinSegmentData seg = veinSegments[i];
                if (seg.pulseOrbTf == null || !IsVeinLit(seg)) continue;
                if (seg.filaments == null || seg.filaments.Length == 0 || seg.filaments[0] == null) continue;

                LineRenderer mainFil = seg.filaments[0];
                int cnt = mainFil.positionCount;
                if (cnt < 2) continue;

                bool both = motherNodes[seg.nodeFrom].awake && motherNodes[seg.nodeTo].awake;
                float u = Mathf.Repeat(t * (both ? 0.34f : 0.22f) + seg.pulsePhase, 1f);
                if (!motherNodes[seg.nodeFrom].awake && motherNodes[seg.nodeTo].awake)
                    u = 1f - u;

                float fIdx = u * (cnt - 1);
                int lo = Mathf.Clamp(Mathf.FloorToInt(fIdx), 0, cnt - 2);
                Vector3 wp = Vector3.Lerp(mainFil.GetPosition(lo), mainFil.GetPosition(lo + 1), fIdx - lo);
                wp.y += 0.08f;
                seg.pulseOrbTf.localPosition = wp;
                float orbScale = Mathf.Lerp(0.18f, 0.32f, Mathf.Sin(u * Mathf.PI)) * (both ? 1.18f : 0.92f);
                seg.pulseOrbTf.localScale = Vector3.one * orbScale;

                if (seg.pulseOrbMr != null && _orbMpb != null)
                {
                    Color orbCol = both ? PrimordiaPalette.MycelialVein : PrimordiaPalette.AnomalocarisGold;
                    _orbMpb.SetColor("_BaseColor", new Color(orbCol.r, orbCol.g, orbCol.b, 0.90f));
                    _orbMpb.SetColor("_InstanceTint", orbCol);
                    _orbMpb.SetFloat("_InstanceBoost", 0.95f);
                    seg.pulseOrbMr.SetPropertyBlock(_orbMpb);
                }

                if (seg.sproutGroup != null)
                {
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
