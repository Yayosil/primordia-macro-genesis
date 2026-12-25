#pragma warning disable UAC0009
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Primordia.Audio;
using Primordia.Economy;
using Primordia.Gameplay;
using Primordia.Persistence;
using Primordia.Player;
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
        EvolutionShowcase = 8,
        EraAbilityReveal = 9,
        KeystoneChoice = 10,
        Era3Climax = 11,
        Era4Reveal = 12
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
        public int ActiveEraAbilityModalScale { get; private set; }
        private bool _demoEndPending;
        private readonly HashSet<int> _seenEraAbilityModals = new HashSet<int>();
        private int _pendingEraAbilityScale;
        private float _bossHitstopRemaining;
        private float _levelUpModalDelayRemaining;
        private bool _delayedLevelUpWaiting;
        private bool _pendingKeystoneChoice;
        private int _lastKeystoneTaxonEra = -1;
        private int _lastKeystoneTaxonStage = -1;
        private float _climaxElapsed;
        private const float ClimaxTotalDuration = 4.2f;
        public float ClimaxElapsed => _climaxElapsed;
        public int CurrentClimaxWhisperIndex => _climaxElapsed < 1.4f ? 0 : (_climaxElapsed < 2.8f ? 1 : 2);
        public bool CanSkipClimax => _climaxElapsed >= 1.5f;

        public bool HasSeenEraAbilityModal(int scaleIndex) => _seenEraAbilityModals.Contains(scaleIndex);
        public void LoadSeenEraAbilityModals(List<int> scales)
        {
            _seenEraAbilityModals.Clear();
            if (scales == null) return;
            for (int i = 0; i < scales.Count; i++)
                if (scales[i] >= 2) _seenEraAbilityModals.Add(scales[i]);
        }
        public List<int> ExportSeenEraAbilityModals() => new List<int>(_seenEraAbilityModals);
        public void ResetSeenEraAbilityModals()
        {
            _seenEraAbilityModals.Clear();
            _pendingEraAbilityScale = 0;
            ActiveEraAbilityModalScale = 0;
        }
        public void RequestEraAbilityRevealIfUnseen(int scaleIndex)
        {
            if (scaleIndex >= 2 && !_seenEraAbilityModals.Contains(scaleIndex))
                _pendingEraAbilityScale = scaleIndex;
        }
        public void TriggerBossKillClimax(float hitstopSeconds = 0.18f, float modalDelaySeconds = 1.2f)
        {
            _bossHitstopRemaining = Mathf.Max(_bossHitstopRemaining, hitstopSeconds);
            _levelUpModalDelayRemaining = Mathf.Max(_levelUpModalDelayRemaining, modalDelaySeconds);
            if (Mode == PrimordiaMode.Playing && _bossHitstopRemaining > 0f)
                Time.timeScale = 0.20f;
        }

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
            {
                EconomyManager.Instance.LevelUpTriggered -= OnLevelUpTriggered;
                EconomyManager.Instance.TaxonomicFormUnlocked -= OnTaxonomicFormUnlockedForKeystone;
                EconomyManager.Instance.TechAssimilationMilestoneReached -= OnTechAssimilationMilestone;
            }
            if (ScaleSpaceManager.Instance != null)
                ScaleSpaceManager.Instance.ScaleChanged -= OnScaleChangedForAbilityModal;
            if (PredatorManager.Instance != null)
                PredatorManager.Instance.Era3ColossusDefeated -= OnEra3ColossusDefeatedForClimax;
            if (Scale3MycorrhizalRig.Instance != null)
                Scale3MycorrhizalRig.Instance.MotherNodeAwakened -= OnMotherNodeAwakenedForClimax;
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
                EconomyManager.Instance?.ApplyLoadedGenomeState(
                    save.symbioticAffinity,
                    save.seismicAffinity,
                    save.techRadAffinity,
                    save.unlockedKeystones,
                    save.era1Mastery100,
                    save.era2Mastery100,
                    save.era3Mastery100,
                    save.techAssimilationPoints,
                    save.secretFlightUnlocked,
                    save.era3ClimaxSeen);
                EcosystemEventManager.Instance?.RestoreMutagenicStep(save.mutagenicPityStep);
                PredatorManager.Instance?.RestoreRunStats(save.totalPredatorsDevoured, save.totalLeviathansDefeated, save.era3ColossiDefeated);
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
                EconomyManager.Instance.TaxonomicFormUnlocked -= OnTaxonomicFormUnlockedForKeystone;
                EconomyManager.Instance.TaxonomicFormUnlocked += OnTaxonomicFormUnlockedForKeystone;
                EconomyManager.Instance.TechAssimilationMilestoneReached -= OnTechAssimilationMilestone;
                EconomyManager.Instance.TechAssimilationMilestoneReached += OnTechAssimilationMilestone;
            }

            TutorialDirector.Instance?.InitializeFromSave(save != null && save.tutorialCompleted, startScale);
            DiscoverySpotlightManager.Instance?.LoadSeenIds(save != null ? save.seenDiscoveries : null);
            LoadSeenEraAbilityModals(save != null ? save.seenEraAbilityModals : null);

            if (ScaleSpaceManager.Instance != null)
            {
                ScaleSpaceManager.Instance.ScaleChanged -= OnScaleChangedForAbilityModal;
                ScaleSpaceManager.Instance.ScaleChanged += OnScaleChangedForAbilityModal;
            }
            if (PredatorManager.Instance != null)
            {
                PredatorManager.Instance.Era3ColossusDefeated -= OnEra3ColossusDefeatedForClimax;
                PredatorManager.Instance.Era3ColossusDefeated += OnEra3ColossusDefeatedForClimax;
            }
            if (Scale3MycorrhizalRig.Instance != null)
            {
                Scale3MycorrhizalRig.Instance.MotherNodeAwakened -= OnMotherNodeAwakenedForClimax;
                Scale3MycorrhizalRig.Instance.MotherNodeAwakened += OnMotherNodeAwakenedForClimax;
            }

            ScaleSpaceManager.Instance?.InitializeScaleState(startScale);
