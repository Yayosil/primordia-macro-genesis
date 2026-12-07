using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using Primordia.Core;

namespace Primordia.Economy
{
    public enum OverflowBonusId
    {
        MetabolicOverdrive = 0,
        CellularAgility = 1,
        ChemotacticResonance = 2
    }

    public sealed class LevelUpOffer
    {
        public bool IsOverflow;
        public UpgradeBranchDefinition Branch;
        public OverflowBonusId OverflowId;
        public string Title;
        public string Description;
        public string LevelTag;
        public string EffectSummary;
        public Color AccentColor;
    }

    /// <summary>
    /// Economia incremental estilo Vampire Survivors calibrada para ~50-60 minutos por Era:
    /// - Toda Biomasa recolectada actua directamente como XP de Era (sin produccion pasiva descontrolada)
    /// - Subir de nivel otorga +1 Punto de Habilidad acumulado en cola secuencial (sin auto-gasto ni tope rigido visible)
    /// - Al alcanzar el umbral evolutivo de Era I (Nvl 45 interno) se habilita la Ascension a Era II sin spoiler previo
    /// </summary>
    [DefaultExecutionOrder(-80)]
    public class EconomyManager : MonoBehaviour
    {
        public static EconomyManager Instance { get; private set; }

        public const int TotalBranches = 6;
        public const int TotalOverflowBonuses = 3;
        public const int MaxAbilityLevel = 10;
        public const int AscensionTargetLevel = 45;
        private const float RateWindowSeconds = 5.0f;
        private const float FlowWindowSeconds = 2.8f;
        private const float MaxFlowMultiplier = 2.5f;

        [SerializeField] private List<UpgradeBranchDefinition> branches = new List<UpgradeBranchDefinition>();

        private readonly int[] _scale1Levels = new int[TotalBranches];
        private readonly int[] _scale2Levels = new int[TotalBranches];
        private readonly int[] _scale1Overflow = new int[TotalOverflowBonuses];
        private readonly int[] _scale2Overflow = new int[TotalOverflowBonuses];
        private readonly Queue<(float time, double amount)> _recentCollections = new Queue<(float, double)>();
        private double _windowSum;
        private float _flowCharge;
        private float _flowWindowRemaining;

        private int _scale1EraLevel = 1;
        private int _scale2EraLevel = 1;
        private double _scale1LevelXp;
        private double _scale2LevelXp;
        private int _scale1SkillPoints;
        private int _scale2SkillPoints;

        private int _scale1HighestMilestone;
        private int _scale2HighestMilestone;
        private int _scale1HighestTaxon;
        private int _scale2HighestTaxon;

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
        public int CollectComboStep { get; private set; }

        // Habilidades activas mejorables (independientes de Maestria 6/6)
        public int DashAbilityLevel { get; private set; } = 1;
        public int VortexAbilityLevel { get; private set; } = 1;

        public float DashLevelT => (Mathf.Clamp(DashAbilityLevel, 1, MaxAbilityLevel) - 1) / (float)(MaxAbilityLevel - 1);
        public float DashBaseCooldown => Mathf.Lerp(6.0f, 2.3f, DashLevelT);
        public float DashDuration => Mathf.Lerp(0.24f, 0.56f, DashLevelT) * (HasMilestoneOsmosis ? 1.15f : 1.0f);
        public float DashSpeedMultiplier => Mathf.Lerp(1.85f, 3.60f, DashLevelT) * (HasMilestoneOsmosis ? 1.12f : 1.0f);
        public float DashSlipstreamDuration => Mathf.Lerp(0.35f, 1.05f, DashLevelT);

        public float VortexLevelT => (Mathf.Clamp(VortexAbilityLevel, 1, MaxAbilityLevel) - 1) / (float)(MaxAbilityLevel - 1);
        public float VortexBaseCooldown => Mathf.Lerp(11.0f, 4.2f, VortexLevelT);
        public float VortexRadius => Mathf.Lerp(5.5f, 18.0f, VortexLevelT);
        public float VortexPullPower => Mathf.Lerp(0.85f, 2.15f, VortexLevelT);
        public int VortexSpiralArms => Mathf.RoundToInt(Mathf.Lerp(3f, 7f, VortexLevelT));

        public double GetDashUpgradeCost() => DashAbilityLevel >= MaxAbilityLevel ? 0.0 : 1.0;
        public double GetVortexUpgradeCost() => VortexAbilityLevel >= MaxAbilityLevel ? 0.0 : 1.0;
        public bool CanUpgradeDash => DashAbilityLevel < MaxAbilityLevel && PendingSkillPoints > 0;
        public bool CanUpgradeVortex => CurrentScaleIndex >= 2 && VortexAbilityLevel < MaxAbilityLevel && PendingSkillPoints > 0;

