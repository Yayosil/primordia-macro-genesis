using System.Collections.Generic;
using UnityEngine;
using Primordia.Economy;

namespace Primordia.Scales
{
    /// <summary>
    /// Escala 1 - Arena Microscopica Organica (radio navegable 26u):
    /// - Medio gelatinoso translucido con causticas y transiciones FBM (sin anillos radar duros)
    /// - Capa de paralaje sumergida (Y = -2.5..-6.0) con fibras organicas y particulas en suspension
    /// - Transformacion viva segun Maestria (0/6 -> 6/6): medio mas claro, bokeh profundo y micro-colonias en el cristal
    /// </summary>
    public class Scale1MicroscopicRig : ScaleRig
    {
        [SerializeField] private MeshRenderer arenaFloorRenderer;
        [SerializeField] private MeshRenderer dropletMeniscusRenderer;
        [SerializeField] private Transform parallaxLayerRoot;
        [SerializeField] private ParticleSystem amberToxinParticles;
        [SerializeField] private ParticleSystem bioMoteParticles;
        [SerializeField] private ParticleSystem deepParallaxParticles;
        [SerializeField] private List<Transform> rimMicroColonies = new List<Transform>();

        private MaterialPropertyBlock _floorMpb;
        private MaterialPropertyBlock _meniscusMpb;
        private float _tutorialIsolation01;

        public void SetTutorialIsolation(float isolation01)
        {
            _tutorialIsolation01 = Mathf.Clamp01(isolation01);
            ApplyTutorialIsolationVisuals();
        }

        private void ApplyTutorialIsolationVisuals()
        {
            bool hidePerimeter = _tutorialIsolation01 > 0.35f;
            if (dropletMeniscusRenderer != null && dropletMeniscusRenderer.gameObject.activeSelf == hidePerimeter)
                dropletMeniscusRenderer.gameObject.SetActive(!hidePerimeter);
            if (parallaxLayerRoot != null && parallaxLayerRoot.gameObject.activeSelf == hidePerimeter)
                parallaxLayerRoot.gameObject.SetActive(!hidePerimeter);
            if (hidePerimeter)
            {
                for (int i = 0; i < rimMicroColonies.Count; i++)
                {
                    if (rimMicroColonies[i] != null && rimMicroColonies[i].gameObject.activeSelf)
                        rimMicroColonies[i].gameObject.SetActive(false);
                }
            }
        }

        public void BindRuntimeAssets(
            MeshRenderer floorMr,
            MeshRenderer meniscusMr,
            Transform parallaxRoot,
            ParticleSystem toxinPs,
            ParticleSystem bioPs,
            ParticleSystem deepParallaxPs = null,
            List<Transform> rimColonies = null)
        {
            arenaFloorRenderer = floorMr;
            dropletMeniscusRenderer = meniscusMr;
            parallaxLayerRoot = parallaxRoot;
            amberToxinParticles = toxinPs;
            bioMoteParticles = bioPs;
            deepParallaxParticles = deepParallaxPs;
            rimMicroColonies.Clear();
            if (rimColonies != null)
                rimMicroColonies.AddRange(rimColonies);
        }

        private void Awake()
        {
            _floorMpb = new MaterialPropertyBlock();
            _meniscusMpb = new MaterialPropertyBlock();
        }

        private void Update()
        {
            if (!gameObject.activeInHierarchy) return;

            if (_tutorialIsolation01 > 0.001f)
                ApplyTutorialIsolationVisuals();

            EconomyManager eco = EconomyManager.Instance;
            float resist = eco != null ? eco.ResistanceFactor : 0f;
            float metab = eco != null ? Mathf.Clamp01(eco.MetabolismLevel / (float)EconomyManager.MaxPassiveBranchLevel) : 0f;
            float mastery = eco != null ? eco.MasteryProgressNormalized : 0f;

            if (arenaFloorRenderer != null && _floorMpb != null)
            {
                _floorMpb.SetFloat("_ResistanceFactor", resist);
                _floorMpb.SetFloat("_MasteryProgress", mastery);
                arenaFloorRenderer.SetPropertyBlock(_floorMpb);
            }

            if (dropletMeniscusRenderer != null && _meniscusMpb != null)
            {
                _meniscusMpb.SetFloat("_Purity", Mathf.Clamp01(0.25f + resist * 0.40f + mastery * 0.35f));
                _meniscusMpb.SetFloat("_Symbiosis", 0.25f + metab * 0.45f + mastery * 0.30f);
                dropletMeniscusRenderer.SetPropertyBlock(_meniscusMpb);
            }

            if (parallaxLayerRoot != null && parallaxLayerRoot.gameObject.activeSelf)
            {
                parallaxLayerRoot.Rotate(Vector3.up, Time.deltaTime * 0.65f, Space.World);
            }

            float particleVisibility = 1f - _tutorialIsolation01;
            if (amberToxinParticles != null)
            {
                var em = amberToxinParticles.emission;
                em.rateOverTime = Mathf.Lerp(26f, 6f, resist) * particleVisibility;
            }

            if (bioMoteParticles != null)
            {
                var em = bioMoteParticles.emission;
                em.rateOverTime = Mathf.Lerp(10f, 26f, Mathf.Clamp01(metab * 0.5f + mastery * 0.5f)) * Mathf.Lerp(1f, 0.35f, _tutorialIsolation01);
            }

            if (deepParallaxParticles != null)
            {
                var em = deepParallaxParticles.emission;
                em.rateOverTime = Mathf.Lerp(10f, 34f, mastery) * particleVisibility;
            }

            if (_tutorialIsolation01 > 0.35f)
                return;

            int colonyCount = rimMicroColonies.Count;
            for (int i = 0; i < colonyCount; i++)
            {
                Transform col = rimMicroColonies[i];
                if (col == null) continue;
                float threshold = 0.08f + (i / (float)Mathf.Max(1, colonyCount)) * 0.80f;
                float growth = Mathf.Clamp01((mastery - threshold) / 0.22f);
                if (growth <= 0.01f)
                {
                    if (col.gameObject.activeSelf) col.gameObject.SetActive(false);
                }
                else
                {
                    if (!col.gameObject.activeSelf) col.gameObject.SetActive(true);
                    float pulse = 1f + Mathf.Sin(Time.time * 2.1f + i * 0.9f) * 0.06f;
                    float targetScale = Mathf.Lerp(0.45f, 1.05f, growth) * pulse;
                    col.localScale = Vector3.one * targetScale;
                }
            }
        }

        public override void OnUpgradePurchased(UpgradeBranchId id, int newLevel)
        {
        }
    }
}
