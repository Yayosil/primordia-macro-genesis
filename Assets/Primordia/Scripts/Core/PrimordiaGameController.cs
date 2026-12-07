using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Primordia.Audio;
using Primordia.Economy;
using Primordia.Gameplay;
using Primordia.Persistence;
using Primordia.Scales;

namespace Primordia.Core
{
    public enum PrimordiaMode
    {
        Title = 0,
        Playing = 1,
        Paused = 2,
        Bichopedia = 3,
        LevelUpChoice = 4
    }

    /// <summary>
    /// Controlador principal 100% PC de PRIMORDIA: Macro-Genesis.
    /// Gestiona estados, progresion XP por nivel con pausa de cartas pasivas, autoguardado local, pausa [ESC], Ascension en Nvl 45 y atajos de Director ([1]/[2]/F5/F6/F7/F8/F9/F10).
    /// </summary>
    [DefaultExecutionOrder(-90)]
    public class PrimordiaGameController : MonoBehaviour
    {
        public static PrimordiaGameController Instance { get; private set; }

        public PrimordiaMode Mode { get; private set; } = PrimordiaMode.Title;
        public bool IsLevelUpDeferred { get; private set; }
        public bool DevModeEnabled { get; private set; }

        public event Action<PrimordiaMode> ModeChanged;
        public event Action<bool> DevModeChanged;

        private void Awake()
        {
            Instance = this;
            Time.timeScale = 1f;
        }

        private void OnDestroy()
        {
            if (EconomyManager.Instance != null)
                EconomyManager.Instance.LevelUpTriggered -= OnLevelUpTriggered;
            if (Instance == this)
                Instance = null;
        }

        private void Start()
        {
            int startScale = 1;
            PrimordiaSaveData save = SaveSystem.Instance != null ? SaveSystem.Instance.LoadIfExists() : null;
            if (save != null)
            {
                startScale = Mathf.Clamp(save.activeScaleIndex, 1, 2);
                BiologicalCodex.LoadIds(save.discoveredCodexIds, save.seenCodexIds);
                EconomyManager.Instance?.ApplyLoadedState(
                    save.biomass, save.totalBiomass, save.playTimeSeconds,
                    save.scale1Levels, save.scale2Levels,
                    save.dashAbilityLevel, save.vortexAbilityLevel,
                    save.scale1EraLevel, save.scale1LevelXp, save.scale1SkillPoints,
                    save.scale2EraLevel, save.scale2LevelXp, save.scale2SkillPoints,
                    save.scale1Overflow, save.scale2Overflow,
                    save.eraStates);
                if (PrimordiaAudio.Instance != null)
                {
                    PrimordiaAudio.Instance.SetAmbientVolume(save.ambientVolume);
                    PrimordiaAudio.Instance.SetSfxVolume(save.sfxVolume);
                    PrimordiaAudio.Instance.SetMuted(save.isMuted);
                }
            }

            if (EconomyManager.Instance != null)
            {
                EconomyManager.Instance.LevelUpTriggered -= OnLevelUpTriggered;
                EconomyManager.Instance.LevelUpTriggered += OnLevelUpTriggered;
            }

            ScaleSpaceManager.Instance?.InitializeScaleState(startScale);
        }

        private void OnLevelUpTriggered(int newLevel)
        {
            if (Mode != PrimordiaMode.Playing && Mode != PrimordiaMode.LevelUpChoice) return;
            PrimordiaAudio.Instance?.PlayLevelUpFanfare();
            if (IsLevelUpDeferred && Mode == PrimordiaMode.Playing)
                return;

            IsLevelUpDeferred = false;
            Mode = PrimordiaMode.LevelUpChoice;
            Time.timeScale = 0f;
            ModeChanged?.Invoke(Mode);
        }

        public void DeferLevelUpChoice()
        {
            if (Mode != PrimordiaMode.LevelUpChoice) return;
            IsLevelUpDeferred = EconomyManager.Instance != null && EconomyManager.Instance.HasPendingSkillPoints;
            Mode = PrimordiaMode.Playing;
            Time.timeScale = 1f;
            PrimordiaAudio.Instance?.PlayUiClick();
            ModeChanged?.Invoke(Mode);
        }