        public event Action<bool, int> AbilityUpgraded;
        public event Action<int> LevelUpTriggered;

        public int EraLevel => CurrentScaleIndex >= 2 ? _scale2EraLevel : _scale1EraLevel;
        public double CurrentLevelXp => CurrentScaleIndex >= 2 ? _scale2LevelXp : _scale1LevelXp;
        public double CurrentLevelXpRequired => GetXpRequiredForNextLevel(CurrentScaleIndex, EraLevel);
        public float CurrentLevelXpNormalized => Mathf.Clamp01((float)(CurrentLevelXp / Math.Max(1.0, CurrentLevelXpRequired)));
        public int PendingSkillPoints => CurrentScaleIndex >= 2 ? _scale2SkillPoints : _scale1SkillPoints;
        public bool HasPendingSkillPoints => PendingSkillPoints > 0;

        public int GetOverflowStacks(OverflowBonusId id)
        {
            int idx = (int)id;
            if (idx < 0 || idx >= TotalOverflowBonuses) return 0;
            return CurrentScaleIndex >= 2 ? _scale2Overflow[idx] : _scale1Overflow[idx];
        }

        public int TotalOverflowStacksInScale
        {
            get
            {
                int[] arr = CurrentScaleIndex >= 2 ? _scale2Overflow : _scale1Overflow;
                int sum = 0;
                for (int i = 0; i < TotalOverflowBonuses; i++) sum += arr[i];
                return sum;
            }
        }

        public bool TryUpgradeDash() => TrySpendSkillPointOnDash();

        public bool TryUpgradeVortex() => TrySpendSkillPointOnVortex();

        public bool TrySpendSkillPointOnDash()
        {
            if (DashAbilityLevel >= MaxAbilityLevel || PendingSkillPoints <= 0) return false;
            ConsumeSkillPoint();
            DashAbilityLevel++;
            AbilityUpgraded?.Invoke(false, DashAbilityLevel);
            EconomyUpdated?.Invoke();
            return true;
        }

        public bool TrySpendSkillPointOnVortex()
        {
            if (CurrentScaleIndex < 2 || VortexAbilityLevel >= MaxAbilityLevel || PendingSkillPoints <= 0) return false;
            ConsumeSkillPoint();
            VortexAbilityLevel++;
            AbilityUpgraded?.Invoke(true, VortexAbilityLevel);
            EconomyUpdated?.Invoke();
            return true;
        }

        private void ConsumeSkillPoint()
        {
            if (CurrentScaleIndex >= 2)
                _scale2SkillPoints = Math.Max(0, _scale2SkillPoints - 1);
            else
                _scale1SkillPoints = Math.Max(0, _scale1SkillPoints - 1);
        }

        // Niveles por rama en la escala actual
        public int MotilityLevel => GetLevel(UpgradeBranchId.Motility);
        public int ChemotaxisLevel => GetLevel(UpgradeBranchId.Chemotaxis);
        public int MetabolismLevel => GetLevel(UpgradeBranchId.Metabolism);
        public int ResistanceLevel => GetLevel(UpgradeBranchId.Resistance);
        public int FecundityLevel => GetLevel(UpgradeBranchId.Fecundity);
        public int SymbioticColonyLevel => GetLevel(UpgradeBranchId.SymbioticColony);

        // Parametros fisicos reales aplicados al jugador y al escenario (Escala 2 recalibrada para ~45-60 min)
        public float MoveSpeed
        {
            get
            {
                float baseSp = CurrentScaleIndex >= 2
                    ? 7.8f + MotilityLevel * 0.78f
                    : 6.0f + MotilityLevel * 0.58f;
                int agi = GetOverflowStacks(OverflowBonusId.CellularAgility);
                return baseSp * (1f + agi * 0.04f);
            }
        }

        public float AbsorptionRadius
        {
            get
            {
                float baseRadius = CurrentScaleIndex >= 2
                    ? 3.1f + ChemotaxisLevel * 0.44f
                    : 2.4f + ChemotaxisLevel * 0.34f;
                if (HasMilestoneFlowVortex && IsHighFlow)
                    baseRadius *= 1.20f;
                int res = GetOverflowStacks(OverflowBonusId.ChemotacticResonance);
                return baseRadius * (1f + res * 0.05f);
            }
        }

        public float MagnetPullSpeed => 8.5f + ChemotaxisLevel * 0.90f;

        public double NodeYieldMultiplier =>
            (1.0 + MetabolismLevel * 0.42 + MetabolismLevel * MetabolismLevel * 0.04) *
            (1.0 + GetOverflowStacks(OverflowBonusId.MetabolicOverdrive) * 0.06);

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

        public float MasteryProgressNormalized => Mathf.Clamp01((EraLevel - 1) / (float)(AscensionTargetLevel - 1));

