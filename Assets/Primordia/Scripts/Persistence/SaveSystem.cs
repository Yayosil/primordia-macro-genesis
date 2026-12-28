using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Primordia.Audio;
using Primordia.Core;
using Primordia.Economy;
using Primordia.Scales;

namespace Primordia.Persistence
{
    [Serializable]
    public class PrimordiaDestiniesData
    {
        public bool completedSymbiotic;
        public bool completedPredatory;
        public bool completedBiomechanical;
    }

    [Serializable]
    public class PrimordiaSaveData
    {
        public int saveVersion = 23;
        public bool tutorialCompleted;
        public List<string> seenDiscoveries = new List<string>();
        public List<int> seenEraAbilityModals = new List<int>();
        public int activeScaleIndex = 1;
        public int highestScaleReached = 1;
        public double biomass;
        public double totalBiomass;
        public float playTimeSeconds;
        public float era1PlayTimeSeconds;
        public float era2PlayTimeSeconds;
        public float era3PlayTimeSeconds;
        public List<string> eraMutationIds = new List<string>();
        public int[] scale1Levels = new int[EconomyManager.TotalBranches];
        public int[] scale2Levels = new int[EconomyManager.TotalBranches];
        public int[] scale1Overflow = new int[EconomyManager.TotalOverflowBonuses];
        public int[] scale2Overflow = new int[EconomyManager.TotalOverflowBonuses];
        public int scale1EraLevel = 1;
        public double scale1LevelXp;
        public int scale1SkillPoints;
        public int scale2EraLevel = 1;
        public double scale2LevelXp;
        public int scale2SkillPoints;
        public int scale2DisplayLevelOffset;
        public bool scale2DisplayOffsetInitialized;
        public List<EconomyManager.EraRuntimeState> eraStates = new List<EconomyManager.EraRuntimeState>();
        public int dashAbilityLevel = 1;
        public int vortexAbilityLevel = 1;
        public int leapAbilityLevel = 1;
        public int mutagenicPityStep;
        public bool demoEndShown;
        public int totalPredatorsDevoured;
        public int totalLeviathansDefeated;
        public int era3ColossiDefeated;
        public int era3PredatorsSlain;
        public int symbioticAffinity;
        public int seismicAffinity;
        public int techRadAffinity;
        public List<string> unlockedKeystones = new List<string>();
        public bool era1Mastery100;
        public bool era2Mastery100;
        public bool era3Mastery100;
        public int era1MaxedBranches;
        public int era2MaxedBranches;
        public int era3MaxedBranches;
        public bool secretFlightUnlocked;
        public bool era3ClimaxSeen;
        public int techAssimilationPoints;
        public int lockedEvolutionBranch;
        public int microplasticsCollected;
        public bool pendingKeystoneModal;
        public bool pathwaysTutorialShown;
        public List<int> purifiedMotherNodeIndices = new List<int>();
        public List<int> assimilatedRuinIndices = new List<int>();
        public List<string> discoveredCodexIds = new List<string>();
        public List<string> seenCodexIds = new List<string>();
        public int broodAllyNutrientsCollected;
        public float ambientVolume = 0.58f;
        public float sfxVolume = 0.80f;
        public bool isMuted;
    }

    /// <summary>
    /// Autoguardado local en JSON (Application.persistentDataPath/primordia_save.json)
    /// cada 15 segundos durante la partida, al pausar y al salir.
    /// </summary>
    public class SaveSystem : MonoBehaviour
    {
        public static SaveSystem Instance { get; private set; }

        private const float AutosaveIntervalSeconds = 15.0f;
        private float _autosaveTimer;

        public static string SavePath => Path.Combine(Application.persistentDataPath, "primordia_save.json");
        public static string DestiniesPath => Path.Combine(Application.persistentDataPath, "primordia_destinies.json");

