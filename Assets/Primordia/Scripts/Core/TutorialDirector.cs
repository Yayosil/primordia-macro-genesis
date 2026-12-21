using UnityEngine;
using Primordia.Audio;
using Primordia.Economy;
using Primordia.Gameplay;
using Primordia.Persistence;
using Primordia.Player;
using Primordia.Scales;
using Primordia.UI;
using Primordia.Visuals;

namespace Primordia.Core
{
    public enum TutorialStep
    {
        Inactive = 0,
        Move = 1,
        Feed = 2,
        DashEvade = 3,
        PassiveEvolution = 4,
        WorldOpen = 5,
        Completed = 6
    }

    /// <summary>
    /// Director interactivo del tutorial inicial en Era I.
    /// Aisla visualmente la arena al iniciar una partida nueva (tutorialCompleted == false),
    /// guia en 5 pasos con dialogos de vidrio organico y abre suavemente el ecosistema al completar u omitir.
    /// </summary>
    public class TutorialDirector : MonoBehaviour
    {
        public static TutorialDirector Instance { get; private set; }

        private const float AntiSkipSeconds = 0.45f;
        private const float RequiredMoveMeters = 3.5f;
        private const int RequiredAtpNodes = 5;
        private const float Step3SurviveSeconds = 2.2f;
        private const float Step3EscapeDistance = 8.5f;
        private const float WorldOpenDurationSeconds = 1.5f;
        private const float TutorialBoundsRadius = 9.8f;

        private int _startScaleIndex = 1;
        private TutorialStep _step = TutorialStep.Inactive;
        private float _stepAntiSkipTimer;
        private bool _skipWasInteractable;

        // Paso 1: Movimiento
        private Vector3 _lastPlayerPos;
        private float _movedMeters;

        // Paso 2: Alimentacion
        private int _step2AbsorbedCount;

        // Paso 3: Evasion e Impulso [Shift]
        private Transform _tutorialPhageTf;
        private bool _step3Dashed;
        private float _step3SafeTimer;

        // Paso 4: Selector pasivo
        private bool _step4ModalEntered;

        // Paso 5: Apertura suave del mundo
        private float _worldOpenElapsed;

        public bool TutorialCompleted { get; private set; }
        public bool IsTutorialActive { get; private set; }
        public TutorialStep CurrentStep => _step;
        public bool ShouldRunTutorial => !TutorialCompleted && _startScaleIndex == 1;
        public bool ShouldDeferLevelUpModal => IsTutorialActive && _step >= TutorialStep.Move && _step <= TutorialStep.DashEvade;
        public bool AllowDashAbilityInHud => !IsTutorialActive || _step >= TutorialStep.DashEvade;

        private void Awake()
        {
            Instance = this;
        }

        private void OnEnable()
        {
            if (ScaleSpaceManager.Instance != null)
            {
                ScaleSpaceManager.Instance.ScaleChanged -= OnScaleChanged;
                ScaleSpaceManager.Instance.ScaleChanged += OnScaleChanged;
            }
        }

        private void Start()
        {
            if (ScaleSpaceManager.Instance != null)
            {
                ScaleSpaceManager.Instance.ScaleChanged -= OnScaleChanged;
                ScaleSpaceManager.Instance.ScaleChanged += OnScaleChanged;
            }
        }

        private void OnDisable()
        {
            if (ScaleSpaceManager.Instance != null)
                ScaleSpaceManager.Instance.ScaleChanged -= OnScaleChanged;
        }

        private void OnScaleChanged(int scaleIndex)
        {
            if (scaleIndex > 1)
                ForceDismissForHigherEra();
        }

        private void ForceDismissForHigherEra()
        {
            if (!IsTutorialActive && _step != TutorialStep.Inactive)
            {
                PrimordiaHUD.Instance?.HideTutorialDialogue();
                return;
            }
            UnsubscribeGameplayEvents();
            PredatorManager.Instance?.ClearTutorialPhage();
            _tutorialPhageTf = null;
            IsTutorialActive = false;
            _step = TutorialStep.Completed;
            ClearAllIsolationVisuals();
            ResourceNodeManager.Instance?.SetAutoSpawnsPaused(false);
            PredatorManager.Instance?.SetTutorialIsolation(false, clearActive: false);
            EcosystemEventManager.Instance?.SetAutoSpawnsPaused(false);
            PrimordiaHUD.Instance?.HideTutorialDialogue();
        }

