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
    public class PrimordiaSaveData
    {
        public int saveVersion = 10;
        public int activeScaleIndex = 1;
        public double biomass;
        public double totalBiomass;
        public float playTimeSeconds;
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
        public List<EconomyManager.EraRuntimeState> eraStates = new List<EconomyManager.EraRuntimeState>();
        public int dashAbilityLevel = 1;
        public int vortexAbilityLevel = 1;
        public int mutagenicPityStep;
        public bool demoEndShown;
        public int totalPredatorsDevoured;
        public int totalLeviathansDefeated;
        public List<string> discoveredCodexIds = new List<string>();
        public List<string> seenCodexIds = new List<string>();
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

            // Solo guarda si hay progreso significativo o sesion activa para no pisar un borrado recien hecho
            if (eco.TotalBiomass <= 0.0 && eco.EraLevel <= 1 && eco.TotalPlayTimeSeconds < 1.0f && !HasSaveFile())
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
                saveVersion = 10,
                activeScaleIndex = ScaleSpaceManager.Instance != null ? ScaleSpaceManager.Instance.ActiveScaleIndex : 1,
                biomass = eco.Biomass,
                totalBiomass = eco.TotalBiomass,
                playTimeSeconds = eco.TotalPlayTimeSeconds,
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
                eraStates = eco.ExportAllEraStates(),
                dashAbilityLevel = eco.DashAbilityLevel,
                vortexAbilityLevel = eco.VortexAbilityLevel,
                mutagenicPityStep = Primordia.Gameplay.EcosystemEventManager.Instance != null ? Primordia.Gameplay.EcosystemEventManager.Instance.MutagenicStepIndex : 0,
                demoEndShown = eco.DemoEndShown,
                totalPredatorsDevoured = Primordia.Gameplay.PredatorManager.Instance != null ? Primordia.Gameplay.PredatorManager.Instance.TotalDevoured : 0,
                totalLeviathansDefeated = Primordia.Gameplay.PredatorManager.Instance != null ? Primordia.Gameplay.PredatorManager.Instance.TotalLeviathansDefeated : 0,
                discoveredCodexIds = BiologicalCodex.ExportIds(),
                seenCodexIds = BiologicalCodex.ExportSeenIds(),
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
                if (string.IsNullOrEmpty(json))
                    return null;
                PrimordiaSaveData data = JsonUtility.FromJson<PrimordiaSaveData>(json);
                return data != null && data.saveVersion >= 2 ? data : null;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[PRIMORDIA] Error al leer partida local: {ex.Message}");
                return null;
            }
        }

        public void DeleteSaveFile()
        {
            _autosaveTimer = 0f;
            if (File.Exists(SavePath))
                File.Delete(SavePath);
        }
    }
}
