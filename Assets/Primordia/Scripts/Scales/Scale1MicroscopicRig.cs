using System.Collections.Generic;
using UnityEngine;
using Primordia.Core;
using Primordia.Economy;
using Primordia.Visuals;

namespace Primordia.Scales
{
    /// <summary>
    /// Escala 1 - Microscopica (Rig normalizado 1-100):
    /// - Gota 3D translucida sobre placa de Petri oscura y fragmentos de cristal fracturado
    /// - Bacterias extremofilas animadas con flagelos ondulantes y division celular (mitosis)
    /// - Esporas perifericas via Graphics.DrawMeshInstanced + particulas de toxinas ambar y motas cian
    /// </summary>
    public class Scale1MicroscopicRig : ScaleRig
    {
        private class BacteriumAgent
        {
            public Transform root;
            public Transform flagellumPivot;
            public Renderer bodyRenderer;
            public Renderer flagellumRenderer;
            public MaterialPropertyBlock mpb;
            public Vector3 velocity;
            public Vector3 wanderDir;
            public float phaseOffset;
            public float baseScale;
            public float mitosisTimer;
            public float boostTimer;
            public bool dividing;
        }

        private const int BaseHeroBacteria = 14;
        private const int MaxHeroBacteria = 44;
        private const int MaxInstancedSpores = 260;

        [SerializeField] private MeshRenderer dropletRenderer;
        [SerializeField] private Material bacteriumMaterial;
        [SerializeField] private Material sporeInstancedMaterial;
        [SerializeField] private ParticleSystem amberToxinParticles;
        [SerializeField] private ParticleSystem bioMoteParticles;

        private readonly List<BacteriumAgent> _bacteria = new List<BacteriumAgent>();
        private Mesh _bacillusMesh;
        private Mesh _flagellumMesh;
        private Mesh _sporeMesh;
        private Transform _bacteriaContainer;
        private MaterialPropertyBlock _dropletMpb;
        private Material _runtimeSporeMat;

        private Matrix4x4[] _sporeMatrices;
        private Vector4[] _sporeTints;
        private float[] _sporeSpeeds;
        private float[] _sporePhases;
        private Vector3[] _sporeAnchors;
        private MaterialPropertyBlock _instancedMpb;

        private float _pulseWaveTime = -1f;
        private Vector3 _pulseWorldOrigin;
        private float _autoMitosisCooldown = 6f;

        public void BindRuntimeAssets(
            MeshRenderer dropRenderer,
            Material microbeMat,
            Material instancedMat,
            Mesh bacillusMesh,
            Mesh flagellumMesh,
            Mesh sporeMesh,
            Transform bacteriaParent,
            ParticleSystem toxinPs,
            ParticleSystem bioPs)
        {
            dropletRenderer = dropRenderer;
            bacteriumMaterial = microbeMat;
            sporeInstancedMaterial = instancedMat;
            _bacillusMesh = bacillusMesh;
            _flagellumMesh = flagellumMesh;
            _sporeMesh = sporeMesh;
            _bacteriaContainer = bacteriaParent;
            amberToxinParticles = toxinPs;
            bioMoteParticles = bioPs;
        }

        private void Start()
        {
            _dropletMpb = new MaterialPropertyBlock();
            if (sporeInstancedMaterial != null)
                _runtimeSporeMat = new Material(sporeInstancedMaterial);
            EnsureProceduralCaches();
            SyncPopulationWithEconomy(immediate: true);
            InitializeInstancedSpores();
        }

        private void EnsureProceduralCaches()
        {
            if (_bacillusMesh == null)
                _bacillusMesh = ProceduralMeshFactory.CreateBacillusBodyMesh();
            if (_flagellumMesh == null)
                _flagellumMesh = ProceduralMeshFactory.CreateTaperedFlagellumMesh();
            if (_sporeMesh == null)
            {
                var tmp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                _sporeMesh = tmp.GetComponent<MeshFilter>().sharedMesh;
                Destroy(tmp);
            }
            if (_bacteriaContainer == null)
            {
                var c = new GameObject("BacteriaColony");
                c.transform.SetParent(transform, false);
                _bacteriaContainer = c.transform;
            }
        }

