using System.Collections.Generic;
using UnityEngine;
using Primordia.Economy;

namespace Primordia.Scales
{
    /// <summary>
    /// Escala 2 - Charco / Estanque en Ruinas (radio navegable 36u):
    /// - Agua translucida con causticas, transiciones FBM organicas (cero radar 2D) y lecho sumergido
    /// - Capa de paralaje rocosa/lodo (Y = -2.5..-5.5) con burbujas ascendentes
    /// - Losas biseladas con musgo humedo, tuberias con bridas y placa de Petri rota en el centro
    /// </summary>
    public class Scale2PuddleRig : ScaleRig
    {
        [SerializeField] private MeshRenderer puddleWaterRenderer;
        [SerializeField] private Transform parallaxBedRoot;
        [SerializeField] private ParticleSystem mistSporeParticles;
        [SerializeField] private ParticleSystem underwaterBubbles;
        [SerializeField] private List<Transform> algaeClusters = new List<Transform>();

        private readonly List<MeshRenderer> _algaeRenderers = new List<MeshRenderer>();
        private MaterialPropertyBlock _waterMpb;
        private MaterialPropertyBlock _algaeMpb;

        public void BindRuntimeAssets(
            MeshRenderer waterMr,
            Transform parallaxRoot,
            List<Transform> algaeRoots,
            ParticleSystem mistPs,
            ParticleSystem bubblePs)
        {
            puddleWaterRenderer = waterMr;
            parallaxBedRoot = parallaxRoot;
            mistSporeParticles = mistPs;
            underwaterBubbles = bubblePs;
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

            if (parallaxBedRoot != null)
            {
                parallaxBedRoot.localPosition = new Vector3(
                    Mathf.Sin(Time.time * 0.15f) * 0.12f,
                    0f,
                    Mathf.Cos(Time.time * 0.13f) * 0.12f);
            }

            float targetScale = Mathf.Lerp(0.85f, 1.35f, Mathf.Clamp01(resist * 0.5f + metab * 0.5f));
            if (_algaeMpb != null)
                _algaeMpb.SetFloat("_InstanceBoost", 0.18f + metab * 0.35f);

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
            if (underwaterBubbles != null)
            {
                var em = underwaterBubbles.emission;
                em.rateOverTime = Mathf.Lerp(10f, 24f, metab);
            }
        }

        public override void OnUpgradePurchased(UpgradeBranchId id, int newLevel)
        {
        }
    }
}
