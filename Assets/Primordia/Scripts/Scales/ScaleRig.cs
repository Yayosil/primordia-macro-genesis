using UnityEngine;
using Primordia.Economy;

namespace Primordia.Scales
{
    /// <summary>
    /// Clase base para cada diorama normalizado (1 a 100 unidades de Unity) dentro del patron Scale-Space Swapping.
    /// </summary>
    public abstract class ScaleRig : MonoBehaviour
    {
        [SerializeField] private ScaleConfig scaleConfig;
        [SerializeField] private Collider pulseSurfaceCollider;

        public ScaleConfig Config => scaleConfig;
        public Collider PulseSurfaceCollider => pulseSurfaceCollider;

        public void SetConfig(ScaleConfig cfg, Collider surfaceCollider)
        {
            scaleConfig = cfg;
            pulseSurfaceCollider = surfaceCollider;
        }

        public virtual void OnScaleActivated()
        {
            gameObject.SetActive(true);
            transform.localScale = Vector3.one;
        }

        public virtual void OnScaleDeactivated()
        {
            gameObject.SetActive(false);
        }

        public virtual void SetTransitionScale(float uniformScale)
        {
            transform.localScale = Vector3.one * Mathf.Max(0.005f, uniformScale);
        }

        public abstract void ReceiveChemicalPulse(Vector3 worldHitPoint);
        public abstract void OnMutationUpgraded(MutationId id, int newLevel);
    }
}