        public static PrimordiaDestiniesData LoadCompletedDestinies()
        {
            try
            {
                if (File.Exists(DestiniesPath))
                {
                    string json = File.ReadAllText(DestiniesPath);
                    PrimordiaDestiniesData d = JsonUtility.FromJson<PrimordiaDestiniesData>(json);
                    if (d != null) return d;
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[PRIMORDIA] Error al leer destinos completados: {ex.Message}");
            }
            return new PrimordiaDestiniesData();
        }

        public static void SaveCompletedDestinies(PrimordiaDestiniesData data)
        {
            if (data == null) return;
            try
            {
                File.WriteAllText(DestiniesPath, JsonUtility.ToJson(data, true));
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[PRIMORDIA] Error al guardar destinos completados: {ex.Message}");
            }
        }

        public static void MarkDestinyCompleted(EvolutionBranch branch)
        {
            PrimordiaDestiniesData d = LoadCompletedDestinies();
            bool changed = false;
            if (branch == EvolutionBranch.Symbiotic && !d.completedSymbiotic) { d.completedSymbiotic = true; changed = true; }
            else if (branch == EvolutionBranch.Seismic && !d.completedPredatory) { d.completedPredatory = true; changed = true; }
            else if (branch == EvolutionBranch.TechRadioactive && !d.completedBiomechanical) { d.completedBiomechanical = true; changed = true; }
            if (changed)
                SaveCompletedDestinies(d);
        }

        public static void DeleteDestiniesFileForQA()
        {
            if (File.Exists(DestiniesPath))
                File.Delete(DestiniesPath);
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

        private void Update()
        {
            if (PrimordiaGameController.Instance == null || PrimordiaGameController.Instance.Mode != PrimordiaMode.Playing)
                return;

            _autosaveTimer += Time.unscaledDeltaTime;
            if (_autosaveTimer >= AutosaveIntervalSeconds)
            {
                _autosaveTimer = 0f;
                SaveNow();
            }
        }

        private void OnApplicationPause(bool pauseStatus)
        {
            if (pauseStatus)
                SaveNow();
        }

        private void OnApplicationQuit()
        {
            SaveNow();
        }

        public static bool HasSaveFile() => File.Exists(SavePath);

        public void SaveNow()
        {
            EconomyManager eco = EconomyManager.Instance;
            if (eco == null) return;

            bool tutorialDone = TutorialDirector.Instance != null && TutorialDirector.Instance.TutorialCompleted;
            List<string> seenDisc = DiscoverySpotlightManager.Instance != null
                ? DiscoverySpotlightManager.Instance.ExportSeenIds()
                : new List<string>();
            List<int> seenEraModals = PrimordiaGameController.Instance != null
                ? PrimordiaGameController.Instance.ExportSeenEraAbilityModals()
                : new List<int>();

            // Solo guarda si hay progreso significativo o sesion activa para no pisar un borrado recien hecho
            bool hasPendingKs = PrimordiaGameController.Instance != null && PrimordiaGameController.Instance.HasPendingKeystoneChoice;
            if (eco.TotalBiomass <= 0.0 && eco.EraLevel <= 1 && eco.TotalPlayTimeSeconds < 1.0f && !HasSaveFile() && !tutorialDone && seenDisc.Count == 0
                && eco.UnlockedKeystones.Count == 0 && !eco.SecretFlightUnlocked && eco.TechAssimilationPoints <= 0
                && eco.LockedEvolutionBranch == EvolutionBranch.None && eco.MicroplasticsCollected <= 0 && !hasPendingKs)
                return;

            eco.ExportSaveLevels(
                out int[] s1,
                out int[] s2,
                out int s1Level,
                out double s1Xp,
                out int s1Points,
                out int s2Level,
                out double s2Xp,
                out int s2Points,
                out int[] s1Over,
                out int[] s2Over);
            var data = new PrimordiaSaveData
            {
                saveVersion = 23,
                tutorialCompleted = tutorialDone,
                seenDiscoveries = seenDisc,
                seenEraAbilityModals = seenEraModals,
                activeScaleIndex = ScaleSpaceManager.Instance != null ? ScaleSpaceManager.Instance.ActiveScaleIndex : 1,
                highestScaleReached = eco.HighestScaleReached,
                biomass = eco.Biomass,
                totalBiomass = eco.TotalBiomass,
                playTimeSeconds = eco.TotalPlayTimeSeconds,
                era1PlayTimeSeconds = eco.Era1PlayTimeSeconds,
                era2PlayTimeSeconds = eco.Era2PlayTimeSeconds,
                era3PlayTimeSeconds = eco.Era3PlayTimeSeconds,
                eraMutationIds = eco.ExportEraMutationIds(),
                scale1Levels = s1,
                scale2Levels = s2,
                scale1Overflow = s1Over,
                scale2Overflow = s2Over,
                scale1EraLevel = s1Level,
                scale1LevelXp = s1Xp,
                scale1SkillPoints = s1Points,
                scale2EraLevel = s2Level,
                scale2LevelXp = s2Xp,
                scale2SkillPoints = s2Points,
                scale2DisplayLevelOffset = eco.Scale2DisplayLevelOffset,
                scale2DisplayOffsetInitialized = eco.Scale2DisplayOffsetInitialized,
                eraStates = eco.ExportAllEraStates(),
                dashAbilityLevel = eco.DashAbilityLevel,
                vortexAbilityLevel = eco.VortexAbilityLevel,
                leapAbilityLevel = eco.LeapAbilityLevel,
                mutagenicPityStep = Primordia.Gameplay.EcosystemEventManager.Instance != null ? Primordia.Gameplay.EcosystemEventManager.Instance.MutagenicStepIndex : 0,
                demoEndShown = eco.DemoEndShown,
                totalPredatorsDevoured = Primordia.Gameplay.PredatorManager.Instance != null ? Primordia.Gameplay.PredatorManager.Instance.TotalDevoured : 0,
                totalLeviathansDefeated = Primordia.Gameplay.PredatorManager.Instance != null ? Primordia.Gameplay.PredatorManager.Instance.TotalLeviathansDefeated : 0,
                era3ColossiDefeated = Primordia.Gameplay.PredatorManager.Instance != null ? Primordia.Gameplay.PredatorManager.Instance.Era3ColossiDefeated : 0,
                era3PredatorsSlain = Primordia.Gameplay.PredatorManager.Instance != null ? Primordia.Gameplay.PredatorManager.Instance.Era3PredatorsSlain : 0,
                symbioticAffinity = eco.SymbioticAffinity,
                seismicAffinity = eco.SeismicAffinity,
                techRadAffinity = eco.TechRadAffinity,
                unlockedKeystones = eco.ExportUnlockedKeystones(),
                era1Mastery100 = eco.Era1Mastery100,
                era2Mastery100 = eco.Era2Mastery100,
                era3Mastery100 = eco.Era3Mastery100,
                era1MaxedBranches = eco.Era1MaxedBranches,
                era2MaxedBranches = eco.Era2MaxedBranches,
                era3MaxedBranches = eco.Era3MaxedBranches,
                secretFlightUnlocked = eco.SecretFlightUnlocked,
                era3ClimaxSeen = eco.Era3ClimaxSeen,
                techAssimilationPoints = eco.TechAssimilationPoints,
                lockedEvolutionBranch = (int)eco.LockedEvolutionBranch,
                microplasticsCollected = eco.MicroplasticsCollected,
                pendingKeystoneModal = hasPendingKs,
                pathwaysTutorialShown = eco.PathwaysTutorialShown,
                purifiedMotherNodeIndices = Scale3MycorrhizalRig.Instance != null ? Scale3MycorrhizalRig.Instance.ExportPurifiedMotherNodeIndices() : new List<int>(),
                assimilatedRuinIndices = Scale3ChunkManager.Instance != null ? Scale3ChunkManager.Instance.ExportAssimilatedRuinIndices() : new List<int>(),
                discoveredCodexIds = BiologicalCodex.ExportIds(),
                seenCodexIds = BiologicalCodex.ExportSeenIds(),
                broodAllyNutrientsCollected = eco.BroodAllyNutrientsCollected,
                ambientVolume = PrimordiaAudio.Instance != null ? PrimordiaAudio.Instance.AmbientVolume : 0.58f,
                sfxVolume = PrimordiaAudio.Instance != null ? PrimordiaAudio.Instance.SfxVolume : 0.80f,
                isMuted = PrimordiaAudio.Instance != null && PrimordiaAudio.Instance.IsMuted
            };

            try
            {
                string json = JsonUtility.ToJson(data, true);
                File.WriteAllText(SavePath, json);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[PRIMORDIA] Error al guardar partida local: {ex.Message}");
            }
        }

        public PrimordiaSaveData LoadIfExists()
        {
            if (!HasSaveFile())
                return null;

            try
            {
                string json = File.ReadAllText(SavePath);
                return ParseAndMigrateJson(json);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[PRIMORDIA] Error al leer partida local: {ex.Message}");
                return null;
            }
        }

        public static PrimordiaSaveData ParseAndMigrateJson(string json)
        {
            if (string.IsNullOrEmpty(json))
                return null;
            PrimordiaSaveData data = JsonUtility.FromJson<PrimordiaSaveData>(json);
            if (data == null || data.saveVersion < 2)
                return null;
            if (data.saveVersion < 11)
                MigrateLegacySaveToV11(data);
            if (data.saveVersion < 13)
            {
                data.tutorialCompleted = true;
                if (data.seenDiscoveries == null)
                    data.seenDiscoveries = new List<string>();
                data.saveVersion = 13;
            }
            else if (data.seenDiscoveries == null)
            {
                data.seenDiscoveries = new List<string>();
            }
            if (data.saveVersion < 14)
            {
                data.dashAbilityLevel = Mathf.Clamp(data.dashAbilityLevel <= 0 ? 1 : data.dashAbilityLevel, 1, 5);
                data.vortexAbilityLevel = Mathf.Clamp(data.vortexAbilityLevel <= 0 ? 1 : data.vortexAbilityLevel, 1, 5);
                data.leapAbilityLevel = Mathf.Clamp(data.leapAbilityLevel <= 0 ? 1 : data.leapAbilityLevel, 1, 5);
                data.saveVersion = 14;
            }
            if (data.saveVersion < 15)
            {
                data.seenEraAbilityModals ??= new List<int>();
                if (data.activeScaleIndex >= 2 && !data.seenEraAbilityModals.Contains(data.activeScaleIndex))
                    data.seenEraAbilityModals.Add(data.activeScaleIndex);
                data.saveVersion = 15;
            }
            else if (data.seenEraAbilityModals == null)
            {
                data.seenEraAbilityModals = new List<int>();
            }
            if (data.saveVersion < 16)
            {
                data.era3ColossiDefeated = 0;
                data.saveVersion = 16;
            }
            if (data.saveVersion < 17)
            {
                data.symbioticAffinity = Mathf.Max(0, data.symbioticAffinity);
                data.seismicAffinity = Mathf.Max(0, data.seismicAffinity);
                data.techRadAffinity = Mathf.Max(0, data.techRadAffinity);
                data.unlockedKeystones ??= new List<string>();
                data.saveVersion = 17;
            }
            else if (data.unlockedKeystones == null)
            {
                data.unlockedKeystones = new List<string>();
            }
            if (data.saveVersion < 18)
            {
                data.techAssimilationPoints = Mathf.Max(0, data.techAssimilationPoints);
                data.purifiedMotherNodeIndices ??= new List<int>();
                data.saveVersion = 18;
            }
            else if (data.purifiedMotherNodeIndices == null)
            {
                data.purifiedMotherNodeIndices = new List<int>();
            }
            if (data.assimilatedRuinIndices == null)
                data.assimilatedRuinIndices = new List<int>();
            if (data.saveVersion < 19)
            {
                data.secretFlightUnlocked = data.secretFlightUnlocked || (data.era3ClimaxSeen && data.unlockedKeystones != null && data.unlockedKeystones.Count >= 3);
                data.saveVersion = 19;
            }
            if (data.saveVersion < 20)
            {
                data.microplasticsCollected = Mathf.Max(0, data.microplasticsCollected);
                if (data.lockedEvolutionBranch == 0 && data.unlockedKeystones != null && data.unlockedKeystones.Count > 0)
                {
                    KeystoneDefinition first = EconomyManager.FindKeystone(data.unlockedKeystones[0]);
                    if (first != null)
                        data.lockedEvolutionBranch = (int)first.Branch;
                }
                data.saveVersion = 20;
            }
            if (data.saveVersion < 21)
            {
                data.broodAllyNutrientsCollected = Mathf.Max(0, data.broodAllyNutrientsCollected);
                data.saveVersion = 21;
            }
            if (data.saveVersion < 22)
            {
                float sumEra = Mathf.Max(0f, data.era1PlayTimeSeconds) + Mathf.Max(0f, data.era2PlayTimeSeconds) + Mathf.Max(0f, data.era3PlayTimeSeconds);
                if (sumEra <= 0f && data.eraStates != null)
                {
                    for (int i = 0; i < data.eraStates.Count; i++)
                    {
                        EconomyManager.EraRuntimeState st = data.eraStates[i];
                        if (st == null || st.eraElapsedSeconds <= 0f) continue;
                        if (st.scaleIndex == 1) data.era1PlayTimeSeconds = st.eraElapsedSeconds;
                        else if (st.scaleIndex == 2) data.era2PlayTimeSeconds = st.eraElapsedSeconds;
                        else if (st.scaleIndex == 3) data.era3PlayTimeSeconds = st.eraElapsedSeconds;
                    }
                    sumEra = Mathf.Max(0f, data.era1PlayTimeSeconds) + Mathf.Max(0f, data.era2PlayTimeSeconds) + Mathf.Max(0f, data.era3PlayTimeSeconds);
                }
                if (sumEra <= 0f && data.playTimeSeconds > 0f)
                {
                    if (data.activeScaleIndex <= 1) data.era1PlayTimeSeconds = data.playTimeSeconds;
                    else if (data.activeScaleIndex == 2) data.era2PlayTimeSeconds = data.playTimeSeconds;
                    else data.era3PlayTimeSeconds = data.playTimeSeconds;
                }
                int inferredHighest = Mathf.Max(data.highestScaleReached, data.activeScaleIndex);
                if (data.eraStates != null)
                {
                    for (int i = 0; i < data.eraStates.Count; i++)
                    {
                        EconomyManager.EraRuntimeState st = data.eraStates[i];
                        if (st != null && (st.eraLevel > 1 || st.eraElapsedSeconds > 0f))
                            inferredHighest = Mathf.Max(inferredHighest, st.scaleIndex);
                    }
                }
                data.highestScaleReached = Mathf.Clamp(inferredHighest, 1, 3);
                data.eraMutationIds ??= new List<string>();
                data.saveVersion = 22;
            }
            if (data.saveVersion < 23)
            {
                data.era1MaxedBranches = InferMaxedBranchesForEra(data, 1, data.scale1Levels, data.era1Mastery100);
                data.era2MaxedBranches = InferMaxedBranchesForEra(data, 2, data.scale2Levels, data.era2Mastery100);
                data.era3MaxedBranches = InferMaxedBranchesForEra(data, 3, null, data.era3Mastery100);
                data.saveVersion = 23;
            }
            data.era1MaxedBranches = Mathf.Clamp(data.era1MaxedBranches, 0, EconomyManager.TotalBranches);
            data.era2MaxedBranches = Mathf.Clamp(data.era2MaxedBranches, 0, EconomyManager.TotalBranches);
            data.era3MaxedBranches = Mathf.Clamp(data.era3MaxedBranches, 0, EconomyManager.TotalBranches);
            data.era1PlayTimeSeconds = Mathf.Max(0f, data.era1PlayTimeSeconds);
            data.era2PlayTimeSeconds = Mathf.Max(0f, data.era2PlayTimeSeconds);
            data.era3PlayTimeSeconds = Mathf.Max(0f, data.era3PlayTimeSeconds);
            data.highestScaleReached = Mathf.Clamp(Mathf.Max(data.highestScaleReached, data.activeScaleIndex), 1, 3);
            data.eraMutationIds ??= new List<string>();
            data.scale1Levels ??= new int[EconomyManager.TotalBranches];
            data.scale2Levels ??= new int[EconomyManager.TotalBranches];
            data.scale1Overflow ??= new int[EconomyManager.TotalOverflowBonuses];
            data.scale2Overflow ??= new int[EconomyManager.TotalOverflowBonuses];
            data.eraStates ??= new List<EconomyManager.EraRuntimeState>();
            data.discoveredCodexIds ??= new List<string>();
            data.seenCodexIds ??= new List<string>();
            data.purifiedMotherNodeIndices ??= new List<int>();
            data.assimilatedRuinIndices ??= new List<int>();
            data.unlockedKeystones ??= new List<string>();
            data.seenDiscoveries ??= new List<string>();
            data.seenEraAbilityModals ??= new List<int>();
            data.broodAllyNutrientsCollected = Mathf.Max(0, data.broodAllyNutrientsCollected);
            if (data.activeScaleIndex >= 2 && data.lockedEvolutionBranch == 0)
            {
                if (data.unlockedKeystones.Count > 0)
                {
                    KeystoneDefinition first = EconomyManager.FindKeystone(data.unlockedKeystones[0]);
                    if (first != null)
                        data.lockedEvolutionBranch = (int)first.Branch;
                }
                if (data.lockedEvolutionBranch == 0)
                {
                    int maxAff = Mathf.Max(data.symbioticAffinity, Mathf.Max(data.seismicAffinity, data.techRadAffinity));
                    if (maxAff > 0)
                    {
                        if (data.techRadAffinity == maxAff) data.lockedEvolutionBranch = (int)EvolutionBranch.TechRadioactive;
                        else if (data.seismicAffinity == maxAff) data.lockedEvolutionBranch = (int)EvolutionBranch.Seismic;
                        else data.lockedEvolutionBranch = (int)EvolutionBranch.Symbiotic;
                    }
                    else
                    {
                        data.lockedEvolutionBranch = (int)EvolutionBranch.Symbiotic;
                    }
                }
            }
            return data;
        }

        private static void MigrateLegacySaveToV11(PrimordiaSaveData data)
        {
            if (data.scale1Levels != null)
            {
                for (int i = 0; i < data.scale1Levels.Length; i++)
                    data.scale1Levels[i] = RemapBranchLevel0To14To0To5(data.scale1Levels[i]);
            }
            if (data.scale2Levels != null)
            {
                for (int i = 0; i < data.scale2Levels.Length; i++)
                    data.scale2Levels[i] = RemapBranchLevel0To14To0To5(data.scale2Levels[i]);
            }

            data.scale1EraLevel = RemapEraLevel1To45To1To22(data.scale1EraLevel);
            data.scale2EraLevel = RemapEraLevel1To45To1To22(data.scale2EraLevel);
            if (!data.scale2DisplayOffsetInitialized && (data.activeScaleIndex >= 2 || data.scale2EraLevel > 1))
            {
                data.scale2DisplayLevelOffset = Mathf.Max(data.scale1EraLevel - 1, EconomyManager.AscensionTargetLevel - 1);
                data.scale2DisplayOffsetInitialized = true;
            }

            if (data.eraStates != null)
            {
                for (int i = 0; i < data.eraStates.Count; i++)
                {
                    EconomyManager.EraRuntimeState st = data.eraStates[i];
                    if (st == null) continue;
                    if (st.branchLevels != null)
                    {
                        for (int b = 0; b < st.branchLevels.Length; b++)
                            st.branchLevels[b] = RemapBranchLevel0To14To0To5(st.branchLevels[b]);
                    }
                    st.eraLevel = RemapEraLevel1To45To1To22(st.eraLevel);
                    if (st.scaleIndex == 1)
                    {
                        st.displayLevelOffset = 0;
                        st.displayOffsetInitialized = true;
                    }
                    else if (!st.displayOffsetInitialized && (data.activeScaleIndex >= st.scaleIndex || st.eraLevel > 1))
                    {
                        st.displayLevelOffset = data.scale2DisplayLevelOffset > 0
                            ? data.scale2DisplayLevelOffset
                            : Mathf.Max(data.scale1EraLevel - 1, EconomyManager.AscensionTargetLevel - 1);
                        st.displayOffsetInitialized = true;
                    }
                }
            }

            data.saveVersion = 11;
        }

        private static int InferMaxedBranchesForEra(PrimordiaSaveData data, int scaleIndex, int[] fallbackLevels, bool masteryFlag)
        {
            if (masteryFlag) return EconomyManager.TotalBranches;
            int countFromStates = 0;
            bool foundState = false;
            if (data.eraStates != null)
            {
                for (int i = 0; i < data.eraStates.Count; i++)
                {
                    EconomyManager.EraRuntimeState st = data.eraStates[i];
                    if (st == null || st.scaleIndex != scaleIndex || st.branchLevels == null) continue;
                    foundState = true;
                    for (int b = 0; b < st.branchLevels.Length && b < EconomyManager.TotalBranches; b++)
                        if (st.branchLevels[b] >= EconomyManager.MaxPassiveBranchLevel) countFromStates++;
                    break;
                }
            }
            if (foundState) return Mathf.Clamp(countFromStates, 0, EconomyManager.TotalBranches);
            int countFallback = 0;
            if (fallbackLevels != null)
            {
                for (int b = 0; b < fallbackLevels.Length && b < EconomyManager.TotalBranches; b++)
                    if (fallbackLevels[b] >= EconomyManager.MaxPassiveBranchLevel) countFallback++;
            }
            return Mathf.Clamp(countFallback, 0, EconomyManager.TotalBranches);
        }

        private static int RemapBranchLevel0To14To0To5(int oldLvl)
        {
            if (oldLvl <= 0) return 0;
            return Mathf.Clamp(Mathf.RoundToInt(oldLvl * (EconomyManager.MaxPassiveBranchLevel / 14f)), 1, EconomyManager.MaxPassiveBranchLevel);
        }

        private static int RemapEraLevel1To45To1To22(int oldEraLvl)
        {
            if (oldEraLvl <= 1) return 1;
            return Mathf.Clamp(Mathf.RoundToInt(1f + (oldEraLvl - 1f) * ((EconomyManager.AscensionTargetLevel - 1f) / 44f)), 1, EconomyManager.AscensionTargetLevel);
        }

        public void DeleteSaveFile()
        {
            _autosaveTimer = 0f;
            if (File.Exists(SavePath))
                File.Delete(SavePath);
        }
    }
}
