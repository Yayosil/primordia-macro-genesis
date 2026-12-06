using System;
using UnityEngine;

namespace Primordia.Economy
{
    public enum MutationId
    {
        MitosisExtremofila = 0,
        FlagelosPropulsores = 1,
        EnzimasPurificadoras = 2,
        SimbiosisBioluminiscente = 3
    }

    /// <summary>
    /// Configuracion ScriptableObject para cada mutacion biologica y su curva exponencial de costo/efecto.
    /// </summary>
    [CreateAssetMenu(menuName = "Primordia/Mutation Definition", fileName = "Mutation_New")]
    public class MutationDefinition : ScriptableObject
    {
        public MutationId id;
        public string displayName;
        [TextArea(2, 3)]
        public string description;
        public string impactTag;

        [Header("Curva Exponencial (double)")]
        public double baseCost = 15.0;
        public double costGrowth = 1.40;
        public double baseProductionPerSec = 2.0;
        public double synergyBonusPerLevel = 0.10;
        public int visualSaturationLevel = 8;

        public double GetCost(int currentLevel)
        {
            return Math.Ceiling(baseCost * Math.Pow(costGrowth, Math.Max(0, currentLevel)));
        }

        public double GetContributionPerSec(int level)
        {
            if (level <= 0) return 0.0;
            return baseProductionPerSec * level * Math.Pow(1.08, Mathf.Max(0, level - 1));
        }

        public float GetNormalizedVisualFactor(int level)
        {
            return Mathf.Clamp01(level / (float)Mathf.Max(1, visualSaturationLevel));
        }
    }
}
