using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace Primordia.Economy
{
    /// <summary>
    /// Economia incremental basada en double calibrada para ~45-60 minutos por escala:
    /// - Sin produccion pasiva descontrolada; toda Biomasa proviene de recoleccion fisica (jugador + aliados)
    /// - Tasa real medida en ventana movil de 5 segundos
    /// - Requisito de Maestria total (6/6 ramas al maximo) + Biomasa de Ascension para evolucionar
    /// </summary>
    [DefaultExecutionOrder(-80)]
    public class EconomyManager : MonoBehaviour
    {
        public static EconomyManager Instance { get; private set; }

        public const int TotalBranches = 6;
        private const float RateWindowSeconds = 5.0f;
        private const float FlowWindowSeconds = 2.8f;
        private const float MaxFlowMultiplier = 2.5f;

        [SerializeField] private List<UpgradeBranchDefinition> branches = new List<UpgradeBranchDefinition>();

        private readonly int[] _scale1Levels = new int[TotalBranches];
        private readonly int[] _scale2Levels = new int[TotalBranches];
        private readonly Queue<(float time, double amount)> _recentCollections = new Queue<(float, double)>();
        private double _windowSum;
        private float _flowCharge;
        private float _flowWindowRemaining;

        private int _scale1HighestMilestone;
        private int _scale2HighestMilestone;

        public double Biomass { get; private set; }
        public double TotalBiomass { get; private set; }
        public int CurrentScaleIndex { get; private set; } = 1;
        public double BaseNodeYield { get; private set; } = 1.0;
        public double AscensionBiomassRequired { get; private set; } = 250000.0;
        public float TotalPlayTimeSeconds { get; private set; }

        public IReadOnlyList<UpgradeBranchDefinition> Branches => branches;

        public double RecentBiomassPerSecond
        {
            get
            {
                PruneRateWindow();
                return _windowSum / RateWindowSeconds;
            }
        }

        public float MetabolicFlowCharge => _flowCharge;
        public float MetabolicFlowMultiplier => Mathf.Lerp(1.0f, MaxFlowMultiplier, _flowCharge);
        public float FlowWindowNormalized => Mathf.Clamp01(_flowWindowRemaining / FlowWindowSeconds);
        public bool IsHighFlow => MetabolicFlowMultiplier >= 2.0f;

        // Niveles por rama en la escala actual
        public int MotilityLevel => GetLevel(UpgradeBranchId.Motility);
        public int ChemotaxisLevel => GetLevel(UpgradeBranchId.Chemotaxis);
        public int MetabolismLevel => GetLevel(UpgradeBranchId.Metabolism);
        public int ResistanceLevel => GetLevel(UpgradeBranchId.Resistance);
        public int FecundityLevel => GetLevel(UpgradeBranchId.Fecundity);
        public int SymbioticColonyLevel => GetLevel(UpgradeBranchId.SymbioticColony);

        // Parametros fisicos reales aplicados al jugador y al escenario (Escala 2 recalibrada para ~45-60 min)
        public float MoveSpeed => CurrentScaleIndex >= 2
            ? 7.8f + MotilityLevel * 0.78f
            : 6.0f + MotilityLevel * 0.58f;

        public float AbsorptionRadius
        {
            get
            {
                float baseRadius = CurrentScaleIndex >= 2
                    ? 3.1f + ChemotaxisLevel * 0.44f
                    : 2.4f + ChemotaxisLevel * 0.34f;
                if (HasMilestoneFlowVortex && IsHighFlow)
                    baseRadius *= 1.20f;
                return baseRadius;
            }
        }

        public float MagnetPullSpeed => 8.5f + ChemotaxisLevel * 0.90f;

        public double NodeYieldMultiplier => 1.0 + MetabolismLevel * 0.42 + MetabolismLevel * MetabolismLevel * 0.04;

        public float ToxicSpeedMultiplier => Mathf.Lerp(0.38f, 1.0f, ResistanceLevel / 14f);

        public float Tier3ChannelDelay => Mathf.Lerp(1.5f, 0.0f, ResistanceLevel / 12f);

        public float ResistanceFactor => Mathf.Clamp01(ResistanceLevel / 14f);

        public int MaxActiveNodes => 64 + FecundityLevel * 8;

        public float NodeRespawnInterval => Mathf.Lerp(0.90f, 0.22f, FecundityLevel / 14f);

        public float HighTierBonusProbability => Mathf.Clamp01(FecundityLevel / 14f) * 0.28f;

        public int SymbioticAllyCount => SymbioticColonyLevel;

        public int MasteredBranchCount
        {
            get
            {
                int mastered = 0;
                for (int i = 0; i < branches.Count; i++)
                {
                    UpgradeBranchDefinition def = branches[i];
                    if (def == null) continue;
                    if (GetLevel(def.id) >= def.maxLevel)
                        mastered++;
                }
                return mastered;
            }
        }

        public int TotalMaxLevelsInScale
        {
            get
            {
                int sum = 0;
                for (int i = 0; i < branches.Count; i++)
                {
                    if (branches[i] != null)
                        sum += branches[i].maxLevel;
                }
                return sum > 0 ? sum : TotalBranches * 14;
            }
        }

        public int TotalPurchasedLevelsInScale
        {
            get
            {
                int sum = 0;
                for (int i = 0; i < branches.Count; i++)
                {
                    if (branches[i] != null)
                        sum += GetLevel(branches[i].id);
                }
                return sum;
            }
        }

        public float MasteryProgressNormalized => Mathf.Clamp01(TotalPurchasedLevelsInScale / (float)Mathf.Max(1, TotalMaxLevelsInScale));

        // 4 Hitos Evolutivos Pasivos por escala (25% / 50% / 75% / 100%)
        public bool HasMilestoneOsmosis => MasteryProgressNormalized >= 0.25f;
        public bool HasMilestoneChainCatalysis => MasteryProgressNormalized >= 0.50f;
        public bool HasMilestoneFlowVortex => MasteryProgressNormalized >= 0.75f;
        public bool HasMilestonePrimordialResonance => MasteryProgressNormalized >= 1.0f || AllBranchesMastered;
        public float AbilityCooldownMultiplier => HasMilestoneOsmosis ? 0.75f : 1.0f;
        public double SymbioticAllyEfficiencyMultiplier => HasMilestonePrimordialResonance ? 2.0 : 1.0;

        public bool AllBranchesMastered => MasteredBranchCount >= TotalBranches;

        public bool CanExpandScale => CurrentScaleIndex == 1 && AllBranchesMastered && Biomass >= AscensionBiomassRequired;

        public event Action EconomyUpdated;
        public event Action<UpgradeBranchId, int> UpgradePurchased;
        public event Action<double, Vector3, int, bool> ResourceCollected;
        public event Action<int, string, string> MilestoneUnlocked;

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        public void SetDefinitions(List<UpgradeBranchDefinition> defs)
        {
            branches = defs ?? new List<UpgradeBranchDefinition>();
            EconomyUpdated?.Invoke();
        }

        public void ConfigureForScale(int scaleIndex, ScaleConfig cfg)
        {
            CurrentScaleIndex = Mathf.Clamp(scaleIndex, 1, 2);
            if (cfg != null)
            {
                BaseNodeYield = Math.Max(1.0, cfg.baseNodeYield);
                AscensionBiomassRequired = Math.Max(100.0, cfg.ascensionBiomassRequired);
            }
            _recentCollections.Clear();
            _windowSum = 0.0;
            _flowCharge = 0f;
            _flowWindowRemaining = 0f;
            SyncHighestMilestoneSilent(CurrentScaleIndex);
            EconomyUpdated?.Invoke();
        }

        public void TickPlayTime(float dt)
        {
            if (dt <= 0f) return;
            TotalPlayTimeSeconds += dt;
            PruneRateWindow();

            if (_flowWindowRemaining > 0f)
            {
                _flowWindowRemaining = Mathf.Max(0f, _flowWindowRemaining - dt);
            }
            else if (_flowCharge > 0f)
            {
                _flowCharge = Mathf.Max(0f, _flowCharge - dt * 0.22f);
            }
        }

        public double CollectResource(int tier, Vector3 worldPos, bool collectedByPlayer)
        {
            double tierMult = tier switch
            {
                3 => 8.5,
                2 => 3.0,
                _ => 1.0
            };

            if (collectedByPlayer)
            {
                _flowWindowRemaining = FlowWindowSeconds;
                float gainCharge = tier >= 3 ? 0.11f : (tier == 2 ? 0.065f : 0.045f);
                _flowCharge = Mathf.Clamp01(_flowCharge + gainCharge);
            }

            double flowMult = MetabolicFlowMultiplier;
            double allyMult = collectedByPlayer ? 1.0 : (0.65 * SymbioticAllyEfficiencyMultiplier);
            double amount = BaseNodeYield * tierMult * NodeYieldMultiplier * allyMult * flowMult;

            Biomass += amount;
            TotalBiomass += amount;

            float now = Time.unscaledTime;
            _recentCollections.Enqueue((now, amount));
            _windowSum += amount;
            PruneRateWindow();

            ResourceCollected?.Invoke(amount, worldPos, tier, collectedByPlayer);
            EconomyUpdated?.Invoke();
            return amount;
        }

        public int GetLevel(UpgradeBranchId id) => GetLevelForScale(CurrentScaleIndex, id);

        public int GetLevelForScale(int scaleIndex, UpgradeBranchId id)
        {
            int idx = (int)id;
            if (idx < 0 || idx >= TotalBranches) return 0;
            return scaleIndex >= 2 ? _scale2Levels[idx] : _scale1Levels[idx];
        }

        public int GetMaxLevel(UpgradeBranchId id)
        {
            UpgradeBranchDefinition def = FindDefinition(id);
            return def != null ? def.maxLevel : 14;
        }

        public bool IsMaxed(UpgradeBranchId id) => GetLevel(id) >= GetMaxLevel(id);

        public double GetCost(UpgradeBranchDefinition def)
        {
            if (def == null) return 0.0;
            return def.GetCost(CurrentScaleIndex, GetLevel(def.id));
        }

        public bool CanAfford(UpgradeBranchDefinition def)
        {
            if (def == null) return false;
            if (GetLevel(def.id) >= def.maxLevel) return false;
            return Biomass >= GetCost(def);
        }

        public bool TryBuyUpgrade(UpgradeBranchId id)
        {
            UpgradeBranchDefinition def = FindDefinition(id);
            if (def == null) return false;

            int cur = GetLevel(id);
            if (cur >= def.maxLevel) return false;

            double cost = GetCost(def);
            if (Biomass < cost) return false;

            Biomass -= cost;
            int next = cur + 1;
            int idx = (int)id;
            if (CurrentScaleIndex >= 2)
                _scale2Levels[idx] = next;
            else
                _scale1Levels[idx] = next;

            UpgradePurchased?.Invoke(id, next);
            CheckMilestoneUnlock();
            EconomyUpdated?.Invoke();
            return true;
        }

        private int ComputeMilestoneTier()
        {
            float p = MasteryProgressNormalized;
            if (p >= 1.0f || AllBranchesMastered) return 4;
            if (p >= 0.75f) return 3;
            if (p >= 0.50f) return 2;
            if (p >= 0.25f) return 1;
            return 0;
        }

        private void SyncHighestMilestoneSilent(int scaleIdx)
        {
            int tier = ComputeMilestoneTierForScale(scaleIdx);
            if (scaleIdx >= 2)
                _scale2HighestMilestone = Mathf.Max(_scale2HighestMilestone, tier);
            else
                _scale1HighestMilestone = Mathf.Max(_scale1HighestMilestone, tier);
        }

        private int ComputeMilestoneTierForScale(int scaleIdx)
        {
            int maxSum = TotalMaxLevelsInScale;
            int sum = 0;
            for (int i = 0; i < branches.Count; i++)
            {
                if (branches[i] != null)
                    sum += GetLevelForScale(scaleIdx, branches[i].id);
            }
            float p = Mathf.Clamp01(sum / (float)Mathf.Max(1, maxSum));
            if (p >= 1.0f) return 4;
            if (p >= 0.75f) return 3;
            if (p >= 0.50f) return 2;
            if (p >= 0.25f) return 1;
            return 0;
        }

        private void CheckMilestoneUnlock()
        {
            int tier = ComputeMilestoneTier();
            int prev = CurrentScaleIndex >= 2 ? _scale2HighestMilestone : _scale1HighestMilestone;
            if (tier <= prev) return;

            if (CurrentScaleIndex >= 2)
                _scale2HighestMilestone = tier;
            else
                _scale1HighestMilestone = tier;

            for (int m = prev + 1; m <= tier; m++)
            {
                (string title, string desc) = GetMilestoneInfo(m);
                MilestoneUnlocked?.Invoke(m, title, desc);
            }
        }

        public static (string title, string desc) GetMilestoneInfo(int milestoneIdx)
        {
            return milestoneIdx switch
            {
                1 => ("ÓSMOSIS ACELERADA", "-25% enfriamiento en Impulso [Shift] y Pulso [Espacio]."),
                2 => ("CATÁLISIS EN CADENA", "Absorber un Catalizador Tier 3 libera una onda de atracción extra."),
                3 => ("VÓRTICE DE FLUJO", "Mantener Flujo x2.0+ expande tu Radio de Absorción en +20%."),
                4 => ("RESONANCIA PRIMORDIAL", "Duplica la eficiencia colonial y activa el aura de Ascensión."),
                _ => (string.Empty, string.Empty)
            };
        }

        public bool ConsumeAscensionCost()
        {
            if (!CanExpandScale) return false;
            Biomass = Math.Max(0.0, Biomass - AscensionBiomassRequired);
            EconomyUpdated?.Invoke();
            return true;
        }

        public void GrantDebugBiomass()
        {
            double minUseful = AscensionBiomassRequired * 0.25;
            double cheapest = double.MaxValue;
            for (int i = 0; i < branches.Count; i++)
            {
                UpgradeBranchDefinition d = branches[i];
                if (d == null || GetLevel(d.id) >= d.maxLevel) continue;
                cheapest = Math.Min(cheapest, GetCost(d));
            }
            if (cheapest == double.MaxValue) cheapest = minUseful;
            double grant = Math.Max(500.0, Math.Max(cheapest * 2.5, minUseful));
            Biomass += grant;
            TotalBiomass += grant;
            EconomyUpdated?.Invoke();
        }

        public string GetUpgradeEffectSummary(UpgradeBranchId id)
        {
            int cur = GetLevel(id);
            int max = GetMaxLevel(id);
            bool atMax = cur >= max;

            switch (id)
            {
                case UpgradeBranchId.Motility:
                    float spCur = MoveSpeed;
                    float spNext = CurrentScaleIndex >= 2 ? 7.8f + (cur + 1) * 0.78f : 6.0f + (cur + 1) * 0.58f;
                    return atMax ? $"Velocidad: {spCur:0.1} m/s (MAX)" : $"Velocidad: {spCur:0.1} → {spNext:0.1} m/s";

                case UpgradeBranchId.Chemotaxis:
                    float rCur = AbsorptionRadius;
                    float rNextBase = CurrentScaleIndex >= 2 ? 3.1f + (cur + 1) * 0.44f : 2.4f + (cur + 1) * 0.34f;
                    float rNext = (HasMilestoneFlowVortex && IsHighFlow) ? rNextBase * 1.20f : rNextBase;
                    return atMax ? $"Radio imán: {rCur:0.1} m (MAX)" : $"Radio imán: {rCur:0.1} → {rNext:0.1} m";

                case UpgradeBranchId.Metabolism:
                    double mCur = NodeYieldMultiplier;
                    double mNext = 1.0 + (cur + 1) * 0.42 + (cur + 1) * (cur + 1) * 0.04;
                    return atMax ? $"Rendimiento: {mCur:0.1}x (MAX)" : string.Format(CultureInfo.InvariantCulture, "Rendimiento: {0:0.1}x → {1:0.1}x", mCur, mNext);

                case UpgradeBranchId.Resistance:
                    int pctCur = Mathf.RoundToInt((cur / 14f) * 100f);
                    int pctNext = Mathf.RoundToInt(((cur + 1) / 14f) * 100f);
                    string rLbl = CurrentScaleIndex >= 2 ? "Anticorrosión" : "Resistencia tóxica";
                    return atMax ? $"{rLbl}: {pctCur}% (MAX)" : $"{rLbl}: {pctCur}% → {pctNext}%";

                case UpgradeBranchId.Fecundity:
                    int nCur = MaxActiveNodes;
                    int nNext = 64 + (cur + 1) * 8;
                    string fLbl = CurrentScaleIndex >= 2 ? "Floración algal" : "Densidad sustrato";
                    return atMax ? $"{fLbl}: {nCur} (MAX)" : $"{fLbl}: {nCur} → {nNext}";

                case UpgradeBranchId.SymbioticColony:
                    string sLbl = CurrentScaleIndex >= 2 ? "Enjambre colonial" : "Colonia simbiótica";
                    return atMax ? $"{sLbl}: {cur} (MAX)" : $"{sLbl}: {cur} → {cur + 1}";

                default:
                    return string.Empty;
            }
        }

        public UpgradeBranchDefinition FindDefinition(UpgradeBranchId id)
        {
            for (int i = 0; i < branches.Count; i++)
            {
                if (branches[i] != null && branches[i].id == id)
                    return branches[i];
            }
            return null;
        }

        public float GetAscensionProgressNormalized()
        {
            if (AscensionBiomassRequired <= 0.0) return 1f;
            float bioRatio = Mathf.Clamp01((float)(Biomass / AscensionBiomassRequired));
            float masteryRatio = MasteredBranchCount / (float)TotalBranches;
            return masteryRatio * 0.5f + bioRatio * 0.5f;
        }

        public void ExportSaveLevels(out int[] s1, out int[] s2)
        {
            s1 = new int[TotalBranches];
            s2 = new int[TotalBranches];
            Array.Copy(_scale1Levels, s1, TotalBranches);
            Array.Copy(_scale2Levels, s2, TotalBranches);
        }

        public void ApplyLoadedState(double biomass, double totalBiomass, float playTimeSeconds, int[] s1, int[] s2)
        {
            Biomass = Math.Max(0.0, biomass);
            TotalBiomass = Math.Max(Biomass, totalBiomass);
            TotalPlayTimeSeconds = Mathf.Max(0f, playTimeSeconds);

            if (s1 != null)
            {
                for (int i = 0; i < Math.Min(s1.Length, TotalBranches); i++)
                    _scale1Levels[i] = Mathf.Clamp(s1[i], 0, 14);
            }
            if (s2 != null)
            {
                for (int i = 0; i < Math.Min(s2.Length, TotalBranches); i++)
                    _scale2Levels[i] = Mathf.Clamp(s2[i], 0, 14);
            }

            _recentCollections.Clear();
            _windowSum = 0.0;
            _scale1HighestMilestone = ComputeMilestoneTierForScale(1);
            _scale2HighestMilestone = ComputeMilestoneTierForScale(2);
            EconomyUpdated?.Invoke();
        }

        public void ResetRun()
        {
            Biomass = 0.0;
            TotalBiomass = 0.0;
            TotalPlayTimeSeconds = 0f;
            CurrentScaleIndex = 1;
            _flowCharge = 0f;
            _flowWindowRemaining = 0f;
            _scale1HighestMilestone = 0;
            _scale2HighestMilestone = 0;
            Array.Clear(_scale1Levels, 0, TotalBranches);
            Array.Clear(_scale2Levels, 0, TotalBranches);
            _recentCollections.Clear();
            _windowSum = 0.0;
            EconomyUpdated?.Invoke();
        }

        private void PruneRateWindow()
        {
            float cutoff = Time.unscaledTime - RateWindowSeconds;
            while (_recentCollections.Count > 0 && _recentCollections.Peek().time < cutoff)
            {
                var item = _recentCollections.Dequeue();
                _windowSum = Math.Max(0.0, _windowSum - item.amount);
            }
        }
    }
}