        private void InitializeInstancedSpores()
        {
            _sporeMatrices = new Matrix4x4[MaxInstancedSpores];
            _sporeTints = new Vector4[MaxInstancedSpores];
            _sporeSpeeds = new float[MaxInstancedSpores];
            _sporePhases = new float[MaxInstancedSpores];
            _sporeAnchors = new Vector3[MaxInstancedSpores];
            _instancedMpb = new MaterialPropertyBlock();

            for (int i = 0; i < MaxInstancedSpores; i++)
            {
                Vector3 dir = Random.onUnitSphere;
                dir.y = Mathf.Abs(dir.y) * 0.72f + 0.12f;
                float r = Random.Range(0.4f, 3.65f);
                _sporeAnchors[i] = new Vector3(dir.x * r, Mathf.Clamp(dir.y * 2.1f, 0.2f, 2.25f), dir.z * r);
                _sporePhases[i] = Random.Range(0f, Mathf.PI * 2f);
                _sporeSpeeds[i] = Random.Range(0.55f, 1.4f);
                _sporeTints[i] = (i % 3 == 0)
                    ? (Vector4)PrimordiaPalette.S1BioEmerald
                    : (Vector4)PrimordiaPalette.S1BioCyan;
            }
        }

        private void Update()
        {
            if (!gameObject.activeInHierarchy) return;

            EconomyManager eco = EconomyManager.Instance;
            float purity = eco != null ? eco.PurityFactor : 0f;
            float flagella = eco != null ? eco.FlagellaFactor : 0f;
            float symbiosis = eco != null ? eco.BioluminescenceFactor : 0f;

            UpdateDropletShader(purity, symbiosis);
            UpdateParticleLayers(purity, symbiosis);
            UpdateBacteriaSwarm(flagella, symbiosis);
            RenderInstancedSpores(symbiosis);

            // Mitosis visual espontanea sutil cuando la colonia produce biomasa activamente
            _autoMitosisCooldown -= Time.deltaTime;
            if (_autoMitosisCooldown <= 0f && _bacteria.Count > 0)
            {
                _autoMitosisCooldown = Mathf.Lerp(5.5f, 2.0f, eco != null ? eco.GetNormalizedVisual(MutationId.MitosisExtremofila) : 0f);
                TriggerRandomVisualMitosis(spawnNewIfRoom: false);
            }
        }

        private void UpdateDropletShader(float purity, float symbiosis)
        {
            if (dropletRenderer == null || _dropletMpb == null) return;

            _dropletMpb.SetFloat("_Purity", purity);
            _dropletMpb.SetFloat("_Symbiosis", 0.25f + symbiosis * 1.4f);

            if (_pulseWaveTime >= 0f)
            {
                _pulseWaveTime += Time.deltaTime * 1.55f;
                if (_pulseWaveTime > 1.0f)
                {
                    _pulseWaveTime = -1f;
                }
                _dropletMpb.SetVector("_PulseOrigin", _pulseWorldOrigin);
                _dropletMpb.SetFloat("_PulseProgress", _pulseWaveTime);
            }
            else
            {
                _dropletMpb.SetFloat("_PulseProgress", -1f);
            }

            dropletRenderer.SetPropertyBlock(_dropletMpb);
        }

        private void UpdateParticleLayers(float purity, float symbiosis)
        {
            if (amberToxinParticles != null)
            {
                var em = amberToxinParticles.emission;
                // Enzimas Purificadoras reducen drasticamente la densidad de toxinas ambar
                em.rateOverTime = Mathf.Lerp(44f, 2.5f, purity);
            }

            if (bioMoteParticles != null)
            {
                var em = bioMoteParticles.emission;
                em.rateOverTime = Mathf.Lerp(14f, 48f, symbiosis * 0.7f + purity * 0.3f);
            }
        }

