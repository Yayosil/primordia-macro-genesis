using System;
using System.Collections.Generic;
using UnityEngine;

namespace Primordia.Economy
{
    /// <summary>
    /// Gestiona la economia incremental basada en double, pulsos activos y las 4 mutaciones con impacto 3D.
    /// </summary>
    [DefaultExecutionOrder(-80)]
    public class EconomyManager : MonoBehaviour
    {
        public static EconomyManager Instance { get; private set; }

        [SerializeField] private List<MutationDefinition> mutations = new List<MutationDefinition>();
        [SerializeField] private double baseColonyRate = 1.2;
        [SerializeField] private double basePulseYield = 5.0;
        [SerializeField] private float surgeDurationSeconds = 3.2f;

        private readonly Dictionary<MutationId, int> _levels = new Dictionary<MutationId, int>();
        private float _surgeRemaining;

        public double Biomass { get; private set; }
        public double TotalBiomass { get; private set; }
        public int CurrentScaleIndex { get; private set; } = 1;
        public double CurrentScaleThreshold { get; private set; } = 250.0;

        public IReadOnlyList<MutationDefinition> Mutations => mutations;
        public bool IsSurging => _surgeRemaining > 0.01f;
        public float SurgeNormalized => Mathf.Clamp01(_surgeRemaining / Mathf.Max(0.1f, surgeDurationSeconds));

        public double PassiveRatePerSecond
        {
            get
            {
                double rate = baseColonyRate;
                foreach (var def in mutations)
                {
                    if (def == null) continue;
                    rate += def.GetContributionPerSec(GetLevel(def.id));
                }

                // Flagelos aumenta eficiencia metabolica global; Simbiosis y Enzimas amplifican produccion
                int flagella = GetLevel(MutationId.FlagelosPropulsores);
                int symbiosis = GetLevel(MutationId.SimbiosisBioluminiscente);
                double globalMult = 1.0 + flagella * 0.14 + symbiosis * 0.18;
                double surgeMult = IsSurging ? (1.0 + 0.45 + symbiosis * 0.15) : 1.0;

                // En Escala 2 la colonia del charco escala su densidad metabolica base
                double scaleMult = CurrentScaleIndex >= 2 ? 2.5 : 1.0;
                return rate * globalMult * surgeMult * scaleMult;
            }
        }

        public double PulseYield
        {
            get
            {
                int symbiosis = GetLevel(MutationId.SimbiosisBioluminiscente);
                int enzymes = GetLevel(MutationId.EnzimasPurificadoras);
                double scaleMult = CurrentScaleIndex >= 2 ? 2.2 : 1.0;
                return (basePulseYield + PassiveRatePerSecond * 0.42) * (1.0 + symbiosis * 0.45 + enzymes * 0.12) * scaleMult;
            }
        }

        // Factores normalizados 0..1 que conducen shaders, particulas y mallas 3D en tiempo real
        public int MitosisLevel => GetLevel(MutationId.MitosisExtremofila);
        public int FlagellaLevel => GetLevel(MutationId.FlagelosPropulsores);
        public int EnzymesLevel => GetLevel(MutationId.EnzimasPurificadoras);
        public int SymbiosisLevel => GetLevel(MutationId.SimbiosisBioluminiscente);

        public float PurityFactor => GetNormalizedVisual(MutationId.EnzimasPurificadoras);
        public float FlagellaFactor => GetNormalizedVisual(MutationId.FlagelosPropulsores);
        public float BioluminescenceFactor => GetNormalizedVisual(MutationId.SimbiosisBioluminiscente);

        public bool CanExpandScale => CurrentScaleIndex == 1 && TotalBiomass >= CurrentScaleThreshold;

        public event Action EconomyUpdated;
        public event Action<MutationId, int> MutationPurchased;
        public event Action<Vector3, double> ChemicalPulseTriggered;

        private void Awake()
        {
            Instance = this;
            foreach (MutationId id in Enum.GetValues(typeof(MutationId)))
            {
                if (!_levels.ContainsKey(id))
                    _levels[id] = 0;
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        public void SetDefinitions(List<MutationDefinition> defs)
        {
            mutations = defs ?? new List<MutationDefinition>();
            EconomyUpdated?.Invoke();
        }

        public void SetActiveScaleThreshold(int scaleIndex, double nextThreshold)
        {
            CurrentScaleIndex = scaleIndex;
            CurrentScaleThreshold = nextThreshold;
            EconomyUpdated?.Invoke();
        }

        public void Tick(float deltaTime)
        {
            if (deltaTime <= 0f) return;

            if (_surgeRemaining > 0f)
                _surgeRemaining = Mathf.Max(0f, _surgeRemaining - deltaTime);

            double produced = PassiveRatePerSecond * deltaTime;
            Biomass += produced;
            TotalBiomass += produced;
            EconomyUpdated?.Invoke();
        }

        public double TriggerChemicalPulse(Vector3 worldPoint)
        {
            double gained = PulseYield;
            Biomass += gained;
            TotalBiomass += gained;
            _surgeRemaining = surgeDurationSeconds;

            ChemicalPulseTriggered?.Invoke(worldPoint, gained);
            EconomyUpdated?.Invoke();
            return gained;
        }

        public int GetLevel(MutationId id)
        {
            return _levels.TryGetValue(id, out int lvl) ? lvl : 0;
        }

        public double GetCost(MutationDefinition def)
        {
            return def != null ? def.GetCost(GetLevel(def.id)) : 0.0;
        }

        public bool CanAfford(MutationDefinition def)
        {
            return def != null && Biomass >= GetCost(def);
        }

        public bool TryBuyMutation(MutationId id)
        {
            MutationDefinition def = FindDefinition(id);
            if (def == null) return false;

            double cost = GetCost(def);
            if (Biomass < cost) return false;

            Biomass -= cost;
            _levels[id] = GetLevel(id) + 1;

            MutationPurchased?.Invoke(id, _levels[id]);
            EconomyUpdated?.Invoke();
            return true;
        }

        public float GetNormalizedVisual(MutationId id)
        {
            MutationDefinition def = FindDefinition(id);
            int level = GetLevel(id);
            return def != null ? def.GetNormalizedVisualFactor(level) : Mathf.Clamp01(level / 8f);
        }

        public MutationDefinition FindDefinition(MutationId id)
        {
            for (int i = 0; i < mutations.Count; i++)
            {
                if (mutations[i] != null && mutations[i].id == id)
                    return mutations[i];
            }
            return null;
        }

        public float GetScaleProgressNormalized()
        {
            if (CurrentScaleThreshold <= 0.0) return 1f;
            return Mathf.Clamp01((float)(TotalBiomass / CurrentScaleThreshold));
        }

        public void ResetRun()
        {
            Biomass = 0.0;
            TotalBiomass = 0.0;
            _surgeRemaining = 0f;
            CurrentScaleIndex = 1;
            foreach (MutationId id in Enum.GetValues(typeof(MutationId)))
                _levels[id] = 0;
            EconomyUpdated?.Invoke();
        }
    }
}
