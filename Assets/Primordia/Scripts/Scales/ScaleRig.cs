using System;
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
        [Serializable]
        public struct OrientedBoxObstacle
        {
            public Vector2 centerXZ;
            public Vector2 axisXZ;
            public float halfLength;
            public float halfWidth;
        }

        [SerializeField] private ScaleConfig scaleConfig;
        [SerializeField] private List<Vector3> obstacles = new List<Vector3>();
        [SerializeField] private List<OrientedBoxObstacle> obbObstacles = new List<OrientedBoxObstacle>();

        public ScaleConfig Config => scaleConfig;
        public IReadOnlyList<Vector3> Obstacles => obstacles;
        public IReadOnlyList<OrientedBoxObstacle> ObbObstacles => obbObstacles;

        public void SetConfig(
            ScaleConfig cfg,
            List<Vector3> softObstacles = null,
            List<OrientedBoxObstacle> orientedBoxObstacles = null)
        {
            scaleConfig = cfg;
            obstacles.Clear();
            if (softObstacles != null)
                obstacles.AddRange(softObstacles);
            obbObstacles.Clear();
            if (orientedBoxObstacles != null)
                obbObstacles.AddRange(orientedBoxObstacles);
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