        // 4 Hitos Evolutivos Pasivos por Era (Niveles 12 / 23 / 34 / 45)
        public bool HasMilestoneOsmosis => EraLevel >= 12;
        public bool HasMilestoneChainCatalysis => EraLevel >= 23;
        public bool HasMilestoneFlowVortex => EraLevel >= 34;
        public bool HasMilestonePrimordialResonance => EraLevel >= AscensionTargetLevel;
        public float AbilityCooldownMultiplier => HasMilestoneOsmosis ? 0.75f : 1.0f;
        public double SymbioticAllyEfficiencyMultiplier => HasMilestonePrimordialResonance ? 2.0 : 1.0;

        public bool AllBranchesMastered => MasteredBranchCount >= TotalBranches;

        public bool CanExpandScale => CurrentScaleIndex == 1 && EraLevel >= AscensionTargetLevel;

        // 4 Formas Taxonomicas por Era (Niveles 1 / 10 / 21 / 34)
        public int CurrentTaxonomicStage => ComputeTaxonStageForLevel(EraLevel);
        public bool IsApexFormInCurrentEra => CurrentTaxonomicStage >= 3;

        public string CurrentSpeciesName => GetSpeciesName(CurrentScaleIndex, CurrentTaxonomicStage);

        public string CurrentSpeciesCodexId => GetSpeciesCodexId(CurrentScaleIndex, CurrentTaxonomicStage);

        public int NextEvolutionTargetLevel => CurrentTaxonomicStage switch
        {
            0 => 10,
            1 => 21,
            2 => 34,
            _ => 0
        };

        public int NextEvolutionLevelsRemaining
        {
            get
            {
                int target = NextEvolutionTargetLevel;
                return target <= 0 ? 0 : Mathf.Max(0, target - EraLevel);
            }
        }

        public float NextEvolutionProgressNormalized
        {
            get
            {
                int stage = CurrentTaxonomicStage;
                if (stage >= 3) return 1f;
                int low = stage switch { 1 => 10, 2 => 21, _ => 1 };
                int high = stage switch { 0 => 10, 1 => 21, _ => 34 };
                double span = Math.Max(1.0, high - low);
                double exactLevel = EraLevel + (EraLevel >= AscensionTargetLevel ? 0.0 : CurrentLevelXpNormalized);
                return Mathf.Clamp01((float)((exactLevel - low) / span));
            }
        }

        public event Action EconomyUpdated;
        public event Action<UpgradeBranchId, int> UpgradePurchased;
        public event Action<double, Vector3, int, bool> ResourceCollected;
        public event Action<int, string, string> MilestoneUnlocked;
        public event Action<int, int, string, string> TaxonomicFormUnlocked;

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
            CollectComboStep = 0;
            BiologicalCodex.Discover(GetSpeciesCodexId(CurrentScaleIndex, 0));
            SyncHighestMilestoneSilent(CurrentScaleIndex);
            SyncHighestTaxonSilent(CurrentScaleIndex);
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
            else
            {
                CollectComboStep = 0;
                if (_flowCharge > 0f)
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
                bool activeChain = _flowWindowRemaining > 0.05f;
                _flowWindowRemaining = FlowWindowSeconds;
                float gainCharge = tier >= 3 ? 0.11f : (tier == 2 ? 0.065f : 0.045f);
                _flowCharge = Mathf.Clamp01(_flowCharge + gainCharge);
                CollectComboStep = activeChain ? Mathf.Min(7, CollectComboStep + 1) : 0;
            }

            double flowMult = MetabolicFlowMultiplier;
            double allyMult = collectedByPlayer ? 1.0 : (0.65 * SymbioticAllyEfficiencyMultiplier);
            double amount = BaseNodeYield * tierMult * NodeYieldMultiplier * allyMult * flowMult;

            Biomass += amount;
            TotalBiomass += amount;
            AddXpInternal(amount, triggerModal: true);

            float now = Time.unscaledTime;
            _recentCollections.Enqueue((now, amount));
            _windowSum += amount;
            PruneRateWindow();

            ResourceCollected?.Invoke(amount, worldPos, tier, collectedByPlayer);
            EconomyUpdated?.Invoke();
            return amount;
        }

        private void AddXpInternal(double xpGain, bool triggerModal)
        {
            if (xpGain <= 0.0) return;

            int curLvl = CurrentScaleIndex >= 2 ? _scale2EraLevel : _scale1EraLevel;
            double curXp = CurrentScaleIndex >= 2 ? _scale2LevelXp : _scale1LevelXp;

            curXp += xpGain;
            int gainedLevels = 0;
            while (gainedLevels < 50)
            {
                double req = GetXpRequiredForNextLevel(CurrentScaleIndex, curLvl);
                if (curXp + 1e-6 < req) break;
                curXp -= req;
                curLvl++;
                gainedLevels++;
            }

            SetScaleXpState(CurrentScaleIndex, curLvl, curXp, gainedLevels);

            if (gainedLevels > 0)
            {
                CheckTaxonomicUnlock();
                CheckMilestoneUnlock();
                if (triggerModal)
                    LevelUpTriggered?.Invoke(curLvl);
            }
        }

