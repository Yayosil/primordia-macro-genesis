using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using Primordia.Audio;
using Primordia.Core;
using Primordia.Economy;
using Primordia.Gameplay;
using Primordia.Persistence;
using Primordia.Player;
using Primordia.Scales;

namespace Primordia.UI
{
    /// <summary>
    /// Interfaz 100% PC (16:9) de ciencia ficcion para PRIMORDIA: Macro-Genesis:
    /// - Panel superior izquierdo con Biomasa, Tasa (5s), Flujo Metabolico (x1.0-x2.5), Maestria y Ascension
    /// - Panel derecho con 6 ramas dinamicas (identidad y colores unicos por escala)
    /// - Aviso superior de Micro-Eventos + flecha indicadora fuera de pantalla
    /// - Popups numericos limpios y confirmacion de reinicio en Pausa [ESC]
    /// </summary>
    public class PrimordiaHUD : MonoBehaviour
    {
        public static PrimordiaHUD Instance { get; private set; }

        private class UpgradeRowUI
        {
            public UpgradeBranchDefinition def;
            public Button buyButton;
            public Image borderImage;
            public TextMeshProUGUI titleText;
            public TextMeshProUGUI effectText;
            public TextMeshProUGUI costText;
            public float flashTimer;
        }

        private class FloatingPopup
        {
            public TextMeshProUGUI text;
            public Vector3 worldOrigin;
            public float age;
            public float duration;
            public Color baseColor;
            public bool active;
        }

        private Sprite _solidSprite;
        private Sprite _borderSprite;
        private Canvas _canvas;
        private Camera _cam;

        // Pantallas
        private GameObject _titleScreen;
        private GameObject _hudScreen;
        private GameObject _pauseScreen;
        private GameObject _pauseNormalGroup;
        private GameObject _pauseConfirmGroup;

        // Titulo
        private TextMeshProUGUI _startBtnText;

        // HUD Superior Izquierdo
        private TextMeshProUGUI _scaleHeaderText;
        private TextMeshProUGUI _scaleSubtitleText;
        private TextMeshProUGUI _biomassValueText;
        private TextMeshProUGUI _rateValueText;
        private TextMeshProUGUI _flowText;
        private Image _flowBarFill;
        private TextMeshProUGUI _masteryText;
        private TextMeshProUGUI _ascensionLabelText;
        private Image _ascensionBarFill;
        private TextMeshProUGUI _toxicWarningText;

        // Micro-Eventos y Flecha Fuera de Camara
        private GameObject _eventBannerObj;
        private Image _eventBannerBorder;
        private TextMeshProUGUI _eventBannerText;
        private Image _eventProgressFill;
        private GameObject _offscreenIndicatorObj;
        private RectTransform _offscreenArrowRt;
        private TextMeshProUGUI _offscreenDistText;

        // Panel Derecho 6 Mejoras
        private readonly List<UpgradeRowUI> _upgradeRows = new List<UpgradeRowUI>();

        // Pulso, Expansion y Utilidades
        private Image _pulseFillBar;
        private TextMeshProUGUI _pulseStatusText;
        private Button _expandScaleButton;
        private Image _expandBorderImage;
        private Button _muteButton;
        private TextMeshProUGUI _muteLabelText;
        private TextMeshProUGUI _inspect1Text;
        private TextMeshProUGUI _inspect2Text;
        private TextMeshProUGUI _transitionBannerText;

        // Popups numericos flotantes
        private readonly List<FloatingPopup> _popups = new List<FloatingPopup>();
        private Transform _popupLayer;

        // Pausa
        private Slider _ambientSlider;
        private Slider _sfxSlider;

        private float _displayedFill;

        private void Awake()
        {
            Instance = this;
            _cam = Camera.main;
            CreateUiSprites();
            EnsureEventSystem();
            BuildUI();
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        private void OnEnable() => Subscribe();

        private void Start()
        {
            Subscribe();
            RefreshMode(PrimordiaGameController.Instance != null ? PrimordiaGameController.Instance.Mode : PrimordiaMode.Title);
            RefreshAllData();
        }

        private void OnDisable() => Unsubscribe();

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
                EconomyManager.Instance.UpgradePurchased -= OnUpgradePurchased;
                EconomyManager.Instance.UpgradePurchased += OnUpgradePurchased;
            }
            if (ScaleSpaceManager.Instance != null)
            {
                ScaleSpaceManager.Instance.ScaleChanged -= OnScaleChanged;
                ScaleSpaceManager.Instance.ScaleChanged += OnScaleChanged;
                ScaleSpaceManager.Instance.TransitionStateChanged -= OnTransitionChanged;
                ScaleSpaceManager.Instance.TransitionStateChanged += OnTransitionChanged;
            }
            if (ResourceNodeManager.Instance != null)
            {
                ResourceNodeManager.Instance.ResourcePopupRequested -= SpawnFloatingPopup;
                ResourceNodeManager.Instance.ResourcePopupRequested += SpawnFloatingPopup;
            }
        }

