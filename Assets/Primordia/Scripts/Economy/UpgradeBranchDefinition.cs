using System;
using UnityEngine;
using Primordia.Core;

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
    /// Posee identidad unica (nombre, descripcion y color de acento) para Escala 1 y Escala 2.
    /// </summary>
    [CreateAssetMenu(menuName = "Primordia/Upgrade Branch Definition", fileName = "Upgrade_New")]
    public class UpgradeBranchDefinition : ScriptableObject
    {
        public UpgradeBranchId id;

        [Header("Identidad Escala 1 (Celular)")]
        public string scale1Name;
        [TextArea(2, 3)]
        public string scale1Description;
        public string scale1AccentHex = "#19F5D8";

        [Header("Identidad Escala 2 (Multicelular / Colonial)")]
        public string scale2Name;
        [TextArea(2, 3)]
        public string scale2Description;
        public string scale2AccentHex = "#56FF9F";

        [Header("Identidad Escala 3 (Micorrizica / Terrestre PBR)")]
        public string scale3Name;
        [TextArea(2, 3)]
        public string scale3Description;
        public string scale3AccentHex = "#34F5B2";

        [Header("Progresion Calibrada")]
        public int maxLevel = 5;
        public double scale1BaseCost = 18.0;
        public double scale2BaseCost = 450.0;
        public double scale3BaseCost = 1400.0;
        public double costGrowth = 1.58;

        public string GetDisplayName(int scaleIndex)
        {
            if (scaleIndex >= 3 && !string.IsNullOrEmpty(scale3Name))
                return scale3Name;
            if (scaleIndex >= 2 && !string.IsNullOrEmpty(scale2Name))
                return scale2Name;
            return scale1Name;
        }

        public string GetDescription(int scaleIndex)
        {
            if (scaleIndex >= 3 && !string.IsNullOrEmpty(scale3Description))
                return scale3Description;
            if (scaleIndex >= 2 && !string.IsNullOrEmpty(scale2Description))
                return scale2Description;
            return scale1Description;
        }

        public Color GetAccentColor(int scaleIndex)
        {
            string hex = (scaleIndex >= 3 && !string.IsNullOrEmpty(scale3AccentHex))
                ? scale3AccentHex
                : ((scaleIndex >= 2 && !string.IsNullOrEmpty(scale2AccentHex)) ? scale2AccentHex : scale1AccentHex);
            return PrimordiaPalette.Hex(hex);
        }

        public double GetCost(int scaleIndex, int currentLevel)
        {
            double baseCost = scaleIndex >= 3 ? scale3BaseCost : (scaleIndex >= 2 ? scale2BaseCost : scale1BaseCost);
            return Math.Ceiling(baseCost * Math.Pow(costGrowth, Math.Max(0, currentLevel)));
        }
    }
}
