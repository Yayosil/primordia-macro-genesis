#pragma warning disable UAC0009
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

    public enum EvolutionBranch
    {
        None = 0,
        Symbiotic = 1,
        Seismic = 2,
        TechRadioactive = 3,
        ApexAerial = 4
    }

    public sealed class KeystoneDefinition
    {
        public string Id;
        public EvolutionBranch Branch;
        public int MinEra;
        public string TitleKey;
        public string DescKey;
        public Color AccentColor;
        public bool IsGeneticAmplification;

        public KeystoneDefinition(string id, EvolutionBranch branch, int minEra, string titleKey, string descKey, Color accent, bool isGeneticAmplification = false)
        {
            Id = id;
            Branch = branch;
            MinEra = minEra;
            TitleKey = titleKey;
            DescKey = descKey;
            AccentColor = accent;
            IsGeneticAmplification = isGeneticAmplification;
        }
    }

    public enum BuildCalibrationProfile
    {
        Normal = 0,
        OptimizedFecMeta = 1,
        SuboptimalZeroFecMeta = 2
    }

    public sealed class LevelUpOffer
    {
        public bool IsOverflow;
        public UpgradeBranchDefinition Branch;
        public EvolutionBranch Pathway;
        public OverflowBonusId OverflowId;
        public string OfferKey;
        public string Title;
        public string Description;
        public string LevelTag;
        public string EffectSummary;
        public Color AccentColor;
    }

    /// <summary>
    /// Economia incremental estilo Vampire Survivors calibrada para ~50-60 minutos por Era:
    /// - Toda Biomasa recolectada actua directamente como XP de Era (curva temprana afinada Nvl 1..12)
    /// - Subir de nivel otorga +1 Punto de Habilidad acumulado en cola secuencial con bloqueo anti-reroll
    /// - Director Adaptativo sutil (1.15x..1.35x) cuando el ritmo real cae bajo lo esperado
    /// - Estado encapsulado por Era extensible para futuras Eras (III+)
    /// </summary>
    [DefaultExecutionOrder(-80)]
    public class EconomyManager : MonoBehaviour
    {
        public static EconomyManager Instance { get; private set; }

        [Serializable]
        public sealed class EraRuntimeState
        {
            public int scaleIndex = 1;
            public int[] branchLevels = new int[TotalBranches];
            public int[] overflowStacks = new int[TotalOverflowBonuses];
            public int eraLevel = 1;
            public int displayLevelOffset;
            public bool displayOffsetInitialized;
            public float eraElapsedSeconds;
            public double levelXp;
            public int skillPoints;
            public int highestMilestone;
            public int highestTaxon;
            public int dashAbilityLevel = 1;
            public int vortexAbilityLevel = 1;
            public int leapAbilityLevel = 1;
            public List<string> pendingOfferKeys = new List<string>(3);
        }

        public const int TotalBranches = 6;
        public const int TotalOverflowBonuses = 3;
        public const int MaxPassiveBranchLevel = 5;
        public const int MaxAbilityLevel = 5;
        public const int AscensionTargetLevel = 22;
        private const float RateWindowSeconds = 5.0f;
        private const float AdaptiveWindowSeconds = 60.0f;
        private const float FlowWindowSeconds = 2.8f;
        private const float MaxFlowMultiplier = 2.5f;
        public const int AllyHarvestAffinityThreshold = 200;

        [SerializeField] private List<UpgradeBranchDefinition> branches = new List<UpgradeBranchDefinition>();

        private readonly Dictionary<int, EraRuntimeState> _eraStates = new Dictionary<int, EraRuntimeState>();
        private readonly Queue<(float time, double amount)> _recentCollections = new Queue<(float, double)>();
        private readonly Queue<(float clock, double amount)> _adaptiveXpWindow = new Queue<(float, double)>();
        private double _windowSum;
        private double _adaptiveWindowSum;
        private float _adaptiveClock;
        private float _adaptiveTargetSupport = 1.0f;
        private float _flowCharge;
        private float _flowWindowRemaining;

        public const float MutagenicFrenzyDuration = 60.0f;
        public float MutagenicFrenzyRemaining { get; private set; }
        public bool IsMutagenicFrenzyActive => MutagenicFrenzyRemaining > 0f;
        public float MutagenicFrenzyBiomassMultiplier => IsMutagenicFrenzyActive ? 5.0f : 1.0f;
        public float MutagenicFrenzyDensityMultiplier => IsMutagenicFrenzyActive ? 1.50f : 1.0f;

        public const float CatalyticEnzymeDuration = 60.0f;
        public float CatalyticEnzymeRemaining { get; private set; }
        public int CatalyticEnzymeMultiplier { get; private set; } = 1;
        public bool IsCatalyticEnzymeActive => CatalyticEnzymeRemaining > 0f && CatalyticEnzymeMultiplier > 1;
        public float EffectiveBonusBiomassMultiplier => Mathf.Max(MutagenicFrenzyBiomassMultiplier, IsCatalyticEnzymeActive ? (float)CatalyticEnzymeMultiplier : 1.0f);

        public float AdaptiveFoodSupportMultiplier { get; private set; } = 1.0f;

        public double Biomass { get; private set; }
        public double TotalBiomass { get; private set; }
        public int CurrentScaleIndex { get; private set; } = 1;
        public double BaseNodeYield { get; private set; } = 1.0;
        public double AscensionBiomassRequired { get; private set; } = 250000.0;
        public float Era1PlayTimeSeconds { get; private set; }
        public float Era2PlayTimeSeconds { get; private set; }
        public float Era3PlayTimeSeconds { get; private set; }
        public float TotalPlayTimeSeconds => Era1PlayTimeSeconds + Era2PlayTimeSeconds + Era3PlayTimeSeconds;
        public int HighestScaleReached { get; private set; } = 1;

        public void SetEraPlayTimes(float e1, float e2, float e3)
        {
            Era1PlayTimeSeconds = Mathf.Max(0f, e1);
            Era2PlayTimeSeconds = Mathf.Max(0f, e2);
            Era3PlayTimeSeconds = Mathf.Max(0f, e3);
            EconomyUpdated?.Invoke();
        }

        public void SetHighestScaleReached(int highestScale)
        {
            HighestScaleReached = Mathf.Clamp(Mathf.Max(HighestScaleReached, highestScale), 1, 3);
            EconomyUpdated?.Invoke();
        }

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
        public bool IsBiomechRadiationHomeBonusActive { get; private set; }
        public void SetBiomechRadiationHomeBonus(bool active) => IsBiomechRadiationHomeBonusActive = active;
        public float MetabolicFlowMultiplier => Mathf.Lerp(1.0f, MaxFlowMultiplier, _flowCharge) * (IsBiomechRadiationHomeBonusActive ? 1.15f : 1.0f);
        public float FlowWindowNormalized => Mathf.Clamp01(_flowWindowRemaining / FlowWindowSeconds);
        public bool IsHighFlow => MetabolicFlowMultiplier >= 2.0f;
        public int CollectComboStep { get; private set; }

        // Habilidades activas mejorables por Era (tope estricto Nivel 5, reset limpio al entrar en una nueva Era)
        public int DashAbilityLevel
        {
            get => Mathf.Clamp(ActiveState.dashAbilityLevel <= 0 ? 1 : ActiveState.dashAbilityLevel, 1, MaxAbilityLevel);
            private set => ActiveState.dashAbilityLevel = Mathf.Clamp(value, 1, MaxAbilityLevel);
        }
        public int VortexAbilityLevel
        {
            get => Mathf.Clamp(ActiveState.vortexAbilityLevel <= 0 ? 1 : ActiveState.vortexAbilityLevel, 1, MaxAbilityLevel);
            private set => ActiveState.vortexAbilityLevel = Mathf.Clamp(value, 1, MaxAbilityLevel);
        }
        public int LeapAbilityLevel
        {
            get => Mathf.Clamp(ActiveState.leapAbilityLevel <= 0 ? 1 : ActiveState.leapAbilityLevel, 1, MaxAbilityLevel);
            private set => ActiveState.leapAbilityLevel = Mathf.Clamp(value, 1, MaxAbilityLevel);
        }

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

        public float LeapLevelT => (Mathf.Clamp(LeapAbilityLevel, 1, MaxAbilityLevel) - 1) / (float)(MaxAbilityLevel - 1);
        public float LeapBaseCooldown => Mathf.Lerp(9.5f, 3.8f, LeapLevelT);
        public float LeapDistance => Mathf.Lerp(7.2f, 13.5f, LeapLevelT);
        public float LeapImpactRadius => Mathf.Lerp(4.8f, 10.5f, LeapLevelT);
        public float LeapDamage => Mathf.Lerp(180f, 460f, LeapLevelT) * SeismicAmpMultiplier;

        public float ExternalSpeedMultiplier { get; private set; } = 1.0f;
        public void SetExternalSpeedMultiplier(float mult) => ExternalSpeedMultiplier = Mathf.Clamp(mult, 0.35f, 2.60f);
        public bool HasSymbioticFoodSpeedBoost => CurrentScaleIndex >= 2 && HasKeystone("ks_sym_venom_swarm");

        public double GetDashUpgradeCost() => DashAbilityLevel >= MaxAbilityLevel ? 0.0 : 1.0;
        public double GetVortexUpgradeCost() => VortexAbilityLevel >= MaxAbilityLevel ? 0.0 : 1.0;
        public double GetLeapUpgradeCost() => LeapAbilityLevel >= MaxAbilityLevel ? 0.0 : 1.0;
        public bool CanUpgradeDash => DashAbilityLevel < MaxAbilityLevel && PendingSkillPoints > 0;
        public bool CanUpgradeVortex => CurrentScaleIndex >= 2 && VortexAbilityLevel < MaxAbilityLevel && PendingSkillPoints > 0;
        public bool CanUpgradeLeap => CurrentScaleIndex >= 3 && LeapAbilityLevel < MaxAbilityLevel && PendingSkillPoints > 0;

        // Núcleo Mutagénico es independiente de PendingSkillPoints
        public bool CanMutagenicUpgradeDash => DashAbilityLevel < MaxAbilityLevel;
        public bool CanMutagenicUpgradeVortex => CurrentScaleIndex >= 2 && VortexAbilityLevel < MaxAbilityLevel;
        public bool CanMutagenicUpgradeLeap => CurrentScaleIndex >= 3 && LeapAbilityLevel < MaxAbilityLevel;
        public int EligibleMutagenicAbilityCount =>
            (CanMutagenicUpgradeDash ? 1 : 0) +
            (CanMutagenicUpgradeVortex ? 1 : 0) +
            (CanMutagenicUpgradeLeap ? 1 : 0);
        public int SingleEligibleMutagenicAbilityIndex
        {
            get
            {
                if (EligibleMutagenicAbilityCount != 1) return -1;
                if (CanMutagenicUpgradeDash) return 0;
                if (CanMutagenicUpgradeVortex) return 1;
                if (CanMutagenicUpgradeLeap) return 2;
                return -1;
            }
        }

        public bool DemoEndShown { get; private set; }

        public void MarkDemoEndShown()
        {
            DemoEndShown = true;
        }

        public bool ShouldTriggerDemoEnd => false;

        public event Action<bool, int> AbilityUpgraded;
        public event Action<int, int> ActiveAbilityUpgraded; // 0=Dash, 1=Vortex, 2=Leap
        public event Action<int> LevelUpTriggered;
        public event Action GenomeUpdated;
        public event Action<EvolutionBranch, int, string> AffinityGained;
        public event Action<KeystoneDefinition> KeystoneUnlocked;
        public event Action ApexFlightLineageUnlocked;

        // ------------------------------------------------------------------ Memoria Genética Persistente (NO se resetea al cambiar de Era)
        public static readonly KeystoneDefinition[] KeystoneCatalog =
        {
            new KeystoneDefinition("ks_sym_chain_harvest", EvolutionBranch.Symbiotic, 1, "keystone.ks_sym_chain_harvest.title", "keystone.ks_sym_chain_harvest.desc", new Color(0.12f, 0.88f, 0.83f, 1f)),
            new KeystoneDefinition("ks_sym_venom_swarm", EvolutionBranch.Symbiotic, 2, "keystone.ks_sym_venom_swarm.title", "keystone.ks_sym_venom_swarm.desc", new Color(0.12f, 0.88f, 0.83f, 1f)),
            new KeystoneDefinition("ks_sym_spore_burst", EvolutionBranch.Symbiotic, 3, "keystone.ks_sym_spore_burst.title", "keystone.ks_sym_spore_burst.desc", new Color(0.12f, 0.88f, 0.83f, 1f)),

            new KeystoneDefinition("ks_sei_reactive_shell", EvolutionBranch.Seismic, 1, "keystone.ks_sei_reactive_shell.title", "keystone.ks_sei_reactive_shell.desc", new Color(0.851f, 0.325f, 0.310f, 1f)),
            new KeystoneDefinition("ks_sei_juggernaut_ram", EvolutionBranch.Seismic, 2, "keystone.ks_sei_juggernaut_ram.title", "keystone.ks_sei_juggernaut_ram.desc", new Color(0.851f, 0.325f, 0.310f, 1f)),
            new KeystoneDefinition("ks_sei_quake_slam", EvolutionBranch.Seismic, 3, "keystone.ks_sei_quake_slam.title", "keystone.ks_sei_quake_slam.desc", new Color(0.851f, 0.325f, 0.310f, 1f)),

            new KeystoneDefinition("ks_rad_corrosive_trail", EvolutionBranch.TechRadioactive, 1, "keystone.ks_rad_corrosive_trail.title", "keystone.ks_rad_corrosive_trail.desc", new Color(0.42f, 1.00f, 0.22f, 1f)),
            new KeystoneDefinition("ks_rad_isotope_overload", EvolutionBranch.TechRadioactive, 2, "keystone.ks_rad_isotope_overload.title", "keystone.ks_rad_isotope_overload.desc", new Color(0.42f, 1.00f, 0.22f, 1f)),
            new KeystoneDefinition("ks_rad_arc_discharge", EvolutionBranch.TechRadioactive, 3, "keystone.ks_rad_arc_discharge.title", "keystone.ks_rad_arc_discharge.desc", new Color(0.42f, 1.00f, 0.22f, 1f))
        };

        public static readonly KeystoneDefinition[] GeneticAmplifications =
        {
            new KeystoneDefinition("amp_sym_overgrowth", EvolutionBranch.Symbiotic, 1, "keystone.amp_sym.title", "keystone.amp_sym.desc", new Color(0.12f, 0.88f, 0.83f, 1f), isGeneticAmplification: true),
            new KeystoneDefinition("amp_sei_tectonic_core", EvolutionBranch.Seismic, 1, "keystone.amp_sei.title", "keystone.amp_sei.desc", new Color(0.851f, 0.325f, 0.310f, 1f), isGeneticAmplification: true),
            new KeystoneDefinition("amp_rad_isotope_matrix", EvolutionBranch.TechRadioactive, 1, "keystone.amp_rad.title", "keystone.amp_rad.desc", new Color(0.42f, 1.00f, 0.22f, 1f), isGeneticAmplification: true)
        };

        public int GetBranchAmplificationStacks(EvolutionBranch branch)
        {
            string prefix = branch switch
            {
                EvolutionBranch.Symbiotic => "amp_sym_overgrowth#",
                EvolutionBranch.Seismic => "amp_sei_tectonic_core#",
                EvolutionBranch.TechRadioactive => "amp_rad_isotope_matrix#",
                _ => null
            };
            if (prefix == null) return 0;
            int count = 0;
            for (int i = 0; i < _unlockedKeystones.Count; i++)
            {
                if (_unlockedKeystones[i] != null && _unlockedKeystones[i].StartsWith(prefix, StringComparison.Ordinal))
                    count++;
            }
            return count;
        }

        public float SymbioticAmpMultiplier => 1.0f + 0.15f * GetBranchAmplificationStacks(EvolutionBranch.Symbiotic);
        public float SeismicAmpMultiplier => 1.0f + 0.15f * GetBranchAmplificationStacks(EvolutionBranch.Seismic);
        public float TechRadAmpMultiplier => 1.0f + 0.15f * GetBranchAmplificationStacks(EvolutionBranch.TechRadioactive);

        private readonly List<string> _unlockedKeystones = new List<string>(9);
        private readonly string[] _eraMutationIds = new string[3];
        private bool _pendingSecretFlightCelebration;
        public int SymbioticAffinity { get; private set; }
        public int SeismicAffinity { get; private set; }
        public int TechRadAffinity { get; private set; }
        public int TechAssimilationPoints { get; private set; }
        public EvolutionBranch LockedEvolutionBranch { get; private set; } = EvolutionBranch.None;
        public int MicroplasticsCollected { get; private set; }
        public int BroodAllyNutrientsCollected { get; private set; }
        public bool PathwaysTutorialShown { get; private set; }
        private int _allyHarvestCounter;
        private int _eraAllyAffinityGranted;
        private int _predatorHuntCounter;
        private int _eraPredatorAffinityGranted;
        private int _eraMicroplasticCounter;
        private int _eraMicroplasticAffinityGranted;
        public void MarkPathwaysTutorialShown() { PathwaysTutorialShown = true; }
        public IReadOnlyList<string> UnlockedKeystones => _unlockedKeystones;

        public int PathwayMutationCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < _unlockedKeystones.Count; i++)
                {
                    KeystoneDefinition kd = FindKeystone(_unlockedKeystones[i]);
                    if (kd == null || kd.IsGeneticAmplification) continue;
                    if (LockedEvolutionBranch == EvolutionBranch.None || kd.Branch == LockedEvolutionBranch)
                        count++;
                }
                return count;
            }
        }

        public bool HasAllThreePathwayMutations => PathwayMutationCount >= 3;

        public string GetMutationIdForEra(int eraIndex)
        {
            int idx = Mathf.Clamp(eraIndex - 1, 0, 2);
            if (!string.IsNullOrEmpty(_eraMutationIds[idx]))
                return _eraMutationIds[idx];

            // Fallback determinista para saves antiguos o mutaciones asignadas via dev
            var coreIds = new List<string>(3);
            for (int i = 0; i < _unlockedKeystones.Count; i++)
            {
                KeystoneDefinition kd = FindKeystone(_unlockedKeystones[i]);
                if (kd == null || kd.IsGeneticAmplification) continue;
                coreIds.Add(_unlockedKeystones[i]);
            }
            return idx < coreIds.Count ? coreIds[idx] : string.Empty;
        }

        public List<string> ExportEraMutationIds()
        {
            return new List<string>
            {
                _eraMutationIds[0] ?? string.Empty,
                _eraMutationIds[1] ?? string.Empty,
                _eraMutationIds[2] ?? string.Empty
            };
        }

        public void SetEraMutationIds(List<string> ids)
        {
            for (int i = 0; i < 3; i++)
                _eraMutationIds[i] = (ids != null && i < ids.Count && !string.IsNullOrEmpty(ids[i])) ? ids[i] : string.Empty;
        }

        public List<string> GetMaxedSkillLabelsForScale(int scaleIndex)
        {
            var labels = new List<string>(9);
            int sIdx = Mathf.Clamp(scaleIndex, 1, 3);
            EraRuntimeState st = GetEraState(sIdx);
            for (int i = 0; i < branches.Count; i++)
            {
                UpgradeBranchDefinition def = branches[i];
                if (def == null) continue;
                int cap = Mathf.Min(def.maxLevel, MaxPassiveBranchLevel);
                if (GetLevelForScale(sIdx, def.id) >= cap)
                    labels.Add(def.GetDisplayName(sIdx));
            }
            if (Mathf.Clamp(st.dashAbilityLevel, 1, MaxAbilityLevel) >= MaxAbilityLevel)
                labels.Add(LocalizationManager.Get(sIdx >= 3 ? "era4.skill.dash_e3" : "era4.skill.dash"));
            if (sIdx >= 2 && Mathf.Clamp(st.vortexAbilityLevel, 1, MaxAbilityLevel) >= MaxAbilityLevel)
                labels.Add(LocalizationManager.Get("era4.skill.space"));
            if (sIdx >= 3 && Mathf.Clamp(st.leapAbilityLevel, 1, MaxAbilityLevel) >= MaxAbilityLevel)
                labels.Add(LocalizationManager.Get("era4.skill.leap"));
            return labels;
        }

        public int GetMaxedPassiveCountForScale(int scaleIndex)
        {
            int count = 0;
            int sIdx = Mathf.Clamp(scaleIndex, 1, 3);
            for (int i = 0; i < branches.Count; i++)
            {
                UpgradeBranchDefinition def = branches[i];
                if (def == null) continue;
                if (GetLevelForScale(sIdx, def.id) >= Mathf.Min(def.maxLevel, MaxPassiveBranchLevel))
                    count++;
            }
            return count;
        }

        public int GetMaxedActiveCountForScale(int scaleIndex)
        {
            int sIdx = Mathf.Clamp(scaleIndex, 1, 3);
            EraRuntimeState st = GetEraState(sIdx);
            int count = 0;
            if (Mathf.Clamp(st.dashAbilityLevel, 1, MaxAbilityLevel) >= MaxAbilityLevel) count++;
            if (sIdx >= 2 && Mathf.Clamp(st.vortexAbilityLevel, 1, MaxAbilityLevel) >= MaxAbilityLevel) count++;
            if (sIdx >= 3 && Mathf.Clamp(st.leapAbilityLevel, 1, MaxAbilityLevel) >= MaxAbilityLevel) count++;
            return count;
        }

        // Propiedades de compatibilidad (Sellos eliminados en v2.0)
        public bool Era1Mastery100 => false;
        public bool Era2Mastery100 => false;
        public bool Era3Mastery100 => false;
        public int Era1MaxedBranches { get; private set; }
        public int Era2MaxedBranches { get; private set; }
        public int Era3MaxedBranches => Mathf.Clamp(GetMaxedPassiveCountForScale(3), 0, TotalBranches);
        public bool HasEra3FinalForm => CurrentScaleIndex >= 3 && CurrentTaxonomicStage >= 3;
        public bool HasEra3ThirdMutation => PathwayMutationCount >= 3;
        public bool HasAll6BranchesInAll3Eras =>
            Era1MaxedBranches >= TotalBranches
            && Era2MaxedBranches >= TotalBranches
            && Era3MaxedBranches >= TotalBranches;
        private bool _secretFlightUnlocked;
        public bool ApexFlightUnlocked => _secretFlightUnlocked;
        public bool SecretFlightUnlocked => _secretFlightUnlocked;
        public bool Era3ClimaxSeen { get; private set; }
        public void MarkEra3ClimaxSeen() => Era3ClimaxSeen = true;
        public float AscensionStayElapsedSeconds { get; private set; }
        public event Action<int> TechAssimilationMilestoneReached;

        public void CaptureEraMaxedBranchesOnAscension(int completedEraScaleIndex)
        {
            int maxed = Mathf.Clamp(GetMaxedPassiveCountForScale(completedEraScaleIndex), 0, TotalBranches);
            if (completedEraScaleIndex == 1)
                Era1MaxedBranches = Mathf.Max(Era1MaxedBranches, maxed);
            else if (completedEraScaleIndex == 2)
                Era2MaxedBranches = Mathf.Max(Era2MaxedBranches, maxed);
            GenomeUpdated?.Invoke();
            EconomyUpdated?.Invoke();
        }

        public void SetEraMaxedBranches(int era1, int era2)
        {
            Era1MaxedBranches = Mathf.Clamp(era1, 0, TotalBranches);
            Era2MaxedBranches = Mathf.Clamp(era2, 0, TotalBranches);
            GenomeUpdated?.Invoke();
            EconomyUpdated?.Invoke();
        }

        public bool EvaluateSecretFormUnlockOnClimax()
        {
            if (_secretFlightUnlocked) return true;
            if (!HasAll6BranchesInAll3Eras) return false;
            return UnlockApexFlightInternal(deferEvent: false);
        }

        public bool TryUnlockSecretFormLiveAfterClimax(bool deferCelebrationEvent = false)
        {
            if (!Era3ClimaxSeen || _secretFlightUnlocked || !HasAll6BranchesInAll3Eras)
                return false;
            return UnlockApexFlightInternal(deferEvent: deferCelebrationEvent);
        }

        public void FlushPendingSecretFlightCelebration()
        {
            if (!_pendingSecretFlightCelebration) return;
            _pendingSecretFlightCelebration = false;
            ApexFlightLineageUnlocked?.Invoke();
        }

        public void UnlockApexFlightFromEra3Climax(bool forceDev = false)
        {
            if (_secretFlightUnlocked) return;
            if (!forceDev && !HasAll6BranchesInAll3Eras) return;
            UnlockApexFlightInternal(deferEvent: false);
        }

        private bool UnlockApexFlightInternal(bool deferEvent)
        {
            if (_secretFlightUnlocked) return false;
            _secretFlightUnlocked = true;
            BiologicalCodex.Discover("s3_winged_apex");
            if (deferEvent)
                _pendingSecretFlightCelebration = true;
            else
                ApexFlightLineageUnlocked?.Invoke();
            GenomeUpdated?.Invoke();
            EconomyUpdated?.Invoke();
            return true;
        }

        private void ResetEraAffinityCounters()
        {
            _allyHarvestCounter = 0;
            _eraAllyAffinityGranted = 0;
            _predatorHuntCounter = 0;
            _eraPredatorAffinityGranted = 0;
            _eraMicroplasticCounter = 0;
            _eraMicroplasticAffinityGranted = 0;
        }

        public float RadiationMitigationFactor
        {
            get
            {
                if (CurrentScaleIndex >= 3 && Primordia.Player.PlayerOrganismController.ResolveEra3Pathway(this) == EvolutionBranch.TechRadioactive)
                    return 1.0f;
                int radKs = 0;
                for (int i = 0; i < _unlockedKeystones.Count; i++)
                {
                    KeystoneDefinition kd = FindKeystone(_unlockedKeystones[i]);
                    if (kd != null && kd.Branch == EvolutionBranch.TechRadioactive)
                        radKs++;
                }
                float domBonus = DominantBranch == EvolutionBranch.TechRadioactive ? 0.25f : 0f;
                return Mathf.Clamp(ResistanceFactor * 0.50f + domBonus + radKs * 0.12f, 0f, 0.75f);
            }
        }

        public int EraSymbioticSkillsMastered =>
            (GetLevel(UpgradeBranchId.Fecundity) >= MaxPassiveBranchLevel ? 1 : 0) +
            (GetLevel(UpgradeBranchId.SymbioticColony) >= MaxPassiveBranchLevel ? 1 : 0);
        public int EraPredatorySkillsMastered =>
            (GetLevel(UpgradeBranchId.Motility) >= MaxPassiveBranchLevel ? 1 : 0) +
            (GetLevel(UpgradeBranchId.Metabolism) >= MaxPassiveBranchLevel ? 1 : 0);
        public int EraBiomechSkillsMastered =>
            (GetLevel(UpgradeBranchId.Resistance) >= MaxPassiveBranchLevel ? 1 : 0) +
            (GetLevel(UpgradeBranchId.Chemotaxis) >= MaxPassiveBranchLevel ? 1 : 0);
        public int EraAllyHarvestProgress => _eraAllyAffinityGranted >= 2 ? AllyHarvestAffinityThreshold : (_allyHarvestCounter % AllyHarvestAffinityThreshold);
        public int EraPredatorHuntProgress => _eraPredatorAffinityGranted >= 2 ? 3 : (_predatorHuntCounter % 3);
        public int EraMicroplasticProgress => _eraMicroplasticAffinityGranted >= 2 ? 4 : (_eraMicroplasticCounter % 4);
        public int EraAllyAffinityGranted => _eraAllyAffinityGranted;
        public int EraPredatorAffinityGranted => _eraPredatorAffinityGranted;
        public int EraMicroplasticAffinityGranted => _eraMicroplasticAffinityGranted;
        public int Era3RadShardProgress => TechAssimilationPoints % 5;
        public bool CanOpenEra3FinalBifurcation =>
            CurrentScaleIndex >= 3 && EraLevel >= AscensionTargetLevel && PathwayMutationCount < 3 && HasAvailableKeystoneChoices(3);

        public void AddTechAssimilation(int delta = 1)
        {
            if (delta <= 0) return;
            for (int i = 0; i < delta; i++)
            {
                TechAssimilationPoints++;
                if (CurrentScaleIndex >= 3 && TechAssimilationPoints % 5 == 0)
                    AddBranchAffinity(EvolutionBranch.TechRadioactive, 1, LocalizationManager.Format("toast.affinity.radiation", 5, 5));
                if (TechAssimilationPoints == 10 || TechAssimilationPoints == 25)
                    TechAssimilationMilestoneReached?.Invoke(TechAssimilationPoints);
            }
            GenomeUpdated?.Invoke();
            EconomyUpdated?.Invoke();
        }

        public void ApplyRadiationBiomassDrain(double amount)
        {
            if (amount <= 0.0 || Biomass <= 1.0) return;
            Biomass = System.Math.Max(1.0, Biomass - amount);
            EconomyUpdated?.Invoke();
        }

        public float AscensionPressureMultiplier
        {
            get
            {
                if (!CanAscendNextEra || AscensionStayElapsedSeconds < 20f)
                    return 1.0f;
                return Mathf.Lerp(1.15f, 1.25f, Mathf.Clamp01((AscensionStayElapsedSeconds - 20f) / 60f));
            }
        }

        public void SetAscensionStayElapsedDebug(float seconds)
        {
            AscensionStayElapsedSeconds = Mathf.Max(0f, seconds);
        }

        public EvolutionBranch DominantBranch
        {
            get
            {
                if (ApexFlightUnlocked)
                    return EvolutionBranch.ApexAerial;
                if (LockedEvolutionBranch != EvolutionBranch.None)
                    return LockedEvolutionBranch;
                int max = Mathf.Max(SymbioticAffinity, Mathf.Max(SeismicAffinity, TechRadAffinity));
                if (max < 2)
                    return EvolutionBranch.None;
                // Desempate determinista: TechRadioactive > Seismic > Symbiotic
                if (TechRadAffinity == max) return EvolutionBranch.TechRadioactive;
                if (SeismicAffinity == max) return EvolutionBranch.Seismic;
                return EvolutionBranch.Symbiotic;
            }
        }

        public void AddBranchAffinity(EvolutionBranch branch, int delta = 1, string reason = null)
        {
            if (delta <= 0) return;
            switch (branch)
            {
                case EvolutionBranch.Symbiotic: SymbioticAffinity += delta; break;
                case EvolutionBranch.Seismic: SeismicAffinity += delta; break;
                case EvolutionBranch.TechRadioactive: TechRadAffinity += delta; break;
                default: return;
            }
            if (!string.IsNullOrEmpty(reason))
                AffinityGained?.Invoke(branch, delta, reason);
            GenomeUpdated?.Invoke();
            EconomyUpdated?.Invoke();
        }

        public bool RecordMicroplasticCollected(Vector3 worldPos)
        {
            MicroplasticsCollected++;
            CollectResource(2, worldPos, collectedByPlayer: true, extraMultiplier: 1.4, isColossalSource: false);
            bool affinityGained = false;
            if (CurrentScaleIndex <= 2)
            {
                _eraMicroplasticCounter++;
                if (_eraMicroplasticCounter % 4 == 0 && _eraMicroplasticAffinityGranted < 2)
                {
                    _eraMicroplasticAffinityGranted++;
                    AddBranchAffinity(EvolutionBranch.TechRadioactive, 1, LocalizationManager.Format("toast.affinity.microplastics", 4, 4));
                    affinityGained = true;
                }
            }
            GenomeUpdated?.Invoke();
            EconomyUpdated?.Invoke();
            return affinityGained;
        }

        public void RecordMotherNodePurifiedAffinity(int awakeCount, int totalNodes)
        {
            AddBranchAffinity(EvolutionBranch.Symbiotic, 1, LocalizationManager.Format("toast.affinity.mother_node", awakeCount, Mathf.Max(1, totalNodes)));
        }

        public void RecordPredatorDevouredAffinity()
        {
            _predatorHuntCounter++;
            if (_predatorHuntCounter % 3 == 0 && _eraPredatorAffinityGranted < 2)
            {
                _eraPredatorAffinityGranted++;
                AddBranchAffinity(EvolutionBranch.Seismic, 1, LocalizationManager.Format("toast.affinity.hunts", 3, 3));
            }
        }

        public void RecordColossusDefeatedAffinity()
        {
            AddBranchAffinity(EvolutionBranch.Seismic, 2, LocalizationManager.Get("toast.affinity.colossus"));
        }

        public bool HasAnyEligibleEvolutionBranch()
        {
            return CanChooseEvolutionBranch(EvolutionBranch.Symbiotic)
                || CanChooseEvolutionBranch(EvolutionBranch.Seismic)
                || CanChooseEvolutionBranch(EvolutionBranch.TechRadioactive);
        }

        public int GetMinBranchAffinityThreshold(int scaleIndex) => scaleIndex <= 1 ? 3 : (scaleIndex == 2 ? 6 : 9);

        public int GetMaxAffinity() => Mathf.Max(SymbioticAffinity, Mathf.Max(SeismicAffinity, TechRadAffinity));

        public bool CanChooseEvolutionBranch(EvolutionBranch branch)
        {
            if (branch != EvolutionBranch.Symbiotic && branch != EvolutionBranch.Seismic && branch != EvolutionBranch.TechRadioactive)
                return false;
            int minReq = GetMinBranchAffinityThreshold(CurrentScaleIndex);
            int aff = GetAffinity(branch);
            if (LockedEvolutionBranch != EvolutionBranch.None)
                return branch == LockedEvolutionBranch && aff >= minReq;
            if (aff < minReq)
                return false;
            return aff == GetMaxAffinity();
        }

        public string GetBranchUnlockRequirementText(EvolutionBranch branch)
        {
            int minReq = GetMinBranchAffinityThreshold(CurrentScaleIndex);
            int aff = GetAffinity(branch);
            if (LockedEvolutionBranch != EvolutionBranch.None)
            {
                if (branch != LockedEvolutionBranch)
                {
                    string lockedName = GetBranchShortLabel(LockedEvolutionBranch);
                    return LocalizationManager.Format("keystone.lock.sealed", lockedName);
                }
                if (aff >= minReq)
                    return LocalizationManager.Get("keystone.state.active_definitive");
                string defKey = branch switch
                {
                    EvolutionBranch.Symbiotic => CurrentScaleIndex >= 3 ? "keystone.lock.cultivate_sym_e3" : "keystone.lock.cultivate_sym",
                    EvolutionBranch.Seismic => "keystone.lock.cultivate_sei",
                    EvolutionBranch.TechRadioactive => CurrentScaleIndex >= 3 ? "keystone.lock.cultivate_bio_e3" : "keystone.lock.cultivate_bio",
                    _ => "keystone.lock.cultivate_sym"
                };
                return LocalizationManager.Get(defKey);
            }

            int maxAff = GetMaxAffinity();
            if (aff < minReq)
            {
                string key = branch switch
                {
                    EvolutionBranch.Symbiotic => CurrentScaleIndex >= 3 ? "keystone.lock.cultivate_sym_e3" : "keystone.lock.cultivate_sym",
                    EvolutionBranch.Seismic => "keystone.lock.cultivate_sei",
                    EvolutionBranch.TechRadioactive => CurrentScaleIndex >= 3 ? "keystone.lock.cultivate_bio_e3" : "keystone.lock.cultivate_bio",
                    _ => "keystone.lock.cultivate_sym"
                };
                return LocalizationManager.Get(key);
            }
            if (aff < maxAff)
                return LocalizationManager.Get("keystone.lock.behind");
            return LocalizationManager.Get("keystone.state.ready");
        }

        private string GetBranchShortLabel(EvolutionBranch branch)
        {
            return branch switch
            {
                EvolutionBranch.Symbiotic => LocalizationManager.Get("keystone.path.symbiotic"),
                EvolutionBranch.Seismic => LocalizationManager.Get("keystone.path.seismic"),
                EvolutionBranch.TechRadioactive => LocalizationManager.Get(CurrentScaleIndex >= 3 ? "keystone.path.techrad" : "keystone.path.techrad_early"),
                EvolutionBranch.ApexAerial => LocalizationManager.Get("keystone.path.apex"),
                _ => LocalizationManager.Get("keystone.path.base")
            };
        }

        public static Color GetBranchAccentColor(EvolutionBranch branch)
        {
            return branch switch
            {
                EvolutionBranch.Symbiotic => new Color(0.12f, 0.88f, 0.83f, 1f),
                EvolutionBranch.Seismic => new Color(0.851f, 0.325f, 0.310f, 1f),
                EvolutionBranch.TechRadioactive => new Color(0.42f, 1.00f, 0.22f, 1f),
                EvolutionBranch.ApexAerial => new Color(1.00f, 0.82f, 0.40f, 1f),
                _ => new Color(0.70f, 0.82f, 0.88f, 1f)
            };
        }

        public static string GetBranchDisplayName(EvolutionBranch branch, int scaleIndex)
        {
            return branch switch
            {
                EvolutionBranch.Symbiotic => LocalizationManager.Get("branch.lineage.symbiotic"),
                EvolutionBranch.Seismic => LocalizationManager.Get("branch.lineage.seismic"),
                EvolutionBranch.TechRadioactive => LocalizationManager.Get(scaleIndex >= 3 ? "branch.lineage.techrad" : "branch.lineage.techrad_early"),
                EvolutionBranch.ApexAerial => LocalizationManager.Get("branch.lineage.apex_aerial"),
                _ => LocalizationManager.Get("branch.lineage.none")
            };
        }

        public static KeystoneDefinition FindKeystone(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            int hashIdx = id.IndexOf('#');
            string baseId = hashIdx >= 0 ? id.Substring(0, hashIdx) : id;
            for (int i = 0; i < KeystoneCatalog.Length; i++)
            {
                if (KeystoneCatalog[i].Id == baseId)
                    return KeystoneCatalog[i];
            }
            for (int i = 0; i < GeneticAmplifications.Length; i++)
            {
                if (GeneticAmplifications[i].Id == baseId)
                    return GeneticAmplifications[i];
            }
            return null;
        }

        public bool HasKeystone(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            return _unlockedKeystones.Contains(id);
        }

        public int GetAffinity(EvolutionBranch branch)
        {
            return branch switch
            {
                EvolutionBranch.Symbiotic => SymbioticAffinity,
                EvolutionBranch.Seismic => SeismicAffinity,
                EvolutionBranch.TechRadioactive => TechRadAffinity,
                _ => 0
            };
        }

        public bool TryUnlockKeystone(string id)
        {
            KeystoneDefinition def = FindKeystone(id);
            if (def == null)
                return false;
            if (!CanChooseEvolutionBranch(def.Branch))
                return false;

            if (def.IsGeneticAmplification)
            {
                int nextStack = GetBranchAmplificationStacks(def.Branch) + 1;
                string stackId = $"{def.Id}#{nextStack}";
                _unlockedKeystones.Add(stackId);
                AddBranchAffinity(def.Branch, 1, LocalizationManager.Get(def.TitleKey));
            }
            else
            {
                if (_unlockedKeystones.Contains(id))
                    return false;
                _unlockedKeystones.Add(id);
                int eraSlot = Mathf.Clamp(CurrentScaleIndex - 1, 0, 2);
                if (string.IsNullOrEmpty(_eraMutationIds[eraSlot]))
                {
                    _eraMutationIds[eraSlot] = id;
                }
                else
                {
                    for (int s = 0; s < 3; s++)
                    {
                        if (string.IsNullOrEmpty(_eraMutationIds[s]))
                        {
                            _eraMutationIds[s] = id;
                            break;
                        }
                    }
                }
            }
            if (LockedEvolutionBranch == EvolutionBranch.None)
                LockedEvolutionBranch = def.Branch;
            bool deferSecretToast = PrimordiaGameController.Instance != null && PrimordiaGameController.Instance.Mode == PrimordiaMode.KeystoneChoice;
            TryUnlockSecretFormLiveAfterClimax(deferSecretToast);
            KeystoneUnlocked?.Invoke(def);
            GenomeUpdated?.Invoke();
            EconomyUpdated?.Invoke();
            return true;
        }

        public List<KeystoneDefinition> GetAvailableKeystoneChoices(int scaleIndex)
        {
            int era = Mathf.Clamp(scaleIndex, 1, 3);
            var choices = new List<KeystoneDefinition>(3);
            EvolutionBranch[] mainBranches = { EvolutionBranch.Symbiotic, EvolutionBranch.Seismic, EvolutionBranch.TechRadioactive };

            for (int b = 0; b < mainBranches.Length; b++)
            {
                EvolutionBranch br = mainBranches[b];
                KeystoneDefinition exactMatch = null;
                KeystoneDefinition fallback = null;
                for (int i = 0; i < KeystoneCatalog.Length; i++)
                {
                    KeystoneDefinition kd = KeystoneCatalog[i];
                    if (kd.Branch != br || _unlockedKeystones.Contains(kd.Id)) continue;
                    if (kd.MinEra == era)
                    {
                        exactMatch = kd;
                        break;
                    }
                    if (kd.MinEra < era && (fallback == null || kd.MinEra > fallback.MinEra))
                        fallback = kd;
                }
                KeystoneDefinition picked = exactMatch ?? fallback;
                if (picked == null && b < GeneticAmplifications.Length)
                    picked = GeneticAmplifications[b];
                if (picked != null)
                    choices.Add(picked);
            }
            return choices;
        }

        public bool HasAvailableKeystoneChoices(int scaleIndex) => GetAvailableKeystoneChoices(scaleIndex).Count > 0;

        // Stub de compatibilidad: el sistema de Sellos de Maestría fue eliminado en v2.0
        public bool EvaluateAndRecordMasterySealForScale(int scaleIndex) => false;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        public void SetDevDominantBranch(EvolutionBranch branch, int minTechAssimilation = 0)
        {
            if (branch == EvolutionBranch.Symbiotic)
            {
                SymbioticAffinity = 8;
                SeismicAffinity = 0;
                TechRadAffinity = 0;
                LockedEvolutionBranch = EvolutionBranch.Symbiotic;
            }
            else if (branch == EvolutionBranch.Seismic)
            {
                SymbioticAffinity = 0;
                SeismicAffinity = 8;
                TechRadAffinity = 0;
                LockedEvolutionBranch = EvolutionBranch.Seismic;
            }
            else if (branch == EvolutionBranch.TechRadioactive)
            {
                SymbioticAffinity = 0;
                SeismicAffinity = 0;
                TechRadAffinity = 8;
                LockedEvolutionBranch = EvolutionBranch.TechRadioactive;
                if (TechAssimilationPoints < minTechAssimilation)
                    TechAssimilationPoints = minTechAssimilation;
            }
            else if (branch == EvolutionBranch.None)
            {
                LockedEvolutionBranch = EvolutionBranch.None;
            }
            GenomeUpdated?.Invoke();
            EconomyUpdated?.Invoke();
        }

        public void AddDevMicroplastics(int count)
        {
            if (count <= 0) return;
            for (int i = 0; i < count; i++)
            {
                MicroplasticsCollected++;
                if (CurrentScaleIndex <= 2)
                {
                    _eraMicroplasticCounter++;
                    if (_eraMicroplasticCounter % 4 == 0 && _eraMicroplasticAffinityGranted < 2)
                    {
                        _eraMicroplasticAffinityGranted++;
                        AddBranchAffinity(EvolutionBranch.TechRadioactive, 1, LocalizationManager.Format("toast.affinity.microplastics", 4, 4));
                    }
                }
            }
            GenomeUpdated?.Invoke();
            EconomyUpdated?.Invoke();
        }

        public void SetDevSecretFlightEnabled(bool enabled)
        {
            _secretFlightUnlocked = enabled;
            if (enabled)
                ApexFlightLineageUnlocked?.Invoke();
            GenomeUpdated?.Invoke();
            EconomyUpdated?.Invoke();
        }

        public void AddDevPendingSkillPoints(int points)
        {
            if (points <= 0) return;
            EraRuntimeState st = GetEraState(CurrentScaleIndex);
            st.skillPoints += points;
            GenomeUpdated?.Invoke();
            EconomyUpdated?.Invoke();
        }

        public void SetDevEraStageAndLevel(int targetStage, int targetEraLevel)
        {
            int clampedStage = Mathf.Clamp(targetStage, 0, 3);
            int clampedLevel = Mathf.Max(1, targetEraLevel);
            EraRuntimeState st = GetEraState(CurrentScaleIndex);
            st.eraLevel = clampedLevel;
            st.levelXp = 0.0;
            // Sincronizar highestTaxon y highestMilestone silenciosamente sin disparar modales ni perder progresion de afinidad
            st.highestTaxon = Mathf.Max(st.highestTaxon, clampedStage);
            st.highestMilestone = Mathf.Max(st.highestMilestone, ComputeMilestoneTierForLevel(clampedLevel));
            for (int i = 0; i <= clampedStage; i++)
                BiologicalCodex.Discover(GetSpeciesCodexId(CurrentScaleIndex, i));
            // Mantener CurrentTaxonomicStage alineado exactamente con targetEraLevel (1/6/12/17 -> Stage 0/1/2/3)
            SanitizePendingSkillPointsForScale(CurrentScaleIndex);
            GenomeUpdated?.Invoke();
            EconomyUpdated?.Invoke();
        }