        private void OnDestroy()
        {
            if (ScaleSpaceManager.Instance != null)
                ScaleSpaceManager.Instance.ScaleChanged -= OnScaleChanged;
            UnsubscribeGameplayEvents();
            if (Instance == this)
                Instance = null;
        }

        public void InitializeFromSave(bool tutorialCompleted, int startScaleIndex)
        {
            TutorialCompleted = tutorialCompleted;
            _startScaleIndex = Mathf.Max(1, startScaleIndex);
            IsTutorialActive = false;
            _step = tutorialCompleted ? TutorialStep.Completed : TutorialStep.Inactive;
        }

        public void PrepareIsolatedArenaOnStart()
        {
            if (!ShouldRunTutorial)
                return;

            ResourceNodeManager.Instance?.SetAutoSpawnsPaused(true, clearExisting: true);
            PredatorManager.Instance?.SetTutorialIsolation(true, clearActive: true);
            EcosystemEventManager.Instance?.SetAutoSpawnsPaused(true, clearActive: true);

            VolumeAtmosphereController.Instance?.SetTutorialIsolation(1f);
            (ScaleSpaceManager.Instance?.ActiveRig as Scale1MicroscopicRig)?.SetTutorialIsolation(1f);
            OrbitalCameraRig.Instance?.SetTutorialCameraBlend(1f, 11.5f, 46f, snapImmediately: true);
            PlayerOrganismController.Instance?.SetTutorialBoundsRadius(TutorialBoundsRadius);
        }

        public void OnGenesisStarted()
        {
            if (!ShouldRunTutorial)
            {
                ClearAllIsolationVisuals();
                return;
            }

            IsTutorialActive = true;
            SubscribeGameplayEvents();
            EnterStep(TutorialStep.Move);
        }

        public void ResetForNewGame()
        {
            UnsubscribeGameplayEvents();
            TutorialCompleted = false;
            IsTutorialActive = false;
            _step = TutorialStep.Inactive;
            _tutorialPhageTf = null;
        }

        public void ResetTutorialFlagForQA()
        {
            TutorialCompleted = false;
        }

        public void SkipTutorial() => SkipTutorialInternal(ignoreAntiSkip: false);

        public void ForceSkipTutorialForQA() => SkipTutorialInternal(ignoreAntiSkip: true);

        private void SkipTutorialInternal(bool ignoreAntiSkip)
        {
            if (!IsTutorialActive)
                return;
            if (!ignoreAntiSkip && _stepAntiSkipTimer > 0f)
                return;

            PrimordiaAudio.Instance?.PlayUiClick();
            PredatorManager.Instance?.ClearTutorialPhage();
            _tutorialPhageTf = null;
            if (PrimordiaGameController.Instance != null && PrimordiaGameController.Instance.Mode == PrimordiaMode.LevelUpChoice)
                PrimordiaGameController.Instance.DeferLevelUpChoice();

            FinishTutorialImmediate();
        }

        private void SubscribeGameplayEvents()
        {
            UnsubscribeGameplayEvents();
            if (EconomyManager.Instance != null)
                EconomyManager.Instance.ResourceCollected += OnResourceCollected;
            if (PlayerOrganismController.Instance != null)
                PlayerOrganismController.Instance.DashTriggered += OnPlayerDashed;
            if (PredatorManager.Instance != null)
                PredatorManager.Instance.TutorialPhageTouchedPlayer += OnTutorialPhageTouchedPlayer;
            LocalizationManager.OnLanguageChanged -= OnLanguageChanged;
            LocalizationManager.OnLanguageChanged += OnLanguageChanged;
        }

        private void UnsubscribeGameplayEvents()
        {
            LocalizationManager.OnLanguageChanged -= OnLanguageChanged;
            if (EconomyManager.Instance != null)
                EconomyManager.Instance.ResourceCollected -= OnResourceCollected;
            if (PlayerOrganismController.Instance != null)
                PlayerOrganismController.Instance.DashTriggered -= OnPlayerDashed;
            if (PredatorManager.Instance != null)
                PredatorManager.Instance.TutorialPhageTouchedPlayer -= OnTutorialPhageTouchedPlayer;
        }

