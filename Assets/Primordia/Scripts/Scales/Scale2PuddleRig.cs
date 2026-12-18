using System.Collections.Generic;
using UnityEngine;
using Primordia.Core;
using Primordia.Economy;

namespace Primordia.Scales
{
    /// <summary>
    /// Escala 2 - Charco / Estanque en Laboratorio en Ruinas:
    /// - Orilla irregular de hormigon agrietado y humedo, escombros arquitectonicos largos y Placa de Petri fracturada central
    /// - Agua azul-petroleo con ondas concentricas de gotas del techo y derrame quimico iridiscente
    /// - Transformacion viva segun Maestria (0/6 -> 6/6): agua turquesa cristalina, musgo encendido y frondas algales floreciendo
    /// </summary>
    public class Scale2PuddleRig : ScaleRig
    {
        [SerializeField] private MeshRenderer puddleWaterRenderer;
        [SerializeField] private Transform parallaxBedRoot;
        [SerializeField] private ParticleSystem mistSporeParticles;
        [SerializeField] private ParticleSystem underwaterBubbles;
        [SerializeField] private List<Transform> algaeClusters = new List<Transform>();
        [SerializeField] private List<Transform> mossPatches = new List<Transform>();

        private readonly List<MeshRenderer> _algaeRenderers = new List<MeshRenderer>();
        private readonly List<MeshRenderer> _mossRenderers = new List<MeshRenderer>();
        private MaterialPropertyBlock _waterMpb;
        private MaterialPropertyBlock _algaeMpb;
        private MaterialPropertyBlock _mossMpb;

        public void BindRuntimeAssets(
            MeshRenderer waterMr,
            Transform parallaxRoot,
            List<Transform> algaeRoots,
            ParticleSystem mistPs,
            ParticleSystem bubblePs,
            List<Transform> mossRoots = null)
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

            mossPatches.Clear();
            _mossRenderers.Clear();
            if (mossRoots != null)
            {
                mossPatches.AddRange(mossRoots);
                for (int i = 0; i < mossRoots.Count; i++)
                {
                    if (mossRoots[i] != null && mossRoots[i].TryGetComponent<MeshRenderer>(out var mr))
                        _mossRenderers.Add(mr);
                }
            }
        }

        private void Awake()
        {
            _waterMpb = new MaterialPropertyBlock();
            _algaeMpb = new MaterialPropertyBlock();
            _mossMpb = new MaterialPropertyBlock();

            for (int i = 0; i < algaeClusters.Count; i++)
            {
                if (algaeClusters[i] != null && algaeClusters[i].TryGetComponent<MeshRenderer>(out var mr))
                    _algaeRenderers.Add(mr);
            }
            for (int i = 0; i < mossPatches.Count; i++)
            {
                if (mossPatches[i] != null && mossPatches[i].TryGetComponent<MeshRenderer>(out var mr))
                    _mossRenderers.Add(mr);
            }

            // Reemplazar Mat_AbyssalBed (Unlit casi #000000) por URP/Lit pizarra-petroleo para que las rocas de Era II lean facetas y relieve
            if (parallaxBedRoot != null)
            {
                Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
                if (urpLit != null)
                {
                    Material rockLitMat = new Material(urpLit)
                    {
                        enableInstancing = true
                    };
                    rockLitMat.SetColor("_BaseColor", new Color(0.12f, 0.20f, 0.24f, 1f));
                    rockLitMat.SetFloat("_Metallic", 0.04f);
                    rockLitMat.SetFloat("_Smoothness", 0.26f);

                    MeshRenderer[] bedMrs = parallaxBedRoot.GetComponentsInChildren<MeshRenderer>(true);
                    for (int i = 0; i < bedMrs.Length; i++)
                    {
                        if (bedMrs[i] != null && bedMrs[i].gameObject.name.StartsWith("SubmergedBedRock_"))
                        {
                            bedMrs[i].sharedMaterial = rockLitMat;
                            bedMrs[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                            bedMrs[i].receiveShadows = true;
                        }
                    }
                }
            }
        }

        private void Update()
        {
            if (!gameObject.activeInHierarchy) return;

            EconomyManager eco = EconomyManager.Instance;
            float resist = eco != null ? eco.ResistanceFactor : 0f;
            float metab = eco != null ? Mathf.Clamp01(eco.MetabolismLevel / (float)EconomyManager.MaxPassiveBranchLevel) : 0f;
            float mastery = eco != null ? eco.MasteryProgressNormalized : 0f;

            if (puddleWaterRenderer != null && _waterMpb != null)
            {
                _waterMpb.SetFloat("_Purity", Mathf.Clamp01(0.20f + resist * 0.40f + mastery * 0.40f));
                _waterMpb.SetFloat("_Symbiosis", 0.25f + metab * 0.45f + mastery * 0.35f);
                _waterMpb.SetFloat("_ResistanceFactor", resist);
                _waterMpb.SetFloat("_MasteryProgress", mastery);
                puddleWaterRenderer.SetPropertyBlock(_waterMpb);
            }

            if (parallaxBedRoot != null)
            {
                parallaxBedRoot.localPosition = new Vector3(
                    Mathf.Sin(Time.time * 0.15f) * 0.12f,
                    0f,
                    Mathf.Cos(Time.time * 0.13f) * 0.12f);
            }

            // Frondas algales floreciendo de pequenos brotes (0.32x) a colonias exuberantes (1.45x)
            float targetScale = Mathf.Lerp(0.32f, 1.45f, Mathf.Clamp01(mastery * 0.7f + metab * 0.3f));
            if (_algaeMpb != null)
                _algaeMpb.SetFloat("_InstanceBoost", Mathf.Lerp(0.08f, 0.62f, mastery));

            for (int i = 0; i < algaeClusters.Count; i++)
            {
                Transform a = algaeClusters[i];
                if (a == null) continue;
                float sway = 1f + Mathf.Sin(Time.time * 1.5f + i * 0.7f) * 0.06f;
                a.localScale = Vector3.one * (targetScale * sway);
                if (i < _algaeRenderers.Count && _algaeRenderers[i] != null && _algaeMpb != null)
                    _algaeRenderers[i].SetPropertyBlock(_algaeMpb);
            }

            // Musgo bioluminiscente expandiendose y encendiendose sobre el hormigon humedo
            float mossScale = Mathf.Lerp(0.55f, 1.45f, mastery);
            if (_mossMpb != null)
                _mossMpb.SetColor("_EmissionColor", PrimordiaPalette.S2AlgaeBio * Mathf.Lerp(0.18f, 0.85f, mastery));

            for (int i = 0; i < mossPatches.Count; i++)
            {
                Transform m = mossPatches[i];
                if (m == null) continue;
                m.localScale = Vector3.one * mossScale;
                if (i < _mossRenderers.Count && _mossRenderers[i] != null && _mossMpb != null)
                    _mossRenderers[i].SetPropertyBlock(_mossMpb);
            }

            if (mistSporeParticles != null)
            {
                var em = mistSporeParticles.emission;
                em.rateOverTime = Mathf.Lerp(8f, 24f, Mathf.Clamp01(metab * 0.5f + mastery * 0.5f));
            }
            if (underwaterBubbles != null)
            {
                var em = underwaterBubbles.emission;
                em.rateOverTime = Mathf.Lerp(10f, 26f, Mathf.Clamp01(metab * 0.4f + mastery * 0.6f));
            }
        }

        public override void OnUpgradePurchased(UpgradeBranchId id, int newLevel)
        {
        }
    }
}
