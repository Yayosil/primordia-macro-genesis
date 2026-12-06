using System.Collections.Generic;
using UnityEngine;
using Primordia.Economy;

namespace Primordia.Scales
{
    /// <summary>
    /// Escala 2 - Charco / Estanque Amplio (radio navegable 36u):
    /// - Laboratorio en ruinas con losas de hormigon agrietado, placa de Petri rota como monumento central,
    ///   tuberias oxidadas y rocas bajas navegables (obstaculos suaves)
    /// - Agua con 3 zonas claras (centro turquesa, medio esmeralda, borde ambar corrosivo) y algas contenidas
    /// </summary>
    public class Scale2PuddleRig : ScaleRig
    {
        [SerializeField] private MeshRenderer puddleWaterRenderer;
        [SerializeField] private ParticleSystem mistSporeParticles;
        [SerializeField] private List<Transform> algaeClusters = new List<Transform>();

        private readonly List<MeshRenderer> _algaeRenderers = new List<MeshRenderer>();
        private MaterialPropertyBlock _waterMpb;
        private MaterialPropertyBlock _algaeMpb;

        public void BindRuntimeAssets(
            MeshRenderer waterMr,
            List<Transform> algaeRoots,
            ParticleSystem mistPs)
        {
            puddleWaterRenderer = waterMr;
            mistSporeParticles = mistPs;
            algaeClusters.Clear();
            _algaeRenderers.Clear();
            if (algaeRoots != null)
            {
                algaeClusters.AddRange(algaeRoots);
                for (int i = 0; i < algaeRoots.Count; i++)
                {
                    if (algaeRoots[i] != null && algaeRoots[i].TryGetComponent<MeshRenderer>(out var mr))
                        _algaeRenderers.Add(mr);
                }
            }
        }

        private void Awake()
        {
            _waterMpb = new MaterialPropertyBlock();
            _algaeMpb = new MaterialPropertyBlock();
            for (int i = 0; i < algaeClusters.Count; i++)
            {
                if (algaeClusters[i] != null && algaeClusters[i].TryGetComponent<MeshRenderer>(out var mr))
                    _algaeRenderers.Add(mr);
            }
        }

        private void Update()
        {
            if (!gameObject.activeInHierarchy) return;

            EconomyManager eco = EconomyManager.Instance;
            float resist = eco != null ? eco.ResistanceFactor : 0f;
            float metab = eco != null ? Mathf.Clamp01(eco.MetabolismLevel / 14f) : 0f;

            if (puddleWaterRenderer != null && _waterMpb != null)
            {
                _waterMpb.SetFloat("_Purity", Mathf.Clamp01(0.30f + resist * 0.65f));
                _waterMpb.SetFloat("_Symbiosis", 0.25f + metab * 0.45f);
                _waterMpb.SetFloat("_ResistanceFactor", resist);
                puddleWaterRenderer.SetPropertyBlock(_waterMpb);
            }

            float targetScale = Mathf.Lerp(0.85f, 1.35f, Mathf.Clamp01(resist * 0.5f + metab * 0.5f));
            if (_algaeMpb != null)
                _algaeMpb.SetFloat("_InstanceBoost", 0.20f + metab * 0.45f);

            for (int i = 0; i < algaeClusters.Count; i++)
            {
                Transform a = algaeClusters[i];
                if (a == null) continue;
                float sway = 1f + Mathf.Sin(Time.time * 1.5f + i * 0.7f) * 0.05f;
                a.localScale = Vector3.one * (targetScale * sway);
                if (i < _algaeRenderers.Count && _algaeRenderers[i] != null && _algaeMpb != null)
                    _algaeRenderers[i].SetPropertyBlock(_algaeMpb);
            }

            if (mistSporeParticles != null)
            {
                var em = mistSporeParticles.emission;
                em.rateOverTime = Mathf.Lerp(8f, 20f, metab);
            }
        }

        public override void OnUpgradePurchased(UpgradeBranchId id, int newLevel)
        {
            // Reaccion visual continua via MaterialPropertyBlock
        }
    }
}
