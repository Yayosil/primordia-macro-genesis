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
        Era4Reveal = 12,
        PathwaysTutorial = 13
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
        private readonly HashSet<int> _seenEraAbilityModals = new HashSet<int>();
        private int _pendingEraAbilityScale;
        private float _bossHitstopRemaining;
        private float _microHitstopRemaining;
        private float _levelUpModalDelayRemaining;
        private bool _delayedLevelUpWaiting;
        private bool _wasTutorialActive;
        private float _pathwaysTutorialDelayRemaining;
        public bool HasPendingKeystoneChoice { get; private set; }
        public bool IsAscensionKeystonePending => _pendingAscensionAfterKeystone;
        private bool _pendingAscensionAfterKeystone;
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
            _microHitstopRemaining = 0f;
            _levelUpModalDelayRemaining = Mathf.Max(_levelUpModalDelayRemaining, modalDelaySeconds);
            if (Mode == PrimordiaMode.Playing && _bossHitstopRemaining > 0f)
                Time.timeScale = 0.20f;
        }

        public void TriggerMicroHitstop(float durationSeconds = 0.028f)
        {
            if (Mode != PrimordiaMode.Playing || _bossHitstopRemaining > 0f) return;
            _microHitstopRemaining = Mathf.Max(_microHitstopRemaining, Mathf.Clamp(durationSeconds, 0.01f, 0.05f));
            Time.timeScale = 0.16f;
        }

        private void ClearHitstopTimers()
        {
            _bossHitstopRemaining = 0f;
            _microHitstopRemaining = 0f;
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
                EconomyManager.Instance.TechAssimilationMilestoneReached -= OnTechAssimilationMilestone;
            }
            if (ScaleSpaceManager.Instance != null)
                ScaleSpaceManager.Instance.ScaleChanged -= OnScaleChangedForAbilityModal;
            if (PredatorManager.Instance != null)
            {
                PredatorManager.Instance.Era3ColossusDefeated -= OnEra3ColossusDefeatedForClimax;
                PredatorManager.Instance.Era3PredatorSlain -= OnEra3PredatorSlainForClimax;
            }
            if (Scale3MycorrhizalRig.Instance != null)
                Scale3MycorrhizalRig.Instance.MotherNodeAwakened -= OnMotherNodeAwakenedForClimax;
            if (Scale3ChunkManager.Instance != null)
                Scale3ChunkManager.Instance.RuinAssimilated -= OnEra3RuinAssimilatedForClimax;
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
                    save.era3ClimaxSeen,
                    save.lockedEvolutionBranch,
                    save.microplasticsCollected,
                    save.pathwaysTutorialShown,
                    save.broodAllyNutrientsCollected);
                EconomyManager.Instance?.SetEraPlayTimes(save.era1PlayTimeSeconds, save.era2PlayTimeSeconds, save.era3PlayTimeSeconds);
                EconomyManager.Instance?.SetHighestScaleReached(save.highestScaleReached);
                EconomyManager.Instance?.SetEraMutationIds(save.eraMutationIds);
                EconomyManager.Instance?.SetEraMaxedBranches(save.era1MaxedBranches, save.era2MaxedBranches);
                HasPendingKeystoneChoice = false;
                _pendingAscensionAfterKeystone = false;
                EcosystemEventManager.Instance?.RestoreMutagenicStep(save.mutagenicPityStep);
                PredatorManager.Instance?.RestoreRunStats(save.totalPredatorsDevoured, save.totalLeviathansDefeated, save.era3ColossiDefeated, save.era3PredatorsSlain);
            }

            if (EconomyManager.Instance != null)
            {
                EconomyManager.Instance.LevelUpTriggered -= OnLevelUpTriggered;
                EconomyManager.Instance.LevelUpTriggered += OnLevelUpTriggered;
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
                PredatorManager.Instance.Era3PredatorSlain -= OnEra3PredatorSlainForClimax;
                PredatorManager.Instance.Era3PredatorSlain += OnEra3PredatorSlainForClimax;
            }
            if (Scale3MycorrhizalRig.Instance != null)
            {
                Scale3MycorrhizalRig.Instance.MotherNodeAwakened -= OnMotherNodeAwakenedForClimax;
                Scale3MycorrhizalRig.Instance.MotherNodeAwakened += OnMotherNodeAwakenedForClimax;
            }
            if (Scale3ChunkManager.Instance != null)
            {
                Scale3ChunkManager.Instance.RuinAssimilated -= OnEra3RuinAssimilatedForClimax;
                Scale3ChunkManager.Instance.RuinAssimilated += OnEra3RuinAssimilatedForClimax;
            }

            ScaleSpaceManager.Instance?.InitializeScaleState(startScale);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (UI.PrimordiaDevPanel.Instance == null)
            {
                var devGo = new GameObject("__PrimordiaDevPanel");
                devGo.AddComponent<UI.PrimordiaDevPanel>();
            }
            UI.PrimordiaDevPanel.Instance?.BindGameController(this);