        private void UpdateBacteriaSwarm(float flagellaFactor, float symbiosisFactor)
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            float swimSpeed = Mathf.Lerp(0.65f, 1.95f, flagellaFactor);
            float flagellumLen = Mathf.Lerp(0.45f, 1.45f, flagellaFactor);
            float flagellumRate = Mathf.Lerp(6.5f, 15.0f, flagellaFactor);
            float volumeRadius = 3.55f * transform.lossyScale.x;
            Vector3 dropletCenter = transform.position + Vector3.up * (1.15f * transform.lossyScale.y);

            for (int i = 0; i < _bacteria.Count; i++)
            {
                BacteriumAgent b = _bacteria[i];
                if (b.root == null) continue;

                // Deriva browniana suave en 3D + separacion suave entre celulas para distribuirse en toda la gota
                b.phaseOffset += dt * (1.2f + flagellaFactor);
                Vector3 tangent = new Vector3(-b.root.localPosition.z, 0f, b.root.localPosition.x).normalized;
                b.wanderDir = (b.wanderDir + Random.insideUnitSphere * (dt * 1.4f) + tangent * (dt * 0.55f)).normalized;

                // Repulsion suave entre bacterias vecinas para evitar amontonamiento en el centro
                for (int j = 0; j < _bacteria.Count; j++)
                {
                    if (i == j || _bacteria[j].root == null) continue;
                    Vector3 sep = b.root.localPosition - _bacteria[j].root.localPosition;
                    float sqrD = sep.sqrMagnitude;
                    if (sqrD > 0.0001f && sqrD < 1.15f)
                        b.wanderDir += sep.normalized * (dt * 2.4f);
                }
                b.wanderDir.Normalize();

                Vector3 localOffset = b.root.localPosition - new Vector3(0f, 1.05f, 0f);
                Vector3 ellipsoidNorm = new Vector3(localOffset.x / 3.65f, localOffset.y / 0.95f, localOffset.z / 3.65f);
                if (ellipsoidNorm.magnitude > 0.88f)
                {
                    Vector3 inward = -ellipsoidNorm.normalized;
                    b.wanderDir = Vector3.Slerp(b.wanderDir, inward, dt * 4.5f).normalized;
                }

                Vector3 desiredVel = b.wanderDir * swimSpeed;
                b.velocity = Vector3.Lerp(b.velocity, desiredVel, dt * 3.2f);
                Vector3 nextLocal = b.root.localPosition + b.velocity * dt;
                nextLocal.y = Mathf.Clamp(nextLocal.y, 0.24f, 2.20f);
                b.root.localPosition = nextLocal;

                if (b.velocity.sqrMagnitude > 0.002f)
                {
                    Quaternion targetRot = Quaternion.LookRotation(b.velocity.normalized, Vector3.up);
                    b.root.localRotation = Quaternion.Slerp(b.root.localRotation, targetRot, dt * 5.0f);
                }

                // Animacion ondulante del flagelo propulsor
                if (b.flagellumPivot != null)
                {
                    float tailScaleZ = flagellumLen;
                    b.flagellumPivot.localScale = new Vector3(
                        Mathf.Lerp(0.75f, 1.25f, flagellaFactor),
                        Mathf.Lerp(0.75f, 1.25f, flagellaFactor),
                        tailScaleZ);

                    float swingYaw = Mathf.Sin(Time.time * flagellumRate + b.phaseOffset) * Mathf.Lerp(14f, 34f, flagellaFactor);
                    float swingPitch = Mathf.Cos(Time.time * flagellumRate * 0.7f + b.phaseOffset) * 10f;
                    b.flagellumPivot.localRotation = Quaternion.Euler(swingPitch, swingYaw, 0f);
                }

                // Animacion visual de division celular (mitosis)
                float pinch = 0f;
                float lengthScale = 1f;
                if (b.dividing)
                {
                    b.mitosisTimer += dt * 1.15f;
                    float m = Mathf.Clamp01(b.mitosisTimer);
                    pinch = Mathf.Sin(m * Mathf.PI);
                    lengthScale = 1f + pinch * 0.42f;
                    if (m >= 1f)
                    {
                        b.dividing = false;
                        b.mitosisTimer = 0f;
                        b.boostTimer = 0.8f;
                    }
                }

                b.root.localScale = new Vector3(b.baseScale, b.baseScale, b.baseScale * lengthScale);

                if (b.boostTimer > 0f)
                    b.boostTimer = Mathf.Max(0f, b.boostTimer - dt);

                if (b.bodyRenderer != null && b.mpb != null)
                {
                    float boost = b.boostTimer * 1.6f + symbiosisFactor * 1.25f + pinch * 0.9f;
                    b.mpb.SetFloat("_InstanceMitosis", pinch);
                    b.mpb.SetFloat("_InstanceBoost", boost);
                    Color tint = Color.Lerp(PrimordiaPalette.S1BioCyan, PrimordiaPalette.S1BioEmerald, (i % 4) * 0.25f);
                    b.mpb.SetColor("_InstanceTint", tint);
                    b.bodyRenderer.SetPropertyBlock(b.mpb);
                }
            }
        }