        private void EnterStep(TutorialStep nextStep)
        {
            _step = nextStep;
            _stepAntiSkipTimer = AntiSkipSeconds;
            _skipWasInteractable = false;

            PlayerOrganismController player = PlayerOrganismController.Instance;
            Vector3 playerPos = player != null ? player.transform.position : Vector3.zero;

            switch (nextStep)
            {
                case TutorialStep.Move:
                    _movedMeters = 0f;
                    _lastPlayerPos = playerPos;
                    PrimordiaHUD.Instance?.TriggerTimelineOriginStamp();
                    PushDialogue(
                        1,
                        LocalizationManager.Get("tutorial.1.title"),
                        LocalizationManager.Get("tutorial.1.body"),
                        LocalizationManager.Format("tutorial.1.obj", 0f, RequiredMoveMeters),
                        false);
                    break;

                case TutorialStep.Feed:
                    _step2AbsorbedCount = 0;
                    ResourceNodeManager.Instance?.SpawnTutorialAtpRing(playerPos, RequiredAtpNodes, 3.6f);
                    PushDialogue(
                        2,
                        LocalizationManager.Get("tutorial.2.title"),
                        LocalizationManager.Get("tutorial.2.body"),
                        LocalizationManager.Format("tutorial.2.obj", 0, RequiredAtpNodes),
                        false);
                    break;

                case TutorialStep.DashEvade:
                    _step3Dashed = false;
                    _step3SafeTimer = 0f;
                    _tutorialPhageTf = PredatorManager.Instance != null
                        ? PredatorManager.Instance.SpawnTutorialPhage(playerPos, 6.2f)
                        : null;
                    PushDialogue(
                        3,
                        LocalizationManager.Get("tutorial.3.title"),
                        LocalizationManager.Get("tutorial.3.body"),
                        LocalizationManager.Format("tutorial.3.obj_waiting", 0f, Step3SurviveSeconds),
                        false);
                    break;

                case TutorialStep.PassiveEvolution:
                    PredatorManager.Instance?.ClearTutorialPhage();
                    _tutorialPhageTf = null;
                    _step4ModalEntered = false;
                    PushDialogue(
                        4,
                        LocalizationManager.Get("tutorial.4.title"),
                        LocalizationManager.Get("tutorial.4.body"),
                        LocalizationManager.Get("tutorial.4.obj"),
                        false);
                    OpenLevel2PassiveSelector();
                    break;

                case TutorialStep.WorldOpen:
                    _worldOpenElapsed = 0f;
                    PushDialogue(
                        5,
                        LocalizationManager.Get("tutorial.5.title"),
                        LocalizationManager.Get("tutorial.5.body"),
                        LocalizationManager.Get("tutorial.5.obj"),
                        false);
                    break;
            }
        }

        private void OpenLevel2PassiveSelector()
        {
            EconomyManager eco = EconomyManager.Instance;
            PrimordiaGameController ctrl = PrimordiaGameController.Instance;
            if (eco == null || ctrl == null)
                return;

            if (eco.EraLevel < 2 || !eco.HasPendingSkillPoints)
                eco.GrantDebugLevelUp(1, openCardModal: false, autoDistributePassives: false);

            ctrl.ForceOpenLevelUpModalForTutorial();
            if (ctrl.Mode == PrimordiaMode.LevelUpChoice)
                _step4ModalEntered = true;
        }

        private void Update()
        {
            if (ScaleSpaceManager.Instance != null && ScaleSpaceManager.Instance.ActiveScaleIndex > 1)
            {
                if (IsTutorialActive)
                    ForceDismissForHigherEra();
                else
                    PrimordiaHUD.Instance?.HideTutorialDialogue();
                return;
            }

            if (!IsTutorialActive)
                return;

            PrimordiaGameController ctrl = PrimordiaGameController.Instance;
            if (ctrl == null)
                return;

            if (_stepAntiSkipTimer > 0f)
                _stepAntiSkipTimer = Mathf.Max(0f, _stepAntiSkipTimer - Time.unscaledDeltaTime);

            bool canSkipNow = _stepAntiSkipTimer <= 0f;
            if (canSkipNow != _skipWasInteractable)
            {
                _skipWasInteractable = canSkipNow;
                PrimordiaHUD.Instance?.SetTutorialSkipInteractable(canSkipNow);
            }

            if (ctrl.Mode == PrimordiaMode.Paused || ctrl.Mode == PrimordiaMode.Bichopedia || ctrl.Mode == PrimordiaMode.DiscoverySpotlight)
                return;

            switch (_step)
            {
                case TutorialStep.Move:
                    UpdateStep1Move();
                    break;
                case TutorialStep.Feed:
                    UpdateStep2Feed();
                    break;
                case TutorialStep.DashEvade:
                    UpdateStep3DashEvade();
                    break;
                case TutorialStep.PassiveEvolution:
                    UpdateStep4PassiveEvolution(ctrl);
                    break;
                case TutorialStep.WorldOpen:
                    UpdateStep5WorldOpen();
                    break;
            }
        }

