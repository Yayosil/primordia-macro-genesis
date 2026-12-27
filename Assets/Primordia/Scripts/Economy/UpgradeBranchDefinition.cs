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

        public static EvolutionBranch GetEvolutionPathway(UpgradeBranchId id)
        {
            return id switch
            {
                UpgradeBranchId.Fecundity => EvolutionBranch.Symbiotic,
                UpgradeBranchId.SymbioticColony => EvolutionBranch.Symbiotic,
                UpgradeBranchId.Motility => EvolutionBranch.Seismic,
                UpgradeBranchId.Metabolism => EvolutionBranch.Seismic,
                UpgradeBranchId.Resistance => EvolutionBranch.TechRadioactive,
                UpgradeBranchId.Chemotaxis => EvolutionBranch.TechRadioactive,
                _ => EvolutionBranch.Symbiotic
            };
        }

        public static string GetEvolutionPathwayHex(UpgradeBranchId id)
        {
            return GetEvolutionPathway(id) switch
            {
                EvolutionBranch.Symbiotic => "#1FE0D4",
                EvolutionBranch.Seismic => "#D9534F",
                EvolutionBranch.TechRadioactive => "#6BFF38",
                _ => "#1FE0D4"
            };
        }

        public static string GetBranchLocalizationKey(UpgradeBranchId id)
        {
            return id switch
            {
                UpgradeBranchId.Motility => "motility",
                UpgradeBranchId.Chemotaxis => "chemotaxis",
                UpgradeBranchId.Metabolism => "metabolism",
                UpgradeBranchId.Resistance => "resistance",
                UpgradeBranchId.Fecundity => "fecundity",
                UpgradeBranchId.SymbioticColony => "symbiotic",
                _ => "motility"
            };
        }

        public string GetDisplayName(int scaleIndex)
        {
            string key = $"branch.{GetBranchLocalizationKey(id)}.name";
            if (scaleIndex >= 3)
            {
                string e3Key = key + "_e3";
                if (Primordia.Core.LocalizationManager.HasKey(e3Key))
                    return Primordia.Core.LocalizationManager.Get(e3Key);
            }
            string fallback = scaleIndex >= 3 && !string.IsNullOrEmpty(scale3Name)
                ? scale3Name
                : (scaleIndex >= 2 && !string.IsNullOrEmpty(scale2Name) ? scale2Name : scale1Name);
            return Primordia.Core.LocalizationManager.GetOrFallback(key, fallback);
        }

        public string GetDescription(int scaleIndex)
        {
            string key = $"branch.{GetBranchLocalizationKey(id)}.desc";
            if (scaleIndex >= 3)
            {
                string e3Key = key + "_e3";
                if (Primordia.Core.LocalizationManager.HasKey(e3Key))
                    return Primordia.Core.LocalizationManager.Get(e3Key);
            }
            string fallback = scaleIndex >= 3 && !string.IsNullOrEmpty(scale3Description)
                ? scale3Description
                : (scaleIndex >= 2 && !string.IsNullOrEmpty(scale2Description) ? scale2Description : scale1Description);
            return Primordia.Core.LocalizationManager.GetOrFallback(key, fallback);
        }

        public Color GetAccentColor(int scaleIndex)
        {
            return EconomyManager.GetBranchAccentColor(GetEvolutionPathway(id));
        }

        public double GetCost(int scaleIndex, int currentLevel)
        {
            double baseCost = scaleIndex >= 3 ? scale3BaseCost : (scaleIndex >= 2 ? scale2BaseCost : scale1BaseCost);
            return Math.Ceiling(baseCost * Math.Pow(costGrowth, Math.Max(0, currentLevel)));
        }
    }
}