        private void SetScaleXpState(int scaleIndex, int level, double levelXp, int addSkillPoints)
        {
            int clampedLvl = Mathf.Max(1, level);
            if (scaleIndex >= 2)
            {
                _scale2EraLevel = clampedLvl;
                _scale2LevelXp = Math.Max(0.0, levelXp);
                _scale2SkillPoints = Math.Max(0, _scale2SkillPoints + addSkillPoints);
            }
            else
            {
                _scale1EraLevel = clampedLvl;
                _scale1LevelXp = Math.Max(0.0, levelXp);
                _scale1SkillPoints = Math.Max(0, _scale1SkillPoints + addSkillPoints);
            }
        }

        public static double GetTargetSecondsForLevel(int currentLevel)
        {
            if (currentLevel >= AscensionTargetLevel) return 85.0;
            int lvl = Mathf.Clamp(currentLevel, 1, AscensionTargetLevel - 1);
            if (lvl <= 9) return 18.0 + (lvl - 1) * 3.0;
            if (lvl <= 20) return 46.0 + (lvl - 10) * 3.4;
            if (lvl <= 33) return 84.0 + (lvl - 21) * 2.2;
            return Math.Max(82.0, 112.0 - (lvl - 34) * 2.0);
        }

        public static double EstimateExpectedXpPerSecond(int eraIndex, int currentLevel)
        {
            int lvl = Mathf.Clamp(currentLevel, 1, AscensionTargetLevel);
            double eraBase = eraIndex >= 2 ? 3.5 : 1.0;
            double meta = Math.Min(14.0, (lvl - 1) * 0.16);
            double chemo = Math.Min(14.0, (lvl - 1) * 0.15);
            double fec = Math.Min(14.0, (lvl - 1) * 0.14);
            double allies = Math.Min(14.0, (lvl - 1) * 0.14);

            double yieldMult = 1.0 + meta * 0.42 + meta * meta * 0.04;
            double pickupRate = (0.42 + 0.032 * chemo + 0.038 * fec) * (1.0 + Math.Min(0.45, (lvl - 1) * 0.01));
            double avgTier = 1.35 + (lvl - 1) * 0.025;
            double avgFlow = 1.20 + Math.Min(0.70, (lvl - 1) * 0.018);
            double allyEfficiency = lvl >= AscensionTargetLevel ? 2.0 : 1.0;
            double allyRate = allies * 0.22 * 1.45 * allyEfficiency;

            return eraBase * yieldMult * (pickupRate * avgTier * avgFlow + allyRate);
        }

        public static double GetXpRequiredForNextLevel(int eraIndex, int currentLevel)
        {
            double seconds = GetTargetSecondsForLevel(currentLevel);
            double xpPerSec = EstimateExpectedXpPerSecond(eraIndex, currentLevel);
            return Math.Max(10.0, Math.Round(seconds * xpPerSec));
        }

        public static float EstimateEraProgressionMinutes(int eraIndex, out float minutesToLevel10)
        {
            double sec10 = 0.0;
            double secTotal = 0.0;
            for (int lvl = 1; lvl < AscensionTargetLevel; lvl++)
            {
                double req = GetXpRequiredForNextLevel(eraIndex, lvl);
                double rate = EstimateExpectedXpPerSecond(eraIndex, lvl);
                double dt = req / Math.Max(0.05, rate);
                secTotal += dt;
                if (lvl < 10)
                    sec10 += dt;
            }
            minutesToLevel10 = (float)(sec10 / 60.0);
            return (float)(secTotal / 60.0);
        }

        public List<UpgradeBranchDefinition> RollPassiveUpgradeChoices(int maxCount = 3)
        {
            var pool = new List<UpgradeBranchDefinition>();
            for (int i = 0; i < branches.Count; i++)
            {
                UpgradeBranchDefinition def = branches[i];
                if (def != null && GetLevel(def.id) < def.maxLevel)
                    pool.Add(def);
            }

            // Mezcla uniforme Fisher-Yates sin duplicados
            for (int i = pool.Count - 1; i > 0; i--)
            {
                int j = UnityEngine.Random.Range(0, i + 1);
                (pool[i], pool[j]) = (pool[j], pool[i]);
            }

            if (pool.Count > maxCount)
                pool.RemoveRange(maxCount, pool.Count - maxCount);
            return pool;
        }

