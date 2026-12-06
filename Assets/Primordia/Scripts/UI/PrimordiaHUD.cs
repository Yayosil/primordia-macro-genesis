using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using Primordia.Audio;
using Primordia.Core;
using Primordia.Economy;
using Primordia.Scales;

namespace Primordia.UI
{
    /// <summary>
    /// Interfaz 100% PC (16:9) de ciencia ficcion minimalista en espanol para PRIMORDIA: Macro-Genesis.
    /// Paneles oscuros translucidos (#0B1218 al 80%), bordes finos 1px cian y centro despejado.
    /// </summary>
    public class PrimordiaHUD : MonoBehaviour
    {
        public static PrimordiaHUD Instance { get; private set; }

        private class MutationRowUI
        {
            public MutationDefinition def;
            public Button buyButton;
            public Image borderImage;
            public Image bgImage;
            public TextMeshProUGUI titleText;
            public TextMeshProUGUI impactText;
            public TextMeshProUGUI costText;
            public float flashTimer;
        }

        private Sprite _solidSprite;
        private Sprite _borderSprite;
        private Canvas _canvas;

        // Pantallas
        private GameObject _titleScreen;
        private GameObject _hudScreen;
        private GameObject _pauseScreen;

        // HUD Superior Izquierdo
        private TextMeshProUGUI _scaleHeaderText;
        private TextMeshProUGUI _scaleSubtitleText;
        private TextMeshProUGUI _biomassValueText;
        private TextMeshProUGUI _rateValueText;
        private TextMeshProUGUI _progressLabelText;
        private Image _progressBarFill;

        // Panel Derecho Mutaciones
        private readonly List<MutationRowUI> _mutationRows = new List<MutationRowUI>();

        // Expansion de Escala & Barra Inferior
        private Button _expandScaleButton;
        private Image _expandBorderImage;
        private TextMeshProUGUI _expandLabelText;
        private Button _muteButton;
        private TextMeshProUGUI _muteLabelText;
        private Button _inspect1Button;
        private Button _inspect2Button;
        private TextMeshProUGUI _inspect1Text;
        private TextMeshProUGUI _inspect2Text;
        private TextMeshProUGUI _transitionBannerText;

        // Pausa
        private Slider _ambientSlider;
        private Slider _sfxSlider;

        private float _displayedFill;

        private void Awake()
        {
            Instance = this;
            CreateUiSprites();
            EnsureEventSystem();
            BuildUI();
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        private void OnEnable()
        {
            Subscribe();
        }

        private void Start()
        {
            Subscribe();
            RefreshMode(PrimordiaGameController.Instance != null ? PrimordiaGameController.Instance.Mode : PrimordiaMode.Title);
            RefreshAllData();
        }

        private void OnDisable()
        {
            Unsubscribe();
        }

        private void Subscribe()
        {
            if (PrimordiaGameController.Instance != null)
            {
                PrimordiaGameController.Instance.ModeChanged -= RefreshMode;
                PrimordiaGameController.Instance.ModeChanged += RefreshMode;
            }
            if (EconomyManager.Instance != null)
            {
                EconomyManager.Instance.EconomyUpdated -= RefreshAllData;
                EconomyManager.Instance.EconomyUpdated += RefreshAllData;
                EconomyManager.Instance.MutationPurchased -= OnMutationPurchased;
                EconomyManager.Instance.MutationPurchased += OnMutationPurchased;
            }
            if (ScaleSpaceManager.Instance != null)
            {
                ScaleSpaceManager.Instance.ScaleChanged -= OnScaleChanged;
                ScaleSpaceManager.Instance.ScaleChanged += OnScaleChanged;
                ScaleSpaceManager.Instance.TransitionStateChanged -= OnTransitionChanged;
                ScaleSpaceManager.Instance.TransitionStateChanged += OnTransitionChanged;
            }
        }

        private void Unsubscribe()
        {
            if (PrimordiaGameController.Instance != null)
                PrimordiaGameController.Instance.ModeChanged -= RefreshMode;
            if (EconomyManager.Instance != null)
            {
                EconomyManager.Instance.EconomyUpdated -= RefreshAllData;
                EconomyManager.Instance.MutationPurchased -= OnMutationPurchased;
            }
            if (ScaleSpaceManager.Instance != null)
            {
                ScaleSpaceManager.Instance.ScaleChanged -= OnScaleChanged;
                ScaleSpaceManager.Instance.TransitionStateChanged -= OnTransitionChanged;
            }
        }

        private void Update()
        {
            // Animacion suave de barra de progreso y destello al comprar mutacion
            if (_progressBarFill != null && EconomyManager.Instance != null)
            {
                float target = ScaleSpaceManager.Instance != null && ScaleSpaceManager.Instance.ActiveScaleIndex >= 2
                    ? 1f
                    : EconomyManager.Instance.GetScaleProgressNormalized();
                _displayedFill = Mathf.Lerp(_displayedFill, target, Time.unscaledDeltaTime * 8f);
                _progressBarFill.fillAmount = _displayedFill;
            }

            for (int i = 0; i < _mutationRows.Count; i++)
            {
                MutationRowUI row = _mutationRows[i];
                if (row.flashTimer > 0f)
                {
                    row.flashTimer = Mathf.Max(0f, row.flashTimer - Time.unscaledDeltaTime * 2.5f);
                    if (row.borderImage != null)
                        row.borderImage.color = Color.Lerp(PrimordiaPalette.UiBorderCyan, PrimordiaPalette.UiAccentEmerald, row.flashTimer);
                }
            }

            if (_expandScaleButton != null && _expandScaleButton.gameObject.activeSelf && _expandBorderImage != null)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 4.5f);
                _expandBorderImage.color = Color.Lerp(PrimordiaPalette.UiAccentCyan, PrimordiaPalette.UiAccentEmerald, pulse);
            }
        }

