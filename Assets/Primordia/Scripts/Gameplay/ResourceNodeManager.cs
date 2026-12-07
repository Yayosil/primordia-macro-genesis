using System;
using System.Collections.Generic;
using UnityEngine;
using Primordia.Audio;
using Primordia.Core;
using Primordia.Economy;
using Primordia.Player;
using Primordia.Visuals;

namespace Primordia.Gameplay
{
    /// <summary>
    /// Gestiona mediante Object Pooling los nodos recolectables (Tier 1/2/3 en 3 zonas),
    /// siluetas diferenciadas, estelas en recolectores simbioticos y rafagas de micro-eventos.
    /// </summary>
    public class ResourceNodeManager : MonoBehaviour
    {
        public static ResourceNodeManager Instance { get; private set; }

        private class PooledNode
        {
            public GameObject go;
            public MeshFilter mf;
            public MeshRenderer mr;
            public GameObject haloGo;
            public MaterialPropertyBlock mpb;
            public bool active;
            public int tier;
            public Vector3 homePos;
            public Vector3 driftDir;
            public float driftPhase;
            public Color baseColor;
            public float baseScale;
            public float channelTimer;
            public bool pulled;
            public Transform pullTarget;
            public bool pulledByPlayer;
            public float pullSpeed;

            // Nodos especiales de Corriente de Esporas o Burst
            public bool isStreaming;
            public Vector3 streamVelocity;
            public float streamLifeRemaining;
            public float burstSlideTimer;
            public Vector3 burstTargetPos;
        }

        private class SymbioticAlly
        {
            public GameObject go;
            public Transform flagellumPivot;
            public TrailRenderer trail;
            public Vector3 wanderDir;
            public int targetNodeIndex = -1;
            public float phase;
        }

        private const int PoolSize = 220;
        private const int MaxAllies = 14;
        private const int MaxFilaments = 24;

        private readonly List<PooledNode> _nodes = new List<PooledNode>(PoolSize);
        private readonly List<SymbioticAlly> _allies = new List<SymbioticAlly>(MaxAllies);
        private readonly List<LineRenderer> _suctionFilaments = new List<LineRenderer>(MaxFilaments);

        private Mesh _sporeMesh;
        private Mesh _lipidMesh;
        private Mesh _crystalMesh;
        private Mesh _flagellumMesh;
        private Material _nodeMaterial;
        private Material _haloSoftMaterial;
        private Material _trailMaterial;
        private Transform _nodesRoot;
        private Transform _alliesRoot;

        private ScaleConfig _cfg;
        private int _scaleIndex = 1;
        private float _respawnTimer;

        public event Action<double, Vector3, int> ResourcePopupRequested;

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        public void InitializeAssets(Mesh sporeMesh, Mesh lipidMesh, Mesh crystalMesh, Mesh flagellumMesh, Material nodeMat)
        {
            _sporeMesh = sporeMesh;
            _lipidMesh = lipidMesh;
            _crystalMesh = crystalMesh;
            _flagellumMesh = flagellumMesh;
            _nodeMaterial = nodeMat;
            EnsureSupportMaterials();
            BuildPools();
        }

