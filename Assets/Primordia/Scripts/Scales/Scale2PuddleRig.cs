using System.Collections.Generic;
using UnityEngine;
using Primordia.Core;
using Primordia.Economy;
using Primordia.Visuals;

namespace Primordia.Scales
{
    /// <summary>
    /// Escala 2 - Charco / Estanque (Rig normalizado 1-100):
    /// - Diorama de laboratorio en ruinas: hormigon agrietado, placa de Petri rota a escala real en el centro,
    ///   restos metalicos oxidados y charco reflectante que transiciona de toxico (#3A4D2D) a cristalino (#1CA8B8)
    /// - Colonias volumetricas de algas bioluminiscentes (#56FF9F) y esporas flotantes con GPU Instancing
    /// </summary>
    public class Scale2PuddleRig : ScaleRig
    {
        [SerializeField] private MeshRenderer puddleWaterRenderer;
        [SerializeField] private Material algaeGlowMaterial;
        [SerializeField] private Material sporeInstancedMaterial;
        [SerializeField] private ParticleSystem mistSporeParticles;

        private readonly List<Transform> _algaeClusters = new List<Transform>();
        private readonly List<MeshRenderer> _algaeRenderers = new List<MeshRenderer>();
        private MaterialPropertyBlock _waterMpb;
        private MaterialPropertyBlock _algaeMpb;
        private Material _runtimeSporeMat;
        private Mesh _sporeMesh;
        private Matrix4x4[] _sporeMatrices;
        private Vector4[] _sporeTints;
        private Vector3[] _sporePositions;
        private float[] _sporePhases;
        private MaterialPropertyBlock _instancedMpb;

        private float _pulseWaveTime = -1f;
        private Vector3 _pulseWorldOrigin;

        private const int MaxPuddleSpores = 180;

        public void BindRuntimeAssets(
            MeshRenderer waterRenderer,
            Material algaeMat,
            Material sporeMat,
            Mesh sporeMesh,
            List<Transform> algaeRoots,
            ParticleSystem mistPs)
        {
            puddleWaterRenderer = waterRenderer;
            algaeGlowMaterial = algaeMat;
            sporeInstancedMaterial = sporeMat;
            _sporeMesh = sporeMesh;
            _algaeClusters.Clear();
            _algaeRenderers.Clear();
            if (algaeRoots != null)
            {
                _algaeClusters.AddRange(algaeRoots);
                for (int i = 0; i < algaeRoots.Count; i++)
                {
                    if (algaeRoots[i] != null && algaeRoots[i].TryGetComponent<MeshRenderer>(out var mr))
                        _algaeRenderers.Add(mr);
                }
            }
            mistSporeParticles = mistPs;
        }

        private void Start()
        {
            _waterMpb = new MaterialPropertyBlock();
            _algaeMpb = new MaterialPropertyBlock();
            if (sporeInstancedMaterial != null)
                _runtimeSporeMat = new Material(sporeInstancedMaterial);

            if (_sporeMesh == null)
            {
                var tmp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                _sporeMesh = tmp.GetComponent<MeshFilter>().sharedMesh;
                Destroy(tmp);
            }

            _sporeMatrices = new Matrix4x4[MaxPuddleSpores];
            _sporeTints = new Vector4[MaxPuddleSpores];
            _sporePositions = new Vector3[MaxPuddleSpores];
            _sporePhases = new float[MaxPuddleSpores];
            _instancedMpb = new MaterialPropertyBlock();

            for (int i = 0; i < MaxPuddleSpores; i++)
            {
                Vector2 disk = Random.insideUnitCircle * 11.5f;
                _sporePositions[i] = new Vector3(disk.x, Random.Range(0.22f, 1.35f), disk.y);
                _sporePhases[i] = Random.Range(0f, Mathf.PI * 2f);
                _sporeTints[i] = (i % 2 == 0)
                    ? (Vector4)PrimordiaPalette.S2AlgaeBio
                    : (Vector4)PrimordiaPalette.S2WaterPure;
            }
        }