#endif

        public void ApplyLoadedGenomeState(int symAff, int seiAff, int radAff, List<string> keystones, bool e1Seal, bool e2Seal, bool e3Seal, int techAssimilation = 0, bool secretFlightUnlocked = false, bool era3ClimaxSeen = false, int lockedEvolutionBranch = 0, int microplasticsCollected = 0, bool pathwaysTutorialShown = false, int broodAllyNutrientsCollected = 0)
        {
            SymbioticAffinity = Mathf.Max(0, symAff);
            SeismicAffinity = Mathf.Max(0, seiAff);
            TechRadAffinity = Mathf.Max(0, radAff);
            TechAssimilationPoints = Mathf.Max(0, techAssimilation);
            MicroplasticsCollected = Mathf.Max(0, microplasticsCollected);
            BroodAllyNutrientsCollected = Mathf.Max(0, broodAllyNutrientsCollected);
            PathwaysTutorialShown = pathwaysTutorialShown;
            ResetEraAffinityCounters();
            _unlockedKeystones.Clear();
            if (keystones != null)
            {
                for (int i = 0; i < keystones.Count; i++)
                {
                    string kid = keystones[i];
                    if (FindKeystone(kid) != null && !_unlockedKeystones.Contains(kid))
                        _unlockedKeystones.Add(kid);
                }
            }
            if (lockedEvolutionBranch >= (int)EvolutionBranch.Symbiotic && lockedEvolutionBranch <= (int)EvolutionBranch.TechRadioactive)
                LockedEvolutionBranch = (EvolutionBranch)lockedEvolutionBranch;
            else if (_unlockedKeystones.Count > 0)
            {
                KeystoneDefinition first = FindKeystone(_unlockedKeystones[0]);
                LockedEvolutionBranch = first != null ? first.Branch : EvolutionBranch.None;
            }
            else
            {
                LockedEvolutionBranch = EvolutionBranch.None;
            }
            if (CurrentScaleIndex >= 2 && LockedEvolutionBranch == EvolutionBranch.None)
            {
                int maxAff = Mathf.Max(SymbioticAffinity, Mathf.Max(SeismicAffinity, TechRadAffinity));
                if (maxAff > 0)
                {
                    if (TechRadAffinity == maxAff) LockedEvolutionBranch = EvolutionBranch.TechRadioactive;
                    else if (SeismicAffinity == maxAff) LockedEvolutionBranch = EvolutionBranch.Seismic;
                    else LockedEvolutionBranch = EvolutionBranch.Symbiotic;
                }
                else
                {
                    LockedEvolutionBranch = EvolutionBranch.Symbiotic;
                }
            }
            _secretFlightUnlocked = secretFlightUnlocked;
            if (_secretFlightUnlocked)
                BiologicalCodex.Discover("s3_winged_apex");
            Era3ClimaxSeen = era3ClimaxSeen;
            _pendingSecretFlightCelebration = false;
            GenomeUpdated?.Invoke();
            EconomyUpdated?.Invoke();
        }

        public List<string> ExportUnlockedKeystones() => new List<string>(_unlockedKeystones);

        public EraRuntimeState GetEraState(int scaleIndex)
        {
            int key = Mathf.Max(1, scaleIndex);
            if (!_eraStates.TryGetValue(key, out EraRuntimeState st))
            {
                st = new EraRuntimeState
                {
                    scaleIndex = key,
                    eraLevel = 1,
                    displayLevelOffset = 0,
                    displayOffsetInitialized = key == 1
                };
                _eraStates[key] = st;
            }
            return st;
        }

        private EraRuntimeState ActiveState => GetEraState(CurrentScaleIndex);

        public int EraLocalLevel => ActiveState.eraLevel;
        public int EraLevel => EraLocalLevel;
        public int DisplayLevel => ActiveState.displayLevelOffset + ActiveState.eraLevel;
        public int GetDisplayLevelForScale(int scaleIndex)
        {
            EraRuntimeState st = GetEraState(scaleIndex);
            return st.displayLevelOffset + st.eraLevel;
        }
        public int Scale2DisplayLevelOffset => GetEraState(2).displayLevelOffset;
        public bool Scale2DisplayOffsetInitialized => GetEraState(2).displayOffsetInitialized;
        public float CurrentEraElapsedSeconds => ActiveState.eraElapsedSeconds;
        public double CurrentLevelXp => ActiveState.levelXp;
        public double CurrentLevelXpRequired => GetXpRequiredForNextLevel(CurrentScaleIndex, EraLevel);
        public float CurrentLevelXpNormalized => Mathf.Clamp01((float)(CurrentLevelXp / Math.Max(1.0, CurrentLevelXpRequired)));
        public int PendingSkillPoints => ActiveState.skillPoints;
        public int UpgradeablePassiveBranchCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < branches.Count; i++)
                {
                    UpgradeBranchDefinition def = branches[i];
                    if (def != null && GetLevel(def.id) < Mathf.Min(def.maxLevel, MaxPassiveBranchLevel))
                        count++;
                }
                return count;
            }
        }
        public bool HasAnyUpgradeablePassiveBranch => UpgradeablePassiveBranchCount > 0;
        public bool HasPendingSkillPoints => PendingSkillPoints > 0 && HasAnyUpgradeablePassiveBranch;
        public IReadOnlyList<string> LockedPendingOfferKeys => ActiveState.pendingOfferKeys;

        private int GetRemainingPassiveLevelsForScale(int scaleIndex)
        {
            int remaining = 0;
            for (int i = 0; i < branches.Count; i++)
            {
                UpgradeBranchDefinition def = branches[i];
                if (def == null) continue;
                int cap = Mathf.Min(def.maxLevel, MaxPassiveBranchLevel);
                int lvl = GetLevelForScale(scaleIndex, def.id);
                if (lvl < cap)
                    remaining += cap - lvl;
            }
            return remaining;
        }

        public void SanitizePendingSkillPointsForScale(int scaleIndex)
        {
            EraRuntimeState st = GetEraState(scaleIndex);
            int remaining = GetRemainingPassiveLevelsForScale(scaleIndex);
            if (remaining <= 0)
            {
                st.skillPoints = 0;
                st.pendingOfferKeys?.Clear();
            }
            else if (st.skillPoints > remaining)
            {
                st.skillPoints = remaining;
            }
        }

        public int GetOverflowStacks(OverflowBonusId id)
        {
            int idx = (int)id;
            if (idx < 0 || idx >= TotalOverflowBonuses) return 0;
            return ActiveState.overflowStacks[idx];
        }

        public int TotalOverflowStacksInScale
        {
            get
            {
                int[] arr = ActiveState.overflowStacks;
                int sum = 0;
                for (int i = 0; i < TotalOverflowBonuses; i++) sum += arr[i];
                return sum;
            }
        }

        public bool TryUpgradeDash() => TrySpendSkillPointOnDash();

        public bool TryUpgradeVortex() => TrySpendSkillPointOnVortex();

        public bool GrantMutagenicDashUpgrade()
        {
            if (DashAbilityLevel >= MaxAbilityLevel) return false;
            DashAbilityLevel++;
            AbilityUpgraded?.Invoke(false, DashAbilityLevel);
            ActiveAbilityUpgraded?.Invoke(0, DashAbilityLevel);
            EconomyUpdated?.Invoke();
            return true;
        }

        public bool GrantMutagenicVortexUpgrade()
        {
            if (CurrentScaleIndex < 2 || VortexAbilityLevel >= MaxAbilityLevel) return false;
            VortexAbilityLevel++;
            AbilityUpgraded?.Invoke(true, VortexAbilityLevel);
            ActiveAbilityUpgraded?.Invoke(1, VortexAbilityLevel);
            EconomyUpdated?.Invoke();
            return true;
        }

        public bool GrantMutagenicLeapUpgrade()
        {
            if (CurrentScaleIndex < 3 || LeapAbilityLevel >= MaxAbilityLevel) return false;
            LeapAbilityLevel++;
            ActiveAbilityUpgraded?.Invoke(2, LeapAbilityLevel);
            EconomyUpdated?.Invoke();
            return true;
        }

        public void GrantMutagenicMaxFallbackReward()
        {
            double xpBurst = Math.Max(40.0, CurrentLevelXpRequired * 0.45);
            _flowCharge = 1.0f;
            _flowWindowRemaining = FlowWindowSeconds;
            Biomass += xpBurst;
            TotalBiomass += xpBurst;
            AddXpInternal(xpBurst, triggerModal: true);
            RecordAdaptiveXp(xpBurst);
            EconomyUpdated?.Invoke();
        }

        public bool TrySpendSkillPointOnDash()
        {
            if (DashAbilityLevel >= MaxAbilityLevel || PendingSkillPoints <= 0) return false;
            ConsumeSkillPoint();
            ClearPendingOfferLock();
            DashAbilityLevel++;
            AbilityUpgraded?.Invoke(false, DashAbilityLevel);
            EconomyUpdated?.Invoke();
            return true;
        }

        public bool TrySpendSkillPointOnVortex()
        {
            if (CurrentScaleIndex < 2 || VortexAbilityLevel >= MaxAbilityLevel || PendingSkillPoints <= 0) return false;
            ConsumeSkillPoint();
            ClearPendingOfferLock();
            VortexAbilityLevel++;
            AbilityUpgraded?.Invoke(true, VortexAbilityLevel);
            EconomyUpdated?.Invoke();
            return true;
        }

        private void ConsumeSkillPoint()
        {
            EraRuntimeState st = ActiveState;
            st.skillPoints = Math.Max(0, st.skillPoints - 1);
        }

        public void ClearPendingOfferLock()
        {
            ActiveState.pendingOfferKeys.Clear();
        }

        // Niveles por rama en la escala actual
        public int MotilityLevel => GetLevel(UpgradeBranchId.Motility);
        public int ChemotaxisLevel => GetLevel(UpgradeBranchId.Chemotaxis);
        public int MetabolismLevel => GetLevel(UpgradeBranchId.Metabolism);
        public int ResistanceLevel => GetLevel(UpgradeBranchId.Resistance);
        public int FecundityLevel => GetLevel(UpgradeBranchId.Fecundity);
        public int SymbioticColonyLevel => GetLevel(UpgradeBranchId.SymbioticColony);

        // Parametros fisicos reales aplicados al jugador y al escenario (ramas condensadas 0..5, ~20-25 min por Era)
        public float MoveSpeed
        {
            get
            {
                float baseSp = CurrentScaleIndex >= 3
                    ? 8.6f * (1f + MotilityLevel * 0.14f)
                    : (CurrentScaleIndex == 2 ? 7.8f : 6.0f) * (1f + MotilityLevel * 0.14f);
                int agi = GetOverflowStacks(OverflowBonusId.CellularAgility);
                return baseSp * (1f + agi * 0.04f) * ExternalSpeedMultiplier;
            }
        }

        public float AbsorptionRadius
        {
            get
            {
                float baseRadius = CurrentScaleIndex >= 3
                    ? 3.6f * (1f + ChemotaxisLevel * 0.24f)
                    : (CurrentScaleIndex == 2 ? 3.1f : 2.4f) * (1f + ChemotaxisLevel * 0.24f);
                if (HasMilestoneFlowVortex && IsHighFlow)
                    baseRadius *= 1.20f;
                int res = GetOverflowStacks(OverflowBonusId.ChemotacticResonance);
                return baseRadius * (1f + res * 0.05f);
            }
        }

        public float MagnetPullSpeed => 8.5f + ChemotaxisLevel * 2.25f;

        public double NodeYieldMultiplier => ComputeYieldMultiplier(MetabolismLevel, GetOverflowStacks(OverflowBonusId.MetabolicOverdrive)) * SymbioticAmpMultiplier;

        public float ToxicSpeedMultiplier => Mathf.Lerp(0.38f, 1.0f, ResistanceFactor);

        public float Tier3ChannelDelay => Mathf.Lerp(1.5f, 0.0f, Mathf.Clamp01(ResistanceLevel / 4f));

        public float ResistanceFactor => Mathf.Clamp01(ResistanceLevel / (float)MaxPassiveBranchLevel);

        public float PredatorLossReduction => Mathf.Clamp(ResistanceFactor * 0.55f + (SeismicAmpMultiplier - 1f) * 0.35f, 0f, 0.78f);

        public int AutoFecundityTiers => FecundityLevel >= 2 ? 0 : Mathf.Min(5, EraLevel / 4);
        public float AutoFecundityMultiplier => ComputeAutoFecundityMultiplier(FecundityLevel, EraLevel);
        public float EffectiveFecundityMultiplier => ComputeEffectiveFecundityMultiplier(FecundityLevel, EraLevel);

        public static float ComputeFecundityBranchMultiplier(int fecLevel)
        {
            int l = Mathf.Clamp(fecLevel, 0, MaxPassiveBranchLevel);
            // Escala condensada 0..5: 1.00x -> 1.18x -> 1.36x -> 1.54x -> 1.72x -> 1.90x
            return 1.0f + l * 0.18f;
        }

        public static float ComputeAutoFecundityMultiplier(int fecLevel, int eraLevel)
        {
            // Estrictamente desactivada cuando el jugador invierte >= 2 puntos en Fecundidad (1.00x, 0% extra)
            if (fecLevel >= 2) return 1.0f;
            int autoSteps = Mathf.Min(5, Mathf.Max(0, eraLevel) / 4);
            float safetyFloor = 1.0f + autoSteps * 0.10f;
            if (fecLevel <= 0) return safetyFloor;
            float branchMult = ComputeFecundityBranchMultiplier(fecLevel);
            return branchMult < safetyFloor ? (safetyFloor / branchMult) : 1.0f;
        }

        public static float ComputeEffectiveFecundityMultiplier(int fecLevel, int eraLevel)
        {
            return ComputeFecundityBranchMultiplier(fecLevel) * ComputeAutoFecundityMultiplier(fecLevel, eraLevel);
        }

        public static double ComputeYieldMultiplier(int metabolismLevel, int overflowStacks = 0)
        {
            int l = Mathf.Clamp(metabolismLevel, 0, MaxPassiveBranchLevel);
            // Escala condensada 0..5: 1.00x -> 1.17x -> 1.34x -> 1.51x -> 1.68x -> 1.85x
            double branchMult = 1.0 + l * 0.17;
            double overMult = 1.0 + Math.Max(0, overflowStacks) * 0.04;
            return branchMult * overMult;
        }

        public static int ComputeMaxActiveNodes(int eraIndex, int fecLevel, int eraLevel, float frenzyDensityMult = 1.0f, float adaptiveSupportMult = 1.0f)
        {
            float baseNodes = eraIndex >= 3 ? 16f : (eraIndex == 2 ? 48f : 42f);
            float effFec = ComputeEffectiveFecundityMultiplier(fecLevel, eraLevel);
            int normalCap = eraIndex >= 3 ? 32 : (eraIndex == 2 ? 98 : 88);
            int boostedCap = eraIndex >= 3 ? 44 : (eraIndex == 2 ? 132 : 118);
            int baseTarget = Mathf.Min(normalCap, Mathf.RoundToInt(baseNodes + Mathf.Max(0f, effFec - 1.0f) * (eraIndex >= 3 ? 11f : (eraIndex == 2 ? 38f : 34f))));
            float boost = Mathf.Max(1.0f, frenzyDensityMult) * Mathf.Max(1.0f, adaptiveSupportMult);
            return Mathf.Min(boostedCap, Mathf.RoundToInt(baseTarget * boost));
        }

        public static float ComputeNodeRespawnInterval(int eraIndex, int fecLevel, int eraLevel, float frenzyDensityMult = 1.0f, float adaptiveSupportMult = 1.0f)
        {
            float baseInt = eraIndex >= 3 ? 2.50f : (eraIndex == 2 ? 0.96f : 1.12f);
            float minInt = eraIndex >= 3 ? 1.15f : (eraIndex == 2 ? 0.36f : 0.42f);
            float effFec = ComputeEffectiveFecundityMultiplier(fecLevel, eraLevel);
            float mult = effFec * Mathf.Max(1.0f, frenzyDensityMult) * Mathf.Max(1.0f, adaptiveSupportMult);
            return Mathf.Max(minInt, baseInt / Mathf.Max(0.5f, mult));
        }

        public int MaxActiveNodes => ComputeMaxActiveNodes(CurrentScaleIndex, FecundityLevel, EraLevel, MutagenicFrenzyDensityMultiplier, 1.0f);

        public float NodeRespawnInterval => ComputeNodeRespawnInterval(CurrentScaleIndex, FecundityLevel, EraLevel, MutagenicFrenzyDensityMultiplier, 1.0f);

        public float HighTierBonusProbability =>
            Mathf.Clamp01(FecundityLevel / (float)MaxPassiveBranchLevel) * 0.14f +
            (CurrentScaleIndex >= 2 ? Mathf.Clamp01((EraLevel - 8) / 14f) * 0.10f : 0f);

        public static int ComputeNaturalSymbiontFloor(int eraIndex, int eraLevel)
        {
            if (eraIndex >= 3)
                return eraLevel >= 12 ? 2 : (eraLevel >= 6 ? 1 : 0);
            if (eraIndex == 2)
                return eraLevel >= 10 ? 3 : (eraLevel >= 3 ? 2 : 1);
            return eraLevel >= 12 ? 3 : (eraLevel >= 6 ? 2 : (eraLevel >= 3 ? 1 : 0));
        }

        public static double GetEra3CommonFoodXpMultiplier(int eraLevel)
        {
            if (eraLevel < 6) return 0.65;   // Forma 1: Anfipodo
            if (eraLevel < 12) return 0.55;  // Forma 2: Isopodo
            if (eraLevel < 17) return 0.32;  // Forma 3: Salamandra -> caza de Colosos
            return 0.20;                     // Forma 4: Soberano -> eje en Colosos y Trufas Colosales
        }

        public int NaturalSymbiontFloor => ComputeNaturalSymbiontFloor(CurrentScaleIndex, EraLevel);

        public int SymbioticAllyCount => Mathf.Clamp(Math.Max(SymbioticColonyLevel * 2, NaturalSymbiontFloor), 0, 10);

        public int MasteredBranchCount
        {
            get
            {
                int mastered = 0;
                for (int i = 0; i < branches.Count; i++)
                {
                    UpgradeBranchDefinition def = branches[i];
                    if (def == null) continue;
                    if (GetLevel(def.id) >= Mathf.Min(def.maxLevel, MaxPassiveBranchLevel))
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
                        sum += Mathf.Min(branches[i].maxLevel, MaxPassiveBranchLevel);
                }
                return sum > 0 ? sum : TotalBranches * MaxPassiveBranchLevel;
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

        // 4 Hitos Evolutivos Pasivos por Era (Niveles locales 6 / 12 / 17 / 22)
        public bool HasMilestoneOsmosis => EraLevel >= 6;
        public bool HasMilestoneChainCatalysis => EraLevel >= 12;
        public bool HasMilestoneFlowVortex => EraLevel >= 17;
        public bool HasMilestonePrimordialResonance => EraLevel >= AscensionTargetLevel;
        public float AbilityCooldownMultiplier => HasMilestoneOsmosis ? 0.75f : 1.0f;
        public double SymbioticAllyEfficiencyMultiplier => HasMilestonePrimordialResonance ? 1.30 : 1.0;

        public bool AllBranchesMastered => MasteredBranchCount >= TotalBranches;

        public bool CanExpandScale => (CurrentScaleIndex == 1 || CurrentScaleIndex == 2) && EraLevel >= AscensionTargetLevel;
        public bool CanAscendNextEra => CanExpandScale;

        // 4 Formas Taxonomicas por Era (Niveles locales 1 / 6 / 12 / 17)
        public int CurrentTaxonomicStage => ComputeTaxonStageForLevel(EraLevel);
        public bool IsApexFormInCurrentEra => CurrentTaxonomicStage >= 3;

        public string CurrentSpeciesName => GetSpeciesName(CurrentScaleIndex, CurrentTaxonomicStage);

        public string CurrentSpeciesCodexId => GetSpeciesCodexId(CurrentScaleIndex, CurrentTaxonomicStage);

        public string NextEvolutionSpeciesName => CurrentTaxonomicStage < 3
            ? GetSpeciesName(CurrentScaleIndex, CurrentTaxonomicStage + 1)
            : string.Empty;

        public int NextEvolutionTargetLevel => CurrentTaxonomicStage switch
        {
            0 => 6,
            1 => 12,
            2 => 17,
            _ => 0
        };

        public int NextEvolutionTargetDisplayLevel
        {
            get
            {
                int localTarget = NextEvolutionTargetLevel;
                return localTarget <= 0 ? 0 : (ActiveState.displayLevelOffset + localTarget);
            }
        }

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
                int low = stage switch { 1 => 6, 2 => 12, _ => 1 };
                int high = stage switch { 0 => 6, 1 => 12, _ => 17 };
                double span = Math.Max(1.0, high - low);
                double exactLevel = EraLevel + (EraLevel >= AscensionTargetLevel ? 0.0 : CurrentLevelXpNormalized);
                return Mathf.Clamp01((float)((exactLevel - low) / span));
            }
        }

        public event Action EconomyUpdated;
        public event Action<UpgradeBranchId, int> UpgradePurchased;
        public event Action<UpgradeBranchId, string> BranchMastered;
        public event Action<double, Vector3, int, bool> ResourceCollected;
        public event Action<int, string, string> MilestoneUnlocked;
        public event Action<int, int, string, string> TaxonomicFormUnlocked;
        public event Action<bool> MutagenicFrenzyChanged;
        public event Action<bool, int> CatalyticEnzymeChanged;

        public int ActivateCatalyticEnzyme(float? overrideElapsedSeconds = null)
        {
            float elapsed = overrideElapsedSeconds ?? CurrentEraElapsedSeconds;
            int mult = elapsed >= 840f ? 4 : (elapsed >= 360f ? 3 : 2);
            bool wasActive = IsCatalyticEnzymeActive;
            int nextMult = wasActive ? Mathf.Max(CatalyticEnzymeMultiplier, mult) : mult;
            CatalyticEnzymeMultiplier = nextMult;
            CatalyticEnzymeRemaining = CatalyticEnzymeDuration;
            CatalyticEnzymeChanged?.Invoke(true, CatalyticEnzymeMultiplier);
            EconomyUpdated?.Invoke();
            return CatalyticEnzymeMultiplier;
        }

        public void ActivateMutagenicFrenzy()
        {
            bool wasActive = IsMutagenicFrenzyActive;
            MutagenicFrenzyRemaining = MutagenicFrenzyDuration;
            _flowCharge = 1.0f;
            _flowWindowRemaining = FlowWindowSeconds;
            if (!wasActive)
                MutagenicFrenzyChanged?.Invoke(true);
            EconomyUpdated?.Invoke();
        }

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

        public void ResetEraUpgradesForNewEra(int scaleIndex)
        {
            int key = Mathf.Max(1, scaleIndex);
            EraRuntimeState st = GetEraState(key);
            for (int i = 0; i < TotalBranches; i++)
                st.branchLevels[i] = 0;
            for (int i = 0; i < TotalOverflowBonuses; i++)
                st.overflowStacks[i] = 0;
            st.dashAbilityLevel = 1;
            st.vortexAbilityLevel = 1;
            st.leapAbilityLevel = 1;
            st.eraLevel = 1;
            st.displayOffsetInitialized = false;
            st.levelXp = 0.0;
            st.skillPoints = 0;
            st.highestMilestone = 0;
            st.highestTaxon = 0;
            st.eraElapsedSeconds = 0f;
            st.pendingOfferKeys?.Clear();

            ExternalSpeedMultiplier = 1.0f;
            AscensionStayElapsedSeconds = 0f;
            ResetEraAffinityCounters();
            if (MutagenicFrenzyRemaining > 0f)
            {
                MutagenicFrenzyRemaining = 0f;
                MutagenicFrenzyChanged?.Invoke(false);
            }
            if (CatalyticEnzymeRemaining > 0f || CatalyticEnzymeMultiplier != 1)
            {
                CatalyticEnzymeRemaining = 0f;
                CatalyticEnzymeMultiplier = 1;
                CatalyticEnzymeChanged?.Invoke(false, 1);
            }
            EconomyUpdated?.Invoke();
        }

        public void SanitizeEraEvolutionState(int scaleIndex)
        {
            int key = Mathf.Max(1, scaleIndex);
            EraRuntimeState st = GetEraState(key);
            st.eraLevel = Mathf.Max(1, st.eraLevel);
            if (key == 1)
            {
                st.displayLevelOffset = 0;
                st.displayOffsetInitialized = true;
            }
            else
            {
                if (!st.displayOffsetInitialized)
                {
                    int prevDisp = GetDisplayLevelForScale(key - 1);
                    st.displayLevelOffset = Mathf.Max(prevDisp - 1, (key - 1) * (AscensionTargetLevel - 1));
                    st.displayOffsetInitialized = true;
                }
                // Reparar guardados donde un jugador llego a Era II/III con nivel alto pero quedo atascado con estado inconsistente
                int stage = ComputeTaxonStageForLevel(st.eraLevel);
                if (stage < 3 && st.eraLevel >= 17)
                {
                    // Ya cumplio el nivel local de Forma 4; sincronizar highestTaxon sin bloquear
                    st.highestTaxon = 3;
                }
                else if (st.eraLevel > AscensionTargetLevel && st.highestTaxon < 3)
                {
                    // Si el nivel local excede la Era pero estaba atascado en Forma 1..3, normalizar offset preservando DisplayLevel
                    int savedDisp = st.displayLevelOffset + st.eraLevel;
                    st.eraLevel = 1;
                    st.displayLevelOffset = Mathf.Max(0, savedDisp - 1);
                    st.highestTaxon = 0;
                }
            }
            SyncHighestMilestoneSilent(key);
            SyncHighestTaxonSilent(key);
        }

        public void ConfigureForScale(int scaleIndex, ScaleConfig cfg)
        {
            CurrentScaleIndex = Mathf.Max(1, scaleIndex);
            HighestScaleReached = Mathf.Clamp(Mathf.Max(HighestScaleReached, CurrentScaleIndex), 1, 3);
            SanitizeEraEvolutionState(CurrentScaleIndex);
            if (cfg != null)
            {
                BaseNodeYield = Math.Max(1.0, cfg.baseNodeYield);
                AscensionBiomassRequired = Math.Max(100.0, cfg.ascensionBiomassRequired);
            }
            _recentCollections.Clear();
            _windowSum = 0.0;
            _adaptiveXpWindow.Clear();
            _adaptiveWindowSum = 0.0;
            _adaptiveClock = 0f;
            _adaptiveTargetSupport = 1.0f;
            AdaptiveFoodSupportMultiplier = 1.0f;
            _flowCharge = 0f;
            _flowWindowRemaining = 0f;
            CollectComboStep = 0;
            AscensionStayElapsedSeconds = 0f;
            ResetEraAffinityCounters();
            BiologicalCodex.Discover(GetSpeciesCodexId(CurrentScaleIndex, 0));
            EconomyUpdated?.Invoke();
        }

        public void TickRealSessionTime(float unscaledDt)
        {
            // Los timers por Era avanzan unicamente en PrimordiaMode.Playing (TickPlayTime)
        }

        public void TickPlayTime(float dt)
        {
            if (dt <= 0f) return;
            if (CurrentScaleIndex <= 1) Era1PlayTimeSeconds += dt;
            else if (CurrentScaleIndex == 2) Era2PlayTimeSeconds += dt;
            else Era3PlayTimeSeconds += dt;
            ActiveState.eraElapsedSeconds += dt;
            if (CanAscendNextEra)
                AscensionStayElapsedSeconds += dt;
            _adaptiveClock += dt;
            PruneRateWindow();
            UpdateAdaptiveDirector(dt);

            if (MutagenicFrenzyRemaining > 0f)
            {
                MutagenicFrenzyRemaining = Mathf.Max(0f, MutagenicFrenzyRemaining - dt);
                if (MutagenicFrenzyRemaining <= 0f)
                {
                    MutagenicFrenzyChanged?.Invoke(false);
                    EconomyUpdated?.Invoke();
                }
            }

            if (CatalyticEnzymeRemaining > 0f)
            {
                CatalyticEnzymeRemaining = Mathf.Max(0f, CatalyticEnzymeRemaining - dt);
                if (CatalyticEnzymeRemaining <= 0f)
                {
                    CatalyticEnzymeMultiplier = 1;
                    CatalyticEnzymeChanged?.Invoke(false, 1);
                    EconomyUpdated?.Invoke();
                }
            }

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

        private void RecordAdaptiveXp(double amount)
        {
            if (amount <= 0.0) return;
            _adaptiveXpWindow.Enqueue((_adaptiveClock, amount));
            _adaptiveWindowSum += amount;
            PruneAdaptiveWindow();
        }

        private void PruneAdaptiveWindow()
        {
            float cutoff = _adaptiveClock - AdaptiveWindowSeconds;
            while (_adaptiveXpWindow.Count > 0 && _adaptiveXpWindow.Peek().clock < cutoff)
            {
                var item = _adaptiveXpWindow.Dequeue();
                _adaptiveWindowSum = Math.Max(0.0, _adaptiveWindowSum - item.amount);
            }
        }

        private void UpdateAdaptiveDirector(float dt)
        {
            PruneAdaptiveWindow();
            if (_adaptiveClock < 20.0f)
            {
                _adaptiveTargetSupport = 1.0f;
                AdaptiveFoodSupportMultiplier = Mathf.MoveTowards(AdaptiveFoodSupportMultiplier, 1.0f, dt * 0.15f);
                return;
            }

            double windowSec = Math.Min(AdaptiveWindowSeconds, Math.Max(15.0, _adaptiveClock));
            double actualRate = _adaptiveWindowSum / windowSec;
            double expectedFloor = EstimateExpectedXpPerSecond(CurrentScaleIndex, EraLevel) * 0.78;
            _adaptiveTargetSupport = ComputeAdaptiveSupportTarget(actualRate, expectedFloor);
            AdaptiveFoodSupportMultiplier = Mathf.MoveTowards(AdaptiveFoodSupportMultiplier, _adaptiveTargetSupport, dt * 0.12f);
        }

        private static float ComputeAdaptiveSupportTarget(double actualRate, double expectedFloor)
        {
            if (expectedFloor <= 0.01) return 1.0f;
            double ratio = actualRate / expectedFloor;
            if (ratio >= 0.92) return 1.0f;
            float deficit = Mathf.Clamp01((float)(1.0 - ratio));
            return Mathf.Lerp(1.10f, 1.22f, Mathf.Clamp01((deficit - 0.08f) / 0.55f));
        }

        /// <summary>
        /// Evalua y actualiza de forma determinista el Director Adaptativo para pruebas en Play Mode.
        /// </summary>
        public float EvaluateAdaptiveSupportDebug(double simulatedXpPerSecond, float simulatedElapsedSeconds = 45f)
        {
            _adaptiveClock = Mathf.Max(20f, simulatedElapsedSeconds);
            _adaptiveXpWindow.Clear();
            double windowSec = Math.Min(AdaptiveWindowSeconds, Math.Max(15.0, _adaptiveClock));
            double total = Math.Max(0.0, simulatedXpPerSecond * windowSec);
            _adaptiveXpWindow.Enqueue((_adaptiveClock - 1f, total));
            _adaptiveWindowSum = total;

            double expectedFloor = EstimateExpectedXpPerSecond(CurrentScaleIndex, EraLevel) * 0.78;
            _adaptiveTargetSupport = ComputeAdaptiveSupportTarget(simulatedXpPerSecond, expectedFloor);
            AdaptiveFoodSupportMultiplier = _adaptiveTargetSupport;
            return AdaptiveFoodSupportMultiplier;
        }

        public double CollectResource(int tier, Vector3 worldPos, bool collectedByPlayer, double extraMultiplier = 1.0, bool isColossalSource = false)
        {
            double tierMult = tier switch
            {
                3 => 4.2,
                2 => 2.1,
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
            else
            {
                BroodAllyNutrientsCollected++;
                if (CurrentScaleIndex <= 2 && SymbioticColonyLevel >= 1)
                {
                    _allyHarvestCounter++;
                    if (_allyHarvestCounter % AllyHarvestAffinityThreshold == 0 && _eraAllyAffinityGranted < 2)
                    {
                        _eraAllyAffinityGranted++;
                        AddBranchAffinity(EvolutionBranch.Symbiotic, 1, LocalizationManager.Format("toast.affinity.allies", AllyHarvestAffinityThreshold, AllyHarvestAffinityThreshold));
                    }
                }
            }

            // Anti auto-level: aliados aportan 55% (38% en Era III) y NO heredan ni sostienen Flujo x2.5
            // Anti-explosion: Enzima Catalitica y Frenesi usan Mathf.Max, nunca se multiplican entre si
            double flowMult = collectedByPlayer ? MetabolicFlowMultiplier : 1.0;
            double allyShare = CurrentScaleIndex >= 3 ? 0.38 : 0.55;
            double allyMult = collectedByPlayer ? 1.0 : (allyShare * SymbioticAllyEfficiencyMultiplier);
            double bonusMult = EffectiveBonusBiomassMultiplier;
            double era3FoodCurve = (CurrentScaleIndex >= 3 && !isColossalSource)
                ? GetEra3CommonFoodXpMultiplier(EraLevel)
                : 1.0;
            double amount = BaseNodeYield * tierMult * NodeYieldMultiplier * allyMult * flowMult * bonusMult * era3FoodCurve * Math.Max(0.1, extraMultiplier);

            Biomass += amount;
            TotalBiomass += amount;
            AddXpInternal(amount, triggerModal: true);
            RecordAdaptiveXp(amount);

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

            EraRuntimeState st = ActiveState;
            int curLvl = st.eraLevel;
            double curXp = st.levelXp;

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
                if (triggerModal && HasPendingSkillPoints)
                    LevelUpTriggered?.Invoke(curLvl);
            }
        }

        private void SetScaleXpState(int scaleIndex, int level, double levelXp, int addSkillPoints)
        {
            EraRuntimeState st = GetEraState(scaleIndex);
            st.eraLevel = Mathf.Max(1, level);
            st.levelXp = Math.Max(0.0, levelXp);
            int remaining = GetRemainingPassiveLevelsForScale(scaleIndex);
            if (remaining > 0 && addSkillPoints > 0)
                st.skillPoints = Mathf.Min(remaining, Math.Max(0, st.skillPoints + addSkillPoints));
            else
                SanitizePendingSkillPointsForScale(scaleIndex);
        }

        public static double GetTargetSecondsForLevel(int currentLevel) => GetTargetSecondsForLevel(1, currentLevel);

        public static double GetTargetSecondsForLevel(int eraIndex, int currentLevel)
        {
            if (currentLevel >= AscensionTargetLevel) return eraIndex >= 3 ? 98.0 : 86.0;
            int lvl = Mathf.Clamp(currentLevel, 1, AscensionTargetLevel - 1);
            if (eraIndex >= 3)
            {
                if (lvl <= 5) return 58.0 + (lvl - 1) * 9.0;
                return 76.0 + (lvl - 6) * 1.4;
            }
            // Era de ~22.5 min (1..22): primeros 5 niveles (1->6) en ~4.0 min (36s..60s), luego ~66s..82s
            if (lvl <= 5) return 36.0 + (lvl - 1) * 6.0;
            return 66.0 + (lvl - 6) * 1.1;
        }

        public static double EstimateRuntimeXpPerSecond(int eraIndex, int currentLevel, BuildCalibrationProfile profile)
        {
            int lvl = Mathf.Clamp(currentLevel, 1, AscensionTargetLevel);
            double points = Math.Max(0, lvl - 1);

            double mot, chemo, meta, fec, allies;
            if (profile == BuildCalibrationProfile.OptimizedFecMeta)
            {
                meta = Math.Min(MaxPassiveBranchLevel, points * 0.45);
                fec = Math.Min(MaxPassiveBranchLevel, points * 0.45);
                double rem = Math.Max(0.0, points - meta - fec);
                mot = Math.Min(MaxPassiveBranchLevel, rem * 0.50);
                chemo = Math.Min(MaxPassiveBranchLevel, rem * 0.50);
                allies = ComputeNaturalSymbiontFloor(eraIndex, lvl);
            }
            else if (profile == BuildCalibrationProfile.SuboptimalZeroFecMeta)
            {
                meta = 0.0;
                fec = 0.0;
                double perOther = Math.Min(MaxPassiveBranchLevel, points * 0.36);
                mot = perOther;
                chemo = perOther;
                double allyLvl = Math.Min(MaxPassiveBranchLevel, points * 0.28);
                allies = Math.Max(ComputeNaturalSymbiontFloor(eraIndex, lvl), Math.Min(10.0, Math.Round(allyLvl) * 2.0));
            }
            else
            {
                double each = Math.Min(MaxPassiveBranchLevel, points / 6.0);
                mot = each;
                chemo = each;
                meta = each;
                fec = each;
                allies = Math.Max(ComputeNaturalSymbiontFloor(eraIndex, lvl), Math.Min(10.0, Math.Round(each) * 2.0));
            }

            double arenaR = eraIndex >= 3 ? 39.0 : (eraIndex == 2 ? 32.5 : 26.0);
            double area = Math.PI * arenaR * arenaR;
            int fecRounded = (int)Math.Round(fec);
            int metaRounded = (int)Math.Round(meta);
            float adaptive = profile == BuildCalibrationProfile.SuboptimalZeroFecMeta && lvl >= 3 ? 1.22f : 1.0f;

            double activeNodes = ComputeMaxActiveNodes(eraIndex, fecRounded, lvl, 1.0f, adaptive);
            double density = activeNodes / area;
            double moveSpeed = (eraIndex >= 3 ? 8.6 : (eraIndex == 2 ? 7.8 : 6.0)) * (1.0 + mot * 0.14);
            double absRadius = (eraIndex >= 3 ? 3.6 : (eraIndex == 2 ? 3.1 : 2.4)) * (1.0 + chemo * 0.24) * (lvl >= 17 ? 1.20 : 1.0);
            double respawnInt = ComputeNodeRespawnInterval(eraIndex, fecRounded, lvl, 1.0f, adaptive);

            // Calibrado contra tasa real de barrido en Play Mode (Era 1, Era 2 y Era 3)
            double navEff = eraIndex >= 3 ? 0.96 : (eraIndex == 2 ? 0.92 : 1.18);
            double sweptNodesPerSec = moveSpeed * (2.0 * absRadius) * density * navEff;
            double eventAndActiveBoost = ((eraIndex >= 2 ? 1.24 : 1.18) + (lvl >= 12 ? 0.12 : 0.0)) * (1.0 + (adaptive - 1.0) * 0.45);
            double maxSustainableSupply = (eraIndex >= 3 ? 1.62 : (eraIndex == 2 ? 1.48 : 1.95)) / Math.Max(0.05, respawnInt);
            double playerNodesPerSec = Math.Min(maxSustainableSupply, sweptNodesPerSec * eventAndActiveBoost);

            double highTier = Math.Min(1.0, Math.Max(0.0, fec / MaxPassiveBranchLevel)) * 0.14 +
                (eraIndex >= 2 ? Math.Min(1.0, Math.Max(0.0, (lvl - 8) / 14.0)) * 0.10 : 0.0);
            double p3 = 0.12 + highTier * 0.35;
            double p2 = (0.42 + highTier * 0.80) - p3;
            double p1 = Math.Max(0.0, 1.0 - p2 - p3);
            double rawAvgTier = p1 * 1.0 + p2 * 2.1 + p3 * 4.2;
            double zoneReach = 0.85 + 0.15 * Math.Min(1.0, (lvl - 1) / 11.0);
            double avgTier = 1.0 + (rawAvgTier - 1.0) * zoneReach;

            double avgFlow = 1.72 + Math.Min(0.65, (lvl - 1) * 0.045);
            double allyNodesPerSec = Math.Min(maxSustainableSupply * 0.30, allies * (0.14 + density * 2.8));
            double yieldMult = ComputeYieldMultiplier(metaRounded, 0);
            double eraBase = eraIndex >= 3 ? 12.0 : (eraIndex == 2 ? 3.5 : 1.0);

            return eraBase * yieldMult * (playerNodesPerSec * avgTier * avgFlow + allyNodesPerSec * (avgTier * 0.80) * 0.55);
        }

        public static double EstimateExpectedXpPerSecond(int eraIndex, int currentLevel)
        {
            return EstimateRuntimeXpPerSecond(eraIndex, currentLevel, BuildCalibrationProfile.Normal);
        }

        public static double GetXpRequiredForNextLevel(int eraIndex, int currentLevel)
        {
            double seconds = GetTargetSecondsForLevel(eraIndex, currentLevel);
            double xpPerSec = EstimateExpectedXpPerSecond(eraIndex, currentLevel);
            double minFloor = currentLevel <= 1 ? (eraIndex >= 2 ? 140.0 : 45.0) : 40.0;
            return Math.Max(minFloor, Math.Round(seconds * xpPerSec));
        }

        public static float EstimateEraMinutesForProfile(int eraIndex, BuildCalibrationProfile profile, out float minutesToLevel6)
        {
            double sec6 = 0.0;
            double secTotal = 0.0;
            for (int lvl = 1; lvl < AscensionTargetLevel; lvl++)
            {
                double req = GetXpRequiredForNextLevel(eraIndex, lvl);
                double rate = EstimateRuntimeXpPerSecond(eraIndex, lvl, profile);
                double dt = req / Math.Max(0.05, rate);
                secTotal += dt;
                if (lvl < 6)
                    sec6 += dt;
            }
            minutesToLevel6 = (float)(sec6 / 60.0);
            return (float)(secTotal / 60.0);
        }

        public static float EstimateEra2SuboptimalMinutes(out float avgSecondsLate)
        {
            double secTotal = 0.0;
            double secLate = 0.0;
            int lateCount = 0;
            for (int lvl = 1; lvl < AscensionTargetLevel; lvl++)
            {
                double req = GetXpRequiredForNextLevel(2, lvl);
                double rate = EstimateRuntimeXpPerSecond(2, lvl, BuildCalibrationProfile.SuboptimalZeroFecMeta);
                double dt = req / Math.Max(0.05, rate);
                secTotal += dt;
                if (lvl >= 12)
                {
                    secLate += dt;
                    lateCount++;
                }
            }
            avgSecondsLate = lateCount > 0 ? (float)(secLate / lateCount) : 0f;
            return (float)(secTotal / 60.0);
        }

        public static float EstimateEraProgressionMinutes(int eraIndex, out float minutesToLevel10)
        {
            return EstimateEraMinutesForProfile(eraIndex, BuildCalibrationProfile.Normal, out minutesToLevel10);
        }

        public List<UpgradeBranchDefinition> RollPassiveUpgradeChoices(int maxCount = 3)
        {
            var pool = new List<UpgradeBranchDefinition>();
            for (int i = 0; i < branches.Count; i++)
            {
                UpgradeBranchDefinition def = branches[i];
                if (def != null && GetLevel(def.id) < Mathf.Min(def.maxLevel, MaxPassiveBranchLevel))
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

        public List<LevelUpOffer> GetOrRollPendingOffers(int maxCount = 3)
        {
            EraRuntimeState st = ActiveState;
            var offers = new List<LevelUpOffer>(maxCount);
            var seenKeys = new HashSet<string>();

            if (st.pendingOfferKeys != null && st.pendingOfferKeys.Count > 0)
            {
                for (int i = 0; i < st.pendingOfferKeys.Count && offers.Count < maxCount; i++)
                {
                    LevelUpOffer rebuilt = RebuildOfferFromKey(st.pendingOfferKeys[i]);
                    if (rebuilt != null && seenKeys.Add(rebuilt.OfferKey))
                        offers.Add(rebuilt);
                }
            }

            if (offers.Count < maxCount)
            {
                List<LevelUpOffer> extra = RollLevelUpOffers(maxCount * 2);
                for (int i = 0; i < extra.Count && offers.Count < maxCount; i++)
                {
                    if (seenKeys.Add(extra[i].OfferKey))
                        offers.Add(extra[i]);
                }
            }

            st.pendingOfferKeys ??= new List<string>(maxCount);
            st.pendingOfferKeys.Clear();
            for (int i = 0; i < offers.Count; i++)
                st.pendingOfferKeys.Add(offers[i].OfferKey);

            return offers;
        }

        private LevelUpOffer RebuildOfferFromKey(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            if (key.StartsWith("B:") && int.TryParse(key.Substring(2), out int branchIdx))
            {
                var bid = (UpgradeBranchId)branchIdx;
                UpgradeBranchDefinition def = FindDefinition(bid);
                if (def != null && GetLevel(bid) < Mathf.Min(def.maxLevel, MaxPassiveBranchLevel))
                    return BuildBranchOffer(def);
                return null;
            }
            return null;
        }

        private LevelUpOffer BuildBranchOffer(UpgradeBranchDefinition def)
        {
            int curLvl = GetLevel(def.id);
            int cap = Mathf.Min(def.maxLevel, MaxPassiveBranchLevel);
            EvolutionBranch pathway = UpgradeBranchDefinition.GetEvolutionPathway(def.id);
            return new LevelUpOffer
            {
                IsOverflow = false,
                Branch = def,
                Pathway = pathway,
                OfferKey = $"B:{(int)def.id}",
                Title = def.GetDisplayName(CurrentScaleIndex).ToUpperInvariant(),
                Description = def.GetDescription(CurrentScaleIndex),
                LevelTag = Primordia.Core.LocalizationManager.Format("levelup.level_target", curLvl + 1, cap),
                EffectSummary = GetUpgradeEffectSummary(def.id),
                AccentColor = GetBranchAccentColor(pathway)
            };
        }

        public List<LevelUpOffer> RollLevelUpOffers(int maxCount = 3)
        {
            var offers = new List<LevelUpOffer>(maxCount);
            List<UpgradeBranchDefinition> passives = RollPassiveUpgradeChoices(maxCount);

            for (int i = 0; i < passives.Count; i++)
                offers.Add(BuildBranchOffer(passives[i]));

            return offers;
        }

        public bool TrySpendSkillPointOnOffer(LevelUpOffer offer)
        {
            if (offer == null || offer.IsOverflow || PendingSkillPoints <= 0) return false;
            return offer.Branch != null && TrySpendSkillPointOnPassive(offer.Branch.id);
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
            int cap = Mathf.Min(def.maxLevel, MaxPassiveBranchLevel);
            if (cur >= cap) return false;

            ConsumeSkillPoint();
            ClearPendingOfferLock();
            int next = cur + 1;
            int idx = (int)id;
            ActiveState.branchLevels[idx] = next;
            SanitizePendingSkillPointsForScale(CurrentScaleIndex);
            bool justMastered = cur < cap && next >= cap;

            if (justMastered)
            {
                AddBranchAffinity(UpgradeBranchDefinition.GetEvolutionPathway(id), 2,
                    LocalizationManager.Format("toast.affinity.skill_max", def.GetDisplayName(CurrentScaleIndex)));
                if (CurrentScaleIndex >= 3)
                {
                    bool deferSecretToast = PrimordiaGameController.Instance != null && PrimordiaGameController.Instance.Mode == PrimordiaMode.LevelUpChoice;
                    TryUnlockSecretFormLiveAfterClimax(deferCelebrationEvent: deferSecretToast);
                }
                BranchMastered?.Invoke(id, def.GetDisplayName(CurrentScaleIndex));
            }
            UpgradePurchased?.Invoke(id, next);
            EconomyUpdated?.Invoke();
            return true;
        }

        public int GetLevel(UpgradeBranchId id) => GetLevelForScale(CurrentScaleIndex, id);

        public int GetLevelForScale(int scaleIndex, UpgradeBranchId id)
        {
            int idx = (int)id;
            if (idx < 0 || idx >= TotalBranches) return 0;
            return GetEraState(scaleIndex).branchLevels[idx];
        }

        public int GetMaxLevel(UpgradeBranchId id)
        {
            UpgradeBranchDefinition def = FindDefinition(id);
            return def != null ? Mathf.Min(def.maxLevel, MaxPassiveBranchLevel) : MaxPassiveBranchLevel;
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
            if (GetLevel(def.id) >= Mathf.Min(def.maxLevel, MaxPassiveBranchLevel)) return false;
            return Biomass >= GetCost(def);
        }

        public bool TryBuyUpgrade(UpgradeBranchId id)
        {
            UpgradeBranchDefinition def = FindDefinition(id);
            if (def == null) return false;

            int cur = GetLevel(id);
            if (cur >= Mathf.Min(def.maxLevel, MaxPassiveBranchLevel)) return false;

            double cost = GetCost(def);
            if (Biomass < cost) return false;

            Biomass -= cost;
            int next = cur + 1;
            int idx = (int)id;
            ActiveState.branchLevels[idx] = next;

            bool justMastered = cur < Mathf.Min(def.maxLevel, MaxPassiveBranchLevel) && next >= Mathf.Min(def.maxLevel, MaxPassiveBranchLevel);
            if (justMastered)
            {
                AddBranchAffinity(UpgradeBranchDefinition.GetEvolutionPathway(id), 2,
                    LocalizationManager.Format("toast.affinity.skill_max", def.GetDisplayName(CurrentScaleIndex)));
                if (CurrentScaleIndex >= 3)
                {
                    bool deferSecretToast = PrimordiaGameController.Instance != null && PrimordiaGameController.Instance.Mode == PrimordiaMode.LevelUpChoice;
                    TryUnlockSecretFormLiveAfterClimax(deferCelebrationEvent: deferSecretToast);
                }
                BranchMastered?.Invoke(id, def.GetDisplayName(CurrentScaleIndex));
            }
            UpgradePurchased?.Invoke(id, next);
            CheckTaxonomicUnlock();
            CheckMilestoneUnlock();
            EconomyUpdated?.Invoke();
            return true;
        }

        public static int ComputeTaxonStageForLevel(int level)
        {
            if (level >= 17) return 3;
            if (level >= 12) return 2;
            if (level >= 6) return 1;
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
            if (scaleIndex >= 3)
            {
                return stage switch
                {
                    1 => Primordia.Core.LocalizationManager.Get("species.s3_f2"),
                    2 => Primordia.Core.LocalizationManager.Get("species.s3_f3"),
                    3 => Primordia.Core.LocalizationManager.Get("species.s3_f4"),
                    _ => Primordia.Core.LocalizationManager.Get("species.s3_f1")
                };
            }
            if (scaleIndex == 2)
            {
                return stage switch
                {
                    1 => Primordia.Core.LocalizationManager.Get("species.s2_f2"),
                    2 => Primordia.Core.LocalizationManager.Get("species.s2_f3"),
                    3 => Primordia.Core.LocalizationManager.Get("species.s2_f4"),
                    _ => Primordia.Core.LocalizationManager.Get("species.s2_f1")
                };
            }
            return stage switch
            {
                1 => Primordia.Core.LocalizationManager.Get("species.s1_f2"),
                2 => Primordia.Core.LocalizationManager.Get("species.s1_f3"),
                3 => Primordia.Core.LocalizationManager.Get("species.s1_f4"),
                _ => Primordia.Core.LocalizationManager.Get("species.s1_f1")
            };
        }

        public static string GetSpeciesCodexId(int scaleIndex, int stage)
        {
            if (scaleIndex >= 3)
            {
                return stage switch
                {
                    1 => "s3_isopod",
                    2 => "s3_salamander",
                    3 => "s3_sovereign",
                    _ => "s3_amphipod"
                };
            }
            if (scaleIndex == 2)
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

        private int GetLevelForScaleValue(int scaleIdx) => GetEraState(scaleIdx).eraLevel;

        private void SyncHighestTaxonSilent(int scaleIdx)
        {
            EraRuntimeState st = GetEraState(scaleIdx);
            int stage = ComputeTaxonStageForLevel(st.eraLevel);
            st.highestTaxon = Mathf.Max(st.highestTaxon, stage);

            for (int stIdx = 0; stIdx <= stage; stIdx++)
                BiologicalCodex.Discover(GetSpeciesCodexId(scaleIdx, stIdx));
        }

        private void CheckTaxonomicUnlock()
        {
            EraRuntimeState st = ActiveState;
            int stage = CurrentTaxonomicStage;
            int prev = st.highestTaxon;
            if (stage <= prev) return;

            st.highestTaxon = stage;

            for (int stIdx = prev + 1; stIdx <= stage; stIdx++)
            {
                string codexId = GetSpeciesCodexId(CurrentScaleIndex, stIdx);
                BiologicalCodex.Discover(codexId);
                CodexEntry entry = BiologicalCodex.GetEntry(codexId);
                string speciesName = entry != null ? entry.LocalizedTitle : GetSpeciesName(CurrentScaleIndex, stIdx);
                string fact = entry != null ? entry.LocalizedFact : string.Empty;
                TaxonomicFormUnlocked?.Invoke(CurrentScaleIndex, stIdx, speciesName, fact);
            }
        }

        private int ComputeMilestoneTier() => ComputeMilestoneTierForLevel(EraLevel);

        private void SyncHighestMilestoneSilent(int scaleIdx)
        {
            EraRuntimeState st = GetEraState(scaleIdx);
            int tier = ComputeMilestoneTierForLevel(st.eraLevel);
            st.highestMilestone = Mathf.Max(st.highestMilestone, tier);
        }

        private static int ComputeMilestoneTierForLevel(int level)
        {
            if (level >= AscensionTargetLevel) return 4;
            if (level >= 17) return 3;
            if (level >= 12) return 2;
            if (level >= 6) return 1;
            return 0;
        }

        private void CheckMilestoneUnlock()
        {
            EraRuntimeState st = ActiveState;
            int tier = ComputeMilestoneTier();
            int prev = st.highestMilestone;
            if (tier <= prev) return;

            st.highestMilestone = tier;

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
                1 => (Primordia.Core.LocalizationManager.Get("milestone.1.title"), Primordia.Core.LocalizationManager.Get("milestone.1.desc")),
                2 => (Primordia.Core.LocalizationManager.Get("milestone.2.title"), Primordia.Core.LocalizationManager.Get("milestone.2.desc")),
                3 => (Primordia.Core.LocalizationManager.Get("milestone.3.title"), Primordia.Core.LocalizationManager.Get("milestone.3.desc")),
                4 => (Primordia.Core.LocalizationManager.Get("milestone.4.title"), Primordia.Core.LocalizationManager.Get("milestone.4.desc")),
                _ => (string.Empty, string.Empty)
            };
        }

        public bool ConsumeAscensionCost()
        {
            if (!CanExpandScale) return false;
            EraRuntimeState st2 = GetEraState(2);
            if (!st2.displayOffsetInitialized || st2.eraLevel <= 1)
            {
                int era1Disp = GetDisplayLevelForScale(1);
                st2.displayLevelOffset = Mathf.Max(era1Disp - 1, AscensionTargetLevel - 1);
                st2.displayOffsetInitialized = true;
            }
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
            RecordAdaptiveXp(amount);
            EconomyUpdated?.Invoke();
        }

        public double GrantPredatorHuntBonus(double bonusAmount, float flowBoost = 0.35f)
        {
            double reward = Math.Max(1.0, bonusAmount) * EffectiveBonusBiomassMultiplier;
            Biomass += reward;
            TotalBiomass += reward;
            _flowCharge = Mathf.Clamp01(_flowCharge + flowBoost);
            _flowWindowRemaining = FlowWindowSeconds;
            CollectComboStep = Mathf.Min(7, CollectComboStep + 1);
            AddXpInternal(reward, triggerModal: true);
            RecordAdaptiveXp(reward);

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

            if (openCardModal && HasPendingSkillPoints)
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
                ActiveState.branchLevels[idx] = next;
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
                    float agiMult = 1f + GetOverflowStacks(OverflowBonusId.CellularAgility) * 0.04f;
                    float spCur = MoveSpeed;
                    float baseSp = CurrentScaleIndex >= 3 ? 8.6f : (CurrentScaleIndex >= 2 ? 7.8f : 6.0f);
                    float spNext = baseSp * (1f + (cur + 1) * 0.14f) * agiMult;
                    return atMax
                        ? Primordia.Core.LocalizationManager.Format("stat.motility.max", spCur)
                        : Primordia.Core.LocalizationManager.Format("stat.motility.next", spCur, spNext);

                case UpgradeBranchId.Chemotaxis:
                    float resMult = 1f + GetOverflowStacks(OverflowBonusId.ChemotacticResonance) * 0.05f;
                    float rCur = AbsorptionRadius;
                    float rBase = CurrentScaleIndex >= 3 ? 3.6f : (CurrentScaleIndex >= 2 ? 3.1f : 2.4f);
                    float rNextBase = rBase * (1f + (cur + 1) * 0.24f);
                    if (HasMilestoneFlowVortex && IsHighFlow) rNextBase *= 1.20f;
                    float rNext = rNextBase * resMult;
                    return atMax
                        ? Primordia.Core.LocalizationManager.Format("stat.chemotaxis.max", rCur)
                        : Primordia.Core.LocalizationManager.Format("stat.chemotaxis.next", rCur, rNext);

                case UpgradeBranchId.Metabolism:
                    double mCur = NodeYieldMultiplier;
                    double mNext = ComputeYieldMultiplier(cur + 1, GetOverflowStacks(OverflowBonusId.MetabolicOverdrive)) * SymbioticAmpMultiplier;
                    return atMax
                        ? Primordia.Core.LocalizationManager.Format("stat.metabolism.max", mCur)
                        : Primordia.Core.LocalizationManager.Format("stat.metabolism.next", mCur, mNext);

                case UpgradeBranchId.Resistance:
                    int pctCur = Mathf.RoundToInt(Mathf.Clamp01(cur / (float)MaxPassiveBranchLevel) * 100f);
                    int pctNext = Mathf.RoundToInt(Mathf.Clamp01((cur + 1) / (float)MaxPassiveBranchLevel) * 100f);
                    return atMax
                        ? Primordia.Core.LocalizationManager.Format("stat.resistance.max", pctCur)
                        : Primordia.Core.LocalizationManager.Format("stat.resistance.next", pctCur, pctNext);

                case UpgradeBranchId.Fecundity:
                    int nCur = MaxActiveNodes;
                    int nNext = ComputeMaxActiveNodes(CurrentScaleIndex, cur + 1, EraLevel, MutagenicFrenzyDensityMultiplier, 1.0f);
                    return atMax
                        ? Primordia.Core.LocalizationManager.Format("stat.fecundity.max", nCur)
                        : Primordia.Core.LocalizationManager.Format("stat.fecundity.next", nCur, nNext);

                case UpgradeBranchId.SymbioticColony:
                    int aCur = Mathf.Min(10, cur * 2);
                    int aNext = Mathf.Min(10, (cur + 1) * 2);
                    return atMax
                        ? Primordia.Core.LocalizationManager.Format("stat.symbiotic.max", aCur)
                        : Primordia.Core.LocalizationManager.Format("stat.symbiotic.next", aCur, aNext);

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

        public List<EraRuntimeState> ExportAllEraStates()
        {
            GetEraState(1);
            GetEraState(2);
            var list = new List<EraRuntimeState>(_eraStates.Count);
            foreach (var kv in _eraStates)
            {
                EraRuntimeState src = kv.Value;
                var copy = new EraRuntimeState
                {
                    scaleIndex = src.scaleIndex,
                    eraLevel = src.eraLevel,
                    displayLevelOffset = src.displayLevelOffset,
                    displayOffsetInitialized = src.displayOffsetInitialized,
                    eraElapsedSeconds = src.eraElapsedSeconds,
                    levelXp = src.levelXp,
                    skillPoints = src.skillPoints,
                    highestMilestone = src.highestMilestone,
                    highestTaxon = src.highestTaxon,
                    dashAbilityLevel = Mathf.Clamp(src.dashAbilityLevel <= 0 ? 1 : src.dashAbilityLevel, 1, MaxAbilityLevel),
                    vortexAbilityLevel = Mathf.Clamp(src.vortexAbilityLevel <= 0 ? 1 : src.vortexAbilityLevel, 1, MaxAbilityLevel),
                    leapAbilityLevel = Mathf.Clamp(src.leapAbilityLevel <= 0 ? 1 : src.leapAbilityLevel, 1, MaxAbilityLevel),
                    branchLevels = (int[])src.branchLevels.Clone(),
                    overflowStacks = (int[])src.overflowStacks.Clone(),
                    pendingOfferKeys = src.pendingOfferKeys != null ? new List<string>(src.pendingOfferKeys) : new List<string>()
                };
                list.Add(copy);
            }
            return list;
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
            EraRuntimeState st1 = GetEraState(1);
            EraRuntimeState st2 = GetEraState(2);
            s1 = new int[TotalBranches];
            s2 = new int[TotalBranches];
            s1Overflow = new int[TotalOverflowBonuses];
            s2Overflow = new int[TotalOverflowBonuses];
            Array.Copy(st1.branchLevels, s1, TotalBranches);
            Array.Copy(st2.branchLevels, s2, TotalBranches);
            Array.Copy(st1.overflowStacks, s1Overflow, TotalOverflowBonuses);
            Array.Copy(st2.overflowStacks, s2Overflow, TotalOverflowBonuses);
            s1Level = st1.eraLevel;
            s1Xp = st1.levelXp;
            s1Points = st1.skillPoints;
            s2Level = st2.eraLevel;
            s2Xp = st2.levelXp;
            s2Points = st2.skillPoints;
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
            int[] s2Overflow = null,
            List<EraRuntimeState> extraEraStates = null,
            bool demoEndShown = false,
            int s2DisplayLevelOffset = 0,
            bool s2DisplayOffsetInitialized = false,
            int leapAbilityLevel = 1,
            int loadedActiveScaleIndex = 1)
        {
            Biomass = Math.Max(0.0, biomass);
            TotalBiomass = Math.Max(Biomass, totalBiomass);
            int safeScale = Mathf.Clamp(loadedActiveScaleIndex, 1, 3);
            CurrentScaleIndex = safeScale;
            HighestScaleReached = Mathf.Clamp(safeScale, 1, 3);
            Era1PlayTimeSeconds = 0f;
            Era2PlayTimeSeconds = 0f;
            Era3PlayTimeSeconds = 0f;
            if (safeScale == 1) Era1PlayTimeSeconds = Mathf.Max(0f, playTimeSeconds);
            else if (safeScale == 2) Era2PlayTimeSeconds = Mathf.Max(0f, playTimeSeconds);
            else Era3PlayTimeSeconds = Mathf.Max(0f, playTimeSeconds);
            ExternalSpeedMultiplier = 1.0f;
            IsBiomechRadiationHomeBonusActive = false;
            AscensionStayElapsedSeconds = 0f;
            _flowCharge = 0f;
            _flowWindowRemaining = 0f;
            CollectComboStep = 0;
            int legacyDash = Mathf.Clamp(dashAbilityLevel <= 0 ? 1 : dashAbilityLevel, 1, MaxAbilityLevel);
            int legacyVortex = Mathf.Clamp(vortexAbilityLevel <= 0 ? 1 : vortexAbilityLevel, 1, MaxAbilityLevel);
            int legacyLeap = Mathf.Clamp(leapAbilityLevel <= 0 ? 1 : leapAbilityLevel, 1, MaxAbilityLevel);
            DemoEndShown = demoEndShown;

            _eraStates.Clear();
            EraRuntimeState st1 = GetEraState(1);
            EraRuntimeState st2 = GetEraState(2);
            EraRuntimeState st3 = GetEraState(3);
            st1.dashAbilityLevel = 1; st1.vortexAbilityLevel = 1; st1.leapAbilityLevel = 1;
            st2.dashAbilityLevel = 1; st2.vortexAbilityLevel = 1; st2.leapAbilityLevel = 1;
            st3.dashAbilityLevel = 1; st3.vortexAbilityLevel = 1; st3.leapAbilityLevel = 1;

            if (s1 != null)
            {
                for (int i = 0; i < Math.Min(s1.Length, TotalBranches); i++)
                    st1.branchLevels[i] = Mathf.Clamp(s1[i], 0, MaxPassiveBranchLevel);
            }
            if (s2 != null)
            {
                for (int i = 0; i < Math.Min(s2.Length, TotalBranches); i++)
                    st2.branchLevels[i] = Mathf.Clamp(s2[i], 0, MaxPassiveBranchLevel);
            }
            if (s1Overflow != null)
            {
                for (int i = 0; i < Math.Min(s1Overflow.Length, TotalOverflowBonuses); i++)
                    st1.overflowStacks[i] = Mathf.Max(0, s1Overflow[i]);
            }
            if (s2Overflow != null)
            {
                for (int i = 0; i < Math.Min(s2Overflow.Length, TotalOverflowBonuses); i++)
                    st2.overflowStacks[i] = Mathf.Max(0, s2Overflow[i]);
            }

            if (s1EraLevel <= 0)
            {
                int sum1 = 0;
                for (int i = 0; i < TotalBranches; i++) sum1 += st1.branchLevels[i];
                s1EraLevel = Mathf.Max(1, 1 + sum1);
            }
            if (s2EraLevel <= 0)
            {
                int sum2 = 0;
                for (int i = 0; i < TotalBranches; i++) sum2 += st2.branchLevels[i];
                s2EraLevel = Mathf.Max(1, 1 + sum2);
            }

            st1.eraLevel = Mathf.Max(1, s1EraLevel);
            st1.displayLevelOffset = 0;
            st1.displayOffsetInitialized = true;
            st1.levelXp = Math.Max(0.0, s1LevelXp);
            st1.skillPoints = Math.Max(0, s1SkillPoints);

            st2.eraLevel = Mathf.Max(1, s2EraLevel);
            st2.displayLevelOffset = Mathf.Max(0, s2DisplayLevelOffset);
            st2.displayOffsetInitialized = s2DisplayOffsetInitialized || s2DisplayLevelOffset > 0;
            st2.levelXp = Math.Max(0.0, s2LevelXp);
            st2.skillPoints = Mathf.Max(0, s2SkillPoints);

            bool hasAnyPerEraAbilities = false;
            if (extraEraStates != null)
            {
                for (int e = 0; e < extraEraStates.Count; e++)
                {
                    EraRuntimeState src = extraEraStates[e];
                    if (src == null || src.scaleIndex < 1) continue;
                    EraRuntimeState dst = GetEraState(src.scaleIndex);
                    dst.eraLevel = Mathf.Max(1, src.eraLevel);
                    dst.displayLevelOffset = Mathf.Max(0, src.displayLevelOffset);
                    dst.displayOffsetInitialized = src.displayOffsetInitialized || dst.scaleIndex == 1 || dst.displayLevelOffset > 0;
                    dst.eraElapsedSeconds = Mathf.Max(0f, src.eraElapsedSeconds);
                    dst.levelXp = Math.Max(0.0, src.levelXp);
                    dst.skillPoints = Math.Max(0, src.skillPoints);
                    if (src.dashAbilityLevel > 0 || src.vortexAbilityLevel > 0 || src.leapAbilityLevel > 0)
                    {
                        hasAnyPerEraAbilities = true;
                        dst.dashAbilityLevel = Mathf.Clamp(src.dashAbilityLevel <= 0 ? 1 : src.dashAbilityLevel, 1, MaxAbilityLevel);
                        dst.vortexAbilityLevel = Mathf.Clamp(src.vortexAbilityLevel <= 0 ? 1 : src.vortexAbilityLevel, 1, MaxAbilityLevel);
                        dst.leapAbilityLevel = Mathf.Clamp(src.leapAbilityLevel <= 0 ? 1 : src.leapAbilityLevel, 1, MaxAbilityLevel);
                    }
                    if (src.branchLevels != null)
                    {
                        for (int b = 0; b < Math.Min(src.branchLevels.Length, TotalBranches); b++)
                            dst.branchLevels[b] = Mathf.Clamp(src.branchLevels[b], 0, MaxPassiveBranchLevel);
                    }
                    if (src.overflowStacks != null)
                        Array.Copy(src.overflowStacks, dst.overflowStacks, Math.Min(src.overflowStacks.Length, TotalOverflowBonuses));
                    dst.pendingOfferKeys = src.pendingOfferKeys != null ? new List<string>(src.pendingOfferKeys) : new List<string>();
                }
            }

            if (!hasAnyPerEraAbilities)
            {
                EraRuntimeState activeLoaded = GetEraState(safeScale);
                activeLoaded.dashAbilityLevel = legacyDash;
                activeLoaded.vortexAbilityLevel = legacyVortex;
                activeLoaded.leapAbilityLevel = legacyLeap;
            }

            _recentCollections.Clear();
            _windowSum = 0.0;
            _adaptiveXpWindow.Clear();
            _adaptiveWindowSum = 0.0;
            _adaptiveClock = 0f;
            _adaptiveTargetSupport = 1.0f;
            AdaptiveFoodSupportMultiplier = 1.0f;
            if (MutagenicFrenzyRemaining > 0f)
            {
                MutagenicFrenzyRemaining = 0f;
                MutagenicFrenzyChanged?.Invoke(false);
            }
            else
            {
                MutagenicFrenzyRemaining = 0f;
            }
            CatalyticEnzymeRemaining = 0f;
            CatalyticEnzymeMultiplier = 1;
            CatalyticEnzymeChanged?.Invoke(false, 1);
            foreach (var kv in _eraStates)
            {
                SanitizeEraEvolutionState(kv.Key);
                SanitizePendingSkillPointsForScale(kv.Key);
            }
            EconomyUpdated?.Invoke();
        }

        public void ResetRun()
        {
            Biomass = 0.0;
            TotalBiomass = 0.0;
            Era1PlayTimeSeconds = 0f;
            Era2PlayTimeSeconds = 0f;
            Era3PlayTimeSeconds = 0f;
            CurrentScaleIndex = 1;
            HighestScaleReached = 1;
            for (int i = 0; i < 3; i++) _eraMutationIds[i] = string.Empty;
            _pendingSecretFlightCelebration = false;
            ExternalSpeedMultiplier = 1.0f;
            IsBiomechRadiationHomeBonusActive = false;
            BaseNodeYield = 1.0;
            AscensionBiomassRequired = 250000.0;
            DemoEndShown = false;
            AscensionStayElapsedSeconds = 0f;
            SymbioticAffinity = 0;
            SeismicAffinity = 0;
            TechRadAffinity = 0;
            TechAssimilationPoints = 0;
            LockedEvolutionBranch = EvolutionBranch.None;
            MicroplasticsCollected = 0;
            BroodAllyNutrientsCollected = 0;
            PathwaysTutorialShown = false;
            ResetEraAffinityCounters();
            _unlockedKeystones.Clear();
            _secretFlightUnlocked = false;
            Era3ClimaxSeen = false;
            Era1MaxedBranches = 0;
            Era2MaxedBranches = 0;
            _eraStates.Clear();
            GetEraState(1);
            GetEraState(2);
            GetEraState(3);
            _flowCharge = 0f;
            _flowWindowRemaining = 0f;
            CollectComboStep = 0;
            _recentCollections.Clear();
            _windowSum = 0.0;
            _adaptiveXpWindow.Clear();
            _adaptiveWindowSum = 0.0;
            _adaptiveClock = 0f;
            _adaptiveTargetSupport = 1.0f;
            AdaptiveFoodSupportMultiplier = 1.0f;
            if (MutagenicFrenzyRemaining > 0f)
            {
                MutagenicFrenzyRemaining = 0f;
                MutagenicFrenzyChanged?.Invoke(false);
            }
            if (CatalyticEnzymeRemaining > 0f || CatalyticEnzymeMultiplier != 1)
            {
                CatalyticEnzymeRemaining = 0f;
                CatalyticEnzymeMultiplier = 1;
                CatalyticEnzymeChanged?.Invoke(false, 1);
            }
            GenomeUpdated?.Invoke();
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