        private void UpdateStep1Move()
        {
            PlayerOrganismController player = PlayerOrganismController.Instance;
            if (player == null)
                return;

            Vector3 pos = player.transform.position;
            Vector2 deltaXZ = new Vector2(pos.x - _lastPlayerPos.x, pos.z - _lastPlayerPos.z);
            _movedMeters += deltaXZ.magnitude;
            _lastPlayerPos = pos;

            float shown = Mathf.Min(RequiredMoveMeters, _movedMeters);
            PrimordiaHUD.Instance?.UpdateTutorialObjective(LocalizationManager.Format("tutorial.1.obj", shown, RequiredMoveMeters));

            if (_stepAntiSkipTimer <= 0f && _movedMeters >= RequiredMoveMeters)
            {
                PrimordiaAudio.Instance?.PlayUiClick();
                EnterStep(TutorialStep.Feed);
            }
        }

        private void UpdateStep2Feed()
        {
            int activeTier1 = ResourceNodeManager.Instance != null ? ResourceNodeManager.Instance.CountActiveNodesByTier(1) : 0;
            int shownCount = Mathf.Clamp(Mathf.Max(_step2AbsorbedCount, RequiredAtpNodes - activeTier1), 0, RequiredAtpNodes);
            PrimordiaHUD.Instance?.UpdateTutorialObjective(LocalizationManager.Format("tutorial.2.obj", shownCount, RequiredAtpNodes));

            if (_stepAntiSkipTimer <= 0f && (_step2AbsorbedCount >= RequiredAtpNodes || activeTier1 == 0))
            {
                PrimordiaAudio.Instance?.PlayUiClick();
                EnterStep(TutorialStep.DashEvade);
            }
        }

        private void UpdateStep3DashEvade()
        {
            PlayerOrganismController player = PlayerOrganismController.Instance;
            float distToPhage = 0f;
            if (player != null && _tutorialPhageTf != null && _tutorialPhageTf.gameObject.activeInHierarchy)
            {
                distToPhage = Vector2.Distance(
                    new Vector2(player.transform.position.x, player.transform.position.z),
                    new Vector2(_tutorialPhageTf.position.x, _tutorialPhageTf.position.z));
            }

            if (_step3Dashed)
                _step3SafeTimer += Time.deltaTime;

            string objKey = _step3Dashed ? "tutorial.3.obj_dashed" : "tutorial.3.obj_waiting";
            PrimordiaHUD.Instance?.UpdateTutorialObjective(LocalizationManager.Format(objKey, Mathf.Min(Step3SurviveSeconds, _step3SafeTimer), Step3SurviveSeconds));

            if (_stepAntiSkipTimer <= 0f && _step3Dashed && (_step3SafeTimer >= Step3SurviveSeconds || distToPhage >= Step3EscapeDistance))
            {
                PrimordiaAudio.Instance?.PlayUiClick();
                EnterStep(TutorialStep.PassiveEvolution);
            }
        }

        private void UpdateStep4PassiveEvolution(PrimordiaGameController ctrl)
        {
            if (ctrl.Mode == PrimordiaMode.LevelUpChoice)
            {
                _step4ModalEntered = true;
                return;
            }

            if (!_step4ModalEntered && ctrl.Mode == PrimordiaMode.Playing)
            {
                OpenLevel2PassiveSelector();
                return;
            }

            if (_stepAntiSkipTimer <= 0f && _step4ModalEntered && ctrl.Mode == PrimordiaMode.Playing)
            {
                PrimordiaAudio.Instance?.PlayUiClick();
                EnterStep(TutorialStep.WorldOpen);
            }
        }

        private void UpdateStep5WorldOpen()
        {
            _worldOpenElapsed += Time.unscaledDeltaTime;
            float u = Mathf.Clamp01(_worldOpenElapsed / WorldOpenDurationSeconds);
            float iso = 1f - Mathf.SmoothStep(0f, 1f, u);

            VolumeAtmosphereController.Instance?.SetTutorialIsolation(iso);
            (ScaleSpaceManager.Instance?.ActiveRig as Scale1MicroscopicRig)?.SetTutorialIsolation(iso);
            OrbitalCameraRig.Instance?.SetTutorialCameraBlend(iso, 11.5f, 46f, snapImmediately: false);

            if (u >= 1f)
                FinishTutorialImmediate();
        }