#if UNITY_EDITOR || DEBUG
            if (UI.PrimordiaDevPanel.Instance == null)
            {
                var devGo = new GameObject("__PrimordiaDevPanel");
                devGo.AddComponent<UI.PrimordiaDevPanel>();
            }
#endif
            if (save != null && startScale >= 3 && save.purifiedMotherNodeIndices != null && save.purifiedMotherNodeIndices.Count > 0)
                Scale3MycorrhizalRig.Instance?.RestorePurifiedMotherNodeIndices(save.purifiedMotherNodeIndices);
            int startStage = EconomyManager.Instance != null ? EconomyManager.Instance.CurrentTaxonomicStage : 0;
            UI.PrimordiaHUD.Instance?.SyncTimelineToState(startScale, startStage);
            if (TutorialDirector.Instance != null && TutorialDirector.Instance.ShouldRunTutorial)
                TutorialDirector.Instance.PrepareIsolatedArenaOnStart();
            GraphicsSettingsManager.Instance?.ApplyAllToSceneControllers();
        }

        private void OnScaleChangedForAbilityModal(int newScaleIndex)
        {
            if (Mode == PrimordiaMode.Title) return;
            if (newScaleIndex >= 2 && !_seenEraAbilityModals.Contains(newScaleIndex))
                _pendingEraAbilityScale = newScaleIndex;
        }

        public void CloseEraAbilityRevealModal()
        {
            if (Mode != PrimordiaMode.EraAbilityReveal) return;
            if (ActiveEraAbilityModalScale >= 2)
                _seenEraAbilityModals.Add(ActiveEraAbilityModalScale);
            ActiveEraAbilityModalScale = 0;
            SaveSystem.Instance?.SaveNow();
            PlayerOrganismController.Instance?.BlockAbilityInputsForSeconds(0.24f);
            Mode = PrimordiaMode.Playing;
            Time.timeScale = 1f;
            PrimordiaAudio.Instance?.PlayUiClick();
            ModeChanged?.Invoke(Mode);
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
            if (_levelUpModalDelayRemaining > 0f && Mode == PrimordiaMode.Playing)
            {
                _delayedLevelUpWaiting = true;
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

        private void OnTechAssimilationMilestone(int totalPoints)
        {
            UI.PrimordiaHUD.Instance?.ShowCombatBanner(
                LocalizationManager.Format("era3.banner.tech_assimilation", totalPoints),
                new Color(0.42f, 1.00f, 0.22f, 1f));
            EconomyManager eco = EconomyManager.Instance;
            if (eco != null && eco.HasAvailableKeystoneChoices(3) && Mode == PrimordiaMode.Playing)
                _pendingKeystoneChoice = true;
        }

        private void OnTaxonomicFormUnlockedForKeystone(int scaleIndex, int stageIndex, string speciesName, string fact)
        {
            if (Mode == PrimordiaMode.Title) return;
            EconomyManager eco = EconomyManager.Instance;
            if (eco == null || !eco.HasAvailableKeystoneChoices(scaleIndex)) return;
            bool shouldTrigger = (stageIndex == 1) || (stageIndex == 3 && eco.UnlockedKeystones.Count < scaleIndex);
            if (!shouldTrigger) return;
            if (scaleIndex == _lastKeystoneTaxonEra && stageIndex == _lastKeystoneTaxonStage) return;
            _lastKeystoneTaxonEra = scaleIndex;
            _lastKeystoneTaxonStage = stageIndex;
            _pendingKeystoneChoice = true;
        }

        public bool OpenKeystoneChoiceModal()
        {
            EconomyManager eco = EconomyManager.Instance;
            if (eco == null || !eco.HasAvailableKeystoneChoices(eco.CurrentScaleIndex)) return false;
            _pendingKeystoneChoice = false;
            Mode = PrimordiaMode.KeystoneChoice;
            Time.timeScale = 0f;
            PrimordiaAudio.Instance?.PlayMutationChord();
            ModeChanged?.Invoke(Mode);
            return true;
        }

#if UNITY_EDITOR || DEBUG
        public void ForceOpenKeystoneChoiceDev()
        {
            if (Mode == PrimordiaMode.Title) BeginGenesis();
            _pendingKeystoneChoice = false;
            Mode = PrimordiaMode.KeystoneChoice;
            Time.timeScale = 0f;
            PrimordiaAudio.Instance?.PlayMutationChord();
            ModeChanged?.Invoke(Mode);
        }
#endif

        public void CompleteKeystoneChoice()
        {
            if (Mode != PrimordiaMode.KeystoneChoice) return;
            PlayerOrganismController.Instance?.BlockAbilityInputsForSeconds(0.24f);
            Mode = PrimordiaMode.Playing;
            Time.timeScale = 1f;
            SaveSystem.Instance?.SaveNow();
            ModeChanged?.Invoke(Mode);
            if (_demoEndPending) OpenDemoEndScreen();
        }

        public void OpenMutagenicChoiceModal()
        {
            if (Mode != PrimordiaMode.Playing) return;
            EconomyManager eco = EconomyManager.Instance;
            if (eco == null) return;
            bool hasKeystones = eco.HasAvailableKeystoneChoices(eco.CurrentScaleIndex);
            int eligible = eco.EligibleMutagenicAbilityCount;
            if (eligible < 2)
            {
                if (eligible == 1)
                {
                    int idx = eco.SingleEligibleMutagenicAbilityIndex;
                    if (idx == 0) eco.GrantMutagenicDashUpgrade();
                    else if (idx == 1) eco.GrantMutagenicVortexUpgrade();
                    else if (idx == 2) eco.GrantMutagenicLeapUpgrade();
                    if (hasKeystones && eco.UnlockedKeystones.Count < eco.CurrentScaleIndex)
                        _pendingKeystoneChoice = true;
                }
                else
                {
                    eco.ActivateMutagenicFrenzy();
                    PrimordiaAudio.Instance?.PlayMutagenicFrenzyStart();
                    if (hasKeystones)
                    {
                        OpenKeystoneChoiceModal();
                        return;
                    }
                }
                Time.timeScale = 1f;
                return;
            }
            if (hasKeystones && eco.UnlockedKeystones.Count < eco.CurrentScaleIndex)
                _pendingKeystoneChoice = true;
            Mode = PrimordiaMode.MutagenicChoice;
            Time.timeScale = 0f;
            ModeChanged?.Invoke(Mode);
        }

        public void CompleteMutagenicChoice()
        {
            if (Mode != PrimordiaMode.MutagenicChoice) return;
            PlayerOrganismController.Instance?.BlockAbilityInputsForSeconds(0.22f);
            Mode = PrimordiaMode.Playing;
            Time.timeScale = 1f;
            ModeChanged?.Invoke(Mode);
            if (_demoEndPending) OpenDemoEndScreen();
        }

        private void OnMotherNodeAwakenedForClimax(int index, int awakeCount)
        {
            CheckTriggerEra3Climax();
        }

        private void OnEra3ColossusDefeatedForClimax(int colossiDefeated)
        {
            CheckTriggerEra3Climax();
        }

        private void CheckTriggerEra3Climax()
        {
            if (Mode != PrimordiaMode.Playing) return;
            EconomyManager eco = EconomyManager.Instance;
            Scale3MycorrhizalRig rig = Scale3MycorrhizalRig.Instance;
            PredatorManager pm = PredatorManager.Instance;
            if (eco == null || rig == null || pm == null) return;
            if (eco.CurrentScaleIndex < 3 || eco.Era3ClimaxSeen) return;
            if (rig.TotalMotherNodes > 0 && rig.AwakeMotherNodeCount >= rig.TotalMotherNodes && pm.Era3ColossiDefeated >= 1)
                BeginEra3Climax();
        }

        public void BeginEra3Climax(bool force = false)
        {
            if (!force && EconomyManager.Instance != null && EconomyManager.Instance.Era3ClimaxSeen) return;
            EvolutionShowcaseController.Instance?.ResetForNewRun();
            _climaxElapsed = 0f;
            Mode = PrimordiaMode.Era3Climax;
            Time.timeScale = 1f;
            Vector3 pivot = PlayerOrganismController.Instance != null ? PlayerOrganismController.Instance.transform.position : Vector3.zero;
            Primordia.Visuals.ShockwavePulseEffect.Instance?.SpawnPulse(pivot, 24f);
            Primordia.Visuals.OrbitalCameraRig.Instance?.BeginClimaxOrbit(pivot, ClimaxTotalDuration + 0.3f);
            PrimordiaAudio.Instance?.PlayDemoEndFanfare();
            ModeChanged?.Invoke(Mode);
        }

        public void OpenEra4RevealScreen()
        {
            Primordia.Visuals.OrbitalCameraRig.Instance?.EndClimaxOrbit();
            EconomyManager.Instance?.MarkEra3ClimaxSeen();
            SaveSystem.Instance?.SaveNow();
            Mode = PrimordiaMode.Era4Reveal;
            Time.timeScale = 0f;
            ModeChanged?.Invoke(Mode);
        }

        public void ContinueExploringAfterEra4Reveal()
        {
            if (Mode != PrimordiaMode.Era4Reveal) return;
            Primordia.Visuals.OrbitalCameraRig.Instance?.EndClimaxOrbit();
            PlayerOrganismController.Instance?.BlockAbilityInputsForSeconds(0.24f);
            Mode = PrimordiaMode.Playing;
            Time.timeScale = 1f;
            PrimordiaAudio.Instance?.PlayUiClick();
            ModeChanged?.Invoke(Mode);
        }

        public void ReturnToMainMenuWithoutDeletingSave()
        {
            SaveSystem.Instance?.SaveNow();
            Primordia.Visuals.OrbitalCameraRig.Instance?.EndClimaxOrbit();
            Mode = PrimordiaMode.Title;
            Time.timeScale = 1f;
            PrimordiaAudio.Instance?.PlayUiClick();
            ModeChanged?.Invoke(Mode);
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
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            DevModeEnabled = !DevModeEnabled;
            PrimordiaAudio.Instance?.PlayUiClick();
            DevModeChanged?.Invoke(DevModeEnabled);
#endif
        }

        public void CompleteLevelUpChoice()
        {
            if (EconomyManager.Instance != null && EconomyManager.Instance.HasPendingSkillPoints && EconomyManager.Instance.HasAnyUpgradeablePassiveBranch)
            {
                // Mantener abierto el mismo modal sin cerrarlo/reabrirlo: el HUD refresca cartas in-place
                IsLevelUpDeferred = false;
                Mode = PrimordiaMode.LevelUpChoice;
                Time.timeScale = 0f;
                return;
            }
            PlayerOrganismController.Instance?.BlockAbilityInputsForSeconds(0.22f);
            IsLevelUpDeferred = false;
            Mode = PrimordiaMode.Playing;
            Time.timeScale = 1f;
            ModeChanged?.Invoke(Mode);
            if (_demoEndPending) OpenDemoEndScreen();
        }

        private void Update()
        {
            HandleKeyboardShortcuts();

            if (Mode == PrimordiaMode.Era3Climax)
            {
                _climaxElapsed += Time.unscaledDeltaTime;
                if (_climaxElapsed >= ClimaxTotalDuration)
                    OpenEra4RevealScreen();
                return;
            }

            if (_bossHitstopRemaining > 0f && Mode == PrimordiaMode.Playing)
            {
                _bossHitstopRemaining -= Time.unscaledDeltaTime;
                if (_bossHitstopRemaining <= 0f)
                {
                    _bossHitstopRemaining = 0f;
                    Time.timeScale = 1f;
                }
            }

            if (_levelUpModalDelayRemaining > 0f)
            {
                _levelUpModalDelayRemaining -= Time.unscaledDeltaTime;
                if (_levelUpModalDelayRemaining <= 0f && _delayedLevelUpWaiting && Mode == PrimordiaMode.Playing)
                {
                    _delayedLevelUpWaiting = false;
                    EconomyManager e = EconomyManager.Instance;
                    if (e != null && e.HasPendingSkillPoints && e.HasAnyUpgradeablePassiveBranch)
                    {
                        IsLevelUpDeferred = false;
                        Mode = PrimordiaMode.LevelUpChoice;
                        Time.timeScale = 0f;
                        ModeChanged?.Invoke(Mode);
                        return;
                    }
                }
            }

            if (_pendingEraAbilityScale >= 2
                && Mode == PrimordiaMode.Playing
                && (ScaleSpaceManager.Instance == null || !ScaleSpaceManager.Instance.IsTransitioning)
                && (EvolutionShowcaseController.Instance == null || !EvolutionShowcaseController.Instance.HasPendingOrActive)
                && (DiscoverySpotlightManager.Instance == null || !DiscoverySpotlightManager.Instance.IsActive)
                && (TutorialDirector.Instance == null || !TutorialDirector.Instance.IsTutorialActive))
            {
                ActiveEraAbilityModalScale = _pendingEraAbilityScale;
                _pendingEraAbilityScale = 0;
                Mode = PrimordiaMode.EraAbilityReveal;
                Time.timeScale = 0f;
                ModeChanged?.Invoke(Mode);
                return;
            }

            if (_pendingKeystoneChoice
                && Mode == PrimordiaMode.Playing
                && (ScaleSpaceManager.Instance == null || !ScaleSpaceManager.Instance.IsTransitioning)
                && (EvolutionShowcaseController.Instance == null || !EvolutionShowcaseController.Instance.HasPendingOrActive)
                && (DiscoverySpotlightManager.Instance == null || !DiscoverySpotlightManager.Instance.IsActive)
                && (TutorialDirector.Instance == null || !TutorialDirector.Instance.IsTutorialActive))
            {
                OpenKeystoneChoiceModal();
                return;
            }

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
                if (eco.CurrentScaleIndex == 3 && !eco.Era3ClimaxSeen)
                    CheckTriggerEra3Climax();
                else if (_demoEndPending || eco.ShouldTriggerDemoEnd)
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
            && _pendingEraAbilityScale == 0
            && (TutorialDirector.Instance == null || !TutorialDirector.Instance.IsTutorialActive)
            && (DiscoverySpotlightManager.Instance == null || !DiscoverySpotlightManager.Instance.IsActive)
            && (ScaleSpaceManager.Instance == null || !ScaleSpaceManager.Instance.IsTransitioning);

        public bool CanStartDiscoverySpotlight =>
            Mode == PrimordiaMode.Playing
            && _pendingEraAbilityScale == 0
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
            PlayerOrganismController.Instance?.BlockAbilityInputsForSeconds(0.22f);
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
            PlayerOrganismController.Instance?.BlockAbilityInputsForSeconds(0.22f);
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
            ResetSeenEraAbilityModals();
            EvolutionShowcaseController.Instance?.ResetForNewRun();
            _demoEndPending = false;
            _pendingKeystoneChoice = false;
            _lastKeystoneTaxonEra = -1;
            _lastKeystoneTaxonStage = -1;
            _bossHitstopRemaining = 0f;
            _levelUpModalDelayRemaining = 0f;
            _delayedLevelUpWaiting = false;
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
            if (!EconomyManager.Instance.CanAscendNextEra) return;

            EconomyManager.Instance.ConsumeAscensionCost();
            ScaleSpaceManager.Instance.AdvanceToNextScale();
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

            if (Mode == PrimordiaMode.Era3Climax)
            {
                if (CanSkipClimax && (kb.spaceKey.wasPressedThisFrame || (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)))
                    OpenEra4RevealScreen();
                return;
            }

            if (Mode == PrimordiaMode.Era4Reveal)
            {
                if (kb.escapeKey.wasPressedThisFrame)
                    ContinueExploringAfterEra4Reveal();
                return;
            }

            if (Mode == PrimordiaMode.EraAbilityReveal)
            {
                if (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame)
                    CloseEraAbilityRevealModal();
                return;
            }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (kb.f12Key.wasPressedThisFrame)
            {
                ToggleDevMode();
                return;
            }
#endif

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

            if (Mode == PrimordiaMode.KeystoneChoice)
            {
                if (UI.PrimordiaHUD.Instance != null && UI.PrimordiaHUD.Instance.IsDnaMutationAnimating)
                {
                    if (kb.anyKey.wasPressedThisFrame)
                        UI.PrimordiaHUD.Instance.TrySkipDnaMutationAnimation();
                    return;
                }
                if (kb.digit1Key.wasPressedThisFrame)
                    UI.PrimordiaHUD.Instance?.SelectKeystoneCard(0);
                else if (kb.digit2Key.wasPressedThisFrame)
                    UI.PrimordiaHUD.Instance?.SelectKeystoneCard(1);
                else if (kb.digit3Key.wasPressedThisFrame)
                    UI.PrimordiaHUD.Instance?.SelectKeystoneCard(2);
                return;
            }

            if (Mode == PrimordiaMode.Playing
                && kb.gKey.wasPressedThisFrame
                && EconomyManager.Instance != null
                && EconomyManager.Instance.CanAscendNextEra
                && (ScaleSpaceManager.Instance == null || !ScaleSpaceManager.Instance.IsTransitioning))
            {
                TriggerScaleExpansion();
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

#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (Mode == PrimordiaMode.Playing)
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
                    if (kb.f1Key.wasPressedThisFrame)
                        ResetTutorialAndDiscoveriesDebug();
                    else if (kb.f2Key.wasPressedThisFrame)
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
#endif
        }
    }
}
