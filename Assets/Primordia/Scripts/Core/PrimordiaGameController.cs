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
        LevelUpChoice = 4,
        MutagenicChoice = 5,
        DemoEnd = 6,
        DiscoverySpotlight = 7,
        EvolutionShowcase = 8
    }

    /// <summary>
    /// Controlador principal 100% PC de PRIMORDIA: Macro-Genesis.
    /// Gestiona estados, progresion XP por nivel, Nucleos Mutagenicos, autoguardado local, pausa [ESC], Ascension en Nvl 45 y Fin de la Demo.
    /// </summary>
    [DefaultExecutionOrder(-90)]
    public class PrimordiaGameController : MonoBehaviour
    {
        public static PrimordiaGameController Instance { get; private set; }

        public PrimordiaMode Mode { get; private set; } = PrimordiaMode.Title;
        public bool IsLevelUpDeferred { get; private set; }
        public bool DevModeEnabled { get; private set; }
        private bool _demoEndPending;

        public event Action<PrimordiaMode> ModeChanged;
        public event Action<bool> DevModeChanged;

        private void Awake()
        {
            Instance = this;
            Time.timeScale = 1f;
            GraphicsSettingsManager.EnsureInitialized(gameObject);
            if (GetComponent<TutorialDirector>() == null)
                gameObject.AddComponent<TutorialDirector>();
            if (GetComponent<DiscoverySpotlightManager>() == null)
                gameObject.AddComponent<DiscoverySpotlightManager>();
            if (GetComponent<EvolutionShowcaseController>() == null)
                gameObject.AddComponent<EvolutionShowcaseController>();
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
                startScale = Mathf.Clamp(save.activeScaleIndex, 1, 3);
                BiologicalCodex.LoadIds(save.discoveredCodexIds, save.seenCodexIds);
                EconomyManager.Instance?.ApplyLoadedState(
                    save.biomass, save.totalBiomass, save.playTimeSeconds,
                    save.scale1Levels, save.scale2Levels,
                    save.dashAbilityLevel, save.vortexAbilityLevel,
                    save.scale1EraLevel, save.scale1LevelXp, save.scale1SkillPoints,
                    save.scale2EraLevel, save.scale2LevelXp, save.scale2SkillPoints,
                    save.scale1Overflow, save.scale2Overflow,
                    save.eraStates,
                    save.demoEndShown,
                    save.scale2DisplayLevelOffset,
                    save.scale2DisplayOffsetInitialized,
                    save.leapAbilityLevel,
                    save.activeScaleIndex);
                EcosystemEventManager.Instance?.RestoreMutagenicStep(save.mutagenicPityStep);
                PredatorManager.Instance?.RestoreRunStats(save.totalPredatorsDevoured, save.totalLeviathansDefeated);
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

            TutorialDirector.Instance?.InitializeFromSave(save != null && save.tutorialCompleted, startScale);
            DiscoverySpotlightManager.Instance?.LoadSeenIds(save != null ? save.seenDiscoveries : null);

            ScaleSpaceManager.Instance?.InitializeScaleState(startScale);
            int startStage = EconomyManager.Instance != null ? EconomyManager.Instance.CurrentTaxonomicStage : 0;
            UI.PrimordiaHUD.Instance?.SyncTimelineToState(startScale, startStage);
            if (TutorialDirector.Instance != null && TutorialDirector.Instance.ShouldRunTutorial)
                TutorialDirector.Instance.PrepareIsolatedArenaOnStart();
            GraphicsSettingsManager.Instance?.ApplyAllToSceneControllers();
        }

        private void OnLevelUpTriggered(int newLevel)
        {
            if (Mode != PrimordiaMode.Playing && Mode != PrimordiaMode.LevelUpChoice) return;
            PrimordiaAudio.Instance?.PlayLevelUpFanfare();
            if (EconomyManager.Instance != null && EconomyManager.Instance.ShouldTriggerDemoEnd)
            {
                EconomyManager.Instance.MarkDemoEndShown();
                SaveSystem.Instance?.SaveNow();
                _demoEndPending = true;
            }
            EconomyManager eco = EconomyManager.Instance;
            if (eco == null || !eco.HasAnyUpgradeablePassiveBranch || !eco.HasPendingSkillPoints)
            {
                IsLevelUpDeferred = false;
                if (_demoEndPending && Mode == PrimordiaMode.Playing)
                    OpenDemoEndScreen();
                return;
            }
            if (TutorialDirector.Instance != null && TutorialDirector.Instance.ShouldDeferLevelUpModal && Mode == PrimordiaMode.Playing)
            {
                IsLevelUpDeferred = true;
                return;
            }
            if (IsLevelUpDeferred && Mode == PrimordiaMode.Playing)
            {
                if (_demoEndPending) OpenDemoEndScreen();
                return;
            }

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
            if (_demoEndPending) OpenDemoEndScreen();
        }

        public void OpenDeferredLevelUpModal()
        {
            if (Mode != PrimordiaMode.Playing) return;
            if (EconomyManager.Instance == null || !EconomyManager.Instance.HasPendingSkillPoints || !EconomyManager.Instance.HasAnyUpgradeablePassiveBranch) return;
            IsLevelUpDeferred = false;
            Mode = PrimordiaMode.LevelUpChoice;
            Time.timeScale = 0f;
            PrimordiaAudio.Instance?.PlayUiClick();
            ModeChanged?.Invoke(Mode);
        }

        public void ForceOpenLevelUpModalForTutorial()
        {
            if (Mode != PrimordiaMode.Playing && Mode != PrimordiaMode.LevelUpChoice) return;
            if (EconomyManager.Instance == null || !EconomyManager.Instance.HasPendingSkillPoints || !EconomyManager.Instance.HasAnyUpgradeablePassiveBranch) return;
            IsLevelUpDeferred = false;
            Mode = PrimordiaMode.LevelUpChoice;
            Time.timeScale = 0f;
            PrimordiaAudio.Instance?.PlayUiClick();
            ModeChanged?.Invoke(Mode);
        }

        public void OpenMutagenicChoiceModal()
        {
            if (Mode != PrimordiaMode.Playing) return;
            EconomyManager eco = EconomyManager.Instance;
            if (eco == null) return;
            int eligible = eco.EligibleMutagenicAbilityCount;
            if (eligible < 2)
            {
                if (eligible == 1)
                {
                    int idx = eco.SingleEligibleMutagenicAbilityIndex;
                    if (idx == 0) eco.GrantMutagenicDashUpgrade();
                    else if (idx == 1) eco.GrantMutagenicVortexUpgrade();
                    else if (idx == 2) eco.GrantMutagenicLeapUpgrade();
                }
                else
                {
                    eco.ActivateMutagenicFrenzy();
                    PrimordiaAudio.Instance?.PlayMutagenicFrenzyStart();
                }
                Time.timeScale = 1f;
                return;
            }
            Mode = PrimordiaMode.MutagenicChoice;
            Time.timeScale = 0f;
            ModeChanged?.Invoke(Mode);
        }

        public void CompleteMutagenicChoice()
        {
            if (Mode != PrimordiaMode.MutagenicChoice) return;
            Mode = PrimordiaMode.Playing;
            Time.timeScale = 1f;
            ModeChanged?.Invoke(Mode);
            if (_demoEndPending) OpenDemoEndScreen();
        }

        public void OpenDemoEndScreen()
        {
            _demoEndPending = false;
            if (EconomyManager.Instance != null && !EconomyManager.Instance.DemoEndShown)
            {
                EconomyManager.Instance.MarkDemoEndShown();
                SaveSystem.Instance?.SaveNow();
            }
            Mode = PrimordiaMode.DemoEnd;
            Time.timeScale = 0f;
            PrimordiaAudio.Instance?.PlayDemoEndFanfare();
            ModeChanged?.Invoke(Mode);
        }

        public void ContinueExploringAfterDemoEnd()
        {
            if (Mode != PrimordiaMode.DemoEnd) return;
            Mode = PrimordiaMode.Playing;
            Time.timeScale = 1f;
            PrimordiaAudio.Instance?.PlayUiClick();
            ModeChanged?.Invoke(Mode);
        }

        public void QuitGame()
        {
            SaveSystem.Instance?.SaveNow();
            PrimordiaAudio.Instance?.PlayUiClick();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        public void ToggleDevMode()
        {
            if (!Application.isEditor && !Debug.isDebugBuild) return;
            DevModeEnabled = !DevModeEnabled;
            PrimordiaAudio.Instance?.PlayUiClick();
            DevModeChanged?.Invoke(DevModeEnabled);
        }

        public void CompleteLevelUpChoice()
        {
            if (EconomyManager.Instance != null && EconomyManager.Instance.HasPendingSkillPoints && EconomyManager.Instance.HasAnyUpgradeablePassiveBranch)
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
            if (_demoEndPending) OpenDemoEndScreen();
        }

        private void Update()
        {
            HandleKeyboardShortcuts();

            EconomyManager eco = EconomyManager.Instance;
            if (eco == null) return;

            bool countSessionClock = Mode == PrimordiaMode.Playing
                || Mode == PrimordiaMode.LevelUpChoice
                || Mode == PrimordiaMode.MutagenicChoice
                || (Mode == PrimordiaMode.Bichopedia && !_bichopediaFromPause);
            if (countSessionClock)
                eco.TickRealSessionTime(Time.unscaledDeltaTime);

            if (Mode == PrimordiaMode.Playing)
            {
                eco.TickPlayTime(Time.deltaTime);
                if (_demoEndPending || eco.ShouldTriggerDemoEnd)
                    OpenDemoEndScreen();
            }
        }

        public void BeginGenesis()
        {
            if (Mode != PrimordiaMode.Title) return;
            Time.timeScale = 1f;
            Mode = PrimordiaMode.Playing;
            PrimordiaAudio.Instance?.PlayMutationChord();
            ModeChanged?.Invoke(Mode);
            if (TutorialDirector.Instance == null || !TutorialDirector.Instance.ShouldRunTutorial)
            {
                int activeScale = ScaleSpaceManager.Instance != null ? ScaleSpaceManager.Instance.ActiveScaleIndex : 1;
                int stage = EconomyManager.Instance != null ? EconomyManager.Instance.CurrentTaxonomicStage : 0;
                UI.PrimordiaHUD.Instance?.SyncTimelineToState(activeScale, stage);
            }
            TutorialDirector.Instance?.OnGenesisStarted();
        }

        public bool CanStartEvolutionShowcase =>
            Mode == PrimordiaMode.Playing
            && (TutorialDirector.Instance == null || !TutorialDirector.Instance.IsTutorialActive)
            && (DiscoverySpotlightManager.Instance == null || !DiscoverySpotlightManager.Instance.IsActive)
            && (ScaleSpaceManager.Instance == null || !ScaleSpaceManager.Instance.IsTransitioning);

        public bool CanStartDiscoverySpotlight =>
            Mode == PrimordiaMode.Playing
            && (EvolutionShowcaseController.Instance == null || !EvolutionShowcaseController.Instance.HasPendingOrActive)
            && (TutorialDirector.Instance == null || !TutorialDirector.Instance.IsTutorialActive)
            && (ScaleSpaceManager.Instance == null || !ScaleSpaceManager.Instance.IsTransitioning);

        public void EnterEvolutionShowcase()
        {
            if (Mode != PrimordiaMode.Playing) return;
            Mode = PrimordiaMode.EvolutionShowcase;
            Time.timeScale = 0f;
            ModeChanged?.Invoke(Mode);
        }

        public void ExitEvolutionShowcase()
        {
            if (Mode != PrimordiaMode.EvolutionShowcase) return;
            Mode = PrimordiaMode.Playing;
            Time.timeScale = 1f;
            ModeChanged?.Invoke(Mode);
        }

        public void EnterDiscoverySpotlight()
        {
            if (Mode != PrimordiaMode.Playing) return;
            Mode = PrimordiaMode.DiscoverySpotlight;
            Time.timeScale = 0f;
            ModeChanged?.Invoke(Mode);
        }

        public void ExitDiscoverySpotlight()
        {
            if (Mode != PrimordiaMode.DiscoverySpotlight) return;
            Mode = PrimordiaMode.Playing;
            Time.timeScale = 1f;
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
            PredatorManager.Instance?.ResetRunStats();
            EcosystemEventManager.Instance?.RestoreMutagenicStep(0);
            TutorialDirector.Instance?.ResetForNewGame();
            DiscoverySpotlightManager.Instance?.ResetSeenDiscoveries();
            EvolutionShowcaseController.Instance?.ResetForNewRun();
            _demoEndPending = false;
            Time.timeScale = 1f;
            Scene active = SceneManager.GetActiveScene();
            SceneManager.LoadScene(active.buildIndex);
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        public void ResetTutorialAndDiscoveriesDebug()
        {
            TutorialDirector.Instance?.ResetTutorialFlagForQA();
            DiscoverySpotlightManager.Instance?.ResetSeenDiscoveries();
            SaveSystem.Instance?.SaveNow();
            PrimordiaAudio.Instance?.PlayUiClick();
            Debug.Log("[PRIMORDIA][QA] tutorialCompleted y seenDiscoveries reiniciados.");
        }
#endif

        public void TriggerScaleExpansion()
        {
            if (Mode != PrimordiaMode.Playing) return;
            if (ScaleSpaceManager.Instance == null || EconomyManager.Instance == null) return;
            if (!EconomyManager.Instance.CanExpandScale) return;

            EconomyManager.Instance.ConsumeAscensionCost();
            int nextScale = Mathf.Clamp(EconomyManager.Instance.CurrentScaleIndex + 1, 2, ScaleSpaceManager.Instance.MaxRegisteredScaleIndex);
            ScaleSpaceManager.Instance.TransitionToScale(nextScale);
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

            if (kb.f12Key.wasPressedThisFrame && (Application.isEditor || Debug.isDebugBuild))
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
                if (UI.PrimordiaHUD.Instance != null && UI.PrimordiaHUD.Instance.IsGraphicsModalOpen)
                {
                    UI.PrimordiaHUD.Instance.CloseGraphicsPanel();
                    return;
                }
                if (Mode == PrimordiaMode.DemoEnd)
                {
                    ContinueExploringAfterDemoEnd();
                    return;
                }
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

            if (Mode == PrimordiaMode.MutagenicChoice)
            {
                if (kb.digit1Key.wasPressedThisFrame)
                    UI.PrimordiaHUD.Instance?.SelectMutagenicCard(0);
                else if (kb.digit2Key.wasPressedThisFrame)
                    UI.PrimordiaHUD.Instance?.SelectMutagenicCard(1);
                else if (kb.digit3Key.wasPressedThisFrame)
                    UI.PrimordiaHUD.Instance?.SelectMutagenicCard(2);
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

            if ((Application.isEditor || Debug.isDebugBuild) && Mode == PrimordiaMode.Playing)
            {
                if (DevModeEnabled)
                {
                    if (kb.digit1Key.wasPressedThisFrame)
                        InspectScale(1);
                    else if (kb.digit2Key.wasPressedThisFrame)
                        InspectScale(2);
                    else if (kb.digit3Key.wasPressedThisFrame)
                        InspectScale(3);
                }

                if (DevModeEnabled || Application.isEditor)
                {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                    if (kb.f1Key.wasPressedThisFrame)
                        ResetTutorialAndDiscoveriesDebug();
                    else
#endif
                    if (kb.f2Key.wasPressedThisFrame)
                    {
                        EcosystemEventManager.Instance?.SpawnCatalyticEnzymeDebug();
                        PrimordiaAudio.Instance?.PlayUiClick();
                    }
                    else if (kb.f3Key.wasPressedThisFrame)
                    {
                        PredatorManager.Instance?.TriggerLeviathanDuelDebug();
                        PrimordiaAudio.Instance?.PlayUiClick();
                    }
                    else if (kb.f4Key.wasPressedThisFrame)
                    {
                        EcosystemEventManager.Instance?.SpawnMutagenicNucleusDebug();
                        PrimordiaAudio.Instance?.PlayUiClick();
                    }
                    else if (kb.f5Key.wasPressedThisFrame)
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
                    else if (kb.f11Key.wasPressedThisFrame)
                        EcosystemEventManager.Instance?.TriggerDetritusFallEvent();
                }
            }
        }
    }
}
