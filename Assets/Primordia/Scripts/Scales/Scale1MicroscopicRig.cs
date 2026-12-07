using UnityEngine;
using Primordia.Economy;

namespace Primordia.Scales
{
    /// <summary>
    /// Escala 1 - Arena Microscopica Organica (radio navegable 26u):
    /// - Medio gelatinoso translucido con causticas y transiciones FBM (sin anillos radar duros)
    /// - Capa de paralaje sumergida (Y = -2.5..-6.0) con fibras organicas y particulas en suspension
    /// - Gotas adheridas al cristal biselado de la placa de Petri
    /// </summary>
    public class Scale1MicroscopicRig : ScaleRig
    {
        [SerializeField] private MeshRenderer arenaFloorRenderer;
        [SerializeField] private MeshRenderer dropletMeniscusRenderer;
        [SerializeField] private Transform parallaxLayerRoot;
        [SerializeField] private ParticleSystem amberToxinParticles;
        [SerializeField] private ParticleSystem bioMoteParticles;

        private MaterialPropertyBlock _floorMpb;
        private MaterialPropertyBlock _meniscusMpb;

        public void BindRuntimeAssets(
            MeshRenderer floorMr,
            MeshRenderer meniscusMr,
            Transform parallaxRoot,
            ParticleSystem toxinPs,
            ParticleSystem bioPs)
        {
            arenaFloorRenderer = floorMr;
            dropletMeniscusRenderer = meniscusMr;
            parallaxLayerRoot = parallaxRoot;
            amberToxinParticles = toxinPs;
            bioMoteParticles = bioPs;
        }

        private void Awake()
        {
            _floorMpb = new MaterialPropertyBlock();
            _meniscusMpb = new MaterialPropertyBlock();
        }

        private void Update()
        {
            if (!gameObject.activeInHierarchy) return;

            EconomyManager eco = EconomyManager.Instance;
            float resist = eco != null ? eco.ResistanceFactor : 0f;
            float metab = eco != null ? Mathf.Clamp01(eco.MetabolismLevel / 14f) : 0f;

            if (arenaFloorRenderer != null && _floorMpb != null)
            {
                _floorMpb.SetFloat("_ResistanceFactor", resist);
                arenaFloorRenderer.SetPropertyBlock(_floorMpb);
            }

            if (dropletMeniscusRenderer != null && _meniscusMpb != null)
            {
                _meniscusMpb.SetFloat("_Purity", Mathf.Clamp01(0.25f + resist * 0.65f));
                _meniscusMpb.SetFloat("_Symbiosis", 0.25f + metab * 0.45f);
                dropletMeniscusRenderer.SetPropertyBlock(_meniscusMpb);
            }

            if (parallaxLayerRoot != null)
            {
                parallaxLayerRoot.Rotate(Vector3.up, Time.deltaTime * 0.65f, Space.World);
            }

            if (amberToxinParticles != null)
            {
                var em = amberToxinParticles.emission;
                em.rateOverTime = Mathf.Lerp(26f, 6f, resist);
            }

            if (bioMoteParticles != null)
            {
                var em = bioMoteParticles.emission;
                em.rateOverTime = Mathf.Lerp(10f, 22f, metab);
            }
        }

        public override void OnUpgradePurchased(UpgradeBranchId id, int newLevel)
        {
        }
    }
}