        public void OpenDeferredLevelUpModal()
        {
            if (Mode != PrimordiaMode.Playing) return;
            if (EconomyManager.Instance == null || !EconomyManager.Instance.HasPendingSkillPoints) return;
            IsLevelUpDeferred = false;
            Mode = PrimordiaMode.LevelUpChoice;
            Time.timeScale = 0f;
            PrimordiaAudio.Instance?.PlayUiClick();
            ModeChanged?.Invoke(Mode);
        }

        public void ToggleDevMode()
        {
            DevModeEnabled = !DevModeEnabled;
            PrimordiaAudio.Instance?.PlayUiClick();
            DevModeChanged?.Invoke(DevModeEnabled);
        }

        public void CompleteLevelUpChoice()
        {
            if (EconomyManager.Instance != null && EconomyManager.Instance.HasPendingSkillPoints)
            {
                IsLevelUpDeferred = false;
                Mode = PrimordiaMode.LevelUpChoice;
                Time.timeScale = 0f;
                ModeChanged?.Invoke(Mode);
                return;
            }
            IsLevelUpDeferred = false;
            Mode = PrimordiaMode.Playing;
            Time.timeScale = 1f;
            ModeChanged?.Invoke(Mode);
        }

        private void Update()
        {
            HandleKeyboardShortcuts();

            if (Mode == PrimordiaMode.Playing)
                EconomyManager.Instance?.TickPlayTime(Time.deltaTime);
        }

        public void BeginGenesis()
        {
            if (Mode != PrimordiaMode.Title) return;
            Time.timeScale = 1f;
            Mode = PrimordiaMode.Playing;
            PrimordiaAudio.Instance?.PlayMutationChord();
            ModeChanged?.Invoke(Mode);
        }

        private bool _bichopediaFromPause;

        public void ToggleBichopedia()
        {
            if (Mode == PrimordiaMode.Bichopedia)
                CloseBichopedia();
            else if (Mode == PrimordiaMode.Playing || Mode == PrimordiaMode.Paused)
                OpenBichopedia(Mode == PrimordiaMode.Paused);
        }

        public void OpenBichopedia(bool fromPause = false)
        {
            if (Mode != PrimordiaMode.Playing && Mode != PrimordiaMode.Paused) return;
            _bichopediaFromPause = fromPause;
            Mode = PrimordiaMode.Bichopedia;
            Time.timeScale = 0f;
            BiologicalCodex.MarkAllSeen();
            PrimordiaAudio.Instance?.PlayUiClick();
            ModeChanged?.Invoke(Mode);
        }

        public void CloseBichopedia()
        {
            if (Mode != PrimordiaMode.Bichopedia) return;
            if (_bichopediaFromPause)
            {
                Mode = PrimordiaMode.Paused;
                Time.timeScale = 0f;
            }
            else
            {
                Mode = PrimordiaMode.Playing;
                Time.timeScale = 1f;
            }
            _bichopediaFromPause = false;
            PrimordiaAudio.Instance?.PlayUiClick();
            ModeChanged?.Invoke(Mode);
        }

        public void TogglePause()
        {
            if (Mode == PrimordiaMode.Playing)
            {
                SaveSystem.Instance?.SaveNow();
                Mode = PrimordiaMode.Paused;
                Time.timeScale = 0f;
                ModeChanged?.Invoke(Mode);
            }
            else if (Mode == PrimordiaMode.Paused)
            {
                Mode = PrimordiaMode.Playing;
                Time.timeScale = 1f;
                ModeChanged?.Invoke(Mode);
            }
        }

        public void ResetProgressAndRestart()
        {
            SaveSystem.Instance?.DeleteSaveFile();
            BiologicalCodex.Reset();
            EconomyManager.Instance?.ResetRun();
            Time.timeScale = 1f;
            Scene active = SceneManager.GetActiveScene();
            SceneManager.LoadScene(active.buildIndex);
        }