        private void RenderInstancedSpores(float symbiosisFactor)
        {
            Material mat = _runtimeSporeMat != null ? _runtimeSporeMat : sporeInstancedMaterial;
            if (mat == null || _sporeMesh == null || _sporeMatrices == null)
                return;

            EconomyManager eco = EconomyManager.Instance;
            int mitosisLvl = eco != null ? eco.MitosisLevel : 0;
            int count = Mathf.Clamp(72 + mitosisLvl * 22, 72, MaxInstancedSpores);
            float t = Time.time;

            Matrix4x4 parentMatrix = transform.localToWorldMatrix;
            float size = Mathf.Lerp(0.032f, 0.052f, symbiosisFactor);

            for (int i = 0; i < count; i++)
            {
                Vector3 a = _sporeAnchors[i];
                float ph = _sporePhases[i] + t * _sporeSpeeds[i];
                Vector3 localPos = a + new Vector3(Mathf.Sin(ph) * 0.24f, Mathf.Cos(ph * 0.8f) * 0.16f, Mathf.Cos(ph * 1.1f) * 0.24f);
                _sporeMatrices[i] = parentMatrix * Matrix4x4.TRS(localPos, Quaternion.identity, Vector3.one * size);
            }

            mat.SetFloat("_PulseBoost", 0.35f + symbiosisFactor * 1.85f);
            _instancedMpb.SetVectorArray("_InstanceTint", _sporeTints);
            Graphics.DrawMeshInstanced(_sporeMesh, 0, mat, _sporeMatrices, count, _instancedMpb);
        }

        public override void ReceiveChemicalPulse(Vector3 worldHitPoint)
        {
            _pulseWorldOrigin = worldHitPoint;
            _pulseWaveTime = 0f;

            Vector3 localHit = transform.InverseTransformPoint(worldHitPoint);
            float pushRadius = 3.2f;

            for (int i = 0; i < _bacteria.Count; i++)
            {
                BacteriumAgent b = _bacteria[i];
                if (b.root == null) continue;
                Vector3 delta = b.root.localPosition - localHit;
                float d = delta.magnitude;
                if (d < pushRadius)
                {
                    float force = (1f - d / pushRadius) * 2.8f;
                    Vector3 pushDir = d > 0.05f ? delta.normalized : Random.insideUnitSphere.normalized;
                    b.velocity += pushDir * force;
                    b.boostTimer = 1.1f;
                }
            }
        }