        private void FinishTutorialImmediate()
        {
            UnsubscribeGameplayEvents();
            ClearAllIsolationVisuals();

            ResourceNodeManager.Instance?.SetAutoSpawnsPaused(false, clearExisting: false);
            ResourceNodeManager.Instance?.PopulateInitialNodesIfNeeded();
            PredatorManager.Instance?.ResumeNormalSpawnsAfterTutorial();
            EcosystemEventManager.Instance?.SetAutoSpawnsPaused(false, clearActive: false);

            PrimordiaHUD.Instance?.HideTutorialDialogue();

            TutorialCompleted = true;
            IsTutorialActive = false;
            _step = TutorialStep.Completed;

            SaveSystem.Instance?.SaveNow();
        }

        private static void ClearAllIsolationVisuals()
        {
            VolumeAtmosphereController.Instance?.SetTutorialIsolation(0f);
            (ScaleSpaceManager.Instance?.ActiveRig as Scale1MicroscopicRig)?.SetTutorialIsolation(0f);
            OrbitalCameraRig.Instance?.SetTutorialCameraBlend(0f, 11.5f, 46f, snapImmediately: false);
            PlayerOrganismController.Instance?.SetTutorialBoundsRadius(0f);
        }

        private void OnResourceCollected(double amount, Vector3 worldPos, int tier, bool isRare)
        {
            if (IsTutorialActive && _step == TutorialStep.Feed)
                _step2AbsorbedCount++;
        }

        private void OnPlayerDashed()
        {
            if (IsTutorialActive && _step == TutorialStep.DashEvade)
                _step3Dashed = true;
        }

        private void OnTutorialPhageTouchedPlayer()
        {
            // No reiniciar el temporizador al roce dentro del recinto acotado del tutorial
        }

        private void OnLanguageChanged(string _)
        {
            if (!IsTutorialActive) return;
            switch (_step)
            {
                case TutorialStep.Move:
                    PushDialogue(1, LocalizationManager.Get("tutorial.1.title"), LocalizationManager.Get("tutorial.1.body"),
                        LocalizationManager.Format("tutorial.1.obj", Mathf.Min(RequiredMoveMeters, _movedMeters), RequiredMoveMeters), _skipWasInteractable);
                    break;
                case TutorialStep.Feed:
                    int activeTier1 = ResourceNodeManager.Instance != null ? ResourceNodeManager.Instance.CountActiveNodesByTier(1) : 0;
                    int shownCount = Mathf.Clamp(Mathf.Max(_step2AbsorbedCount, RequiredAtpNodes - activeTier1), 0, RequiredAtpNodes);
                    PushDialogue(2, LocalizationManager.Get("tutorial.2.title"), LocalizationManager.Get("tutorial.2.body"),
                        LocalizationManager.Format("tutorial.2.obj", shownCount, RequiredAtpNodes), _skipWasInteractable);
                    break;
                case TutorialStep.DashEvade:
                    string objKey = _step3Dashed ? "tutorial.3.obj_dashed" : "tutorial.3.obj_waiting";
                    PushDialogue(3, LocalizationManager.Get("tutorial.3.title"), LocalizationManager.Get("tutorial.3.body"),
                        LocalizationManager.Format(objKey, Mathf.Min(Step3SurviveSeconds, _step3SafeTimer), Step3SurviveSeconds), _skipWasInteractable);
                    break;
                case TutorialStep.PassiveEvolution:
                    PushDialogue(4, LocalizationManager.Get("tutorial.4.title"), LocalizationManager.Get("tutorial.4.body"),
                        LocalizationManager.Get("tutorial.4.obj"), _skipWasInteractable);
                    break;
                case TutorialStep.WorldOpen:
                    PushDialogue(5, LocalizationManager.Get("tutorial.5.title"), LocalizationManager.Get("tutorial.5.body"),
                        LocalizationManager.Get("tutorial.5.obj"), false);
                    break;
            }
        }

        private void PushDialogue(int stepNumber, string title, string body, string objective, bool canSkip)
        {
            PrimordiaHUD.Instance?.ShowTutorialDialogue(stepNumber, 5, title, body, objective, canSkip, SkipTutorial);
        }
    }
}
