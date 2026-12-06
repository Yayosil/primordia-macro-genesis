using System;
using UnityEngine;

namespace Primordia.Economy
{
    public enum UpgradeBranchId
    {
        Motility = 0,
        Chemotaxis = 1,
        Metabolism = 2,
        Resistance = 3,
        Fecundity = 4,
        SymbioticColony = 5
    }

    /// <summary>
    /// Configuracion ScriptableObject para cada una de las 6 ramas de mejora de recoleccion activa.
    /// Curva exponencial acotada por escala (ritmo objetivo 45-60 min).
    /// </summary>
    [CreateAssetMenu(menuName = "Primordia/Upgrade Branch Definition", fileName = "Upgrade_New")]
    public class UpgradeBranchDefinition : ScriptableObject
    {
        public UpgradeBranchId id;
        public string displayName;
        [TextArea(2, 3)]
        public string description;

        [Header("Progresion Calibrada")]
        public int maxLevel = 14;
        public double scale1BaseCost = 18.0;
        public double scale2BaseCost = 450.0;
        public double costGrowth = 1.58;

        public double GetCost(int scaleIndex, int currentLevel)
        {
            double baseCost = scaleIndex >= 2 ? scale2BaseCost : scale1BaseCost;
            return Math.Ceiling(baseCost * Math.Pow(costGrowth, Math.Max(0, currentLevel)));
        }
    }
}