        public void TriggerScaleExpansion()
        {
            if (Mode != PrimordiaMode.Playing) return;
            if (ScaleSpaceManager.Instance == null || EconomyManager.Instance == null) return;
            if (!EconomyManager.Instance.CanExpandScale) return;

            EconomyManager.Instance.ConsumeAscensionCost();
            ScaleSpaceManager.Instance.TransitionToScale(2);
            SaveSystem.Instance?.SaveNow();
            PrimordiaAudio.Instance?.PlayScaleExpansion();
        }

        public void InspectScale(int scaleIndex)
        {
            if (ScaleSpaceManager.Instance == null) return;
            ScaleSpaceManager.Instance.TransitionToScale(scaleIndex);
            PrimordiaAudio.Instance?.PlayScaleExpansion();
        }

        private void HandleKeyboardShortcuts()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null) return;

            if (kb.f12Key.wasPressedThisFrame)
            {
                ToggleDevMode();
                return;
            }

            if (kb.tabKey.wasPressedThisFrame)
            {
                if (Mode == PrimordiaMode.LevelUpChoice)
                {
                    DeferLevelUpChoice();
                    return;
                }
                if (Mode == PrimordiaMode.Playing && EconomyManager.Instance != null && EconomyManager.Instance.HasPendingSkillPoints)
                {
                    OpenDeferredLevelUpModal();
                    return;
                }
            }

            if (kb.escapeKey.wasPressedThisFrame)
            {
                if (Mode == PrimordiaMode.LevelUpChoice)
                {
                    DeferLevelUpChoice();
                    return;
                }
                if (Mode == PrimordiaMode.Bichopedia)
                {
                    CloseBichopedia();
                    return;
                }
                if (Mode == PrimordiaMode.Playing || Mode == PrimordiaMode.Paused)
                {
                    TogglePause();
                    return;
                }
            }

            if (kb.bKey.wasPressedThisFrame && (Mode == PrimordiaMode.Playing || Mode == PrimordiaMode.Paused || Mode == PrimordiaMode.Bichopedia))
            {
                ToggleBichopedia();
                return;
            }

            if (Mode == PrimordiaMode.LevelUpChoice)
            {
                if (kb.digit1Key.wasPressedThisFrame)
                    UI.PrimordiaHUD.Instance?.SelectLevelUpCard(0);
                else if (kb.digit2Key.wasPressedThisFrame)
                    UI.PrimordiaHUD.Instance?.SelectLevelUpCard(1);
                else if (kb.digit3Key.wasPressedThisFrame)
                    UI.PrimordiaHUD.Instance?.SelectLevelUpCard(2);
                return;
            }

            if (Mode == PrimordiaMode.Playing)
            {
                if (DevModeEnabled)
                {
                    if (kb.digit1Key.wasPressedThisFrame)
                        InspectScale(1);
                    else if (kb.digit2Key.wasPressedThisFrame)
                        InspectScale(2);
                }

                if (DevModeEnabled || Application.isEditor)
                {
                    if (kb.f5Key.wasPressedThisFrame)
                    {
                        PredatorManager.Instance?.SpawnLeviathanDebug();
                        PrimordiaAudio.Instance?.PlayUiClick();
                    }
                    else if (kb.f6Key.wasPressedThisFrame)
                    {
                        PredatorManager.Instance?.SpawnOrSummonNearMidZone();
                        PrimordiaAudio.Instance?.PlayUiClick();
                    }
                    else if (kb.f7Key.wasPressedThisFrame)
                        EcosystemEventManager.Instance?.TriggerNutrientCystEvent();
                    else if (kb.f8Key.wasPressedThisFrame)
                        EcosystemEventManager.Instance?.TriggerSporeCurrentEvent();
                    else if (kb.f9Key.wasPressedThisFrame)
                        EconomyManager.Instance?.GrantDebugLevelUp(1, openCardModal: true, autoDistributePassives: false);
                    else if (kb.f10Key.wasPressedThisFrame)
                        EconomyManager.Instance?.GrantDebugLevelUp(10, openCardModal: true, autoDistributePassives: false);
                }
            }
        }
    }
}