        private void Unsubscribe()
        {
            if (PrimordiaGameController.Instance != null)
                PrimordiaGameController.Instance.ModeChanged -= RefreshMode;
            if (EconomyManager.Instance != null)
            {
                EconomyManager.Instance.EconomyUpdated -= RefreshAllData;
                EconomyManager.Instance.UpgradePurchased -= OnUpgradePurchased;
            }
            if (ScaleSpaceManager.Instance != null)
            {
                ScaleSpaceManager.Instance.ScaleChanged -= OnScaleChanged;
                ScaleSpaceManager.Instance.TransitionStateChanged -= OnTransitionChanged;
            }
            if (ResourceNodeManager.Instance != null)
                ResourceNodeManager.Instance.ResourcePopupRequested -= SpawnFloatingPopup;
        }

        private void Update()
        {
            if (_cam == null) _cam = Camera.main;

            EconomyManager eco = EconomyManager.Instance;
            if (eco != null)
            {
                if (_ascensionBarFill != null)
                {
                    float target = ScaleSpaceManager.Instance != null && ScaleSpaceManager.Instance.ActiveScaleIndex >= 2
                        ? 1f
                        : eco.GetAscensionProgressNormalized();
                    _displayedFill = Mathf.Lerp(_displayedFill, target, Time.unscaledDeltaTime * 8f);
                    _ascensionBarFill.fillAmount = _displayedFill;
                }

                if (_rateValueText != null)
                    _rateValueText.text = NumberFormatter.FormatRate(eco.RecentBiomassPerSecond) + "  (media 5s)";

                if (_flowText != null && _flowBarFill != null)
                {
                    float mult = eco.MetabolicFlowMultiplier;
                    _flowText.text = string.Format(CultureInfo.InvariantCulture, "FLUJO METABÓLICO · x{0:0.0}", mult);
                    Color fCol = eco.IsHighFlow ? PrimordiaPalette.UiAccentEmerald : PrimordiaPalette.UiAccentCyan;
                    _flowText.color = fCol;
                    _flowBarFill.color = fCol;
                    _flowBarFill.fillAmount = eco.MetabolicFlowCharge;
                }
            }

            UpdatePulseAndToxicIndicators();
            UpdateMicroEventUI();
            UpdateRowFlashes();
            UpdateFloatingPopups();

            if (_expandScaleButton != null && _expandScaleButton.gameObject.activeSelf && _expandBorderImage != null)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 4.5f);
                _expandBorderImage.color = Color.Lerp(PrimordiaPalette.UiAccentCyan, PrimordiaPalette.UiAccentEmerald, pulse);
            }
        }

        private void UpdatePulseAndToxicIndicators()
        {
            PlayerOrganismController player = PlayerOrganismController.Instance;
            if (player == null) return;

            if (_pulseFillBar != null)
                _pulseFillBar.fillAmount = player.PulseReadyNormalized;

            if (_pulseStatusText != null)
            {
                if (player.PulseCooldownRemaining <= 0.05f)
                {
                    _pulseStatusText.text = "PULSO DE ABSORCIÓN [ESPACIO] · LISTO";
                    _pulseStatusText.color = PrimordiaPalette.UiAccentCyan;
                }
                else
                {
                    _pulseStatusText.text = $"PULSO DE ABSORCIÓN · {player.PulseCooldownRemaining:0.1}s";
                    _pulseStatusText.color = PrimordiaPalette.UiTextSecondary;
                }
            }

            if (_toxicWarningText != null)
            {
                float resist = EconomyManager.Instance != null ? EconomyManager.Instance.ResistanceFactor : 0f;
                bool showWarn = player.IsInToxicZone && resist < 0.98f;
                _toxicWarningText.gameObject.SetActive(showWarn);
                if (showWarn && EconomyManager.Instance != null)
                {
                    int spdPct = Mathf.RoundToInt(EconomyManager.Instance.ToxicSpeedMultiplier * 100f);
                    _toxicWarningText.text = $"ZONA TÓXICA ÁMBAR · VELOCIDAD {spdPct}%";
                }
            }
        }

        private void UpdateMicroEventUI()
        {
            EcosystemEventManager evt = EcosystemEventManager.Instance;
            bool hasEvent = evt != null && evt.HasActiveEvent;

            if (_eventBannerObj != null)
            {
                _eventBannerObj.SetActive(hasEvent);
                if (hasEvent)
                {
                    if (_eventBannerText != null)
                        _eventBannerText.text = evt.ActiveEventBannerText;
                    if (_eventProgressFill != null)
                        _eventProgressFill.fillAmount = evt.ActiveEventProgress;
                    if (_eventBannerBorder != null)
                    {
                        _eventBannerBorder.color = evt.ActiveEventType == EcosystemEventType.NutrientCyst
                            ? PrimordiaPalette.Hex("#F59E0B")
                            : PrimordiaPalette.UiAccentEmerald;
                    }
                }
            }

            if (_offscreenIndicatorObj != null)
            {
                if (!hasEvent || _cam == null)
                {
                    _offscreenIndicatorObj.SetActive(false);
                    return;
                }

                Vector3 worldPos = evt.ActiveEventWorldPos;
                Vector3 sp = _cam.WorldToScreenPoint(worldPos);
                if (sp.z < 0f)
                {
                    sp.x = Screen.width - sp.x;
                    sp.y = Screen.height - sp.y;
                }

                bool onScreen = sp.z > 0f && sp.x >= 48f && sp.x <= Screen.width - 48f && sp.y >= 48f && sp.y <= Screen.height - 48f;
                if (onScreen)
                {
                    _offscreenIndicatorObj.SetActive(false);
                }
                else
                {
                    _offscreenIndicatorObj.SetActive(true);
                    float pad = 74f;
                    float cx = Mathf.Clamp(sp.x, pad, Screen.width - pad);
                    float cy = Mathf.Clamp(sp.y, pad, Screen.height - pad);
                    var indRt = _offscreenIndicatorObj.GetComponent<RectTransform>();
                    indRt.position = new Vector3(cx, cy, 0f);

                    Vector2 center = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
                    Vector2 dir = (new Vector2(sp.x, sp.y) - center).normalized;
                    if (_offscreenArrowRt != null)
                        _offscreenArrowRt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f);

                    if (_offscreenDistText != null && PlayerOrganismController.Instance != null)
                    {
                        float dist = Vector3.Distance(PlayerOrganismController.Instance.transform.position, worldPos);
                        _offscreenDistText.text = $"{dist:0}m";
                    }
                }
            }
        }

        private void UpdateRowFlashes()
        {
            int scale = ScaleSpaceManager.Instance != null ? ScaleSpaceManager.Instance.ActiveScaleIndex : 1;
            for (int i = 0; i < _upgradeRows.Count; i++)
            {
                UpgradeRowUI row = _upgradeRows[i];
                if (row.flashTimer > 0f)
                {
                    row.flashTimer = Mathf.Max(0f, row.flashTimer - Time.unscaledDeltaTime * 2.5f);
                    if (row.borderImage != null)
                        row.borderImage.color = Color.Lerp(row.def.GetAccentColor(scale), PrimordiaPalette.UiAccentEmerald, row.flashTimer);
                }
            }
        }

        private void SpawnFloatingPopup(double amount, Vector3 worldPos, int tier)
        {
            if (_popupLayer == null || _cam == null) return;

            FloatingPopup p = null;
            for (int i = 0; i < _popups.Count; i++)
            {
                if (!_popups[i].active)
                {
                    p = _popups[i];
                    break;
                }
            }
            if (p == null) return;

            p.active = true;
            p.age = 0f;
            p.duration = 0.65f;
            p.worldOrigin = worldPos + Vector3.up * 0.6f;
            p.baseColor = tier switch
            {
                3 => PrimordiaPalette.Hex("#F59E0B"),
                2 => PrimordiaPalette.S1BioEmerald,
                _ => PrimordiaPalette.S1BioCyan
            };
            p.text.text = "+" + NumberFormatter.Format(amount);
            p.text.fontSize = tier >= 3 ? 21f : (tier == 2 ? 18f : 15f);
            p.text.color = p.baseColor;
            p.text.gameObject.SetActive(true);
        }

        private void UpdateFloatingPopups()
        {
            if (_cam == null) return;
            float dt = Time.unscaledDeltaTime;

            for (int i = 0; i < _popups.Count; i++)
            {
                FloatingPopup p = _popups[i];
                if (!p.active) continue;

                p.age += dt;
                float u = Mathf.Clamp01(p.age / p.duration);
                if (u >= 1f)
                {
                    p.active = false;
                    p.text.gameObject.SetActive(false);
                    continue;
                }

                Vector3 screen = _cam.WorldToScreenPoint(p.worldOrigin);
                if (screen.z <= 0.1f)
                {
                    p.text.gameObject.SetActive(false);
                    continue;
                }

                p.text.rectTransform.position = new Vector3(screen.x, screen.y + u * 44f, 0f);
                Color c = p.baseColor;
                c.a = 1f - u * u;
                p.text.color = c;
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

            int sz = 16;
            var texBorder = new Texture2D(sz, sz, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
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
            _borderSprite = Sprite.Create(texBorder, new Rect(0, 0, sz, sz), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(2, 2, 2, 2));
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

            _popupLayer = CreateFullscreenLayer("FloatingPopupsLayer", canvasGo.transform).transform;
            for (int i = 0; i < 20; i++)
            {
                var txt = CreateText($"Popup_{i}", _popupLayer, string.Empty, 16f, FontStyles.Bold, PrimordiaPalette.UiAccentCyan,
                    Vector2.zero, new Vector2(140f, 32f), TextAlignmentOptions.Center,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
                txt.gameObject.SetActive(false);
                _popups.Add(new FloatingPopup { text = txt });
            }

            BuildTitleScreen(canvasGo.transform);
            BuildHudScreen(canvasGo.transform);
            BuildPauseScreen(canvasGo.transform);
        }

        private void BuildTitleScreen(Transform parent)
        {
            _titleScreen = CreateFullscreenLayer("TitleScreen", parent);

            var headerPanel = CreateSciFiPanel("TitleHeader", _titleScreen.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(52f, -48f), new Vector2(650f, 184f), out _);
            CreateText("Tag", headerPanel.transform, "INCREMENTAL DE RECOLECCIÓN ACTIVA 3D · PC URP", 15f, FontStyles.Bold, PrimordiaPalette.UiAccentCyan,
                new Vector2(24f, -20f), new Vector2(600f, 24f), TextAlignmentOptions.Left);
            CreateText("MainTitle", headerPanel.transform, "PRIMORDIA", 48f, FontStyles.Bold, PrimordiaPalette.UiTextPrimary,
                new Vector2(24f, -48f), new Vector2(600f, 58f), TextAlignmentOptions.Left);
            CreateText("SubTitle", headerPanel.transform, "MACRO-GENESIS  ·  ESCALA CONTINUA", 20f, FontStyles.Normal, PrimordiaPalette.UiTextSecondary,
                new Vector2(26f, -114f), new Vector2(600f, 30f), TextAlignmentOptions.Left);

            string startLabel = SaveSystem.HasSaveFile() ? "CONTINUAR GÉNESIS" : "INICIAR GÉNESIS";
            var startBtn = CreateSciFiButton("StartButton", _titleScreen.transform, startLabel, 22f,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 108f), new Vector2(340f, 60f),
                out Image startBorder, out _startBtnText);
            startBtn.GetComponent<Image>().color = PrimordiaPalette.UiPanelBgStrong;
            startBorder.color = PrimordiaPalette.UiAccentCyan;
            startBtn.onClick.AddListener(() =>
            {
                PrimordiaAudio.Instance?.PlayUiClick();
                PrimordiaGameController.Instance?.BeginGenesis();
            });

            CreateText("ControlsHint", _titleScreen.transform,
                "WASD / Clic Izq: Mover   ·   Espacio / Clic Der: Pulso   ·   Q/E o Arrastrar Clic Der: Rotar   ·   Rueda: Zoom",
                15f, FontStyles.Normal, PrimordiaPalette.UiTextPrimary,
                new Vector2(0f, 40f), new Vector2(1180f, 28f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f));
        }

        private void BuildHudScreen(Transform parent)
        {
            _hudScreen = CreateFullscreenLayer("HudScreen", parent);

            // 1. Panel Superior Izquierdo: Escala, Biomasa, Tasa, Flujo Metabolico, Maestria y Ascension
            var bioPanel = CreateSciFiPanel("BiomassPanel", _hudScreen.transform,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -24f), new Vector2(440f, 284f), out _);

            _scaleHeaderText = CreateText("ScaleHeader", bioPanel.transform, "ESCALA 1/5 · MICROSCÓPICA", 17f, FontStyles.Bold, PrimordiaPalette.UiAccentCyan,
                new Vector2(20f, -14f), new Vector2(400f, 24f), TextAlignmentOptions.Left);

            _scaleSubtitleText = CreateText("ScaleSub", bioPanel.transform, "Placa de Petri fracturada · Escala en micras", 14f, FontStyles.Normal, PrimordiaPalette.UiTextSecondary,
                new Vector2(20f, -38f), new Vector2(400f, 20f), TextAlignmentOptions.Left);

            _biomassValueText = CreateText("BiomassValue", bioPanel.transform, "0 BIOMASA", 34f, FontStyles.Bold, PrimordiaPalette.UiTextPrimary,
                new Vector2(20f, -64f), new Vector2(400f, 42f), TextAlignmentOptions.Left);

            _rateValueText = CreateText("RateValue", bioPanel.transform, "+0.0 / seg  (media 5s)", 15f, FontStyles.Bold, PrimordiaPalette.UiAccentEmerald,
                new Vector2(20f, -108f), new Vector2(400f, 22f), TextAlignmentOptions.Left);

            _flowText = CreateText("FlowText", bioPanel.transform, "FLUJO METABÓLICO · x1.0", 14f, FontStyles.Bold, PrimordiaPalette.UiAccentCyan,
                new Vector2(20f, -138f), new Vector2(400f, 20f), TextAlignmentOptions.Left);
            var flowBg = CreateRectImage("FlowBg", bioPanel.transform,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(20f, -162f), new Vector2(400f, 7f),
                new Color(0.05f, 0.11f, 0.15f, 0.95f), _solidSprite);
            _flowBarFill = CreateRectImage("FlowFill", flowBg.transform,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                PrimordiaPalette.UiAccentCyan, _solidSprite);
            _flowBarFill.type = Image.Type.Filled;
            _flowBarFill.fillMethod = Image.FillMethod.Horizontal;
            _flowBarFill.fillAmount = 0f;

            _masteryText = CreateText("MasteryText", bioPanel.transform, "MAESTRÍA: 0 / 6 RAMAS COMPLETAS", 15f, FontStyles.Bold, PrimordiaPalette.UiAccentCyan,
                new Vector2(20f, -184f), new Vector2(400f, 22f), TextAlignmentOptions.Left);

            _ascensionLabelText = CreateText("AscensionLabel", bioPanel.transform, "ASCENSIÓN: 0 / 250 K", 14f, FontStyles.Normal, PrimordiaPalette.UiTextSecondary,
                new Vector2(20f, -214f), new Vector2(400f, 20f), TextAlignmentOptions.Left);

            var barBg = CreateRectImage("AscensionBg", bioPanel.transform,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(20f, -242f), new Vector2(400f, 10f),
                new Color(0.05f, 0.11f, 0.15f, 0.95f), _solidSprite);
            _ascensionBarFill = CreateRectImage("AscensionFill", barBg.transform,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                PrimordiaPalette.UiAccentCyan, _solidSprite);
            _ascensionBarFill.type = Image.Type.Filled;
            _ascensionBarFill.fillMethod = Image.FillMethod.Horizontal;
            _ascensionBarFill.fillAmount = 0f;

            _toxicWarningText = CreateText("ToxicWarning", _hudScreen.transform, "ZONA TÓXICA ÁMBAR · VELOCIDAD 38%",
                15f, FontStyles.Bold, PrimordiaPalette.UiAccentAmber,
                new Vector2(28f, -318f), new Vector2(420f, 26f), TextAlignmentOptions.Left);
            _toxicWarningText.gameObject.SetActive(false);

            // Banner Superior Central de Micro-Eventos
            _eventBannerObj = CreateSciFiPanel("EventBanner", _hudScreen.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -24f), new Vector2(560f, 56f),
                out _eventBannerBorder, pivot: new Vector2(0.5f, 1f));
            _eventBannerObj.GetComponent<Image>().color = PrimordiaPalette.UiPanelBgStrong;
            _eventBannerText = CreateText("EventText", _eventBannerObj.transform, "EVENTO: QUISTE NUTRITIVO",
                14f, FontStyles.Bold, PrimordiaPalette.UiTextPrimary,
                new Vector2(14f, -9f), new Vector2(532f, 24f), TextAlignmentOptions.Center);
            _eventBannerText.textWrappingMode = TextWrappingModes.NoWrap;
            var evBarBg = CreateRectImage("EvBg", _eventBannerObj.transform,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18f, -40f), new Vector2(524f, 6f),
                new Color(0.05f, 0.11f, 0.15f, 0.95f), _solidSprite);
            _eventProgressFill = CreateRectImage("EvFill", evBarBg.transform,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                PrimordiaPalette.Hex("#F59E0B"), _solidSprite);
            _eventProgressFill.type = Image.Type.Filled;
            _eventProgressFill.fillMethod = Image.FillMethod.Horizontal;
            _eventBannerObj.SetActive(false);

            // Indicador Fuera de Pantalla para Micro-Eventos
            _offscreenIndicatorObj = CreateSciFiPanel("OffscreenEventIndicator", _hudScreen.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(68f, 68f),
                out Image indBorder, pivot: new Vector2(0.5f, 0.5f));
            indBorder.color = PrimordiaPalette.Hex("#F59E0B");
            var arrowTxt = CreateText("Arrow", _offscreenIndicatorObj.transform, "^", 24f, FontStyles.Bold, PrimordiaPalette.Hex("#F59E0B"),
                new Vector2(0f, -6f), new Vector2(40f, 28f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f));
            _offscreenArrowRt = arrowTxt.rectTransform;
            _offscreenDistText = CreateText("Dist", _offscreenIndicatorObj.transform, "24m", 13f, FontStyles.Bold, PrimordiaPalette.UiTextPrimary,
                new Vector2(0f, -36f), new Vector2(60f, 22f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f));
            _offscreenIndicatorObj.SetActive(false);

            // 2. Panel Lateral Derecho Compacto: 6 Ramas de Mejora
            var mutPanel = CreateSciFiPanel("UpgradesPanel", _hudScreen.transform,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-28f, -24f), new Vector2(436f, 672f), out _);

            CreateText("UpgTitle", mutPanel.transform, "MEJORAS DE RECOLECCIÓN (6 RAMAS)", 16f, FontStyles.Bold, PrimordiaPalette.UiAccentCyan,
                new Vector2(18f, -14f), new Vector2(400f, 24f), TextAlignmentOptions.Left);

            BuildUpgradeRows(mutPanel.transform);

            // 3. Barra Discreta Inferior Izquierda: Inspeccion [1] [2], Audio, Pausa [ESC]
            var utilRow = new GameObject("UtilityControls");
            utilRow.transform.SetParent(_hudScreen.transform, false);
            var utilRt = utilRow.AddComponent<RectTransform>();
            utilRt.anchorMin = Vector2.zero;
            utilRt.anchorMax = Vector2.zero;
            utilRt.pivot = Vector2.zero;
            utilRt.anchoredPosition = new Vector2(28f, 24f);
            utilRt.sizeDelta = new Vector2(640f, 46f);

            var b1 = CreateSciFiButton("InspectScale1Btn", utilRow.transform, "[1] ESCALA 1", 14f,
                Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(138f, 42f),
                out _, out _inspect1Text);
            b1.onClick.AddListener(() =>
            {
                PrimordiaAudio.Instance?.PlayUiClick();
                PrimordiaGameController.Instance?.InspectScale(1);
            });

            var b2 = CreateSciFiButton("InspectScale2Btn", utilRow.transform, "[2] ESCALA 2", 14f,
                Vector2.zero, Vector2.zero, new Vector2(146f, 0f), new Vector2(138f, 42f),
                out _, out _inspect2Text);
            b2.onClick.AddListener(() =>
            {
                PrimordiaAudio.Instance?.PlayUiClick();
                PrimordiaGameController.Instance?.InspectScale(2);
            });

            _muteButton = CreateSciFiButton("MuteBtn", utilRow.transform, "AUDIO: ACTIVO", 14f,
                Vector2.zero, Vector2.zero, new Vector2(292f, 0f), new Vector2(156f, 42f),
                out _, out _muteLabelText);
            _muteButton.onClick.AddListener(() =>
            {
                PrimordiaAudio.Instance?.ToggleMute();
                RefreshMuteLabel();
                PrimordiaAudio.Instance?.PlayUiClick();
            });

            var pauseBtn = CreateSciFiButton("PauseBtn", utilRow.transform, "PAUSA [ESC]", 14f,
                Vector2.zero, Vector2.zero, new Vector2(456f, 0f), new Vector2(138f, 42f),
                out _, out _);
            pauseBtn.onClick.AddListener(() =>
            {
                PrimordiaAudio.Instance?.PlayUiClick();
                PrimordiaGameController.Instance?.TogglePause();
            });

            // 4. Inferior Centro: Boton EXPANDIR ESCALA + Cooldown Pulso + Leyenda controles PC
            _expandScaleButton = CreateSciFiButton("ExpandScaleButton", _hudScreen.transform,
                "EXPANDIR ESCALA  →  ACTO 2: CHARCO", 17f,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 128f), new Vector2(450f, 54f),
                out _expandBorderImage, out _);
            _expandScaleButton.GetComponent<Image>().color = PrimordiaPalette.UiPanelBgStrong;
            _expandScaleButton.onClick.AddListener(() => PrimordiaGameController.Instance?.TriggerScaleExpansion());
            _expandScaleButton.gameObject.SetActive(false);

            var pulsePanel = CreateSciFiPanel("PulseCooldownPanel", _hudScreen.transform,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 64f), new Vector2(430f, 42f), out _, pivot: new Vector2(0.5f, 0f));
            _pulseFillBar = CreateRectImage("PulseFill", pulsePanel.transform,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                new Color(0.098f, 0.961f, 0.847f, 0.20f), _solidSprite);
            _pulseFillBar.type = Image.Type.Filled;
            _pulseFillBar.fillMethod = Image.FillMethod.Horizontal;
            _pulseFillBar.fillAmount = 1f;
            _pulseStatusText = CreateText("PulseText", pulsePanel.transform, "PULSO DE ABSORCIÓN [ESPACIO] · LISTO",
                14f, FontStyles.Bold, PrimordiaPalette.UiAccentCyan,
                Vector2.zero, Vector2.zero, TextAlignmentOptions.Center, Vector2.zero, Vector2.one);

            CreateText("ControlFooter", _hudScreen.transform,
                "WASD / Clic Izq: Mover   ·   Espacio / Clic Der: Pulso   ·   Q/E: Rotar   ·   Rueda: Zoom",
                14f, FontStyles.Normal, PrimordiaPalette.UiTextSecondary,
                new Vector2(0f, 26f), new Vector2(760f, 24f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f));

            _transitionBannerText = CreateText("TransitionBanner", _hudScreen.transform, "CALIBRANDO ESCALA ESPACIAL...",
                18f, FontStyles.Bold, PrimordiaPalette.UiAccentCyan,
                new Vector2(0f, -92f), new Vector2(520f, 34f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f));
            _transitionBannerText.gameObject.SetActive(false);
        }

        private void BuildUpgradeRows(Transform parent)
        {
            _upgradeRows.Clear();
            EconomyManager eco = EconomyManager.Instance;
            if (eco == null) return;

            IReadOnlyList<UpgradeBranchDefinition> defs = eco.Branches;
            float y = -46f;
            for (int i = 0; i < defs.Count; i++)
            {
                UpgradeBranchDefinition def = defs[i];
                if (def == null) continue;

                var cardGo = CreateSciFiPanel($"UpgradeCard_{def.id}", parent,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(14f, y), new Vector2(408f, 96f),
                    out Image borderImg);

                var titleTxt = CreateText("Title", cardGo.transform, def.GetDisplayName(1).ToUpperInvariant(), 15f, FontStyles.Bold, PrimordiaPalette.UiTextPrimary,
                    new Vector2(14f, -8f), new Vector2(380f, 22f), TextAlignmentOptions.Left);

                var effectTxt = CreateText("Effect", cardGo.transform, eco.GetUpgradeEffectSummary(def.id), 14f, FontStyles.Normal, PrimordiaPalette.UiTextSecondary,
                    new Vector2(14f, -33f), new Vector2(380f, 22f), TextAlignmentOptions.Left);

                var buyBtn = CreateSciFiButton("BuyBtn", cardGo.transform, "MEJORAR", 14f,
                    new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-12f, 8f), new Vector2(174f, 32f),
                    out _, out TextMeshProUGUI costTxt);

                UpgradeBranchId capturedId = def.id;
                buyBtn.onClick.AddListener(() =>
                {
                    if (EconomyManager.Instance != null && EconomyManager.Instance.TryBuyUpgrade(capturedId))
                        PrimordiaAudio.Instance?.PlayMutationChord();
                });

                _upgradeRows.Add(new UpgradeRowUI
                {
                    def = def,
                    buyButton = buyBtn,
                    borderImage = borderImg,
                    titleText = titleTxt,
                    effectText = effectTxt,
                    costText = costTxt
                });

                y -= 103f;
            }
        }

        private void BuildPauseScreen(Transform parent)
        {
            _pauseScreen = CreateFullscreenLayer("PauseScreen", parent);
            var scrim = _pauseScreen.AddComponent<Image>();
            scrim.sprite = _solidSprite;
            scrim.color = new Color(0.02f, 0.04f, 0.06f, 0.76f);

            var modal = CreateSciFiPanel("PauseModal", _pauseScreen.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(460f, 380f),
                out Image modalBorder, pivot: new Vector2(0.5f, 0.5f));
            modalBorder.color = PrimordiaPalette.UiAccentCyan;

            _pauseNormalGroup = CreateFullscreenLayer("NormalGroup", modal.transform);
            _pauseConfirmGroup = CreateFullscreenLayer("ConfirmGroup", modal.transform);
            _pauseConfirmGroup.SetActive(false);

            CreateText("PauseTitle", _pauseNormalGroup.transform, "SIMULACIÓN EN PAUSA", 22f, FontStyles.Bold, PrimordiaPalette.UiTextPrimary,
                new Vector2(0f, -26f), new Vector2(400f, 32f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f));

            CreateText("AmbientLabel", _pauseNormalGroup.transform, "AMBIENTE SUBACUÁTICO", 14f, FontStyles.Normal, PrimordiaPalette.UiTextSecondary,
                new Vector2(36f, -84f), new Vector2(380f, 22f), TextAlignmentOptions.Left);
            _ambientSlider = CreateSciFiSlider("AmbientSlider", _pauseNormalGroup.transform, new Vector2(36f, -112f), new Vector2(388f, 24f),
                PrimordiaAudio.Instance != null ? PrimordiaAudio.Instance.AmbientVolume : 0.58f,
                v => PrimordiaAudio.Instance?.SetAmbientVolume(v));

            CreateText("SfxLabel", _pauseNormalGroup.transform, "PULSOS Y RECOLECCIÓN", 14f, FontStyles.Normal, PrimordiaPalette.UiTextSecondary,
                new Vector2(36f, -156f), new Vector2(380f, 22f), TextAlignmentOptions.Left);
            _sfxSlider = CreateSciFiSlider("SfxSlider", _pauseNormalGroup.transform, new Vector2(36f, -184f), new Vector2(388f, 24f),
                PrimordiaAudio.Instance != null ? PrimordiaAudio.Instance.SfxVolume : 0.80f,
                v => PrimordiaAudio.Instance?.SetSfxVolume(v));

            var resumeBtn = CreateSciFiButton("ResumeBtn", _pauseNormalGroup.transform, "REANUDAR", 15f,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 92f), new Vector2(300f, 46f),
                out Image resBorder, out _);
            resBorder.color = PrimordiaPalette.UiAccentCyan;
            resumeBtn.onClick.AddListener(() =>
            {
                PrimordiaAudio.Instance?.PlayUiClick();
                PrimordiaGameController.Instance?.TogglePause();
            });

            var resetPromptBtn = CreateSciFiButton("ResetPromptBtn", _pauseNormalGroup.transform, "REINICIAR PARTIDA", 15f,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 32f), new Vector2(300f, 44f),
                out Image rstBorder, out _);
            rstBorder.color = PrimordiaPalette.UiAccentAmber;
            resetPromptBtn.onClick.AddListener(() =>
            {
                PrimordiaAudio.Instance?.PlayUiClick();
                _pauseNormalGroup.SetActive(false);
                _pauseConfirmGroup.SetActive(true);
            });

            CreateText("ConfirmTitle", _pauseConfirmGroup.transform, "¿BORRAR PROGRESO GUARDADO?", 20f, FontStyles.Bold, PrimordiaPalette.UiAccentAmber,
                new Vector2(0f, -64f), new Vector2(400f, 32f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f));
            CreateText("ConfirmBody", _pauseConfirmGroup.transform,
                "Se eliminará el autoguardado local actual y volverás al inicio de la Escala 1.",
                15f, FontStyles.Normal, PrimordiaPalette.UiTextSecondary,
                new Vector2(0f, -124f), new Vector2(380f, 64f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f));

            var yesResetBtn = CreateSciFiButton("ConfirmYesBtn", _pauseConfirmGroup.transform, "SÍ, REINICIAR PARTIDA", 15f,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 96f), new Vector2(300f, 46f),
                out Image yesBorder, out _);
            yesBorder.color = PrimordiaPalette.UiAccentAmber;
            yesResetBtn.onClick.AddListener(() =>
            {
                PrimordiaAudio.Instance?.PlayUiClick();
                PrimordiaGameController.Instance?.ResetProgressAndRestart();
            });

            var cancelBtn = CreateSciFiButton("ConfirmCancelBtn", _pauseConfirmGroup.transform, "CANCELAR", 15f,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 34f), new Vector2(300f, 44f),
                out _, out _);
            cancelBtn.onClick.AddListener(() =>
            {
                PrimordiaAudio.Instance?.PlayUiClick();
                _pauseConfirmGroup.SetActive(false);
                _pauseNormalGroup.SetActive(true);
            });
        }

        private void RefreshMode(PrimordiaMode mode)
        {
            if (_titleScreen != null) _titleScreen.SetActive(mode == PrimordiaMode.Title);
            if (_hudScreen != null) _hudScreen.SetActive(mode != PrimordiaMode.Title);
            if (_pauseScreen != null)
            {
                _pauseScreen.SetActive(mode == PrimordiaMode.Paused);
                if (mode == PrimordiaMode.Paused && _pauseNormalGroup != null && _pauseConfirmGroup != null)
                {
                    _pauseNormalGroup.SetActive(true);
                    _pauseConfirmGroup.SetActive(false);
                }
            }
            if (_startBtnText != null && mode == PrimordiaMode.Title)
                _startBtnText.text = SaveSystem.HasSaveFile() ? "CONTINUAR GÉNESIS" : "INICIAR GÉNESIS";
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
                _scaleSubtitleText.text = activeRig.Config.subtitle;

            if (_biomassValueText != null)
                _biomassValueText.text = $"{NumberFormatter.Format(eco.Biomass)} BIOMASA";

            if (_masteryText != null)
            {
                int m = eco.MasteredBranchCount;
                _masteryText.text = $"MAESTRÍA: {m} / {EconomyManager.TotalBranches} RAMAS COMPLETAS";
                _masteryText.color = eco.AllBranchesMastered ? PrimordiaPalette.UiAccentEmerald : PrimordiaPalette.UiAccentCyan;
            }

            if (_ascensionLabelText != null)
            {
                if (activeScale == 1)
                {
                    _ascensionLabelText.text = eco.CanExpandScale
                        ? "ASCENSIÓN LISTA · EXPANDE A ESCALA 2"
                        : $"ASCENSIÓN: {NumberFormatter.Format(eco.Biomass)} / {NumberFormatter.Format(eco.AscensionBiomassRequired)} BIOMASA";
                }
                else
                {
                    _ascensionLabelText.text = "ACTO 2 ACTIVO · ACTOS 3–5 EN HOJA DE RUTA";
                }
            }

            for (int i = 0; i < _upgradeRows.Count; i++)
            {
                UpgradeRowUI row = _upgradeRows[i];
                int lvl = eco.GetLevel(row.def.id);
                int max = row.def.maxLevel;
                bool isMax = lvl >= max;
                double cost = eco.GetCost(row.def);
                bool affordable = eco.CanAfford(row.def);

                Color accent = row.def.GetAccentColor(activeScale);
                string hex = ColorUtility.ToHtmlStringRGB(accent);
                string tag = isMax ? "<color=#4DFF88>MAX</color>" : $"<color=#{hex}>NVL {lvl}/{max}</color>";

                row.titleText.text = $"{row.def.GetDisplayName(activeScale).ToUpperInvariant()}  {tag}";
                row.effectText.text = eco.GetUpgradeEffectSummary(row.def.id);
                row.costText.text = isMax ? "MAESTRÍA COMPLETA" : $"MEJORAR · {NumberFormatter.Format(cost)}";
                row.buyButton.interactable = affordable;

                if (row.flashTimer <= 0.01f && row.borderImage != null)
                {
                    Color fadedAccent = accent;
                    fadedAccent.a = affordable ? 0.65f : 0.22f;
                    row.borderImage.color = isMax ? PrimordiaPalette.UiAccentEmerald : fadedAccent;
                }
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

        private void OnUpgradePurchased(UpgradeBranchId id, int newLevel)
        {
            for (int i = 0; i < _upgradeRows.Count; i++)
            {
                if (_upgradeRows[i].def.id == id)
                {
                    _upgradeRows[i].flashTimer = 1f;
                    break;
                }
            }
            RefreshAllData();
        }

        private void OnScaleChanged(int scaleIdx) => RefreshAllData();

        private void OnTransitionChanged(bool transitioning)
        {
            if (_transitionBannerText != null)
                _transitionBannerText.gameObject.SetActive(transitioning);
            RefreshAllData();
        }

        // --- Helpers uGUI + TMP ---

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
                rt.offsetMin = new Vector2(6f, 3f);
                rt.offsetMax = new Vector2(-6f, -3f);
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