        public List<LevelUpOffer> RollLevelUpOffers(int maxCount = 3)
        {
            var offers = new List<LevelUpOffer>(maxCount);
            List<UpgradeBranchDefinition> passives = RollPassiveUpgradeChoices(maxCount);

            for (int i = 0; i < passives.Count; i++)
            {
                UpgradeBranchDefinition def = passives[i];
                int curLvl = GetLevel(def.id);
                offers.Add(new LevelUpOffer
                {
                    IsOverflow = false,
                    Branch = def,
                    Title = def.GetDisplayName(CurrentScaleIndex).ToUpperInvariant(),
                    Description = def.GetDescription(CurrentScaleIndex),
                    LevelTag = $"NVL {curLvl} → {curLvl + 1} / {def.maxLevel}",
                    EffectSummary = GetUpgradeEffectSummary(def.id),
                    AccentColor = def.GetAccentColor(CurrentScaleIndex)
                });
            }

            if (offers.Count < maxCount)
            {
                var overflowIds = new List<OverflowBonusId>
                {
                    OverflowBonusId.MetabolicOverdrive,
                    OverflowBonusId.CellularAgility,
                    OverflowBonusId.ChemotacticResonance
                };
                for (int i = overflowIds.Count - 1; i > 0; i--)
                {
                    int j = UnityEngine.Random.Range(0, i + 1);
                    (overflowIds[i], overflowIds[j]) = (overflowIds[j], overflowIds[i]);
                }

                for (int i = 0; i < overflowIds.Count && offers.Count < maxCount; i++)
                    offers.Add(BuildOverflowOffer(overflowIds[i]));
            }

            return offers;
        }

        private LevelUpOffer BuildOverflowOffer(OverflowBonusId oid)
        {
            int cur = GetOverflowStacks(oid);
            return oid switch
            {
                OverflowBonusId.MetabolicOverdrive => new LevelUpOffer
                {
                    IsOverflow = true,
                    OverflowId = oid,
                    Title = "SOBRECARGA METABÓLICA",
                    Description = "Bono acumulable infinito: amplifica la asimilación energética de cada nutriente.",
                    LevelTag = $"BONO +{cur} → +{cur + 1}",
                    EffectSummary = $"Rendimiento global +{(cur + 1) * 6}%",
                    AccentColor = PrimordiaPalette.Hex("#FFD166")
                },
                OverflowBonusId.CellularAgility => new LevelUpOffer
                {
                    IsOverflow = true,
                    OverflowId = oid,
                    Title = "AGILIDAD CELULAR",
                    Description = "Bono acumulable infinito: optimiza el empuje hidrodinámico y la agilidad de desplazamiento.",
                    LevelTag = $"BONO +{cur} → +{cur + 1}",
                    EffectSummary = $"Velocidad base +{(cur + 1) * 4}%",
                    AccentColor = PrimordiaPalette.UiAccentCyan
                },
                _ => new LevelUpOffer
                {
                    IsOverflow = true,
                    OverflowId = oid,
                    Title = "RESONANCIA QUIMIOTÁCTICA",
                    Description = "Bono acumulable infinito: intensifica el campo de atracción sensorial hacia recursos.",
                    LevelTag = $"BONO +{cur} → +{cur + 1}",
                    EffectSummary = $"Radio de absorción +{(cur + 1) * 5}%",
                    AccentColor = PrimordiaPalette.Hex("#C084FC")
                }
            };
        }

        public bool TrySpendSkillPointOnOffer(LevelUpOffer offer)
        {
            if (offer == null || PendingSkillPoints <= 0) return false;
            if (!offer.IsOverflow)
                return offer.Branch != null && TrySpendSkillPointOnPassive(offer.Branch.id);

            ConsumeSkillPoint();
            int idx = Mathf.Clamp((int)offer.OverflowId, 0, TotalOverflowBonuses - 1);
            if (CurrentScaleIndex >= 2)
                _scale2Overflow[idx]++;
            else
                _scale1Overflow[idx]++;
            EconomyUpdated?.Invoke();
            return true;
        }

        public void ResetFlowOnly()
        {
            _flowCharge = 0f;
            _flowWindowRemaining = 0f;
            CollectComboStep = 0;
            EconomyUpdated?.Invoke();
        }

        public bool TrySpendSkillPointOnPassive(UpgradeBranchId id)
        {
            if (PendingSkillPoints <= 0) return false;
            UpgradeBranchDefinition def = FindDefinition(id);
            if (def == null) return false;

            int cur = GetLevel(id);
            if (cur >= def.maxLevel) return false;

            ConsumeSkillPoint();
            int next = cur + 1;
            int idx = (int)id;
            if (CurrentScaleIndex >= 2)
                _scale2Levels[idx] = next;
            else
                _scale1Levels[idx] = next;

            UpgradePurchased?.Invoke(id, next);
            EconomyUpdated?.Invoke();
            return true;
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
            CheckTaxonomicUnlock();
            CheckMilestoneUnlock();
            EconomyUpdated?.Invoke();
            return true;
        }

