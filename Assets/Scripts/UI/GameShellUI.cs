using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.OnScreen;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace MicroPlanet
{
    /// <summary>
    /// Builds and manages the palette-styled uGUI shell: Title, HUD (with animated bar, upgrades,
    /// pause button, mobile-ready OnScreenControls), Pause + Audio Settings, Ended screen, and 0.3s fade.
    /// </summary>
    public class GameShellUI : MonoBehaviour
    {
        public static GameShellUI Instance { get; private set; }

        [Header("Touch Controls")]
        public bool ShowTouchControls;

        private Sprite _whiteSprite;
        private Canvas _canvas;
        private SafeAreaFitter _safeAreaFitter;
        private GameObject _touchControlsRoot;

        // Screens
        private GameObject _titleScreen;
        private GameObject _hudScreen;
        private GameObject _pauseScreen;
        private GameObject _endScreen;

        // Title
        private TextMeshProUGUI _titlePromptText;

        // HUD
        private TextMeshProUGUI _stageText;
        private TextMeshProUGUI _biomassText;
        private TextMeshProUGUI _goalText;
        private Image _evoBarFill;
        private Button _pauseButton;
        private Button _speedBtn;
        private Button _magnetBtn;
        private Button _yieldBtn;
        private Button _evolveBtn;
        private TextMeshProUGUI _speedBtnLabel;
        private TextMeshProUGUI _magnetBtnLabel;
        private TextMeshProUGUI _yieldBtnLabel;
        private TextMeshProUGUI _evolveBtnLabel;

        // Pause
        private Slider _musicSlider;
        private Slider _sfxSlider;

        // End
        private TextMeshProUGUI _endTitleText;
        private TextMeshProUGUI _endStatsText;
        private TextMeshProUGUI _endRankText;

        // Fade & Milestone
        private Image _fadeOverlay;
        private Image _flashOverlay;
        private RectTransform _milestoneBanner;
        private TextMeshProUGUI _milestoneText;

        private float _displayedFill;
        private float _targetFill;
        private Coroutine _barTween;
        private Coroutine _fadeRoutine;
        private InputAction _submitAction;
        private InputAction _jumpAction;
        private bool _startQueued;

        public RectTransform SafeRootRect => _safeAreaFitter != null ? _safeAreaFitter.GetComponent<RectTransform>() : null;
        public SafeAreaFitter SafeFitter => _safeAreaFitter;
        public Image EvoBarFill => _evoBarFill;
        public Button PauseButton => _pauseButton;

        private void Awake()
        {
            Instance = this;
            ShowTouchControls = Application.isMobilePlatform;
            CreateWhiteSprite();
            EnsureEventSystem();
            BuildCanvasHierarchy();
        }

        private void OnEnable()
        {
            BindEvents();

            if (InputSystem.actions != null)
            {
                _submitAction = InputSystem.actions.FindAction("UI/Submit");
                _jumpAction = InputSystem.actions.FindAction("Player/Jump");
                if (_submitAction != null)
                {
                    _submitAction.performed += OnStartInput;
                    _submitAction.Enable();
                }
                if (_jumpAction != null)
                {
                    _jumpAction.performed += OnStartInput;
                    _jumpAction.Enable();
                }
            }
        }

        private void OnDisable()
        {
            if (GameLoop.Instance != null)
            {
                GameLoop.Instance.StateChanged -= OnStateChanged;
                GameLoop.Instance.ProgressChanged -= RefreshHud;
            }
            if (LiveFloorManager.Instance != null)
            {
                LiveFloorManager.Instance.RankUpdated -= OnRankUpdated;
            }
            if (_submitAction != null)
                _submitAction.performed -= OnStartInput;
            if (_jumpAction != null)
                _jumpAction.performed -= OnStartInput;
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        private void Start()
        {
            BindEvents();
            if (FeedbackManager.Instance != null)
                FeedbackManager.Instance.BindMilestoneUI(_flashOverlay, _milestoneBanner, _milestoneText);

            if (GameLoop.Instance != null)
                OnStateChanged(GameLoop.Instance.State);
            RefreshHud();
        }

        private void BindEvents()
        {
            if (GameLoop.Instance != null)
            {
                GameLoop.Instance.StateChanged -= OnStateChanged;
                GameLoop.Instance.StateChanged += OnStateChanged;
                GameLoop.Instance.ProgressChanged -= RefreshHud;
                GameLoop.Instance.ProgressChanged += RefreshHud;
            }
            if (LiveFloorManager.Instance != null)
            {
                LiveFloorManager.Instance.RankUpdated -= OnRankUpdated;
                LiveFloorManager.Instance.RankUpdated += OnRankUpdated;
            }
        }

        private void OnStartInput(InputAction.CallbackContext ctx)
        {
            if (GameLoop.Instance != null && GameLoop.Instance.State == RunState.Ready)
                _startQueued = true;
        }

        private void Update()
        {
            if (_touchControlsRoot != null && _touchControlsRoot.activeSelf != ShowTouchControls)
                _touchControlsRoot.SetActive(ShowTouchControls);

            if (GameLoop.Instance != null && GameLoop.Instance.State == RunState.Ready)
            {
                if (_startQueued)
                {
                    _startQueued = false;
                    StartFromTitle();
                }

                if (_titlePromptText != null)
                {
                    float pulse = 0.5f + 0.5f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * Mathf.PI * 2f / 1.6f));
                    Color c = Palette.TextPrimary;
                    c.a = pulse;
                    _titlePromptText.color = c;
                }
            }
            else
            {
                _startQueued = false;
            }
        }

        public void SetTouchControlsVisible(bool visible)
        {
            ShowTouchControls = visible;
            if (_touchControlsRoot != null)
                _touchControlsRoot.SetActive(visible);
        }

        private void StartFromTitle()
        {
            if (AudioSynthesizer.Instance != null)
                AudioSynthesizer.Instance.PlayUiClick();
            TransitionTo(() => GameLoop.Instance?.StartRun());
        }

        private void TransitionTo(System.Action action)
        {
            if (_fadeRoutine != null)
                StopCoroutine(_fadeRoutine);
            _fadeRoutine = StartCoroutine(FadeTransitionRoutine(action));
        }

        private IEnumerator FadeTransitionRoutine(System.Action midAction)
        {
            if (_fadeOverlay != null)
            {
                yield return Ease.Tween(0.15f, u =>
                {
                    Color c = Palette.ShadowDark;
                    c.a = u;
                    _fadeOverlay.color = c;
                }, Ease.OutCubic, unscaled: true);
            }

            midAction?.Invoke();

            if (_fadeOverlay != null)
            {
                yield return Ease.Tween(0.15f, u =>
                {
                    Color c = Palette.ShadowDark;
                    c.a = 1f - u;
                    _fadeOverlay.color = c;
                }, Ease.OutCubic, unscaled: true);
            }
        }

        private void OnStateChanged(RunState state)
        {
            if (_titleScreen != null) _titleScreen.SetActive(state == RunState.Ready);
            if (_hudScreen != null) _hudScreen.SetActive(state == RunState.Running);
            if (_pauseScreen != null) _pauseScreen.SetActive(state == RunState.Paused);
            if (_endScreen != null) _endScreen.SetActive(state == RunState.Won || state == RunState.Lost);

            if (state == RunState.Paused && AudioSynthesizer.Instance != null)
            {
                if (_musicSlider != null) _musicSlider.SetValueWithoutNotify(AudioSynthesizer.Instance.MusicVolume);
                if (_sfxSlider != null) _sfxSlider.SetValueWithoutNotify(AudioSynthesizer.Instance.SfxVolume);
            }

            if (state == RunState.Won || state == RunState.Lost)
            {
                if (_endTitleText != null)
                    _endTitleText.text = state == RunState.Won ? "PLANET EVOLVED!" : "EXPEDITION ENDED";
                if (_endStatsText != null && GameLoop.Instance != null)
                    _endStatsText.text = $"STAGE {GameLoop.Instance.EvolutionStage}   ·   TOTAL BIOMASS: {GameLoop.Instance.TotalBiomass}";
                if (_endRankText != null && LiveFloorManager.Instance != null)
                    _endRankText.text = LiveFloorManager.Instance.LastRankDisplay;
            }

            RefreshHud();
        }

        private void OnRankUpdated(string rankText)
        {
            if (_endRankText != null)
                _endRankText.text = rankText;
        }

        private void RefreshHud()
        {
            GameLoop loop = GameLoop.Instance;
            if (loop == null) return;

            if (_stageText != null)
                _stageText.text = $"STAGE {loop.EvolutionStage} / {loop.TargetStageGoal}";
            if (_biomassText != null)
                _biomassText.text = $"BIOMASS  {loop.Biomass}";
            if (_goalText != null)
                _goalText.text = $"GOAL: COLLECT SPORES & EVOLVE ({loop.StageBiomass} / {loop.EvolutionTarget})";

            float nextFill = Mathf.Clamp01((float)loop.StageBiomass / Mathf.Max(1, loop.EvolutionTarget));
            if (_evoBarFill != null && !Mathf.Approximately(_targetFill, nextFill))
            {
                _targetFill = nextFill;
                if (_barTween != null) StopCoroutine(_barTween);
                float startFill = _displayedFill;
                _barTween = StartCoroutine(Ease.Tween(0.30f, u =>
                {
                    _displayedFill = Mathf.Lerp(startFill, _targetFill, u);
                    if (_evoBarFill != null) _evoBarFill.fillAmount = _displayedFill;
                }, Ease.OutCubic, unscaled: true));
            }

            if (_speedBtn != null && _speedBtnLabel != null)
            {
                _speedBtn.interactable = loop.Biomass >= loop.SpeedCost;
                _speedBtnLabel.text = $"SPEED Lv.{loop.SpeedLevel}\n{loop.SpeedCost} Bio";
            }
            if (_magnetBtn != null && _magnetBtnLabel != null)
            {
                _magnetBtn.interactable = loop.Biomass >= loop.MagnetCost;
                _magnetBtnLabel.text = $"MAGNET Lv.{loop.MagnetLevel}\n{loop.MagnetCost} Bio";
            }
            if (_yieldBtn != null && _yieldBtnLabel != null)
            {
                _yieldBtn.interactable = loop.Biomass >= loop.YieldCost;
                _yieldBtnLabel.text = $"YIELD Lv.{loop.YieldLevel}\n{loop.YieldCost} Bio";
            }
            if (_evolveBtn != null && _evolveBtnLabel != null)
            {
                _evolveBtn.interactable = loop.CanEvolve;
                _evolveBtnLabel.text = loop.CanEvolve ? "EVOLVE NOW!" : $"EVOLVE\n{loop.StageBiomass}/{loop.EvolutionTarget}";
                var img = _evolveBtn.GetComponent<Image>();
                if (img != null)
                    img.color = loop.CanEvolve ? Palette.Accent : Palette.ButtonDisabled;
                _evolveBtnLabel.color = loop.CanEvolve ? Palette.ShadowDark : Palette.TextMuted;
                _evolveBtnLabel.outlineWidth = loop.CanEvolve ? 0f : 0.16f;
            }
        }

        private void CreateWhiteSprite()
        {
            Texture2D tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
            Color[] px = new Color[16];
            for (int i = 0; i < px.Length; i++) px[i] = Palette.TextPrimary;
            tex.SetPixels(px);
            tex.Apply();
            _whiteSprite = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f));
        }

        private static void EnsureEventSystem()
        {
            EventSystem es = FindAnyObjectByType<EventSystem>();
            if (es == null)
            {
                GameObject go = new GameObject("EventSystem");
                es = go.AddComponent<EventSystem>();
            }
            var oldModule = es.GetComponent<StandaloneInputModule>();
            if (oldModule != null) Destroy(oldModule);
            if (es.GetComponent<InputSystemUIInputModule>() == null)
                es.gameObject.AddComponent<InputSystemUIInputModule>();
        }

        private void BuildCanvasHierarchy()
        {
            GameObject canvasGo = new GameObject("GameShellCanvas");
            canvasGo.transform.SetParent(transform, false);
            _canvas = canvasGo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 10;

            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            canvasGo.AddComponent<GraphicRaycaster>();

            // Safe area container
            GameObject safeGo = new GameObject("SafeRoot");
            safeGo.transform.SetParent(canvasGo.transform, false);
            RectTransform safeRt = safeGo.AddComponent<RectTransform>();
            safeRt.anchorMin = Vector2.zero;
            safeRt.anchorMax = Vector2.one;
            safeRt.offsetMin = Vector2.zero;
            safeRt.offsetMax = Vector2.zero;
            _safeAreaFitter = safeGo.AddComponent<SafeAreaFitter>();

            BuildTitleScreen(safeRt);
            BuildHudScreen(safeRt);
            BuildPauseScreen(canvasGo.transform, safeRt);
            BuildEndScreen(canvasGo.transform, safeRt);
            BuildMilestoneAndFade(canvasGo.transform);
        }

        private void BuildTitleScreen(RectTransform parent)
        {
            _titleScreen = CreateFullPanel("TitleScreen", parent);
            Button tapStart = _titleScreen.AddComponent<Button>();
            Image tapCatcher = _titleScreen.AddComponent<Image>();
            Color clearCatcher = Palette.ShadowDark;
            clearCatcher.a = 0f;
            tapCatcher.color = clearCatcher;
            tapCatcher.sprite = _whiteSprite;
            tapStart.onClick.AddListener(StartFromTitle);

            TextMeshProUGUI title = CreateText("TitleHeading", _titleScreen.transform, "MICRO PLANET", 78f, FontStyles.Bold, Palette.Accent);
            RectTransform trt = title.rectTransform;
            trt.anchorMin = new Vector2(0.5f, 0.75f);
            trt.anchorMax = new Vector2(0.5f, 0.75f);
            trt.sizeDelta = new Vector2(1000f, 120f);
            title.characterSpacing = 6f;

            TextMeshProUGUI sub = CreateText("TitleSub", _titleScreen.transform, "COZY BIOME COLLECTOR", 26f, FontStyles.Bold, Palette.TextPrimary);
            RectTransform srt = sub.rectTransform;
            srt.anchorMin = new Vector2(0.5f, 0.66f);
            srt.anchorMax = new Vector2(0.5f, 0.66f);
            srt.sizeDelta = new Vector2(700f, 50f);
            sub.characterSpacing = 4f;

            _titlePromptText = CreateText("TitlePrompt", _titleScreen.transform, "TAP OR PRESS ANY KEY TO BEGIN", 24f, FontStyles.Bold, Palette.TextPrimary);
            RectTransform prt = _titlePromptText.rectTransform;
            prt.anchorMin = new Vector2(0.5f, 0.22f);
            prt.anchorMax = new Vector2(0.5f, 0.22f);
            prt.sizeDelta = new Vector2(800f, 60f);
            _titlePromptText.characterSpacing = 5f;
        }

        private void BuildHudScreen(RectTransform parent)
        {
            _hudScreen = CreateFullPanel("HudScreen", parent);

            // Top-left Status Card
            RectTransform card = CreateStyledCard("StatusCard", _hudScreen.transform, Palette.PanelBg);
            card.anchorMin = new Vector2(0f, 1f);
            card.anchorMax = new Vector2(0f, 1f);
            card.pivot = new Vector2(0f, 1f);
            card.anchoredPosition = new Vector2(32f, -32f);
            card.sizeDelta = new Vector2(470f, 146f);

            _stageText = CreateText("StageLabel", card, "STAGE 1 / 3", 20f, FontStyles.Bold, Palette.EnergyCyan);
            _stageText.alignment = TextAlignmentOptions.Left;
            _stageText.characterSpacing = 3f;
            SetAnchors(_stageText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(20f, -14f), new Vector2(-20f, -42f));

            _biomassText = CreateText("BiomassValue", card, "BIOMASS  0", 36f, FontStyles.Bold, Palette.TextPrimary);
            _biomassText.alignment = TextAlignmentOptions.Left;
            SetAnchors(_biomassText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(20f, -42f), new Vector2(-20f, -86f));

            // Evolution progress bar
            GameObject barBgGo = new GameObject("EvoBarBg");
            barBgGo.transform.SetParent(card, false);
            Image barBg = barBgGo.AddComponent<Image>();
            barBg.sprite = _whiteSprite;
            barBg.color = Palette.ShadowDark;
            barBg.raycastTarget = false;
            SetAnchors(barBg.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(20f, 34f), new Vector2(-20f, 52f));

            GameObject barFillGo = new GameObject("EvoBarFill");
            barFillGo.transform.SetParent(barBgGo.transform, false);
            _evoBarFill = barFillGo.AddComponent<Image>();
            _evoBarFill.sprite = _whiteSprite;
            _evoBarFill.type = Image.Type.Filled;
            _evoBarFill.fillMethod = Image.FillMethod.Horizontal;
            _evoBarFill.fillAmount = 0f;
            _evoBarFill.color = Palette.Accent;
            _evoBarFill.raycastTarget = false;
            SetAnchors(_evoBarFill.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            _goalText = CreateText("GoalCaption", card, "GOAL: COLLECT SPORES & EVOLVE (0 / 25)", 16f, FontStyles.Normal, Palette.TextMuted);
            _goalText.alignment = TextAlignmentOptions.Left;
            SetAnchors(_goalText.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(20f, 8f), new Vector2(-20f, 30f));

            // Top-right Pause Button
            _pauseButton = CreateStyledButton("PauseButton", _hudScreen.transform, "PAUSE", Palette.PanelMid, Palette.TextPrimary, out _);
            RectTransform pauseRt = _pauseButton.GetComponent<RectTransform>();
            pauseRt.anchorMin = new Vector2(1f, 1f);
            pauseRt.anchorMax = new Vector2(1f, 1f);
            pauseRt.pivot = new Vector2(1f, 1f);
            pauseRt.anchoredPosition = new Vector2(-32f, -32f);
            pauseRt.sizeDelta = new Vector2(140f, 54f);
            _pauseButton.onClick.AddListener(() =>
            {
                AudioSynthesizer.Instance?.PlayUiClick();
                GameLoop.Instance?.Pause();
            });

            // Bottom-center Incremental Upgrade Dock
            RectTransform dock = CreateStyledCard("UpgradeDock", _hudScreen.transform, Palette.PanelBg);
            dock.anchorMin = new Vector2(0.5f, 0f);
            dock.anchorMax = new Vector2(0.5f, 0f);
            dock.pivot = new Vector2(0.5f, 0f);
            dock.anchoredPosition = new Vector2(0f, 28f);
            dock.sizeDelta = new Vector2(760f, 92f);

            HorizontalLayoutGroup hlg = dock.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(14, 14, 12, 12);
            hlg.spacing = 12f;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;

            _speedBtn = CreateStyledButton("SpeedUpgradeBtn", dock, "SPEED Lv.0\n8 Bio", Palette.ButtonNormal, Palette.TextPrimary, out _speedBtnLabel);
            _speedBtn.onClick.AddListener(() => GameLoop.Instance?.TryBuySpeed());

            _magnetBtn = CreateStyledButton("MagnetUpgradeBtn", dock, "MAGNET Lv.0\n10 Bio", Palette.ButtonNormal, Palette.TextPrimary, out _magnetBtnLabel);
            _magnetBtn.onClick.AddListener(() => GameLoop.Instance?.TryBuyMagnet());

            _yieldBtn = CreateStyledButton("YieldUpgradeBtn", dock, "YIELD Lv.0\n12 Bio", Palette.ButtonNormal, Palette.TextPrimary, out _yieldBtnLabel);
            _yieldBtn.onClick.AddListener(() => GameLoop.Instance?.TryBuyYield());

            _evolveBtn = CreateStyledButton("EvolveBtn", dock, "EVOLVE\n0/25", Palette.ButtonDisabled, Palette.TextMuted, out _evolveBtnLabel);
            _evolveBtn.onClick.AddListener(() => GameLoop.Instance?.TryEvolve());

            // Mobile Touch Controls (hidden on desktop by default; toggled via ShowTouchControls)
            _touchControlsRoot = CreateFullPanel("TouchControlsRoot", _hudScreen.transform);

            GameObject stickBase = new GameObject("OnScreenMoveStick");
            stickBase.transform.SetParent(_touchControlsRoot.transform, false);
            Image stickBg = stickBase.AddComponent<Image>();
            stickBg.sprite = _whiteSprite;
            Color stickBgCol = Palette.PanelMid;
            stickBgCol.a = 0.6f;
            stickBg.color = stickBgCol;
            RectTransform stickBaseRt = stickBg.rectTransform;
            stickBaseRt.anchorMin = new Vector2(0f, 0f);
            stickBaseRt.anchorMax = new Vector2(0f, 0f);
            stickBaseRt.pivot = new Vector2(0.5f, 0.5f);
            stickBaseRt.anchoredPosition = new Vector2(140f, 150f);
            stickBaseRt.sizeDelta = new Vector2(140f, 140f);

            GameObject knobGo = new GameObject("StickKnob");
            knobGo.transform.SetParent(stickBase.transform, false);
            Image knobImg = knobGo.AddComponent<Image>();
            knobImg.sprite = _whiteSprite;
            knobImg.color = Palette.EnergyCyan;
            knobImg.rectTransform.sizeDelta = new Vector2(68f, 68f);
            OnScreenStick stick = knobGo.AddComponent<OnScreenStick>();
            stick.movementRange = 55f;
            stick.controlPath = "<Gamepad>/leftStick";

            Button dashTouchBtn = CreateStyledButton("OnScreenDashBtn", _touchControlsRoot.transform, "DASH", Palette.EnergyCyan, Palette.ShadowDark, out _);
            RectTransform dashRt = dashTouchBtn.GetComponent<RectTransform>();
            dashRt.anchorMin = new Vector2(1f, 0f);
            dashRt.anchorMax = new Vector2(1f, 0f);
            dashRt.pivot = new Vector2(0.5f, 0.5f);
            dashRt.anchoredPosition = new Vector2(-130f, 150f);
            dashRt.sizeDelta = new Vector2(130f, 130f);
            OnScreenButton onScreenDash = dashTouchBtn.gameObject.AddComponent<OnScreenButton>();
            onScreenDash.controlPath = "<Gamepad>/buttonSouth";

            _touchControlsRoot.SetActive(ShowTouchControls);
        }

        private void BuildPauseScreen(Transform fullParent, RectTransform safeParent)
        {
            _pauseScreen = CreateFullPanel("PauseScreen", fullParent);
            Image dim = _pauseScreen.AddComponent<Image>();
            dim.sprite = _whiteSprite;
            dim.color = Palette.Scrim;

            RectTransform modal = CreateStyledCard("PauseModal", _pauseScreen.transform, Palette.PanelMid);
            modal.anchorMin = new Vector2(0.5f, 0.5f);
            modal.anchorMax = new Vector2(0.5f, 0.5f);
            modal.sizeDelta = new Vector2(520f, 470f);

            TextMeshProUGUI header = CreateText("PauseTitle", modal, "PAUSED", 40f, FontStyles.Bold, Palette.Accent);
            header.characterSpacing = 4f;
            SetAnchors(header.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(24f, -24f), new Vector2(-24f, -76f));

            _musicSlider = CreateLabeledSlider("MusicSlider", modal, "MUSIC", new Vector2(0f, 95f), v => AudioSynthesizer.Instance?.SetMusicVolume(v));
            _sfxSlider = CreateLabeledSlider("SfxSlider", modal, "SFX", new Vector2(0f, 25f), v => AudioSynthesizer.Instance?.SetSfxVolume(v));

            Button resume = CreateStyledButton("ResumeBtn", modal, "RESUME", Palette.Accent, Palette.ShadowDark, out _);
            SetCenteredRect(resume.GetComponent<RectTransform>(), new Vector2(0f, -55f), new Vector2(300f, 54f));
            resume.onClick.AddListener(() => { AudioSynthesizer.Instance?.PlayUiClick(); GameLoop.Instance?.Resume(); });

            Button restart = CreateStyledButton("RestartPauseBtn", modal, "RESTART", Palette.ButtonNormal, Palette.TextPrimary, out _);
            SetCenteredRect(restart.GetComponent<RectTransform>(), new Vector2(0f, -122f), new Vector2(300f, 50f));
            restart.onClick.AddListener(() => { AudioSynthesizer.Instance?.PlayUiClick(); TransitionTo(() => GameLoop.Instance?.RestartRun()); });

            Button quit = CreateStyledButton("TitlePauseBtn", modal, "TITLE", Palette.ButtonNormal, Palette.TextMuted, out _);
            SetCenteredRect(quit.GetComponent<RectTransform>(), new Vector2(0f, -184f), new Vector2(300f, 48f));
            quit.onClick.AddListener(() => { AudioSynthesizer.Instance?.PlayUiClick(); TransitionTo(() => GameLoop.Instance?.ReturnToTitle()); });
        }

        private void BuildEndScreen(Transform fullParent, RectTransform safeParent)
        {
            _endScreen = CreateFullPanel("EndScreen", fullParent);
            Image dim = _endScreen.AddComponent<Image>();
            dim.sprite = _whiteSprite;
            dim.color = Palette.Scrim;

            RectTransform modal = CreateStyledCard("EndModal", _endScreen.transform, Palette.PanelMid);
            modal.anchorMin = new Vector2(0.5f, 0.5f);
            modal.anchorMax = new Vector2(0.5f, 0.5f);
            modal.sizeDelta = new Vector2(640f, 390f);

            _endTitleText = CreateText("EndHeading", modal, "PLANET EVOLVED!", 44f, FontStyles.Bold, Palette.Accent);
            _endTitleText.characterSpacing = 4f;
            SetAnchors(_endTitleText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(24f, -32f), new Vector2(-24f, -94f));

            _endStatsText = CreateText("EndStats", modal, "STAGE 3   ·   TOTAL BIOMASS: 0", 24f, FontStyles.Bold, Palette.TextPrimary);
            SetAnchors(_endStatsText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(24f, -110f), new Vector2(-24f, -150f));

            _endRankText = CreateText("EndRank", modal, "Rank: connecting...", 20f, FontStyles.Normal, Palette.EnergyCyan);
            SetAnchors(_endRankText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(24f, -155f), new Vector2(-24f, -195f));

            Button playAgain = CreateStyledButton("PlayAgainBtn", modal, "PLAY AGAIN", Palette.Accent, Palette.ShadowDark, out _);
            SetCenteredRect(playAgain.GetComponent<RectTransform>(), new Vector2(0f, -65f), new Vector2(320f, 56f));
            playAgain.onClick.AddListener(() => { AudioSynthesizer.Instance?.PlayUiClick(); TransitionTo(() => GameLoop.Instance?.RestartRun()); });

            Button toTitle = CreateStyledButton("EndTitleBtn", modal, "TITLE SCREEN", Palette.ButtonNormal, Palette.TextPrimary, out _);
            SetCenteredRect(toTitle.GetComponent<RectTransform>(), new Vector2(0f, -134f), new Vector2(320f, 50f));
            toTitle.onClick.AddListener(() => { AudioSynthesizer.Instance?.PlayUiClick(); TransitionTo(() => GameLoop.Instance?.ReturnToTitle()); });
        }

        private void BuildMilestoneAndFade(Transform parent)
        {
            GameObject flashGo = CreateFullPanel("FlashOverlay", parent);
            _flashOverlay = flashGo.AddComponent<Image>();
            _flashOverlay.sprite = _whiteSprite;
            Color fc = Palette.Accent;
            fc.a = 0f;
            _flashOverlay.color = fc;
            _flashOverlay.raycastTarget = false;

            RectTransform banner = CreateStyledCard("MilestoneBanner", parent, Palette.PanelMid);
            banner.anchorMin = new Vector2(0.5f, 0.72f);
            banner.anchorMax = new Vector2(0.5f, 0.72f);
            banner.sizeDelta = new Vector2(560f, 90f);
            banner.localScale = Vector3.zero;
            _milestoneBanner = banner;
            _milestoneText = CreateText("MilestoneLabel", banner, "EVOLVED!", 36f, FontStyles.Bold, Palette.Accent);
            _milestoneText.characterSpacing = 4f;
            SetAnchors(_milestoneText.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            GameObject fadeGo = CreateFullPanel("FadeOverlay", parent);
            _fadeOverlay = fadeGo.AddComponent<Image>();
            _fadeOverlay.sprite = _whiteSprite;
            Color fdc = Palette.ShadowDark;
            fdc.a = 0f;
            _fadeOverlay.color = fdc;
            _fadeOverlay.raycastTarget = false;
        }

        private GameObject CreateFullPanel(string name, Transform parent)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            return go;
        }

        private RectTransform CreateStyledCard(string name, Transform parent, Color bgColor)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            Image img = go.AddComponent<Image>();
            img.sprite = _whiteSprite;
            img.color = bgColor;
            img.raycastTarget = false;

            Outline outline = go.AddComponent<Outline>();
            outline.effectColor = Palette.PanelBorder;
            outline.effectDistance = new Vector2(2f, -2f);
            return img.rectTransform;
        }

        private Button CreateStyledButton(string name, Transform parent, string label, Color bg, Color fg, out TextMeshProUGUI tmp)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            Image img = go.AddComponent<Image>();
            img.sprite = _whiteSprite;
            img.color = bg;

            Outline outline = go.AddComponent<Outline>();
            outline.effectColor = Palette.PanelBorder;
            outline.effectDistance = new Vector2(1.5f, -1.5f);

            Button btn = go.AddComponent<Button>();
            ColorBlock cb = btn.colors;
            cb.normalColor = Palette.TextPrimary;
            cb.highlightedColor = Palette.AccentBright;
            cb.pressedColor = Palette.TextMuted;
            cb.disabledColor = Palette.ButtonDisabled;
            cb.fadeDuration = 0.12f;
            btn.colors = cb;

            tmp = CreateText(name + "_Label", go.transform, label, 18f, FontStyles.Bold, fg);
            if (fg == Palette.ShadowDark)
                tmp.outlineWidth = 0f;
            SetAnchors(tmp.rectTransform, Vector2.zero, Vector2.one, new Vector2(8f, 4f), new Vector2(-8f, -4f));
            return btn;
        }

        private Slider CreateLabeledSlider(string name, Transform parent, string caption, Vector2 centerPos, System.Action<float> onChanged)
        {
            GameObject row = new GameObject(name + "_Row");
            row.transform.SetParent(parent, false);
            RectTransform rowRt = row.AddComponent<RectTransform>();
            SetCenteredRect(rowRt, centerPos, new Vector2(360f, 40f));

            TextMeshProUGUI lbl = CreateText(name + "_Label", row.transform, caption, 20f, FontStyles.Bold, Palette.TextPrimary);
            lbl.alignment = TextAlignmentOptions.Left;
            SetAnchors(lbl.rectTransform, new Vector2(0f, 0f), new Vector2(0.32f, 1f), Vector2.zero, Vector2.zero);

            GameObject sliderGo = new GameObject(name);
            sliderGo.transform.SetParent(row.transform, false);
            RectTransform srt = sliderGo.AddComponent<RectTransform>();
            SetAnchors(srt, new Vector2(0.35f, 0.25f), new Vector2(1f, 0.75f), Vector2.zero, Vector2.zero);

            Image bg = sliderGo.AddComponent<Image>();
            bg.sprite = _whiteSprite;
            bg.color = Palette.ShadowDark;

            GameObject fillArea = new GameObject("FillArea");
            fillArea.transform.SetParent(sliderGo.transform, false);
            RectTransform fart = fillArea.AddComponent<RectTransform>();
            SetAnchors(fart, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            GameObject fill = new GameObject("Fill");
            fill.transform.SetParent(fillArea.transform, false);
            Image fillImg = fill.AddComponent<Image>();
            fillImg.sprite = _whiteSprite;
            fillImg.color = Palette.EnergyCyan;
            fillImg.raycastTarget = false;
            SetAnchors(fillImg.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            GameObject handleArea = new GameObject("HandleSlideArea");
            handleArea.transform.SetParent(sliderGo.transform, false);
            RectTransform hart = handleArea.AddComponent<RectTransform>();
            SetAnchors(hart, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            GameObject handle = new GameObject("Handle");
            handle.transform.SetParent(handleArea.transform, false);
            Image hImg = handle.AddComponent<Image>();
            hImg.sprite = _whiteSprite;
            hImg.color = Palette.Accent;
            hImg.rectTransform.sizeDelta = new Vector2(22f, 28f);

            Slider slider = sliderGo.AddComponent<Slider>();
            slider.fillRect = fillImg.rectTransform;
            slider.handleRect = hImg.rectTransform;
            slider.targetGraphic = hImg;
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.onValueChanged.AddListener(v => onChanged?.Invoke(v));
            return slider;
        }

        private static TextMeshProUGUI CreateText(string name, Transform parent, string content, float size, FontStyles style, Color color)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = content;
            tmp.fontSize = size;
            tmp.fontStyle = style;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = color;
            tmp.outlineWidth = 0.16f;
            tmp.outlineColor = Palette.ShadowDark;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static void SetAnchors(RectTransform rt, Vector2 min, Vector2 max, Vector2 offMin, Vector2 offMax)
        {
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.offsetMin = offMin;
            rt.offsetMax = offMax;
        }

        private static void SetCenteredRect(RectTransform rt, Vector2 anchoredPos, Vector2 size)
        {
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;
        }
    }
}