#endif
            if (save != null && startScale >= 3 && save.purifiedMotherNodeIndices != null && save.purifiedMotherNodeIndices.Count > 0)
                Scale3MycorrhizalRig.Instance?.RestorePurifiedMotherNodeIndices(save.purifiedMotherNodeIndices);
            if (save != null && startScale >= 3 && save.assimilatedRuinIndices != null && save.assimilatedRuinIndices.Count > 0)
                Scale3ChunkManager.Instance?.RestoreAssimilatedRuinIndices(save.assimilatedRuinIndices);
            if (startScale >= 3)
            {
                Scale3ChunkManager.Instance?.RefreshRuinZoneVisualsForPathway(force: true);
                if (Scale3ChunkManager.Instance != null)
                {
                    Scale3ChunkManager.Instance.RuinAssimilated -= OnEra3RuinAssimilatedForClimax;
                    Scale3ChunkManager.Instance.RuinAssimilated += OnEra3RuinAssimilatedForClimax;
                }
            }
            int startStage = EconomyManager.Instance != null ? EconomyManager.Instance.CurrentTaxonomicStage : 0;
            UI.PrimordiaHUD.Instance?.SyncTimelineToState(startScale, startStage);
            if (TutorialDirector.Instance != null && TutorialDirector.Instance.ShouldRunTutorial)
                TutorialDirector.Instance.PrepareIsolatedArenaOnStart();
            GraphicsSettingsManager.Instance?.ApplyAllToSceneControllers();
            UI.PrimordiaHUD.Instance?.SyncAudioControlsFromSettings();
        }

        private void OnScaleChangedForAbilityModal(int newScaleIndex)
        {
            if (newScaleIndex >= 3)
            {
                if (Scale3MycorrhizalRig.Instance != null)
                {
                    Scale3MycorrhizalRig.Instance.MotherNodeAwakened -= OnMotherNodeAwakenedForClimax;
                    Scale3MycorrhizalRig.Instance.MotherNodeAwakened += OnMotherNodeAwakenedForClimax;
                }
                Scale3ChunkManager.Instance?.RefreshRuinZoneVisualsForPathway(force: true);
                if (Scale3ChunkManager.Instance != null)
                {
                    Scale3ChunkManager.Instance.RuinAssimilated -= OnEra3RuinAssimilatedForClimax;
                    Scale3ChunkManager.Instance.RuinAssimilated += OnEra3RuinAssimilatedForClimax;
                }
            }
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
            EconomyManager eco = EconomyManager.Instance;
            if (eco == null || !eco.HasAnyUpgradeablePassiveBranch || !eco.HasPendingSkillPoints)
            {
                IsLevelUpDeferred = false;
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
                return;

            IsLevelUpDeferred = false;
            ClearHitstopTimers();
            Mode = PrimordiaMode.LevelUpChoice;
            Time.timeScale = 0f;
            ModeChanged?.Invoke(Mode);
        }

        public void DeferLevelUpChoice()
        {
            if (Mode != PrimordiaMode.LevelUpChoice) return;
            IsLevelUpDeferred = EconomyManager.Instance != null && EconomyManager.Instance.HasPendingSkillPoints;
            ClearHitstopTimers();
            Mode = PrimordiaMode.Playing;
            Time.timeScale = 1f;
            PrimordiaAudio.Instance?.PlayUiClick();
            ModeChanged?.Invoke(Mode);
        }

        public void OpenDeferredLevelUpModal()
        {
            if (Mode != PrimordiaMode.Playing) return;
            if (EconomyManager.Instance == null || !EconomyManager.Instance.HasPendingSkillPoints || !EconomyManager.Instance.HasAnyUpgradeablePassiveBranch) return;
            IsLevelUpDeferred = false;
            ClearHitstopTimers();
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
        }

        public bool OpenKeystoneChoiceModal()
        {
            EconomyManager eco = EconomyManager.Instance;
            if (eco == null || !eco.HasAvailableKeystoneChoices(eco.CurrentScaleIndex)) return false;
            ClearHitstopTimers();
            HasPendingKeystoneChoice = true;
            Mode = PrimordiaMode.KeystoneChoice;
            Time.timeScale = 0f;
            PrimordiaAudio.Instance?.PlayMutationChord();
            ModeChanged?.Invoke(Mode);
            return true;
        }

        public void DeferKeystoneChoice()
        {
            if (Mode != PrimordiaMode.KeystoneChoice) return;
            if (UI.PrimordiaHUD.Instance != null && UI.PrimordiaHUD.Instance.IsDnaMutationAnimating) return;
            HasPendingKeystoneChoice = false;
            _pendingAscensionAfterKeystone = false;
            ClearHitstopTimers();
            PlayerOrganismController.Instance?.BlockAbilityInputsForSeconds(0.24f);
            Mode = PrimordiaMode.Playing;
            Time.timeScale = 1f;
            SaveSystem.Instance?.SaveNow();
            PrimordiaAudio.Instance?.PlayUiClick();
            ModeChanged?.Invoke(Mode);
        }

        public bool ReopenDeferredKeystoneModal()
        {
            if (Mode != PrimordiaMode.Playing) return false;
            return OpenKeystoneChoiceModal();
        }

        public void OpenPathwaysTutorial(bool force = false)
        {
            EconomyManager eco = EconomyManager.Instance;
            if (!force && eco != null && eco.PathwaysTutorialShown) return;
            if (Mode != PrimordiaMode.Playing && Mode != PrimordiaMode.LevelUpChoice) return;
            Mode = PrimordiaMode.PathwaysTutorial;
            Time.timeScale = 0f;
            PrimordiaAudio.Instance?.PlayUiClick();
            ModeChanged?.Invoke(Mode);
        }

        public void ClosePathwaysTutorial()
        {
            if (Mode != PrimordiaMode.PathwaysTutorial) return;
            EconomyManager.Instance?.MarkPathwaysTutorialShown();
            SaveSystem.Instance?.SaveNow();
            PlayerOrganismController.Instance?.BlockAbilityInputsForSeconds(0.22f);
            Mode = PrimordiaMode.Playing;
            Time.timeScale = 1f;
            PrimordiaAudio.Instance?.PlayUiClick();
            ModeChanged?.Invoke(Mode);
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        public void ForceOpenKeystoneChoiceDev()
        {
            if (Mode == PrimordiaMode.Title) BeginGenesis();
            HasPendingKeystoneChoice = true;
            _pendingAscensionAfterKeystone = false;
            Mode = PrimordiaMode.KeystoneChoice;
            Time.timeScale = 0f;
            PrimordiaAudio.Instance?.PlayMutationChord();
            ModeChanged?.Invoke(Mode);
        }

        public void JumpToEraDev(int scaleIndex, EvolutionBranch fallbackBranch = EvolutionBranch.Symbiotic)
        {
            int targetScale = Mathf.Clamp(scaleIndex, 1, 3);

            // 1. Saltar tutorial y cancelar cualquier modal/showcase activo o pendiente
            if (TutorialDirector.Instance != null && TutorialDirector.Instance.IsTutorialActive)
                TutorialDirector.Instance.ForceSkipTutorialForQA();

            EconomyManager eco = EconomyManager.Instance;
            eco?.MarkPathwaysTutorialShown();

            _seenEraAbilityModals.Add(2);
            _seenEraAbilityModals.Add(3);
            _pendingEraAbilityScale = 0;
            ActiveEraAbilityModalScale = 0;
            HasPendingKeystoneChoice = false;
            _pendingAscensionAfterKeystone = false;
            _delayedLevelUpWaiting = false;
            _pathwaysTutorialDelayRemaining = 0f;
            ClearHitstopTimers();
            EvolutionShowcaseController.Instance?.ResetForNewRun();

            // 2. Si estamos en el Menu Principal, iniciar partida limpia antes de saltar
            if (Mode == PrimordiaMode.Title)
            {
                Mode = PrimordiaMode.Playing;
                Time.timeScale = 1f;
                ModeChanged?.Invoke(Mode);
            }

            // 3. Si saltamos a Era II o III sin via bloqueada, asignar una via activa valida
            if (targetScale >= 2 && eco != null && eco.LockedEvolutionBranch == EvolutionBranch.None)
            {
                EvolutionBranch branchToUse = fallbackBranch == EvolutionBranch.None
                    ? EvolutionBranch.Symbiotic
                    : fallbackBranch;
                eco.SetDevDominantBranch(branchToUse, branchToUse == EvolutionBranch.TechRadioactive ? 6 : 0);
            }

            // 4. Ejecutar transicion completa de escala
            ScaleSpaceManager.Instance?.InitializeScaleState(targetScale);

            // Re-asegurar supresion de modales tras ScaleChanged
            _pendingEraAbilityScale = 0;
            ActiveEraAbilityModalScale = 0;
            EvolutionShowcaseController.Instance?.ResetForNewRun();

            PlayerOrganismController player = PlayerOrganismController.Instance;
            if (player != null)
            {
                if (targetScale < 3)
                    player.SetDevApexVisualOverride(false);
                else
                    player.EnsureEra3PbrFormsInstalled();

                int stage = eco != null ? eco.CurrentTaxonomicStage : 0;
                player.ForceRefreshDevFormVisuals(stage, snapGroundAndScale: true);

                if (targetScale >= 3)
                {
                    Scale3MycorrhizalRig.Instance?.SyncSlidingTerrainToPlayer(player.transform.position, force: true);
                    Scale3ChunkManager.Instance?.UpdateForPlayerPosition(player.transform.position, forceRefresh: true);
                    Scale3ChunkManager.Instance?.RefreshRuinZoneVisualsForPathway(force: true);
                }
            }

            Mode = PrimordiaMode.Playing;
            Time.timeScale = 1f;
            ModeChanged?.Invoke(Mode);

            int curStage = eco != null ? eco.CurrentTaxonomicStage : 0;
            UI.PrimordiaHUD.Instance?.SyncTimelineToState(targetScale, curStage);
        }
#endif

        public void CompleteKeystoneChoice()
        {
            if (Mode != PrimordiaMode.KeystoneChoice) return;
            bool shouldAscend = _pendingAscensionAfterKeystone;
            HasPendingKeystoneChoice = false;
            _pendingAscensionAfterKeystone = false;
            PlayerOrganismController.Instance?.BlockAbilityInputsForSeconds(0.24f);
            Mode = PrimordiaMode.Playing;
            Time.timeScale = 1f;
            SaveSystem.Instance?.SaveNow();
            ModeChanged?.Invoke(Mode);
            EconomyManager.Instance?.FlushPendingSecretFlightCelebration();
            if (shouldAscend)
                ExecuteAscensionToNextScale();
            else
                CheckTriggerEra3Climax();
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
            PlayerOrganismController.Instance?.BlockAbilityInputsForSeconds(0.22f);
            Mode = PrimordiaMode.Playing;
            Time.timeScale = 1f;
            ModeChanged?.Invoke(Mode);
        }

        private void OnMotherNodeAwakenedForClimax(int index, int awakeCount)
        {
            int total = Scale3MycorrhizalRig.Instance != null ? Scale3MycorrhizalRig.Instance.TotalMotherNodes : 7;
            EconomyManager.Instance?.RecordMotherNodePurifiedAffinity(awakeCount, total);
            CheckTriggerEra3Climax();
        }

        private void OnEra3ColossusDefeatedForClimax(int colossiDefeated)
        {
            CheckTriggerEra3Climax();
        }

        private void OnEra3PredatorSlainForClimax(int predatorsSlain)
        {
            CheckTriggerEra3Climax();
        }

        private void OnEra3RuinAssimilatedForClimax(int ruinIdx, int totalAssimilated)
        {
            CheckTriggerEra3Climax();
        }

        public void EvaluateEra3ClimaxNowForQA() => CheckTriggerEra3Climax();

        public bool IsEra3PathwayGoalMet(EconomyManager eco)
        {
            if (eco == null || eco.CurrentScaleIndex < 3) return false;
            EvolutionBranch path = PlayerOrganismController.ResolveEra3Pathway(eco);
            if (path == EvolutionBranch.Seismic)
            {
                PredatorManager pm = PredatorManager.Instance;
                return pm != null && pm.Era3ColossiDefeated >= 1 && pm.Era3PredatorsSlain >= 10;
            }
            if (path == EvolutionBranch.Symbiotic)
            {
                Scale3MycorrhizalRig rig = Scale3MycorrhizalRig.Instance;
                return rig != null && rig.TotalMotherNodes > 0 && rig.AwakeMotherNodeCount >= rig.TotalMotherNodes;
            }
            if (path == EvolutionBranch.TechRadioactive)
            {
                Scale3ChunkManager cm = Scale3ChunkManager.Instance;
                return cm != null && cm.AssimilatedRuinCount >= Scale3ChunkManager.TargetAssimilatedRuins;
            }
            return false;
        }

        private void CheckTriggerEra3Climax()
        {
            if (Mode != PrimordiaMode.Playing) return;
            EconomyManager eco = EconomyManager.Instance;
            if (eco == null || eco.CurrentScaleIndex < 3 || eco.Era3ClimaxSeen) return;

            if (IsEra3PathwayGoalMet(eco) && eco.HasEra3FinalForm && eco.HasEra3ThirdMutation)
                BeginEra3Climax();
        }

        public void BeginEra3Climax(bool force = false)
        {
            if (!force && EconomyManager.Instance != null && EconomyManager.Instance.Era3ClimaxSeen) return;
            ClearHitstopTimers();
            if (EconomyManager.Instance != null)
            {
                SaveSystem.MarkDestinyCompleted(PlayerOrganismController.ResolveEra3Pathway(EconomyManager.Instance));
                EconomyManager.Instance.EvaluateSecretFormUnlockOnClimax();
            }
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
            ClearHitstopTimers();
            if (EconomyManager.Instance != null)
            {
                SaveSystem.MarkDestinyCompleted(PlayerOrganismController.ResolveEra3Pathway(EconomyManager.Instance));
                EconomyManager.Instance.MarkEra3ClimaxSeen();
            }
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
            EconomyManager.Instance?.FlushPendingSecretFlightCelebration();
            CheckTriggerEra3Climax();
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
                    if (_microHitstopRemaining <= 0f)
                        Time.timeScale = 1f;
                }
            }
            else if (_microHitstopRemaining > 0f && Mode == PrimordiaMode.Playing)
            {
                _microHitstopRemaining -= Time.unscaledDeltaTime;
                if (_microHitstopRemaining <= 0f)
                {
                    _microHitstopRemaining = 0f;
                    Time.timeScale = 1f;
                }
            }
            else if (Mode != PrimordiaMode.Playing && (_bossHitstopRemaining > 0f || _microHitstopRemaining > 0f))
            {
                ClearHitstopTimers();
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

            EconomyManager eco = EconomyManager.Instance;
            if (eco == null) return;

            if (TutorialDirector.Instance != null && TutorialDirector.Instance.IsTutorialActive)
            {
                _wasTutorialActive = true;
                _pathwaysTutorialDelayRemaining = 2.6f;
            }
            else if (_wasTutorialActive && _pathwaysTutorialDelayRemaining > 0f)
            {
                _pathwaysTutorialDelayRemaining = Mathf.Max(0f, _pathwaysTutorialDelayRemaining - Time.unscaledDeltaTime);
            }

            if (Mode == PrimordiaMode.Playing
                && eco.CurrentScaleIndex == 1
                && !eco.PathwaysTutorialShown
                && _pathwaysTutorialDelayRemaining <= 0f
                && (UI.PrimordiaHUD.Instance == null || !UI.PrimordiaHUD.Instance.IsTutorialPanelVisible)
                && (ScaleSpaceManager.Instance == null || !ScaleSpaceManager.Instance.IsTransitioning)
                && (EvolutionShowcaseController.Instance == null || !EvolutionShowcaseController.Instance.HasPendingOrActive)
                && (DiscoverySpotlightManager.Instance == null || !DiscoverySpotlightManager.Instance.IsActive)
                && (TutorialDirector.Instance == null || !TutorialDirector.Instance.IsTutorialActive))
            {
                bool nearToxic = false;
                if (PlayerOrganismController.Instance != null)
                {
                    Vector3 pp = PlayerOrganismController.Instance.transform.position;
                    nearToxic = (pp.x * pp.x + pp.z * pp.z) >= (16.5f * 16.5f);
                }
                if (eco.EraLevel >= 3 || eco.TotalPurchasedLevelsInScale >= 1 || nearToxic)
                {
                    OpenPathwaysTutorial();
                    return;
                }
            }

            if (Mode == PrimordiaMode.Playing)
            {
                eco.TickPlayTime(Time.deltaTime);
                if (eco.CurrentScaleIndex == 3 && !eco.Era3ClimaxSeen)
                    CheckTriggerEra3Climax();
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
                ClearHitstopTimers();
                SaveSystem.Instance?.SaveNow();
                Mode = PrimordiaMode.Paused;
                Time.timeScale = 0f;
                ModeChanged?.Invoke(Mode);
            }
            else if (Mode == PrimordiaMode.Paused)
            {
                ClearHitstopTimers();
                Mode = PrimordiaMode.Playing;
                Time.timeScale = 1f;
                ModeChanged?.Invoke(Mode);
            }
        }

        public void ResetProgressAndRestart()
        {
            ClearHitstopTimers();
            SaveSystem.Instance?.DeleteSaveFile();
            BiologicalCodex.Reset();
            EconomyManager.Instance?.ResetRun();
            PredatorManager.Instance?.ResetRunStats();
            EcosystemEventManager.Instance?.RestoreMutagenicStep(0);
            EcosystemEventManager.Instance?.ResetForScale();
            TutorialDirector.Instance?.ResetForNewGame();
            DiscoverySpotlightManager.Instance?.ResetSeenDiscoveries();
            ResetSeenEraAbilityModals();
            EvolutionShowcaseController.Instance?.ResetForNewRun();
            UI.PrimordiaHUD.Instance?.ClearTransientQueuesForNewRun();
            HasPendingKeystoneChoice = false;
            _pendingAscensionAfterKeystone = false;
            _levelUpModalDelayRemaining = 0f;
            _delayedLevelUpWaiting = false;
            _wasTutorialActive = false;
            _pathwaysTutorialDelayRemaining = 0f;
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
            if (ScaleSpaceManager.Instance.IsTransitioning) return;

            EconomyManager eco = EconomyManager.Instance;
            if (eco.CurrentScaleIndex <= 2)
            {
                if (!eco.CanAscendNextEra) return;
                if (eco.UnlockedKeystones.Count < eco.CurrentScaleIndex && eco.HasAvailableKeystoneChoices(eco.CurrentScaleIndex))
                {
                    _pendingAscensionAfterKeystone = true;
                    OpenKeystoneChoiceModal();
                    return;
                }
                ExecuteAscensionToNextScale();
                return;
            }

            if (eco.CanOpenEra3FinalBifurcation)
            {
                _pendingAscensionAfterKeystone = false;
                OpenKeystoneChoiceModal();
            }
        }

        private void ExecuteAscensionToNextScale()
        {
            EconomyManager eco = EconomyManager.Instance;
            if (eco == null || ScaleSpaceManager.Instance == null || !eco.CanAscendNextEra) return;
            eco.CaptureEraMaxedBranchesOnAscension(eco.CurrentScaleIndex);
            eco.ConsumeAscensionCost();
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

#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (kb.f12Key.wasPressedThisFrame)
            {
                ToggleDevMode();
                return;
            }
#endif

            if (Mode == PrimordiaMode.PathwaysTutorial)
            {
                if (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame)
                    ClosePathwaysTutorial();
                return;
            }

            if (Mode == PrimordiaMode.EraAbilityReveal)
            {
                if (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame)
                    CloseEraAbilityRevealModal();
                return;
            }

            if (kb.tabKey.wasPressedThisFrame)
            {
                if (Mode == PrimordiaMode.KeystoneChoice)
                {
                    if (UI.PrimordiaHUD.Instance == null || !UI.PrimordiaHUD.Instance.IsDnaMutationAnimating)
                        DeferKeystoneChoice();
                    return;
                }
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
                if (Mode == PrimordiaMode.KeystoneChoice)
                {
                    if (UI.PrimordiaHUD.Instance == null || !UI.PrimordiaHUD.Instance.IsDnaMutationAnimating)
                        DeferKeystoneChoice();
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

            if (Mode == PrimordiaMode.Playing && kb.hKey.wasPressedThisFrame)
            {
                if (UI.PrimordiaHUD.Instance == null || !UI.PrimordiaHUD.Instance.IsGraphicsModalOpen)
                    UI.PrimordiaHUD.Instance?.ToggleHudVisibility();
                return;
            }

            if (kb.bKey.wasPressedThisFrame)
            {
                if (Mode == PrimordiaMode.KeystoneChoice)
                {
                    if (UI.PrimordiaHUD.Instance == null || !UI.PrimordiaHUD.Instance.IsDnaMutationAnimating)
                        DeferKeystoneChoice();
                    return;
                }
                if (Mode == PrimordiaMode.Playing || Mode == PrimordiaMode.Paused || Mode == PrimordiaMode.Bichopedia)
                {
                    ToggleBichopedia();
                    return;
                }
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
                && (EconomyManager.Instance.CanAscendNextEra || EconomyManager.Instance.CanOpenEra3FinalBifurcation)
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
