using System.Collections.Generic;
using UnityEngine;
using Primordia.Economy;

namespace Primordia.Scales
{
    /// <summary>
    /// Clase base para cada arena/diorama normalizado dentro del patron Scale-Space Swapping.
    /// </summary>
    public abstract class ScaleRig : MonoBehaviour
    {
        [SerializeField] private ScaleConfig scaleConfig;
        [SerializeField] private List<Vector3> obstacles = new List<Vector3>();

        public ScaleConfig Config => scaleConfig;
        public IReadOnlyList<Vector3> Obstacles => obstacles;

        public void SetConfig(ScaleConfig cfg, List<Vector3> softObstacles = null)
        {
            scaleConfig = cfg;
            obstacles.Clear();
            if (softObstacles != null)
                obstacles.AddRange(softObstacles);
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

        public abstract void OnUpgradePurchased(UpgradeBranchId id, int newLevel);
    }
}