        public static int ComputeTaxonStageForLevel(int level)
        {
            if (level >= 34) return 3;
            if (level >= 21) return 2;
            if (level >= 10) return 1;
            return 0;
        }

        public static int ComputeTaxonStageForRatio(float p)
        {
            if (p >= 0.75f) return 3;
            if (p >= 0.45f) return 2;
            if (p >= 0.20f) return 1;
            return 0;
        }

        public static string GetSpeciesName(int scaleIndex, int stage)
        {
            if (scaleIndex >= 2)
            {
                return stage switch
                {
                    1 => "Medusa Cnidaria",
                    2 => "Nudibranquio Abisal",
                    3 => "Anomalocaris Primordial",
                    _ => "Colonia Volvox"
                };
            }
            return stage switch
            {
                1 => "Arquea Flagelada",
                2 => "Eucariota Endosimbiótico",
                3 => "Diatomea Cristalina",
                _ => "Coacervado"
            };
        }

        public static string GetSpeciesCodexId(int scaleIndex, int stage)
        {
            if (scaleIndex >= 2)
            {
                return stage switch
                {
                    1 => "s2_cnidarian",
                    2 => "s2_nudibranch",
                    3 => "s2_anomalocaris",
                    _ => "s2_volvox"
                };
            }
            return stage switch
            {
                1 => "s1_archaea",
                2 => "s1_eukaryote",
                3 => "s1_diatom",
                _ => "s1_coacervate"
            };
        }

        private int GetLevelForScaleValue(int scaleIdx) => scaleIdx >= 2 ? _scale2EraLevel : _scale1EraLevel;

        private void SyncHighestTaxonSilent(int scaleIdx)
        {
            int stage = ComputeTaxonStageForLevel(GetLevelForScaleValue(scaleIdx));
            if (scaleIdx >= 2)
                _scale2HighestTaxon = Mathf.Max(_scale2HighestTaxon, stage);
            else
                _scale1HighestTaxon = Mathf.Max(_scale1HighestTaxon, stage);

            for (int st = 0; st <= stage; st++)
                BiologicalCodex.Discover(GetSpeciesCodexId(scaleIdx, st));
        }

        private void CheckTaxonomicUnlock()
        {
            int stage = CurrentTaxonomicStage;
            int prev = CurrentScaleIndex >= 2 ? _scale2HighestTaxon : _scale1HighestTaxon;
            if (stage <= prev) return;

            if (CurrentScaleIndex >= 2)
                _scale2HighestTaxon = stage;
            else
                _scale1HighestTaxon = stage;

            for (int st = prev + 1; st <= stage; st++)
            {
                string codexId = GetSpeciesCodexId(CurrentScaleIndex, st);
                BiologicalCodex.Discover(codexId);
                CodexEntry entry = BiologicalCodex.GetEntry(codexId);
                string speciesName = entry != null ? entry.Title : GetSpeciesName(CurrentScaleIndex, st);
                string fact = entry != null ? entry.ScientificFact : string.Empty;
                TaxonomicFormUnlocked?.Invoke(CurrentScaleIndex, st, speciesName, fact);
            }
        }

        private int ComputeMilestoneTier() => ComputeMilestoneTierForLevel(EraLevel);

        private void SyncHighestMilestoneSilent(int scaleIdx)
        {
            int tier = ComputeMilestoneTierForLevel(GetLevelForScaleValue(scaleIdx));
            if (scaleIdx >= 2)
                _scale2HighestMilestone = Mathf.Max(_scale2HighestMilestone, tier);
            else
                _scale1HighestMilestone = Mathf.Max(_scale1HighestMilestone, tier);
        }