        private void EnsureSupportMaterials()
        {
            if (_haloSoftMaterial == null)
            {
                Shader sp = Shader.Find("Primordia/SoftParticle");
                if (sp != null)
                {
                    _haloSoftMaterial = new Material(sp);
                    _haloSoftMaterial.SetTexture("_BaseMap", ProceduralTextureFactory.CreateSoftGlowCircleTexture(128));
                    _haloSoftMaterial.SetColor("_BaseColor", new Color(PrimordiaPalette.S1BioCyan.r, PrimordiaPalette.S1BioCyan.g, PrimordiaPalette.S1BioCyan.b, 0.35f));
                    _haloSoftMaterial.SetFloat("_HdrScale", 1.1f);
                    _haloSoftMaterial.SetFloat("_MaxHdr", 1.35f);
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

        private void BuildPools()
        {
            if (_nodesRoot == null)
            {
                var nr = new GameObject("ResourceNodesPool");
                nr.transform.SetParent(transform, false);
                _nodesRoot = nr.transform;
            }
            if (_alliesRoot == null)
            {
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

                    // Halo circular suave para silueta de esporas Tier 1
                    var haloGo = new GameObject("Halo");
                    haloGo.transform.SetParent(go.transform, false);
                    haloGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    haloGo.transform.localScale = Vector3.one * 2.2f;
                    haloGo.AddComponent<MeshFilter>().sharedMesh = quadMesh;
                    var hmr = haloGo.AddComponent<MeshRenderer>();
                    hmr.sharedMaterial = _haloSoftMaterial;
                    hmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    hmr.receiveShadows = false;
                    haloGo.SetActive(false);

                    go.SetActive(false);
                    _nodes.Add(new PooledNode
                    {
                        go = go,
                        mf = mf,
                        mr = mr,
                        haloGo = haloGo,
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
                    go.AddComponent<MeshFilter>().sharedMesh = _lipidMesh;
                    var mr = go.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = _nodeMaterial;
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

                    var mpb = new MaterialPropertyBlock();
                    mpb.SetColor("_InstanceTint", PrimordiaPalette.S1BioCyan);
                    mpb.SetFloat("_InstanceBoost", 0.35f);
                    mr.SetPropertyBlock(mpb);

                    var tailGo = new GameObject("AllyFlagellum");
                    tailGo.transform.SetParent(go.transform, false);
                    tailGo.transform.localPosition = new Vector3(0f, 0f, -0.34f);
                    tailGo.AddComponent<MeshFilter>().sharedMesh = _flagellumMesh;
                    var fmr = tailGo.AddComponent<MeshRenderer>();
                    fmr.sharedMaterial = _nodeMaterial;
                    fmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    fmr.SetPropertyBlock(mpb);

                    var trail = go.AddComponent<TrailRenderer>();
                    trail.time = 0.55f;
                    trail.startWidth = 0.22f;
                    trail.endWidth = 0.02f;
                    trail.sharedMaterial = _trailMaterial;
                    trail.startColor = new Color(PrimordiaPalette.S1BioCyan.r, PrimordiaPalette.S1BioCyan.g, PrimordiaPalette.S1BioCyan.b, 0.30f);
                    trail.endColor = new Color(PrimordiaPalette.S1BioCyan.r, PrimordiaPalette.S1BioCyan.g, PrimordiaPalette.S1BioCyan.b, 0f);
                    trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

                    go.SetActive(false);
                    _allies.Add(new SymbioticAlly
                    {
                        go = go,
                        flagellumPivot = tailGo.transform,
                        trail = trail,
                        wanderDir = UnityEngine.Random.onUnitSphere,
                        phase = UnityEngine.Random.Range(0f, Mathf.PI * 2f)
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

        public void ConfigureForScale(int scaleIndex, ScaleConfig cfg)
        {
            _scaleIndex = Mathf.Clamp(scaleIndex, 1, 2);
            _cfg = cfg;
            EnsureInitializedFallback();

            for (int i = 0; i < _nodes.Count; i++)
            {
                _nodes[i].active = false;
                _nodes[i].pulled = false;
                _nodes[i].isStreaming = false;
                _nodes[i].go.SetActive(false);
            }

            int desired = EconomyManager.Instance != null ? EconomyManager.Instance.MaxActiveNodes : 64;
            desired = Mathf.Clamp(desired, 30, PoolSize);
            for (int i = 0; i < desired; i++)
                TrySpawnOneNode();

            SyncSymbioticAllies();
        }

        private void EnsureInitializedFallback()
        {
            if (_sporeMesh == null)
            {
                var tmp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                _sporeMesh = tmp.GetComponent<MeshFilter>().sharedMesh;
                DestroyImmediate(tmp);
            }
            if (_lipidMesh == null)
                _lipidMesh = ProceduralMeshFactory.CreateBacillusBodyMesh(0.20f, 0.34f, 12, 14);
            if (_crystalMesh == null)
                _crystalMesh = ProceduralMeshFactory.CreateResourceCrystalMesh();
            if (_flagellumMesh == null)
                _flagellumMesh = ProceduralMeshFactory.CreateTaperedFlagellumMesh(0.52f, 0.045f, 8, 6);
            if (_nodeMaterial == null)
                _nodeMaterial = new Material(Shader.Find("Primordia/MicrobeOrganism"));

            EnsureSupportMaterials();
            BuildPools();
        }

        public void TriggerAbsorptionPulse(Vector3 center, float pulseRadius)
        {
            Transform playerTf = PlayerOrganismController.Instance != null ? PlayerOrganismController.Instance.transform : null;
            if (playerTf == null) return;

            for (int i = 0; i < _nodes.Count; i++)
            {
                PooledNode n = _nodes[i];
                if (!n.active || n.pulled) continue;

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
        /// Libera una lluvia de nodos Tier 2/3 alrededor del Quiste Nutritivo o Nodulo Algal al estallar.
        /// </summary>
        public void SpawnBurstNodesAround(Vector3 center, int count, int minTier, int maxTier, float spreadRadius)
        {
            if (_cfg == null) return;
            for (int c = 0; c < count; c++)
            {
                PooledNode free = AcquireFreeNode();
                if (free == null) break;

                int tier = UnityEngine.Random.Range(minTier, maxTier + 1);
                float ang = (c / (float)count) * Mathf.PI * 2f + UnityEngine.Random.Range(-0.2f, 0.2f);
                float r = UnityEngine.Random.Range(1.6f, spreadRadius);
                Vector3 targetPos = new Vector3(center.x + Mathf.Cos(ang) * r, _cfg.playPlaneHeight, center.z + Mathf.Sin(ang) * r);

                float maxPlayR = _cfg.playableRadius - 1.2f;
                Vector2 xz = new Vector2(targetPos.x, targetPos.z);
                if (xz.magnitude > maxPlayR)
                {
                    xz = xz.normalized * maxPlayR;
                    targetPos.x = xz.x;
                    targetPos.z = xz.y;
                }

                ConfigureNodeAppearance(free, tier, center);
                free.burstTargetPos = targetPos;
                free.burstSlideTimer = 0.45f;
                free.homePos = targetPos;
            }
        }

        /// <summary>
        /// Instancia una espora brillante perteneciente a la Corriente de Esporas.
        /// </summary>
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
        }

        private void Update()
        {
            if (PrimordiaGameController.Instance != null && PrimordiaGameController.Instance.Mode != PrimordiaMode.Playing)
                return;

            float dt = Time.deltaTime;
            if (dt <= 0f || _cfg == null) return;

            EconomyManager eco = EconomyManager.Instance;
            int maxNodes = eco != null ? Mathf.Clamp(eco.MaxActiveNodes, 25, PoolSize - 32) : 64;
            float respawnInterval = eco != null ? eco.NodeRespawnInterval : 0.9f;

            _respawnTimer += dt;
            if (_respawnTimer >= respawnInterval)
            {
                _respawnTimer = 0f;
                if (CountAmbientNodes() < maxNodes)
                    TrySpawnOneNode();
            }

            SyncSymbioticAllies();
            UpdateNodes(dt, eco);
            UpdateAllies(dt, eco);
        }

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

            float absRadius = eco != null ? eco.AbsorptionRadius : 2.4f;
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
                    if (n.burstSlideTimer > 0f)
                    {
                        n.burstSlideTimer = Mathf.Max(0f, n.burstSlideTimer - dt);
                        tf.position = Vector3.Lerp(tf.position, n.burstTargetPos, dt * 10f);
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
                        next.y = _cfg.playPlaneHeight + Mathf.Sin(Time.time * 3.4f + n.driftPhase) * 0.10f;
                        tf.position = next;
                    }
                    else
                    {
                        float bob = Mathf.Sin(Time.time * 2.2f + n.driftPhase) * 0.08f;
                        if (n.tier == 2)
                        {
                            // Lípidos/algas Tier 2 con oscilacion organica y nado lento
                            Vector3 next = tf.position + n.driftDir * (dt * 0.85f);
                            float r = new Vector2(next.x, next.z).magnitude;
                            if (r < _cfg.zone1Radius * 0.85f || r > _cfg.zone2Radius * 1.05f)
                                n.driftDir = -n.driftDir;
                            else
                                tf.position = new Vector3(next.x, _cfg.playPlaneHeight + bob, next.z);

                            if (n.driftDir.sqrMagnitude > 0.01f)
                                tf.rotation = Quaternion.Slerp(tf.rotation, Quaternion.LookRotation(n.driftDir, Vector3.up), dt * 4f);
                        }
                        else
                        {
                            tf.position = new Vector3(n.homePos.x, _cfg.playPlaneHeight + bob, n.homePos.z);
                        }
                    }

                    if (n.tier == 3)
                        tf.Rotate(Vector3.up, dt * 56f, Space.World);
                    else if (n.tier == 1)
                        tf.Rotate(Vector3.up, dt * 24f, Space.World);

                    if (playerTf != null)
                    {
                        float d = Vector2.Distance(new Vector2(tf.position.x, tf.position.z), new Vector2(playerPos.x, playerPos.z));
                        if (d <= absRadius)
                        {
                            // Esporas de corriente o Tier 1/2 se despegan al instante
                            if (n.tier == 3 && !n.isStreaming && n.burstSlideTimer <= 0f && tier3Delay > 0.05f)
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
                    Vector3 toDest = dest - tf.position;
                    float dist = toDest.magnitude;
                    if (dist < 0.75f)
                    {
                        CompleteNodeCollection(n, dest);
                    }
                    else
                    {
                        tf.position += toDest.normalized * Mathf.Min(dist, n.pullSpeed * dt);
                        float shrink = Mathf.Lerp(0.55f, 1.0f, Mathf.Clamp01(dist / 2.2f));
                        tf.localScale = Vector3.one * (n.baseScale * shrink);
                    }
                }

                // Renderizar filamento/zarcillo luminoso hacia nodos en succion o canalizacion Tier 3
                bool showTendril = n.active && playerTf != null &&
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

            Color cStart = new Color(nodeColor.r, nodeColor.g, nodeColor.b, 0.72f);
            Color cEnd = new Color(nodeColor.r, nodeColor.g, nodeColor.b, 0.22f);
            lr.startColor = cStart;
            lr.endColor = cEnd;
        }

        private void DetachNode(PooledNode n, Transform target, bool byPlayer, float speed)
        {
            n.pulled = true;
            n.isStreaming = false;
            n.pullTarget = target;
            n.pulledByPlayer = byPlayer;
            n.pullSpeed = speed;
        }

        private void CompleteNodeCollection(PooledNode n, Vector3 collectWorldPos)
        {
            n.active = false;
            n.pulled = false;
            n.isStreaming = false;
            n.channelTimer = 0f;
            n.go.SetActive(false);

            double gained = EconomyManager.Instance != null
                ? EconomyManager.Instance.CollectResource(n.tier, collectWorldPos, n.pulledByPlayer)
                : 1.0;

            if (n.pulledByPlayer)
                PlayerOrganismController.Instance?.NotifyNodeAbsorbed(n.tier);

            // Hito 50% - Catalisis en Cadena: al absorber un Catalizador Tier 3, atrae nodos cercanos extra
            EconomyManager eco = EconomyManager.Instance;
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
                    Vector2 d2 = new Vector2(other.go.transform.position.x - collectWorldPos.x, other.go.transform.position.z - collectWorldPos.z);
                    if (d2.magnitude <= chainRadius)
                        DetachNode(other, pTf, byPlayer: true, pullSpeed);
                }
            }

            ShockwavePulseEffect.Instance?.SpawnCollectPop(collectWorldPos, n.baseColor);
            bool highFlow = EconomyManager.Instance != null && EconomyManager.Instance.IsHighFlow;
            PrimordiaAudio.Instance?.PlayCollectPop(n.tier, highFlow);

            if (n.pulledByPlayer || n.tier >= 2)
                ResourcePopupRequested?.Invoke(gained, collectWorldPos, n.tier);
        }

        private void SyncSymbioticAllies()
        {
            int count = EconomyManager.Instance != null ? Mathf.Clamp(EconomyManager.Instance.SymbioticAllyCount, 0, MaxAllies) : 0;
            float allyScale = _scaleIndex >= 2 ? 0.95f : 0.72f;

            for (int i = 0; i < MaxAllies; i++)
            {
                bool shouldBeActive = i < count;
                if (_allies[i].go.activeSelf != shouldBeActive)
                {
                    _allies[i].go.SetActive(shouldBeActive);
                    if (shouldBeActive && _cfg != null)
                    {
                        float ang = (i / (float)Mathf.Max(1, count)) * Mathf.PI * 2f;
                        float r = 2.8f;
                        _allies[i].go.transform.position = new Vector3(Mathf.Cos(ang) * r, _cfg.playPlaneHeight, Mathf.Sin(ang) * r);
                        _allies[i].targetNodeIndex = -1;
                        if (_allies[i].trail != null) _allies[i].trail.Clear();
                    }
                }
                if (shouldBeActive)
                    _allies[i].go.transform.localScale = Vector3.one * allyScale;
            }
        }

        private void UpdateAllies(float dt, EconomyManager eco)
        {
            float resonanceSpeedMult = eco != null && eco.HasMilestonePrimordialResonance ? 1.25f : 1.0f;
            float allySpeed = (eco != null ? eco.MoveSpeed : 6f) * 0.74f * resonanceSpeedMult;
            float allyAbsorbR = Mathf.Max(1.65f, (eco != null ? eco.AbsorptionRadius : 2.4f) * 0.48f);
            float resist = eco != null ? eco.ResistanceFactor : 0f;
            float pullSpeed = (eco != null ? eco.MagnetPullSpeed : 8.5f) * 0.9f;

            for (int i = 0; i < _allies.Count; i++)
            {
                SymbioticAlly ally = _allies[i];
                if (!ally.go.activeSelf) continue;

                Transform atf = ally.go.transform;
                int targetIdx = ally.targetNodeIndex;
                if (targetIdx < 0 || targetIdx >= _nodes.Count || !_nodes[targetIdx].active || _nodes[targetIdx].pulled)
                {
                    targetIdx = FindNearestNodeForAlly(atf.position, resist);
                    ally.targetNodeIndex = targetIdx;
                }

                Vector3 moveDir;
                if (targetIdx >= 0)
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
                    ally.wanderDir = (ally.wanderDir + UnityEngine.Random.insideUnitSphere * (dt * 1.4f));
                    ally.wanderDir.y = 0f;
                    if (new Vector2(atf.position.x, atf.position.z).magnitude > _cfg.zone2Radius)
                        ally.wanderDir = new Vector3(-atf.position.x, 0f, -atf.position.z);
                    moveDir = ally.wanderDir.sqrMagnitude > 0.01f ? ally.wanderDir.normalized : Vector3.forward;
                }

                Vector3 nextPos = atf.position + moveDir * (allySpeed * dt);
                nextPos.y = _cfg.playPlaneHeight + Mathf.Sin(Time.time * 2.8f + ally.phase) * 0.06f;
                atf.position = nextPos;

                if (moveDir.sqrMagnitude > 0.01f)
                    atf.rotation = Quaternion.Slerp(atf.rotation, Quaternion.LookRotation(moveDir, Vector3.up), dt * 7f);

                if (ally.flagellumPivot != null)
                {
                    float swing = Mathf.Sin(Time.time * 11f + ally.phase) * 26f;
                    ally.flagellumPivot.localRotation = Quaternion.Euler(0f, swing, 0f);
                }
            }
        }

        private int FindNearestNodeForAlly(Vector3 fromPos, float resist)
        {
            int bestIdx = -1;
            float bestSqr = float.MaxValue;
            int maxTierAllowed = resist >= 0.35f ? 3 : 2;

            for (int i = 0; i < _nodes.Count; i++)
            {
                PooledNode n = _nodes[i];
                if (!n.active || n.pulled || n.tier > maxTierAllowed) continue;
                float sqr = (n.go.transform.position - fromPos).sqrMagnitude;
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

            float highTierBonus = EconomyManager.Instance != null ? EconomyManager.Instance.HighTierBonusProbability : 0f;
            float roll = UnityEngine.Random.value;

            int tier;
            float rMin;
            float rMax;
            if (roll < 0.17f + highTierBonus * 0.45f)
            {
                tier = 3;
                rMin = _cfg.zone2Radius + 0.5f;
                rMax = _cfg.playableRadius - 1.3f;
            }
            else if (roll < 0.54f + highTierBonus)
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

            float ang = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            float dist = Mathf.Sqrt(UnityEngine.Random.Range(rMin * rMin, Mathf.Max(rMin * rMin + 1f, rMax * rMax)));
            Vector3 pos = new Vector3(Mathf.Cos(ang) * dist, _cfg.playPlaneHeight, Mathf.Sin(ang) * dist);

            ConfigureNodeAppearance(free, tier, pos);
        }

        private void ConfigureNodeAppearance(PooledNode free, int tier, Vector3 pos)
        {
            float scaleUnit = _scaleIndex >= 2 ? 1.35f : 1.0f;
            free.active = true;
            free.pulled = false;
            free.isStreaming = false;
            free.burstSlideTimer = 0f;
            free.pullTarget = null;
            free.channelTimer = 0f;
            free.tier = tier;
            free.homePos = pos;
            free.driftPhase = UnityEngine.Random.Range(0f, Mathf.PI * 2f);

            Vector2 d2 = UnityEngine.Random.insideUnitCircle.normalized;
            free.driftDir = new Vector3(d2.x, 0f, d2.y);

            if (tier == 3)
            {
                free.mf.sharedMesh = _crystalMesh;
                free.baseScale = 0.85f * scaleUnit;
                free.baseColor = (UnityEngine.Random.value > 0.45f)
                    ? PrimordiaPalette.Hex("#F59E0B")
                    : PrimordiaPalette.Hex("#A855F7");
                if (free.haloGo != null) free.haloGo.SetActive(false);
            }
            else if (tier == 2)
            {
                free.mf.sharedMesh = _lipidMesh;
                free.baseScale = 0.88f * scaleUnit;
                free.baseColor = PrimordiaPalette.S1BioEmerald;
                if (free.haloGo != null) free.haloGo.SetActive(false);
            }
            else
            {
                free.mf.sharedMesh = _sporeMesh;
                free.baseScale = 0.42f * scaleUnit;
                free.baseColor = PrimordiaPalette.S1BioCyan;
                if (free.haloGo != null) free.haloGo.SetActive(true);
            }

            free.mpb.SetColor("_InstanceTint", free.baseColor);
            free.mpb.SetFloat("_InstanceBoost", tier == 3 ? 0.55f : 0.30f);
            free.mr.SetPropertyBlock(free.mpb);

            free.go.transform.position = pos;
            free.go.transform.localScale = Vector3.one * free.baseScale;
            free.go.SetActive(true);
        }
    }
}
