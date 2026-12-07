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
    /// Depredadores biologicos justos y esquivables para Eras I y II:
    /// - Era I: 3 Bacteriofagos (capside icosaedrica + fibras caudales)
    /// - Era II: 4 Quetognatos (gusanos flecha con garfios cefalicos)
    /// - Santuario: jamas entran ni atacan dentro de la Zona Central (r &lt; zone1Radius)
    /// - Telegrafia: linea carmesi de 0.75s + zumbido antes de una embestida corta, luego 2.5s de recuperacion
    /// - Golpe: ~2.5% de Biomasa; 50% se dispersa en 8 orbes recuperables (8s) estilo anillos + 2.5s de invulnerabilidad
    /// - Caza: la forma apex de la Era (Diatomea / Anomalocaris) o el Vortice [Espacio] los vuelven vulnerables y devorables
    /// </summary>
    public class PredatorManager : MonoBehaviour
    {
        public static PredatorManager Instance { get; private set; }

        public const float TelegraphSeconds = 0.75f;
        public const float LungeSeconds = 0.42f;
        public const float RecoverSeconds = 2.5f;
        public const float RespawnSeconds = 22f;
        public const float HitInvulnerabilitySeconds = 2.5f;
        public const float HitBiomassRatio = 0.025f;
        public const int OrbsPerHit = 8;
        public const float OrbLifetime = 8f;
        public const float VortexVulnerableSeconds = 4.0f;

        private enum PredState { Patrol, Telegraph, Lunge, Recover, Dead }

        private sealed class Predator
        {
            public GameObject go;
            public Transform tf;
            public MeshRenderer mr;
            public MaterialPropertyBlock mpb;
            public LineRenderer warnLine;
            public Material warnMat;
            public PredState state;
            public float timer;
            public float attackCooldown;
            public float vulnerableTimer;
            public Vector3 patrolTarget;
            public Vector3 lungeDir;
            public Vector3 velocity;
            public Vector3 vortexPull;
            public float phase;
        }

        private sealed class Orb
        {
            public GameObject go;
            public MaterialPropertyBlock mpb;
            public MeshRenderer mr;
            public Vector3 velocity;
            public float life;
            public double value;
            public bool active;
            public bool homing;
        }

        [SerializeField] private Mesh bacteriophageMesh;
        [SerializeField] private Mesh chaetognathMesh;
        [SerializeField] private Material predatorMaterial;

        private readonly List<Predator> _predators = new List<Predator>(4);
        private readonly List<Orb> _orbs = new List<Orb>(24);
        private Transform _root;
        private Mesh _orbMesh;
        private Material _orbMaterial;
        private ScaleConfig _cfg;
        private int _scaleIndex = 1;
        private bool _initialized;

        public int ActivePredatorCount
        {
            get
            {
                int c = 0;
                for (int i = 0; i < _predators.Count; i++)
                    if (_predators[i].state != PredState.Dead && _predators[i].go.activeSelf) c++;
                return c;
            }
        }

        public int ActiveOrbCount
        {
            get
            {
                int c = 0;
                for (int i = 0; i < _orbs.Count; i++) if (_orbs[i].active) c++;
                return c;
            }
        }

        public int TotalDevoured { get; private set; }
        public int TotalHitsTaken { get; private set; }

        /// <summary>Texto flotante en mundo (texto, posicion, color).</summary>
        public event Action<string, Vector3, Color> PopupRequested;

        /// <summary>Primer encuentro con un depredador (titulo, dato cientifico).</summary>
        public event Action<string, string> PredatorDiscovered;

        /// <summary>Notificacion breve (golpe recibido / depredador devorado).</summary>
        public event Action<string, Color> ToastRequested;

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        public void InitializeAssets(Mesh phageMesh, Mesh chaetMesh, Material predMat)
        {
            bacteriophageMesh = phageMesh;
            chaetognathMesh = chaetMesh;
            predatorMaterial = predMat;
        }

        private void EnsureInitialized()
        {
            if (_initialized) return;
            _initialized = true;

            if (_root == null)
            {
                var r = new GameObject("PredatorsPool");
                r.transform.SetParent(transform, false);
                _root = r.transform;
            }

            if (bacteriophageMesh == null) bacteriophageMesh = ProceduralMeshFactory.CreateBacteriophageMesh(1.0f);
            if (chaetognathMesh == null) chaetognathMesh = ProceduralMeshFactory.CreateChaetognathMesh(1.0f);

            Shader organism = Shader.Find("Primordia/MicrobeOrganism");
            if (predatorMaterial == null && organism != null)
            {
                predatorMaterial = new Material(organism);
                predatorMaterial.enableInstancing = true;
            }
            if (_orbMaterial == null && organism != null)
            {
                _orbMaterial = new Material(organism);
                _orbMaterial.enableInstancing = true;
            }

            var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            _orbMesh = sphere.GetComponent<MeshFilter>().sharedMesh;
            Collider col = sphere.GetComponent<Collider>();
            if (col != null) DestroyImmediate(col);
            DestroyImmediate(sphere);

            for (int i = 0; i < 4; i++)
                _predators.Add(CreatePredator(i));
            for (int i = 0; i < 24; i++)
                _orbs.Add(CreateOrb(i));
        }

        private Predator CreatePredator(int idx)
        {
            var go = new GameObject($"Predator_{idx}");
            go.transform.SetParent(_root, false);
            go.AddComponent<MeshFilter>().sharedMesh = bacteriophageMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = predatorMaterial;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;

            var lineGo = new GameObject("TelegraphLine");
            lineGo.transform.SetParent(go.transform, false);
            var lr = lineGo.AddComponent<LineRenderer>();
            lr.positionCount = 2;
            lr.useWorldSpace = true;
            lr.startWidth = 0.16f;
            lr.endWidth = 0.05f;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            Material lineMat = CreateTransparentUnlit(new Color(PrimordiaPalette.PredatorCrimson.r, PrimordiaPalette.PredatorCrimson.g, PrimordiaPalette.PredatorCrimson.b, 0.65f));
            lr.sharedMaterial = lineMat;
            lineGo.SetActive(false);

            go.SetActive(false);
            return new Predator
            {
                go = go,
                tf = go.transform,
                mr = mr,
                mpb = new MaterialPropertyBlock(),
                warnLine = lr,
                warnMat = lineMat,
                state = PredState.Dead,
                phase = UnityEngine.Random.Range(0f, Mathf.PI * 2f)
            };
        }

        private Orb CreateOrb(int idx)
        {
            var go = new GameObject($"RecoverableOrb_{idx}");
            go.transform.SetParent(_root, false);
            go.AddComponent<MeshFilter>().sharedMesh = _orbMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = _orbMaterial;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            go.SetActive(false);
            return new Orb { go = go, mr = mr, mpb = new MaterialPropertyBlock() };
        }

        private static Material CreateTransparentUnlit(Color c)
        {
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlit == null) return null;
            var m = new Material(unlit);
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Surface", 1f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = 3020;
            return m;
        }

        // ------------------------------------------------------------------ Configuracion por Era

        public void ConfigureForScale(int scaleIndex, ScaleConfig cfg)
        {
            EnsureInitialized();
            _scaleIndex = Mathf.Clamp(scaleIndex, 1, 2);
            _cfg = cfg;

            for (int i = 0; i < _orbs.Count; i++)
                DeactivateOrb(_orbs[i]);

            int count = _scaleIndex >= 2 ? 4 : 3;
            Mesh mesh = _scaleIndex >= 2 ? chaetognathMesh : bacteriophageMesh;
            for (int i = 0; i < _predators.Count; i++)
            {
                Predator p = _predators[i];
                p.go.GetComponent<MeshFilter>().sharedMesh = mesh;
                p.warnLine.gameObject.SetActive(false);
                if (i < count)
                {
                    SpawnPredator(p, RandomPointInHuntBand());
                }
                else
                {
                    p.state = PredState.Dead;
                    p.timer = float.MaxValue;
                    p.go.SetActive(false);
                }
            }
        }

        private float SanctuaryRadius => (_cfg != null ? _cfg.zone1Radius : 10.5f) + 0.8f;
        private float OuterRadius => (_cfg != null ? _cfg.playableRadius : 26f) - 1.4f;
        private float PlaneY => _cfg != null ? _cfg.playPlaneHeight : 0.25f;
        private float PredatorScale => _scaleIndex >= 2 ? 1.25f : 1.05f;
        private float PatrolSpeed => _scaleIndex >= 2 ? 3.4f : 2.6f;
        private float DetectRadius => _scaleIndex >= 2 ? 9.0f : 7.0f;
        private float LungeDistance => _scaleIndex >= 2 ? 8.0f : 6.2f;
        private float HitRadius => _scaleIndex >= 2 ? 1.35f : 1.05f;
        private string CodexId => _scaleIndex >= 2 ? "p2_chaetognath" : "p1_phage";

        private Vector3 RandomPointInHuntBand()
        {
            float ang = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            float r = UnityEngine.Random.Range(SanctuaryRadius + 1.5f, Mathf.Max(SanctuaryRadius + 2f, OuterRadius));
            return new Vector3(Mathf.Cos(ang) * r, PlaneY, Mathf.Sin(ang) * r);
        }

        private void SpawnPredator(Predator p, Vector3 pos)
        {
            p.state = PredState.Patrol;
            p.timer = 0f;
            p.attackCooldown = UnityEngine.Random.Range(1.5f, 3.5f);
            p.vulnerableTimer = 0f;
            p.velocity = Vector3.zero;
            p.vortexPull = Vector3.zero;
            p.patrolTarget = RandomPointInHuntBand();
            p.tf.position = ClampToHuntBand(pos);
            p.tf.localScale = Vector3.one * PredatorScale;
            p.go.SetActive(true);
            ApplyPredatorVisual(p, 0f);
        }

        private Vector3 ClampToHuntBand(Vector3 pos)
        {
            Vector2 xz = new Vector2(pos.x, pos.z);
            float r = xz.magnitude;
            if (r < 0.001f) xz = new Vector2(1f, 0f) * SanctuaryRadius;
            else if (r < SanctuaryRadius) xz = xz / r * SanctuaryRadius;
            else if (r > OuterRadius) xz = xz / r * OuterRadius;
            return new Vector3(xz.x, PlaneY, xz.y);
        }

        /// <summary>F6 (Director): invoca o reposiciona un depredador en la zona media cerca del jugador.</summary>
        public void SpawnOrSummonNearMidZone()
        {
            EnsureInitialized();
            if (_cfg == null && ScaleSpaceManager.Instance != null && ScaleSpaceManager.Instance.ActiveRig != null)
                ConfigureForScale(ScaleSpaceManager.Instance.ActiveScaleIndex, ScaleSpaceManager.Instance.ActiveRig.Config);

            Vector3 playerPos = PlayerOrganismController.Instance != null ? PlayerOrganismController.Instance.transform.position : Vector3.zero;
            Vector2 dir = new Vector2(playerPos.x, playerPos.z);
            if (dir.sqrMagnitude < 0.01f) dir = new Vector2(1f, 0f);
            dir.Normalize();
            float midR = Mathf.Lerp(SanctuaryRadius + 1.5f, OuterRadius, 0.35f);
            Vector3 target = new Vector3(dir.x * midR, PlaneY, dir.y * midR);

            int count = _scaleIndex >= 2 ? 4 : 3;
            Predator chosen = null;
            for (int i = 0; i < count && i < _predators.Count; i++)
            {
                if (_predators[i].state == PredState.Dead) { chosen = _predators[i]; break; }
            }
            if (chosen == null && _predators.Count > 0) chosen = _predators[0];
            if (chosen == null) return;

            chosen.go.GetComponent<MeshFilter>().sharedMesh = _scaleIndex >= 2 ? chaetognathMesh : bacteriophageMesh;
            SpawnPredator(chosen, target + new Vector3(UnityEngine.Random.Range(-1.5f, 1.5f), 0f, UnityEngine.Random.Range(-1.5f, 1.5f)));
            chosen.attackCooldown = 0.6f;
        }

        // ------------------------------------------------------------------ Vortice (Era II)

        public void TriggerVortexVulnerability(Vector3 center, float radius)
        {
            float reach = radius * 1.15f;
            for (int i = 0; i < _predators.Count; i++)
            {
                Predator p = _predators[i];
                if (p.state == PredState.Dead || !p.go.activeSelf) continue;
                Vector3 to = center - p.tf.position;
                to.y = 0f;
                float d = to.magnitude;
                if (d > reach) continue;

                p.vulnerableTimer = VortexVulnerableSeconds;
                p.state = PredState.Recover;
                p.timer = RecoverSeconds;
                p.warnLine.gameObject.SetActive(false);
                p.vortexPull = d > 0.01f ? to / d * Mathf.Lerp(9f, 4f, d / Mathf.Max(0.1f, reach)) : Vector3.zero;
                PopupRequested?.Invoke("VULNERABLE", p.tf.position + Vector3.up * 1.2f, PrimordiaPalette.PredatorVulnerable);
            }
        }

        // ------------------------------------------------------------------ Bucle principal

        private void Update()
        {
            if (!_initialized || _cfg == null) return;
            if (PrimordiaGameController.Instance != null && PrimordiaGameController.Instance.Mode != PrimordiaMode.Playing)
                return;
            if (ScaleSpaceManager.Instance != null && ScaleSpaceManager.Instance.IsTransitioning)
                return;

            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            PlayerOrganismController player = PlayerOrganismController.Instance;
            EconomyManager eco = EconomyManager.Instance;
            Vector3 playerPos = player != null ? player.transform.position : Vector3.zero;
            float playerR = new Vector2(playerPos.x, playerPos.z).magnitude;
            bool playerInSanctuary = playerR < (_cfg.zone1Radius);
            bool apex = eco != null && eco.IsApexFormInCurrentEra;

            for (int i = 0; i < _predators.Count; i++)
                UpdatePredator(_predators[i], dt, player, playerPos, playerInSanctuary, apex);

            UpdateOrbs(dt, player, playerPos, eco);
        }

        private void UpdatePredator(Predator p, float dt, PlayerOrganismController player, Vector3 playerPos, bool playerInSanctuary, bool apex)
        {
            if (p.state == PredState.Dead)
            {
                if (p.timer == float.MaxValue) return;
                p.timer -= dt;
                if (p.timer <= 0f)
                {
                    // Reaparece lejos del jugador, siempre fuera del santuario
                    Vector3 pos = RandomPointInHuntBand();
                    for (int tries = 0; tries < 6 && Vector3.Distance(pos, playerPos) < DetectRadius + 3f; tries++)
                        pos = RandomPointInHuntBand();
                    SpawnPredator(p, pos);
                }
                return;
            }

            if (p.vulnerableTimer > 0f) p.vulnerableTimer = Mathf.Max(0f, p.vulnerableTimer - dt);
            if (p.attackCooldown > 0f) p.attackCooldown = Mathf.Max(0f, p.attackCooldown - dt);
            bool vulnerable = apex || p.vulnerableTimer > 0f;

            Vector3 toPlayer = playerPos - p.tf.position;
            toPlayer.y = 0f;
            float distPlayer = toPlayer.magnitude;

            // Primer encuentro -> Codice
            if (distPlayer < DetectRadius + 2f && !BiologicalCodex.IsDiscovered(CodexId))
            {
                BiologicalCodex.Discover(CodexId);
                CodexEntry entry = BiologicalCodex.GetEntry(CodexId);
                if (entry != null)
                    PredatorDiscovered?.Invoke(entry.Title, entry.ScientificFact);
            }

            Vector3 desiredVel = Vector3.zero;
            float speed = PatrolSpeed;

            if (vulnerable)
            {
                // Huida torpe: el jugador apex/vortice puede alcanzarlos con facilidad
                if (p.state == PredState.Telegraph || p.state == PredState.Lunge)
                {
                    p.state = PredState.Recover;
                    p.timer = RecoverSeconds;
                    p.warnLine.gameObject.SetActive(false);
                }
                Vector3 away = distPlayer > 0.01f ? -toPlayer / distPlayer : Vector3.forward;
                float wobble = Mathf.Sin(Time.time * 3.1f + p.phase) * 0.6f;
                desiredVel = (away + new Vector3(-away.z, 0f, away.x) * wobble).normalized * (speed * 0.62f);
                if (distPlayer > DetectRadius * 1.6f) desiredVel = Vector3.zero;
            }
            else
            {
                switch (p.state)
                {
                    case PredState.Patrol:
                    {
                        Vector3 toTarget = p.patrolTarget - p.tf.position;
                        toTarget.y = 0f;
                        if (toTarget.magnitude < 1.0f)
                            p.patrolTarget = RandomPointInHuntBand();
                        desiredVel = toTarget.normalized * speed;

                        bool canAttack = player != null && !player.IsInvulnerable && !playerInSanctuary && p.attackCooldown <= 0f;
                        if (canAttack && distPlayer < DetectRadius)
                        {
                            p.state = PredState.Telegraph;
                            p.timer = TelegraphSeconds;
                            p.lungeDir = distPlayer > 0.01f ? toPlayer / distPlayer : p.tf.forward;
                            p.warnLine.gameObject.SetActive(true);
                            PrimordiaAudio.Instance?.PlayPredatorWarning();
                        }
                        break;
                    }
                    case PredState.Telegraph:
                    {
                        p.timer -= dt;
                        // Sigue apuntando suavemente durante la telegrafia (esquivable con un paso lateral o Impulso)
                        if (distPlayer > 0.01f)
                            p.lungeDir = Vector3.Slerp(p.lungeDir, toPlayer / distPlayer, 1f - Mathf.Exp(-4.0f * dt)).normalized;
                        desiredVel = Vector3.zero;

                        if (playerInSanctuary)
                        {
                            p.state = PredState.Recover;
                            p.timer = 1.0f;
                            p.warnLine.gameObject.SetActive(false);
                        }
                        else if (p.timer <= 0f)
                        {
                            p.state = PredState.Lunge;
                            p.timer = LungeSeconds;
                            p.warnLine.gameObject.SetActive(false);
                        }
                        break;
                    }
                    case PredState.Lunge:
                    {
                        p.timer -= dt;
                        desiredVel = p.lungeDir * (LungeDistance / LungeSeconds);
                        p.velocity = desiredVel;
                        if (player != null && !player.IsInvulnerable && distPlayer < HitRadius && !playerInSanctuary)
                            ApplyHitToPlayer(p, player, playerPos);
                        if (p.timer <= 0f && p.state == PredState.Lunge)
                        {
                            p.state = PredState.Recover;
                            p.timer = RecoverSeconds;
                        }
                        break;
                    }
                    case PredState.Recover:
                    {
                        p.timer -= dt;
                        desiredVel = Vector3.zero;
                        if (p.timer <= 0f)
                        {
                            p.state = PredState.Patrol;
                            p.attackCooldown = UnityEngine.Random.Range(1.2f, 2.4f);
                            p.patrolTarget = RandomPointInHuntBand();
                        }
                        break;
                    }
                }
            }

            // Integracion de movimiento
            if (p.state == PredState.Lunge && !vulnerable)
                p.velocity = desiredVel;
            else
                p.velocity = Vector3.Lerp(p.velocity, desiredVel, 1f - Mathf.Exp(-4.5f * dt));

            Vector3 next = p.tf.position + (p.velocity + p.vortexPull) * dt;
            p.vortexPull *= Mathf.Exp(-2.2f * dt);
            next = ClampToHuntBand(next);
            next.y = PlaneY + Mathf.Sin(Time.time * 2.0f + p.phase) * 0.08f;
            p.tf.position = next;

            Vector3 faceDir = p.state == PredState.Telegraph ? p.lungeDir : p.velocity;
            faceDir.y = 0f;
            if (faceDir.sqrMagnitude > 0.01f)
            {
                Quaternion look = Quaternion.LookRotation(faceDir.normalized, Vector3.up);
                if (_scaleIndex >= 2)
                    look *= Quaternion.Euler(0f, Mathf.Sin(Time.time * 9f + p.phase) * (p.state == PredState.Lunge ? 4f : 14f), 0f);
                p.tf.rotation = Quaternion.Slerp(p.tf.rotation, look, 1f - Mathf.Exp(-9f * dt));
            }

            // Linea de telegrafia carmesi
            if (p.state == PredState.Telegraph && p.warnLine != null)
            {
                Vector3 a = p.tf.position + Vector3.up * 0.15f;
                Vector3 b = a + p.lungeDir * LungeDistance;
                p.warnLine.SetPosition(0, a);
                p.warnLine.SetPosition(1, b);
                float u = 1f - Mathf.Clamp01(p.timer / TelegraphSeconds);
                float flicker = 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(Time.time * 22f));
                p.warnLine.widthMultiplier = Mathf.Lerp(0.6f, 1.35f, u);
                if (p.warnMat != null)
                {
                    Color c = PrimordiaPalette.PredatorCrimson;
                    c.a = Mathf.Lerp(0.30f, 0.85f, u) * flicker;
                    p.warnMat.SetColor("_BaseColor", c);
                }
            }

            // Devorar al contacto si es vulnerable
            if (vulnerable && player != null && distPlayer < HitRadius + 0.45f)
            {
                DevourPredator(p);
                return;
            }

            ApplyPredatorVisual(p, vulnerable ? 1f : 0f);
        }

        private void ApplyPredatorVisual(Predator p, float vulnerable01)
        {
            if (p.mr == null || p.mpb == null) return;
            Color baseCol = _scaleIndex >= 2 ? PrimordiaPalette.PredatorVolcanic : PrimordiaPalette.PredatorCrimson;
            float boost = 0.55f;
            Color tint = baseCol;

            if (vulnerable01 > 0.5f)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 7.5f + p.phase);
                tint = Color.Lerp(PrimordiaPalette.PredatorVulnerable, Color.white, pulse * 0.18f);
                boost = 0.55f + pulse * 0.45f;
            }
            else if (p.state == PredState.Telegraph)
            {
                float flash = Mathf.Abs(Mathf.Sin(Time.time * 20f));
                tint = Color.Lerp(baseCol, PrimordiaPalette.Hex("#FFE0E6"), flash * 0.35f);
                boost = 0.9f + flash * 0.5f;
            }
            else if (p.state == PredState.Recover)
            {
                tint = Color.Lerp(baseCol, PrimordiaPalette.Hex("#5A1A2A"), 0.35f);
                boost = 0.35f;
            }

            p.mpb.SetColor("_InstanceTint", tint);
            p.mpb.SetFloat("_InstanceBoost", boost);
            p.mr.SetPropertyBlock(p.mpb);
        }

        // ------------------------------------------------------------------ Golpe y orbes

        private void ApplyHitToPlayer(Predator p, PlayerOrganismController player, Vector3 playerPos)
        {
            EconomyManager eco = EconomyManager.Instance;
            double lost = 0.0;
            double recoverable = 0.0;
            if (eco != null)
                lost = eco.ApplyPredatorHitPenalty(HitBiomassRatio, out recoverable);

            Vector3 knock = playerPos - p.tf.position;
            knock.y = 0f;
            if (knock.sqrMagnitude < 0.01f) knock = p.lungeDir;
            player.TriggerHitInvulnerability(HitInvulnerabilitySeconds, knock.normalized);

            if (recoverable > 0.0)
                ScatterOrbs(playerPos, recoverable);

            TotalHitsTaken++;
            p.state = PredState.Recover;
            p.timer = RecoverSeconds;
            p.velocity = -p.lungeDir * 2.5f;

            PrimordiaAudio.Instance?.PlayPredatorHit();
            ShockwavePulseEffect.Instance?.SpawnCollectPop(playerPos, PrimordiaPalette.PredatorCrimson);
            PopupRequested?.Invoke($"-{NumberFormatter.Format(lost)}", playerPos + Vector3.up * 1.4f, PrimordiaPalette.PredatorCrimson);
            ToastRequested?.Invoke("¡GOLPE DE DEPREDADOR! Recupera los orbes dorados", PrimordiaPalette.PredatorCrimson);
        }

        private void ScatterOrbs(Vector3 center, double totalValue)
        {
            double each = totalValue / OrbsPerHit;
            for (int i = 0; i < OrbsPerHit; i++)
            {
                Orb o = AcquireOrb();
                if (o == null) break;
                float ang = (i / (float)OrbsPerHit) * Mathf.PI * 2f + UnityEngine.Random.Range(-0.2f, 0.2f);
                Vector3 dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                o.active = true;
                o.homing = false;
                o.value = each;
                o.life = OrbLifetime;
                o.velocity = dir * UnityEngine.Random.Range(6.5f, 9.5f);
                o.go.transform.position = new Vector3(center.x, PlaneY + 0.2f, center.z) + dir * 0.6f;
                o.go.transform.localScale = Vector3.one * (_scaleIndex >= 2 ? 0.42f : 0.34f);
                o.go.SetActive(true);
            }
        }

        private Orb AcquireOrb()
        {
            for (int i = 0; i < _orbs.Count; i++)
                if (!_orbs[i].active) return _orbs[i];
            return null;
        }

        private static void DeactivateOrb(Orb o)
        {
            o.active = false;
            o.homing = false;
            if (o.go != null) o.go.SetActive(false);
        }

        private void UpdateOrbs(float dt, PlayerOrganismController player, Vector3 playerPos, EconomyManager eco)
        {
            // Los orbes solo pueden recogerse tras un breve margen para que se vean dispersarse
            float absR = eco != null ? eco.AbsorptionRadius : 2.4f;
            for (int i = 0; i < _orbs.Count; i++)
            {
                Orb o = _orbs[i];
                if (!o.active) continue;

                o.life -= dt;
                if (o.life <= 0f)
                {
                    DeactivateOrb(o);
                    continue;
                }

                Transform tf = o.go.transform;
                Vector3 to = playerPos - tf.position;
                to.y = 0f;
                float d = to.magnitude;
                bool collectable = o.life < OrbLifetime - 0.45f && player != null;

                if (collectable && d < absR)
                    o.homing = true;

                if (o.homing)
                {
                    o.velocity = Vector3.Lerp(o.velocity, to.normalized * 16f, 1f - Mathf.Exp(-10f * dt));
                }
                else
                {
                    o.velocity *= Mathf.Exp(-3.2f * dt);
                }

                Vector3 next = tf.position + o.velocity * dt;
                next.y = PlaneY + 0.2f + Mathf.Abs(Mathf.Sin(Time.time * 5f + i)) * 0.18f;
                Vector2 xz = new Vector2(next.x, next.z);
                float maxR = (_cfg != null ? _cfg.playableRadius : 26f) - 0.8f;
                if (xz.magnitude > maxR) { xz = xz.normalized * maxR; next.x = xz.x; next.z = xz.y; }
                tf.position = next;

                if (collectable && d < 0.8f)
                {
                    eco?.RefundRecoveredOrb(o.value);
                    PrimordiaAudio.Instance?.PlayOrbRecover();
                    ShockwavePulseEffect.Instance?.SpawnCollectPop(tf.position, PrimordiaPalette.AnomalocarisGold);
                    PopupRequested?.Invoke($"+{NumberFormatter.Format(o.value)}", tf.position + Vector3.up * 0.9f, PrimordiaPalette.AnomalocarisGold);
                    DeactivateOrb(o);
                    continue;
                }

                // Parpadeo en los ultimos 2 segundos
                bool visible = o.life > 2f || Mathf.Repeat(o.life * 8f, 1f) > 0.35f;
                if (o.mr != null) o.mr.enabled = visible;
                if (o.mpb != null && o.mr != null)
                {
                    o.mpb.SetColor("_InstanceTint", PrimordiaPalette.AnomalocarisGold);
                    o.mpb.SetFloat("_InstanceBoost", 0.75f + 0.25f * Mathf.Sin(Time.time * 9f + i));
                    o.mr.SetPropertyBlock(o.mpb);
                }
            }
        }

        // ------------------------------------------------------------------ Caza

        private void DevourPredator(Predator p)
        {
            EconomyManager eco = EconomyManager.Instance;
            double reward = 0.0;
            if (eco != null)
            {
                double baseReward = eco.BaseNodeYield * eco.NodeYieldMultiplier * eco.MetabolicFlowMultiplier;
                double mult = _scaleIndex >= 2 ? 60.0 : 45.0;
                reward = eco.GrantPredatorHuntBonus(baseReward * mult, 0.35f);
            }

            TotalDevoured++;
            Vector3 pos = p.tf.position;
            p.state = PredState.Dead;
            p.timer = RespawnSeconds;
            p.vulnerableTimer = 0f;
            p.warnLine.gameObject.SetActive(false);
            p.go.SetActive(false);

            if (!BiologicalCodex.IsDiscovered(CodexId))
                BiologicalCodex.Discover(CodexId);

            PrimordiaAudio.Instance?.PlayPredatorDevour();
            ShockwavePulseEffect.Instance?.SpawnMetamorphosisFlash(pos, PrimordiaPalette.PredatorVulnerable);
            PlayerOrganismController.Instance?.NotifyNodeAbsorbed(3);
            PopupRequested?.Invoke($"+{NumberFormatter.Format(reward)} DEVORADO", pos + Vector3.up * 1.6f, PrimordiaPalette.PredatorVulnerable);
            string name = _scaleIndex >= 2 ? "QUETOGNATO" : "BACTERIÓFAGO";
            ToastRequested?.Invoke($"{name} DEVORADO · BONUS DE FLUJO", PrimordiaPalette.PredatorVulnerable);
        }
    }
}