        private static int ComputeMilestoneTierForLevel(int level)
        {
            if (level >= AscensionTargetLevel) return 4;
            if (level >= 34) return 3;
            if (level >= 23) return 2;
            if (level >= 12) return 1;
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
                1 => ("ÓSMOSIS ACELERADA", "-25% enfriamiento, más velocidad y duración en Impulso [Shift] (y Vórtice en Era II)."),
                2 => ("CATÁLISIS EN CADENA", "Absorber un Catalizador Tier 3 libera una onda de atracción extra."),
                3 => ("VÓRTICE DE FLUJO", "Mantener Flujo x2.0+ expande tu Radio de Absorción en +20%."),
                4 => ("RESONANCIA PRIMORDIAL", "Duplica la eficiencia simbiótica colonial y despierta el aura superior."),
                _ => (string.Empty, string.Empty)
            };
        }

        public bool ConsumeAscensionCost()
        {
            if (!CanExpandScale) return false;
            EconomyUpdated?.Invoke();
            return true;
        }

        public double ApplyPredatorHitPenalty(float ratio, out double recoverableTotal)
        {
            double clampedRatio = Mathf.Clamp(ratio, 0.05f, 0.45f);
            double curXp = CurrentLevelXp;
            double lost = Math.Min(curXp, Math.Max(0.0, curXp * clampedRatio));
            double newXp = Math.Max(0.0, curXp - lost);
            SetScaleXpState(CurrentScaleIndex, EraLevel, newXp, addSkillPoints: 0);
            Biomass = Math.Max(0.0, Biomass - lost);
            recoverableTotal = lost * 0.50;
            EconomyUpdated?.Invoke();
            return lost;
        }

        public void RefundRecoveredOrb(double amount)
        {
            if (amount <= 0.0) return;
            Biomass += amount;
            TotalBiomass += amount;
            _flowWindowRemaining = Mathf.Max(_flowWindowRemaining, 2.2f);
            AddXpInternal(amount, triggerModal: true);
            EconomyUpdated?.Invoke();
        }

        public double GrantPredatorHuntBonus(double bonusAmount, float flowBoost = 0.35f)
        {
            double reward = Math.Max(1.0, bonusAmount);
            Biomass += reward;
            TotalBiomass += reward;
            _flowCharge = Mathf.Clamp01(_flowCharge + flowBoost);
            _flowWindowRemaining = FlowWindowSeconds;
            CollectComboStep = Mathf.Min(7, CollectComboStep + 1);
            AddXpInternal(reward, triggerModal: true);

            float now = Time.unscaledTime;
            _recentCollections.Enqueue((now, reward));
            _windowSum += reward;
            PruneRateWindow();

            EconomyUpdated?.Invoke();
            return reward;
        }

        public void GrantDebugLevelUp(int levelsToAdd = 1, bool openCardModal = true, bool autoDistributePassives = false)
        {
            if (levelsToAdd <= 0) return;
            int before = EraLevel;
            int target = before + levelsToAdd;
            int gained = target - before;
            if (gained <= 0)
            {
                if (openCardModal && PendingSkillPoints > 0)
                    LevelUpTriggered?.Invoke(EraLevel);
                return;
            }

            double grantedXp = 0.0;
            for (int lvl = before; lvl < target; lvl++)
            {
                double req = GetXpRequiredForNextLevel(CurrentScaleIndex, lvl);
                grantedXp += (lvl == before) ? Math.Max(1.0, req - CurrentLevelXp) : req;
            }

            Biomass += grantedXp;
            TotalBiomass += grantedXp;

            if (autoDistributePassives)
            {
                SetScaleXpState(CurrentScaleIndex, target, 0.0, addSkillPoints: 0);
                DistributeDebugPassivePoints(gained);
            }
            else
            {
                SetScaleXpState(CurrentScaleIndex, target, 0.0, addSkillPoints: gained);
            }

            CheckTaxonomicUnlock();
            CheckMilestoneUnlock();
            EconomyUpdated?.Invoke();

            if (openCardModal)
                LevelUpTriggered?.Invoke(target);
        }

        private void DistributeDebugPassivePoints(int count)
        {
            if (branches.Count == 0 || count <= 0) return;
            for (int k = 0; k < count; k++)
            {
                UpgradeBranchDefinition best = null;
                int minLvl = int.MaxValue;
                for (int i = 0; i < branches.Count; i++)
                {
                    UpgradeBranchDefinition def = branches[i];
                    if (def == null) continue;
                    int lvl = GetLevel(def.id);
                    if (lvl < def.maxLevel && lvl < minLvl)
                    {
                        minLvl = lvl;
                        best = def;
                    }
                }
                if (best == null) break;
                int next = minLvl + 1;
                int idx = (int)best.id;
                if (CurrentScaleIndex >= 2)
                    _scale2Levels[idx] = next;
                else
                    _scale1Levels[idx] = next;
                UpgradePurchased?.Invoke(best.id, next);
            }
        }

        public void GrantDebugBiomass()
        {
            GrantDebugLevelUp(1, openCardModal: true, autoDistributePassives: false);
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
            return MasteryProgressNormalized;
        }

        public void ExportSaveLevels(
            out int[] s1,
            out int[] s2,
            out int s1Level,
            out double s1Xp,
            out int s1Points,
            out int s2Level,
            out double s2Xp,
            out int s2Points,
            out int[] s1Overflow,
            out int[] s2Overflow)
        {
            s1 = new int[TotalBranches];
            s2 = new int[TotalBranches];
            s1Overflow = new int[TotalOverflowBonuses];
            s2Overflow = new int[TotalOverflowBonuses];
            Array.Copy(_scale1Levels, s1, TotalBranches);
            Array.Copy(_scale2Levels, s2, TotalBranches);
            Array.Copy(_scale1Overflow, s1Overflow, TotalOverflowBonuses);
            Array.Copy(_scale2Overflow, s2Overflow, TotalOverflowBonuses);
            s1Level = _scale1EraLevel;
            s1Xp = _scale1LevelXp;
            s1Points = _scale1SkillPoints;
            s2Level = _scale2EraLevel;
            s2Xp = _scale2LevelXp;
            s2Points = _scale2SkillPoints;
        }

        public void ApplyLoadedState(
            double biomass,
            double totalBiomass,
            float playTimeSeconds,
            int[] s1,
            int[] s2,
            int dashAbilityLevel = 1,
            int vortexAbilityLevel = 1,
            int s1EraLevel = 0,
            double s1LevelXp = 0.0,
            int s1SkillPoints = 0,
            int s2EraLevel = 0,
            double s2LevelXp = 0.0,
            int s2SkillPoints = 0,
            int[] s1Overflow = null,
            int[] s2Overflow = null)
        {
            Biomass = Math.Max(0.0, biomass);
            TotalBiomass = Math.Max(Biomass, totalBiomass);
            TotalPlayTimeSeconds = Mathf.Max(0f, playTimeSeconds);
            DashAbilityLevel = Mathf.Clamp(dashAbilityLevel <= 0 ? 1 : dashAbilityLevel, 1, MaxAbilityLevel);
            VortexAbilityLevel = Mathf.Clamp(vortexAbilityLevel <= 0 ? 1 : vortexAbilityLevel, 1, MaxAbilityLevel);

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
            if (s1Overflow != null)
            {
                for (int i = 0; i < Math.Min(s1Overflow.Length, TotalOverflowBonuses); i++)
                    _scale1Overflow[i] = Mathf.Max(0, s1Overflow[i]);
            }
            if (s2Overflow != null)
            {
                for (int i = 0; i < Math.Min(s2Overflow.Length, TotalOverflowBonuses); i++)
                    _scale2Overflow[i] = Mathf.Max(0, s2Overflow[i]);
            }

            if (s1EraLevel <= 0)
            {
                int sum1 = 0;
                for (int i = 0; i < TotalBranches; i++) sum1 += _scale1Levels[i];
                s1EraLevel = Mathf.Max(1, 1 + sum1);
            }
            if (s2EraLevel <= 0)
            {
                int sum2 = 0;
                for (int i = 0; i < TotalBranches; i++) sum2 += _scale2Levels[i];
                s2EraLevel = Mathf.Max(1, 1 + sum2);
            }

            _scale1EraLevel = Mathf.Max(1, s1EraLevel);
            _scale1LevelXp = Math.Max(0.0, s1LevelXp);
            _scale1SkillPoints = Math.Max(0, s1SkillPoints);

            _scale2EraLevel = Mathf.Max(1, s2EraLevel);
            _scale2LevelXp = Math.Max(0.0, s2LevelXp);
            _scale2SkillPoints = Math.Max(0, s2SkillPoints);

            _recentCollections.Clear();
            _windowSum = 0.0;
            _scale1HighestMilestone = ComputeMilestoneTierForLevel(_scale1EraLevel);
            _scale2HighestMilestone = ComputeMilestoneTierForLevel(_scale2EraLevel);
            SyncHighestTaxonSilent(1);
            SyncHighestTaxonSilent(2);
            EconomyUpdated?.Invoke();
        }

        public void ResetRun()
        {
            Biomass = 0.0;
            TotalBiomass = 0.0;
            TotalPlayTimeSeconds = 0f;
            CurrentScaleIndex = 1;
            DashAbilityLevel = 1;
            VortexAbilityLevel = 1;
            _scale1EraLevel = 1;
            _scale2EraLevel = 1;
            _scale1LevelXp = 0.0;
            _scale2LevelXp = 0.0;
            _scale1SkillPoints = 0;
            _scale2SkillPoints = 0;
            _flowCharge = 0f;
            _flowWindowRemaining = 0f;
            CollectComboStep = 0;
            _scale1HighestMilestone = 0;
            _scale2HighestMilestone = 0;
            _scale1HighestTaxon = 0;
            _scale2HighestTaxon = 0;
            Array.Clear(_scale1Levels, 0, TotalBranches);
            Array.Clear(_scale2Levels, 0, TotalBranches);
            Array.Clear(_scale1Overflow, 0, TotalOverflowBonuses);
            Array.Clear(_scale2Overflow, 0, TotalOverflowBonuses);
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