        private void Update()
        {
            if (!gameObject.activeInHierarchy) return;

            EconomyManager eco = EconomyManager.Instance;
            float purity = eco != null ? eco.PurityFactor : 0.25f;
            float symbiosis = eco != null ? eco.BioluminescenceFactor : 0.35f;

            UpdateWaterShader(purity, symbiosis);
            UpdateAlgaeColonies(purity, symbiosis);
            RenderFloatingSpores(symbiosis);
        }

        private void UpdateWaterShader(float purity, float symbiosis)
        {
            if (puddleWaterRenderer == null || _waterMpb == null) return;

            _waterMpb.SetFloat("_Purity", Mathf.Clamp01(purity * 0.85f + 0.15f));
            _waterMpb.SetFloat("_Symbiosis", 0.35f + symbiosis * 1.5f);

            if (_pulseWaveTime >= 0f)
            {
                _pulseWaveTime += Time.deltaTime * 1.15f;
                if (_pulseWaveTime > 1.0f)
                    _pulseWaveTime = -1f;
                _waterMpb.SetVector("_PulseOrigin", _pulseWorldOrigin);
                _waterMpb.SetFloat("_PulseProgress", _pulseWaveTime);
            }
            else
            {
                _waterMpb.SetFloat("_PulseProgress", -1f);
            }

            puddleWaterRenderer.SetPropertyBlock(_waterMpb);
        }

        private void UpdateAlgaeColonies(float purity, float symbiosis)
        {
            float targetScale = Mathf.Lerp(0.65f, 1.45f, Mathf.Clamp01(purity * 0.5f + symbiosis * 0.5f));
            if (_algaeMpb != null)
                _algaeMpb.SetFloat("_InstanceBoost", symbiosis * 1.6f);

            for (int i = 0; i < _algaeClusters.Count; i++)
            {
                Transform a = _algaeClusters[i];
                if (a == null) continue;
                float sway = 1f + Mathf.Sin(Time.time * 1.6f + i * 0.7f) * 0.06f;
                a.localScale = Vector3.one * (targetScale * sway);
                if (i < _algaeRenderers.Count && _algaeRenderers[i] != null && _algaeMpb != null)
                    _algaeRenderers[i].SetPropertyBlock(_algaeMpb);
            }

            if (mistSporeParticles != null)
            {
                var em = mistSporeParticles.emission;
                em.rateOverTime = Mathf.Lerp(10f, 36f, symbiosis);
            }
        }

        private void RenderFloatingSpores(float symbiosis)
        {
            Material mat = _runtimeSporeMat != null ? _runtimeSporeMat : sporeInstancedMaterial;
            if (mat == null || _sporeMesh == null || _sporeMatrices == null)
                return;

            int count = Mathf.Clamp(64 + Mathf.RoundToInt(symbiosis * 110f), 64, MaxPuddleSpores);
            Matrix4x4 m = transform.localToWorldMatrix;
            float t = Time.time;

            for (int i = 0; i < count; i++)
            {
                float ph = _sporePhases[i] + t * 0.8f;
                Vector3 p = _sporePositions[i] + new Vector3(Mathf.Sin(ph) * 0.25f, Mathf.Sin(ph * 1.4f) * 0.14f, Mathf.Cos(ph) * 0.25f);
                _sporeMatrices[i] = m * Matrix4x4.TRS(p, Quaternion.identity, Vector3.one * 0.085f);
            }

            mat.SetFloat("_PulseBoost", 0.5f + symbiosis * 1.8f);
            _instancedMpb.SetVectorArray("_InstanceTint", _sporeTints);
            Graphics.DrawMeshInstanced(_sporeMesh, 0, mat, _sporeMatrices, count, _instancedMpb);
        }

        public override void ReceiveChemicalPulse(Vector3 worldHitPoint)
        {
            _pulseWorldOrigin = worldHitPoint;
            _pulseWaveTime = 0f;
        }

        public override void OnMutationUpgraded(MutationId id, int newLevel)
        {
            // La respuesta visual reacciona continuamente via UpdateWaterShader y UpdateAlgaeColonies
        }
    }
}