        public override void OnMutationUpgraded(MutationId id, int newLevel)
        {
            if (id == MutationId.MitosisExtremofila)
            {
                SyncPopulationWithEconomy(immediate: false);
                TriggerRandomVisualMitosis(spawnNewIfRoom: false);
            }
            else if (id == MutationId.SimbiosisBioluminiscente)
            {
                for (int i = 0; i < _bacteria.Count; i++)
                    _bacteria[i].boostTimer = 1.2f;
            }
        }

        private void SyncPopulationWithEconomy(bool immediate)
        {
            int mitosisLvl = EconomyManager.Instance != null ? EconomyManager.Instance.MitosisLevel : 0;
            int targetCount = Mathf.Clamp(BaseHeroBacteria + mitosisLvl * 3, BaseHeroBacteria, MaxHeroBacteria);

            while (_bacteria.Count < targetCount)
            {
                Vector3 spawnPos;
                if (!immediate && _bacteria.Count > 0)
                {
                    BacteriumAgent parent = _bacteria[Random.Range(0, _bacteria.Count)];
                    parent.dividing = true;
                    parent.mitosisTimer = 0f;
                    spawnPos = parent.root.localPosition + Random.insideUnitSphere * 0.18f;
                    spawnPos.y = Mathf.Clamp(spawnPos.y, 0.25f, 2.15f);
                }
                else
                {
                    Vector2 disk = Random.insideUnitCircle * 2.9f;
                    spawnPos = new Vector3(disk.x, Random.Range(0.32f, 2.05f), disk.y);
                }

                SpawnBacterium(spawnPos);
            }
        }

        private void TriggerRandomVisualMitosis(bool spawnNewIfRoom)
        {
            if (_bacteria.Count == 0) return;
            BacteriumAgent chosen = _bacteria[Random.Range(0, _bacteria.Count)];
            chosen.dividing = true;
            chosen.mitosisTimer = 0f;
            chosen.boostTimer = 0.7f;

            if (spawnNewIfRoom && _bacteria.Count < MaxHeroBacteria)
                SpawnBacterium(chosen.root.localPosition + Vector3.right * 0.15f);
        }

        private void SpawnBacterium(Vector3 localPos)
        {
            var rootGo = new GameObject($"Bacterium_{_bacteria.Count}");
            rootGo.transform.SetParent(_bacteriaContainer, false);
            rootGo.transform.localPosition = localPos;
            rootGo.transform.localRotation = Quaternion.Euler(Random.Range(-15f, 15f), Random.Range(0f, 360f), 0f);

            var bodyMr = rootGo.AddComponent<MeshRenderer>();
            rootGo.AddComponent<MeshFilter>().sharedMesh = _bacillusMesh;
            bodyMr.sharedMaterial = bacteriumMaterial;
            bodyMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var flagPivot = new GameObject("Flagellum");
            flagPivot.transform.SetParent(rootGo.transform, false);
            flagPivot.transform.localPosition = new Vector3(0f, 0f, -0.34f);
            flagPivot.AddComponent<MeshFilter>().sharedMesh = _flagellumMesh;
            var flagMr = flagPivot.AddComponent<MeshRenderer>();
            flagMr.sharedMaterial = bacteriumMaterial;
            flagMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            _bacteria.Add(new BacteriumAgent
            {
                root = rootGo.transform,
                flagellumPivot = flagPivot.transform,
                bodyRenderer = bodyMr,
                flagellumRenderer = flagMr,
                mpb = new MaterialPropertyBlock(),
                wanderDir = Random.onUnitSphere,
                velocity = Random.onUnitSphere * 0.5f,
                phaseOffset = Random.Range(0f, Mathf.PI * 2f),
                baseScale = Random.Range(0.75f, 1.15f),
                boostTimer = 0.1f
            });
        }
    }
}