        private void CreateUiSprites()
        {
            var texSolid = new Texture2D(4, 4, TextureFormat.RGBA32, false);
            var cols = new Color[16];
            for (int i = 0; i < 16; i++) cols[i] = Color.white;
            texSolid.SetPixels(cols);
            texSolid.Apply();
            _solidSprite = Sprite.Create(texSolid, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f));

            // Sprite 16x16 9-slice con borde de 1px nitido e interior transparente
            int sz = 16;
            var texBorder = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            texBorder.filterMode = FilterMode.Point;
            var bCols = new Color[sz * sz];
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    bool edge = x == 0 || y == 0 || x == sz - 1 || y == sz - 1;
                    bCols[y * sz + x] = edge ? Color.white : new Color(1f, 1f, 1f, 0f);
                }
            }
            texBorder.SetPixels(bCols);
            texBorder.Apply();
            _borderSprite = Sprite.Create(
                texBorder,
                new Rect(0, 0, sz, sz),
                new Vector2(0.5f, 0.5f),
                100f,
                0,
                SpriteMeshType.FullRect,
                new Vector4(2, 2, 2, 2));
        }

        private void EnsureEventSystem()
        {
            EventSystem es = FindAnyObjectByType<EventSystem>();
            if (es == null)
            {
                var esGo = new GameObject("EventSystem");
                es = esGo.AddComponent<EventSystem>();
            }
            if (es.GetComponent<InputSystemUIInputModule>() == null)
            {
                var oldModule = es.GetComponent<StandaloneInputModule>();
                if (oldModule != null) DestroyImmediate(oldModule);
                es.gameObject.AddComponent<InputSystemUIInputModule>();
            }
        }

        private void BuildUI()
        {
            var canvasGo = new GameObject("PrimordiaCanvas");
            canvasGo.transform.SetParent(transform, false);
            _canvas = canvasGo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 10;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            canvasGo.AddComponent<GraphicRaycaster>();

            BuildTitleScreen(canvasGo.transform);
            BuildHudScreen(canvasGo.transform);
            BuildPauseScreen(canvasGo.transform);
        }

        private void BuildTitleScreen(Transform parent)
        {
            _titleScreen = CreateFullscreenLayer("TitleScreen", parent);

            // Cabecera superior izquierda limpia para no tapar la gota viva en el centro
            var headerPanel = CreateSciFiPanel("TitleHeader", _titleScreen.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(56f, -52f), new Vector2(630f, 182f), out _);
            CreateText("Tag", headerPanel.transform, "SIMULADOR EVOLUTIVO 3D · ACTO I: MICRAS", 16f, FontStyles.Bold, PrimordiaPalette.UiAccentCyan,
                new Vector2(24f, -20f), new Vector2(580f, 24f), TextAlignmentOptions.Left);
            CreateText("MainTitle", headerPanel.transform, "PRIMORDIA", 48f, FontStyles.Bold, PrimordiaPalette.UiTextPrimary,
                new Vector2(24f, -48f), new Vector2(580f, 58f), TextAlignmentOptions.Left);
            CreateText("SubTitle", headerPanel.transform, "MACRO-GENESIS  ·  ESCALA CONTINUA", 21f, FontStyles.Normal, PrimordiaPalette.UiTextSecondary,
                new Vector2(26f, -114f), new Vector2(580f, 30f), TextAlignmentOptions.Left);

            // Boton sutil inferior sin tapar la gota 3D central
            var startBtn = CreateSciFiButton("StartButton", _titleScreen.transform, "INICIAR GÉNESIS", 22f,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 108f), new Vector2(320f, 60f),
                out Image startBorder, out _);
            startBtn.GetComponent<Image>().color = PrimordiaPalette.UiPanelBgStrong;
            startBorder.color = PrimordiaPalette.UiAccentCyan;
            startBtn.onClick.AddListener(() =>
            {
                PrimordiaAudio.Instance?.PlayUiClick();
                PrimordiaGameController.Instance?.BeginGenesis();
            });

            CreateText("ControlsHint", _titleScreen.transform,
                "CLIC IZQUIERDO · Pulso Químico     |     CLIC DERECHO + ARRASTRAR · Orbitar     |     RUEDA · Zoom",
                16f, FontStyles.Normal, PrimordiaPalette.UiTextPrimary,
                new Vector2(0f, 40f), new Vector2(1060f, 28f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f));
        }

        private void BuildHudScreen(Transform parent)
        {
            _hudScreen = CreateFullscreenLayer("HudScreen", parent);

            // 1. Panel Superior Izquierdo: Escala, Biomasa y Progreso
            var bioPanel = CreateSciFiPanel("BiomassPanel", _hudScreen.transform,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -24f), new Vector2(430f, 206f), out _);

            _scaleHeaderText = CreateText("ScaleHeader", bioPanel.transform, "ESCALA 1/5 · MICROSCÓPICA", 17f, FontStyles.Bold, PrimordiaPalette.UiAccentCyan,
                new Vector2(20f, -16f), new Vector2(390f, 24f), TextAlignmentOptions.Left);

            _scaleSubtitleText = CreateText("ScaleSub", bioPanel.transform, "Placa de Petri fracturada · μm", 15f, FontStyles.Normal, PrimordiaPalette.UiTextSecondary,
                new Vector2(20f, -42f), new Vector2(390f, 22f), TextAlignmentOptions.Left);

            _biomassValueText = CreateText("BiomassValue", bioPanel.transform, "0.0 BIOMASA", 34f, FontStyles.Bold, PrimordiaPalette.UiTextPrimary,
                new Vector2(20f, -72f), new Vector2(390f, 42f), TextAlignmentOptions.Left);

            _rateValueText = CreateText("RateValue", bioPanel.transform, "+1.2 / seg", 18f, FontStyles.Bold, PrimordiaPalette.UiAccentEmerald,
                new Vector2(20f, -118f), new Vector2(390f, 26f), TextAlignmentOptions.Left);

            _progressLabelText = CreateText("ProgressLabel", bioPanel.transform, "UMBRAL DE EXPANSIÓN: 0 / 250", 14f, FontStyles.Normal, PrimordiaPalette.UiTextSecondary,
                new Vector2(20f, -150f), new Vector2(390f, 22f), TextAlignmentOptions.Left);

            // Barra de progreso
            var barBg = CreateRectImage("ProgressBg", bioPanel.transform,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(20f, -178f), new Vector2(390f, 10f),
                new Color(0.05f, 0.11f, 0.15f, 0.95f), _solidSprite);
            _progressBarFill = CreateRectImage("ProgressFill", barBg.transform,
                new Vector2(0f, 0f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero,
                PrimordiaPalette.UiAccentCyan, _solidSprite);
            _progressBarFill.type = Image.Type.Filled;
            _progressBarFill.fillMethod = Image.FillMethod.Horizontal;
            _progressBarFill.fillAmount = 0f;

            // 2. Panel Lateral Derecho Compacto: Rama de Mutaciones
            var mutPanel = CreateSciFiPanel("MutationsPanel", _hudScreen.transform,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-28f, -24f), new Vector2(416f, 566f), out _);

            CreateText("MutTitle", mutPanel.transform, "RAMA DE MUTACIONES", 17f, FontStyles.Bold, PrimordiaPalette.UiAccentCyan,
                new Vector2(18f, -16f), new Vector2(380f, 26f), TextAlignmentOptions.Left);

            BuildMutationRows(mutPanel.transform);

            // 3. Barra Discreta Inferior Izquierda: Inspeccion [1] [2], Silencio, Pausa [ESC]
            var utilRow = new GameObject("UtilityControls");
            utilRow.transform.SetParent(_hudScreen.transform, false);
            var utilRt = utilRow.AddComponent<RectTransform>();
            utilRt.anchorMin = new Vector2(0f, 0f);
            utilRt.anchorMax = new Vector2(0f, 0f);
            utilRt.pivot = new Vector2(0f, 0f);
            utilRt.anchoredPosition = new Vector2(28f, 24f);
            utilRt.sizeDelta = new Vector2(740f, 48f);

            _inspect1Button = CreateSciFiButton("InspectScale1Btn", utilRow.transform, "[1] ESCALA 1", 15f,
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(150f, 44f),
                out _, out _inspect1Text);
            _inspect1Button.onClick.AddListener(() =>
            {
                PrimordiaAudio.Instance?.PlayUiClick();
                PrimordiaGameController.Instance?.InspectScale(1);
            });

            _inspect2Button = CreateSciFiButton("InspectScale2Btn", utilRow.transform, "[2] ESCALA 2", 15f,
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(160f, 0f), new Vector2(150f, 44f),
                out _, out _inspect2Text);
            _inspect2Button.onClick.AddListener(() =>
            {
                PrimordiaAudio.Instance?.PlayUiClick();
                PrimordiaGameController.Instance?.InspectScale(2);
            });

            _muteButton = CreateSciFiButton("MuteBtn", utilRow.transform, "AUDIO: ACTIVO", 15f,
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(320f, 0f), new Vector2(166f, 44f),
                out _, out _muteLabelText);
            _muteButton.onClick.AddListener(() =>
            {
                PrimordiaAudio.Instance?.ToggleMute();
                RefreshMuteLabel();
                PrimordiaAudio.Instance?.PlayUiClick();
            });

            var pauseBtn = CreateSciFiButton("PauseBtn", utilRow.transform, "PAUSA [ESC]", 15f,
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(496f, 0f), new Vector2(148f, 44f),
                out _, out _);
            pauseBtn.onClick.AddListener(() =>
            {
                PrimordiaAudio.Instance?.PlayUiClick();
                PrimordiaGameController.Instance?.TogglePause();
            });

            // 4. Boton Destacado EXPANDIR ESCALA (inferior centro, sin cubrir diorama)
            _expandScaleButton = CreateSciFiButton("ExpandScaleButton", _hudScreen.transform,
                "EXPANDIR ESCALA  →  ACTO 2: CHARCO", 18f,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 92f), new Vector2(450f, 58f),
                out _expandBorderImage, out _expandLabelText);
            _expandScaleButton.GetComponent<Image>().color = PrimordiaPalette.UiPanelBgStrong;
            _expandScaleButton.onClick.AddListener(() =>
            {
                PrimordiaGameController.Instance?.TriggerScaleExpansion();
            });
            _expandScaleButton.gameObject.SetActive(false);

            // Indicador sutil durante transicion volumetrica
            _transitionBannerText = CreateText("TransitionBanner", _hudScreen.transform, "CALIBRANDO ESCALA ESPACIAL...",
                18f, FontStyles.Bold, PrimordiaPalette.UiAccentCyan,
                new Vector2(0f, -34f), new Vector2(520f, 34f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f));
            _transitionBannerText.gameObject.SetActive(false);

            // Ayuda discreta PC abajo a la derecha
            CreateText("ControlFooter", _hudScreen.transform,
                "Clic Izq: Pulso Químico   ·   Clic Der (Arrastrar): Orbitar   ·   Rueda: Zoom",
                15f, FontStyles.Normal, PrimordiaPalette.UiTextPrimary,
                new Vector2(-28f, 32f), new Vector2(640f, 26f), TextAlignmentOptions.Right,
                new Vector2(1f, 0f), new Vector2(1f, 0f));
        }

        private void BuildMutationRows(Transform parent)
        {
            _mutationRows.Clear();
            EconomyManager eco = EconomyManager.Instance;
            if (eco == null) return;

            IReadOnlyList<MutationDefinition> defs = eco.Mutations;
            float y = -52f;
            for (int i = 0; i < defs.Count; i++)
            {
                MutationDefinition def = defs[i];
                if (def == null) continue;

                var cardGo = CreateSciFiPanel($"MutationCard_{def.id}", parent,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(14f, y), new Vector2(388f, 118f),
                    out Image borderImg);
                Image bgImg = cardGo.GetComponent<Image>();

                var titleTxt = CreateText("Title", cardGo.transform, def.displayName.ToUpperInvariant(), 16f, FontStyles.Bold, PrimordiaPalette.UiTextPrimary,
                    new Vector2(14f, -10f), new Vector2(360f, 24f), TextAlignmentOptions.Left);

                var impactTxt = CreateText("Impact", cardGo.transform, def.impactTag, 14f, FontStyles.Normal, PrimordiaPalette.UiTextSecondary,
                    new Vector2(14f, -36f), new Vector2(360f, 34f), TextAlignmentOptions.Left);

                var buyBtn = CreateSciFiButton("BuyBtn", cardGo.transform, "MUTAR", 15f,
                    new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-12f, 10f), new Vector2(156f, 34f),
                    out _, out TextMeshProUGUI costTxt);

                MutationId capturedId = def.id;
                buyBtn.onClick.AddListener(() =>
                {
                    if (EconomyManager.Instance != null && EconomyManager.Instance.TryBuyMutation(capturedId))
                    {
                        PrimordiaAudio.Instance?.PlayMutationChord();
                    }
                });

                var row = new MutationRowUI
                {
                    def = def,
                    buyButton = buyBtn,
                    borderImage = borderImg,
                    bgImage = bgImg,
                    titleText = titleTxt,
                    impactText = impactTxt,
                    costText = costTxt
                };
                _mutationRows.Add(row);

                y -= 126f;
            }
        }

        private void BuildPauseScreen(Transform parent)
        {
            _pauseScreen = CreateFullscreenLayer("PauseScreen", parent);
            var scrim = _pauseScreen.AddComponent<Image>();
            scrim.sprite = _solidSprite;
            scrim.color = new Color(0.02f, 0.04f, 0.06f, 0.72f);

            var modal = CreateSciFiPanel("PauseModal", _pauseScreen.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(440f, 350f),
                out Image modalBorder, pivot: new Vector2(0.5f, 0.5f));
            modalBorder.color = PrimordiaPalette.UiAccentCyan;

            CreateText("PauseTitle", modal.transform, "SIMULACIÓN EN PAUSA", 22f, FontStyles.Bold, PrimordiaPalette.UiTextPrimary,
                new Vector2(0f, -28f), new Vector2(380f, 32f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f));

            CreateText("AmbientLabel", modal.transform, "AMBIENTE SUBACUÁTICO", 13f, FontStyles.Normal, PrimordiaPalette.UiTextSecondary,
                new Vector2(36f, -86f), new Vector2(360f, 20f), TextAlignmentOptions.Left);
            _ambientSlider = CreateSciFiSlider("AmbientSlider", modal.transform, new Vector2(36f, -112f), new Vector2(368f, 22f),
                PrimordiaAudio.Instance != null ? PrimordiaAudio.Instance.AmbientVolume : 0.58f,
                v => PrimordiaAudio.Instance?.SetAmbientVolume(v));

            CreateText("SfxLabel", modal.transform, "PULSOS Y MUTACIONES", 13f, FontStyles.Normal, PrimordiaPalette.UiTextSecondary,
                new Vector2(36f, -152f), new Vector2(360f, 20f), TextAlignmentOptions.Left);
            _sfxSlider = CreateSciFiSlider("SfxSlider", modal.transform, new Vector2(36f, -178f), new Vector2(368f, 22f),
                PrimordiaAudio.Instance != null ? PrimordiaAudio.Instance.SfxVolume : 0.80f,
                v => PrimordiaAudio.Instance?.SetSfxVolume(v));

            var resumeBtn = CreateSciFiButton("ResumeBtn", modal.transform, "REANUDAR", 15f,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 82f), new Vector2(280f, 44f),
                out Image resBorder, out _);
            resBorder.color = PrimordiaPalette.UiAccentCyan;
            resumeBtn.onClick.AddListener(() =>
            {
                PrimordiaAudio.Instance?.PlayUiClick();
                PrimordiaGameController.Instance?.TogglePause();
            });

            var restartBtn = CreateSciFiButton("RestartBtn", modal.transform, "REINICIAR SIMULACIÓN", 14f,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 26f), new Vector2(280f, 42f),
                out _, out _);
            restartBtn.onClick.AddListener(() =>
            {
                PrimordiaAudio.Instance?.PlayUiClick();
                PrimordiaGameController.Instance?.RestartSimulation();
            });
        }

        private void RefreshMode(PrimordiaMode mode)
        {
            if (_titleScreen != null) _titleScreen.SetActive(mode == PrimordiaMode.Title);
            if (_hudScreen != null) _hudScreen.SetActive(mode != PrimordiaMode.Title);
            if (_pauseScreen != null) _pauseScreen.SetActive(mode == PrimordiaMode.Paused);
        }

        private void RefreshAllData()
        {
            EconomyManager eco = EconomyManager.Instance;
            if (eco == null) return;

            int activeScale = ScaleSpaceManager.Instance != null ? ScaleSpaceManager.Instance.ActiveScaleIndex : 1;
            ScaleRig activeRig = ScaleSpaceManager.Instance != null ? ScaleSpaceManager.Instance.ActiveRig : null;

            if (_scaleHeaderText != null)
            {
                string scaleName = activeRig != null && activeRig.Config != null ? activeRig.Config.shortName : (activeScale == 1 ? "MICROSCÓPICA" : "CHARCO / ESTANQUE");
                _scaleHeaderText.text = $"ESCALA {activeScale}/5 · {scaleName}";
            }
            if (_scaleSubtitleText != null && activeRig != null && activeRig.Config != null)
            {
                _scaleSubtitleText.text = activeRig.Config.subtitle;
            }

            if (_biomassValueText != null)
                _biomassValueText.text = $"{NumberFormatter.Format(eco.Biomass)} BIOMASA";

            if (_rateValueText != null)
            {
                string surgeSuffix = eco.IsSurging ? "  (PULSO ACTIVO)" : string.Empty;
                _rateValueText.text = NumberFormatter.FormatRate(eco.PassiveRatePerSecond) + surgeSuffix;
                _rateValueText.color = eco.IsSurging ? PrimordiaPalette.UiAccentCyan : PrimordiaPalette.UiAccentEmerald;
            }

            if (_progressLabelText != null)
            {
                if (activeScale == 1)
                {
                    _progressLabelText.text = eco.CanExpandScale
                        ? "UMBRAL ALCANZADO · LISTO PARA EXPANSIÓN"
                        : $"UMBRAL DE EXPANSIÓN: {NumberFormatter.Format(eco.TotalBiomass)} / {NumberFormatter.Format(eco.CurrentScaleThreshold)}";
                }
                else
                {
                    _progressLabelText.text = "ACTO 2 ACTIVO · ACTOS 3–5 EN HOJA DE RUTA";
                }
            }

            for (int i = 0; i < _mutationRows.Count; i++)
            {
                MutationRowUI row = _mutationRows[i];
                int lvl = eco.GetLevel(row.def.id);
                double cost = eco.GetCost(row.def);
                bool affordable = eco.CanAfford(row.def);

                row.titleText.text = $"{row.def.displayName.ToUpperInvariant()}  <color=#19F5D8>NV.{lvl}</color>";
                row.costText.text = $"MUTAR · {NumberFormatter.Format(cost)}";
                row.buyButton.interactable = affordable;

                if (row.flashTimer <= 0.01f && row.borderImage != null)
                    row.borderImage.color = affordable ? PrimordiaPalette.UiBorderCyan : PrimordiaPalette.UiBorderMuted;
            }

            if (_expandScaleButton != null)
            {
                bool showExpand = activeScale == 1 && eco.CanExpandScale && (ScaleSpaceManager.Instance == null || !ScaleSpaceManager.Instance.IsTransitioning);
                _expandScaleButton.gameObject.SetActive(showExpand);
            }

            RefreshInspectorButtons(activeScale);
            RefreshMuteLabel();
        }

        private void RefreshInspectorButtons(int activeScale)
        {
            if (_inspect1Text != null)
                _inspect1Text.color = activeScale == 1 ? PrimordiaPalette.UiAccentCyan : PrimordiaPalette.UiTextSecondary;
            if (_inspect2Text != null)
                _inspect2Text.color = activeScale == 2 ? PrimordiaPalette.UiAccentCyan : PrimordiaPalette.UiTextSecondary;
        }

        private void RefreshMuteLabel()
        {
            if (_muteLabelText == null || PrimordiaAudio.Instance == null) return;
            _muteLabelText.text = PrimordiaAudio.Instance.IsMuted ? "AUDIO: SILENCIO" : "AUDIO: ACTIVO";
        }

        private void OnMutationPurchased(MutationId id, int newLevel)
        {
            for (int i = 0; i < _mutationRows.Count; i++)
            {
                if (_mutationRows[i].def.id == id)
                {
                    _mutationRows[i].flashTimer = 1f;
                    break;
                }
            }
            RefreshAllData();
        }

        private void OnScaleChanged(int scaleIdx)
        {
            RefreshAllData();
        }

        private void OnTransitionChanged(bool transitioning)
        {
            if (_transitionBannerText != null)
                _transitionBannerText.gameObject.SetActive(transitioning);
            RefreshAllData();
        }

        // --- Helpers de construccion uGUI + TMP ---

        private GameObject CreateFullscreenLayer(string name, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            return go;
        }

        private GameObject CreateSciFiPanel(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPos, Vector2 size, out Image borderImage, Vector2? pivot = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot ?? anchorMin;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            var bg = go.AddComponent<Image>();
            bg.sprite = _solidSprite;
            bg.color = PrimordiaPalette.UiPanelBg;

            var borderGo = new GameObject("Border");
            borderGo.transform.SetParent(go.transform, false);
            var bRt = borderGo.AddComponent<RectTransform>();
            bRt.anchorMin = Vector2.zero;
            bRt.anchorMax = Vector2.one;
            bRt.offsetMin = Vector2.zero;
            bRt.offsetMax = Vector2.zero;
            borderImage = borderGo.AddComponent<Image>();
            borderImage.sprite = _borderSprite;
            borderImage.type = Image.Type.Sliced;
            borderImage.color = PrimordiaPalette.UiBorderCyan;
            borderImage.raycastTarget = false;

            return go;
        }

        private Button CreateSciFiButton(string name, Transform parent, string label, float fontSize,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPos, Vector2 size,
            out Image borderImage, out TextMeshProUGUI labelText)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = anchorMin;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            var bg = go.AddComponent<Image>();
            bg.sprite = _solidSprite;
            bg.color = PrimordiaPalette.UiButtonNormal;

            var btn = go.AddComponent<Button>();
            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.15f, 1.35f, 1.4f, 1f);
            colors.pressedColor = new Color(0.8f, 0.9f, 0.95f, 1f);
            colors.disabledColor = new Color(0.45f, 0.50f, 0.52f, 0.55f);
            btn.colors = colors;

            var borderGo = new GameObject("Border");
            borderGo.transform.SetParent(go.transform, false);
            var bRt = borderGo.AddComponent<RectTransform>();
            bRt.anchorMin = Vector2.zero;
            bRt.anchorMax = Vector2.one;
            bRt.offsetMin = Vector2.zero;
            bRt.offsetMax = Vector2.zero;
            borderImage = borderGo.AddComponent<Image>();
            borderImage.sprite = _borderSprite;
            borderImage.type = Image.Type.Sliced;
            borderImage.color = PrimordiaPalette.UiBorderCyan;
            borderImage.raycastTarget = false;

            labelText = CreateText("Label", go.transform, label, fontSize, FontStyles.Bold, PrimordiaPalette.UiTextPrimary,
                Vector2.zero, Vector2.zero, TextAlignmentOptions.Center, Vector2.zero, Vector2.one);
            labelText.raycastTarget = false;

            return btn;
        }

        private TextMeshProUGUI CreateText(string name, Transform parent, string text, float fontSize, FontStyles style, Color color,
            Vector2 anchoredPos, Vector2 size, TextAlignmentOptions alignment,
            Vector2? anchorMin = null, Vector2? anchorMax = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            Vector2 aMin = anchorMin ?? new Vector2(0f, 1f);
            Vector2 aMax = anchorMax ?? new Vector2(0f, 1f);
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            if (aMin == Vector2.zero && aMax == Vector2.one)
            {
                rt.offsetMin = new Vector2(8f, 4f);
                rt.offsetMax = new Vector2(-8f, -4f);
            }
            else
            {
                rt.pivot = aMin;
                rt.anchoredPosition = anchoredPos;
                rt.sizeDelta = size;
            }

            var tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.alignment = alignment;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.raycastTarget = false;
            return tmp;
        }

        private Image CreateRectImage(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPos, Vector2 size, Color color, Sprite sprite)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            if (anchorMin == Vector2.zero && anchorMax == Vector2.one)
            {
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
            }
            else
            {
                rt.pivot = anchorMin;
                rt.anchoredPosition = anchoredPos;
                rt.sizeDelta = size;
            }

            var img = go.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        private Slider CreateSciFiSlider(string name, Transform parent, Vector2 anchoredPos, Vector2 size, float initialValue, UnityEngine.Events.UnityAction<float> onChanged)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            var bg = CreateRectImage("Background", go.transform, new Vector2(0f, 0.35f), new Vector2(1f, 0.65f), Vector2.zero, Vector2.zero,
                new Color(0.08f, 0.16f, 0.21f, 1f), _solidSprite);
            bg.GetComponent<RectTransform>().offsetMin = Vector2.zero;
            bg.GetComponent<RectTransform>().offsetMax = Vector2.zero;

            var fillArea = new GameObject("FillArea");
            fillArea.transform.SetParent(go.transform, false);
            var faRt = fillArea.AddComponent<RectTransform>();
            faRt.anchorMin = new Vector2(0f, 0.35f);
            faRt.anchorMax = new Vector2(1f, 0.65f);
            faRt.offsetMin = Vector2.zero;
            faRt.offsetMax = Vector2.zero;

            var fill = CreateRectImage("Fill", fillArea.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                PrimordiaPalette.UiAccentCyan, _solidSprite);

            var handleArea = new GameObject("HandleSlideArea");
            handleArea.transform.SetParent(go.transform, false);
            var haRt = handleArea.AddComponent<RectTransform>();
            haRt.anchorMin = Vector2.zero;
            haRt.anchorMax = Vector2.one;
            haRt.offsetMin = new Vector2(6f, 0f);
            haRt.offsetMax = new Vector2(-6f, 0f);

            var handle = CreateRectImage("Handle", handleArea.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(14f, 20f),
                PrimordiaPalette.UiTextPrimary, _solidSprite);

            var slider = go.AddComponent<Slider>();
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.value = initialValue;
            slider.onValueChanged.AddListener(onChanged);
            return slider;
        }
    }
}
