#pragma warning disable UAC0009
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using Primordia.Audio;
using Primordia.Core;
using Primordia.Economy;
using Primordia.Gameplay;
using Primordia.Persistence;
using Primordia.Player;
using Primordia.Scales;
using Primordia.Visuals;

namespace Primordia.UI
{
    public sealed class DestinyEmblemHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public System.Action OnEnter;
        public System.Action OnExit;
        public void OnPointerEnter(PointerEventData eventData) => OnEnter?.Invoke();
        public void OnPointerExit(PointerEventData eventData) => OnExit?.Invoke();
    }

    public sealed class OrgPreviewDragHandler : MonoBehaviour, IDragHandler
    {
        public System.Action<Vector2> OnDragged;
        public void OnDrag(PointerEventData eventData)
        {
            OnDragged?.Invoke(eventData.delta);
        }
    }

    /// <summary>
    /// Interfaz 100% PC (16:9) de PRIMORDIA: Macro-Genesis:
    /// - Nombres biologicos reales (I. Era Procariota / II. Era Metazoa)
    /// - Indicador de especie actual + barra de intriga ("PROXIMA EVOLUCION: ???")
    /// - Brujula direccional de eventos con margen derecho seguro respecto al panel de mejoras
    /// - Popups biologicos por Tier (ATP / ARN / PLASMIDO) con contorno oscuro legible
    /// - Toast no bloqueante de pildora cientifica + Codice Biologico navegable en Pausa [ESC]
    /// </summary>
    public class PrimordiaHUD : MonoBehaviour
    {
        public static PrimordiaHUD Instance { get; private set; }

        private class LevelUpCardUI
        {
            public GameObject go;
            public RectTransform rectTransform;
            public CanvasGroup canvasGroup;
            public Button button;
            public Image borderImage;
            public Image pathwayTagBg;
            public TextMeshProUGUI pathwayTagText;
            public TextMeshProUGUI keyBadgeText;
            public TextMeshProUGUI titleText;
            public TextMeshProUGUI levelText;
            public TextMeshProUGUI descText;
            public TextMeshProUGUI effectText;
        }

        private class FloatingPopup
        {
            public TextMeshProUGUI text;
            public Vector3 worldOrigin;
            public Vector2 screenOffset;
            public float age;
            public float duration;
            public Color baseColor;
            public bool active;
            public bool isResourcePopup;
            public int resourceTier;
            public double accumulatedAmount;
            public float lastMergedTime;
            public int laneIndex;
            public bool followPlayer;
            public bool isDoubleBrood;
        }

        public const float ResourcePopupDuration = 1.76f;

        private static readonly Vector2[] PopupLaneOffsets =
        {
            new Vector2(0f, 0f),
            new Vector2(78f, 34f),
            new Vector2(-78f, 34f),
            new Vector2(54f, 72f),
            new Vector2(-54f, 72f),
            new Vector2(108f, 62f),
            new Vector2(-108f, 62f),
            new Vector2(0f, 108f),
            new Vector2(74f, 112f),
            new Vector2(-74f, 112f)
        };

        private readonly double[] _smallPopupBuffer = new double[4];
        public int EmittedSubOnePopupCountDebug { get; private set; }
        public int EmittedDecimalPopupCountDebug { get; private set; }
        public int TotalResourcePopupsShownDebug { get; private set; }
        public float LastResourcePopupDurationDebug { get; private set; }
        public void ResetPopupDebugCounters()
        {
            TotalResourcePopupsShownDebug = 0;
            LastResourcePopupDurationDebug = 0f;
        }
        public bool StartupFadeInitializedDebug => _startupFadeImg != null;

        private readonly Vector3[] _abilityCornerBuf = new Vector3[4];

        public int ActiveFloatingPopupCountDebug
        {
            get
            {
                int c = 0;
                for (int i = 0; i < _popups.Count; i++)
                    if (_popups[i].active) c++;
                return c;
            }
        }

        public Vector2 GetFirstActivePopupOffsetDebug()
        {
            for (int i = 0; i < _popups.Count; i++)
                if (_popups[i].active) return _popups[i].screenOffset;
            return Vector2.zero;
        }

        public bool TryGetAbilityExclusionRectDebug(out float minX, out float maxY)
        {
            ComputeAbilityExclusionBounds(out minX, out maxY);
            return true;
        }

        private class MilestoneBadgeUI
        {
            public Image haloImage;
            public Image coreImage;
            public RectTransform rectTransform;
        }

        [System.Serializable]
        public struct CodexPortraitEntry
        {
            public string id;
            public Sprite sprite;
        }

        private class CodexRowUI
        {
            public GameObject go;
            public CodexEntry entry;
            public Image borderImage;
            public Image emblemImage;
            public Image portraitBgImage;
            public Image portraitGlowImage;
            public Image portraitImage;
            public TextMeshProUGUI lockedGlyphText;
            public RectTransform guideDiagramRoot;
            public readonly List<RectTransform> guideAnimNodes = new List<RectTransform>();
            public Image roleBgImage;
            public TextMeshProUGUI roleText;
            public TextMeshProUGUI headerText;
            public TextMeshProUGUI bodyText;
        }

        private struct QueuedToast
        {
            public string title;
            public string desc;
            public Color accent;
        }

        private Sprite _solidSprite;
        private Sprite _borderSprite;
        private Sprite _glassPanelSprite;
        private Sprite _accentHorizSprite;
        private Sprite _accentVertSprite;
        private Sprite _arrowSprite;
        private Sprite _softOrbSprite;
        private Sprite _softVeilSprite;
        private Sprite _vignetteSprite;
        private Sprite _circleDiscSprite;
        private Sprite _circleGlowRingSprite;
        private Sprite _iconDashSprite;
        private Sprite _iconVortexSprite;
        private Sprite _iconSpineVolleySprite;
        private Sprite _iconElectrolyticSprite;
        private Sprite _iconVenomSprite;
        private Sprite _iconLeapSprite;
        private Material _popupFontMat;
        private RectTransform _hudScreenRt;
        private Canvas _canvas;
        private Camera _cam;

        // Pantallas
        private GameObject _titleScreen;
        private GameObject _hudScreen;
        private GameObject _pauseScreen;
        private GameObject _pauseNormalGroup;
        private GameObject _pauseConfirmGroup;
        private GameObject _pauseCodexGroup;
        private GameObject _bichopediaScreen;
        private GameObject _levelUpScreen;
        private GameObject _graphicsScreen;

        // Opciones (General + Graficos + Audio) y contador FPS
        private TextMeshProUGUI _fpsCounterText;
        private float _fpsAccumTime;
        private int _fpsAccumFrames;
        private int _optionsTabIndex;
        private bool _optionsSuppressSliderCb;
        private GameObject _optionsGenGroup;
        private GameObject _optionsGfxGroup;
        private GameObject _optionsAudioGroup;
        private Button _optionsTabGenBtn;
        private Image _optionsTabGenBorder;
        private TextMeshProUGUI _optionsTabGenLabel;
        private Button _optionsTabGfxBtn;
        private Image _optionsTabGfxBorder;
        private TextMeshProUGUI _optionsTabGfxLabel;
        private Button _optionsTabAudioBtn;
        private Image _optionsTabAudioBorder;
        private TextMeshProUGUI _optionsTabAudioLabel;
        private Button _genLangPrevBtn;
        private Button _genLangNextBtn;
        private TextMeshProUGUI _genLangValueText;
        private TextMeshProUGUI _genLangInfoText;
        private Button _genReloadLangsBtn;
        private readonly List<System.Action> _localizationRefreshers = new List<System.Action>(64);
        private readonly Button[] _gfxPresetBtns = new Button[3];
        private readonly Image[] _gfxPresetBorders = new Image[3];
        private Button _gfxScreenModePrevBtn;
        private Button _gfxScreenModeNextBtn;
        private TextMeshProUGUI _gfxScreenModeValueText;
        private Button _gfxResPrevBtn;
        private Button _gfxResNextBtn;
        private TextMeshProUGUI _gfxResValueText;
        private Button _gfxVsyncBtn;
        private Image _gfxVsyncBorder;
        private TextMeshProUGUI _gfxVsyncText;
        private readonly Button[] _gfxFpsBtns = new Button[6];
        private readonly Image[] _gfxFpsBorders = new Image[6];
        private readonly TextMeshProUGUI[] _gfxFpsBtnTexts = new TextMeshProUGUI[6];
        private readonly Button[] _gfxScaleBtns = new Button[4];
        private readonly Image[] _gfxScaleBorders = new Image[4];
        private Button _gfxBloomBtn;
        private Image _gfxBloomBorder;
        private TextMeshProUGUI _gfxBloomText;
        private Button _gfxAmbientBtn;
        private Image _gfxAmbientBorder;
        private TextMeshProUGUI _gfxAmbientText;
        private Button _gfxShowFpsBtn;
        private Image _gfxShowFpsBorder;
        private TextMeshProUGUI _gfxShowFpsText;
        private Slider _audioMasterSlider;
        private TextMeshProUGUI _audioMasterValText;
        private Slider _audioAmbientSlider;
        private TextMeshProUGUI _audioAmbientValText;
        private Slider _audioSfxSlider;
        private TextMeshProUGUI _audioSfxValText;
        private Button _audioMuteBtn;
        private Image _audioMuteBorder;
        private TextMeshProUGUI _audioMuteText;

        public bool IsGraphicsModalOpen => _graphicsScreen != null && _graphicsScreen.activeSelf;

        // Titulo
        private TextMeshProUGUI _startBtnText;

        // HUD Superior Izquierdo Organico
        private RectTransform _emblemRootRt;
        private Image _emblemFlowHaloImg;
        private Image _emblemRingImg;
        private Image _emblemCoreImg;
        private TextMeshProUGUI _scaleHeaderText;
        private TextMeshProUGUI _timelineHudEpochText;
        private TextMeshProUGUI _scaleSubtitleText;
        private TextMeshProUGUI _biomassValueText;
        private RectTransform _biomassValueRt;
        private RectTransform _xpTrackRt;
        private Image _xpBarFill;
        private TextMeshProUGUI _rateValueText;
        private TextMeshProUGUI _flowText;
        private Image _flowBarFill;
        private TextMeshProUGUI _nextEvolutionText;
        private Image _nextEvolutionBarFill;
        private TextMeshProUGUI _masteryText;
        private readonly List<MilestoneBadgeUI> _milestoneBadges = new List<MilestoneBadgeUI>();
        private TextMeshProUGUI _toxicWarningText;
        private float _xpElasticTimer;
        private float _levelUpGlowTimer;
        private int _lastObservedLevel = 1;
        private long _lastRateXp = -1;
        private long _lastRateReq = -1;
        private long _lastRatePerSecTenths = -1;
        private string _lastRateLang;
        private int _lastFlowMultHundredths = -1;
        private int _lastFlowAbilityLvl = -1;
        private string _lastFlowKey;
        private string _lastFlowLang;
        private int _lastToxicSpdPct = -1;
        private string _lastToxicPrefix;
        private int _lastLethalScale = -1;
        private string _lastLethalLang;

        // Selector Secuencial de 3 Cartas por Nivel (Modal limpio sin franja de activas)
        private TextMeshProUGUI _levelUpTitleText;
        private TextMeshProUGUI _levelUpQueueBadgeText;
        private TextMeshProUGUI _levelUpAffinityBarText;
        private readonly List<LevelUpCardUI> _levelUpCards = new List<LevelUpCardUI>(3);
        private readonly List<LevelUpOffer> _currentCardOffers = new List<LevelUpOffer>(3);
        private float _modalSwapAnimTimer;

        // Modal de hasta 3 Cartas del Nucleo Mutagenico (Era I: 1, Era II: 2, Era III: 3)
        private GameObject _mutagenicChoiceScreen;
        private TextMeshProUGUI _mutagenicTitleText;
        private TextMeshProUGUI _mutDashNameText;
        private TextMeshProUGUI _mutDashHintLabel;
        private GameObject _mutDashCardObj;

        // Modal de "Nueva Habilidad Desarrollada" al cambiar de Era (Era II / Era III)
        private GameObject _eraAbilityRevealScreen;
        private Image _eraRevealAb1CardBg;
        private Image _eraRevealAb1Border;
        private TextMeshProUGUI _eraRevealSubtitleText;
        private TextMeshProUGUI _eraRevealAb1KeyText;
        private TextMeshProUGUI _eraRevealAb1TitleText;
        private TextMeshProUGUI _eraRevealAb1DescText;
        private TextMeshProUGUI _eraRevealAb2KeyText;
        private TextMeshProUGUI _eraRevealAb2TitleText;
        private TextMeshProUGUI _eraRevealAb2DescText;
        private TextMeshProUGUI _eraRevealAb3NoteText;
        private TextMeshProUGUI _eraRevealTipsText;

        private float _delayedCombatBannerTimer;
        private string _delayedCombatBannerText;
        private Color _delayedCombatBannerColor;

        public bool IsTutorialPanelVisible => _tutorialPanelObj != null && _tutorialPanelObj.activeSelf;

        // Fade-out negro inicial (0.35s) para ocultar flash de Era I al abrir menu sobre Era III
        private Image _startupFadeImg;
        private float _startupFadeTimer = 0.35f;
        private int _startupFadeDelayFrames = 2;
        private Image _mutDashAccent;
        private TextMeshProUGUI _mutDashLevelText;
        private TextMeshProUGUI _mutDashDescText;
        private GameObject _mutVortexCardObj;
        private Image _mutVortexAccent;
        private TextMeshProUGUI _mutVortexLevelText;
        private TextMeshProUGUI _mutVortexNameText;
        private TextMeshProUGUI _mutVortexDescText;
        private Image _mutVortexHintImg;
        private TextMeshProUGUI _mutVortexHintLabel;
        private GameObject _mutLeapCardObj;
        private Image _mutLeapAccent;
        private TextMeshProUGUI _mutLeapLevelText;
        private TextMeshProUGUI _mutLeapDescText;

        // Micro-glifos diegeticos mundo -> pantalla y Vignette / Banner de Zona Exterior Letal
        private TextMeshProUGUI _diegeticDashGlyph;
        private TextMeshProUGUI _diegeticVortexGlyph;
        private TextMeshProUGUI _diegeticLeapGlyph;
        private TextMeshProUGUI _mycorrhizalHudText;
        private TextMeshProUGUI _era3GoalHudText;
        private GameObject _era3CompassObj;
        private readonly TextMeshProUGUI[] _compassCardinals = new TextMeshProUGUI[4];
        private RectTransform _compassNodeMarkerRt;
        private TextMeshProUGUI _compassNodeDistText;
        private RectTransform _compassRuinMarkerRt;
        private TextMeshProUGUI _compassRuinDistText;
        private RectTransform _compassThreatMarkerRt;
        private Image _compassThreatIconImg;
        private TextMeshProUGUI _compassThreatDistText;
        private TextMeshProUGUI _era3SectorLabelText;
        private readonly List<Vector3> _compassLevBuffer = new List<Vector3>(4);
        private Image _lethalVignetteImg;
        private GameObject _lethalBannerObj;
        private Image _lethalBannerBorder;
        private TextMeshProUGUI _lethalBannerText;
        // Micro-Eventos y Brujula Direccional Fuera de Camara
        private GameObject _eventBannerObj;
        private Image _eventBannerBorder;
        private TextMeshProUGUI _eventBannerText;
        private Image _eventProgressFill;
        private GameObject _offscreenIndicatorObj;
        private Image _offscreenBg;
        private Image _offscreenBorder;
        private RectTransform _offscreenArrowRt;
        private Image _offscreenArrowImg;
        private TextMeshProUGUI _offscreenDistText;

        private GameObject _offscreenIndicator2Obj;
        private Image _offscreen2Bg;
        private Image _offscreen2Border;
        private RectTransform _offscreen2ArrowRt;
        private Image _offscreen2ArrowImg;
        private TextMeshProUGUI _offscreen2DistText;
        private readonly List<ActiveEventSlotInfo> _eventSlotBuffer = new List<ActiveEventSlotInfo>(3);

        private GameObject _catalyticBannerObj;
        private Image _catalyticBannerBorder;
        private TextMeshProUGUI _catalyticBannerText;
        private Image _catalyticProgressFill;
        private GameObject _catalyticCompassObj;
        private Image _catalyticCompassBorder;
        private RectTransform _catalyticArrowRt;
        private Image _catalyticArrowImg;
        private TextMeshProUGUI _catalyticDistText;

        private GameObject _duelBannerObj;
        private Image _duelBannerBorder;
        private TextMeshProUGUI _duelBannerText;
        private GameObject _duelCompassObj;
        private Image _duelCompassBorder;
        private RectTransform _duelArrowRt;
        private Image _duelArrowImg;
        private TextMeshProUGUI _duelDistText;

        private GameObject _mutagenicBannerObj;
        private Image _mutagenicBannerBorder;
        private TextMeshProUGUI _mutagenicBannerText;
        private GameObject _frenzyBannerObj;
        private Image _frenzyBannerBorder;
        private TextMeshProUGUI _frenzyBannerText;
        private Image _frenzyProgressFill;
        private GameObject _mutagenicCompassObj;
        private Image _mutagenicCompassBorder;
        private RectTransform _mutagenicArrowRt;
        private Image _mutagenicArrowImg;
        private TextMeshProUGUI _mutagenicDistText;

        private readonly List<Image> _edgePulseStrips = new List<Image>();
        private float _edgePulseTimer;
        private Color _edgePulseColor;

        // Toast celebratorio (Especies e Hitos + Pildora Cientifica) con cola anti-solapamiento
        private GameObject _milestoneToastObj;
        private CanvasGroup _milestoneToastGroup;
        private Image _milestoneToastBorder;
        private TextMeshProUGUI _milestoneToastTitle;
        private TextMeshProUGUI _milestoneToastDesc;
        private float _milestoneToastTimer;
        private bool _currentToastIsMajor;
        private float _nonCriticalBannerCooldown;
        private const float NonCriticalBannerCooldownSeconds = 4.5f;
        private readonly Queue<QueuedToast> _toastQueue = new Queue<QueuedToast>();

        private GameObject _combatBannerObj;
        private Image _combatBannerBorder;
        private TextMeshProUGUI _combatBannerText;
        private float _combatBannerTimer;
        private readonly Queue<(string text, Color color)> _combatBannerQueue = new Queue<(string, Color)>();
        private int _pendingTransitionScale = -1;

        public string CurrentScaleHeaderTextDebug => _scaleHeaderText != null ? _scaleHeaderText.text : string.Empty;
        public string CurrentFlowTextDebug => _flowText != null ? _flowText.text : string.Empty;
        public bool IsCombatBannerActiveDebug => _combatBannerObj != null && _combatBannerObj.activeSelf;

        // Tutorial interactivo y Discovery Spotlight (vidrio organico sin marcos 1px)
        private GameObject _tutorialPanelObj;
        private Image _tutorialAccentBar;
        private TextMeshProUGUI _tutorialStepTagText;
        private TextMeshProUGUI _tutorialTitleText;
        private TextMeshProUGUI _tutorialBodyText;
        private TextMeshProUGUI _tutorialObjectiveText;
        private Button _tutorialSkipBtn;
        private System.Action _tutorialSkipCallback;

        private GameObject _spotlightScreenObj;
        private Image _spotlightAccentBar;
        private TextMeshProUGUI _spotlightTitleText;
        private TextMeshProUGUI _spotlightWhatItIsText;
        private TextMeshProUGUI _spotlightWhatToDoText;
        private Button _spotlightContinueBtn;
        private Button _spotlightBackdropBtn;
        private TextMeshProUGUI _spotlightContinueLabel;
        private System.Action _spotlightContinueCallback;

        private GameObject _evolutionScreenObj;
        private Image _evolutionAccentBar;
        private TextMeshProUGUI _evolutionHeaderText;
        private TextMeshProUGUI _evolutionSpeciesText;
        private TextMeshProUGUI _evolutionBenefitText;
        private Button _evolutionContinueBtn;
        private Button _evolutionBackdropBtn;
        private TextMeshProUGUI _evolutionContinueLabel;
        private System.Action _evolutionContinueCallback;

        // Barra Visual de Linea Temporal Evolutiva (EvolutionTimelineUI)
        private static readonly int[][] EvolutionaryYearTableM =
        {
            new[] { 0, 180, 900, 1500 },
            new[] { 2100, 2550, 2850, 3050 },
            new[] { 3320, 3480, 3610, 3750 },
            new[] { 3950, 4050, 4150, 4250 },
            new[] { 4400, 4500, 4600, 4700 }
        };
        private const float TimelineAnimDuration = 1.35f;
        private const float TimelineFadeDuration = 0.45f;
        private const float TimelineTickSpacing = 24f;
        private GameObject _timelineBarObj;
        private RectTransform _timelineBarRt;
        private CanvasGroup _timelineCanvasGroup;
        private Image _timelineTopFilament;
        private TextMeshProUGUI _timelineTagText;
        private TextMeshProUGUI _timelineCounterText;
        private TextMeshProUGUI _timelineDeltaText;
        private RectTransform _timelineTrackRt;
        private readonly List<RectTransform> _timelineTicks = new List<RectTransform>(32);
        private Image _timelineCenterGlow;
        private int _currentTimelineYearM;
        private float _timelineFromYearM;
        private float _timelineToYearM;
        private float _timelineDisplayedYearM;
        private float _timelineAnimElapsed;
        private float _timelineHoldTimer;
        private float _timelineFadeTimer;
        private bool _timelineAnimating;
        private bool _timelineHoldUntilHidden;
        private Color _timelineAccent = new Color(0.20f, 0.90f, 0.85f, 1f);

        public bool IsTimelineVisible => _timelineBarObj != null && _timelineBarObj.activeSelf && (_timelineCanvasGroup == null || _timelineCanvasGroup.alpha > 0.01f);
        public int CurrentTimelineYearM => _currentTimelineYearM;
        public float TimelineDisplayedYearM => _timelineDisplayedYearM;
        public bool IsTimelineAnimating => _timelineAnimating;

        private Button _expandScaleButton;
        private Image _expandBorderImage;
        private TextMeshProUGUI _expandButtonLabel;
        // Modal de Bifurcación de ADN (3 Keystones permanentes + animación de doble hélice)
        private sealed class KeystoneCardUI
        {
            public GameObject go;
            public RectTransform rt;
            public CanvasGroup canvasGroup;
            public Button button;
            public Image borderImage;
            public Image headerBgImage;
            public TextMeshProUGUI keyBadgeText;
            public TextMeshProUGUI branchTagText;
            public TextMeshProUGUI destinyText;
            public TextMeshProUGUI titleText;
            public TextMeshProUGUI powerHeaderText;
            public TextMeshProUGUI descText;
            public TextMeshProUGUI affinityLabelText;
            public readonly Image[] pathDots = new Image[6];
            public Image pickHintBg;
            public TextMeshProUGUI pickHintText;
            public GameObject lockOverlayObj;
            public TextMeshProUGUI lockBadgeText;
            public TextMeshProUGUI lockReasonText;
            public TextMeshProUGUI keptTagText;
        }
        private sealed class DnaBasePairUI
        {
            public RectTransform connectorRt;
            public Image connectorImg;
            public RectTransform nodeARt;
            public Image nodeAImg;
            public RectTransform nodeBRt;
            public Image nodeBImg;
        }
        private GameObject _keystoneChoiceScreen;
        private Button _keystoneContinueBtn;
        private TextMeshProUGUI _keystoneSubtitleText;
        private GameObject _pathwaysTutorialScreen;
        private Image _keystoneTopStripImg;
        private CanvasGroup _keystoneHeaderGroup;
        private readonly List<KeystoneCardUI> _keystoneCards = new List<KeystoneCardUI>(3);
        private readonly List<KeystoneDefinition> _currentKeystoneOffers = new List<KeystoneDefinition>(3);
        private GameObject _dnaAnimRootObj;
        private CanvasGroup _dnaAnimCanvasGroup;
        private Button _dnaAnimSkipBtn;
        private readonly List<DnaBasePairUI> _dnaHelixPairs = new List<DnaBasePairUI>(16);
        private TextMeshProUGUI _dnaAnimTransitionText;
        private TextMeshProUGUI _dnaAnimTraitText;
        private TextMeshProUGUI _dnaAnimFutureText;
        private TextMeshProUGUI _dnaAnimSkipHintText;
        private bool _dnaAnimActive;
        private float _dnaAnimElapsed;
        private const float DnaAnimDuration = 1.65f;
        private const float DnaAnimSkipThreshold = 0.35f;
        private Color _dnaAnimFromColor = new Color(0.60f, 0.86f, 0.91f, 1f);
        private Color _dnaAnimToColor = Color.white;
        private string _dnaAnimTraitName = string.Empty;
        private int _selectedKeystoneCardIndex = -1;
        public bool IsDnaMutationAnimating => _dnaAnimActive;
        public float DnaAnimElapsedDebug => _dnaAnimElapsed;

        // Distintivo compacto de ADN en HUD
        private TextMeshProUGUI _dnaHudBadgeText;

        // Panel Genoma en MI ORGANISMO + Mini-hélice viva
        private TextMeshProUGUI _myOrgDominantLineageText;
        private TextMeshProUGUI _myOrgDestinyLineText;
        private readonly List<DnaBasePairUI> _myOrgMiniHelixPairs = new List<DnaBasePairUI>(8);
        private Image _myOrgSymFill;
        private TextMeshProUGUI _myOrgSymLabel;
        private TextMeshProUGUI _myOrgSymCounterText;
        private Image _myOrgSeiFill;
        private TextMeshProUGUI _myOrgSeiLabel;
        private TextMeshProUGUI _myOrgSeiCounterText;
        private Image _myOrgRadFill;
        private TextMeshProUGUI _myOrgRadLabel;
        private TextMeshProUGUI _myOrgRadCounterText;
        private TextMeshProUGUI _myOrgKeystonesListText;

        private GameObject _pendingPointsPillObj;
        private Image _pendingPointsPillBorder;
        private TextMeshProUGUI _pendingPointsPillText;
        private GameObject _pendingKeystonePillObj;
        private Image _pendingKeystonePillBorder;
        private TextMeshProUGUI _pendingKeystonePillText;
        private int _lastPendingPointsPillCount = -1;
        private bool _lastPendingKeystonePillVisible;
        private bool _lastPendingPillPlaying;
        private bool _lastPendingPillHasBranch;
        private const float Era3OffscreenMaxDistance = 95.0f;
        private readonly List<RectTransform> _activeOffscreenRts = new List<RectTransform>(5);
        private GameObject _motherNodeHintObj;
        private TextMeshProUGUI _motherNodeHintText;
        private int _lastMotherNodeHintDist = -1;

        // Racimo Circular de Habilidades Activas (Esquina Inferior Derecha)
        private sealed class AbilitySlotUI
        {
            public int index; // 0=Dash, 1=Vortex, 2=Leap
            public GameObject rootObj;
            public RectTransform rootRt;
            public Button button;
            public Image haloImage;
            public Image discImage;
            public Image iconImage;
            public Image cooldownFillImage;
            public Image readyFlashImage;
            public TextMeshProUGUI cooldownText;
            public TextMeshProUGUI keyText;
            public RectTransform keyPillRt;
            public TextMeshProUGUI levelText;
            public GameObject lockCrossObj;
            public Color accentColor;
            public float baseScale = 1f;
            public float flashTimer;
            public float prevReady = 1f;
            public int lastAbilityLevel = -1;
            public int lastCooldownTenths = -1;
            public string lastLang;
        }
        private GameObject _abilityClusterRootObj;
        private RectTransform _abilityClusterRt;
        private readonly List<AbilitySlotUI> _abilitySlots = new List<AbilitySlotUI>(3);
        private CanvasGroup _tutorialCanvasGroup;

        // Bloque 4: Barra discreta de Impulso Alar (solo visible con Vuelo Secreto desbloqueado en uso/recarga)
        private GameObject _wingImpulseBarObj;
        private Image _wingImpulseFill;
        private TextMeshProUGUI _wingImpulseText;

        // Bloque 5: Overlay de Susurros del Climax de Era III y Pantalla de Revelacion de Era IV
        private GameObject _era3ClimaxOverlay;
        private TextMeshProUGUI _climaxWhisperText;
        private TextMeshProUGUI _climaxSkipHintText;
        private CanvasGroup _climaxWhisperGroup;
        private GameObject _era4RevealScreen;
        private Image _era4ModalBorder;
        private Image _era4ApexEmblemImg;
        private TextMeshProUGUI _era4ApexTitleText;
        private TextMeshProUGUI _era4ApexDescText;
        private Image _era4SecretBadgeBorder;
        private Image _era4SecretBadgeBg;
        private TextMeshProUGUI _era4SecretBadgeTitleText;
        private TextMeshProUGUI _era4SecretBadgeHintText;
        private TextMeshProUGUI _era4PathwayLineText;
        private TextMeshProUGUI _era4AffinityLineText;
        private TextMeshProUGUI _era4MutationsBodyText;
        private TextMeshProUGUI _era4MaxSkillsBodyText;
        private TextMeshProUGUI _era4TimeEra1Text;
        private TextMeshProUGUI _era4TimeEra2Text;
        private TextMeshProUGUI _era4TimeEra3Text;
        private TextMeshProUGUI _era4TimeTotalText;
        private readonly TextMeshProUGUI[] _era4StatValues = new TextMeshProUGUI[8];
        private readonly TextMeshProUGUI[] _era4StatHeaders = new TextMeshProUGUI[8];
        private GameObject _pauseFinalDossierBtn;
        private int _lastClimaxWhisperIdx = -1;
        private int _lastEra4StatHash = -1;

        // Pre-Release: 3 Emblemas de Destino en Menu Principal, Brujula Perimetral Era III, y toggle [H] ocultar HUD
        private readonly Image[] _titleEmblemBg = new Image[3];
        private readonly Image[] _titleEmblemBorder = new Image[3];
        private readonly Image[] _titleEmblemIcon = new Image[3];
        private readonly TextMeshProUGUI[] _titleEmblemLockedGlyph = new TextMeshProUGUI[3];
        private GameObject _titleEmblemTooltipObj;
        private TextMeshProUGUI _titleEmblemTooltipText;
        private Image _titleEmblemTooltipBorder;
        private GameObject _era3ObjectiveCompassObj;
        private Image _era3ObjCompassBg;
        private Image _era3ObjCompassBorder;
        private RectTransform _era3ObjCompassArrowRt;
        private Image _era3ObjCompassArrowImg;
        private TextMeshProUGUI _era3ObjCompassDistText;
        private bool _isHudHidden;
        private GameObject _hudToggleNoticeObj;
        private CanvasGroup _hudToggleNoticeGroup;
        private TextMeshProUGUI _hudToggleNoticeText;
        private float _hudToggleNoticeTimer;
        public bool IsHudHidden => _isHudHidden;
        public bool IsEra3ObjectiveCompassVisibleDebug => _era3ObjectiveCompassObj != null && _era3ObjectiveCompassObj.activeSelf;
        public bool IsTitleEmblemLitDebug(int idx) => idx >= 0 && idx < 3 && _titleEmblemIcon[idx] != null && _titleEmblemIcon[idx].color.a > 0.7f;
        public void ToggleHudVisibility()
        {
            _isHudHidden = !_isHudHidden;
            PrimordiaMode mode = PrimordiaGameController.Instance != null ? PrimordiaGameController.Instance.Mode : PrimordiaMode.Playing;
            if (_hudScreen != null) _hudScreen.SetActive(mode != PrimordiaMode.Title && !_isHudHidden);
            if (_popupLayer != null) _popupLayer.gameObject.SetActive(mode != PrimordiaMode.Title && !_isHudHidden);
            if (_isHudHidden && _hudToggleNoticeObj != null && _hudToggleNoticeGroup != null)
            {
                if (_hudToggleNoticeText != null) _hudToggleNoticeText.text = LocalizationManager.Get("hud.hidden_notice");
                _hudToggleNoticeObj.SetActive(true);
                _hudToggleNoticeGroup.alpha = 1f;
                _hudToggleNoticeTimer = 1.5f;
            }
            else if (!_isHudHidden && _hudToggleNoticeObj != null)
            {
                _hudToggleNoticeTimer = 0f;
                _hudToggleNoticeObj.SetActive(false);
            }
        }
        public void ClearTransientQueuesForNewRun()
        {
            _toastQueue.Clear();
            _combatBannerQueue.Clear();
            _delayedCombatBannerText = string.Empty;
            _delayedCombatBannerTimer = 0f;
            System.Array.Clear(_smallPopupBuffer, 0, _smallPopupBuffer.Length);
            _pendingTransitionScale = 0;
            _isHudHidden = false;
            _hudToggleNoticeTimer = 0f;
            if (_hudToggleNoticeObj != null) _hudToggleNoticeObj.SetActive(false);
        }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private GameObject _devOverlayObj;
        private TextMeshProUGUI _inspect1Text;
        private TextMeshProUGUI _inspect2Text;
        private TextMeshProUGUI _inspect3Text;
#endif
        private Button _muteButton;
        private TextMeshProUGUI _muteLabelText;
        private Button _titleMuteBtn;
        private Image _titleMuteBorder;
        private TextMeshProUGUI _titleMuteLabel;
        private Button _pauseMuteBtn;
        private Image _pauseMuteBorder;
        private TextMeshProUGUI _pauseMuteLabel;
        private TextMeshProUGUI _transitionBannerText;

        // Popups numericos flotantes
        private readonly List<FloatingPopup> _popups = new List<FloatingPopup>();
        private Transform _popupLayer;

        // Pausa y Bichopedia
        private Slider _ambientSlider;
        private Slider _sfxSlider;
        private TextMeshProUGUI _codexBtnLabel;
        private TextMeshProUGUI _bichopediaHudBtnLabel;
        private GameObject _bichopediaUnreadBadge;
        private TextMeshProUGUI _bichopediaUnreadText;
        private TextMeshProUGUI _codexHeaderText;
        private BichopediaCategory _selectedBichopediaCategory = BichopediaCategory.MyOrganism;
        private readonly Dictionary<BichopediaCategory, Image> _bichopediaTabBorders = new Dictionary<BichopediaCategory, Image>();
        private readonly Dictionary<BichopediaCategory, TextMeshProUGUI> _bichopediaTabLabels = new Dictionary<BichopediaCategory, TextMeshProUGUI>();
        private readonly List<CodexRowUI> _codexRows = new List<CodexRowUI>();
        private ScrollRect _bichopediaScrollRect;
        private RectTransform _bichopediaContentRect;
        private bool _era1AbilityNotified;

        // Pestana MI ORGANISMO (Visor 3D en vivo + Mapa radial de ramas y habilidades)
        private sealed class MyOrgBranchNodeUI
        {
            public UpgradeBranchId branchId;
            public Image borderImage;
            public TextMeshProUGUI titleText;
            public TextMeshProUGUI levelTagText;
            public TextMeshProUGUI statText;
            public readonly List<Image> orbFills = new List<Image>(5);
        }

        private const int OrgPreviewLayer = 30;
        private GameObject _myOrganismPanel;
        private RawImage _orgPreviewRawImage;
        private RenderTexture _orgPreviewRt;
        private GameObject _orgPreviewStudioRoot;
        private Camera _orgPreviewCamera;
        private GameObject _orgPreviewSubject;
        private ProceduralRigLocomotion _orgPreviewLocomotion;
        private GameObject _orgPreviewPivot;
        private int _orgPreviewBuiltScale = -1;
        private int _orgPreviewBuiltStage = -1;
        private float _orgPreviewYaw = 26f;
        private float _orgPreviewPitch = 28f;
        private float _orgPreviewInertiaX;
        private TextMeshProUGUI _myOrgSpeciesText;
        private TextMeshProUGUI _myOrgLevelText;
        private readonly List<MyOrgBranchNodeUI> _myOrgBranchNodes = new List<MyOrgBranchNodeUI>(6);
        private GameObject _myOrgDashCard;
        private Image _myOrgDashBorder;
        private TextMeshProUGUI _myOrgDashTitle;
        private TextMeshProUGUI _myOrgDashStat;
        private Image _myOrgDashFill;
        private GameObject _myOrgVortexCard;
        private Image _myOrgVortexBorder;
        private TextMeshProUGUI _myOrgVortexTitle;
        private TextMeshProUGUI _myOrgVortexStat;
        private Image _myOrgVortexFill;
        private GameObject _myOrgLeapCard;
        private Image _myOrgLeapBorder;
        private TextMeshProUGUI _myOrgLeapTitle;
        private TextMeshProUGUI _myOrgLeapStat;
        private Image _myOrgLeapFill;

        [Header("Serialized Bichopedia 3D Portraits")]
        [SerializeField] private List<CodexPortraitEntry> codexPortraits = new List<CodexPortraitEntry>();
        private readonly Dictionary<string, Sprite> _portraitLookup = new Dictionary<string, Sprite>();
        private float _displayedFill;

        public void SetBakedCodexPortraits(Dictionary<string, Sprite> portraits)
        {
            codexPortraits.Clear();
            _portraitLookup.Clear();
            if (portraits == null) return;
            foreach (var kv in portraits)
            {
                if (string.IsNullOrEmpty(kv.Key) || kv.Value == null) continue;
                codexPortraits.Add(new CodexPortraitEntry { id = kv.Key, sprite = kv.Value });
                _portraitLookup[kv.Key] = kv.Value;
            }
        }

        private void Awake()
        {
            Instance = this;
            _cam = Camera.main;
            _portraitLookup.Clear();
            for (int i = 0; i < codexPortraits.Count; i++)
            {
                if (!string.IsNullOrEmpty(codexPortraits[i].id) && codexPortraits[i].sprite != null)
                    _portraitLookup[codexPortraits[i].id] = codexPortraits[i].sprite;
            }
            CreateUiSprites();
            EnsureEventSystem();
            BuildUI();
        }

        private void OnDestroy()
        {
            if (_popupFontMat != null)
                Destroy(_popupFontMat);
            if (_orgPreviewCamera != null)
                _orgPreviewCamera.targetTexture = null;
            if (_orgPreviewRt != null)
            {
                _orgPreviewRt.Release();
                Destroy(_orgPreviewRt);
                _orgPreviewRt = null;
            }
            if (_orgPreviewStudioRoot != null)
                Destroy(_orgPreviewStudioRoot);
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
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                PrimordiaGameController.Instance.DevModeChanged -= RefreshDevOverlay;
                PrimordiaGameController.Instance.DevModeChanged += RefreshDevOverlay;
#endif
            }
            if (EconomyManager.Instance != null)
            {
                EconomyManager.Instance.EconomyUpdated -= RefreshAllData;
                EconomyManager.Instance.EconomyUpdated += RefreshAllData;
                EconomyManager.Instance.UpgradePurchased -= OnUpgradePurchased;
                EconomyManager.Instance.UpgradePurchased += OnUpgradePurchased;
                EconomyManager.Instance.BranchMastered -= OnBranchMastered;
                EconomyManager.Instance.BranchMastered += OnBranchMastered;
                EconomyManager.Instance.ResourceCollected -= OnResourceCollectedPulse;
                EconomyManager.Instance.ResourceCollected += OnResourceCollectedPulse;
                EconomyManager.Instance.LevelUpTriggered -= OnLevelUpFlash;
                EconomyManager.Instance.LevelUpTriggered += OnLevelUpFlash;
                EconomyManager.Instance.MilestoneUnlocked -= OnMilestoneUnlocked;
                EconomyManager.Instance.MilestoneUnlocked += OnMilestoneUnlocked;
                EconomyManager.Instance.TaxonomicFormUnlocked -= OnTaxonomicFormUnlocked;
                EconomyManager.Instance.TaxonomicFormUnlocked += OnTaxonomicFormUnlocked;
                EconomyManager.Instance.AbilityUpgraded -= OnAbilityUpgraded;
                EconomyManager.Instance.AbilityUpgraded += OnAbilityUpgraded;
                EconomyManager.Instance.ActiveAbilityUpgraded -= OnActiveAbilityUpgraded;
                EconomyManager.Instance.ActiveAbilityUpgraded += OnActiveAbilityUpgraded;
                EconomyManager.Instance.MutagenicFrenzyChanged -= OnMutagenicFrenzyChanged;
                EconomyManager.Instance.MutagenicFrenzyChanged += OnMutagenicFrenzyChanged;
                EconomyManager.Instance.GenomeUpdated -= OnGenomeUpdatedForHud;
                EconomyManager.Instance.GenomeUpdated += OnGenomeUpdatedForHud;
                EconomyManager.Instance.AffinityGained -= OnAffinityGained;
                EconomyManager.Instance.AffinityGained += OnAffinityGained;
                EconomyManager.Instance.ApexFlightLineageUnlocked -= OnApexFlightLineageUnlocked;
                EconomyManager.Instance.ApexFlightLineageUnlocked += OnApexFlightLineageUnlocked;
            }
            if (ScaleSpaceManager.Instance != null)
            {
                ScaleSpaceManager.Instance.ScaleChanged -= OnScaleChanged;
                ScaleSpaceManager.Instance.ScaleChanged += OnScaleChanged;
                ScaleSpaceManager.Instance.ScaleTransitionStarted -= OnScaleTransitionStarted;
                ScaleSpaceManager.Instance.ScaleTransitionStarted += OnScaleTransitionStarted;
                ScaleSpaceManager.Instance.TransitionStateChanged -= OnTransitionChanged;
                ScaleSpaceManager.Instance.TransitionStateChanged += OnTransitionChanged;
            }
            if (ResourceNodeManager.Instance != null)
            {
                ResourceNodeManager.Instance.ResourcePopupRequested -= SpawnFloatingPopup;
                ResourceNodeManager.Instance.ResourcePopupRequested += SpawnFloatingPopup;
                ResourceNodeManager.Instance.BroodlingResourcePopupRequested -= SpawnBroodlingFloatingPopup;
                ResourceNodeManager.Instance.BroodlingResourcePopupRequested += SpawnBroodlingFloatingPopup;
                ResourceNodeManager.Instance.SpecialPopupRequested -= SpawnTextPopup;
                ResourceNodeManager.Instance.SpecialPopupRequested += SpawnTextPopup;
            }
            if (PredatorManager.Instance != null)
            {
                PredatorManager.Instance.PopupRequested -= SpawnTextPopup;
                PredatorManager.Instance.PopupRequested += SpawnTextPopup;
                PredatorManager.Instance.PredatorDiscovered -= OnPredatorDiscovered;
                PredatorManager.Instance.PredatorDiscovered += OnPredatorDiscovered;
                PredatorManager.Instance.ToastRequested -= OnPredatorToast;
                PredatorManager.Instance.ToastRequested += OnPredatorToast;
                PredatorManager.Instance.LeviathanEntered -= OnLeviathanEntered;
                PredatorManager.Instance.LeviathanEntered += OnLeviathanEntered;
            }
            if (PlayerOrganismController.Instance != null)
            {
                PlayerOrganismController.Instance.VortexLockedAttempted -= OnVortexLockedAttempted;
                PlayerOrganismController.Instance.VortexLockedAttempted += OnVortexLockedAttempted;
                PlayerOrganismController.Instance.PlayerRespawnedAtCenter -= OnPlayerRespawnedAtCenter;
                PlayerOrganismController.Instance.PlayerRespawnedAtCenter += OnPlayerRespawnedAtCenter;
            }
            if (EcosystemEventManager.Instance != null)
            {
                EcosystemEventManager.Instance.EventStarted -= OnEcosystemEventStarted;
                EcosystemEventManager.Instance.EventStarted += OnEcosystemEventStarted;
                EcosystemEventManager.Instance.DualEventStarted -= OnDualEventStarted;
                EcosystemEventManager.Instance.DualEventStarted += OnDualEventStarted;
                EcosystemEventManager.Instance.MutagenicBannerRequested -= OnMutagenicBannerRequested;
                EcosystemEventManager.Instance.MutagenicBannerRequested += OnMutagenicBannerRequested;
                EcosystemEventManager.Instance.CatalyticEnzymePickedUp -= OnCatalyticEnzymePickedUp;
                EcosystemEventManager.Instance.CatalyticEnzymePickedUp += OnCatalyticEnzymePickedUp;
            }
            BiologicalCodex.CodexUpdated -= RefreshCodexUI;
            BiologicalCodex.CodexUpdated += RefreshCodexUI;
            BiologicalCodex.EntryDiscovered -= OnBichopediaEntryDiscovered;
            BiologicalCodex.EntryDiscovered += OnBichopediaEntryDiscovered;
            if (GraphicsSettingsManager.Instance != null)
            {
                GraphicsSettingsManager.Instance.SettingsChanged -= RefreshGraphicsUI;
                GraphicsSettingsManager.Instance.SettingsChanged += RefreshGraphicsUI;
            }
            if (PlayerOrganismController.Instance != null)
            {
                PlayerOrganismController.Instance.RadiationIncompatibleAttempted -= OnRadiationIncompatibleAttempted;
                PlayerOrganismController.Instance.RadiationIncompatibleAttempted += OnRadiationIncompatibleAttempted;
            }
            LocalizationManager.OnLanguageChanged -= HandleLanguageChanged;
            LocalizationManager.OnLanguageChanged += HandleLanguageChanged;
        }

        private void Unsubscribe()
        {
            LocalizationManager.OnLanguageChanged -= HandleLanguageChanged;
            if (PlayerOrganismController.Instance != null)
                PlayerOrganismController.Instance.RadiationIncompatibleAttempted -= OnRadiationIncompatibleAttempted;
            if (GraphicsSettingsManager.Instance != null)
                GraphicsSettingsManager.Instance.SettingsChanged -= RefreshGraphicsUI;
            if (PrimordiaGameController.Instance != null)
            {
                PrimordiaGameController.Instance.ModeChanged -= RefreshMode;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                PrimordiaGameController.Instance.DevModeChanged -= RefreshDevOverlay;
#endif
            }
            if (EconomyManager.Instance != null)
            {
                EconomyManager.Instance.EconomyUpdated -= RefreshAllData;
                EconomyManager.Instance.UpgradePurchased -= OnUpgradePurchased;
                EconomyManager.Instance.BranchMastered -= OnBranchMastered;
                EconomyManager.Instance.ResourceCollected -= OnResourceCollectedPulse;
                EconomyManager.Instance.LevelUpTriggered -= OnLevelUpFlash;
                EconomyManager.Instance.MilestoneUnlocked -= OnMilestoneUnlocked;
                EconomyManager.Instance.TaxonomicFormUnlocked -= OnTaxonomicFormUnlocked;
                EconomyManager.Instance.AbilityUpgraded -= OnAbilityUpgraded;
                EconomyManager.Instance.ActiveAbilityUpgraded -= OnActiveAbilityUpgraded;
                EconomyManager.Instance.MutagenicFrenzyChanged -= OnMutagenicFrenzyChanged;
                EconomyManager.Instance.GenomeUpdated -= OnGenomeUpdatedForHud;
                EconomyManager.Instance.AffinityGained -= OnAffinityGained;
                EconomyManager.Instance.ApexFlightLineageUnlocked -= OnApexFlightLineageUnlocked;
            }
            if (ScaleSpaceManager.Instance != null)
            {
                ScaleSpaceManager.Instance.ScaleChanged -= OnScaleChanged;
                ScaleSpaceManager.Instance.ScaleTransitionStarted -= OnScaleTransitionStarted;
                ScaleSpaceManager.Instance.TransitionStateChanged -= OnTransitionChanged;
            }
            if (ResourceNodeManager.Instance != null)
            {
                ResourceNodeManager.Instance.ResourcePopupRequested -= SpawnFloatingPopup;
                ResourceNodeManager.Instance.BroodlingResourcePopupRequested -= SpawnBroodlingFloatingPopup;
                ResourceNodeManager.Instance.SpecialPopupRequested -= SpawnTextPopup;
            }
            if (PredatorManager.Instance != null)
            {
                PredatorManager.Instance.PopupRequested -= SpawnTextPopup;
                PredatorManager.Instance.PredatorDiscovered -= OnPredatorDiscovered;
                PredatorManager.Instance.ToastRequested -= OnPredatorToast;
                PredatorManager.Instance.LeviathanEntered -= OnLeviathanEntered;
            }
            if (PlayerOrganismController.Instance != null)
            {
                PlayerOrganismController.Instance.VortexLockedAttempted -= OnVortexLockedAttempted;
                PlayerOrganismController.Instance.PlayerRespawnedAtCenter -= OnPlayerRespawnedAtCenter;
            }
            if (EcosystemEventManager.Instance != null)
            {
                EcosystemEventManager.Instance.EventStarted -= OnEcosystemEventStarted;
                EcosystemEventManager.Instance.DualEventStarted -= OnDualEventStarted;
                EcosystemEventManager.Instance.MutagenicBannerRequested -= OnMutagenicBannerRequested;
                EcosystemEventManager.Instance.CatalyticEnzymePickedUp -= OnCatalyticEnzymePickedUp;
            }
            BiologicalCodex.CodexUpdated -= RefreshCodexUI;
            BiologicalCodex.EntryDiscovered -= OnBichopediaEntryDiscovered;
        }

        public void OpenCodexFromScript(BichopediaCategory category = BichopediaCategory.Evolutions)
        {
            _selectedBichopediaCategory = category;
            if (PrimordiaGameController.Instance != null)
                PrimordiaGameController.Instance.OpenBichopedia(false);
            RefreshCodexUI();
        }

        private void Update()
        {
            if (_startupFadeImg != null && _startupFadeImg.gameObject.activeSelf)
            {
                if (_startupFadeDelayFrames > 0)
                {
                    _startupFadeDelayFrames--;
                }
                else
                {
                    _startupFadeTimer -= Time.unscaledDeltaTime;
                    float a = Mathf.Clamp01(_startupFadeTimer / 0.35f);
                    Color fc = _startupFadeImg.color;
                    fc.a = a;
                    _startupFadeImg.color = fc;
                    if (_startupFadeTimer <= 0f)
                        _startupFadeImg.gameObject.SetActive(false);
                }
            }

            if (_cam == null) _cam = Camera.main;

            EconomyManager eco = EconomyManager.Instance;
            if (eco != null)
            {
                if (_rateValueText != null)
                {
                    long xpFloor = (long)System.Math.Floor(eco.CurrentLevelXp);
                    long reqFloor = (long)System.Math.Floor(eco.CurrentLevelXpRequired);
                    long rateTenths = (long)System.Math.Round(eco.RecentBiomassPerSecond * 10.0);
                    string curLang = LocalizationManager.CurrentLanguageCode;
                    if (xpFloor != _lastRateXp || reqFloor != _lastRateReq || rateTenths != _lastRatePerSecTenths || !string.Equals(curLang, _lastRateLang, System.StringComparison.Ordinal))
                    {
                        _lastRateXp = xpFloor;
                        _lastRateReq = reqFloor;
                        _lastRatePerSecTenths = rateTenths;
                        _lastRateLang = curLang;
                        _rateValueText.text = LocalizationManager.Format("hud.xp_rate",
                            NumberFormatter.Format(eco.CurrentLevelXp),
                            NumberFormatter.Format(eco.CurrentLevelXpRequired),
                            NumberFormatter.FormatRate(eco.RecentBiomassPerSecond));
                    }
                }

                if (_xpBarFill != null)
                {
                    float targetXp = eco.CurrentLevelXpNormalized;
                    _displayedFill = Mathf.Lerp(_displayedFill, targetXp, Time.unscaledDeltaTime * 10f);
                    _xpBarFill.fillAmount = _displayedFill;
                }

                if (_xpElasticTimer > 0f)
                {
                    _xpElasticTimer = Mathf.Max(0f, _xpElasticTimer - Time.unscaledDeltaTime);
                    float u = _xpElasticTimer / 0.24f;
                    float bulge = 1f + 0.22f * Mathf.Sin(u * Mathf.PI);
                    if (_xpTrackRt != null)
                        _xpTrackRt.localScale = new Vector3(1f, bulge, 1f);
                }
                else if (_xpTrackRt != null)
                {
                    _xpTrackRt.localScale = Vector3.one;
                }

                if (_levelUpGlowTimer > 0f)
                {
                    _levelUpGlowTimer = Mathf.Max(0f, _levelUpGlowTimer - Time.unscaledDeltaTime);
                    float glow = _levelUpGlowTimer / 0.55f;
                    if (_biomassValueRt != null)
                        _biomassValueRt.localScale = Vector3.one * (1f + 0.16f * Mathf.Sin(glow * Mathf.PI));
                    if (_biomassValueText != null)
                        _biomassValueText.color = Color.Lerp(PrimordiaPalette.UiTextPrimary, PrimordiaPalette.AnomalocarisGold, glow);
                }
                else
                {
                    if (_biomassValueRt != null) _biomassValueRt.localScale = Vector3.one;
                    if (_biomassValueText != null) _biomassValueText.color = PrimordiaPalette.UiTextPrimary;
                }

                if (_flowText != null && _flowBarFill != null)
                {
                    float mult = eco.MetabolicFlowMultiplier;
                    int hudScale = _pendingTransitionScale > 0
                        ? _pendingTransitionScale
                        : (ScaleSpaceManager.Instance != null ? ScaleSpaceManager.Instance.ActiveScaleIndex : (eco.CurrentScaleIndex > 0 ? eco.CurrentScaleIndex : 1));
                    bool isEra3Flow = hudScale >= 3;
                    string key = "hud.flow";
                    int abilityLvl = -1;
                    Color fCol = eco.IsHighFlow ? PrimordiaPalette.UiAccentEmerald : PrimordiaPalette.UiAccentCyan;
                    if (eco.HasMilestoneFlowVortex && eco.IsHighFlow)
                    {
                        if (isEra3Flow)
                        {
                            EvolutionBranch e3f = PlayerOrganismController.ResolveEra3Pathway(eco);
                            string suf = e3f == EvolutionBranch.Seismic ? "sei" : (e3f == EvolutionBranch.TechRadioactive ? "bio" : "sym");
                            key = $"hud.flow_e3_{suf}";
                            abilityLvl = eco.VortexAbilityLevel;
                            fCol = EconomyManager.GetBranchAccentColor(e3f);
                        }
                        else
                        {
                            key = "hud.flow_vortex";
                        }
                    }
                    int multHundredths = Mathf.RoundToInt(mult * 100f);
                    string curLang = LocalizationManager.CurrentLanguageCode;
                    if (multHundredths != _lastFlowMultHundredths || abilityLvl != _lastFlowAbilityLvl || !string.Equals(key, _lastFlowKey, System.StringComparison.Ordinal) || !string.Equals(curLang, _lastFlowLang, System.StringComparison.Ordinal))
                    {
                        _lastFlowMultHundredths = multHundredths;
                        _lastFlowAbilityLvl = abilityLvl;
                        _lastFlowKey = key;
                        _lastFlowLang = curLang;
                        _flowText.text = abilityLvl >= 0
                            ? LocalizationManager.Format(key, mult, abilityLvl)
                            : LocalizationManager.Format(key, mult);
                    }
                    _flowText.color = fCol;
                    _flowBarFill.color = fCol;
                    _flowBarFill.fillAmount = eco.MetabolicFlowCharge;
                }

                UpdateLivingEmblemAndOrbs(eco);
            }

            if (_expandScaleButton != null && (_dnaAnimActive || (PrimordiaGameController.Instance != null && PrimordiaGameController.Instance.Mode != PrimordiaMode.Playing)))
                _expandScaleButton.gameObject.SetActive(false);

            UpdateModalSwapTransition();
            UpdateAbilityAndToxicIndicators();
            UpdateActiveAbilitiesCluster();
            EnforceTutorialPersistence();
            UpdateMicroEventUI();
            UpdateMutagenicNucleusUI();
            UpdateMutagenicFrenzyUI();
            UpdateCatalyticEnzymeUI();
            UpdateLeviathanDuelUI();
            UpdateEra3ObjectivePerimeterCompass();
            ResolveOffscreenIndicatorOverlaps();
            UpdateHudToggleNotice();
            UpdateEdgePulseFlash();
            if (_nonCriticalBannerCooldown > 0f)
                _nonCriticalBannerCooldown = Mathf.Max(0f, _nonCriticalBannerCooldown - Time.unscaledDeltaTime);
            UpdateMilestoneToast();
            UpdateCombatBanner();
            LayoutTopBanners();
            UpdateFloatingPopups();
            UpdateGuideDiagrams();
            UpdateMyOrganismLivePreview();
            UpdateEvolutionTimelineUI();
            UpdateDnaMutationAnimation();
            UpdateEra3OrganicCompass();
            UpdateMotherNodeProximityHint();
            UpdateWingImpulseUI();
            UpdateEra3ClimaxOverlay();
            {
                bool isPlayingNow = PrimordiaGameController.Instance == null || PrimordiaGameController.Instance.Mode == PrimordiaMode.Playing;
                EconomyManager ecoPill = EconomyManager.Instance;
                int pCount = ecoPill != null ? ecoPill.PendingSkillPoints : 0;
                bool hasBranch = ecoPill != null && ecoPill.HasAnyUpgradeablePassiveBranch;
                bool ksPending = PrimordiaGameController.Instance != null && PrimordiaGameController.Instance.HasPendingKeystoneChoice;
                if (pCount != _lastPendingPointsPillCount || ksPending != _lastPendingKeystonePillVisible || isPlayingNow != _lastPendingPillPlaying || hasBranch != _lastPendingPillHasBranch)
                    RefreshPendingPointsPill(isPlayingNow);
            }

            // Failsafe del mismo frame: evitar cualquier hardlock en MutagenicChoice si hay 0 botones activos/interactables
            if (PrimordiaGameController.Instance != null && PrimordiaGameController.Instance.Mode == PrimordiaMode.MutagenicChoice)
                VerifyMutagenicChoiceFailsafe();

            if (_expandScaleButton != null && _expandScaleButton.gameObject.activeSelf && _expandBorderImage != null)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 4.5f);
                _expandBorderImage.color = Color.Lerp(PrimordiaPalette.UiAccentCyan, PrimordiaPalette.UiAccentEmerald, pulse);
            }

            UpdateFpsCounterDisplay();
        }

        private void OnGenomeUpdatedForHud()
        {
            if (_bichopediaScreen != null && _bichopediaScreen.activeSelf && _selectedBichopediaCategory == BichopediaCategory.MyOrganism)
                RefreshMyOrganismTab();
            RefreshAllData();
        }

        private void OnApexFlightLineageUnlocked()
        {
            ShowCelebrationToast(
                LocalizationManager.Get("era3.apex_unlocked.title"),
                LocalizationManager.Get("era3.apex_unlocked.desc"),
                PrimordiaPalette.AnomalocarisGold,
                isMajorMilestone: true);
            ShowCombatBanner(
                LocalizationManager.Get("era3.banner.secret_flight"),
                PrimordiaPalette.AnomalocarisGold);
            _edgePulseColor = PrimordiaPalette.AnomalocarisGold;
            _edgePulseTimer = 1.8f;
        }

        private void UpdateHudToggleNotice()
        {
            if (_hudToggleNoticeObj == null || !_hudToggleNoticeObj.activeSelf) return;
            _hudToggleNoticeTimer -= Time.unscaledDeltaTime;
            if (_hudToggleNoticeTimer <= 0f)
            {
                _hudToggleNoticeObj.SetActive(false);
                return;
            }
            if (_hudToggleNoticeGroup != null)
                _hudToggleNoticeGroup.alpha = Mathf.Clamp01(_hudToggleNoticeTimer / 0.55f);
        }

        private void UpdateEra3ObjectivePerimeterCompass()
        {
            if (_era3ObjectiveCompassObj == null) return;
            PrimordiaMode mode = PrimordiaGameController.Instance != null ? PrimordiaGameController.Instance.Mode : PrimordiaMode.Title;
            EconomyManager eco = EconomyManager.Instance;
            PlayerOrganismController player = PlayerOrganismController.Instance;
            int scaleIdx = ScaleSpaceManager.Instance != null ? ScaleSpaceManager.Instance.ActiveScaleIndex : 1;
            if (mode != PrimordiaMode.Playing || scaleIdx < 3 || eco == null || eco.Era3ClimaxSeen || player == null || _cam == null)
            {
                if (_era3ObjectiveCompassObj.activeSelf) _era3ObjectiveCompassObj.SetActive(false);
                return;
            }

            Vector3 pPos = player.transform.position;
            EvolutionBranch path = PlayerOrganismController.ResolveEra3Pathway(eco);
            bool hasTarget = false;
            Vector3 targetPos = Vector3.zero;
            float dist = 0f;
            string labelKey = "hud.compass.mother_node";

            if (path == EvolutionBranch.Symbiotic)
            {
                labelKey = "hud.compass.mother_node";
                if (Scale3ChunkManager.Instance != null)
                    hasTarget = Scale3ChunkManager.Instance.TryGetNearestUnpurifiedMotherNode(pPos, out targetPos, out dist);
            }
            else if (path == EvolutionBranch.TechRadioactive)
            {
                labelKey = "hud.compass.ruin";
                if (Scale3ChunkManager.Instance != null)
                    hasTarget = Scale3ChunkManager.Instance.TryGetNearestUnassimilatedRuin(pPos, out targetPos, out dist, out _);
            }
            else
            {
                labelKey = "hud.compass.colossus";
                if (PredatorManager.Instance != null && PredatorManager.Instance.Era3ColossiDefeated < 1)
                    hasTarget = PredatorManager.Instance.TryGetNearestActiveLeviathanDistance(pPos, out dist, out targetPos);
            }

            if (!hasTarget)
            {
                if (_era3ObjectiveCompassObj.activeSelf) _era3ObjectiveCompassObj.SetActive(false);
                return;
            }

            ComputeOffscreenSafeRect(out float minX, out float maxX, out float minY, out float maxY, out _);
            Vector3 sp = _cam.WorldToScreenPoint(targetPos + Vector3.up * 1.8f);
            bool onScreen = sp.z > 0f && sp.x >= minX && sp.x <= maxX && sp.y >= minY && sp.y <= maxY;
            if (onScreen)
            {
                if (_era3ObjectiveCompassObj.activeSelf) _era3ObjectiveCompassObj.SetActive(false);
                return;
            }

            if (!_era3ObjectiveCompassObj.activeSelf) _era3ObjectiveCompassObj.SetActive(true);
            Color accent = EconomyManager.GetBranchAccentColor(path);
            Vector2 screenCenter = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            Vector2 dir = new Vector2(sp.x, sp.y) - screenCenter;
            if (sp.z < 0f) dir = -dir;
            if (dir.sqrMagnitude < 0.001f) dir = Vector2.up;
            dir.Normalize();

            float halfW = (maxX - minX) * 0.5f;
            float halfH = (maxY - minY) * 0.5f;
            float tX = Mathf.Abs(dir.x) > 0.001f ? halfW / Mathf.Abs(dir.x) : 99999f;
            float tY = Mathf.Abs(dir.y) > 0.001f ? halfH / Mathf.Abs(dir.y) : 99999f;
            Vector2 edgePos = new Vector2((minX + maxX) * 0.5f, (minY + maxY) * 0.5f) + dir * Mathf.Min(tX, tY);
            ClampOffscreenSafeZones(ref edgePos, minX, maxX, minY, maxY);

            RectTransform rt = _era3ObjectiveCompassObj.GetComponent<RectTransform>();
            if (rt != null) rt.position = new Vector3(edgePos.x, edgePos.y, 0f);
            if (_era3ObjCompassArrowRt != null)
            {
                PositionCompassArrowOutsidePill(_era3ObjCompassArrowRt, dir);
                _era3ObjCompassArrowRt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f);
            }
            if (_era3ObjCompassBorder != null) _era3ObjCompassBorder.color = accent;
            if (_era3ObjCompassArrowImg != null) _era3ObjCompassArrowImg.color = accent;
            if (_era3ObjCompassDistText != null)
            {
                _era3ObjCompassDistText.text = LocalizationManager.Format(labelKey, dist);
                _era3ObjCompassDistText.color = Color.Lerp(Color.white, accent, 0.25f);
            }
        }

        private void OnResourceCollectedPulse(double amount, Vector3 worldPos, int tier, bool isRare)
        {
            _xpElasticTimer = 0.24f;
        }

        private void OnLevelUpFlash(int newLevel)
        {
            _levelUpGlowTimer = 0.55f;
        }

        private void OnPlayerRespawnedAtCenter()
        {
            ShowCelebrationToast(
                LocalizationManager.Get("toast.respawn_title"),
                LocalizationManager.Get("toast.respawn_desc"),
                PrimordiaPalette.UiAccentEmerald);
        }

        private void UpdateLivingEmblemAndOrbs(EconomyManager eco)
        {
            float t = Time.unscaledTime;
            float flowRatio = eco.MetabolicFlowCharge;
            int activeScale = ScaleSpaceManager.Instance != null ? ScaleSpaceManager.Instance.ActiveScaleIndex : 1;
            Color stageCol = GetDynamicEmblemColor(activeScale, eco.CurrentTaxonomicStage);

            if (_emblemRootRt != null)
            {
                float beatRate = 2.6f + flowRatio * 3.8f;
                float beat = 1f + 0.055f * Mathf.Sin(t * beatRate) + (_xpElasticTimer > 0f ? 0.07f : 0f);
                _emblemRootRt.localScale = Vector3.one * beat;
            }
            if (_emblemCoreImg != null)
                _emblemCoreImg.color = Color.Lerp(stageCol, Color.white, 0.22f + flowRatio * 0.20f);
            if (_emblemRingImg != null)
                _emblemRingImg.color = new Color(stageCol.r, stageCol.g, stageCol.b, 0.55f + 0.30f * Mathf.Sin(t * 2.2f));
            if (_emblemFlowHaloImg != null)
            {
                float haloScale = 1.05f + flowRatio * 0.42f + 0.08f * Mathf.Sin(t * 4.2f);
                _emblemFlowHaloImg.rectTransform.localScale = Vector3.one * haloScale;
                _emblemFlowHaloImg.color = new Color(stageCol.r, stageCol.g, stageCol.b, 0.16f + flowRatio * 0.45f);
            }

            bool[] unlocked =
            {
                eco.HasMilestoneOsmosis,
                eco.HasMilestoneChainCatalysis,
                eco.HasMilestoneFlowVortex,
                eco.HasMilestonePrimordialResonance
            };
            for (int i = 0; i < _milestoneBadges.Count && i < unlocked.Length; i++)
            {
                MilestoneBadgeUI badge = _milestoneBadges[i];
                bool on = unlocked[i];
                Color activeCol = i == 3 ? PrimordiaPalette.AnomalocarisGold : (i >= 1 ? PrimordiaPalette.UiAccentEmerald : PrimordiaPalette.UiAccentCyan);
                if (badge.rectTransform != null)
                {
                    float orbPulse = on ? 1.06f + 0.09f * Mathf.Sin(t * 3.1f + i * 1.1f) : 0.88f;
                    badge.rectTransform.localScale = Vector3.one * orbPulse;
                }
                if (badge.coreImage != null)
                    badge.coreImage.color = on ? Color.Lerp(activeCol, Color.white, 0.25f) : new Color(0.18f, 0.28f, 0.34f, 0.32f);
                if (badge.haloImage != null)
                    badge.haloImage.color = on ? new Color(activeCol.r, activeCol.g, activeCol.b, 0.38f + 0.20f * Mathf.Sin(t * 2.8f + i)) : new Color(0.10f, 0.20f, 0.25f, 0.12f);
            }
        }

        private void UpdateModalSwapTransition()
        {
            if (_modalSwapAnimTimer <= 0f) return;
            _modalSwapAnimTimer = Mathf.Max(0f, _modalSwapAnimTimer - Time.unscaledDeltaTime);
            float t = 1f - (_modalSwapAnimTimer / 0.14f);
            float ease = 1f - Mathf.Pow(1f - Mathf.Clamp01(t), 2f);
            float scale = Mathf.Lerp(0.90f, 1f, ease);
            float alpha = Mathf.Lerp(0.18f, 1f, ease);
            for (int i = 0; i < _levelUpCards.Count; i++)
            {
                if (_levelUpCards[i].rectTransform != null)
                    _levelUpCards[i].rectTransform.localScale = Vector3.one * scale;
                if (_levelUpCards[i].canvasGroup != null)
                    _levelUpCards[i].canvasGroup.alpha = alpha;
            }
        }

        private Color GetDynamicEmblemColor(int scaleIndex, int taxonomicStage)
        {
            if (scaleIndex >= 2)
            {
                return taxonomicStage switch
                {
                    0 => PrimordiaPalette.Hex("#38BDF8"),
                    1 => PrimordiaPalette.Hex("#4ADE80"),
                    2 => PrimordiaPalette.MedusaMagenta,
                    _ => PrimordiaPalette.AnomalocarisGold
                };
            }
            return taxonomicStage switch
            {
                0 => PrimordiaPalette.UiAccentCyan,
                1 => PrimordiaPalette.UiAccentEmerald,
                2 => PrimordiaPalette.Hex("#C084FC"),
                _ => PrimordiaPalette.AnomalocarisGold
            };
        }

        private void UpdateAbilityAndToxicIndicators()
        {
            PlayerOrganismController player = PlayerOrganismController.Instance;
            if (player == null) return;

            bool eraOne = player.ActiveScale < 2;
            bool eraThree = player.ActiveScale >= 3;
            bool playing = PrimordiaGameController.Instance == null || PrimordiaGameController.Instance.Mode == PrimordiaMode.Playing;
            bool showWorldGlyphs = playing && player.ShowWorldDiegeticAbilityArcs && !player.IsRespawning;

            UpdateDiegeticGlyph(_diegeticDashGlyph, showWorldGlyphs, player.DashHintWorldPos, player.DashHintAlpha, PrimordiaPalette.UiAccentEmerald);
            Color vGlyphCol = eraThree ? PrimordiaPalette.Hex("#6BFF3B") : PrimordiaPalette.MedusaMagenta;
            UpdateDiegeticGlyph(_diegeticVortexGlyph, showWorldGlyphs && !eraOne, player.VortexHintWorldPos, player.VortexHintAlpha, vGlyphCol);
            UpdateDiegeticGlyph(_diegeticLeapGlyph, showWorldGlyphs && eraThree, player.LeapHintWorldPos, player.LeapHintAlpha, PrimordiaPalette.Hex("#A3E635"));

            if (_lethalVignetteImg != null)
            {
                bool inLethal = !eraThree && player.IsInLethalZone && playing;
                bool inRadDanger = eraThree && player.RadiationDanger01 > 0.02f && playing;
                if (inLethal || inRadDanger)
                {
                    float p = inRadDanger ? player.RadiationDanger01 : player.LethalZoneProgress01;
                    float pulse = 0.72f + 0.28f * Mathf.Sin(Time.unscaledTime * (7f + p * 8f));
                    Color vigCol = inRadDanger
                        ? Color.Lerp(new Color(0.55f, 0.78f, 0.12f, 1f), new Color(0.95f, 0.18f, 0.10f, 1f), p)
                        : (eraOne ? new Color(0.95f, 0.24f, 0.14f, 1f) : new Color(0.68f, 0.10f, 0.42f, 1f));
                    vigCol.a = Mathf.Clamp01((0.28f + 0.56f * p) * pulse);
                    _lethalVignetteImg.color = vigCol;
                    if (!_lethalVignetteImg.gameObject.activeSelf)
                        _lethalVignetteImg.gameObject.SetActive(true);
                }
                else if (_lethalVignetteImg.gameObject.activeSelf)
                {
                    _lethalVignetteImg.gameObject.SetActive(false);
                }
            }

            if (_lethalBannerObj != null)
            {
                bool showBorderEra3 = eraThree && player.Era3BorderFactor01 > 0.65f && !player.IsRespawning && playing;
                bool showBanner = eraThree ? showBorderEra3 : (player.IsInLethalZone && !player.IsRespawning && playing);
                if (_lethalBannerObj.activeSelf != showBanner)
                    _lethalBannerObj.SetActive(showBanner);
                if (showBanner && _lethalBannerBorder != null && _lethalBannerText != null)
                {
                    var bgImg = _lethalBannerObj.GetComponent<Image>();
                    if (eraThree)
                    {
                        if (bgImg != null) bgImg.color = new Color(0.06f, 0.12f, 0.13f, 0.84f);
                        _lethalBannerBorder.color = new Color(0.54f, 0.72f, 0.70f, 0.90f);
                        _lethalBannerText.color = new Color(0.84f, 0.94f, 0.93f, 0.96f);
                    }
                    else
                    {
                        if (bgImg != null) bgImg.color = new Color(0.18f, 0.03f, 0.04f, 0.90f);
                        float pulse = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 8f);
                        Color warnCol = eraOne ? PrimordiaPalette.Hex("#FF6B4A") : PrimordiaPalette.Hex("#F43F5E");
                        _lethalBannerBorder.color = Color.Lerp(warnCol, PrimordiaPalette.AnomalocarisGold, pulse * 0.35f);
                        _lethalBannerText.color = Color.white;
                    }
                    int lethalScale = eraThree ? 3 : (eraOne ? 1 : 2);
                    string curLang = LocalizationManager.CurrentLanguageCode;
                    if (lethalScale != _lastLethalScale || !string.Equals(curLang, _lastLethalLang, System.StringComparison.Ordinal))
                    {
                        _lastLethalScale = lethalScale;
                        _lastLethalLang = curLang;
                        _lethalBannerText.text = LocalizationManager.Get(
                            eraThree ? "hud.lethal_era3" : (eraOne ? "hud.lethal_era1" : "hud.lethal_era2"));
                    }
                }
            }

            if (_bichopediaUnreadBadge != null && _bichopediaUnreadBadge.activeSelf)
            {
                float p = 0.78f + 0.22f * Mathf.Sin(Time.unscaledTime * 5.2f);
                _bichopediaUnreadBadge.transform.localScale = Vector3.one * (0.94f + p * 0.12f);
            }

            if (_pendingPointsPillObj != null && _pendingPointsPillObj.activeSelf)
            {
                float p = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 4.4f);
                _pendingPointsPillObj.transform.localScale = Vector3.one * (0.985f + p * 0.035f);
                if (_pendingPointsPillBorder != null)
                    _pendingPointsPillBorder.color = Color.Lerp(PrimordiaPalette.AnomalocarisGold, PrimordiaPalette.UiAccentEmerald, p * 0.45f);
            }

            if (_pendingKeystonePillObj != null && _pendingKeystonePillObj.activeSelf)
            {
                float p = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 3.8f + 1.1f);
                _pendingKeystonePillObj.transform.localScale = Vector3.one * (0.985f + p * 0.035f);
                if (_pendingKeystonePillBorder != null)
                    _pendingKeystonePillBorder.color = Color.Lerp(PrimordiaPalette.Hex("#1FE0D4"), PrimordiaPalette.Hex("#6BFF38"), p * 0.65f);
            }

            if (_toxicWarningText != null)
            {
                bool biomechRadHome = ScaleSpaceManager.Instance != null && ScaleSpaceManager.Instance.ActiveScaleIndex >= 3
                    && player.IsInRadioactiveZone && !player.IsInLethalZone
                    && PlayerOrganismController.ResolveEra3Pathway(EconomyManager.Instance) == EvolutionBranch.TechRadioactive;
                float resist = EconomyManager.Instance != null ? EconomyManager.Instance.ResistanceFactor : 0f;
                bool showWarn = biomechRadHome || (player.IsInToxicZone && !player.IsInLethalZone && resist < 0.98f);
                _toxicWarningText.gameObject.SetActive(showWarn);
                if (showWarn)
                {
                    if (biomechRadHome)
                    {
                        _toxicWarningText.color = PrimordiaPalette.Hex("#6BFF38");
                        string homePrefix = LocalizationManager.Get("hud.zone_biomech_home");
                        if (!string.Equals(homePrefix, _lastToxicPrefix, System.StringComparison.Ordinal))
                        {
                            _lastToxicPrefix = homePrefix;
                            _lastToxicSpdPct = 115;
                            _toxicWarningText.text = homePrefix;
                        }
                    }
                    else if (EconomyManager.Instance != null)
                    {
                        _toxicWarningText.color = PrimordiaPalette.Hex("#F59E0B");
                        int spdPct = Mathf.RoundToInt(EconomyManager.Instance.ToxicSpeedMultiplier * 100f);
                        int curScale = ScaleSpaceManager.Instance != null ? ScaleSpaceManager.Instance.ActiveScaleIndex : 1;
                        string prefix = LocalizationManager.Get(curScale >= 3
                            ? "hud.zone_acid_soil"
                            : (curScale >= 2 ? "hud.zone_corrosive" : "hud.zone_amber_toxic"));
                        if (spdPct != _lastToxicSpdPct || !string.Equals(prefix, _lastToxicPrefix, System.StringComparison.Ordinal))
                        {
                            _lastToxicSpdPct = spdPct;
                            _lastToxicPrefix = prefix;
                            _toxicWarningText.text = LocalizationManager.Format("hud.toxic_speed", prefix, spdPct);
                        }
                    }
                }
            }
        }

        private void UpdateDiegeticGlyph(TextMeshProUGUI glyph, bool allowVisible, Vector3 worldPos, float alpha, Color accent)
        {
            if (glyph == null) return;
            if (!allowVisible || alpha <= 0.02f || _cam == null || _hudScreenRt == null)
            {
                if (glyph.gameObject.activeSelf)
                    glyph.gameObject.SetActive(false);
                return;
            }

            Vector3 sp = _cam.WorldToScreenPoint(worldPos);
            if (sp.z <= 0f)
            {
                if (glyph.gameObject.activeSelf)
                    glyph.gameObject.SetActive(false);
                return;
            }

            if (!glyph.gameObject.activeSelf)
                glyph.gameObject.SetActive(true);

            RectTransformUtility.ScreenPointToLocalPointInRectangle(_hudScreenRt, sp, null, out Vector2 localPt);
            glyph.rectTransform.anchoredPosition = localPt;
            glyph.color = new Color(accent.r, accent.g, accent.b, Mathf.Clamp01(alpha) * 0.85f);
        }

        private void UpdateMicroEventUI()
        {
            bool playing = PrimordiaGameController.Instance == null || PrimordiaGameController.Instance.Mode == PrimordiaMode.Playing;
            EcosystemEventManager evt = EcosystemEventManager.Instance;
            _eventSlotBuffer.Clear();
            if (evt != null)
                evt.GetActiveEventSlots(_eventSlotBuffer);
            bool hasEvent = _eventSlotBuffer.Count > 0;
            bool showBanner = false;
            if (hasEvent && playing)
            {
                for (int i = 0; i < _eventSlotBuffer.Count; i++)
                {
                    string discId = EcosystemEventManager.GetDiscoveryIdForEvent(_eventSlotBuffer[i].Type);
                    if (!DiscoverySpotlightManager.HasSeen(discId))
                    {
                        showBanner = true;
                        break;
                    }
                }
            }

            if (_eventBannerObj != null)
            {
                _eventBannerObj.SetActive(showBanner);
                if (showBanner)
                {
                    if (_eventBannerText != null)
                        _eventBannerText.text = evt.ActiveEventBannerText;
                    if (_eventProgressFill != null)
                        _eventProgressFill.fillAmount = evt.ActiveEventProgress;
                    if (_eventBannerBorder != null)
                        _eventBannerBorder.color = _eventSlotBuffer.Count >= 2 ? PrimordiaPalette.AnomalocarisGold : _eventSlotBuffer[0].AccentColor;
                }
            }

            if (!playing)
            {
                if (_offscreenIndicatorObj != null && _offscreenIndicatorObj.activeSelf) _offscreenIndicatorObj.SetActive(false);
                if (_offscreenIndicator2Obj != null && _offscreenIndicator2Obj.activeSelf) _offscreenIndicator2Obj.SetActive(false);
                if (_catalyticCompassObj != null && _catalyticCompassObj.activeSelf) _catalyticCompassObj.SetActive(false);
                if (_mutagenicCompassObj != null && _mutagenicCompassObj.activeSelf) _mutagenicCompassObj.SetActive(false);
                if (_duelCompassObj != null && _duelCompassObj.activeSelf) _duelCompassObj.SetActive(false);
                return;
            }

            UpdateEventCompassSlot(_offscreenIndicatorObj, _offscreenBg, _offscreenBorder, _offscreenArrowRt, _offscreenArrowImg, _offscreenDistText,
                _eventSlotBuffer.Count > 0, _eventSlotBuffer.Count > 0 ? _eventSlotBuffer[0] : default, null);

            Vector2? firstPos = _offscreenIndicatorObj != null && _offscreenIndicatorObj.activeSelf
                ? (Vector2)_offscreenIndicatorObj.transform.position
                : (Vector2?)null;
            UpdateEventCompassSlot(_offscreenIndicator2Obj, _offscreen2Bg, _offscreen2Border, _offscreen2ArrowRt, _offscreen2ArrowImg, _offscreen2DistText,
                _eventSlotBuffer.Count > 1, _eventSlotBuffer.Count > 1 ? _eventSlotBuffer[1] : default, firstPos);
        }

        private void ComputeOffscreenSafeRect(out float minX, out float maxX, out float minY, out float maxY, out float uiScale)
        {
            uiScale = _canvas != null ? Mathf.Max(0.5f, _canvas.scaleFactor) : 1f;
            minX = Screen.width * 0.055f;
            maxX = Screen.width * 0.945f;
            minY = Screen.height * 0.20f;
            maxY = Mathf.Min(Screen.height * 0.78f, Screen.height - 108f * uiScale);
            if (maxY < minY + 40f) maxY = minY + 40f;
        }

        private void ClampOffscreenSafeZones(ref Vector2 edgePos, float minX, float maxX, float minY, float maxY)
        {
            float uiScale = _canvas != null ? Mathf.Max(0.5f, _canvas.scaleFactor) : 1f;
            // Exclusión estricta de toda la columna izquierda (ADN/Objetivo arriba-medio y BICHOPEDIA [B]/AUDIO/PAUSA abajo)
            float xMinLeft = edgePos.y > Screen.height * 0.22f
                ? Mathf.Max(350f * uiScale, Screen.width * 0.24f)
                : Mathf.Max(290f * uiScale, Screen.width * 0.18f);
            if (edgePos.x < xMinLeft)
                edgePos.x = Mathf.Clamp(xMinLeft + 24f * uiScale, minX, maxX);

            // Zona de exclusión de banners superiores apilados (combate / toast / evento)
            bool hasTopBanners = (_combatBannerObj != null && _combatBannerObj.activeSelf)
                || (_milestoneToastObj != null && _milestoneToastObj.activeSelf);
            if (hasTopBanners && edgePos.x > Screen.width * 0.24f && edgePos.x < Screen.width * 0.76f)
            {
                float topExclMinY = Screen.height - 265f * uiScale;
                if (edgePos.y > topExclMinY)
                    edgePos.y = Mathf.Clamp(Screen.height - 270f * uiScale, minY, maxY);
            }
            AvoidAbilityClusterCorner(ref edgePos, minX, maxX, minY, maxY);
        }

        private void ResolveOffscreenIndicatorOverlaps()
        {
            _activeOffscreenRts.Clear();
            void TryAdd(GameObject go)
            {
                if (go != null && go.activeSelf)
                {
                    var rt = go.GetComponent<RectTransform>();
                    if (rt != null) _activeOffscreenRts.Add(rt);
                }
            }
            TryAdd(_offscreenIndicatorObj);
            TryAdd(_offscreenIndicator2Obj);
            TryAdd(_catalyticCompassObj);
            TryAdd(_mutagenicCompassObj);
            TryAdd(_duelCompassObj);
            TryAdd(_era3ObjectiveCompassObj);
            if (_activeOffscreenRts.Count < 2) return;

            ComputeOffscreenSafeRect(out float minX, out float maxX, out float minY, out float maxY, out float uiScale);
            float minGapX = 140f * uiScale;
            float minGapY = 48f * uiScale;

            _activeOffscreenRts.Sort((a, b) => b.position.y.CompareTo(a.position.y));
            for (int pass = 0; pass < 3; pass++)
            {
                for (int i = 0; i < _activeOffscreenRts.Count; i++)
                {
                    for (int j = i + 1; j < _activeOffscreenRts.Count; j++)
                    {
                        Vector2 pi = _activeOffscreenRts[i].position;
                        Vector2 pj = _activeOffscreenRts[j].position;
                        if (Mathf.Abs(pi.x - pj.x) < minGapX && Mathf.Abs(pi.y - pj.y) < minGapY)
                        {
                            float needed = minGapY - Mathf.Abs(pi.y - pj.y);
                            if (pj.y - needed >= minY)
                                pj.y -= needed;
                            else if (pi.y + needed <= maxY)
                                pi.y += needed;
                            else
                                pj.y = Mathf.Clamp(pj.y + needed, minY, maxY);
                            ClampOffscreenSafeZones(ref pi, minX, maxX, minY, maxY);
                            ClampOffscreenSafeZones(ref pj, minX, maxX, minY, maxY);
                            _activeOffscreenRts[i].position = new Vector3(pi.x, pi.y, 0f);
                            _activeOffscreenRts[j].position = new Vector3(pj.x, pj.y, 0f);
                        }
                    }
                }
            }
        }

        private void UpdateEventCompassSlot(
            GameObject compassObj,
            Image bgImg,
            Image borderImg,
            RectTransform arrowRt,
            Image arrowImg,
            TextMeshProUGUI distText,
            bool active,
            ActiveEventSlotInfo slot,
            Vector2? avoidScreenPos)
        {
            if (compassObj == null) return;
            if (!active || _cam == null)
            {
                if (compassObj.activeSelf) compassObj.SetActive(false);
                return;
            }

            if (ScaleSpaceManager.Instance != null && ScaleSpaceManager.Instance.ActiveScaleIndex >= 3
                && PlayerOrganismController.Instance != null)
            {
                Vector3 pPos = PlayerOrganismController.Instance.transform.position;
                float distXZ = Vector2.Distance(new Vector2(pPos.x, pPos.z), new Vector2(slot.WorldPos.x, slot.WorldPos.z));
                if (distXZ > Era3OffscreenMaxDistance)
                {
                    if (compassObj.activeSelf) compassObj.SetActive(false);
                    return;
                }
            }

            Vector3 sp = _cam.WorldToScreenPoint(slot.WorldPos);
            if (sp.z < 0f)
            {
                sp.x = Screen.width - sp.x;
                sp.y = Screen.height - sp.y;
            }

            ComputeOffscreenSafeRect(out float minX, out float maxX, out float minY, out float maxY, out float uiScale);

            bool onScreen = sp.z > 0f && sp.x >= minX && sp.x <= maxX && sp.y >= minY && sp.y <= maxY;
            if (onScreen)
            {
                compassObj.SetActive(false);
                return;
            }

            compassObj.SetActive(true);
            Vector2 center = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            Vector2 dir = new Vector2(sp.x, sp.y) - center;
            if (dir.sqrMagnitude < 0.001f) dir = Vector2.up;
            else dir.Normalize();

            float tx = dir.x > 0.0001f ? (maxX - center.x) / dir.x : (dir.x < -0.0001f ? (minX - center.x) / dir.x : float.MaxValue);
            float ty = dir.y > 0.0001f ? (maxY - center.y) / dir.y : (dir.y < -0.0001f ? (minY - center.y) / dir.y : float.MaxValue);
            Vector2 edgePos = center + dir * Mathf.Min(tx, ty);
            edgePos.x = Mathf.Clamp(edgePos.x, minX, maxX);
            edgePos.y = Mathf.Clamp(edgePos.y, minY, maxY);

            if (avoidScreenPos.HasValue && Vector2.Distance(edgePos, avoidScreenPos.Value) < 74f * uiScale)
            {
                float shift = edgePos.y < Screen.height * 0.5f ? 76f * uiScale : -76f * uiScale;
                edgePos.y = Mathf.Clamp(edgePos.y + shift, minY, maxY);
            }
            ClampOffscreenSafeZones(ref edgePos, minX, maxX, minY, maxY);

            var indRt = compassObj.GetComponent<RectTransform>();
            indRt.position = new Vector3(edgePos.x, edgePos.y, 0f);
            indRt.localScale = Vector3.one * (1.0f + 0.08f * Mathf.Sin(Time.unscaledTime * 6.5f));

            Color pulseCol = Color.Lerp(slot.AccentColor, Color.white, 0.22f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5.2f)));
            if (borderImg != null) borderImg.color = pulseCol;
            if (bgImg != null) bgImg.color = new Color(0.03f, 0.08f, 0.11f, 0.94f);

            if (arrowRt != null)
            {
                arrowRt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f);
                PositionCompassArrowOutsidePill(arrowRt, dir);
            }
            if (arrowImg != null) arrowImg.color = pulseCol;

            if (distText != null && PlayerOrganismController.Instance != null)
            {
                float dist = Vector3.Distance(PlayerOrganismController.Instance.transform.position, slot.WorldPos);
                distText.text = LocalizationManager.Format("event.compass_dist", slot.ShortLabel, dist);
                distText.color = Color.white;
            }
        }

        private static void PositionCompassArrowOutsidePill(RectTransform arrowRt, Vector2 dir, float pillW = 188f, float pillH = 48f, float gapPx = 18f)
        {
            float halfW = pillW * 0.5f + gapPx;
            float halfH = pillH * 0.5f + gapPx;
            float ax = Mathf.Abs(dir.x) > 0.001f ? halfW / Mathf.Abs(dir.x) : 9999f;
            float ay = Mathf.Abs(dir.y) > 0.001f ? halfH / Mathf.Abs(dir.y) : 9999f;
            arrowRt.anchoredPosition = dir * Mathf.Min(ax, ay);
        }

        private void OnEcosystemEventStarted(EcosystemEventType evtType)
        {
            _edgePulseTimer = 1.8f;
            _edgePulseColor = evtType switch
            {
                EcosystemEventType.NutrientCyst => PrimordiaPalette.Hex("#FFD166"),
                EcosystemEventType.DetritusFall => PrimordiaPalette.Hex("#F59E0B"),
                _ => PrimordiaPalette.UiAccentCyan
            };
        }

        private void OnDualEventStarted()
        {
            _edgePulseTimer = 1.8f;
            _edgePulseColor = PrimordiaPalette.AnomalocarisGold;
        }

        private void OnCatalyticEnzymePickedUp(int mult, Vector3 worldPos)
        {
            int scale = ScaleSpaceManager.Instance != null ? ScaleSpaceManager.Instance.ActiveScaleIndex : 1;
            SpawnTextPopup(LocalizationManager.Format(scale >= 3 ? "event.catalytic_e3.popup" : "event.catalytic_popup", mult), worldPos + Vector3.up * 1.4f, PrimordiaPalette.Hex("#34F5B2"), 1.65f, 22f);
        }

        private void UpdateCatalyticEnzymeUI()
        {
            EconomyManager eco = EconomyManager.Instance;
            int scale = ScaleSpaceManager.Instance != null ? ScaleSpaceManager.Instance.ActiveScaleIndex : 1;
            if (_catalyticBannerObj != null)
            {
                bool active = eco != null && eco.IsCatalyticEnzymeActive;
                if (_catalyticBannerObj.activeSelf != active)
                    _catalyticBannerObj.SetActive(active);
                if (active)
                {
                    int sec = Mathf.CeilToInt(eco.CatalyticEnzymeRemaining);
                    int mins = sec / 60;
                    int remSec = sec % 60;
                    if (_catalyticBannerText != null)
                        _catalyticBannerText.text = LocalizationManager.Format(scale >= 3 ? "event.catalytic_e3.banner" : "event.catalytic_banner", eco.CatalyticEnzymeMultiplier, mins, remSec);
                    if (_catalyticProgressFill != null)
                        _catalyticProgressFill.fillAmount = Mathf.Clamp01(eco.CatalyticEnzymeRemaining / EconomyManager.CatalyticEnzymeDuration);
                    if (_catalyticBannerBorder != null)
                    {
                        float p = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6.5f);
                        _catalyticBannerBorder.color = Color.Lerp(PrimordiaPalette.Hex("#34F5B2"), PrimordiaPalette.AnomalocarisGold, p);
                    }
                }
            }

            if (_catalyticCompassObj == null) return;
            bool playingNow = PrimordiaGameController.Instance == null || PrimordiaGameController.Instance.Mode == PrimordiaMode.Playing;
            if (!playingNow)
            {
                if (_catalyticCompassObj.activeSelf) _catalyticCompassObj.SetActive(false);
                return;
            }
            EcosystemEventManager evt = EcosystemEventManager.Instance;
            bool hasEnzyme = evt != null && evt.HasActiveCatalyticEnzyme;
            if (!hasEnzyme || _cam == null)
            {
                if (_catalyticCompassObj.activeSelf) _catalyticCompassObj.SetActive(false);
                return;
            }

            Vector3 worldPos = evt.CatalyticEnzymeWorldPos;
            if (scale >= 3 && PlayerOrganismController.Instance != null)
            {
                Vector3 pPos = PlayerOrganismController.Instance.transform.position;
                if (Vector2.Distance(new Vector2(pPos.x, pPos.z), new Vector2(worldPos.x, worldPos.z)) > Era3OffscreenMaxDistance)
                {
                    if (_catalyticCompassObj.activeSelf) _catalyticCompassObj.SetActive(false);
                    return;
                }
            }

            Vector3 sp = _cam.WorldToScreenPoint(worldPos);
            if (sp.z < 0f)
            {
                sp.x = Screen.width - sp.x;
                sp.y = Screen.height - sp.y;
            }

            ComputeOffscreenSafeRect(out float minX, out float maxX, out float minY, out float maxY, out float uiScale);
            bool onScreen = sp.z > 0f && sp.x >= minX && sp.x <= maxX && sp.y >= minY && sp.y <= maxY;
            if (onScreen)
            {
                _catalyticCompassObj.SetActive(false);
                return;
            }

            _catalyticCompassObj.SetActive(true);
            Vector2 center = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            Vector2 dir = new Vector2(sp.x, sp.y) - center;
            if (dir.sqrMagnitude < 0.001f) dir = Vector2.up;
            else dir.Normalize();

            float tx = dir.x > 0.0001f ? (maxX - center.x) / dir.x : (dir.x < -0.0001f ? (minX - center.x) / dir.x : float.MaxValue);
            float ty = dir.y > 0.0001f ? (maxY - center.y) / dir.y : (dir.y < -0.0001f ? (minY - center.y) / dir.y : float.MaxValue);
            Vector2 edgePos = center + dir * Mathf.Min(tx, ty);
            edgePos.x = Mathf.Clamp(edgePos.x, minX, maxX);
            edgePos.y = Mathf.Clamp(edgePos.y, minY, maxY);

            if (_offscreenIndicatorObj != null && _offscreenIndicatorObj.activeSelf)
            {
                Vector3 op = _offscreenIndicatorObj.transform.position;
                if (Vector2.Distance(edgePos, new Vector2(op.x, op.y)) < 70f * uiScale)
                    edgePos.y = Mathf.Clamp(edgePos.y + 72f * uiScale, minY, maxY);
            }
            ClampOffscreenSafeZones(ref edgePos, minX, maxX, minY, maxY);

            var rt = _catalyticCompassObj.GetComponent<RectTransform>();
            rt.position = new Vector3(edgePos.x, edgePos.y, 0f);
            rt.localScale = Vector3.one * (1.0f + 0.08f * Mathf.Sin(Time.unscaledTime * 6.8f));

            Color pulseCol = Color.Lerp(PrimordiaPalette.Hex("#34F5B2"), PrimordiaPalette.AnomalocarisGold, 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5.6f));
            if (_catalyticCompassBorder != null) _catalyticCompassBorder.color = pulseCol;
            if (_catalyticArrowRt != null)
            {
                _catalyticArrowRt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f);
                PositionCompassArrowOutsidePill(_catalyticArrowRt, dir);
            }
            if (_catalyticArrowImg != null) _catalyticArrowImg.color = pulseCol;
            if (_catalyticDistText != null && PlayerOrganismController.Instance != null)
            {
                float dist = Vector3.Distance(PlayerOrganismController.Instance.transform.position, worldPos);
                _catalyticDistText.text = LocalizationManager.Format(scale >= 3 ? "event.catalytic_e3.compass" : "event.catalytic_compass", dist);
            }
        }

        private void UpdateLeviathanDuelUI()
        {
            PredatorManager pm = PredatorManager.Instance;
            bool active = pm != null && (pm.IsLeviathanDuelActive || pm.IsLeviathanCorpseActive);

            if (_duelBannerObj != null)
            {
                if (_duelBannerObj.activeSelf != active)
                    _duelBannerObj.SetActive(active);
                if (active)
                {
                    if (_duelBannerText != null)
                        _duelBannerText.text = pm.DuelBannerText;
                    if (_duelBannerBorder != null)
                    {
                        float p = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6.2f);
                        _duelBannerBorder.color = pm.IsLeviathanCorpseActive
                            ? Color.Lerp(PrimordiaPalette.AnomalocarisGold, PrimordiaPalette.UiAccentEmerald, p)
                            : Color.Lerp(PrimordiaPalette.PredatorCrimson, PrimordiaPalette.MedusaMagenta, p);
                    }
                }
            }

            if (_duelCompassObj == null) return;
            bool playingNow = PrimordiaGameController.Instance == null || PrimordiaGameController.Instance.Mode == PrimordiaMode.Playing;
            if (!active || !playingNow || _cam == null)
            {
                if (_duelCompassObj.activeSelf) _duelCompassObj.SetActive(false);
                return;
            }

            Vector3 worldPos = pm.DuelCenterWorldPos;
            if (ScaleSpaceManager.Instance != null && ScaleSpaceManager.Instance.ActiveScaleIndex >= 3
                && PlayerOrganismController.Instance != null)
            {
                Vector3 pPos = PlayerOrganismController.Instance.transform.position;
                if (Vector2.Distance(new Vector2(pPos.x, pPos.z), new Vector2(worldPos.x, worldPos.z)) > Era3OffscreenMaxDistance)
                {
                    if (_duelCompassObj.activeSelf) _duelCompassObj.SetActive(false);
                    return;
                }
            }

            Vector3 sp = _cam.WorldToScreenPoint(worldPos);
            if (sp.z < 0f)
            {
                sp.x = Screen.width - sp.x;
                sp.y = Screen.height - sp.y;
            }

            ComputeOffscreenSafeRect(out float minX, out float maxX, out float minY, out float maxY, out float uiScale);
            bool onScreen = sp.z > 0f && sp.x >= minX && sp.x <= maxX && sp.y >= minY && sp.y <= maxY;
            if (onScreen)
            {
                _duelCompassObj.SetActive(false);
                return;
            }

            _duelCompassObj.SetActive(true);
            Vector2 center = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            Vector2 dir = new Vector2(sp.x, sp.y) - center;
            if (dir.sqrMagnitude < 0.001f) dir = Vector2.up;
            else dir.Normalize();

            float tx = dir.x > 0.0001f ? (maxX - center.x) / dir.x : (dir.x < -0.0001f ? (minX - center.x) / dir.x : float.MaxValue);
            float ty = dir.y > 0.0001f ? (maxY - center.y) / dir.y : (dir.y < -0.0001f ? (minY - center.y) / dir.y : float.MaxValue);
            Vector2 edgePos = center + dir * Mathf.Min(tx, ty);
            edgePos.x = Mathf.Clamp(edgePos.x, minX, maxX);
            edgePos.y = Mathf.Clamp(edgePos.y, minY, maxY);

            if (_offscreenIndicatorObj != null && _offscreenIndicatorObj.activeSelf)
            {
                Vector3 op = _offscreenIndicatorObj.transform.position;
                if (Vector2.Distance(edgePos, new Vector2(op.x, op.y)) < 68f * uiScale)
                    edgePos.y = Mathf.Clamp(edgePos.y - 68f * uiScale, minY, maxY);
            }
            ClampOffscreenSafeZones(ref edgePos, minX, maxX, minY, maxY);

            var rt = _duelCompassObj.GetComponent<RectTransform>();
            rt.position = new Vector3(edgePos.x, edgePos.y, 0f);
            rt.localScale = Vector3.one * (1.0f + 0.09f * Mathf.Sin(Time.unscaledTime * 7.0f));

            Color pulseCol = pm.IsLeviathanCorpseActive
                ? PrimordiaPalette.AnomalocarisGold
                : Color.Lerp(PrimordiaPalette.PredatorCrimson, PrimordiaPalette.MedusaMagenta, 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6.0f));
            if (_duelCompassBorder != null) _duelCompassBorder.color = pulseCol;
            if (_duelArrowRt != null)
            {
                _duelArrowRt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f);
                PositionCompassArrowOutsidePill(_duelArrowRt, dir);
            }
            if (_duelArrowImg != null) _duelArrowImg.color = pulseCol;
            if (_duelDistText != null && PlayerOrganismController.Instance != null)
            {
                float dist = Vector3.Distance(PlayerOrganismController.Instance.transform.position, worldPos);
                _duelDistText.text = LocalizationManager.Format(pm.IsLeviathanCorpseActive ? "event.corpse_compass" : "event.duel_compass", dist);
            }
        }

        private void OnMutagenicBannerRequested(string title, string desc, Color col)
        {
            _edgePulseTimer = 1.6f;
            _edgePulseColor = col;
            ShowCelebrationToast(title, desc, col, isMajorMilestone: false);
        }

        private void OnMutagenicFrenzyChanged(bool active)
        {
            if (active)
            {
                _edgePulseTimer = 1.8f;
                _edgePulseColor = PrimordiaPalette.AnomalocarisGold;
                ShowCelebrationToast(
                    LocalizationManager.Get("toast.frenzy_title"),
                    LocalizationManager.Get("toast.frenzy_desc"),
                    PrimordiaPalette.AnomalocarisGold,
                    isMajorMilestone: true);
            }
        }

        private void UpdateMutagenicFrenzyUI()
        {
            if (_frenzyBannerObj == null) return;
            EconomyManager eco = EconomyManager.Instance;
            bool active = eco != null && eco.IsMutagenicFrenzyActive;
            if (_frenzyBannerObj.activeSelf != active)
                _frenzyBannerObj.SetActive(active);
            if (!active) return;

            int sec = Mathf.CeilToInt(eco.MutagenicFrenzyRemaining);
            int mins = sec / 60;
            int remSec = sec % 60;
            if (_frenzyBannerText != null)
            {
                int scale = ScaleSpaceManager.Instance != null ? ScaleSpaceManager.Instance.ActiveScaleIndex : 1;
                _frenzyBannerText.text = LocalizationManager.Format(scale >= 3 ? "event.frenzy_e3.banner" : "event.frenzy_banner", mins, remSec);
            }
            if (_frenzyProgressFill != null)
                _frenzyProgressFill.fillAmount = Mathf.Clamp01(eco.MutagenicFrenzyRemaining / EconomyManager.MutagenicFrenzyDuration);
            if (_frenzyBannerBorder != null)
            {
                float p = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 7.2f);
                _frenzyBannerBorder.color = Color.Lerp(PrimordiaPalette.AnomalocarisGold, PrimordiaPalette.MedusaMagenta, p);
            }
        }

        private void UpdateMutagenicNucleusUI()
        {
            EcosystemEventManager evt = EcosystemEventManager.Instance;
            bool hasNucleus = evt != null && evt.HasActiveMutagenicNucleus;
            bool showMutagenicBanner = hasNucleus && !DiscoverySpotlightManager.HasSeen("Pickup_MutagenicCore");

            if (_mutagenicBannerObj != null)
            {
                if (_mutagenicBannerObj.activeSelf != showMutagenicBanner)
                    _mutagenicBannerObj.SetActive(showMutagenicBanner);
                if (showMutagenicBanner)
                {
                    if (_mutagenicBannerText != null)
                        _mutagenicBannerText.text = evt.MutagenicBannerText;
                    if (_mutagenicBannerBorder != null)
                    {
                        float p = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5.6f);
                        _mutagenicBannerBorder.color = Color.Lerp(PrimordiaPalette.AnomalocarisGold, PrimordiaPalette.MedusaMagenta, p);
                    }
                }
            }

            if (_mutagenicCompassObj == null) return;
            bool playingNow = PrimordiaGameController.Instance == null || PrimordiaGameController.Instance.Mode == PrimordiaMode.Playing;
            if (!hasNucleus || !playingNow || _cam == null)
            {
                if (_mutagenicCompassObj.activeSelf) _mutagenicCompassObj.SetActive(false);
                return;
            }

            Vector3 worldPos = evt.MutagenicNucleusWorldPos;
            if (ScaleSpaceManager.Instance != null && ScaleSpaceManager.Instance.ActiveScaleIndex >= 3
                && PlayerOrganismController.Instance != null)
            {
                Vector3 pPos = PlayerOrganismController.Instance.transform.position;
                if (Vector2.Distance(new Vector2(pPos.x, pPos.z), new Vector2(worldPos.x, worldPos.z)) > Era3OffscreenMaxDistance)
                {
                    if (_mutagenicCompassObj.activeSelf) _mutagenicCompassObj.SetActive(false);
                    return;
                }
            }

            Vector3 sp = _cam.WorldToScreenPoint(worldPos);
            if (sp.z < 0f)
            {
                sp.x = Screen.width - sp.x;
                sp.y = Screen.height - sp.y;
            }

            ComputeOffscreenSafeRect(out float minX, out float maxX, out float minY, out float maxY, out float uiScale);
            bool onScreen = sp.z > 0f && sp.x >= minX && sp.x <= maxX && sp.y >= minY && sp.y <= maxY;
            if (onScreen)
            {
                _mutagenicCompassObj.SetActive(false);
                return;
            }

            _mutagenicCompassObj.SetActive(true);
            Vector2 center = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            Vector2 dir = new Vector2(sp.x, sp.y) - center;
            if (dir.sqrMagnitude < 0.001f) dir = Vector2.up;
            else dir.Normalize();

            float tx = dir.x > 0.0001f ? (maxX - center.x) / dir.x : (dir.x < -0.0001f ? (minX - center.x) / dir.x : float.MaxValue);
            float ty = dir.y > 0.0001f ? (maxY - center.y) / dir.y : (dir.y < -0.0001f ? (minY - center.y) / dir.y : float.MaxValue);
            Vector2 edgePos = center + dir * Mathf.Min(tx, ty);
            edgePos.x = Mathf.Clamp(edgePos.x, minX, maxX);
            edgePos.y = Mathf.Clamp(edgePos.y, minY, maxY);

            if (_offscreenIndicatorObj != null && _offscreenIndicatorObj.activeSelf)
            {
                Vector3 otherPos = _offscreenIndicatorObj.transform.position;
                if (Vector2.Distance(edgePos, new Vector2(otherPos.x, otherPos.y)) < 68f * uiScale)
                    edgePos.y = Mathf.Clamp(edgePos.y + 66f * uiScale, minY, maxY);
            }
            ClampOffscreenSafeZones(ref edgePos, minX, maxX, minY, maxY);

            var rt = _mutagenicCompassObj.GetComponent<RectTransform>();
            rt.position = new Vector3(edgePos.x, edgePos.y, 0f);
            rt.localScale = Vector3.one * (1.0f + 0.09f * Mathf.Sin(Time.unscaledTime * 7.2f));

            Color pulseCol = Color.Lerp(PrimordiaPalette.AnomalocarisGold, PrimordiaPalette.MedusaMagenta, 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6.0f));
            if (_mutagenicCompassBorder != null) _mutagenicCompassBorder.color = pulseCol;
            if (_mutagenicArrowRt != null)
            {
                _mutagenicArrowRt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f);
                PositionCompassArrowOutsidePill(_mutagenicArrowRt, dir);
            }
            if (_mutagenicArrowImg != null) _mutagenicArrowImg.color = pulseCol;
            if (_mutagenicDistText != null && PlayerOrganismController.Instance != null)
            {
                int scale = ScaleSpaceManager.Instance != null ? ScaleSpaceManager.Instance.ActiveScaleIndex : 1;
                float dist = Vector3.Distance(PlayerOrganismController.Instance.transform.position, worldPos);
                _mutagenicDistText.text = LocalizationManager.Format(scale >= 3 ? "event.mutagenic_e3.compass" : "event.mutagenic_compass", dist);
            }
        }

        private void BuildEra3OrganicCompass(Transform parent)
        {
            _era3CompassObj = new GameObject("Era3OrganicCompass", typeof(RectTransform));
            _era3CompassObj.transform.SetParent(parent, false);
            var rootRt = _era3CompassObj.GetComponent<RectTransform>();
            rootRt.anchorMin = new Vector2(0.5f, 1f);
            rootRt.anchorMax = new Vector2(0.5f, 1f);
            rootRt.pivot = new Vector2(0.5f, 1f);
            rootRt.anchoredPosition = new Vector2(0f, -10f);
            rootRt.sizeDelta = new Vector2(420f, 52f);

            var bandImg = CreateRectImage("CompassBand", _era3CompassObj.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(410f, 32f),
                new Color(0.012f, 0.036f, 0.062f, 0.84f), _solidSprite);
            bandImg.rectTransform.pivot = new Vector2(0.5f, 1f);
            bandImg.raycastTarget = false;

            var topLine = CreateRectImage("TopLine", bandImg.transform,
                new Vector2(0f, 1f), new Vector2(1f, 1f), Vector2.zero, new Vector2(0f, 1.5f),
                new Color(0.32f, 0.90f, 0.96f, 0.60f), _solidSprite);
            topLine.rectTransform.pivot = new Vector2(0.5f, 1f);
            topLine.raycastTarget = false;
            var botLine = CreateRectImage("BotLine", bandImg.transform,
                new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 1.5f),
                new Color(0.32f, 0.90f, 0.96f, 0.42f), _solidSprite);
            botLine.rectTransform.pivot = new Vector2(0.5f, 0f);
            botLine.raycastTarget = false;

            string[] cardKeys = { "compass.n", "compass.e", "compass.s", "compass.w" };
            for (int i = 0; i < 4; i++)
            {
                int idx = i;
                var txt = BindLoc(CreateText($"Card_{i}", bandImg.transform, string.Empty,
                    12.5f, FontStyles.Bold, new Color(0.84f, 0.95f, 1.00f, 0.88f),
                    Vector2.zero, new Vector2(24f, 20f), TextAlignmentOptions.Center,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f)),
                    () => LocalizationManager.Get(cardKeys[idx]));
                txt.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                txt.raycastTarget = false;
                _compassCardinals[i] = txt;
            }

            // Marcador 1: Nodo Madre apagado más cercano (diamante cian)
            var nodeHost = new GameObject("CompassNodeMarker", typeof(RectTransform));
            nodeHost.transform.SetParent(bandImg.transform, false);
            _compassNodeMarkerRt = nodeHost.GetComponent<RectTransform>();
            _compassNodeMarkerRt.anchorMin = new Vector2(0.5f, 0.5f);
            _compassNodeMarkerRt.anchorMax = new Vector2(0.5f, 0.5f);
            _compassNodeMarkerRt.pivot = new Vector2(0.5f, 0.5f);
            _compassNodeMarkerRt.sizeDelta = new Vector2(46f, 28f);
            var nIcon = CreateRectImage("NodeIcon", nodeHost.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 5f), new Vector2(10f, 10f),
                new Color(0.16f, 0.94f, 1.00f, 1f), _solidSprite);
            nIcon.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            nIcon.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            nIcon.raycastTarget = false;
            _compassNodeDistText = CreateText("NodeDist", nodeHost.transform, string.Empty,
                10.5f, FontStyles.Bold, new Color(0.76f, 0.98f, 1.00f, 1f),
                new Vector2(0f, -8f), new Vector2(52f, 14f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            _compassNodeDistText.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            _compassNodeDistText.raycastTarget = false;

            // Marcador 2: Ruina Radiactiva más cercana (triángulo verde ácido)
            var ruinHost = new GameObject("CompassRuinMarker", typeof(RectTransform));
            ruinHost.transform.SetParent(bandImg.transform, false);
            _compassRuinMarkerRt = ruinHost.GetComponent<RectTransform>();
            _compassRuinMarkerRt.anchorMin = new Vector2(0.5f, 0.5f);
            _compassRuinMarkerRt.anchorMax = new Vector2(0.5f, 0.5f);
            _compassRuinMarkerRt.pivot = new Vector2(0.5f, 0.5f);
            _compassRuinMarkerRt.sizeDelta = new Vector2(46f, 28f);
            var rIcon = CreateRectImage("RuinIcon", ruinHost.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 5f), new Vector2(12f, 12f),
                new Color(0.46f, 1.00f, 0.24f, 1f), _arrowSprite != null ? _arrowSprite : _solidSprite);
            rIcon.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            rIcon.raycastTarget = false;
            _compassRuinDistText = CreateText("RuinDist", ruinHost.transform, string.Empty,
                10.5f, FontStyles.Bold, new Color(0.78f, 1.00f, 0.58f, 1f),
                new Vector2(0f, -8f), new Vector2(52f, 14f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            _compassRuinDistText.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            _compassRuinDistText.raycastTarget = false;

            // Marcador 3: Coloso o Evento cercano (< 110m, disco ámbar/rojo)
            var threatHost = new GameObject("CompassThreatMarker", typeof(RectTransform));
            threatHost.transform.SetParent(bandImg.transform, false);
            _compassThreatMarkerRt = threatHost.GetComponent<RectTransform>();
            _compassThreatMarkerRt.anchorMin = new Vector2(0.5f, 0.5f);
            _compassThreatMarkerRt.anchorMax = new Vector2(0.5f, 0.5f);
            _compassThreatMarkerRt.pivot = new Vector2(0.5f, 0.5f);
            _compassThreatMarkerRt.sizeDelta = new Vector2(46f, 28f);
            _compassThreatIconImg = CreateRectImage("ThreatIcon", threatHost.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 5f), new Vector2(11f, 11f),
                new Color(0.98f, 0.64f, 0.14f, 1f), _circleDiscSprite != null ? _circleDiscSprite : _solidSprite);
            _compassThreatIconImg.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            _compassThreatIconImg.raycastTarget = false;
            _compassThreatDistText = CreateText("ThreatDist", threatHost.transform, string.Empty,
                10.5f, FontStyles.Bold, new Color(1.00f, 0.84f, 0.46f, 1f),
                new Vector2(0f, -8f), new Vector2(52f, 14f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            _compassThreatDistText.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            _compassThreatDistText.raycastTarget = false;

            _era3SectorLabelText = CreateText("Era3SectorLabel", _era3CompassObj.transform, string.Empty,
                12.5f, FontStyles.Bold, new Color(0.84f, 0.95f, 0.98f, 0.98f),
                new Vector2(0f, -35f), new Vector2(390f, 18f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f));
            _era3SectorLabelText.rectTransform.pivot = new Vector2(0.5f, 1f);
            ConfigureFitText(_era3SectorLabelText, 9.5f, 12.5f, wrap: false);

            _era3CompassObj.SetActive(false);
        }

        private void UpdateEra3OrganicCompass()
        {
            if (_era3CompassObj == null) return;
            bool show = ScaleSpaceManager.Instance != null && ScaleSpaceManager.Instance.ActiveScaleIndex >= 3
                && Scale3ChunkManager.Instance != null
                && PrimordiaGameController.Instance != null && PrimordiaGameController.Instance.Mode == PrimordiaMode.Playing;
            if (_era3CompassObj.activeSelf != show)
                _era3CompassObj.SetActive(show);
            if (!show) return;

            PlayerOrganismController pl = PlayerOrganismController.Instance;
            if (pl == null) return;
            Vector3 pPos = pl.transform.position;
            float camYaw = _cam != null ? _cam.transform.eulerAngles.y : (Camera.main != null ? Camera.main.transform.eulerAngles.y : 0f);
            const float halfBar = 180f;
            const float fovSpanDeg = 115f;

            for (int i = 0; i < 4; i++)
            {
                if (_compassCardinals[i] == null) continue;
                float delta = Mathf.DeltaAngle(camYaw, i * 90f);
                bool vis = Mathf.Abs(delta) <= fovSpanDeg * 0.65f;
                _compassCardinals[i].gameObject.SetActive(vis);
                if (vis)
                    _compassCardinals[i].rectTransform.anchoredPosition = new Vector2(Mathf.Clamp((delta / fovSpanDeg) * 2f, -1f, 1f) * halfBar, 0f);
            }

            void PlaceMarker(RectTransform rt, TextMeshProUGUI distTxt, bool visible, Vector3 targetPos, float distMeters)
            {
                if (rt == null) return;
                rt.gameObject.SetActive(visible);
                if (!visible) return;
                float bearing = Mathf.Atan2(targetPos.x - pPos.x, targetPos.z - pPos.z) * Mathf.Rad2Deg;
                float delta = Mathf.DeltaAngle(camYaw, bearing);
                float nx = Mathf.Clamp(delta / (fovSpanDeg * 0.6f), -1f, 1f);
                rt.anchoredPosition = new Vector2(nx * halfBar, 0f);
                if (distTxt != null)
                    distTxt.text = $"{Mathf.RoundToInt(distMeters)}m";
            }

            Scale3ChunkManager cm = Scale3ChunkManager.Instance;
            EvolutionBranch e3Path = PlayerOrganismController.ResolveEra3Pathway(EconomyManager.Instance);
            Vector3 nodePos = Vector3.zero;
            float nodeDist = 0f;
            bool hasNode = e3Path == EvolutionBranch.Symbiotic
                && cm.TryGetNearestUnpurifiedMotherNode(pPos, out nodePos, out nodeDist);
            PlaceMarker(_compassNodeMarkerRt, _compassNodeDistText, hasNode, nodePos, nodeDist);

            Vector3 ruinPos = Vector3.zero;
            float ruinDist = 0f;
            bool hasRuin = e3Path == EvolutionBranch.TechRadioactive
                && cm.TryGetNearestUnassimilatedRuin(pPos, out ruinPos, out ruinDist, out _);
            PlaceMarker(_compassRuinMarkerRt, _compassRuinDistText, hasRuin, ruinPos, ruinDist);

            bool hasThreat = false;
            Vector3 threatPos = Vector3.zero;
            float threatDist = 110f;
            bool isEvent = false;
            _compassLevBuffer.Clear();
            PredatorManager.Instance?.GetActiveLeviathanPositions(_compassLevBuffer);
            for (int l = 0; l < _compassLevBuffer.Count; l++)
            {
                float d = Vector2.Distance(new Vector2(pPos.x, pPos.z), new Vector2(_compassLevBuffer[l].x, _compassLevBuffer[l].z));
                if (d < threatDist) { threatDist = d; threatPos = _compassLevBuffer[l]; hasThreat = true; isEvent = false; }
            }
            EcosystemEventManager eem = EcosystemEventManager.Instance;
            if (eem != null && eem.HasActiveEvent)
            {
                float d = Vector2.Distance(new Vector2(pPos.x, pPos.z), new Vector2(eem.ActiveEventWorldPos.x, eem.ActiveEventWorldPos.z));
                if (d < threatDist) { threatDist = d; threatPos = eem.ActiveEventWorldPos; hasThreat = true; isEvent = true; }
            }
            if (_compassThreatIconImg != null)
                _compassThreatIconImg.color = isEvent ? new Color(0.98f, 0.78f, 0.16f, 1f) : new Color(0.94f, 0.28f, 0.22f, 1f);
            PlaceMarker(_compassThreatMarkerRt, _compassThreatDistText, hasThreat, threatPos, threatDist);

            if (_era3SectorLabelText != null)
            {
                Era3SectorType sec = cm.GetSectorTypeAt(pPos);
                _era3SectorLabelText.text = LocalizationManager.Get(Scale3ChunkManager.GetSectorLocalizationKey(sec));
                _era3SectorLabelText.color = sec switch
                {
                    Era3SectorType.PostHumanRuins => new Color(0.56f, 1.00f, 0.28f, 0.96f),
                    Era3SectorType.MotherNodeSanctuary => new Color(0.28f, 0.92f, 1.00f, 0.96f),
                    Era3SectorType.PredatorNest => new Color(0.96f, 0.42f, 0.28f, 0.96f),
                    Era3SectorType.StarterClearing => new Color(0.76f, 0.96f, 0.84f, 0.92f),
                    _ => new Color(0.74f, 0.88f, 0.82f, 0.88f)
                };
            }
        }

        private void LayoutTopBanners()
        {
            bool nonCriticalSlotUsed = false;
            float y = (_era3CompassObj != null && _era3CompassObj.activeSelf) ? -88f : -18f;
            if (_timelineBarObj != null && _timelineBarObj.activeSelf && _timelineBarRt != null)
            {
                float tlBottom = _timelineBarRt.anchoredPosition.y - Mathf.Max(_timelineBarRt.sizeDelta.y, _timelineBarRt.rect.height) - 14f;
                y = Mathf.Min(y, tlBottom);
            }
            y = PositionTopBanner(_lethalBannerObj, y);
            y = PositionTopBanner(_combatBannerObj, y);
            y = PositionTopBanner(_frenzyBannerObj, y);
            y = PositionTopBanner(_duelBannerObj, y);
            y = PositionNonCriticalTopBanner(_catalyticBannerObj, y, ref nonCriticalSlotUsed);
            y = PositionNonCriticalTopBanner(_mutagenicBannerObj, y, ref nonCriticalSlotUsed);
            y = PositionNonCriticalTopBanner(_eventBannerObj, y, ref nonCriticalSlotUsed);
            if (_currentToastIsMajor)
                y = PositionTopBanner(_milestoneToastObj, y);
            else
                y = PositionNonCriticalTopBanner(_milestoneToastObj, y, ref nonCriticalSlotUsed);
            if (_transitionBannerText != null && _transitionBannerText.gameObject.activeSelf)
                PositionTopBanner(_transitionBannerText.gameObject, y);
        }

        private static float PositionNonCriticalTopBanner(GameObject go, float curY, ref bool nonCriticalSlotUsed)
        {
            if (go == null || !go.activeSelf) return curY;
            if (nonCriticalSlotUsed)
            {
                go.SetActive(false);
                return curY;
            }
            nonCriticalSlotUsed = true;
            return PositionTopBanner(go, curY);
        }

        private static float PositionTopBanner(GameObject go, float curY)
        {
            if (go == null || !go.activeSelf) return curY;
            var rt = go.GetComponent<RectTransform>();
            if (rt == null) return curY;
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, curY);
            float h = Mathf.Max(rt.sizeDelta.y, rt.rect.height);
            return curY - h - 14f;
        }

        private void UpdateEdgePulseFlash()
        {
            if (_edgePulseStrips.Count == 0) return;
            if (_edgePulseTimer > 0f)
            {
                _edgePulseTimer = Mathf.Max(0f, _edgePulseTimer - Time.unscaledDeltaTime);
                float u = _edgePulseTimer / 1.8f;
                float a = Mathf.Abs(Mathf.Sin(u * Mathf.PI * 3f)) * u * 0.65f;
                Color c = new Color(_edgePulseColor.r, _edgePulseColor.g, _edgePulseColor.b, a);
                for (int i = 0; i < _edgePulseStrips.Count; i++)
                {
                    if (_edgePulseStrips[i] != null)
                    {
                        if (!_edgePulseStrips[i].gameObject.activeSelf)
                            _edgePulseStrips[i].gameObject.SetActive(true);
                        _edgePulseStrips[i].color = c;
                    }
                }
            }
            else
            {
                for (int i = 0; i < _edgePulseStrips.Count; i++)
                {
                    if (_edgePulseStrips[i] != null && _edgePulseStrips[i].gameObject.activeSelf)
                        _edgePulseStrips[i].gameObject.SetActive(false);
                }
            }
        }

        private void OnRadiationIncompatibleAttempted()
        {
            ShowCombatBanner(LocalizationManager.Get("toast.radiation_incompatible"), PrimordiaPalette.Hex("#D9534F"));
        }

        private void OnAffinityGained(EvolutionBranch branch, int delta, string reason)
        {
            string badge = GetPathCompactBadge(branch);
            string msg = LocalizationManager.Format("toast.affinity.banner", delta, badge, reason);
            ShowCombatBanner(msg, EconomyManager.GetBranchAccentColor(branch));
        }

        private void OnBranchMastered(UpgradeBranchId id, string branchDisplayName)
        {
            PrimordiaAudio.Instance?.PlayBranchMasteredFanfare();
            _edgePulseTimer = 1.9f;
            _edgePulseColor = EconomyManager.GetBranchAccentColor(UpgradeBranchDefinition.GetEvolutionPathway(id));
            // Banner fusionado con OnAffinityGained para evitar doble banner al subir una habilidad a 5/5
        }

        private void OnTaxonomicFormUnlocked(int scaleIndex, int stageIndex, string speciesName, string scientificFact)
        {
            if (stageIndex >= 1 && EvolutionShowcaseController.Instance != null)
                return;

            if (stageIndex >= 3)
            {
                PrimordiaAudio.Instance?.PlayApexPredatorFanfare();
                _edgePulseTimer = 2.25f;
                _edgePulseColor = PrimordiaPalette.PredatorCrimson;
                ShowCelebrationToast(
                    LocalizationManager.Get("toast.apex_title"),
                    LocalizationManager.Get("toast.apex_desc"),
                    PrimordiaPalette.PredatorCrimson,
                    isMajorMilestone: true);
            }

            ShowCelebrationToast(
                LocalizationManager.Format("toast.species_title", speciesName.ToUpperInvariant()),
                scientificFact,
                stageIndex >= 3 ? PrimordiaPalette.Hex("#FFD166") : PrimordiaPalette.UiAccentCyan,
                isMajorMilestone: true);
        }

        private void OnMilestoneUnlocked(int milestoneIdx, string title, string pillDesc)
        {
            PrimordiaAudio.Instance?.PlayMilestoneFanfare();
            ShowCelebrationToast(
                LocalizationManager.Format("toast.milestone_title", title),
                pillDesc,
                milestoneIdx >= 4 ? PrimordiaPalette.Hex("#FFD166") : PrimordiaPalette.UiAccentEmerald,
                isMajorMilestone: false);
        }

        private bool HasActiveNonCriticalTopBanner()
        {
            return (_catalyticBannerObj != null && _catalyticBannerObj.activeSelf)
                || (_mutagenicBannerObj != null && _mutagenicBannerObj.activeSelf)
                || (_eventBannerObj != null && _eventBannerObj.activeSelf)
                || (_milestoneToastObj != null && _milestoneToastObj.activeSelf && !_currentToastIsMajor);
        }

        private void ShowCelebrationToast(string title, string desc, Color borderCol, bool isMajorMilestone = false)
        {
            if (_milestoneToastObj == null) return;
            if (!isMajorMilestone)
            {
                if (TutorialDirector.Instance != null && TutorialDirector.Instance.IsTutorialActive)
                    return;
                if (DiscoverySpotlightManager.Instance != null && DiscoverySpotlightManager.Instance.IsActive)
                    return;
                if (_nonCriticalBannerCooldown > 0f || _milestoneToastObj.activeSelf || HasActiveNonCriticalTopBanner()
                    || (_combatBannerObj != null && _combatBannerObj.activeSelf))
                    return;
                _nonCriticalBannerCooldown = NonCriticalBannerCooldownSeconds;
                PresentToastImmediate(title, desc, borderCol, isMajor: false);
                return;
            }

            if (_milestoneToastObj.activeSelf && _currentToastIsMajor)
            {
                foreach (var q in _toastQueue)
                    if (q.title == title) return;
                if (_milestoneToastTitle != null && _milestoneToastTitle.text == title && _milestoneToastTimer > 2.0f)
                    return;
                if (_toastQueue.Count < 5)
                    _toastQueue.Enqueue(new QueuedToast { title = title, desc = desc, accent = borderCol });
                return;
            }
            PresentToastImmediate(title, desc, borderCol, isMajor: true);
        }

        private void PresentToastImmediate(string title, string desc, Color borderCol, bool isMajor)
        {
            _currentToastIsMajor = isMajor;
            _milestoneToastTimer = isMajor ? 4.6f : 4.2f;
            _milestoneToastObj.SetActive(true);
            if (_milestoneToastGroup != null) _milestoneToastGroup.alpha = 1f;
            if (_milestoneToastTitle != null)
            {
                _milestoneToastTitle.text = title;
                _milestoneToastTitle.color = borderCol;
            }
            if (_milestoneToastDesc != null)
                _milestoneToastDesc.text = desc;
            if (_milestoneToastBorder != null)
                _milestoneToastBorder.color = borderCol;
            LayoutTopBanners();
        }

        private void UpdateMilestoneToast()
        {
            if (_milestoneToastObj == null || !_milestoneToastObj.activeSelf)
            {
                if (_toastQueue.Count > 0 && _milestoneToastObj != null)
                {
                    QueuedToast next = _toastQueue.Dequeue();
                    PresentToastImmediate(next.title, next.desc, next.accent, isMajor: true);
                }
                return;
            }

            float speed = _toastQueue.Count > 0 ? 1.65f : 1.0f;
            _milestoneToastTimer -= Time.unscaledDeltaTime * speed;
            if (_milestoneToastTimer <= 0f)
            {
                if (_toastQueue.Count > 0)
                {
                    QueuedToast next = _toastQueue.Dequeue();
                    PresentToastImmediate(next.title, next.desc, next.accent, isMajor: true);
                }
                else
                {
                    if (!_currentToastIsMajor)
                        _nonCriticalBannerCooldown = NonCriticalBannerCooldownSeconds;
                    _currentToastIsMajor = false;
                    _milestoneToastObj.SetActive(false);
                }
                return;
            }
            if (_milestoneToastGroup != null)
            {
                float fadeOut = Mathf.Clamp01(_milestoneToastTimer / 0.85f);
                _milestoneToastGroup.alpha = fadeOut;
            }
        }

        private int PickFreePopupLane(int preferredLane)
        {
            int count = PopupLaneOffsets.Length;
            int start = ((preferredLane % count) + count) % count;
            for (int step = 0; step < count; step++)
            {
                int cand = (start + step) % count;
                bool occupied = false;
                for (int i = 0; i < _popups.Count; i++)
                {
                    FloatingPopup fp = _popups[i];
                    if (fp.active && fp.laneIndex == cand && fp.age < 0.52f)
                    {
                        occupied = true;
                        break;
                    }
                }
                if (!occupied)
                    return cand;
            }
            return start;
        }

        private static string FormatCleanPopupAmount(double val)
        {
            return val < 1000.0 ? System.Math.Round(val).ToString("0") : NumberFormatter.Format(val);
        }

        private void SpawnFloatingPopup(double amount, Vector3 worldPos, int tier)
            => SpawnFloatingPopupInternal(amount, worldPos, tier, isDoubleBrood: false);

        private void SpawnBroodlingFloatingPopup(double amount, Vector3 worldPos, int tier)
            => SpawnFloatingPopupInternal(amount, worldPos, tier, isDoubleBrood: true);

        private void SpawnFloatingPopupInternal(double amount, Vector3 worldPos, int tier, bool isDoubleBrood)
        {
            if (ScaleSpaceManager.Instance != null && ScaleSpaceManager.Instance.IsTransitioning) return;
            if (_popupLayer == null || _cam == null) return;
            if (amount <= 0.0) return;

            int bufIdx = Mathf.Clamp(tier, 0, _smallPopupBuffer.Length - 1);
            double displayAmount = amount;
            if (amount < 1.0)
            {
                _smallPopupBuffer[bufIdx] += amount;
                if (_smallPopupBuffer[bufIdx] >= 1.0)
                {
                    displayAmount = System.Math.Floor(_smallPopupBuffer[bufIdx]);
                    _smallPopupBuffer[bufIdx] -= displayAmount;
                }
                else
                {
                    // Garantizar feedback visible en recolecciones/entregas unitarias pequenas sin mostrar decimales
                    displayAmount = 1.0;
                    _smallPopupBuffer[bufIdx] = 0.0;
                }
            }
            else if (_smallPopupBuffer[bufIdx] > 0.0)
            {
                double total = amount + _smallPopupBuffer[bufIdx];
                displayAmount = System.Math.Floor(total);
                _smallPopupBuffer[bufIdx] = total - displayAmount;
            }
            if (displayAmount < 1.0)
                displayAmount = 1.0;

            bool highFlow = EconomyManager.Instance != null && EconomyManager.Instance.IsHighFlow;
            bool eraThree = ScaleSpaceManager.Instance != null && ScaleSpaceManager.Instance.ActiveScaleIndex >= 3;
            string bioTagKey = eraThree
                ? (tier switch { 3 => "popup.tag.truffle", 2 => "popup.tag.hypha", _ => "popup.tag.spore" })
                : (tier switch { 3 => "popup.tag.plasmid", 2 => "popup.tag.rna", _ => "popup.tag.atp" });
            string bioTag = LocalizationManager.Get(bioTagKey);
            string suffix = isDoubleBrood ? " (\u00D72)" : string.Empty;
            float now = Time.unscaledTime;

            bool shouldFollowPlayer = false;
            Vector3 anchorPos = worldPos + Vector3.up * 0.65f;
            if (eraThree)
            {
                float groundY = Scale3MycorrhizalRig.Instance != null
                    ? 0.70f + TerrainRelief.SampleHeight(worldPos.x, worldPos.z)
                    : worldPos.y;
                anchorPos = new Vector3(worldPos.x, Mathf.Max(worldPos.y, groundY) + 0.95f, worldPos.z);
            }
            if (PlayerOrganismController.Instance != null)
            {
                Vector3 plPos = PlayerOrganismController.Instance.transform.position;
                float dx = worldPos.x - plPos.x;
                float dz = worldPos.z - plPos.z;
                if (isDoubleBrood || (dx * dx + dz * dz) <= 6.5f * 6.5f)
                {
                    shouldFollowPlayer = true;
                    anchorPos = new Vector3(plPos.x, plPos.y + (eraThree ? 1.05f : 0.75f), plPos.z);
                }
            }

            // Agrupar solo micro-rafagas casi simultaneas (0.06s) del mismo tipo sin ocultar entregas
            for (int i = 0; i < _popups.Count; i++)
            {
                FloatingPopup existing = _popups[i];
                if (!existing.active || !existing.isResourcePopup || existing.resourceTier != tier || existing.isDoubleBrood != isDoubleBrood)
                    continue;
                if ((now - existing.lastMergedTime) <= 0.06f && existing.age < existing.duration * 0.45f)
                {
                    existing.accumulatedAmount += displayAmount;
                    existing.lastMergedTime = now;
                    existing.age = Mathf.Min(existing.age, 0.04f);
                    existing.followPlayer |= shouldFollowPlayer;
                    existing.worldOrigin = anchorPos;
                    string mergedNum = "+" + FormatCleanPopupAmount(existing.accumulatedAmount) + " " + bioTag + suffix;
                    existing.text.text = highFlow ? $"{mergedNum}!" : mergedNum;
                    existing.text.rectTransform.localScale = Vector3.one * 1.34f;
                    if (!existing.text.gameObject.activeSelf)
                        existing.text.gameObject.SetActive(true);
                    TotalResourcePopupsShownDebug++;
                    LastResourcePopupDurationDebug = existing.duration;
                    return;
                }
            }

            FloatingPopup p = null;
            float oldestAge = -1f;
            for (int i = 0; i < _popups.Count; i++)
            {
                if (!_popups[i].active)
                {
                    p = _popups[i];
                    break;
                }
                float ageRatio = _popups[i].age / Mathf.Max(0.01f, _popups[i].duration);
                if (ageRatio > oldestAge)
                {
                    oldestAge = ageRatio;
                    p = _popups[i];
                }
            }
            if (p == null) return;

            int lane = PickFreePopupLane(Mathf.Clamp(tier - 1 + (isDoubleBrood ? 3 : 0), 0, PopupLaneOffsets.Length - 1));
            p.active = true;
            p.isResourcePopup = true;
            p.isDoubleBrood = isDoubleBrood;
            p.followPlayer = shouldFollowPlayer;
            p.resourceTier = tier;
            p.accumulatedAmount = displayAmount;
            p.lastMergedTime = now;
            p.laneIndex = lane;
            p.screenOffset = PopupLaneOffsets[lane];
            p.age = 0f;
            p.duration = ResourcePopupDuration;
            p.worldOrigin = anchorPos;

            Color c = tier switch
            {
                3 => PrimordiaPalette.Hex("#FFD166"),
                2 => PrimordiaPalette.Hex("#56FF9F"),
                _ => PrimordiaPalette.Hex("#24FFF0")
            };
            if (isDoubleBrood)
                c = Color.Lerp(c, PrimordiaPalette.Hex("#72FFF5"), 0.30f);
            if (highFlow)
                c = Color.Lerp(c, Color.white, 0.22f);

            p.baseColor = c;
            string num = "+" + FormatCleanPopupAmount(displayAmount) + " " + bioTag + suffix;
            p.text.text = highFlow ? $"{num}!" : num;
            float baseFont = tier >= 3 ? 23f : (tier == 2 ? 19f : 16f);
            p.text.fontSize = highFlow ? baseFont + 3f : (isDoubleBrood ? baseFont + 1.5f : baseFont);
            p.text.color = p.baseColor;
            p.text.rectTransform.localScale = Vector3.one * 1.30f;

            Vector3 initScreen = _cam.WorldToScreenPoint(p.worldOrigin);
            if (initScreen.z > 0.1f)
            {
                float sx = Mathf.Clamp(initScreen.x + p.screenOffset.x, 64f, Screen.width - 64f);
                float sy = Mathf.Clamp(initScreen.y + p.screenOffset.y, 84f, Screen.height - 84f);
                p.text.rectTransform.position = new Vector3(sx, sy, 0f);
            }
            p.text.gameObject.SetActive(true);
            TotalResourcePopupsShownDebug++;
            LastResourcePopupDurationDebug = p.duration;
        }

        private void OnPredatorDiscovered(string title, string fact)
        {
            // El primer encuentro con cada depredador usa DiscoverySpotlight y la insignia +N en Bichopedia.
        }

        private void OnPredatorToast(string text, Color color)
        {
            ShowCombatBanner(text, color);
        }

        public void ShowCombatBanner(string text, Color color)
        {
            if (string.IsNullOrEmpty(text)) return;
            if (_combatBannerObj == null || _combatBannerText == null) return;

            if (_combatBannerObj.activeSelf)
            {
                if (_combatBannerText.text == text && _combatBannerTimer > 1.2f)
                    return;
                foreach (var queued in _combatBannerQueue)
                    if (queued.text == text) return;
                if (_combatBannerQueue.Count < 4)
                    _combatBannerQueue.Enqueue((text, color));
                return;
            }

            PresentCombatBannerImmediate(text, color);
        }

        private void PresentCombatBannerImmediate(string text, Color color)
        {
            _combatBannerTimer = 2.6f;
            _combatBannerText.text = text;
            _combatBannerText.color = color;
            if (_combatBannerBorder != null) _combatBannerBorder.color = color;
            _combatBannerObj.SetActive(true);
            LayoutTopBanners();
        }

        private void UpdateCombatBanner()
        {
            if (_delayedCombatBannerTimer > 0f)
            {
                _delayedCombatBannerTimer -= Time.unscaledDeltaTime;
                if (_delayedCombatBannerTimer <= 0f)
                {
                    _delayedCombatBannerTimer = 0f;
                    string dt = _delayedCombatBannerText;
                    Color dc = _delayedCombatBannerColor;
                    _delayedCombatBannerText = null;
                    if (!string.IsNullOrEmpty(dt))
                        ShowCombatBanner(dt, dc);
                }
            }

            if (_combatBannerObj == null || !_combatBannerObj.activeSelf)
            {
                if (_combatBannerQueue.Count > 0 && _combatBannerObj != null)
                {
                    var next = _combatBannerQueue.Dequeue();
                    PresentCombatBannerImmediate(next.text, next.color);
                }
                return;
            }

            float speed = _combatBannerQueue.Count > 0 ? 1.5f : 1.0f;
            _combatBannerTimer -= Time.unscaledDeltaTime * speed;
            if (_combatBannerTimer <= 0f)
            {
                if (_combatBannerQueue.Count > 0)
                {
                    var next = _combatBannerQueue.Dequeue();
                    PresentCombatBannerImmediate(next.text, next.color);
                }
                else
                {
                    _combatBannerObj.SetActive(false);
                }
            }
        }

        private int _lastSeenScale;

        private void OnVortexLockedAttempted()
        {
            // En Era I el Vortice permanece completamente oculto sin popup ni aviso
        }

        private void SpawnTextPopup(string text, Vector3 worldPos, Color color) => SpawnTextPopup(text, worldPos, color, 2.1f, 20f);

        private void SpawnTextPopup(string text, Vector3 worldPos, Color color, float duration, float fontSize)
        {
            if (ScaleSpaceManager.Instance != null && ScaleSpaceManager.Instance.IsTransitioning) return;
            if (_popupLayer == null || _cam == null || _popups.Count == 0) return;
            if (string.IsNullOrEmpty(text)) return;

            string trimmed = text.Trim();
            if (trimmed.Length >= 2 && (trimmed[0] == '+' || trimmed[0] == '-'))
            {
                string numPart = trimmed.Substring(1).Trim();
                if (double.TryParse(numPart, NumberStyles.Float, CultureInfo.InvariantCulture, out double parsedVal))
                {
                    if (System.Math.Abs(parsedVal) < 1.0)
                        return;
                    if (System.Math.Abs(parsedVal) < 1000.0 && numPart.IndexOf('.') >= 0)
                        text = trimmed[0] + System.Math.Round(parsedVal).ToString("0", CultureInfo.InvariantCulture);
                }
            }
            if (text.IndexOf('.') >= 0 && text.IndexOf("K", System.StringComparison.Ordinal) < 0 && text.IndexOf("M", System.StringComparison.Ordinal) < 0)
            {
                // Defensa extra para numeros decimales embebidos (ej. "+8.7 TRUFA!")
                if (System.Text.RegularExpressions.Regex.IsMatch(text, @"\d+\.\d+"))
                {
                    text = System.Text.RegularExpressions.Regex.Replace(text, @"\d+\.\d+", m =>
                        double.TryParse(m.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double dv)
                            ? System.Math.Round(dv).ToString("0", CultureInfo.InvariantCulture)
                            : m.Value);
                }
            }
            if (text.IndexOf('.') >= 0
                && text.IndexOf(" K", System.StringComparison.Ordinal) < 0
                && text.IndexOf(" M", System.StringComparison.Ordinal) < 0
                && text.IndexOf(" B", System.StringComparison.Ordinal) < 0
                && System.Text.RegularExpressions.Regex.IsMatch(text, @"^[+-]?\d+\.\d+"))
                EmittedDecimalPopupCountDebug++;

            FloatingPopup p = null;
            float oldestAge = -1f;
            for (int i = 0; i < _popups.Count; i++)
            {
                if (!_popups[i].active) { p = _popups[i]; break; }
                float ageRatio = _popups[i].age / Mathf.Max(0.01f, _popups[i].duration);
                if (ageRatio > oldestAge) { oldestAge = ageRatio; p = _popups[i]; }
            }
            if (p == null) return;

            int activeNearby = 0;
            for (int i = 0; i < _popups.Count; i++)
            {
                if (_popups[i].active && _popups[i].age < 0.45f)
                    activeNearby++;
            }

            int lane = PickFreePopupLane(3);
            p.active = true;
            p.isResourcePopup = false;
            p.isDoubleBrood = false;
            p.followPlayer = false;
            p.resourceTier = -1;
            p.accumulatedAmount = 0;
            p.lastMergedTime = Time.unscaledTime;
            p.laneIndex = lane;
            p.screenOffset = PopupLaneOffsets[lane];
            p.age = 0f;
            p.duration = duration;
            p.worldOrigin = worldPos + Vector3.up * (activeNearby * 0.42f);
            p.baseColor = color;
            p.text.text = text;
            p.text.fontSize = fontSize;
            p.text.color = color;
            p.text.rectTransform.localScale = Vector3.one * 1.30f;
            p.text.gameObject.SetActive(true);
        }

        private void UpdateFloatingPopups()
        {
            if (_cam == null) return;
            float dt = Time.unscaledDeltaTime;
            bool eraThree = ScaleSpaceManager.Instance != null && ScaleSpaceManager.Instance.ActiveScaleIndex >= 3;
            bool hasPlayer = PlayerOrganismController.Instance != null;
            Vector3 playerPos = hasPlayer ? PlayerOrganismController.Instance.transform.position : Vector3.zero;

            for (int i = 0; i < _popups.Count; i++)
            {
                FloatingPopup p = _popups[i];
                if (!p.active) continue;

                p.age += dt;
                float u = Mathf.Clamp01(p.age / Mathf.Max(0.01f, p.duration));
                if (u >= 1f)
                {
                    p.active = false;
                    p.followPlayer = false;
                    p.isDoubleBrood = false;
                    p.text.gameObject.SetActive(false);
                    continue;
                }

                if (p.followPlayer && hasPlayer)
                {
                    float yOff = eraThree ? 1.05f : 0.75f;
                    p.worldOrigin = new Vector3(playerPos.x, playerPos.y + yOff, playerPos.z);
                }

                Vector3 screen = _cam.WorldToScreenPoint(p.worldOrigin);
                if (screen.z <= 0.1f)
                {
                    p.text.gameObject.SetActive(false);
                    continue;
                }
                if (!p.text.gameObject.activeSelf)
                    p.text.gameObject.SetActive(true);

                float punch = Mathf.Clamp01(p.age / 0.14f);
                float scale = Mathf.Lerp(1.30f, 1.0f, punch);
                float posX = screen.x + p.screenOffset.x;
                float posY = screen.y + p.screenOffset.y + u * 68f;
                if (p.isResourcePopup)
                {
                    posX = Mathf.Clamp(posX, 64f, Screen.width - 64f);
                    posY = Mathf.Clamp(posY, 84f, Screen.height - 84f);
                }
                p.text.rectTransform.position = new Vector3(posX, posY, 0f);
                p.text.rectTransform.localScale = Vector3.one * scale;
                Color c = p.baseColor;
                if (u <= 0.68f)
                {
                    c.a = 1f;
                }
                else
                {
                    float fadeT = (u - 0.68f) / 0.32f;
                    c.a = 1f - fadeT * fadeT;
                }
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

            // Panel organico translucido redondeado con gradiente sutil sin marco cerrado de 1px
            const int gp = 64;
            var texGlass = new Texture2D(gp, gp, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var gCols = new Color[gp * gp];
            float rad = 11f;
            for (int y = 0; y < gp; y++)
            {
                float ny = y / (float)(gp - 1);
                float gradV = Mathf.Lerp(0.84f, 1.08f, ny);
                for (int x = 0; x < gp; x++)
                {
                    float dx = Mathf.Max(0f, Mathf.Max(rad - x, x - (gp - 1 - rad)));
                    float dy = Mathf.Max(0f, Mathf.Max(rad - y, y - (gp - 1 - rad)));
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float mask = Mathf.Clamp01((rad - dist) * 0.85f + 0.5f);
                    float edgeHighlight = Mathf.Clamp01(1f - Mathf.Abs(rad - dist) * 0.35f) * (ny > 0.72f ? 0.14f : 0.04f);
                    gCols[y * gp + x] = new Color(gradV + edgeHighlight, gradV + edgeHighlight, gradV + edgeHighlight * 1.1f, mask);
                }
            }
            texGlass.SetPixels(gCols);
            texGlass.Apply();
            _glassPanelSprite = Sprite.Create(texGlass, new Rect(0, 0, gp, gp), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(16f, 16f, 16f, 16f));

            var texHoriz = new Texture2D(64, 8, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var hCols = new Color[64 * 8];
            for (int y = 0; y < 8; y++)
            {
                float vy = Mathf.Sin((y / 7f) * Mathf.PI);
                for (int x = 0; x < 64; x++)
                {
                    float hx = Mathf.Sin((x / 63f) * Mathf.PI);
                    hCols[y * 64 + x] = new Color(1f, 1f, 1f, Mathf.Pow(hx, 0.55f) * vy);
                }
            }
            texHoriz.SetPixels(hCols);
            texHoriz.Apply();
            _accentHorizSprite = Sprite.Create(texHoriz, new Rect(0, 0, 64, 8), new Vector2(0.5f, 0.5f));

            var texVert = new Texture2D(8, 64, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var vertCols = new Color[8 * 64];
            for (int y = 0; y < 64; y++)
            {
                float vy = Mathf.Sin((y / 63f) * Mathf.PI);
                for (int x = 0; x < 8; x++)
                {
                    float hx = Mathf.Sin((x / 7f) * Mathf.PI);
                    vertCols[y * 8 + x] = new Color(1f, 1f, 1f, hx * Mathf.Pow(vy, 0.55f));
                }
            }
            texVert.SetPixels(vertCols);
            texVert.Apply();
            _accentVertSprite = Sprite.Create(texVert, new Rect(0, 0, 8, 64), new Vector2(0.5f, 0.5f));

            const int aw = 48;
            var texArrow = new Texture2D(aw, aw, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            var aCols = new Color[aw * aw];
            for (int y = 0; y < aw; y++)
            {
                float ny = y / (float)(aw - 1);
                for (int x = 0; x < aw; x++)
                {
                    float nx = (x / (float)(aw - 1)) * 2f - 1f;
                    float halfW = (1f - ny) * 0.85f;
                    float absX = Mathf.Abs(nx);
                    float bottomCut = 0.22f * (1f - absX * 1.15f);
                    float topEdge = Mathf.Clamp01((halfW - absX) * 26f);
                    float bottomEdge = Mathf.Clamp01((ny - Mathf.Max(0.06f, bottomCut)) * 22f);
                    aCols[y * aw + x] = new Color(1f, 1f, 1f, topEdge * bottomEdge);
                }
            }
            texArrow.SetPixels(aCols);
            texArrow.Apply();
            _arrowSprite = Sprite.Create(texArrow, new Rect(0, 0, aw, aw), new Vector2(0.5f, 0.5f));

            const int os = 64;
            var texOrb = new Texture2D(os, os, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            var oCols = new Color[os * os];
            for (int y = 0; y < os; y++)
            {
                float ny = (y / (float)(os - 1)) * 2f - 1f;
                for (int x = 0; x < os; x++)
                {
                    float nx = (x / (float)(os - 1)) * 2f - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float a = Mathf.Clamp01(1f - r);
                    a = a * a * (3f - 2f * a);
                    oCols[y * os + x] = new Color(1f, 1f, 1f, a);
                }
            }
            texOrb.SetPixels(oCols);
            texOrb.Apply();
            _softOrbSprite = Sprite.Create(texOrb, new Rect(0, 0, os, os), new Vector2(0.5f, 0.5f));

            var texVeil = new Texture2D(os, os, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            var vCols = new Color[os * os];
            for (int y = 0; y < os; y++)
            {
                float ny = y / (float)(os - 1);
                float topFade = Mathf.SmoothStep(0f, 1f, ny / 0.30f);
                for (int x = 0; x < os; x++)
                {
                    float nx = x / (float)(os - 1);
                    float rightFade = Mathf.SmoothStep(1f, 0f, Mathf.Max(0f, (nx - 0.35f) / 0.65f));
                    float a = topFade * rightFade;
                    vCols[y * os + x] = new Color(1f, 1f, 1f, a * a);
                }
            }
            texVeil.SetPixels(vCols);
            texVeil.Apply();
            _softVeilSprite = Sprite.Create(texVeil, new Rect(0, 0, os, os), new Vector2(0.5f, 0.5f));

            var texVig = new Texture2D(os, os, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            var vigCols = new Color[os * os];
            for (int y = 0; y < os; y++)
            {
                float ny = (y / (float)(os - 1)) * 2f - 1f;
                for (int x = 0; x < os; x++)
                {
                    float nx = (x / (float)(os - 1)) * 2f - 1f;
                    float d = Mathf.Sqrt(nx * nx * 0.72f + ny * ny * 0.95f);
                    float a = Mathf.SmoothStep(0.42f, 1.05f, d);
                    vigCols[y * os + x] = new Color(1f, 1f, 1f, a * a);
                }
            }
            texVig.SetPixels(vigCols);
            texVig.Apply();
            _vignetteSprite = Sprite.Create(texVig, new Rect(0, 0, os, os), new Vector2(0.5f, 0.5f));

            CreateAbilityClusterSprites();
        }

        private void ComputeAbilityExclusionBounds(out float exMinX, out float exMaxY)
        {
            float uiScale = _canvas != null ? Mathf.Max(0.5f, _canvas.scaleFactor) : 1f;
            exMinX = Screen.width * 0.70f;
            exMaxY = Screen.height * 0.38f;

            if (_abilityClusterRootObj == null || !_abilityClusterRootObj.activeInHierarchy)
                return;

            float padLeft = 116f * uiScale;
            float padTop = 66f * uiScale;
            for (int i = 0; i < _abilitySlots.Count; i++)
            {
                AbilitySlotUI slot = _abilitySlots[i];
                if (slot == null || slot.rootObj == null || !slot.rootObj.activeInHierarchy || slot.rootRt == null)
                    continue;

                slot.rootRt.GetWorldCorners(_abilityCornerBuf);
                float sMinX = Mathf.Min(_abilityCornerBuf[0].x, _abilityCornerBuf[1].x, _abilityCornerBuf[2].x, _abilityCornerBuf[3].x);
                float sMaxY = Mathf.Max(_abilityCornerBuf[0].y, _abilityCornerBuf[1].y, _abilityCornerBuf[2].y, _abilityCornerBuf[3].y);
                exMinX = Mathf.Min(exMinX, sMinX - padLeft);
                exMaxY = Mathf.Max(exMaxY, sMaxY + padTop);
            }
        }

        private void AvoidAbilityClusterCorner(ref Vector2 edgePos, float minX, float maxX, float minY, float maxY)
        {
            ComputeAbilityExclusionBounds(out float exMinX, out float exMaxY);
            if (edgePos.x <= exMinX || edgePos.y >= exMaxY)
                return;

            float distToTopExit = Mathf.Max(0f, exMaxY + 12f - edgePos.y);
            float distToLeftExit = Mathf.Max(0f, edgePos.x - (exMinX - 12f));

            if (edgePos.x >= maxX - 14f || (edgePos.y > minY + 14f && distToTopExit <= distToLeftExit))
            {
                edgePos.y = Mathf.Clamp(exMaxY + 12f, minY, maxY);
            }
            else
            {
                edgePos.x = Mathf.Clamp(exMinX - 12f, minX, maxX);
            }

            if (edgePos.x > exMinX && edgePos.y < exMaxY)
                edgePos.y = Mathf.Clamp(exMaxY + 12f, minY, maxY);
        }

        private static float SmoothStepEdge(float edge0, float edge1, float x)
        {
            if (Mathf.Approximately(edge0, edge1)) return x < edge0 ? 0f : 1f;
            float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        private void CreateAbilityClusterSprites()
        {
            const int cs = 256;
            var texDisc = new Texture2D(cs, cs, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var dCols = new Color[cs * cs];
            for (int y = 0; y < cs; y++)
            {
                float ny = (y / (float)(cs - 1)) * 2f - 1f;
                float grad = Mathf.Lerp(0.86f, 1.12f, (ny + 1f) * 0.5f);
                for (int x = 0; x < cs; x++)
                {
                    float nx = (x / (float)(cs - 1)) * 2f - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float mask = SmoothStepEdge(0.96f, 0.91f, r);
                    if (r >= 0.96f || mask <= 0.0001f)
                    {
                        dCols[y * cs + x] = new Color(0f, 0f, 0f, 0f);
                        continue;
                    }
                    float rimSheen = Mathf.Exp(-((r - 0.84f) * (r - 0.84f)) / 0.006f) * (ny > 0f ? 0.16f : 0.05f);
                    float lum = grad + rimSheen;
                    dCols[y * cs + x] = new Color(lum, lum, lum * 1.05f, mask);
                }
            }
            texDisc.SetPixels(dCols);
            texDisc.Apply();
            _circleDiscSprite = Sprite.Create(texDisc, new Rect(0, 0, cs, cs), new Vector2(0.5f, 0.5f));

            var texHalo = new Texture2D(cs, cs, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var hCols = new Color[cs * cs];
            for (int y = 0; y < cs; y++)
            {
                float ny = (y / (float)(cs - 1)) * 2f - 1f;
                for (int x = 0; x < cs; x++)
                {
                    float nx = (x / (float)(cs - 1)) * 2f - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    if (r >= 0.97f)
                    {
                        hCols[y * cs + x] = new Color(0f, 0f, 0f, 0f);
                        continue;
                    }
                    float ring = Mathf.Exp(-((r - 0.82f) * (r - 0.82f)) / 0.012f);
                    float outerCut = SmoothStepEdge(0.97f, 0.88f, r);
                    float innerCut = SmoothStepEdge(0.64f, 0.74f, r);
                    hCols[y * cs + x] = new Color(1f, 1f, 1f, ring * outerCut * innerCut * 0.90f);
                }
            }
            texHalo.SetPixels(hCols);
            texHalo.Apply();
            _circleGlowRingSprite = Sprite.Create(texHalo, new Rect(0, 0, cs, cs), new Vector2(0.5f, 0.5f));

            const int ic = 128;
            _iconDashSprite = CreateSdfIconSprite(ic, (nx, ny) =>
            {
                float u = (nx + ny) * 0.7071f;
                float v = (-nx + ny) * 0.7071f;
                float av = Mathf.Abs(v);
                float a1 = av <= 0.34f ? Mathf.Clamp01((0.068f - Mathf.Abs(u - (0.28f - av * 0.92f))) / 0.036f) : 0f;
                float a2 = av <= 0.28f ? Mathf.Clamp01((0.064f - Mathf.Abs(u - (-0.02f - av * 0.92f))) / 0.036f) : 0f;
                return Mathf.Max(a1, a2);
            });

            _iconVortexSprite = CreateSdfIconSprite(ic, (nx, ny) =>
            {
                float r = Mathf.Sqrt(nx * nx + ny * ny);
                float ang = Mathf.Atan2(ny, nx);
                float coreMask = SmoothStepEdge(0.10f, 0.19f, r) * SmoothStepEdge(0.62f, 0.45f, r);
                float wave = Mathf.Cos(3f * (ang - r * 4.4f));
                float arm = Mathf.Clamp01((wave - 0.15f) / 0.34f);
                float innerHalo = Mathf.Clamp01((0.045f - Mathf.Abs(r - 0.13f)) / 0.030f) * 0.75f;
                return Mathf.Max(arm * coreMask, innerHalo);
            });

            _iconVenomSprite = CreateSdfIconSprite(ic, (nx, ny) =>
            {
                // Nube organica con 3 lobulos y gotas acidas ascendentes dentro de r <= 0.60
                float lobeC = Mathf.Clamp01((0.25f - Vector2.Distance(new Vector2(nx, ny), new Vector2(0f, -0.04f))) / 0.06f);
                float lobeL = Mathf.Clamp01((0.19f - Vector2.Distance(new Vector2(nx, ny), new Vector2(-0.21f, -0.11f))) / 0.055f);
                float lobeR = Mathf.Clamp01((0.19f - Vector2.Distance(new Vector2(nx, ny), new Vector2(0.21f, -0.11f))) / 0.055f);
                float baseCut = SmoothStepEdge(-0.34f, -0.20f, ny);
                float cloud = Mathf.Max(lobeC, Mathf.Max(lobeL, lobeR)) * baseCut;

                float d1 = Mathf.Clamp01((0.068f - Vector2.Distance(new Vector2(nx, ny), new Vector2(-0.18f, 0.28f))) / 0.032f);
                float d2 = Mathf.Clamp01((0.075f - Vector2.Distance(new Vector2(nx, ny), new Vector2(0.03f, 0.36f))) / 0.032f);
                float d3 = Mathf.Clamp01((0.060f - Vector2.Distance(new Vector2(nx, ny), new Vector2(0.22f, 0.23f))) / 0.030f);
                return Mathf.Max(cloud, Mathf.Max(d1, Mathf.Max(d2, d3)));
            });

            _iconSpineVolleySprite = CreateSdfIconSprite(ic, (nx, ny) =>
            {
                float r = Mathf.Sqrt(nx * nx + ny * ny);
                float ang = Mathf.Atan2(ny, nx);
                float core = Mathf.Clamp01((0.16f - r) / 0.04f);
                float spokes = Mathf.Abs(Mathf.Cos(ang * 4f));
                float spike = (r >= 0.10f && r <= 0.62f)
                    ? Mathf.Clamp01((spokes - Mathf.Lerp(0.55f, 0.96f, (r - 0.10f) / 0.52f)) / 0.10f)
                    : 0f;
                return Mathf.Max(core, spike);
            });

            _iconElectrolyticSprite = CreateSdfIconSprite(ic, (nx, ny) =>
            {
                float s1 = DistanceToSegment(new Vector2(nx, ny), new Vector2(0.08f, 0.46f), new Vector2(-0.16f, 0.04f));
                float s2 = DistanceToSegment(new Vector2(nx, ny), new Vector2(-0.16f, 0.04f), new Vector2(0.14f, 0.02f));
                float s3 = DistanceToSegment(new Vector2(nx, ny), new Vector2(0.14f, 0.02f), new Vector2(-0.10f, -0.46f));
                float bolt = Mathf.Clamp01((0.062f - Mathf.Min(s1, Mathf.Min(s2, s3))) / 0.030f);
                float ring = Mathf.Clamp01((0.038f - Mathf.Abs(Mathf.Sqrt(nx * nx + ny * ny) - 0.50f)) / 0.025f) * 0.55f;
                return Mathf.Max(bolt, ring);
            });

            _iconLeapSprite = CreateSdfIconSprite(ic, (nx, ny) =>
            {
                float arcDist = 99f;
                for (int s = 0; s <= 18; s++)
                {
                    float t = s / 18f;
                    float ax = Mathf.Lerp(-0.36f, 0.30f, t);
                    float ay = -0.08f + 0.42f * Mathf.Sin(t * Mathf.PI * 0.85f);
                    float d = Vector2.Distance(new Vector2(nx, ny), new Vector2(ax, ay));
                    if (d < arcDist) arcDist = d;
                }
                float arc = Mathf.Clamp01((0.058f - arcDist) / 0.032f);

                Vector2 tip = new Vector2(0.33f, 0.09f);
                float h1 = DistanceToSegment(new Vector2(nx, ny), tip, new Vector2(0.14f, 0.20f));
                float h2 = DistanceToSegment(new Vector2(nx, ny), tip, new Vector2(0.24f, -0.09f));
                float head = Mathf.Clamp01((0.052f - Mathf.Min(h1, h2)) / 0.030f);

                float rippleX = Mathf.Abs(nx);
                float ry = -0.36f + rippleX * rippleX * 0.48f;
                float ripple = rippleX <= 0.46f
                    ? Mathf.Clamp01((0.048f - Mathf.Abs(ny - ry)) / 0.028f) * SmoothStepEdge(0.46f, 0.32f, rippleX)
                    : 0f;
                return Mathf.Max(arc, Mathf.Max(head, ripple));
            });
        }

        private static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float lenSq = Vector2.Dot(ab, ab);
            if (lenSq < 1e-6f) return Vector2.Distance(p, a);
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / lenSq);
            return Vector2.Distance(p, a + ab * t);
        }

        private static Sprite CreateSdfIconSprite(int size, System.Func<float, float, float> evaluator)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var cols = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float ny = (y / (float)(size - 1)) * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x / (float)(size - 1)) * 2f - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    if (r >= 0.70f)
                    {
                        cols[y * size + x] = new Color(1f, 1f, 1f, 0f);
                        continue;
                    }
                    float safeGuard = SmoothStepEdge(0.70f, 0.60f, r);
                    float a = Mathf.Clamp01(evaluator(nx, ny)) * safeGuard;
                    cols[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(cols);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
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

        private TextMeshProUGUI BindLoc(TextMeshProUGUI tmp, System.Func<string> resolver)
        {
            if (tmp != null && resolver != null)
            {
                tmp.text = resolver();
                _localizationRefreshers.Add(() =>
                {
                    if (tmp != null)
                        tmp.text = resolver();
                });
            }
            return tmp;
        }

        private void HandleLanguageChanged(string _)
        {
            for (int i = 0; i < _localizationRefreshers.Count; i++)
                _localizationRefreshers[i]?.Invoke();

            foreach (var kv in _bichopediaTabLabels)
            {
                if (kv.Value != null)
                    kv.Value.text = BiologicalCodex.GetCategoryTitle(kv.Key);
            }

            if (_startBtnText != null)
                _startBtnText.text = LocalizationManager.Get(SaveSystem.HasSaveFile() ? "title.play_continue" : "title.play_new");

            _lastMotherNodeHintDist = -1;
            _lastClimaxWhisperIdx = -1;
            _fpsAccumTime = 0.35f;
            if (_hudToggleNoticeText != null)
                _hudToggleNoticeText.text = LocalizationManager.Get("hud.hidden_notice");
            RefreshTitleDestinyEmblems();

            RefreshAllData();
            RefreshCodexUI();
            RefreshGraphicsUI();
            RefreshMuteLabel();

            if (_levelUpScreen != null && _levelUpScreen.activeSelf)
                PopulateLevelUpModal();
            if (_mutagenicChoiceScreen != null && _mutagenicChoiceScreen.activeSelf)
                PopulateMutagenicChoiceModal();
            if (_keystoneChoiceScreen != null && _keystoneChoiceScreen.activeSelf && !_dnaAnimActive)
                PopulateKeystoneChoiceModal();
            if (_era4RevealScreen != null && _era4RevealScreen.activeSelf)
                PopulateEra4RevealScreen();
            if (_eraAbilityRevealScreen != null && _eraAbilityRevealScreen.activeSelf && PrimordiaGameController.Instance != null)
                PopulateEraAbilityRevealModal(PrimordiaGameController.Instance.ActiveEraAbilityModalScale);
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
            for (int i = 0; i < 48; i++)
            {
                var txt = CreateText($"Popup_{i}", _popupLayer, string.Empty, 18f, FontStyles.Bold, PrimordiaPalette.UiAccentCyan,
                    Vector2.zero, new Vector2(460f, 44f), TextAlignmentOptions.Center,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
                txt.textWrappingMode = TextWrappingModes.NoWrap;
                txt.overflowMode = TextOverflowModes.Overflow;
                if (_popupFontMat == null && txt.fontSharedMaterial != null)
                {
                    _popupFontMat = new Material(txt.fontSharedMaterial);
                    _popupFontMat.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.24f);
                    _popupFontMat.SetColor(ShaderUtilities.ID_OutlineColor, new Color(0.015f, 0.04f, 0.06f, 0.95f));
                    _popupFontMat.SetFloat(ShaderUtilities.ID_FaceDilate, 0.08f);
                }
                if (_popupFontMat != null)
                    txt.fontSharedMaterial = _popupFontMat;
                txt.gameObject.SetActive(false);
                _popups.Add(new FloatingPopup { text = txt });
            }

            BuildTitleScreen(canvasGo.transform);
            BuildHudScreen(canvasGo.transform);
            BuildLevelUpScreen(canvasGo.transform);
            BuildKeystoneChoiceScreen(canvasGo.transform);
            BuildPathwaysTutorialScreen(canvasGo.transform);
            BuildTutorialOverlay(canvasGo.transform);
            BuildMutagenicChoiceScreen(canvasGo.transform);
            BuildPauseScreen(canvasGo.transform);
            BuildBichopediaScreen(canvasGo.transform);
            BuildEra3ClimaxOverlay(canvasGo.transform);
            BuildEra4RevealScreen(canvasGo.transform);
            BuildDiscoverySpotlightOverlay(canvasGo.transform);
            BuildEvolutionShowcaseOverlay(canvasGo.transform);
            BuildEvolutionTimelineOverlay(canvasGo.transform);
            BuildEraAbilityRevealScreen(canvasGo.transform);
            BuildGraphicsScreen(canvasGo.transform);
            BuildFpsCounterOverlay(canvasGo.transform);

            // Aviso fade-out de 1.5s al ocultar HUD con [H] (hermano de _hudScreen para ser siempre visible)
            _hudToggleNoticeObj = CreateSciFiPanel("HudHiddenNotice", canvasGo.transform,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 36f), new Vector2(440f, 40f),
                out Image noticeBorder, pivot: new Vector2(0.5f, 0f));
            _hudToggleNoticeObj.GetComponent<Image>().color = new Color(0.02f, 0.06f, 0.08f, 0.88f);
            noticeBorder.color = PrimordiaPalette.UiAccentCyan;
            _hudToggleNoticeGroup = _hudToggleNoticeObj.AddComponent<CanvasGroup>();
            _hudToggleNoticeGroup.blocksRaycasts = false;
            _hudToggleNoticeText = CreateText("Txt", _hudToggleNoticeObj.transform,
                LocalizationManager.Get("hud.hidden_notice"), 13.5f, FontStyles.Bold, PrimordiaPalette.UiTextPrimary,
                new Vector2(12f, -6f), new Vector2(416f, 28f), TextAlignmentOptions.Center);
            ConfigureFitText(_hudToggleNoticeText, 10.5f, 13.5f, wrap: false);
            _hudToggleNoticeObj.SetActive(false);

            var fadeGo = new GameObject("StartupFadeCurtain");
            fadeGo.transform.SetParent(canvasGo.transform, false);
            var fadeRt = fadeGo.AddComponent<RectTransform>();
            fadeRt.anchorMin = Vector2.zero;
            fadeRt.anchorMax = Vector2.one;
            fadeRt.offsetMin = Vector2.zero;
            fadeRt.offsetMax = Vector2.zero;
            _startupFadeImg = fadeGo.AddComponent<Image>();
            _startupFadeImg.sprite = _solidSprite;
            _startupFadeImg.color = new Color(0f, 0f, 0f, 1f);
            _startupFadeImg.raycastTarget = false;
            fadeGo.transform.SetAsLastSibling();
            _startupFadeTimer = 0.35f;
            _startupFadeDelayFrames = 2;
        }

        private void BuildTitleScreen(Transform parent)
        {
            _titleScreen = CreateFullscreenLayer("TitleScreen", parent);

            var headerPanel = CreateSciFiPanel("TitleHeader", _titleScreen.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(52f, -48f), new Vector2(650f, 184f), out _);
            var tagTmp = BindLoc(CreateText("Tag", headerPanel.transform, "", 15f, FontStyles.Bold, PrimordiaPalette.UiAccentCyan,
                new Vector2(24f, -20f), new Vector2(600f, 24f), TextAlignmentOptions.Left),
                () => LocalizationManager.Get("title.tag"));
            ConfigureFitText(tagTmp, 12f, 15f);
            var mainTmp = BindLoc(CreateText("MainTitle", headerPanel.transform, "", 48f, FontStyles.Bold, PrimordiaPalette.UiTextPrimary,
                new Vector2(24f, -48f), new Vector2(600f, 58f), TextAlignmentOptions.Left),
                () => LocalizationManager.Get("title.main"));
            ConfigureFitText(mainTmp, 36f, 48f);
            var subTmp = BindLoc(CreateText("SubTitle", headerPanel.transform, "", 20f, FontStyles.Normal, PrimordiaPalette.UiTextSecondary,
                new Vector2(26f, -114f), new Vector2(600f, 30f), TextAlignmentOptions.Left),
                () => LocalizationManager.Get("title.subtitle"));
            ConfigureFitText(subTmp, 15f, 20f);

            string startLabel = LocalizationManager.Get(SaveSystem.HasSaveFile() ? "title.play_continue" : "title.play_new");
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

            var titleGraphicsBtn = CreateSciFiButton("TitleGraphicsBtn", _titleScreen.transform, LocalizationManager.Get("title.options"), 14f,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-48f, -48f), new Vector2(192f, 46f),
                out Image titleGfxBorder, out TextMeshProUGUI titleOptLbl);
            BindLoc(titleOptLbl, () => LocalizationManager.Get("title.options"));
            titleGraphicsBtn.GetComponent<RectTransform>().pivot = new Vector2(1f, 1f);
            titleGfxBorder.color = PrimordiaPalette.UiAccentCyan;
            titleGraphicsBtn.onClick.AddListener(OpenGraphicsPanel);

            _titleMuteBtn = CreateSciFiButton("TitleMuteBtn", _titleScreen.transform, LocalizationManager.Get("hud.audio_active"), 13.5f,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-248f, -48f), new Vector2(176f, 46f),
                out _titleMuteBorder, out _titleMuteLabel);
            _titleMuteBtn.GetComponent<RectTransform>().pivot = new Vector2(1f, 1f);
            _titleMuteBtn.onClick.AddListener(ToggleAudioMutedFromUI);

            var controlsHintTmp = BindLoc(CreateText("ControlsHint", _titleScreen.transform,
                "",
                15f, FontStyles.Normal, PrimordiaPalette.UiTextPrimary,
                new Vector2(0f, 40f), new Vector2(1520f, 28f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f)),
                () => LocalizationManager.Get("title.controls_hint"));
            ConfigureFitText(controlsHintTmp, 12f, 15f);

            // 3 Emblemas compactos de Destino completado (persisten independientes a "Nueva Partida")
            var embRow = new GameObject("DestinyEmblemsRow");
            embRow.transform.SetParent(_titleScreen.transform, false);
            var embRowRt = embRow.AddComponent<RectTransform>();
            embRowRt.anchorMin = new Vector2(0f, 1f);
            embRowRt.anchorMax = new Vector2(0f, 1f);
            embRowRt.pivot = new Vector2(0f, 1f);
            embRowRt.anchoredPosition = new Vector2(52f, -244f);
            embRowRt.sizeDelta = new Vector2(236f, 58f);

            _titleEmblemTooltipObj = CreateSciFiPanel("DestinyEmblemTooltip", _titleScreen.transform,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(52f, -310f), new Vector2(310f, 34f),
                out _titleEmblemTooltipBorder, pivot: new Vector2(0f, 1f));
            _titleEmblemTooltipObj.GetComponent<Image>().color = new Color(0.02f, 0.06f, 0.08f, 0.94f);
            _titleEmblemTooltipObj.GetComponent<Image>().raycastTarget = false;
            _titleEmblemTooltipBorder.raycastTarget = false;
            _titleEmblemTooltipText = CreateText("TooltipTxt", _titleEmblemTooltipObj.transform, "",
                12.5f, FontStyles.Bold, PrimordiaPalette.UiTextPrimary,
                new Vector2(10f, -6f), new Vector2(290f, 22f), TextAlignmentOptions.Center);
            _titleEmblemTooltipText.raycastTarget = false;
            ConfigureFitText(_titleEmblemTooltipText, 9.5f, 12.5f, wrap: false);
            _titleEmblemTooltipObj.SetActive(false);

            string[] embNames = { "title.emblem.sym.name", "title.emblem.sei.name", "title.emblem.bio.name" };
            string[] embHex = { "#1FE0D4", "#D9534F", "#6BFF38" };
            Sprite[] embSprites = { _iconVortexSprite, _iconSpineVolleySprite, _iconElectrolyticSprite };
            for (int i = 0; i < 3; i++)
            {
                int capIdx = i;
                var bg = CreateRectImage($"DestinyEmblem_{i}", embRow.transform,
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(i * 68f + 26f, 0f), new Vector2(52f, 52f),
                    new Color(0.03f, 0.06f, 0.08f, 0.88f), _circleDiscSprite);
                bg.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                bg.raycastTarget = true;
                var ring = CreateRectImage("Ring", bg.transform,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(54f, 54f),
                    new Color(0.28f, 0.34f, 0.36f, 0.48f), _circleGlowRingSprite);
                ring.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                ring.raycastTarget = false;
                var ic = CreateRectImage("Icon", bg.transform,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(28f, 28f),
                    new Color(0.32f, 0.36f, 0.38f, 0.38f), embSprites[i] != null ? embSprites[i] : _circleDiscSprite);
                ic.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                ic.raycastTarget = false;

                var lockedQ = CreateText("LockedGlyph", bg.transform, "?",
                    22f, FontStyles.Bold, new Color(0.55f, 0.62f, 0.68f, 0.85f),
                    Vector2.zero, Vector2.zero, TextAlignmentOptions.Center, Vector2.zero, Vector2.one);
                lockedQ.raycastTarget = false;

                var hover = bg.gameObject.AddComponent<DestinyEmblemHover>();
                hover.OnEnter = () =>
                {
                    PrimordiaDestiniesData dd = SaveSystem.LoadCompletedDestinies();
                    bool done = capIdx == 0 ? dd.completedSymbiotic : (capIdx == 1 ? dd.completedPredatory : dd.completedBiomechanical);
                    Color acc = PrimordiaPalette.Hex(embHex[capIdx]);
                    if (_titleEmblemTooltipBorder != null) _titleEmblemTooltipBorder.color = done ? acc : new Color(0.38f, 0.44f, 0.46f, 0.72f);
                    if (_titleEmblemTooltipText != null)
                    {
                        _titleEmblemTooltipText.text = done
                            ? LocalizationManager.Format("title.emblem.tooltip",
                                LocalizationManager.Get(embNames[capIdx]),
                                LocalizationManager.Get("title.emblem.status_done"))
                            : LocalizationManager.Get("title.emblem.undiscovered");
                        _titleEmblemTooltipText.color = done ? acc : PrimordiaPalette.UiTextSecondary;
                    }
                    if (_titleEmblemTooltipObj != null) _titleEmblemTooltipObj.SetActive(true);
                };
                hover.OnExit = () =>
                {
                    if (_titleEmblemTooltipObj != null) _titleEmblemTooltipObj.SetActive(false);
                };

                _titleEmblemBg[i] = bg;
                _titleEmblemBorder[i] = ring;
                _titleEmblemIcon[i] = ic;
                _titleEmblemLockedGlyph[i] = lockedQ;
            }
            RefreshTitleDestinyEmblems();
        }

        private void RefreshTitleDestinyEmblems()
        {
            PrimordiaDestiniesData dd = SaveSystem.LoadCompletedDestinies();
            bool[] states = { dd.completedSymbiotic, dd.completedPredatory, dd.completedBiomechanical };
            string[] embHex = { "#1FE0D4", "#D9534F", "#6BFF38" };
            for (int i = 0; i < 3; i++)
            {
                if (_titleEmblemIcon[i] == null || _titleEmblemBorder[i] == null) continue;
                bool lit = states[i];
                Color acc = PrimordiaPalette.Hex(embHex[i]);
                _titleEmblemBorder[i].color = lit ? acc : new Color(0.28f, 0.34f, 0.36f, 0.42f);
                _titleEmblemIcon[i].color = lit ? acc : new Color(0.26f, 0.30f, 0.32f, 0.0f);
                _titleEmblemIcon[i].gameObject.SetActive(lit);
                if (_titleEmblemLockedGlyph[i] != null)
                    _titleEmblemLockedGlyph[i].gameObject.SetActive(!lit);
                if (_titleEmblemBg[i] != null)
                    _titleEmblemBg[i].color = lit ? new Color(acc.r * 0.14f, acc.g * 0.14f, acc.b * 0.14f, 0.94f) : new Color(0.03f, 0.05f, 0.07f, 0.80f);
            }
        }

        private void BuildHudScreen(Transform parent)
        {
            _hudScreen = CreateFullscreenLayer("HudScreen", parent);
            _hudScreenRt = _hudScreen.GetComponent<RectTransform>();

            _lethalVignetteImg = CreateRectImage("LethalOuterVignette", _hudScreen.transform,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                new Color(0.92f, 0.18f, 0.14f, 0f), _vignetteSprite);
            _lethalVignetteImg.raycastTarget = false;
            _lethalVignetteImg.gameObject.SetActive(false);

            _edgePulseStrips.Clear();
            _edgePulseStrips.Add(CreateRectImage("EdgeTop", _hudScreen.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero, Color.clear, _solidSprite));
            SetEdgeOffsets(_edgePulseStrips[0].rectTransform, 0f, -6f, 0f, 0f);
            _edgePulseStrips.Add(CreateRectImage("EdgeBottom", _hudScreen.transform, new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, Vector2.zero, Color.clear, _solidSprite));
            SetEdgeOffsets(_edgePulseStrips[1].rectTransform, 0f, 0f, 0f, 6f);
            _edgePulseStrips.Add(CreateRectImage("EdgeLeft", _hudScreen.transform, new Vector2(0f, 0f), new Vector2(0f, 1f), Vector2.zero, Vector2.zero, Color.clear, _solidSprite));
            SetEdgeOffsets(_edgePulseStrips[2].rectTransform, 0f, 0f, 6f, 0f);
            _edgePulseStrips.Add(CreateRectImage("EdgeRight", _hudScreen.transform, new Vector2(1f, 0f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero, Color.clear, _solidSprite));
            SetEdgeOffsets(_edgePulseStrips[3].rectTransform, -6f, 0f, 0f, 0f);
            for (int i = 0; i < _edgePulseStrips.Count; i++)
                _edgePulseStrips[i].gameObject.SetActive(false);

            // 1. HUD Superior Izquierdo Organico: Emblema vivo con Halo de Flujo, NVL dinamico sin spoiler, XP elastica y 4 Orbes de Hito
            var bioCluster = CreateRectImage("OrganicStatusVeil", _hudScreen.transform,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0f), new Vector2(540f, 320f),
                new Color(0.015f, 0.045f, 0.068f, 0.72f), _softVeilSprite);
            bioCluster.rectTransform.pivot = new Vector2(0f, 1f);
            bioCluster.raycastTarget = false;

            var emblemGo = new GameObject("LivingSpeciesEmblem");
            emblemGo.transform.SetParent(bioCluster.transform, false);
            _emblemRootRt = emblemGo.AddComponent<RectTransform>();
            _emblemRootRt.anchorMin = new Vector2(0f, 1f);
            _emblemRootRt.anchorMax = new Vector2(0f, 1f);
            _emblemRootRt.pivot = new Vector2(0.5f, 0.5f);
            _emblemRootRt.anchoredPosition = new Vector2(62f, -62f);
            _emblemRootRt.sizeDelta = new Vector2(72f, 72f);

            _emblemFlowHaloImg = CreateRectImage("EmblemFlowHalo", _emblemRootRt,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(88f, 88f),
                new Color(0.22f, 0.85f, 0.80f, 0.30f), _softOrbSprite);
            _emblemFlowHaloImg.raycastTarget = false;

            _emblemRingImg = CreateRectImage("EmblemRing", _emblemRootRt,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(60f, 60f),
                new Color(0.25f, 0.92f, 0.72f, 0.65f), _softOrbSprite);
            _emblemRingImg.raycastTarget = false;

            _emblemCoreImg = CreateRectImage("EmblemCore", _emblemRootRt,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(36f, 36f),
                PrimordiaPalette.UiAccentEmerald, _softOrbSprite);
            _emblemCoreImg.raycastTarget = false;

            _scaleHeaderText = CreateText("ScaleHeader", bioCluster.transform, LocalizationManager.Get("hud.era1_name"), 14f, FontStyles.Bold, PrimordiaPalette.UiAccentCyan,
                new Vector2(114f, -24f), new Vector2(244f, 22f), TextAlignmentOptions.Left);
            ConfigureFitText(_scaleHeaderText, 10f, 13.5f);

            _timelineHudEpochText = CreateText("TimelineHudEpoch", bioCluster.transform, LocalizationManager.Get("timeline.hud_zero"), 12.5f, FontStyles.Bold, PrimordiaPalette.AnomalocarisGold,
                new Vector2(362f, -24f), new Vector2(146f, 22f), TextAlignmentOptions.Right);
            ConfigureFitText(_timelineHudEpochText, 9.5f, 12.5f);

            _scaleSubtitleText = CreateText("ScaleSub", bioCluster.transform, LocalizationManager.Get("species.s1_f1").ToUpperInvariant(), 17f, FontStyles.Bold, PrimordiaPalette.UiAccentEmerald,
                new Vector2(114f, -44f), new Vector2(390f, 26f), TextAlignmentOptions.Left);
            ConfigureFitText(_scaleSubtitleText, 12f, 17f);

            _biomassValueText = CreateText("BiomassValue", bioCluster.transform, LocalizationManager.Format("common.level_short", 1), 34f, FontStyles.Bold, PrimordiaPalette.UiTextPrimary,
                new Vector2(114f, -68f), new Vector2(320f, 40f), TextAlignmentOptions.Left);
            ConfigureFitText(_biomassValueText, 24f, 34f);
            _biomassValueRt = _biomassValueText.rectTransform;

            var xpBg = CreateRectImage("XpBg", bioCluster.transform,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -118f), new Vector2(404f, 11f),
                new Color(0.04f, 0.11f, 0.16f, 0.85f), _solidSprite);
            xpBg.rectTransform.pivot = new Vector2(0f, 0.5f);
            _xpTrackRt = xpBg.rectTransform;
            _xpBarFill = CreateRectImage("XpFill", xpBg.transform,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                PrimordiaPalette.UiAccentEmerald, _solidSprite);
            _xpBarFill.type = Image.Type.Filled;
            _xpBarFill.fillMethod = Image.FillMethod.Horizontal;
            _xpBarFill.fillAmount = 0f;

            _rateValueText = CreateText("RateValue", bioCluster.transform,
                LocalizationManager.Format("hud.xp_rate", "0", "12", NumberFormatter.FormatRate(0)),
                13f, FontStyles.Bold, PrimordiaPalette.UiTextSecondary,
                new Vector2(28f, -130f), new Vector2(410f, 20f), TextAlignmentOptions.Left);
            ConfigureFitText(_rateValueText, 10.5f, 13f);

            _flowText = CreateText("FlowText", bioCluster.transform, LocalizationManager.Format("hud.flow", 1.0f),
                13f, FontStyles.Bold, PrimordiaPalette.UiAccentCyan,
                new Vector2(28f, -154f), new Vector2(410f, 20f), TextAlignmentOptions.Left);
            ConfigureFitText(_flowText, 10.5f, 13f);
            var flowBg = CreateRectImage("FlowBg", bioCluster.transform,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -174f), new Vector2(404f, 6f),
                new Color(0.04f, 0.11f, 0.16f, 0.82f), _solidSprite);
            _flowBarFill = CreateRectImage("FlowFill", flowBg.transform,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                PrimordiaPalette.UiAccentCyan, _solidSprite);
            _flowBarFill.type = Image.Type.Filled;
            _flowBarFill.fillMethod = Image.FillMethod.Horizontal;
            _flowBarFill.fillAmount = 0f;

            _nextEvolutionText = CreateText("NextEvoText", bioCluster.transform, LocalizationManager.Get("hud.next_evo"),
                13f, FontStyles.Bold, PrimordiaPalette.Hex("#C084FC"),
                new Vector2(28f, -190f), new Vector2(430f, 20f), TextAlignmentOptions.Left);
            ConfigureFitText(_nextEvolutionText, 9.5f, 13f, wrap: false, ellipsis: true);

            var nextEvoBg = CreateRectImage("NextEvoBg", bioCluster.transform,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -210f), new Vector2(404f, 6f),
                new Color(0.04f, 0.11f, 0.16f, 0.82f), _solidSprite);
            _nextEvolutionBarFill = CreateRectImage("NextEvoFill", nextEvoBg.transform,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                PrimordiaPalette.Hex("#A855F7"), _solidSprite);
            _nextEvolutionBarFill.type = Image.Type.Filled;
            _nextEvolutionBarFill.fillMethod = Image.FillMethod.Horizontal;
            _nextEvolutionBarFill.fillAmount = 0f;

            _masteryText = CreateText("MasteryText", bioCluster.transform, LocalizationManager.Format("hud.adaptations_count", 0),
                13f, FontStyles.Bold, PrimordiaPalette.UiAccentCyan,
                new Vector2(28f, -228f), new Vector2(246f, 22f), TextAlignmentOptions.Left);
            ConfigureFitText(_masteryText, 10f, 13f);

            _dnaHudBadgeText = CreateText("DnaHudBadgeText", bioCluster.transform, LocalizationManager.Get("hud.dna_badge_base"),
                11.5f, FontStyles.Bold, new Color(0.60f, 0.86f, 0.91f, 0.90f),
                new Vector2(28f, -254f), new Vector2(380f, 18f), TextAlignmentOptions.Left);
            ConfigureFitText(_dnaHudBadgeText, 9f, 11.5f);

            // 4 Orbes misteriosos de hitos biologicos (sin texto ni spoilers de nivel)
            _milestoneBadges.Clear();
            for (int m = 0; m < 4; m++)
            {
                var orbHost = new GameObject($"MilestoneOrb_{m}");
                orbHost.transform.SetParent(bioCluster.transform, false);
                var orbRt = orbHost.AddComponent<RectTransform>();
                orbRt.anchorMin = new Vector2(0f, 1f);
                orbRt.anchorMax = new Vector2(0f, 1f);
                orbRt.pivot = new Vector2(0.5f, 0.5f);
                orbRt.anchoredPosition = new Vector2(296f + m * 36f, -238f);
                orbRt.sizeDelta = new Vector2(24f, 24f);

                var haloImg = CreateRectImage("OrbHalo", orbRt,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(26f, 26f),
                    new Color(0.10f, 0.20f, 0.25f, 0.12f), _softOrbSprite);
                haloImg.raycastTarget = false;

                var coreImg = CreateRectImage("OrbCore", orbRt,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(14f, 14f),
                    new Color(0.18f, 0.28f, 0.34f, 0.32f), _softOrbSprite);
                coreImg.raycastTarget = false;

                _milestoneBadges.Add(new MilestoneBadgeUI
                {
                    rectTransform = orbRt,
                    haloImage = haloImg,
                    coreImage = coreImg
                });
            }

            var pillBtn = CreateSciFiButton("PendingSkillPointsPill", _hudScreen.transform,
                LocalizationManager.Get("hud.pill_single"), 13f,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -278f), new Vector2(316f, 34f),
                out _pendingPointsPillBorder, out _pendingPointsPillText);
            _pendingPointsPillObj = pillBtn.gameObject;
            _pendingPointsPillObj.GetComponent<RectTransform>().pivot = new Vector2(0f, 1f);
            _pendingPointsPillObj.GetComponent<Image>().color = new Color(0.16f, 0.13f, 0.03f, 0.96f);
            _pendingPointsPillBorder.color = PrimordiaPalette.AnomalocarisGold;
            _pendingPointsPillText.color = new Color(1f, 0.95f, 0.72f, 1f);
            ConfigureFitText(_pendingPointsPillText, 10.5f, 13.5f, wrap: false);
            pillBtn.onClick.AddListener(() => PrimordiaGameController.Instance?.OpenDeferredLevelUpModal());
            _pendingPointsPillObj.transform.SetAsLastSibling();
            _pendingPointsPillObj.SetActive(false);

            var ksPillBtn = CreateSciFiButton("PendingKeystonePill", _hudScreen.transform,
                LocalizationManager.Get("hud.keystone_ready_pill"), 12.5f,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -318f), new Vector2(316f, 32f),
                out _pendingKeystonePillBorder, out _pendingKeystonePillText);
            _pendingKeystonePillObj = ksPillBtn.gameObject;
            _pendingKeystonePillObj.GetComponent<RectTransform>().pivot = new Vector2(0f, 1f);
            _pendingKeystonePillObj.GetComponent<Image>().color = new Color(0.03f, 0.14f, 0.16f, 0.96f);
            _pendingKeystonePillBorder.color = PrimordiaPalette.Hex("#1FE0D4");
            _pendingKeystonePillText.color = new Color(0.84f, 1f, 0.95f, 1f);
            ConfigureFitText(_pendingKeystonePillText, 10f, 12.5f, wrap: false);
            ksPillBtn.onClick.AddListener(() => PrimordiaGameController.Instance?.ReopenDeferredKeystoneModal());
            _pendingKeystonePillObj.transform.SetAsLastSibling();
            _pendingKeystonePillObj.SetActive(false);

            _toxicWarningText = CreateText("ToxicWarning", _hudScreen.transform, string.Empty,
                15f, FontStyles.Bold, PrimordiaPalette.UiAccentAmber,
                new Vector2(28f, -320f), new Vector2(460f, 26f), TextAlignmentOptions.Left);
            ConfigureFitText(_toxicWarningText, 11f, 15f);
            _toxicWarningText.gameObject.SetActive(false);

            _mycorrhizalHudText = CreateText("MycorrhizalHudText", _hudScreen.transform, string.Empty,
                12.5f, FontStyles.Bold, PrimordiaPalette.Hex("#84CC16"),
                new Vector2(28f, -350f), new Vector2(490f, 22f), TextAlignmentOptions.Left);
            ConfigureFitText(_mycorrhizalHudText, 10f, 12.5f);
            _mycorrhizalHudText.gameObject.SetActive(false);

            _era3GoalHudText = CreateText("Era3GoalHudText", _hudScreen.transform, string.Empty,
                12f, FontStyles.Bold, PrimordiaPalette.AnomalocarisGold,
                new Vector2(28f, -378f), new Vector2(540f, 44f), TextAlignmentOptions.TopLeft);
            ConfigureFitText(_era3GoalHudText, 9.5f, 12f, wrap: true);
            _era3GoalHudText.gameObject.SetActive(false);

            BuildEra3OrganicCompass(_hudScreen.transform);

            // Aviso inferior de proximidad a Nodo Madre latente (< 14m)
            _motherNodeHintObj = CreateSciFiPanel("MotherNodeProximityHint", _hudScreen.transform,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 38f), new Vector2(560f, 34f),
                out Image mnBorder, pivot: new Vector2(0.5f, 0f));
            _motherNodeHintObj.GetComponent<Image>().color = new Color(0.015f, 0.065f, 0.088f, 0.92f);
            mnBorder.color = new Color(0.16f, 0.94f, 0.88f, 0.95f);
            _motherNodeHintText = CreateText("MotherNodeHintText", _motherNodeHintObj.transform, string.Empty,
                13f, FontStyles.Bold, new Color(0.76f, 0.99f, 0.96f, 1f),
                Vector2.zero, Vector2.zero, TextAlignmentOptions.Center, Vector2.zero, Vector2.one);
            SetEdgeOffsets(_motherNodeHintText.rectTransform, 14f, 3f, -14f, -3f);
            ConfigureFitText(_motherNodeHintText, 10f, 13f, wrap: false);
            _motherNodeHintObj.SetActive(false);

            // Banner Superior Central de Micro-Eventos
            _eventBannerObj = CreateSciFiPanel("EventBanner", _hudScreen.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -24f), new Vector2(640f, 56f),
                out _eventBannerBorder, pivot: new Vector2(0.5f, 1f));
            _eventBannerObj.GetComponent<Image>().color = PrimordiaPalette.UiPanelBgStrong;
            _eventBannerText = CreateText("EventText", _eventBannerObj.transform, string.Empty,
                14f, FontStyles.Bold, PrimordiaPalette.UiTextPrimary,
                new Vector2(14f, -9f), new Vector2(612f, 24f), TextAlignmentOptions.Center);
            ConfigureFitText(_eventBannerText, 10.5f, 14f);
            var evBarBg = CreateRectImage("EvBg", _eventBannerObj.transform,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18f, -40f), new Vector2(604f, 6f),
                new Color(0.05f, 0.11f, 0.15f, 0.95f), _solidSprite);
            _eventProgressFill = CreateRectImage("EvFill", evBarBg.transform,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                PrimordiaPalette.Hex("#FFD166"), _solidSprite);
            _eventProgressFill.type = Image.Type.Filled;
            _eventProgressFill.fillMethod = Image.FillMethod.Horizontal;
            _eventBannerObj.SetActive(false);

            // Toast Celebratorio (Especies, Hitos y Pildoras Cientificas)
            _milestoneToastObj = CreateSciFiPanel("MilestoneUnlockToast", _hudScreen.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -90f), new Vector2(640f, 76f),
                out _milestoneToastBorder, pivot: new Vector2(0.5f, 1f));
            _milestoneToastObj.GetComponent<Image>().color = PrimordiaPalette.UiPanelBgStrong;
            _milestoneToastGroup = _milestoneToastObj.AddComponent<CanvasGroup>();
            _milestoneToastTitle = CreateText("ToastTitle", _milestoneToastObj.transform, string.Empty,
                14f, FontStyles.Bold, PrimordiaPalette.UiAccentEmerald,
                new Vector2(16f, -8f), new Vector2(608f, 22f), TextAlignmentOptions.Center);
            ConfigureFitText(_milestoneToastTitle, 10.5f, 14f);
            _milestoneToastDesc = CreateText("ToastDesc", _milestoneToastObj.transform, "",
                13f, FontStyles.Normal, PrimordiaPalette.UiTextPrimary,
                new Vector2(16f, -32f), new Vector2(608f, 38f), TextAlignmentOptions.Center);
            ConfigureFitText(_milestoneToastDesc, 10f, 13f, wrap: true);
            _milestoneToastObj.SetActive(false);

            // Brujulas Direccionales Fuera de Camara (Evento 1, Evento 2 para Eventos Dobles, Nucleo y Duelo)
            _offscreenIndicatorObj = BuildCompassWidget("OffscreenEventIndicator", _hudScreen.transform,
                new Color(0.03f, 0.08f, 0.11f, 0.94f), PrimordiaPalette.Hex("#FFD166"), string.Empty, Color.white,
                out _offscreenBg, out _offscreenBorder, out _offscreenArrowRt, out _offscreenArrowImg, out _offscreenDistText);

            _offscreenIndicator2Obj = BuildCompassWidget("OffscreenEventIndicator2", _hudScreen.transform,
                new Color(0.03f, 0.08f, 0.11f, 0.94f), PrimordiaPalette.UiAccentCyan, string.Empty, Color.white,
                out _offscreen2Bg, out _offscreen2Border, out _offscreen2ArrowRt, out _offscreen2ArrowImg, out _offscreen2DistText);

            _catalyticCompassObj = BuildCompassWidget("OffscreenCatalyticCompass", _hudScreen.transform,
                new Color(0.03f, 0.11f, 0.09f, 0.94f), PrimordiaPalette.Hex("#34F5B2"), string.Empty, PrimordiaPalette.Hex("#34F5B2"),
                out _, out _catalyticCompassBorder, out _catalyticArrowRt, out _catalyticArrowImg, out _catalyticDistText);

            _era3ObjectiveCompassObj = BuildCompassWidget("OffscreenEra3ObjectiveCompass", _hudScreen.transform,
                new Color(0.025f, 0.07f, 0.095f, 0.92f), PrimordiaPalette.UiAccentCyan, string.Empty, Color.white,
                out _era3ObjCompassBg, out _era3ObjCompassBorder, out _era3ObjCompassArrowRt, out _era3ObjCompassArrowImg, out _era3ObjCompassDistText);

            // Banner Superior de Enzima Catalitica (x2 / x3 / x4 por 60s)
            _catalyticBannerObj = CreateSciFiPanel("CatalyticEnzymeBanner", _hudScreen.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -18f), new Vector2(580f, 52f),
                out _catalyticBannerBorder, pivot: new Vector2(0.5f, 1f));
            _catalyticBannerObj.GetComponent<Image>().color = new Color(0.04f, 0.14f, 0.11f, 0.92f);
            _catalyticBannerText = CreateText("CatalyticBannerText", _catalyticBannerObj.transform,
                string.Empty,
                13.5f, FontStyles.Bold, PrimordiaPalette.Hex("#34F5B2"),
                new Vector2(14f, -7f), new Vector2(552f, 24f), TextAlignmentOptions.Center);
            ConfigureFitText(_catalyticBannerText, 10.5f, 13.5f);
            var catBarBg = CreateRectImage("CatBg", _catalyticBannerObj.transform,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18f, -38f), new Vector2(544f, 6f),
                new Color(0.04f, 0.14f, 0.12f, 0.95f), _solidSprite);
            _catalyticProgressFill = CreateRectImage("CatFill", catBarBg.transform,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                PrimordiaPalette.Hex("#34F5B2"), _solidSprite);
            _catalyticProgressFill.type = Image.Type.Filled;
            _catalyticProgressFill.fillMethod = Image.FillMethod.Horizontal;
            _catalyticProgressFill.fillAmount = 1f;
            _catalyticBannerObj.SetActive(false);

            // Banner y Brujula del Duelo Territorial de Leviatanes
            _duelBannerObj = CreateSciFiPanel("LeviathanDuelBanner", _hudScreen.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -18f), new Vector2(640f, 44f),
                out _duelBannerBorder, pivot: new Vector2(0.5f, 1f));
            _duelBannerObj.GetComponent<Image>().color = new Color(0.14f, 0.03f, 0.08f, 0.92f);
            _duelBannerText = CreateText("DuelBannerText", _duelBannerObj.transform,
                string.Empty,
                13.5f, FontStyles.Bold, PrimordiaPalette.AnomalocarisGold,
                Vector2.zero, Vector2.zero, TextAlignmentOptions.Center, Vector2.zero, Vector2.one);
            SetEdgeOffsets(_duelBannerText.rectTransform, 14f, 4f, -14f, -4f);
            ConfigureFitText(_duelBannerText, 10.5f, 13.5f);
            _duelBannerObj.SetActive(false);

            _duelCompassObj = BuildCompassWidget("OffscreenDuelCompass", _hudScreen.transform,
                new Color(0.14f, 0.03f, 0.08f, 0.94f), PrimordiaPalette.PredatorCrimson, string.Empty, PrimordiaPalette.AnomalocarisGold,
                out _, out _duelCompassBorder, out _duelArrowRt, out _duelArrowImg, out _duelDistText);

            // Banner y Brujula dedicada del Nucleo Mutagenico
            _mutagenicBannerObj = CreateSciFiPanel("MutagenicBanner", _hudScreen.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -18f), new Vector2(680f, 44f),
                out _mutagenicBannerBorder, pivot: new Vector2(0.5f, 1f));
            _mutagenicBannerObj.GetComponent<Image>().color = new Color(0.06f, 0.04f, 0.11f, 0.90f);
            _mutagenicBannerText = CreateText("MutagenicBannerText", _mutagenicBannerObj.transform,
                string.Empty,
                13.5f, FontStyles.Bold, PrimordiaPalette.AnomalocarisGold,
                Vector2.zero, Vector2.zero, TextAlignmentOptions.Center, Vector2.zero, Vector2.one);
            SetEdgeOffsets(_mutagenicBannerText.rectTransform, 14f, 4f, -14f, -4f);
            ConfigureFitText(_mutagenicBannerText, 10.5f, 13.5f);
            _mutagenicBannerObj.SetActive(false);

            // Carril superior exclusivo para avisos de combate (evita solapamiento con numeros flotantes centrales)
            _combatBannerObj = CreateSciFiPanel("CombatAlertBanner", _hudScreen.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -18f), new Vector2(600f, 40f),
                out _combatBannerBorder, pivot: new Vector2(0.5f, 1f));
            _combatBannerObj.GetComponent<Image>().color = new Color(0.08f, 0.04f, 0.06f, 0.90f);
            _combatBannerText = CreateText("CombatBannerText", _combatBannerObj.transform,
                string.Empty,
                13f, FontStyles.Bold, PrimordiaPalette.AnomalocarisGold,
                Vector2.zero, Vector2.zero, TextAlignmentOptions.Center, Vector2.zero, Vector2.one);
            SetEdgeOffsets(_combatBannerText.rectTransform, 14f, 3f, -14f, -3f);
            ConfigureFitText(_combatBannerText, 10f, 13f);
            _combatBannerObj.SetActive(false);

            // Banner Superior del Frenesi Mutagenico (x5 Biomasa / +50% densidad / 60s)
            _frenzyBannerObj = CreateSciFiPanel("MutagenicFrenzyBanner", _hudScreen.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -18f), new Vector2(640f, 52f),
                out _frenzyBannerBorder, pivot: new Vector2(0.5f, 1f));
            _frenzyBannerObj.GetComponent<Image>().color = new Color(0.11f, 0.04f, 0.12f, 0.92f);
            _frenzyBannerText = CreateText("FrenzyBannerText", _frenzyBannerObj.transform,
                string.Empty,
                13.5f, FontStyles.Bold, PrimordiaPalette.AnomalocarisGold,
                new Vector2(14f, -7f), new Vector2(612f, 24f), TextAlignmentOptions.Center);
            ConfigureFitText(_frenzyBannerText, 10.5f, 13.5f);
            var frenzyBarBg = CreateRectImage("FrenzyBg", _frenzyBannerObj.transform,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18f, -38f), new Vector2(604f, 6f),
                new Color(0.12f, 0.04f, 0.14f, 0.95f), _solidSprite);
            _frenzyProgressFill = CreateRectImage("FrenzyFill", frenzyBarBg.transform,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                PrimordiaPalette.AnomalocarisGold, _solidSprite);
            _frenzyProgressFill.type = Image.Type.Filled;
            _frenzyProgressFill.fillMethod = Image.FillMethod.Horizontal;
            _frenzyProgressFill.fillAmount = 1f;
            _frenzyBannerObj.SetActive(false);

            _mutagenicCompassObj = CreateSciFiPanel("OffscreenMutagenicCompass", _hudScreen.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(172f, 50f),
                out _mutagenicCompassBorder, pivot: new Vector2(0.5f, 0.5f));
            _mutagenicCompassObj.GetComponent<Image>().color = new Color(0.08f, 0.03f, 0.11f, 0.92f);
            _mutagenicCompassBorder.color = PrimordiaPalette.MedusaMagenta;

            var mArrowGo = new GameObject("MutagenicCompassArrow");
            mArrowGo.transform.SetParent(_mutagenicCompassObj.transform, false);
            _mutagenicArrowRt = mArrowGo.AddComponent<RectTransform>();
            _mutagenicArrowRt.anchorMin = new Vector2(0.5f, 0.5f);
            _mutagenicArrowRt.anchorMax = new Vector2(0.5f, 0.5f);
            _mutagenicArrowRt.pivot = new Vector2(0.5f, 0.5f);
            _mutagenicArrowRt.sizeDelta = new Vector2(34f, 34f);
            _mutagenicArrowImg = mArrowGo.AddComponent<Image>();
            _mutagenicArrowImg.sprite = _arrowSprite;
            _mutagenicArrowImg.color = PrimordiaPalette.AnomalocarisGold;
            _mutagenicArrowImg.raycastTarget = false;

            _mutagenicDistText = CreateText("MutagenicDistLabel", _mutagenicCompassObj.transform, string.Empty,
                15f, FontStyles.Bold, PrimordiaPalette.AnomalocarisGold,
                Vector2.zero, Vector2.zero, TextAlignmentOptions.Center, Vector2.zero, Vector2.one);
            SetEdgeOffsets(_mutagenicDistText.rectTransform, 8f, 2f, -8f, -2f);
            ConfigureFitText(_mutagenicDistText, 10.5f, 15f);
            _mutagenicCompassObj.SetActive(false);

            // Vista derecha completamente despejada (mejoras pasivas pasan al modal de 3 cartas por Nivel)

            // 3. Barra Discreta Inferior Izquierda: Audio, Pausa [ESC], Bichopedia [B] y Overlay Dev oculto por defecto [F12]
            var utilRow = new GameObject("UtilityControls");
            utilRow.transform.SetParent(_hudScreen.transform, false);
            var utilRt = utilRow.AddComponent<RectTransform>();
            utilRt.anchorMin = Vector2.zero;
            utilRt.anchorMax = Vector2.zero;
            utilRt.pivot = Vector2.zero;
            utilRt.anchoredPosition = new Vector2(28f, 24f);
            utilRt.sizeDelta = new Vector2(300f, 46f);

            _muteButton = CreateSciFiButton("MuteBtn", utilRow.transform, LocalizationManager.Get("hud.audio_active"), 13f,
                Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(148f, 42f),
                out _, out _muteLabelText);
            _muteButton.onClick.AddListener(ToggleAudioMutedFromUI);

            var pauseBtn = CreateSciFiButton("PauseBtn", utilRow.transform, LocalizationManager.Get("hud.pause_btn"), 13f,
                Vector2.zero, Vector2.zero, new Vector2(154f, 0f), new Vector2(126f, 42f),
                out _, out TextMeshProUGUI pauseBtnLbl);
            BindLoc(pauseBtnLbl, () => LocalizationManager.Get("hud.pause_btn"));
            pauseBtn.onClick.AddListener(() =>
            {
                PrimordiaAudio.Instance?.PlayUiClick();
                PrimordiaGameController.Instance?.TogglePause();
            });

#if UNITY_EDITOR || DEVELOPMENT_BUILD
            // Overlay de Desarrollador oculto por defecto (exclusivo Editor/Development Build con F12)
            _devOverlayObj = CreateSciFiPanel("DevOverlayPanel", _hudScreen.transform,
                Vector2.zero, Vector2.zero, new Vector2(28f, 120f), new Vector2(676f, 76f),
                out Image devBorder, pivot: Vector2.zero);
            _devOverlayObj.GetComponent<Image>().color = new Color(0.03f, 0.07f, 0.10f, 0.92f);
            devBorder.color = PrimordiaPalette.UiAccentAmber;

            CreateText("DevHeader", _devOverlayObj.transform,
                "DEV [F12] · F1:ResetTut/Disc F2:Enz F3:Duelo F4:Núc F5:Lev F6:Pred F7/8/11:Ev F9/10:+Nvl", 10.5f, FontStyles.Bold, PrimordiaPalette.UiAccentAmber,
                new Vector2(10f, -6f), new Vector2(656f, 18f), TextAlignmentOptions.Left);

            var b1 = CreateSciFiButton("InspectScale1Btn", _devOverlayObj.transform, "[1] ERA I", 12f,
                Vector2.zero, Vector2.zero, new Vector2(10f, 10f), new Vector2(108f, 34f),
                out _, out _inspect1Text);
            b1.onClick.AddListener(() =>
            {
                PrimordiaAudio.Instance?.PlayUiClick();
                PrimordiaGameController.Instance?.InspectScale(1);
            });

            var b2 = CreateSciFiButton("InspectScale2Btn", _devOverlayObj.transform, "[2] ERA II", 12f,
                Vector2.zero, Vector2.zero, new Vector2(124f, 10f), new Vector2(108f, 34f),
                out _, out _inspect2Text);
            b2.onClick.AddListener(() =>
            {
                PrimordiaAudio.Instance?.PlayUiClick();
                PrimordiaGameController.Instance?.InspectScale(2);
            });

            var b3 = CreateSciFiButton("InspectScale3Btn", _devOverlayObj.transform, "[3] ERA III", 12f,
                Vector2.zero, Vector2.zero, new Vector2(238f, 10f), new Vector2(114f, 34f),
                out _, out _inspect3Text);
            b3.onClick.AddListener(() =>
            {
                PrimordiaAudio.Instance?.PlayUiClick();
                PrimordiaGameController.Instance?.InspectScale(3);
            });
            var resetQaBtn = CreateSciFiButton("ResetTutDiscBtn", _devOverlayObj.transform, "RESET TUT/DISC [F1]", 11.5f,
                Vector2.zero, Vector2.zero, new Vector2(358f, 10f), new Vector2(178f, 34f),
                out Image resetQaBorder, out _);
            resetQaBorder.color = PrimordiaPalette.UiAccentAmber;
            resetQaBtn.onClick.AddListener(() => PrimordiaGameController.Instance?.ResetTutorialAndDiscoveriesDebug());
            _devOverlayObj.SetActive(false);
#endif

            // Boton discreto de BICHOPEDIA justo encima en esquina inferior izquierda con indicador de novedad
            var bichoBtn = CreateSciFiButton("BichopediaHudBtn", _hudScreen.transform, LocalizationManager.Format("hud.bichopedia_btn", 1, BiologicalCodex.TotalCount), 13f,
                Vector2.zero, Vector2.zero, new Vector2(28f, 74f), new Vector2(268f, 38f),
                out Image bichoBorder, out _bichopediaHudBtnLabel);
            bichoBorder.color = PrimordiaPalette.UiAccentEmerald;
            bichoBtn.onClick.AddListener(() => PrimordiaGameController.Instance?.OpenBichopedia(false));

            var unreadBadge = CreateSciFiPanel("BichopediaUnreadBadge", bichoBtn.transform,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(8f, 8f), new Vector2(46f, 22f),
                out Image unreadBorder, pivot: new Vector2(1f, 1f));
            unreadBadge.GetComponent<Image>().color = PrimordiaPalette.Hex("#0F2D24", 0.96f);
            unreadBorder.color = PrimordiaPalette.AnomalocarisGold;
            _bichopediaUnreadBadge = unreadBadge;
            _bichopediaUnreadText = CreateText("UnreadCount", unreadBadge.transform, "+1", 11f, FontStyles.Bold, PrimordiaPalette.AnomalocarisGold,
                Vector2.zero, Vector2.zero, TextAlignmentOptions.Center, Vector2.zero, Vector2.one);
            unreadBadge.SetActive(false);

            // 4. Inferior Centro: ASCENDER ERA (cuando se desbloquea) + Micro-glifos diegeticos + Banner Zona Letal
            _expandScaleButton = CreateSciFiButton("ExpandScaleButton", _hudScreen.transform,
                LocalizationManager.Get("hud.ascend_era2"), 17f,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 52f), new Vector2(496f, 54f),
                out _expandBorderImage, out _expandButtonLabel);
            _expandScaleButton.GetComponent<RectTransform>().pivot = new Vector2(0.5f, 0f);
            _expandScaleButton.GetComponent<Image>().color = PrimordiaPalette.UiPanelBgStrong;
            _expandScaleButton.onClick.AddListener(() => PrimordiaGameController.Instance?.TriggerScaleExpansion());
            _expandScaleButton.gameObject.SetActive(false);

            _diegeticDashGlyph = BindLoc(CreateText("DiegeticDashGlyph", _hudScreen.transform, "",
                11f, FontStyles.Bold, PrimordiaPalette.UiAccentEmerald,
                Vector2.zero, new Vector2(96f, 22f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f)), () => LocalizationManager.Get("hud.glyph_dash"));
            _diegeticDashGlyph.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            _diegeticDashGlyph.raycastTarget = false;
            _diegeticDashGlyph.gameObject.SetActive(false);

            _diegeticVortexGlyph = BindLoc(CreateText("DiegeticVortexGlyph", _hudScreen.transform, "",
                11f, FontStyles.Bold, PrimordiaPalette.MedusaMagenta,
                Vector2.zero, new Vector2(110f, 22f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f)), () => LocalizationManager.Get("hud.glyph_vortex"));
            _diegeticVortexGlyph.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            _diegeticVortexGlyph.raycastTarget = false;
            _diegeticVortexGlyph.gameObject.SetActive(false);

            _diegeticLeapGlyph = BindLoc(CreateText("DiegeticLeapGlyph", _hudScreen.transform, "",
                11.5f, FontStyles.Bold, PrimordiaPalette.Hex("#A3E635"),
                Vector2.zero, new Vector2(72f, 22f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f)), () => LocalizationManager.Get("hud.glyph_leap"));
            _diegeticLeapGlyph.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            _diegeticLeapGlyph.raycastTarget = false;
            _diegeticLeapGlyph.gameObject.SetActive(false);

            var lethalBanner = CreateSciFiPanel("LethalZoneBanner", _hudScreen.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -124f), new Vector2(640f, 44f),
                out _lethalBannerBorder, pivot: new Vector2(0.5f, 1f));
            lethalBanner.GetComponent<Image>().color = new Color(0.18f, 0.03f, 0.04f, 0.90f);
            _lethalBannerObj = lethalBanner;
            _lethalBannerText = CreateText("LethalBannerText", lethalBanner.transform,
                LocalizationManager.Get("hud.lethal_era1"), 15f, FontStyles.Bold, Color.white,
                Vector2.zero, Vector2.zero, TextAlignmentOptions.Center, Vector2.zero, Vector2.one);
            SetEdgeOffsets(_lethalBannerText.rectTransform, 14f, 4f, -14f, -4f);
            ConfigureFitText(_lethalBannerText, 11f, 15f);
            lethalBanner.SetActive(false);

            _transitionBannerText = BindLoc(CreateText("TransitionBanner", _hudScreen.transform, "",
                18f, FontStyles.Bold, PrimordiaPalette.UiAccentCyan,
                new Vector2(0f, -176f), new Vector2(540f, 34f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f)), () => LocalizationManager.Get("hud.transition_banner"));
            ConfigureFitText(_transitionBannerText, 13f, 18f);
            _transitionBannerText.rectTransform.pivot = new Vector2(0.5f, 1f);
            _transitionBannerText.gameObject.SetActive(false);

            BuildActiveAbilitiesCluster(_hudScreen.transform);
        }

        private void BuildActiveAbilitiesCluster(Transform hudParent)
        {
            var root = new GameObject("ActiveAbilitiesCluster");
            root.transform.SetParent(hudParent, false);
            _abilityClusterRt = root.AddComponent<RectTransform>();
            _abilityClusterRt.anchorMin = new Vector2(1f, 0f);
            _abilityClusterRt.anchorMax = new Vector2(1f, 0f);
            _abilityClusterRt.pivot = new Vector2(1f, 0f);
            _abilityClusterRt.anchoredPosition = new Vector2(-34f, 34f);
            _abilityClusterRt.sizeDelta = new Vector2(360f, 220f);
            _abilityClusterRootObj = root;

            _abilitySlots.Clear();
            Color dashCol = Color.Lerp(PrimordiaPalette.Hex("#1FFFD5"), PrimordiaPalette.Hex("#6BFFB8"), 0.45f);
            Color vortexCol = Color.Lerp(PrimordiaPalette.Hex("#B06BFF"), PrimordiaPalette.Hex("#3CF2FF"), 0.42f);
            Color leapCol = Color.Lerp(PrimordiaPalette.Hex("#FFD166"), PrimordiaPalette.Hex("#34F5B2"), 0.42f);

            // Disposicion en arco ergonomico (espacio libre a la izquierda para Eras IV-V)
            _abilitySlots.Add(CreateCircularAbilitySlot(
                "AbilityBtn_Dash", 0, new Vector2(-56f, 64f), 84f, dashCol, _iconDashSprite, "hud.glyph_dash",
                () => PlayerOrganismController.Instance?.TriggerDash()));

            _abilitySlots.Add(CreateCircularAbilitySlot(
                "AbilityBtn_Vortex", 1, new Vector2(-164f, 110f), 104f, vortexCol, _iconVortexSprite, "hud.glyph_vortex",
                () => PlayerOrganismController.Instance?.TriggerAbsorptionPulse()));

            _abilitySlots.Add(CreateCircularAbilitySlot(
                "AbilityBtn_Leap", 2, new Vector2(-56f, 186f), 84f, leapCol, _iconLeapSprite, "hud.glyph_leap",
                () => PlayerOrganismController.Instance?.TriggerAmphibiousLeap()));

            // Barra discreta de Impulso Alar sobre el racimo de habilidades (Vuelo Secreto)
            _wingImpulseBarObj = CreateSciFiPanel("WingImpulseBar", hudParent,
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-34f, 286f), new Vector2(228f, 34f),
                out Image wiBorder, pivot: new Vector2(1f, 0f));
            _wingImpulseBarObj.GetComponent<Image>().color = new Color(0.02f, 0.06f, 0.08f, 0.90f);
            wiBorder.color = PrimordiaPalette.AnomalocarisGold;
            _wingImpulseText = CreateText("WingImpulseText", _wingImpulseBarObj.transform,
                LocalizationManager.Get("hud.wing_impulse"), 10.5f, FontStyles.Bold, PrimordiaPalette.AnomalocarisGold,
                new Vector2(10f, -3f), new Vector2(208f, 16f), TextAlignmentOptions.Center);
            ConfigureFitText(_wingImpulseText, 8.5f, 10.5f, wrap: false);
            var wiTrack = CreateRectImage("Track", _wingImpulseBarObj.transform,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 6f), new Vector2(-20f, 7f),
                new Color(0.05f, 0.12f, 0.15f, 0.92f), _solidSprite);
            wiTrack.rectTransform.pivot = new Vector2(0.5f, 0f);
            _wingImpulseFill = CreateRectImage("Fill", wiTrack.transform,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                PrimordiaPalette.AnomalocarisGold, _solidSprite);
            _wingImpulseFill.type = Image.Type.Filled;
            _wingImpulseFill.fillMethod = Image.FillMethod.Horizontal;
            _wingImpulseFill.fillAmount = 1f;
            _wingImpulseBarObj.SetActive(false);

            _abilityClusterRootObj.SetActive(false);
        }

        private AbilitySlotUI CreateCircularAbilitySlot(
            string goName,
            int index,
            Vector2 anchoredPos,
            float diameter,
            Color accent,
            Sprite iconSprite,
            string keyLocId,
            UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject(goName);
            go.transform.SetParent(_abilityClusterRt, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(1f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = new Vector2(diameter, diameter);

            var halo = CreateRectImage("Halo", go.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(diameter + 22f, diameter + 22f),
                new Color(accent.r, accent.g, accent.b, 0.50f), _circleGlowRingSprite);
            halo.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            halo.raycastTarget = false;

            var disc = go.AddComponent<Image>();
            disc.sprite = _circleDiscSprite;
            disc.type = Image.Type.Simple;
            disc.color = new Color(0.043f, 0.071f, 0.094f, 0.72f); // #0B1218 ~72%
            disc.raycastTarget = true;

            var btn = go.AddComponent<Button>();
            btn.targetGraphic = disc;
            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.22f, 1.28f, 1.30f, 1f);
            colors.pressedColor = new Color(0.84f, 0.94f, 0.96f, 1f);
            btn.colors = colors;
            btn.onClick.AddListener(() => onClick?.Invoke());

            float iconSz = diameter * 0.68f;
            var icon = CreateRectImage("Icon", go.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 1f), new Vector2(iconSz, iconSz),
                PrimordiaPalette.Hex("#E8FFFF", 0.94f), iconSprite);
            icon.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            icon.raycastTarget = false;

            var cdOverlay = CreateRectImage("CooldownRadial", go.transform,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                new Color(0.015f, 0.03f, 0.05f, 0.78f), _circleDiscSprite);
            cdOverlay.type = Image.Type.Filled;
            cdOverlay.fillMethod = Image.FillMethod.Radial360;
            cdOverlay.fillOrigin = (int)Image.Origin360.Top;
            cdOverlay.fillClockwise = true;
            cdOverlay.fillAmount = 0f;
            cdOverlay.raycastTarget = false;
            cdOverlay.gameObject.SetActive(false);

            var flash = CreateRectImage("ReadyFlash", go.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(diameter + 26f, diameter + 26f),
                new Color(accent.r, accent.g, accent.b, 0f), _circleGlowRingSprite);
            flash.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            flash.raycastTarget = false;
            flash.gameObject.SetActive(false);

            var cdTxt = CreateText("CooldownText", go.transform, "",
                diameter >= 100f ? 20f : 17.5f, FontStyles.Bold, PrimordiaPalette.Hex("#E8FFFF"),
                Vector2.zero, new Vector2(diameter - 10f, 32f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            ConfigureFitText(cdTxt, 13f, diameter >= 100f ? 20f : 17.5f);
            cdTxt.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            cdTxt.raycastTarget = false;
            cdTxt.gameObject.SetActive(false);

            // Pildora superior discreta de nivel (Nv.X)
            var lvlPill = CreateRectImage("LevelPill", go.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, 6f), new Vector2(54f, 22f),
                new Color(0.03f, 0.06f, 0.09f, 0.86f), _glassPanelSprite);
            lvlPill.type = Image.Type.Sliced;
            lvlPill.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            lvlPill.raycastTarget = false;
            var lvlTxt = CreateText("LevelTxt", lvlPill.transform, LocalizationManager.Format("hud.ability_lvl", 1),
                11f, FontStyles.Bold, Color.Lerp(accent, Color.white, 0.35f),
                Vector2.zero, Vector2.zero, TextAlignmentOptions.Center, Vector2.zero, Vector2.one);
            SetEdgeOffsets(lvlTxt.rectTransform, 3f, 1f, -3f, -1f);
            ConfigureFitText(lvlTxt, 9f, 11f);
            lvlTxt.raycastTarget = false;

            // Pildora inferior compacta de tecla localizada (sin warning TMP ni recortes)
            float keyPillW = keyLocId == "hud.glyph_vortex" ? 104f : (keyLocId == "hud.glyph_dash" ? 74f : 56f);
            var keyPill = CreateRectImage("KeyPill", go.transform,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, -6f), new Vector2(keyPillW, 24f),
                new Color(0.03f, 0.06f, 0.09f, 0.90f), _glassPanelSprite);
            keyPill.type = Image.Type.Sliced;
            keyPill.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            keyPill.raycastTarget = false;
            var keyTxt = BindLoc(CreateText("KeyTxt", keyPill.transform, "",
                11f, FontStyles.Bold, Color.Lerp(accent, Color.white, 0.45f),
                Vector2.zero, Vector2.zero, TextAlignmentOptions.Center, Vector2.zero, Vector2.one),
                () => LocalizationManager.Get(keyLocId));
            SetEdgeOffsets(keyTxt.rectTransform, 6f, 1f, -6f, -1f);
            ConfigureFitText(keyTxt, 7.5f, 11f, wrap: false);
            keyTxt.raycastTarget = false;

            GameObject lockCrossObj = null;
            if (index == 0)
            {
                // Unica X roja nitida superpuesta al icono existente de [SHIFT] cuando esta bloqueado en zona toxica sin Resistencia 1/5
                lockCrossObj = new GameObject("LockCross", typeof(RectTransform));
                lockCrossObj.transform.SetParent(go.transform, false);
                var lcRt = lockCrossObj.GetComponent<RectTransform>();
                lcRt.anchorMin = new Vector2(0.5f, 0.5f);
                lcRt.anchorMax = new Vector2(0.5f, 0.5f);
                lcRt.pivot = new Vector2(0.5f, 0.5f);
                lcRt.anchoredPosition = new Vector2(0f, 1f);
                lcRt.sizeDelta = new Vector2(diameter, diameter);
                Color crossCol = PrimordiaPalette.Hex("#FF3B3B", 0.96f);
                float barLen = diameter * 0.62f;
                for (int b = 0; b < 2; b++)
                {
                    var bar = CreateRectImage(b == 0 ? "CrossBarA" : "CrossBarB", lockCrossObj.transform,
                        new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(barLen, 6.5f),
                        crossCol, _solidSprite);
                    bar.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                    bar.rectTransform.localRotation = Quaternion.Euler(0f, 0f, b == 0 ? 45f : -45f);
                    bar.raycastTarget = false;
                    var outl = bar.gameObject.AddComponent<Outline>();
                    outl.effectColor = new Color(0.05f, 0.01f, 0.01f, 0.90f);
                    outl.effectDistance = new Vector2(1.5f, -1.5f);
                }
                lockCrossObj.SetActive(false);
            }

            return new AbilitySlotUI
            {
                index = index,
                rootObj = go,
                rootRt = rt,
                button = btn,
                haloImage = halo,
                discImage = disc,
                iconImage = icon,
                cooldownFillImage = cdOverlay,
                readyFlashImage = flash,
                cooldownText = cdTxt,
                keyText = keyTxt,
                keyPillRt = keyPill.rectTransform,
                levelText = lvlTxt,
                lockCrossObj = lockCrossObj,
                accentColor = accent,
                baseScale = 1f,
                flashTimer = 0f,
                prevReady = 1f
            };
        }

        private void UpdateActiveAbilitiesCluster()
        {
            if (_abilityClusterRootObj == null) return;

            PrimordiaGameController ctrl = PrimordiaGameController.Instance;
            PlayerOrganismController player = PlayerOrganismController.Instance;
            TutorialDirector tut = TutorialDirector.Instance;
            bool playing = ctrl == null || ctrl.Mode == PrimordiaMode.Playing;
            bool allowTutorial = tut == null || !tut.IsTutorialActive || tut.AllowDashAbilityInHud;
            bool clusterVisible = playing && allowTutorial && player != null && !player.IsRespawning;

            if (_abilityClusterRootObj.activeSelf != clusterVisible)
                _abilityClusterRootObj.SetActive(clusterVisible);
            if (!clusterVisible) return;

            bool tutActive = tut != null && tut.IsTutorialActive;
            float uDt = Time.unscaledDeltaTime;

            for (int i = 0; i < _abilitySlots.Count; i++)
            {
                AbilitySlotUI slot = _abilitySlots[i];
                bool showSlot = slot.index switch
                {
                    0 => true,
                    1 => !tutActive && player.IsVortexUnlocked,
                    2 => !tutActive && player.IsLeapUnlocked,
                    _ => false
                };

                if (slot.rootObj.activeSelf != showSlot)
                    slot.rootObj.SetActive(showSlot);
                if (!showSlot) continue;

                float cdRem;
                float ready01;
                int abilityLvl;
                if (slot.index == 0)
                {
                    cdRem = player.DashCooldownRemaining;
                    ready01 = player.DashReadyNormalized;
                    abilityLvl = player.DashAbilityLevel;
                }
                else if (slot.index == 1)
                {
                    cdRem = player.PulseCooldownRemaining;
                    ready01 = player.PulseReadyNormalized;
                    abilityLvl = player.VortexAbilityLevel;
                }
                else
                {
                    cdRem = player.LeapCooldownRemaining;
                    ready01 = player.LeapReadyNormalized;
                    abilityLvl = player.LeapAbilityLevel;
                }

                string curLang = LocalizationManager.CurrentLanguageCode;
                if (slot.levelText != null && (slot.lastAbilityLevel != abilityLvl || !string.Equals(curLang, slot.lastLang, System.StringComparison.Ordinal)))
                {
                    slot.lastAbilityLevel = abilityLvl;
                    slot.lastLang = curLang;
                    slot.levelText.text = LocalizationManager.Format("hud.ability_lvl", abilityLvl);
                }

                bool dashBlocked = slot.index == 0 && player.IsDashBlockedByToxicZone;
                if (slot.lockCrossObj != null && slot.lockCrossObj.activeSelf != dashBlocked)
                    slot.lockCrossObj.SetActive(dashBlocked);

                bool venomMode = slot.index == 1 && player.IsVenomCloudMode;
                EvolutionBranch e2Branch = PlayerOrganismController.ResolveEra2SpacePathway(EconomyManager.Instance);
                EvolutionBranch e3Branch = PlayerOrganismController.ResolveEra3Pathway(EconomyManager.Instance);
                EvolutionBranch activeSpaceBranch = venomMode ? e3Branch : e2Branch;
                Color slotAccent;
                if (dashBlocked)
                    slotAccent = PrimordiaPalette.Hex("#D9534F");
                else if (slot.index == 1)
                    slotAccent = activeSpaceBranch switch
                    {
                        EvolutionBranch.Seismic => PrimordiaPalette.Hex("#D9534F"),
                        EvolutionBranch.TechRadioactive => Color.Lerp(PrimordiaPalette.Hex("#6BFF38"), PrimordiaPalette.Hex("#38E8FF"), venomMode ? 0.25f : 0f),
                        _ => PrimordiaPalette.Hex("#1FE0D4")
                    };
                else
                    slotAccent = slot.accentColor;

                if (slot.iconImage != null && slot.index == 1)
                {
                    Sprite desired = activeSpaceBranch switch
                    {
                        EvolutionBranch.Seismic => _iconSpineVolleySprite != null ? _iconSpineVolleySprite : _iconVortexSprite,
                        EvolutionBranch.TechRadioactive => _iconElectrolyticSprite != null ? _iconElectrolyticSprite : _iconVortexSprite,
                        _ => _iconVortexSprite
                    };
                    if (slot.iconImage.sprite != desired)
                        slot.iconImage.sprite = desired;
                }

                if (slot.prevReady < 0.99f && ready01 >= 0.99f)
                    slot.flashTimer = 0.35f;
                slot.prevReady = ready01;

                bool onCooldown = cdRem > 0.05f && ready01 < 0.99f;
                if (slot.cooldownFillImage != null)
                {
                    if (slot.cooldownFillImage.gameObject.activeSelf != onCooldown)
                        slot.cooldownFillImage.gameObject.SetActive(onCooldown);
                    if (onCooldown)
                        slot.cooldownFillImage.fillAmount = 1f - ready01;
                }

                if (slot.cooldownText != null)
                {
                    if (slot.cooldownText.gameObject.activeSelf != onCooldown)
                        slot.cooldownText.gameObject.SetActive(onCooldown);
                    if (onCooldown)
                    {
                        int cdTenths = Mathf.RoundToInt(cdRem * 10f);
                        if (slot.lastCooldownTenths != cdTenths)
                        {
                            slot.lastCooldownTenths = cdTenths;
                            slot.cooldownText.text = string.Format(CultureInfo.InvariantCulture, "{0:0.0}s", cdTenths * 0.1f);
                        }
                    }
                    else
                    {
                        slot.lastCooldownTenths = -1;
                    }
                }

                if (slot.iconImage != null)
                    slot.iconImage.color = dashBlocked
                        ? new Color(0.85f, 0.35f, 0.35f, 0.42f)
                        : (onCooldown
                            ? PrimordiaPalette.Hex("#E8FFFF", 0.38f)
                            : (venomMode ? PrimordiaPalette.Hex("#D9FFD0", 0.96f) : PrimordiaPalette.Hex("#E8FFFF", 0.95f)));

                if (slot.levelText != null)
                    slot.levelText.color = Color.Lerp(slotAccent, Color.white, 0.35f);
                if (slot.keyText != null)
                {
                    slot.keyText.color = Color.Lerp(slotAccent, Color.white, 0.45f);
                    if (slot.index == 2)
                    {
                        bool canFlyNow = EconomyManager.Instance != null && EconomyManager.Instance.SecretFlightUnlocked
                            && ScaleSpaceManager.Instance != null && ScaleSpaceManager.Instance.ActiveScaleIndex >= 3;
                        string wantTxt = LocalizationManager.Get(canFlyNow ? "hud.glyph_leap_fly" : "hud.glyph_leap");
                        if (slot.keyText.text != wantTxt) slot.keyText.text = wantTxt;
                        if (slot.keyPillRt != null)
                            slot.keyPillRt.sizeDelta = new Vector2(canFlyNow ? 116f : 56f, 24f);
                    }
                }

                if (slot.haloImage != null)
                {
                    float idlePulse = 0.44f + 0.14f * Mathf.Sin(Time.unscaledTime * 3.0f + slot.index * 1.3f);
                    slot.haloImage.color = new Color(slotAccent.r, slotAccent.g, slotAccent.b,
                        onCooldown ? 0.14f : idlePulse);
                }

                if (slot.flashTimer > 0f)
                {
                    slot.flashTimer = Mathf.Max(0f, slot.flashTimer - uDt);
                    float u = slot.flashTimer / 0.35f;
                    float wave = Mathf.Sin(u * Mathf.PI);
                    if (slot.readyFlashImage != null)
                    {
                        if (!slot.readyFlashImage.gameObject.activeSelf)
                            slot.readyFlashImage.gameObject.SetActive(true);
                        slot.readyFlashImage.color = new Color(slotAccent.r, slotAccent.g, slotAccent.b, wave * 0.78f);
                    }
                    if (slot.rootRt != null)
                        slot.rootRt.localScale = Vector3.one * (1f + 0.09f * wave);
                }
                else
                {
                    if (slot.readyFlashImage != null && slot.readyFlashImage.gameObject.activeSelf)
                        slot.readyFlashImage.gameObject.SetActive(false);
                    if (slot.rootRt != null)
                        slot.rootRt.localScale = Vector3.one;
                }
            }
        }

        private void EnforceTutorialPersistence()
        {
            if (_tutorialPanelObj == null) return;
            TutorialDirector tut = TutorialDirector.Instance;
            PrimordiaMode mode = PrimordiaGameController.Instance != null ? PrimordiaGameController.Instance.Mode : PrimordiaMode.Playing;
            bool shouldShow = tut != null && tut.IsTutorialActive
                && (mode == PrimordiaMode.Playing || mode == PrimordiaMode.LevelUpChoice);
            if (_tutorialPanelObj.activeSelf != shouldShow)
                _tutorialPanelObj.SetActive(shouldShow);
            if (shouldShow && _tutorialCanvasGroup != null)
                _tutorialCanvasGroup.alpha = 1f;
        }

        private void BuildLevelUpScreen(Transform parent)
        {
            _levelUpScreen = CreateFullscreenLayer("LevelUpChoiceScreen", parent);
            var dim = _levelUpScreen.AddComponent<Image>();
            dim.sprite = _solidSprite;
            dim.color = new Color(0.01f, 0.03f, 0.05f, 0.80f);

            var modal = CreateSciFiPanel("LevelUpModal", _levelUpScreen.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(980f, 474f),
                out Image modalBorder, pivot: new Vector2(0.5f, 0.5f));
            modal.GetComponent<Image>().color = PrimordiaPalette.UiPanelBgStrong;
            modalBorder.color = PrimordiaPalette.UiAccentCyan;

            _levelUpTitleText = CreateText("LevelUpTitle", modal.transform, string.Empty,
                26f, FontStyles.Bold, PrimordiaPalette.AnomalocarisGold,
                new Vector2(0f, -18f), new Vector2(760f, 32f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f));
            ConfigureFitText(_levelUpTitleText, 20f, 26f);
            _levelUpTitleText.rectTransform.pivot = new Vector2(0.5f, 1f);

            _levelUpQueueBadgeText = CreateText("LevelUpQueueBadge", modal.transform,
                string.Empty, 14f, FontStyles.Bold, PrimordiaPalette.AnomalocarisGold,
                new Vector2(0f, -52f), new Vector2(420f, 20f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f));
            ConfigureFitText(_levelUpQueueBadgeText, 11f, 14f);
            _levelUpQueueBadgeText.rectTransform.pivot = new Vector2(0.5f, 1f);
            _levelUpQueueBadgeText.gameObject.SetActive(false);

            _levelUpCards.Clear();
            float[] xOffsets = { -312f, 0f, 312f };
            for (int i = 0; i < 3; i++)
            {
                var cardGo = CreateSciFiPanel($"PassiveCard_{i}", modal.transform,
                    new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(xOffsets[i], -80f), new Vector2(292f, 268f),
                    out Image cBorder, pivot: new Vector2(0.5f, 1f));
                cardGo.GetComponent<Image>().color = new Color(0.03f, 0.08f, 0.12f, 0.96f);
                var cardGroup = cardGo.AddComponent<CanvasGroup>();

                var cardBtn = cardGo.AddComponent<Button>();
                var cbColors = cardBtn.colors;
                cbColors.normalColor = Color.white;
                cbColors.highlightedColor = new Color(1.18f, 1.32f, 1.38f, 1f);
                cbColors.pressedColor = new Color(0.85f, 0.95f, 1f, 1f);
                cardBtn.colors = cbColors;

                int captured = i;
                cardBtn.onClick.AddListener(() => SelectLevelUpCard(captured));

                var pathwayBg = CreateRectImage("PathwayTagBg", cardGo.transform,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(14f, -12f), new Vector2(126f, 22f),
                    new Color(0.06f, 0.18f, 0.22f, 0.94f), _solidSprite);
                pathwayBg.rectTransform.pivot = new Vector2(0f, 1f);
                pathwayBg.raycastTarget = false;
                var pathwayTxt = CreateText("PathwayTagTxt", pathwayBg.transform, string.Empty, 10.5f, FontStyles.Bold, Color.white,
                    Vector2.zero, Vector2.zero, TextAlignmentOptions.Center, Vector2.zero, Vector2.one);
                SetEdgeOffsets(pathwayTxt.rectTransform, 6f, 1f, -6f, -1f);
                ConfigureFitText(pathwayTxt, 8.5f, 10.5f, wrap: false, ellipsis: true);

                var lvlTxt = CreateText("CardLevel", cardGo.transform, string.Empty, 13.5f, FontStyles.Bold, PrimordiaPalette.UiAccentEmerald,
                    new Vector2(-14f, -12f), new Vector2(120f, 22f), TextAlignmentOptions.Right,
                    new Vector2(1f, 1f), new Vector2(1f, 1f));
                ConfigureFitText(lvlTxt, 10.5f, 13.5f);
                lvlTxt.rectTransform.pivot = new Vector2(1f, 1f);

                var titleTxt = CreateText("CardTitle", cardGo.transform, string.Empty, 18.5f, FontStyles.Bold, PrimordiaPalette.UiTextPrimary,
                    new Vector2(16f, -44f), new Vector2(260f, 48f), TextAlignmentOptions.Center);
                ConfigureFitText(titleTxt, 13f, 18.5f, wrap: true);

                var descTxt = CreateText("CardDesc", cardGo.transform, string.Empty, 14f, FontStyles.Normal, PrimordiaPalette.UiTextSecondary,
                    new Vector2(16f, -100f), new Vector2(260f, 54f), TextAlignmentOptions.Center);
                ConfigureFitText(descTxt, 11.5f, 14f, wrap: true);

                var effTxt = CreateText("CardEffect", cardGo.transform, string.Empty, 15.5f, FontStyles.Bold, PrimordiaPalette.AnomalocarisGold,
                    new Vector2(14f, -166f), new Vector2(264f, 36f), TextAlignmentOptions.Center);
                ConfigureFitText(effTxt, 11.5f, 15.5f, wrap: true);

                var pickHint = CreateRectImage("PickHintBg", cardGo.transform,
                    new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(236f, 32f),
                    new Color(0.08f, 0.22f, 0.28f, 0.90f), _glassPanelSprite);
                pickHint.type = Image.Type.Sliced;
                pickHint.rectTransform.pivot = new Vector2(0.5f, 0f);
                int hintIdx = i + 1;
                var pickHintLbl = BindLoc(CreateText("PickHintLbl", pickHint.transform, "", 13f, FontStyles.Bold, PrimordiaPalette.UiTextPrimary,
                    Vector2.zero, Vector2.zero, TextAlignmentOptions.Center, Vector2.zero, Vector2.one),
                    () => LocalizationManager.Format("levelup.pick_hint", hintIdx));
                ConfigureFitText(pickHintLbl, 10f, 13f);

                _levelUpCards.Add(new LevelUpCardUI
                {
                    go = cardGo,
                    rectTransform = cardGo.GetComponent<RectTransform>(),
                    canvasGroup = cardGroup,
                    button = cardBtn,
                    borderImage = cBorder,
                    pathwayTagBg = pathwayBg,
                    pathwayTagText = pathwayTxt,
                    keyBadgeText = null,
                    titleText = titleTxt,
                    levelText = lvlTxt,
                    descText = descTxt,
                    effectText = effTxt
                });
            }

            _levelUpAffinityBarText = CreateText("LevelUpAffinityBar", modal.transform, string.Empty,
                13.5f, FontStyles.Bold, Color.white,
                new Vector2(0f, 70f), new Vector2(880f, 24f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f));
            _levelUpAffinityBarText.rectTransform.pivot = new Vector2(0.5f, 0f);
            _levelUpAffinityBarText.richText = true;
            ConfigureFitText(_levelUpAffinityBarText, 10.5f, 13.5f, wrap: false);

            // Boton DECIDIR LUEGO [TAB] limpio sin barra lateral vertical artefacto
            var deferBtn = CreateSciFiButton("DeferChoiceBtn", modal.transform,
                LocalizationManager.Get("levelup.defer"), 14f,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 18f), new Vector2(290f, 44f),
                out Image deferBorder, out TextMeshProUGUI deferLbl);
            BindLoc(deferLbl, () => LocalizationManager.Get("levelup.defer"));
            deferBtn.GetComponent<RectTransform>().pivot = new Vector2(0.5f, 0f);
            deferBorder.gameObject.SetActive(false);
            var deferOutline = CreateRectImage("DeferFullOutline", deferBtn.transform,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                new Color(0.24f, 0.78f, 0.86f, 0.65f), _borderSprite);
            deferOutline.type = Image.Type.Sliced;
            deferOutline.raycastTarget = false;
            deferBtn.onClick.AddListener(() => PrimordiaGameController.Instance?.DeferLevelUpChoice());

            _levelUpScreen.SetActive(false);
        }

        private void PopulateLevelUpModal()
        {
            EconomyManager eco = EconomyManager.Instance;
            if (eco == null || _levelUpScreen == null) return;

            if (_levelUpTitleText != null)
                _levelUpTitleText.text = LocalizationManager.Format("levelup.title", eco.DisplayLevel);

            bool showPendingBadge = eco.PendingSkillPoints >= 2;
            if (_levelUpQueueBadgeText != null)
            {
                _levelUpQueueBadgeText.gameObject.SetActive(showPendingBadge);
                if (showPendingBadge)
                {
                    _levelUpQueueBadgeText.text = LocalizationManager.Format("levelup.pending", eco.PendingSkillPoints);
                    _levelUpQueueBadgeText.color = PrimordiaPalette.AnomalocarisGold;
                }
            }

            List<LevelUpOffer> offers = eco.GetOrRollPendingOffers(3);
            _currentCardOffers.Clear();
            _currentCardOffers.AddRange(offers);

            if (_currentCardOffers.Count == 0)
            {
                for (int i = 0; i < _levelUpCards.Count; i++)
                    _levelUpCards[i].go.SetActive(false);
                PrimordiaGameController.Instance?.CompleteLevelUpChoice();
                return;
            }

            float cardY = showPendingBadge ? -82f : -68f;
            int count = Mathf.Min(_currentCardOffers.Count, _levelUpCards.Count);
            float[] xLayout = count == 1
                ? new[] { 0f }
                : (count == 2 ? new[] { -164f, 164f } : new[] { -312f, 0f, 312f });

            for (int i = 0; i < _levelUpCards.Count; i++)
            {
                LevelUpCardUI card = _levelUpCards[i];
                bool hasChoice = i < count;
                card.go.SetActive(hasChoice);
                if (!hasChoice) continue;

                card.rectTransform.anchoredPosition = new Vector2(xLayout[i], cardY);
                LevelUpOffer offer = _currentCardOffers[i];
                Color accent = offer.AccentColor;
                card.borderImage.color = accent;
                if (card.pathwayTagBg != null)
                {
                    Color tagBg = Color.Lerp(new Color(0.02f, 0.04f, 0.06f, 1f), accent, 0.28f);
                    card.pathwayTagBg.color = new Color(tagBg.r, tagBg.g, tagBg.b, 0.96f);
                }
                if (card.pathwayTagText != null)
                {
                    card.pathwayTagText.text = GetPathCompactBadge(offer.Pathway);
                    card.pathwayTagText.color = Color.Lerp(accent, Color.white, 0.42f);
                }
                if (card.keyBadgeText != null) card.keyBadgeText.color = accent;
                card.titleText.text = offer.Title.ToUpperInvariant();
                card.titleText.color = Color.Lerp(accent, Color.white, 0.30f);
                card.levelText.text = offer.LevelTag;
                card.levelText.color = Color.Lerp(accent, Color.white, 0.50f);
                card.descText.text = offer.Description;
                card.effectText.text = offer.EffectSummary;
                card.effectText.color = Color.Lerp(accent, Color.white, 0.55f);
            }

            if (_levelUpAffinityBarText != null)
            {
                _levelUpAffinityBarText.text = LocalizationManager.Format(
                    "levelup.affinity_bar",
                    eco.SymbioticAffinity,
                    eco.SeismicAffinity,
                    eco.TechRadAffinity);
            }
        }

        public void SelectLevelUpCard(int index)
        {
            if (index < 0 || index >= _currentCardOffers.Count) return;
            LevelUpOffer offer = _currentCardOffers[index];
            if (offer == null) return;
            EconomyManager eco = EconomyManager.Instance;
            if (eco != null && eco.TrySpendSkillPointOnOffer(offer))
            {
                AdvanceLevelUpQueueOrResume(eco);
            }
        }

        private void AdvanceLevelUpQueueOrResume(EconomyManager eco)
        {
            PrimordiaAudio.Instance?.PlayMutationChord();
            PrimordiaGameController.Instance?.CompleteLevelUpChoice();
            if (eco != null && eco.HasPendingSkillPoints && PrimordiaGameController.Instance != null && PrimordiaGameController.Instance.Mode == PrimordiaMode.LevelUpChoice)
            {
                _modalSwapAnimTimer = 0.14f;
                PopulateLevelUpModal();
            }
        }

        private void BuildMutagenicChoiceScreen(Transform parent)
        {
            _mutagenicChoiceScreen = CreateFullscreenLayer("MutagenicChoiceScreen", parent);
            var dim = _mutagenicChoiceScreen.AddComponent<Image>();
            dim.sprite = _solidSprite;
            dim.color = new Color(0.02f, 0.01f, 0.05f, 0.80f);

            var modal = CreateSciFiPanel("MutagenicChoiceModal", _mutagenicChoiceScreen.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(980f, 394f),
                out Image modalBorder, pivot: new Vector2(0.5f, 0.5f));
            modal.GetComponent<Image>().color = PrimordiaPalette.UiPanelBgStrong;
            modalBorder.color = PrimordiaPalette.MedusaMagenta;

            var title = CreateText("MutagenicTitle", modal.transform, "",
                26f, FontStyles.Bold, PrimordiaPalette.AnomalocarisGold,
                new Vector2(0f, -22f), new Vector2(900f, 36f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f));
            _mutagenicTitleText = title;
            ConfigureFitText(title, 19f, 26f);
            title.rectTransform.pivot = new Vector2(0.5f, 1f);

            // Card 1: Impulso
            _mutDashCardObj = CreateSciFiPanel("MutDashCard", modal.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-304f, -76f), new Vector2(288f, 276f),
                out _mutDashAccent, pivot: new Vector2(0.5f, 1f));
            _mutDashCardObj.GetComponent<Image>().color = new Color(0.03f, 0.09f, 0.12f, 0.96f);
            _mutDashAccent.color = PrimordiaPalette.UiAccentEmerald;
            var dashBtn = _mutDashCardObj.AddComponent<Button>();
            dashBtn.onClick.AddListener(() => SelectMutagenicCard(0));

            _mutDashLevelText = CreateText("Lvl", _mutDashCardObj.transform, string.Empty, 14.5f, FontStyles.Bold, PrimordiaPalette.UiAccentEmerald,
                new Vector2(-16f, -14f), new Vector2(180f, 24f), TextAlignmentOptions.Right, new Vector2(1f, 1f), new Vector2(1f, 1f));
            ConfigureFitText(_mutDashLevelText, 11.5f, 14.5f);
            _mutDashLevelText.rectTransform.pivot = new Vector2(1f, 1f);
            var dashNameTxt = CreateText("Name", _mutDashCardObj.transform, "", 17.5f, FontStyles.Bold, PrimordiaPalette.UiTextPrimary,
                new Vector2(14f, -44f), new Vector2(260f, 54f), TextAlignmentOptions.Center);
            _mutDashNameText = dashNameTxt;
            ConfigureFitText(dashNameTxt, 13f, 17.5f, wrap: true);
            _mutDashDescText = CreateText("Desc", _mutDashCardObj.transform, "", 13.5f, FontStyles.Normal, PrimordiaPalette.UiTextSecondary,
                new Vector2(16f, -104f), new Vector2(256f, 110f), TextAlignmentOptions.TopLeft);
            ConfigureFitText(_mutDashDescText, 11f, 13.5f, wrap: true);
            var dashHint = CreateRectImage("Hint", _mutDashCardObj.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(236f, 34f),
                new Color(0.07f, 0.24f, 0.22f, 0.92f), _glassPanelSprite);
            dashHint.type = Image.Type.Sliced;
            dashHint.rectTransform.pivot = new Vector2(0.5f, 0f);
            var dashHintLbl = CreateText("HintLbl", dashHint.transform, "", 12.5f, FontStyles.Bold, PrimordiaPalette.UiTextPrimary,
                Vector2.zero, Vector2.zero, TextAlignmentOptions.Center, Vector2.zero, Vector2.one);
            _mutDashHintLabel = dashHintLbl;
            ConfigureFitText(dashHintLbl, 10f, 12.5f);

            // Card 2: Vortice
            _mutVortexCardObj = CreateSciFiPanel("MutVortexCard", modal.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -76f), new Vector2(288f, 276f),
                out _mutVortexAccent, pivot: new Vector2(0.5f, 1f));
            _mutVortexCardObj.GetComponent<Image>().color = new Color(0.08f, 0.04f, 0.12f, 0.96f);
            _mutVortexAccent.color = PrimordiaPalette.MedusaMagenta;
            var vortexBtn = _mutVortexCardObj.AddComponent<Button>();
            vortexBtn.onClick.AddListener(() => SelectMutagenicCard(1));

            _mutVortexLevelText = CreateText("Lvl", _mutVortexCardObj.transform, string.Empty, 14.5f, FontStyles.Bold, PrimordiaPalette.MedusaMagenta,
                new Vector2(-16f, -14f), new Vector2(180f, 24f), TextAlignmentOptions.Right, new Vector2(1f, 1f), new Vector2(1f, 1f));
            ConfigureFitText(_mutVortexLevelText, 11.5f, 14.5f);
            _mutVortexLevelText.rectTransform.pivot = new Vector2(1f, 1f);
            _mutVortexNameText = CreateText("Name", _mutVortexCardObj.transform, "", 17.5f, FontStyles.Bold, PrimordiaPalette.UiTextPrimary,
                new Vector2(14f, -44f), new Vector2(260f, 54f), TextAlignmentOptions.Center);
            ConfigureFitText(_mutVortexNameText, 13f, 17.5f, wrap: true);
            _mutVortexDescText = CreateText("Desc", _mutVortexCardObj.transform, "", 13.5f, FontStyles.Normal, PrimordiaPalette.UiTextSecondary,
                new Vector2(16f, -104f), new Vector2(256f, 110f), TextAlignmentOptions.TopLeft);
            ConfigureFitText(_mutVortexDescText, 11f, 13.5f, wrap: true);
            _mutVortexHintImg = CreateRectImage("Hint", _mutVortexCardObj.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(236f, 34f),
                new Color(0.24f, 0.08f, 0.28f, 0.92f), _glassPanelSprite);
            _mutVortexHintImg.type = Image.Type.Sliced;
            _mutVortexHintImg.rectTransform.pivot = new Vector2(0.5f, 0f);
            _mutVortexHintLabel = CreateText("HintLbl", _mutVortexHintImg.transform, "", 12.5f, FontStyles.Bold, PrimordiaPalette.UiTextPrimary,
                Vector2.zero, Vector2.zero, TextAlignmentOptions.Center, Vector2.zero, Vector2.one);
            ConfigureFitText(_mutVortexHintLabel, 10f, 12.5f);

            // Card 3: Salto Sismico (Era III)
            _mutLeapCardObj = CreateSciFiPanel("MutLeapCard", modal.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(304f, -76f), new Vector2(288f, 276f),
                out _mutLeapAccent, pivot: new Vector2(0.5f, 1f));
            _mutLeapCardObj.GetComponent<Image>().color = new Color(0.05f, 0.10f, 0.05f, 0.96f);
            _mutLeapAccent.color = PrimordiaPalette.Hex("#84CC16");
            var leapBtn = _mutLeapCardObj.AddComponent<Button>();
            leapBtn.onClick.AddListener(() => SelectMutagenicCard(2));

            _mutLeapLevelText = CreateText("Lvl", _mutLeapCardObj.transform, string.Empty, 14.5f, FontStyles.Bold, PrimordiaPalette.Hex("#A3E635"),
                new Vector2(-16f, -14f), new Vector2(180f, 24f), TextAlignmentOptions.Right, new Vector2(1f, 1f), new Vector2(1f, 1f));
            ConfigureFitText(_mutLeapLevelText, 11.5f, 14.5f);
            _mutLeapLevelText.rectTransform.pivot = new Vector2(1f, 1f);
            var leapNameTxt = BindLoc(CreateText("Name", _mutLeapCardObj.transform, "", 17.5f, FontStyles.Bold, PrimordiaPalette.UiTextPrimary,
                new Vector2(14f, -44f), new Vector2(260f, 54f), TextAlignmentOptions.Center), () => LocalizationManager.Get("mutagenic.leap_title"));
            ConfigureFitText(leapNameTxt, 13f, 17.5f, wrap: true);
            _mutLeapDescText = CreateText("Desc", _mutLeapCardObj.transform, "", 13.5f, FontStyles.Normal, PrimordiaPalette.UiTextSecondary,
                new Vector2(16f, -104f), new Vector2(256f, 110f), TextAlignmentOptions.TopLeft);
            ConfigureFitText(_mutLeapDescText, 11f, 13.5f, wrap: true);
            var leapHint = CreateRectImage("Hint", _mutLeapCardObj.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(236f, 34f),
                new Color(0.14f, 0.24f, 0.06f, 0.92f), _glassPanelSprite);
            leapHint.type = Image.Type.Sliced;
            leapHint.rectTransform.pivot = new Vector2(0.5f, 0f);
            var leapHintLbl = BindLoc(CreateText("HintLbl", leapHint.transform, "", 12.5f, FontStyles.Bold, PrimordiaPalette.UiTextPrimary,
                Vector2.zero, Vector2.zero, TextAlignmentOptions.Center, Vector2.zero, Vector2.one), () => LocalizationManager.Get("mutagenic.leap_hint"));
            ConfigureFitText(leapHintLbl, 10f, 12.5f);

            _mutagenicChoiceScreen.SetActive(false);
        }

        private static void EnsureMutagenicCardInteractive(GameObject cardObj, bool visible)
        {
            if (cardObj == null) return;
            cardObj.SetActive(visible);
            if (!visible) return;
            cardObj.transform.localScale = Vector3.one;
            if (cardObj.TryGetComponent<CanvasGroup>(out var cg))
            {
                cg.alpha = 1f;
                cg.interactable = true;
                cg.blocksRaycasts = true;
            }
            if (cardObj.TryGetComponent<Button>(out var btn))
                btn.interactable = true;
        }

        private static bool IsCardActiveAndInteractive(GameObject cardObj)
        {
            return cardObj != null && cardObj.activeSelf &&
                cardObj.TryGetComponent<Button>(out var btn) && btn.interactable;
        }

        private void VerifyMutagenicChoiceFailsafe()
        {
            int activeButtons = 0;
            if (IsCardActiveAndInteractive(_mutDashCardObj)) activeButtons++;
            if (IsCardActiveAndInteractive(_mutVortexCardObj)) activeButtons++;
            if (IsCardActiveAndInteractive(_mutLeapCardObj)) activeButtons++;

            if (activeButtons > 0) return;

            EconomyManager eco = EconomyManager.Instance;
            if (eco != null)
            {
                int single = eco.SingleEligibleMutagenicAbilityIndex;
                if (single == 0) eco.GrantMutagenicDashUpgrade();
                else if (single == 1) eco.GrantMutagenicVortexUpgrade();
                else if (single == 2) eco.GrantMutagenicLeapUpgrade();
                else if (eco.EligibleMutagenicAbilityCount <= 0)
                {
                    eco.ActivateMutagenicFrenzy();
                    PrimordiaAudio.Instance?.PlayMutagenicFrenzyStart();
                }
            }
            PrimordiaGameController.Instance?.CompleteMutagenicChoice();
        }

        private void PopulateMutagenicChoiceModal()
        {
            EconomyManager eco = EconomyManager.Instance;
            if (eco == null) return;

            bool showDash = eco.CanMutagenicUpgradeDash;
            bool showVortex = eco.CanMutagenicUpgradeVortex;
            bool showLeap = eco.CanMutagenicUpgradeLeap;

            EnsureMutagenicCardInteractive(_mutDashCardObj, showDash);
            EnsureMutagenicCardInteractive(_mutVortexCardObj, showVortex);
            EnsureMutagenicCardInteractive(_mutLeapCardObj, showLeap);

            var visibleCards = new List<RectTransform>(3);
            if (showDash && _mutDashCardObj != null) visibleCards.Add(_mutDashCardObj.GetComponent<RectTransform>());
            if (showVortex && _mutVortexCardObj != null) visibleCards.Add(_mutVortexCardObj.GetComponent<RectTransform>());
            if (showLeap && _mutLeapCardObj != null) visibleCards.Add(_mutLeapCardObj.GetComponent<RectTransform>());

            float spacing = 304f;
            float startX = -0.5f * (visibleCards.Count - 1) * spacing;
            for (int i = 0; i < visibleCards.Count; i++)
                visibleCards[i].anchoredPosition = new Vector2(startX + i * spacing, -76f);

            if (_mutDashLevelText != null)
                _mutDashLevelText.text = LocalizationManager.Format("levelup.level_target", eco.DashAbilityLevel + 1, EconomyManager.MaxAbilityLevel);
            if (_mutDashDescText != null)
                _mutDashDescText.text = LocalizationManager.Get(eco.DashAbilityLevel >= 3 ? "mutagenic.dash_desc_high" : "mutagenic.dash_desc_low");
            bool era3Venom = ScaleSpaceManager.Instance != null && ScaleSpaceManager.Instance.ActiveScaleIndex >= 3;
            EvolutionBranch spaceBranch = era3Venom
                ? PlayerOrganismController.ResolveEra3Pathway(eco)
                : PlayerOrganismController.ResolveEra2SpacePathway(eco);
            string mutSuf = spaceBranch switch
            {
                EvolutionBranch.Seismic => "sei",
                EvolutionBranch.TechRadioactive => "bio",
                _ => "sym"
            };
            string spaceKeyPrefix = era3Venom ? $"mutagenic.e3_{mutSuf}" : $"mutagenic.space_{mutSuf}";
            if (_mutagenicTitleText != null)
                _mutagenicTitleText.text = LocalizationManager.Get(era3Venom ? "mutagenic.title_e3" : "mutagenic.title");
            if (_mutDashNameText != null)
                _mutDashNameText.text = LocalizationManager.Get(era3Venom ? "mutagenic.dash_title_e3" : "mutagenic.dash_title");
            if (_mutDashHintLabel != null)
                _mutDashHintLabel.text = LocalizationManager.Get(era3Venom ? "mutagenic.dash_hint_e3" : "mutagenic.dash_hint");
            Color spaceCol = spaceBranch switch
            {
                EvolutionBranch.Seismic => PrimordiaPalette.Hex("#D9534F"),
                EvolutionBranch.TechRadioactive => PrimordiaPalette.Hex("#6BFF38"),
                _ => PrimordiaPalette.Hex("#1FE0D4")
            };
            if (_mutVortexCardObj != null)
            {
                if (_mutVortexCardObj.TryGetComponent<Image>(out var bgImg))
                    bgImg.color = Color.Lerp(new Color(0.03f, 0.05f, 0.08f, 0.96f), spaceCol, 0.14f);
            }
            if (_mutVortexAccent != null)
                _mutVortexAccent.color = spaceCol;
            if (_mutVortexHintImg != null)
                _mutVortexHintImg.color = Color.Lerp(new Color(0.06f, 0.10f, 0.14f, 0.92f), spaceCol, 0.28f);
            if (_mutVortexNameText != null)
                _mutVortexNameText.text = LocalizationManager.Get($"{spaceKeyPrefix}_title");
            if (_mutVortexHintLabel != null)
                _mutVortexHintLabel.text = LocalizationManager.Get($"{spaceKeyPrefix}_hint");
            if (_mutVortexLevelText != null)
            {
                _mutVortexLevelText.color = spaceCol;
                _mutVortexLevelText.text = LocalizationManager.Format("levelup.level_target", eco.VortexAbilityLevel + 1, EconomyManager.MaxAbilityLevel);
            }
            if (_mutVortexDescText != null)
                _mutVortexDescText.text = LocalizationManager.Get($"{spaceKeyPrefix}_desc");
            if (_mutLeapLevelText != null)
                _mutLeapLevelText.text = LocalizationManager.Format("levelup.level_target", eco.LeapAbilityLevel + 1, EconomyManager.MaxAbilityLevel);
            if (_mutLeapDescText != null)
                _mutLeapDescText.text = LocalizationManager.Get("mutagenic.leap_desc");

            if (visibleCards.Count < 2)
                VerifyMutagenicChoiceFailsafe();
        }

        public void SelectMutagenicCard(int index)
        {
            EconomyManager eco = EconomyManager.Instance;
            if (eco == null) return;
            bool ok = false;
            if (index == 0 && eco.CanMutagenicUpgradeDash)
            {
                int prev = eco.DashAbilityLevel;
                ok = eco.GrantMutagenicDashUpgrade();
                if (ok)
                {
                    ShowCelebrationToast(
                        LocalizationManager.Format("toast.dash_up_title", prev, eco.DashAbilityLevel),
                        LocalizationManager.Get(prev == 3 ? "toast.dash_up_unlock" : "toast.dash_up_desc"),
                        PrimordiaPalette.UiAccentEmerald);
                }
            }
            else if (index == 1 && eco.CanMutagenicUpgradeVortex)
            {
                int prev = eco.VortexAbilityLevel;
                ok = eco.GrantMutagenicVortexUpgrade();
                if (ok)
                {
                    bool inEra3 = ScaleSpaceManager.Instance != null && ScaleSpaceManager.Instance.ActiveScaleIndex >= 3;
                    EvolutionBranch activeBr = inEra3
                        ? PlayerOrganismController.ResolveEra3Pathway(eco)
                        : PlayerOrganismController.ResolveEra2SpacePathway(eco);
                    string suf = activeBr == EvolutionBranch.Seismic ? "sei" : (activeBr == EvolutionBranch.TechRadioactive ? "bio" : "sym");
                    Color toastCol = EconomyManager.GetBranchAccentColor(activeBr);
                    ShowCelebrationToast(
                        LocalizationManager.Format(inEra3 ? $"toast.e3_{suf}_up_title" : $"toast.space_{suf}_up_title", prev, eco.VortexAbilityLevel),
                        LocalizationManager.Get(inEra3 ? $"toast.e3_{suf}_up_desc" : $"toast.space_{suf}_up_desc"),
                        toastCol);
                }
            }
            else if (index == 2 && eco.CanMutagenicUpgradeLeap)
            {
                int prev = eco.LeapAbilityLevel;
                ok = eco.GrantMutagenicLeapUpgrade();
                if (ok)
                {
                    ShowCelebrationToast(
                        LocalizationManager.Format("toast.leap_up_title", prev, eco.LeapAbilityLevel),
                        LocalizationManager.Get("toast.leap_up_desc"),
                        PrimordiaPalette.Hex("#84CC16"));
                }
            }

            if (ok)
            {
                PrimordiaAudio.Instance?.PlayMutationChord();
                PrimordiaGameController.Instance?.CompleteMutagenicChoice();
            }
        }

        private void BuildPauseScreen(Transform parent)
        {
            _pauseScreen = CreateFullscreenLayer("PauseScreen", parent);
            var scrim = _pauseScreen.AddComponent<Image>();
            scrim.sprite = _solidSprite;
            scrim.color = new Color(0.02f, 0.04f, 0.06f, 0.80f);

            var modal = CreateSciFiPanel("PauseModal", _pauseScreen.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(460f, 626f),
                out Image modalBorder, pivot: new Vector2(0.5f, 0.5f));
            modalBorder.color = PrimordiaPalette.UiAccentCyan;

            _pauseNormalGroup = CreateFullscreenLayer("NormalGroup", modal.transform);
            _pauseConfirmGroup = CreateFullscreenLayer("ConfirmGroup", modal.transform);
            _pauseConfirmGroup.SetActive(false);

            BindLoc(CreateText("PauseTitle", _pauseNormalGroup.transform, "", 22f, FontStyles.Bold, PrimordiaPalette.UiTextPrimary,
                new Vector2(0f, -24f), new Vector2(400f, 32f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f)), () => LocalizationManager.Get("pause.title"));

            BindLoc(CreateText("AmbientLabel", _pauseNormalGroup.transform, "", 14f, FontStyles.Normal, PrimordiaPalette.UiTextSecondary,
                new Vector2(36f, -76f), new Vector2(380f, 22f), TextAlignmentOptions.Left), () => LocalizationManager.Get("pause.ambient_vol"));
            _ambientSlider = CreateSciFiSlider("AmbientSlider", _pauseNormalGroup.transform, new Vector2(36f, -102f), new Vector2(388f, 24f),
                PrimordiaAudio.Instance != null ? PrimordiaAudio.Instance.AmbientVolume : 0.58f,
                v =>
                {
                    if (_optionsSuppressSliderCb) return;
                    if (GraphicsSettingsManager.Instance != null)
                        GraphicsSettingsManager.Instance.SetAmbientVolume(v);
                    else
                        PrimordiaAudio.Instance?.SetAmbientVolume(v);
                });

            BindLoc(CreateText("SfxLabel", _pauseNormalGroup.transform, "", 14f, FontStyles.Normal, PrimordiaPalette.UiTextSecondary,
                new Vector2(36f, -144f), new Vector2(380f, 22f), TextAlignmentOptions.Left), () => LocalizationManager.Get("pause.sfx_vol"));
            _sfxSlider = CreateSciFiSlider("SfxSlider", _pauseNormalGroup.transform, new Vector2(36f, -170f), new Vector2(388f, 24f),
                PrimordiaAudio.Instance != null ? PrimordiaAudio.Instance.SfxVolume : 0.80f,
                v =>
                {
                    if (_optionsSuppressSliderCb) return;
                    if (GraphicsSettingsManager.Instance != null)
                        GraphicsSettingsManager.Instance.SetSfxVolume(v);
                    else
                        PrimordiaAudio.Instance?.SetSfxVolume(v);
                });

            _pauseMuteBtn = CreateSciFiButton("PauseMuteBtn", _pauseNormalGroup.transform, LocalizationManager.Get("hud.audio_active"), 13.5f,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(36f, -206f), new Vector2(388f, 36f),
                out _pauseMuteBorder, out _pauseMuteLabel);
            _pauseMuteBtn.GetComponent<RectTransform>().pivot = new Vector2(0f, 1f);
            _pauseMuteBtn.onClick.AddListener(ToggleAudioMutedFromUI);

            var codexBtn = CreateSciFiButton("CodexBtn", _pauseNormalGroup.transform, LocalizationManager.Format("pause.bichopedia", 1, BiologicalCodex.GetTotalCountForProgress(1, false)), 15f,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 260f), new Vector2(310f, 46f),
                out Image codexBorder, out _codexBtnLabel);
            codexBorder.color = PrimordiaPalette.UiAccentEmerald;
            codexBtn.onClick.AddListener(() => PrimordiaGameController.Instance?.OpenBichopedia(true));

            var dossierBtn = CreateSciFiButton("FinalDossierBtn", _pauseNormalGroup.transform, LocalizationManager.Get("pause.final_dossier"), 14.5f,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 316f), new Vector2(310f, 44f),
                out Image dossierBorder, out TextMeshProUGUI dossierLbl);
            BindLoc(dossierLbl, () => LocalizationManager.Get("pause.final_dossier"));
            dossierBorder.color = PrimordiaPalette.AnomalocarisGold;
            dossierBtn.onClick.AddListener(() =>
            {
                PrimordiaAudio.Instance?.PlayUiClick();
                PrimordiaGameController.Instance?.OpenEra4RevealScreen();
            });
            _pauseFinalDossierBtn = dossierBtn.gameObject;
            _pauseFinalDossierBtn.SetActive(false);

            var pauseGraphicsBtn = CreateSciFiButton("PauseGraphicsBtn", _pauseNormalGroup.transform, LocalizationManager.Get("pause.options"), 15f,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 204f), new Vector2(310f, 46f),
                out Image pauseGfxBorder, out TextMeshProUGUI pauseOptLbl);
            BindLoc(pauseOptLbl, () => LocalizationManager.Get("pause.options"));
            pauseGfxBorder.color = PrimordiaPalette.UiAccentCyan;
            pauseGraphicsBtn.onClick.AddListener(OpenGraphicsPanel);

            var resumeBtn = CreateSciFiButton("ResumeBtn", _pauseNormalGroup.transform, LocalizationManager.Get("pause.resume"), 15f,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 148f), new Vector2(310f, 46f),
                out Image resBorder, out TextMeshProUGUI resumeLbl);
            BindLoc(resumeLbl, () => LocalizationManager.Get("pause.resume"));
            resBorder.color = PrimordiaPalette.UiAccentCyan;
            resumeBtn.onClick.AddListener(() =>
            {
                PrimordiaAudio.Instance?.PlayUiClick();
                PrimordiaGameController.Instance?.TogglePause();
            });

            var resetPromptBtn = CreateSciFiButton("ResetPromptBtn", _pauseNormalGroup.transform, LocalizationManager.Get("pause.reset"), 15f,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 92f), new Vector2(310f, 44f),
                out Image rstBorder, out TextMeshProUGUI rstLbl);
            BindLoc(rstLbl, () => LocalizationManager.Get("pause.reset"));
            rstBorder.color = PrimordiaPalette.UiAccentAmber;
            resetPromptBtn.onClick.AddListener(() =>
            {
                PrimordiaAudio.Instance?.PlayUiClick();
                _pauseNormalGroup.SetActive(false);
                _pauseConfirmGroup.SetActive(true);
            });

            var quitPauseBtn = CreateSciFiButton("PauseQuitBtn", _pauseNormalGroup.transform, LocalizationManager.Get("pause.quit"), 15f,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 34f), new Vector2(310f, 44f),
                out Image quitPauseBorder, out TextMeshProUGUI quitLbl);
            BindLoc(quitLbl, () => LocalizationManager.Get("pause.quit"));
            quitPauseBorder.color = PrimordiaPalette.PredatorCrimson;
            quitPauseBtn.onClick.AddListener(() => PrimordiaGameController.Instance?.QuitGame());

            var confirmTitle = BindLoc(CreateText("ConfirmTitle", _pauseConfirmGroup.transform, "", 20f, FontStyles.Bold, PrimordiaPalette.UiAccentAmber,
                new Vector2(0f, -64f), new Vector2(400f, 32f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f)), () => LocalizationManager.Get("pause.confirm_title"));
            ConfigureFitText(confirmTitle, 15f, 20f);
            var confirmBody = BindLoc(CreateText("ConfirmBody", _pauseConfirmGroup.transform,
                "",
                15f, FontStyles.Normal, PrimordiaPalette.UiTextSecondary,
                new Vector2(0f, -124f), new Vector2(380f, 76f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f)), () => LocalizationManager.Get("pause.confirm_body"));
            ConfigureFitText(confirmBody, 12f, 15f, wrap: true);

            var yesResetBtn = CreateSciFiButton("ConfirmYesBtn", _pauseConfirmGroup.transform, LocalizationManager.Get("pause.confirm_yes"), 15f,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 96f), new Vector2(300f, 46f),
                out Image yesBorder, out TextMeshProUGUI yesLbl);
            BindLoc(yesLbl, () => LocalizationManager.Get("pause.confirm_yes"));
            yesBorder.color = PrimordiaPalette.UiAccentAmber;
            yesResetBtn.onClick.AddListener(() =>
            {
                PrimordiaAudio.Instance?.PlayUiClick();
                PrimordiaGameController.Instance?.ResetProgressAndRestart();
            });

            var cancelBtn = CreateSciFiButton("ConfirmCancelBtn", _pauseConfirmGroup.transform, LocalizationManager.Get("common.cancel"), 15f,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 34f), new Vector2(300f, 44f),
                out _, out TextMeshProUGUI cancelLbl);
            BindLoc(cancelLbl, () => LocalizationManager.Get("common.cancel"));
            cancelBtn.onClick.AddListener(() =>
            {
                PrimordiaAudio.Instance?.PlayUiClick();
                _pauseConfirmGroup.SetActive(false);
                _pauseNormalGroup.SetActive(true);
            });

            BuildPauseCodexPanelPlaceholder(_pauseScreen.transform);
        }

        private void BuildPauseCodexPanelPlaceholder(Transform pauseParent)
        {
            _pauseCodexGroup = new GameObject("LegacyPauseCodexPlaceholder");
            _pauseCodexGroup.transform.SetParent(pauseParent, false);
            _pauseCodexGroup.SetActive(false);
        }

        private void BuildBichopediaScreen(Transform parent)
        {
            _bichopediaScreen = CreateFullscreenLayer("BichopediaScreen", parent);
            var blocker = _bichopediaScreen.AddComponent<Image>();
            blocker.sprite = _solidSprite;
            blocker.color = new Color(0.01f, 0.03f, 0.05f, 0.92f);

            var panel = CreateSciFiPanel("BichopediaModal", _bichopediaScreen.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1140f, 760f),
                out Image border, pivot: new Vector2(0.5f, 0.5f));
            panel.GetComponent<Image>().color = PrimordiaPalette.UiPanelBgStrong;
            border.color = PrimordiaPalette.UiAccentEmerald;

            _codexHeaderText = CreateText("BichopediaHeader", panel.transform, LocalizationManager.Format("codex.header", 1, BiologicalCodex.TotalCount),
                22f, FontStyles.Bold, PrimordiaPalette.UiAccentEmerald,
                new Vector2(28f, -18f), new Vector2(760f, 32f), TextAlignmentOptions.Left);
            ConfigureFitText(_codexHeaderText, 16f, 22f);

            var codexSub = BindLoc(CreateText("BichopediaSubtitle", panel.transform, "",
                13f, FontStyles.Normal, PrimordiaPalette.UiTextSecondary,
                new Vector2(28f, -48f), new Vector2(820f, 22f), TextAlignmentOptions.Left),
                () => LocalizationManager.Get("codex.subtitle"));
            ConfigureFitText(codexSub, 10.5f, 13f);

            var closeBtn = CreateSciFiButton("BichopediaCloseBtn", panel.transform, LocalizationManager.Get("codex.close"), 14f,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-24f, -20f), new Vector2(184f, 40f),
                out Image closeBorder, out TextMeshProUGUI closeCodexLbl);
            BindLoc(closeCodexLbl, () => LocalizationManager.Get("codex.close"));
            closeBtn.GetComponent<RectTransform>().pivot = new Vector2(1f, 1f);
            closeBorder.color = PrimordiaPalette.UiAccentCyan;
            closeBtn.onClick.AddListener(() => PrimordiaGameController.Instance?.CloseBichopedia());

            // 7 Pestanas de categorias (incluye MI ORGANISMO con visor 3D en vivo)
            _bichopediaTabBorders.Clear();
            _bichopediaTabLabels.Clear();
            BichopediaCategory[] cats =
            {
                BichopediaCategory.MyOrganism,
                BichopediaCategory.Guide,
                BichopediaCategory.Evolutions,
                BichopediaCategory.Food,
                BichopediaCategory.Symbionts,
                BichopediaCategory.Predators,
                BichopediaCategory.Leviathans
            };
            float tabW = 148f;
            float tabGap = 8f;
            for (int c = 0; c < cats.Length; c++)
            {
                BichopediaCategory cat = cats[c];
                string title = BiologicalCodex.GetCategoryTitle(cat);
                var tabBtn = CreateSciFiButton($"Tab_{cat}", panel.transform, title, 11f,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f + c * (tabW + tabGap), -78f), new Vector2(tabW, 38f),
                    out Image tBorder, out TextMeshProUGUI tLbl);
                SetEdgeOffsets(tLbl.rectTransform, 10f, 2f, -6f, -2f);
                ConfigureFitText(tLbl, 8.6f, 11f);
                _bichopediaTabBorders[cat] = tBorder;
                _bichopediaTabLabels[cat] = tLbl;
                tabBtn.onClick.AddListener(() =>
                {
                    PrimordiaAudio.Instance?.PlayUiClick();
                    _selectedBichopediaCategory = cat;
                    RefreshCodexUI();
                    if (cat != BichopediaCategory.MyOrganism && _bichopediaContentRect != null)
                        LayoutRebuilder.ForceRebuildLayoutImmediate(_bichopediaContentRect);
                    if (cat != BichopediaCategory.MyOrganism && _bichopediaScrollRect != null)
                        _bichopediaScrollRect.verticalNormalizedPosition = 1f;
                });
            }

            BuildMyOrganismPanel(panel.transform);

            // Area de scroll con RectMask2D limpio y margenes reales para evitar recortes inferiores
            var scrollGo = new GameObject("BichopediaScroll");
            scrollGo.transform.SetParent(panel.transform, false);
            var sRt = scrollGo.AddComponent<RectTransform>();
            sRt.anchorMin = Vector2.zero;
            sRt.anchorMax = Vector2.one;
            sRt.offsetMin = new Vector2(26f, 26f);
            sRt.offsetMax = new Vector2(-26f, -126f);
            var sr = scrollGo.AddComponent<ScrollRect>();
            sr.horizontal = false;
            sr.scrollSensitivity = 36f;
            _bichopediaScrollRect = sr;

            var viewport = new GameObject("Viewport");
            viewport.transform.SetParent(scrollGo.transform, false);
            var vpRt = viewport.AddComponent<RectTransform>();
            vpRt.anchorMin = Vector2.zero;
            vpRt.anchorMax = Vector2.one;
            vpRt.offsetMin = Vector2.zero;
            vpRt.offsetMax = Vector2.zero;
            var vpImg = viewport.AddComponent<Image>();
            vpImg.sprite = _glassPanelSprite;
            vpImg.type = Image.Type.Sliced;
            vpImg.color = new Color(0.02f, 0.05f, 0.075f, 0.72f);
            var rectMask = viewport.AddComponent<RectMask2D>();
            rectMask.softness = new Vector2Int(0, 8);
            sr.viewport = vpRt;

            var content = new GameObject("Content");
            content.transform.SetParent(viewport.transform, false);
            var cRt = content.AddComponent<RectTransform>();
            cRt.anchorMin = new Vector2(0f, 1f);
            cRt.anchorMax = new Vector2(1f, 1f);
            cRt.pivot = new Vector2(0.5f, 1f);
            cRt.anchoredPosition = Vector2.zero;
            cRt.sizeDelta = Vector2.zero;
            var vlg = content.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 12f;
            vlg.padding = new RectOffset(16, 16, 14, 24);
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = true;
            var csf = content.AddComponent<ContentSizeFitter>();
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            sr.content = cRt;
            _bichopediaContentRect = cRt;

            _codexRows.Clear();
            IReadOnlyList<CodexEntry> entries = BiologicalCodex.Entries;
            for (int i = 0; i < entries.Count; i++)
            {
                CodexEntry entry = entries[i];
                var rowGo = CreateSciFiPanel($"BichoRow_{entry.Id}", content.transform,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, new Vector2(1040f, 118f),
                    out Image rBorder);
                rowGo.AddComponent<LayoutElement>().preferredHeight = 118f;

                var emb = CreateRectImage("Emblem", rowGo.transform,
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(10f, 0f), new Vector2(8f, 78f),
                    PrimordiaPalette.UiAccentCyan, _accentVertSprite);
                emb.rectTransform.pivot = new Vector2(0f, 0.5f);

                Image portraitBg = null;
                Image portraitGlow = null;
                Image portraitImg = null;
                TextMeshProUGUI lockedGlyph = null;
                RectTransform guideStageRt = null;
                var animNodes = new List<RectTransform>();
                float textLeft = 128f;

                if (!entry.IsAlwaysUnlocked)
                {
                    portraitBg = CreateRectImage("PortraitFrame", rowGo.transform,
                        new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(26f, 0f), new Vector2(86f, 86f),
                        new Color(0.02f, 0.055f, 0.085f, 0.94f), _glassPanelSprite);
                    portraitBg.type = Image.Type.Sliced;
                    portraitBg.rectTransform.pivot = new Vector2(0f, 0.5f);

                    portraitGlow = CreateRectImage("PortraitGlow", portraitBg.transform,
                        new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(78f, 78f),
                        new Color(0.14f, 0.72f, 0.80f, 0.22f), _softOrbSprite);
                    portraitGlow.rectTransform.pivot = new Vector2(0.5f, 0.5f);

                    portraitImg = CreateRectImage("PortraitImage", portraitBg.transform,
                        new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(76f, 76f),
                        Color.white, _portraitLookup.TryGetValue(entry.Id, out Sprite sp) ? sp : _softOrbSprite);
                    portraitImg.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                    portraitImg.preserveAspect = true;

                    lockedGlyph = CreateText("LockedGlyph", portraitBg.transform, "?",
                        28f, FontStyles.Bold, new Color(0.45f, 0.62f, 0.72f, 0.82f),
                        Vector2.zero, Vector2.zero, TextAlignmentOptions.Center, Vector2.zero, Vector2.one);
                    lockedGlyph.gameObject.SetActive(false);
                }
                else
                {
                    textLeft = 136f;
                    var stageImg = CreateRectImage("GuideDiagramStage", rowGo.transform,
                        new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(24f, 0f), new Vector2(96f, 84f),
                        new Color(0.02f, 0.055f, 0.088f, 0.95f), _glassPanelSprite);
                    stageImg.type = Image.Type.Sliced;
                    stageImg.rectTransform.pivot = new Vector2(0f, 0.5f);
                    guideStageRt = stageImg.rectTransform;
                    BuildGuideDiagram(entry.Id, guideStageRt, animNodes);
                }

                var hTxt = CreateText("Header", rowGo.transform, entry.LocalizedTitle, 16f, FontStyles.Bold, PrimordiaPalette.UiAccentCyan,
                    new Vector2(textLeft, -10f), new Vector2(722f - textLeft, 26f), TextAlignmentOptions.Left);
                ConfigureFitText(hTxt, 11f, 16f, wrap: false, ellipsis: true);

                var roleBg = CreateRectImage("RoleBadgeBg", rowGo.transform,
                    new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-16f, -9f), new Vector2(304f, 28f),
                    new Color(0.08f, 0.22f, 0.18f, 0.92f), _glassPanelSprite);
                roleBg.type = Image.Type.Sliced;
                roleBg.rectTransform.pivot = new Vector2(1f, 1f);
                var roleTxt = CreateText("RoleText", roleBg.transform, LocalizationManager.Get("codex.role.food"), 11.5f, FontStyles.Bold, PrimordiaPalette.RoleFood,
                    Vector2.zero, Vector2.zero, TextAlignmentOptions.Center, Vector2.zero, Vector2.one);
                SetEdgeOffsets(roleTxt.rectTransform, 8f, 2f, -8f, -2f);
                ConfigureFitText(roleTxt, 9f, 11.5f);

                var bTxt = CreateText("Body", rowGo.transform, entry.LocalizedFact, 13.5f, FontStyles.Normal, PrimordiaPalette.UiTextPrimary,
                    Vector2.zero, Vector2.zero, TextAlignmentOptions.TopLeft, Vector2.zero, Vector2.one);
                SetEdgeOffsets(bTxt.rectTransform, textLeft, 10f, -20f, -42f);
                ConfigureFitText(bTxt, 11f, 13.5f, wrap: true);

                var rowUi = new CodexRowUI
                {
                    go = rowGo,
                    entry = entry,
                    borderImage = rBorder,
                    emblemImage = emb,
                    portraitBgImage = portraitBg,
                    portraitGlowImage = portraitGlow,
                    portraitImage = portraitImg,
                    lockedGlyphText = lockedGlyph,
                    guideDiagramRoot = guideStageRt,
                    roleBgImage = roleBg,
                    roleText = roleTxt,
                    headerText = hTxt,
                    bodyText = bTxt
                };
                rowUi.guideAnimNodes.AddRange(animNodes);
                _codexRows.Add(rowUi);
            }

            _bichopediaScreen.SetActive(false);
        }

        private void RefreshCodexUI()
        {
            EconomyManager eco = EconomyManager.Instance;
            int highestScale = eco != null ? eco.HighestScaleReached : 1;
            bool secretUnlocked = eco != null && eco.SecretFlightUnlocked;
            int disc = BiologicalCodex.GetDiscoveredCountForProgress(highestScale, secretUnlocked);
            int tot = BiologicalCodex.GetTotalCountForProgress(highestScale, secretUnlocked);
            int unseen = BiologicalCodex.GetUnseenCountForProgress(highestScale, secretUnlocked);

            if (_codexBtnLabel != null)
                _codexBtnLabel.text = LocalizationManager.Format("pause.bichopedia", disc, tot);
            if (_bichopediaHudBtnLabel != null)
                _bichopediaHudBtnLabel.text = LocalizationManager.Format("hud.bichopedia_btn", disc, tot);
            if (_bichopediaUnreadBadge != null && _bichopediaUnreadText != null)
            {
                _bichopediaUnreadBadge.SetActive(unseen > 0);
                if (unseen > 0) _bichopediaUnreadText.text = LocalizationManager.Format("codex.unread_badge", unseen);
            }
            if (_codexHeaderText != null)
                _codexHeaderText.text = LocalizationManager.Format("codex.header", disc, tot);

            foreach (var kv in _bichopediaTabBorders)
            {
                bool activeTab = kv.Key == _selectedBichopediaCategory;
                kv.Value.color = activeTab ? PrimordiaPalette.UiAccentEmerald : PrimordiaPalette.UiBorderMuted;
                if (_bichopediaTabLabels.TryGetValue(kv.Key, out TextMeshProUGUI lbl) && lbl != null)
                    lbl.color = activeTab ? PrimordiaPalette.UiAccentEmerald : PrimordiaPalette.UiTextSecondary;
            }

            bool isMyOrg = _selectedBichopediaCategory == BichopediaCategory.MyOrganism;
            if (_myOrganismPanel != null && _myOrganismPanel.activeSelf != isMyOrg)
                _myOrganismPanel.SetActive(isMyOrg);
            if (_bichopediaScrollRect != null && _bichopediaScrollRect.gameObject.activeSelf == isMyOrg)
                _bichopediaScrollRect.gameObject.SetActive(!isMyOrg);

            if (isMyOrg)
            {
                RefreshMyOrganismTab();
                return;
            }

            bool apexNow = eco != null && eco.IsApexFormInCurrentEra;
            int curEra = eco != null ? eco.CurrentScaleIndex : 1;
            int curStage = eco != null ? eco.CurrentTaxonomicStage : 0;

            for (int i = 0; i < _codexRows.Count; i++)
            {
                CodexRowUI row = _codexRows[i];
                bool matchesTab = row.entry.CategoryEnum == _selectedBichopediaCategory
                    && BiologicalCodex.IsEntryVisibleForProgress(row.entry, highestScale, secretUnlocked);
                if (row.go != null && row.go.activeSelf != matchesTab)
                    row.go.SetActive(matchesTab);
                if (!matchesTab) continue;

                bool unlocked = BiologicalCodex.IsDiscovered(row.entry.Id);
                string eraTagProg = BiologicalCodex.GetProgressiveEraTag(row.entry, highestScale);
                if (row.portraitImage != null && _portraitLookup.TryGetValue(row.entry.Id, out Sprite bakedSprite))
                    row.portraitImage.sprite = bakedSprite;

                if (unlocked)
                {
                    Color emblem = PrimordiaPalette.Hex(row.entry.EmblemHex);
                    row.emblemImage.color = emblem;
                    row.borderImage.color = emblem;
                    row.headerText.text = $"[{eraTagProg}]  {row.entry.LocalizedTitle.ToUpperInvariant()}";
                    row.headerText.color = emblem;
                    row.bodyText.text = row.entry.LocalizedFact;
                    row.bodyText.color = PrimordiaPalette.UiTextPrimary;

                    if (row.entry.Id == "g_dash")
                    {
                        if (highestScale >= 3)
                        {
                            row.headerText.text = $"[{LocalizationManager.Get("codex.era.guide")}]  {LocalizationManager.Get("codex.entry.g_dash.title_e3").ToUpperInvariant()}";
                            row.bodyText.text = LocalizationManager.Get("codex.entry.g_dash.fact_e3");
                        }
                        else if (highestScale == 2)
                        {
                            row.bodyText.text = LocalizationManager.Get("codex.entry.g_dash.fact_e2");
                        }
                    }
                    else if (row.entry.Id == "g_vortex")
                    {
                        if (curEra >= 3)
                        {
                            EvolutionBranch e3Br = PlayerOrganismController.ResolveEra3Pathway(EconomyManager.Instance);
                            string e3Suf = e3Br == EvolutionBranch.Seismic ? "sei" : (e3Br == EvolutionBranch.TechRadioactive ? "bio" : "sym");
                            Color spCol = e3Br == EvolutionBranch.Seismic
                                ? PrimordiaPalette.Hex("#D9534F")
                                : (e3Br == EvolutionBranch.TechRadioactive ? PrimordiaPalette.Hex("#6BFF38") : PrimordiaPalette.Hex("#1FE0D4"));
                            row.emblemImage.color = spCol;
                            row.borderImage.color = spCol;
                            row.headerText.text = $"[{LocalizationManager.Get("codex.era.guide3")}]  {LocalizationManager.Get($"codex.entry.g_e3_{e3Suf}.title").ToUpperInvariant()}";
                            row.headerText.color = spCol;
                            row.bodyText.text = LocalizationManager.Get($"codex.entry.g_e3_{e3Suf}.fact");
                            emblem = spCol;
                        }
                        else if (curEra == 2)
                        {
                            EvolutionBranch e2Br = PlayerOrganismController.ResolveEra2SpacePathway(EconomyManager.Instance);
                            string e2Suf = e2Br == EvolutionBranch.Seismic ? "sei" : (e2Br == EvolutionBranch.TechRadioactive ? "bio" : "sym");
                            Color spCol = e2Br == EvolutionBranch.Seismic
                                ? PrimordiaPalette.Hex("#D9534F")
                                : (e2Br == EvolutionBranch.TechRadioactive ? PrimordiaPalette.Hex("#6BFF38") : PrimordiaPalette.Hex("#1FE0D4"));
                            row.emblemImage.color = spCol;
                            row.borderImage.color = spCol;
                            row.headerText.text = $"[{LocalizationManager.Get("codex.era.guide2")}]  {LocalizationManager.Get($"codex.entry.g_space_{e2Suf}.title").ToUpperInvariant()}";
                            row.headerText.color = spCol;
                            row.bodyText.text = LocalizationManager.Get($"codex.entry.g_space_{e2Suf}.fact");
                            emblem = spCol;
                        }
                    }

                    if (row.portraitImage != null) row.portraitImage.color = Color.white;
                    if (row.portraitGlowImage != null) row.portraitGlowImage.color = new Color(emblem.r, emblem.g, emblem.b, 0.28f);
                    if (row.lockedGlyphText != null) row.lockedGlyphText.gameObject.SetActive(false);

                    ResolveRoleTag(row.entry, apexNow, curEra, curStage, out string rLabel, out Color rColor);
                    row.roleText.text = rLabel;
                    row.roleText.color = rColor;
                    row.roleBgImage.color = new Color(rColor.r * 0.16f, rColor.g * 0.16f, rColor.b * 0.16f, 0.94f);
                }
                else
                {
                    row.emblemImage.color = new Color(0.24f, 0.30f, 0.36f, 0.65f);
                    row.borderImage.color = new Color(0.20f, 0.28f, 0.34f, 0.55f);
                    row.headerText.text = $"[{eraTagProg}]  ???";
                    row.headerText.color = PrimordiaPalette.UiTextSecondary;
                    row.roleText.text = LocalizationManager.Get("codex.locked_badge");
                    row.roleText.color = PrimordiaPalette.UiTextSecondary;
                    row.roleBgImage.color = new Color(0.08f, 0.12f, 0.15f, 0.80f);
                    row.bodyText.text = LocalizationManager.Get("codex.locked_hint");
                    row.bodyText.color = new Color(0.50f, 0.62f, 0.68f, 0.78f);

                    if (row.portraitImage != null) row.portraitImage.color = new Color(0.04f, 0.07f, 0.10f, 0.96f);
                    if (row.portraitGlowImage != null) row.portraitGlowImage.color = new Color(0.10f, 0.16f, 0.22f, 0.14f);
                    if (row.lockedGlyphText != null) row.lockedGlyphText.gameObject.SetActive(true);
                }
            }
            if (_bichopediaContentRect != null) LayoutRebuilder.ForceRebuildLayoutImmediate(_bichopediaContentRect);
        }

        private RectTransform CreateDiagramElement(string name, RectTransform parent, Vector2 anchoredPos, Vector2 size, Color color, Sprite sprite, float rotDeg = 0f)
        {
            var img = CreateRectImage(name, parent,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), anchoredPos, size, color, sprite);
            img.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            img.rectTransform.localRotation = Quaternion.Euler(0f, 0f, rotDeg);
            return img.rectTransform;
        }

        private void BuildGuideDiagram(string id, RectTransform stage, List<RectTransform> nodes)
        {
            nodes.Clear();
            switch (id)
            {
                case "g_movement":
                {
                    CreateDiagramElement("Aura", stage, Vector2.zero, new Vector2(54f, 54f), new Color(0.10f, 0.88f, 0.82f, 0.22f), _softOrbSprite);
                    nodes.Add(CreateDiagramElement("PlayerCore", stage, Vector2.zero, new Vector2(20f, 20f), PrimordiaPalette.S1BioCyan, _softOrbSprite));
                    nodes.Add(CreateDiagramElement("MoteATP", stage, new Vector2(-24f, 16f), new Vector2(10f, 10f), PrimordiaPalette.S1BioCyan, _softOrbSprite));
                    nodes.Add(CreateDiagramElement("MoteRNA", stage, new Vector2(26f, 10f), new Vector2(11f, 11f), PrimordiaPalette.S1BioEmerald, _softOrbSprite));
                    nodes.Add(CreateDiagramElement("MotePlasmid", stage, new Vector2(-10f, -24f), new Vector2(10f, 10f), PrimordiaPalette.AnomalocarisGold, _solidSprite, 45f));
                    break;
                }
                case "g_flow":
                {
                    CreateDiagramElement("TrackLine", stage, new Vector2(0f, -18f), new Vector2(72f, 3f), new Color(0.22f, 0.85f, 0.96f, 0.35f), _solidSprite);
                    nodes.Add(CreateDiagramElement("Step0", stage, new Vector2(-26f, -8f), new Vector2(11f, 11f), PrimordiaPalette.S1BioCyan, _softOrbSprite));
                    nodes.Add(CreateDiagramElement("Step1", stage, new Vector2(-9f, 0f), new Vector2(12f, 12f), PrimordiaPalette.S1BioEmerald, _softOrbSprite));
                    nodes.Add(CreateDiagramElement("Step2", stage, new Vector2(9f, 9f), new Vector2(14f, 14f), PrimordiaPalette.ArchaeaLime, _softOrbSprite));
                    nodes.Add(CreateDiagramElement("Peak", stage, new Vector2(27f, 18f), new Vector2(18f, 18f), PrimordiaPalette.AnomalocarisGold, _softOrbSprite));
                    break;
                }
                case "g_dash":
                {
                    CreateDiagramElement("ArcTrack", stage, new Vector2(0f, -20f), new Vector2(62f, 5f), new Color(0.18f, 0.82f, 0.45f, 0.45f), _solidSprite);
                    nodes.Add(CreateDiagramElement("Wake0", stage, new Vector2(-28f, 2f), new Vector2(10f, 10f), new Color(0.30f, 1f, 0.65f, 0.40f), _softOrbSprite));
                    nodes.Add(CreateDiagramElement("Wake1", stage, new Vector2(-12f, 2f), new Vector2(15f, 13f), new Color(0.30f, 1f, 0.65f, 0.70f), _softOrbSprite));
                    nodes.Add(CreateDiagramElement("DashBody", stage, new Vector2(6f, 2f), new Vector2(20f, 16f), PrimordiaPalette.S1BioEmerald, _softOrbSprite));
                    nodes.Add(CreateDiagramElement("ProwArrow", stage, new Vector2(24f, 2f), new Vector2(22f, 22f), PrimordiaPalette.ArchaeaTurquoise, _arrowSprite, -90f));
                    break;
                }
                case "g_vortex":
                {
                    nodes.Add(CreateDiagramElement("OuterRing", stage, Vector2.zero, new Vector2(56f, 56f), new Color(1.0f, 0.29f, 0.85f, 0.30f), _softOrbSprite));
                    CreateDiagramElement("HollowCenter", stage, Vector2.zero, new Vector2(18f, 18f), new Color(0.02f, 0.055f, 0.085f, 0.96f), _softOrbSprite);
                    nodes.Add(CreateDiagramElement("Arm0", stage, new Vector2(20f, 0f), new Vector2(11f, 11f), PrimordiaPalette.MedusaMagenta, _softOrbSprite));
                    nodes.Add(CreateDiagramElement("Arm1", stage, new Vector2(0f, 20f), new Vector2(11f, 11f), PrimordiaPalette.DiatomAqua, _softOrbSprite));
                    nodes.Add(CreateDiagramElement("Arm2", stage, new Vector2(-20f, 0f), new Vector2(11f, 11f), PrimordiaPalette.MedusaPink, _softOrbSprite));
                    nodes.Add(CreateDiagramElement("Arm3", stage, new Vector2(0f, -20f), new Vector2(11f, 11f), PrimordiaPalette.DiatomAqua, _softOrbSprite));
                    break;
                }
                case "g_mutagenic":
                {
                    nodes.Add(CreateDiagramElement("NucleusGlow", stage, Vector2.zero, new Vector2(36f, 36f), new Color(1.0f, 0.42f, 0.95f, 0.35f), _softOrbSprite));
                    nodes.Add(CreateDiagramElement("NucleusCrystal", stage, Vector2.zero, new Vector2(18f, 18f), PrimordiaPalette.AnomalocarisGold, _solidSprite, 45f));
                    nodes.Add(CreateDiagramElement("PlayerRunner", stage, new Vector2(-29f, -12f), new Vector2(14f, 14f), PrimordiaPalette.S1BioEmerald, _softOrbSprite));
                    nodes.Add(CreateDiagramElement("LeviathanRacer", stage, new Vector2(28f, 12f), new Vector2(22f, 22f), PrimordiaPalette.Leviathan1Rib, _arrowSprite, 120f));
                    break;
                }
                case "g_predators":
                {
                    nodes.Add(CreateDiagramElement("ThreatFang", stage, new Vector2(22f, 4f), new Vector2(24f, 24f), PrimordiaPalette.PredatorCrimson, _arrowSprite, 90f));
                    nodes.Add(CreateDiagramElement("ApexHero", stage, new Vector2(-22f, 4f), new Vector2(22f, 22f), PrimordiaPalette.AnomalocarisGold, _softOrbSprite));
                    nodes.Add(CreateDiagramElement("LootOrbA", stage, new Vector2(0f, 14f), new Vector2(9f, 9f), PrimordiaPalette.AnomalocarisGold, _softOrbSprite));
                    nodes.Add(CreateDiagramElement("LootOrbB", stage, new Vector2(0f, -14f), new Vector2(9f, 9f), PrimordiaPalette.S1BioCyan, _softOrbSprite));
                    break;
                }
                case "g_events":
                {
                    nodes.Add(CreateDiagramElement("DetritusMass", stage, new Vector2(-20f, 8f), new Vector2(20f, 20f), PrimordiaPalette.Hex("#F59E0B"), _softOrbSprite));
                    nodes.Add(CreateDiagramElement("EnzymePrism", stage, new Vector2(20f, -6f), new Vector2(18f, 18f), PrimordiaPalette.Hex("#34F5B2"), _solidSprite, 45f));
                    nodes.Add(CreateDiagramElement("WaveRing", stage, new Vector2(-20f, 8f), new Vector2(36f, 36f), new Color(0.96f, 0.62f, 0.04f, 0.28f), _softOrbSprite));
                    break;
                }
                case "g_leviathan_duel":
                {
                    nodes.Add(CreateDiagramElement("ClashA", stage, new Vector2(-22f, 4f), new Vector2(22f, 22f), PrimordiaPalette.Leviathan1Rib, _arrowSprite, -90f));
                    nodes.Add(CreateDiagramElement("ClashB", stage, new Vector2(22f, 4f), new Vector2(22f, 22f), PrimordiaPalette.MedusaMagenta, _arrowSprite, 90f));
                    nodes.Add(CreateDiagramElement("ClashSpark", stage, new Vector2(0f, 4f), new Vector2(16f, 16f), PrimordiaPalette.AnomalocarisGold, _softOrbSprite));
                    break;
                }
                case "g_secret_flight":
                {
                    nodes.Add(CreateDiagramElement("WingHalo", stage, Vector2.zero, new Vector2(46f, 46f), new Color(1.0f, 0.82f, 0.40f, 0.28f), _softOrbSprite));
                    nodes.Add(CreateDiagramElement("WingL", stage, new Vector2(-20f, 2f), new Vector2(22f, 14f), PrimordiaPalette.AnomalocarisGold, _arrowSprite, 65f));
                    nodes.Add(CreateDiagramElement("WingR", stage, new Vector2(20f, 2f), new Vector2(22f, 14f), PrimordiaPalette.AnomalocarisGold, _arrowSprite, -65f));
                    nodes.Add(CreateDiagramElement("WingCore", stage, Vector2.zero, new Vector2(14f, 14f), Color.white, _softOrbSprite));
                    break;
                }
                default: // g_lethal
                {
                    nodes.Add(CreateDiagramElement("HazardHalo", stage, Vector2.zero, new Vector2(68f, 68f), new Color(0.96f, 0.24f, 0.36f, 0.30f), _softOrbSprite));
                    CreateDiagramElement("SafeSanctuary", stage, Vector2.zero, new Vector2(38f, 38f), new Color(0.04f, 0.20f, 0.24f, 0.92f), _softOrbSprite);
                    nodes.Add(CreateDiagramElement("RespawnCore", stage, Vector2.zero, new Vector2(16f, 16f), PrimordiaPalette.S1BioEmerald, _softOrbSprite));
                    nodes.Add(CreateDiagramElement("ReturnArrow", stage, new Vector2(22f, 10f), new Vector2(16f, 16f), PrimordiaPalette.UiAccentAmber, _arrowSprite, 115f));
                    break;
                }
            }
        }

        private void UpdateGuideDiagrams()
        {
            if (_bichopediaScreen == null || !_bichopediaScreen.activeSelf || _selectedBichopediaCategory != BichopediaCategory.Guide)
                return;

            float t = Time.unscaledTime;
            for (int i = 0; i < _codexRows.Count; i++)
            {
                CodexRowUI row = _codexRows[i];
                if (row.entry == null || row.entry.CategoryEnum != BichopediaCategory.Guide || row.guideAnimNodes.Count == 0)
                    continue;

                switch (row.entry.Id)
                {
                    case "g_movement":
                    {
                        float beat = 1f + 0.10f * Mathf.Sin(t * 3.4f);
                        row.guideAnimNodes[0].localScale = Vector3.one * beat;
                        for (int n = 1; n < row.guideAnimNodes.Count; n++)
                        {
                            float p = Mathf.Repeat(t * 0.55f + (n - 1) * 0.33f, 1f);
                            float r = Mathf.Lerp(28f, 7f, p);
                            float ang = n * 2.1f + p * 2.4f;
                            row.guideAnimNodes[n].anchoredPosition = new Vector2(Mathf.Cos(ang) * r, Mathf.Sin(ang) * r * 0.78f);
                            row.guideAnimNodes[n].localScale = Vector3.one * Mathf.Lerp(1.1f, 0.45f, p);
                        }
                        break;
                    }
                    case "g_flow":
                    {
                        for (int n = 0; n < row.guideAnimNodes.Count; n++)
                        {
                            float s = 0.88f + 0.26f * Mathf.Max(0f, Mathf.Sin(t * 4.2f - n * 0.75f));
                            row.guideAnimNodes[n].localScale = Vector3.one * s;
                        }
                        break;
                    }
                    case "g_dash":
                    {
                        float surge = Mathf.Sin(t * 4.2f) * 5f;
                        row.guideAnimNodes[0].anchoredPosition = new Vector2(-28f + surge * 0.4f, 2f);
                        row.guideAnimNodes[1].anchoredPosition = new Vector2(-12f + surge * 0.65f, 2f);
                        row.guideAnimNodes[2].anchoredPosition = new Vector2(6f + surge, 2f);
                        row.guideAnimNodes[3].anchoredPosition = new Vector2(24f + surge * 1.18f, 2f);
                        break;
                    }
                    case "g_vortex":
                    {
                        float ringPulse = 0.92f + 0.14f * Mathf.Sin(t * 3.2f);
                        row.guideAnimNodes[0].localScale = Vector3.one * ringPulse;
                        float shrink = 14f + 10f * (0.5f + 0.5f * Mathf.Cos(t * 2.8f));
                        for (int n = 1; n < row.guideAnimNodes.Count; n++)
                        {
                            float ang = t * 3.0f + (n - 1) * (Mathf.PI * 0.5f);
                            row.guideAnimNodes[n].anchoredPosition = new Vector2(Mathf.Cos(ang) * shrink, Mathf.Sin(ang) * shrink);
                        }
                        break;
                    }
                    case "g_mutagenic":
                    {
                        float pulse = 0.90f + 0.18f * Mathf.Sin(t * 4.5f);
                        row.guideAnimNodes[0].localScale = Vector3.one * pulse;
                        row.guideAnimNodes[1].localRotation = Quaternion.Euler(0f, 0f, 45f + t * 55f);
                        float osc = 0.5f + 0.5f * Mathf.Sin(t * 2.5f);
                        row.guideAnimNodes[2].anchoredPosition = Vector2.Lerp(new Vector2(-31f, -14f), new Vector2(-12f, -4f), osc);
                        row.guideAnimNodes[3].anchoredPosition = Vector2.Lerp(new Vector2(31f, 14f), new Vector2(14f, 6f), osc);
                        break;
                    }
                    case "g_predators":
                    {
                        float jiggle = Mathf.Sin(t * 4.0f) * 3f;
                        row.guideAnimNodes[0].anchoredPosition = new Vector2(22f - jiggle, 4f);
                        row.guideAnimNodes[1].anchoredPosition = new Vector2(-22f + jiggle, 4f);
                        float orbY = 12f + 4f * Mathf.Sin(t * 3.4f);
                        row.guideAnimNodes[2].anchoredPosition = new Vector2(0f, orbY);
                        row.guideAnimNodes[3].anchoredPosition = new Vector2(0f, -orbY);
                        break;
                    }
                    case "g_events":
                    {
                        row.guideAnimNodes[0].localScale = Vector3.one * (0.92f + 0.14f * Mathf.Sin(t * 3.6f));
                        row.guideAnimNodes[1].localRotation = Quaternion.Euler(0f, 0f, 45f + t * 70f);
                        row.guideAnimNodes[2].localScale = Vector3.one * (0.85f + 0.35f * Mathf.Repeat(t * 0.65f, 1f));
                        break;
                    }
                    case "g_leviathan_duel":
                    {
                        float clash = Mathf.Abs(Mathf.Sin(t * 2.8f));
                        row.guideAnimNodes[0].anchoredPosition = new Vector2(Mathf.Lerp(-26f, -8f, clash), 4f);
                        row.guideAnimNodes[1].anchoredPosition = new Vector2(Mathf.Lerp(26f, 8f, clash), 4f);
                        row.guideAnimNodes[2].localScale = Vector3.one * (0.5f + clash * 1.15f);
                        break;
                    }
                    case "g_secret_flight":
                    {
                        float flap = Mathf.Sin(t * 4.6f);
                        row.guideAnimNodes[0].localScale = Vector3.one * (0.94f + 0.14f * flap);
                        row.guideAnimNodes[1].localRotation = Quaternion.Euler(0f, 0f, 65f + flap * 16f);
                        row.guideAnimNodes[2].localRotation = Quaternion.Euler(0f, 0f, -65f - flap * 16f);
                        row.guideAnimNodes[1].anchoredPosition = new Vector2(-20f, 2f + flap * 3f);
                        row.guideAnimNodes[2].anchoredPosition = new Vector2(20f, 2f + flap * 3f);
                        break;
                    }
                    default: // g_lethal
                    {
                        float danger = 0.94f + 0.08f * Mathf.Sin(t * 5.0f);
                        row.guideAnimNodes[0].localScale = Vector3.one * danger;
                        row.guideAnimNodes[1].localScale = Vector3.one * (0.92f + 0.16f * Mathf.Sin(t * 3.2f));
                        float p = Mathf.Repeat(t * 0.75f, 1f);
                        row.guideAnimNodes[2].anchoredPosition = Vector2.Lerp(new Vector2(26f, 14f), new Vector2(6f, 3f), p);
                        break;
                    }
                }
            }
        }

        private static void ResolveRoleTag(CodexEntry entry, bool apexNow, int curEra, int taxonomicStage, out string label, out Color col)
        {
            switch (entry.Role)
            {
                case EcologicalRole.GuideMechanic:
                    label = LocalizationManager.Get("codex.role.guide");
                    col = PrimordiaPalette.UiAccentCyan;
                    return;
                case EcologicalRole.FoodNutrient:
                    label = LocalizationManager.Get("codex.role.food");
                    col = PrimordiaPalette.RoleFood;
                    return;
                case EcologicalRole.HarmlessAlly:
                    label = LocalizationManager.Get("codex.role.ally");
                    col = PrimordiaPalette.RoleAlly;
                    return;
                case EcologicalRole.PlayerOrganism:
                    label = LocalizationManager.Get("codex.role.player");
                    col = PrimordiaPalette.RolePlayer;
                    return;
                case EcologicalRole.PredatorThreat:
                    bool isCurrentEraEdible = (entry.EraNumber == curEra && apexNow) || (curEra >= 2 && entry.EraNumber == 2);
                    if (entry.EraNumber == curEra && apexNow)
                    {
                        label = LocalizationManager.Get("codex.role.edible");
                        col = PrimordiaPalette.RoleEdiblePrey;
                    }
                    else if (isCurrentEraEdible)
                    {
                        label = LocalizationManager.Get("codex.role.vortex");
                        col = PrimordiaPalette.RoleThreat;
                    }
                    else
                    {
                        label = LocalizationManager.Get("codex.role.threat");
                        col = PrimordiaPalette.RoleThreat;
                    }
                    return;
                default:
                    if (entry.Id == "l2_eurypterid_colossus" || entry.Id == "l3_moss_colossus")
                    {
                        int entryEra = entry.EraNumber;
                        bool canDamageByPath = entry.Id != "l2_eurypterid_colossus"
                            || PlayerOrganismController.ResolveEra2SpacePathway(EconomyManager.Instance) == EvolutionBranch.Seismic;
                        if (!canDamageByPath)
                        {
                            label = LocalizationManager.Get("codex.role.colossus_dodge");
                            col = PrimordiaPalette.RoleColossal;
                        }
                        else if (curEra >= entryEra && taxonomicStage >= 2)
                        {
                            label = LocalizationManager.Get("codex.role.colossus_dmg");
                            col = PrimordiaPalette.AnomalocarisGold;
                        }
                        else
                        {
                            label = LocalizationManager.Get("codex.role.colossus_adv");
                            col = PrimordiaPalette.RoleColossal;
                        }
                    }
                    else
                    {
                        label = LocalizationManager.Get("codex.role.colossus_dodge");
                        col = PrimordiaPalette.RoleColossal;
                    }
                    return;
            }
        }

        private static void SetEdgeOffsets(RectTransform rt, float left, float bottom, float right, float top)
        {
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(right, top);
        }

        private void RefreshMode(PrimordiaMode mode)
        {
            if (_titleScreen != null) _titleScreen.SetActive(mode == PrimordiaMode.Title);
            if (mode == PrimordiaMode.Title)
            {
                _isHudHidden = false;
                if (_hudToggleNoticeObj != null) _hudToggleNoticeObj.SetActive(false);
                RefreshTitleDestinyEmblems();
                SyncAudioControlsFromSettings();
            }
            if (_hudScreen != null) _hudScreen.SetActive(mode != PrimordiaMode.Title && !_isHudHidden);
            if (_popupLayer != null) _popupLayer.gameObject.SetActive(mode != PrimordiaMode.Title && !_isHudHidden);
            if (_bichopediaScreen != null) _bichopediaScreen.SetActive(mode == PrimordiaMode.Bichopedia);
            if (_levelUpScreen != null)
            {
                bool showLvl = mode == PrimordiaMode.LevelUpChoice;
                _levelUpScreen.SetActive(showLvl);
                if (showLvl)
                    PopulateLevelUpModal();
            }
            if (_mutagenicChoiceScreen != null)
            {
                bool showMut = mode == PrimordiaMode.MutagenicChoice;
                _mutagenicChoiceScreen.SetActive(showMut);
                if (showMut)
                    PopulateMutagenicChoiceModal();
            }
            if (_keystoneChoiceScreen != null)
            {
                bool showKs = mode == PrimordiaMode.KeystoneChoice;
                _keystoneChoiceScreen.SetActive(showKs);
                if (showKs)
                    PopulateKeystoneChoiceModal();
            }
            if (_pathwaysTutorialScreen != null)
            {
                _pathwaysTutorialScreen.SetActive(mode == PrimordiaMode.PathwaysTutorial);
            }
            if (_eraAbilityRevealScreen != null)
            {
                bool showReveal = mode == PrimordiaMode.EraAbilityReveal;
                _eraAbilityRevealScreen.SetActive(showReveal);
                if (showReveal && PrimordiaGameController.Instance != null)
                    PopulateEraAbilityRevealModal(PrimordiaGameController.Instance.ActiveEraAbilityModalScale);
            }
            if (_era3ClimaxOverlay != null)
            {
                bool showClimax = mode == PrimordiaMode.Era3Climax;
                _era3ClimaxOverlay.SetActive(showClimax);
                if (showClimax) _lastClimaxWhisperIdx = -1;
            }
            if (_era4RevealScreen != null)
            {
                bool showEra4 = mode == PrimordiaMode.Era4Reveal;
                _era4RevealScreen.SetActive(showEra4);
                if (showEra4) PopulateEra4RevealScreen();
            }
            if (mode != PrimordiaMode.Playing)
            {
                if (_offscreenIndicatorObj != null && _offscreenIndicatorObj.activeSelf) _offscreenIndicatorObj.SetActive(false);
                if (_offscreenIndicator2Obj != null && _offscreenIndicator2Obj.activeSelf) _offscreenIndicator2Obj.SetActive(false);
                if (_catalyticCompassObj != null && _catalyticCompassObj.activeSelf) _catalyticCompassObj.SetActive(false);
                if (_mutagenicCompassObj != null && _mutagenicCompassObj.activeSelf) _mutagenicCompassObj.SetActive(false);
                if (_duelCompassObj != null && _duelCompassObj.activeSelf) _duelCompassObj.SetActive(false);
                if (_era3ObjectiveCompassObj != null && _era3ObjectiveCompassObj.activeSelf) _era3ObjectiveCompassObj.SetActive(false);
            }
            RefreshPendingPointsPill(mode == PrimordiaMode.Playing);
            if (_pauseScreen != null)
            {
                _pauseScreen.SetActive(mode == PrimordiaMode.Paused);
                if (mode == PrimordiaMode.Paused && _pauseNormalGroup != null && _pauseConfirmGroup != null && _pauseCodexGroup != null)
                {
                    _pauseNormalGroup.SetActive(true);
                    _pauseConfirmGroup.SetActive(false);
                    _pauseCodexGroup.SetActive(false);
                    if (_pauseFinalDossierBtn != null)
                        _pauseFinalDossierBtn.SetActive(EconomyManager.Instance != null && EconomyManager.Instance.Era3ClimaxSeen);
                    SyncAudioControlsFromSettings();
                    RefreshCodexUI();
                }
            }
            if (mode == PrimordiaMode.Bichopedia)
            {
                RefreshCodexUI();
                if (_bichopediaContentRect != null) LayoutRebuilder.ForceRebuildLayoutImmediate(_bichopediaContentRect);
                if (_bichopediaScrollRect != null) _bichopediaScrollRect.verticalNormalizedPosition = 1f;
            }

            if (mode == PrimordiaMode.Playing && !_era1AbilityNotified)
                _era1AbilityNotified = true;

            if (_tutorialPanelObj != null)
            {
                bool inEra1 = ScaleSpaceManager.Instance == null || ScaleSpaceManager.Instance.ActiveScaleIndex <= 1;
                bool showTut = inEra1 && TutorialDirector.Instance != null && TutorialDirector.Instance.IsTutorialActive
                    && (mode == PrimordiaMode.Playing || mode == PrimordiaMode.LevelUpChoice);
                if (_tutorialPanelObj.activeSelf != showTut)
                    _tutorialPanelObj.SetActive(showTut);
                if (showTut && _tutorialCanvasGroup != null)
                    _tutorialCanvasGroup.alpha = 1f;
            }
            UpdateActiveAbilitiesCluster();

            if (_startBtnText != null && mode == PrimordiaMode.Title)
                _startBtnText.text = LocalizationManager.Get(SaveSystem.HasSaveFile() ? "title.play_continue" : "title.play_new");

            if (_graphicsScreen != null && mode != PrimordiaMode.Title && mode != PrimordiaMode.Paused)
                _graphicsScreen.SetActive(false);
        }

        private void BuildFpsCounterOverlay(Transform parent)
        {
            _fpsCounterText = CreateText("FpsCounterOverlay", parent, LocalizationManager.Format("options.fps_counter_val", 60), 12.5f, FontStyles.Bold,
                new Color(0.68f, 0.88f, 0.90f, 0.72f),
                new Vector2(-16f, -12f), new Vector2(108f, 22f), TextAlignmentOptions.Right,
                new Vector2(1f, 1f), new Vector2(1f, 1f));
            _fpsCounterText.rectTransform.pivot = new Vector2(1f, 1f);
            _fpsCounterText.raycastTarget = false;
            bool show = GraphicsSettingsManager.Instance != null && GraphicsSettingsManager.Instance.ShowFpsCounter;
            _fpsCounterText.gameObject.SetActive(show);
        }

        private void UpdateFpsCounterDisplay()
        {
            if (_fpsCounterText == null) return;
            GraphicsSettingsManager gsm = GraphicsSettingsManager.Instance;
            bool show = gsm != null && gsm.ShowFpsCounter;
            if (_fpsCounterText.gameObject.activeSelf != show)
            {
                _fpsCounterText.gameObject.SetActive(show);
                _fpsAccumTime = 0f;
                _fpsAccumFrames = 0;
            }
            if (!show) return;

            _fpsAccumTime += Time.unscaledDeltaTime;
            _fpsAccumFrames++;
            if (_fpsAccumTime >= 0.35f)
            {
                int fps = Mathf.RoundToInt(_fpsAccumFrames / Mathf.Max(0.001f, _fpsAccumTime));
                _fpsCounterText.text = LocalizationManager.Format("options.fps_counter_val", fps);
                _fpsAccumTime = 0f;
                _fpsAccumFrames = 0;
            }
        }

        public void OpenGraphicsPanel() => OpenOptionsPanel(0);

        public void OpenOptionsPanel(bool openAudioTab) => OpenOptionsPanel(openAudioTab ? 2 : 0);

        public void OpenOptionsPanel(int tabIndex = 0)
        {
            if (_graphicsScreen == null) return;
            PrimordiaAudio.Instance?.PlayUiClick();
            _graphicsScreen.transform.SetAsLastSibling();
            if (_fpsCounterText != null) _fpsCounterText.transform.SetAsLastSibling();
            if (_startupFadeImg != null && _startupFadeImg.gameObject.activeSelf) _startupFadeImg.transform.SetAsLastSibling();
            SelectOptionsTab(tabIndex, playAudio: false);
            RefreshGraphicsUI();
            _graphicsScreen.SetActive(true);
        }

        public void SelectOptionsTab(int tabIndex, bool playAudio = true)
        {
            _optionsTabIndex = Mathf.Clamp(tabIndex, 0, 2);
            if (playAudio) PrimordiaAudio.Instance?.PlayUiClick();
            bool isGen = _optionsTabIndex == 0;
            bool isGfx = _optionsTabIndex == 1;
            bool isAud = _optionsTabIndex == 2;

            if (_optionsGenGroup != null) _optionsGenGroup.SetActive(isGen);
            if (_optionsGfxGroup != null) _optionsGfxGroup.SetActive(isGfx);
            if (_optionsAudioGroup != null) _optionsAudioGroup.SetActive(isAud);

            if (_optionsTabGenBtn != null)
                _optionsTabGenBtn.GetComponent<Image>().color = isGen ? PrimordiaPalette.UiPanelBgStrong : PrimordiaPalette.UiButtonNormal;
            if (_optionsTabGenBorder != null)
                _optionsTabGenBorder.color = isGen ? PrimordiaPalette.AnomalocarisGold : new Color(0.24f, 0.36f, 0.42f, 0.45f);
            if (_optionsTabGfxBtn != null)
                _optionsTabGfxBtn.GetComponent<Image>().color = isGfx ? PrimordiaPalette.UiPanelBgStrong : PrimordiaPalette.UiButtonNormal;
            if (_optionsTabGfxBorder != null)
                _optionsTabGfxBorder.color = isGfx ? PrimordiaPalette.UiAccentCyan : new Color(0.24f, 0.36f, 0.42f, 0.45f);
            if (_optionsTabAudioBtn != null)
                _optionsTabAudioBtn.GetComponent<Image>().color = isAud ? PrimordiaPalette.UiPanelBgStrong : PrimordiaPalette.UiButtonNormal;
            if (_optionsTabAudioBorder != null)
                _optionsTabAudioBorder.color = isAud ? PrimordiaPalette.UiAccentEmerald : new Color(0.24f, 0.36f, 0.42f, 0.45f);
            RefreshGraphicsUI();
        }

        public void CloseGraphicsPanel()
        {
            if (_graphicsScreen == null || !_graphicsScreen.activeSelf) return;
            PrimordiaAudio.Instance?.PlayUiClick();
            _graphicsScreen.SetActive(false);
        }

        private void BuildGraphicsScreen(Transform parent)
        {
            _graphicsScreen = CreateFullscreenLayer("GraphicsScreen", parent);
            var scrim = _graphicsScreen.AddComponent<Image>();
            scrim.sprite = _solidSprite;
            scrim.color = new Color(0.02f, 0.04f, 0.06f, 0.82f);

            var modal = CreateSciFiPanel("GraphicsModal", _graphicsScreen.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(760f, 650f),
                out Image modalBorder, pivot: new Vector2(0.5f, 0.5f));
            modalBorder.color = PrimordiaPalette.UiAccentCyan;

            BindLoc(CreateText("GraphicsTitle", modal.transform, "", 23f, FontStyles.Bold, PrimordiaPalette.UiTextPrimary,
                new Vector2(0f, -20f), new Vector2(700f, 30f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f)), () => LocalizationManager.Get("options.title"));

            _optionsTabGenBtn = CreateSciFiButton("OptionsTabGenBtn", modal.transform, LocalizationManager.Get("options.tab_general"), 14.5f,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-216f, -58f), new Vector2(202f, 38f),
                out _optionsTabGenBorder, out _optionsTabGenLabel);
            BindLoc(_optionsTabGenLabel, () => LocalizationManager.Get("options.tab_general"));
            _optionsTabGenBtn.GetComponent<RectTransform>().pivot = new Vector2(0.5f, 1f);
            _optionsTabGenBtn.onClick.AddListener(() => SelectOptionsTab(0));

            _optionsTabGfxBtn = CreateSciFiButton("OptionsTabGfxBtn", modal.transform, LocalizationManager.Get("options.tab_graphics"), 14.5f,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -58f), new Vector2(202f, 38f),
                out _optionsTabGfxBorder, out _optionsTabGfxLabel);
            BindLoc(_optionsTabGfxLabel, () => LocalizationManager.Get("options.tab_graphics"));
            _optionsTabGfxBtn.GetComponent<RectTransform>().pivot = new Vector2(0.5f, 1f);
            _optionsTabGfxBtn.onClick.AddListener(() => SelectOptionsTab(1));

            _optionsTabAudioBtn = CreateSciFiButton("OptionsTabAudioBtn", modal.transform, LocalizationManager.Get("options.tab_audio"), 14.5f,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(216f, -58f), new Vector2(202f, 38f),
                out _optionsTabAudioBorder, out _optionsTabAudioLabel);
            BindLoc(_optionsTabAudioLabel, () => LocalizationManager.Get("options.tab_audio"));
            _optionsTabAudioBtn.GetComponent<RectTransform>().pivot = new Vector2(0.5f, 1f);
            _optionsTabAudioBtn.onClick.AddListener(() => SelectOptionsTab(2));

            _optionsGenGroup = CreateFullscreenLayer("OptionsGeneralGroup", modal.transform);
            _optionsGfxGroup = CreateFullscreenLayer("OptionsGraphicsGroup", modal.transform);
            _optionsAudioGroup = CreateFullscreenLayer("OptionsAudioGroup", modal.transform);

            const float labelX = 34f;
            const float labelW = 266f;
            const float ctrlX = 316f;
            const float ctrlW = 410f;
            const float rowH = 38f;
            float rowY = -114f;
            const float stepY = 48f;

            void AddRowLabel(Transform host, string name, string locKey, float y)
            {
                var lbl = CreateText(name, host, "", 13.5f, FontStyles.Bold, PrimordiaPalette.UiTextSecondary,
                    new Vector2(labelX, y), new Vector2(labelW, rowH), TextAlignmentOptions.Left,
                    new Vector2(0f, 1f), new Vector2(0f, 1f));
                ConfigureFitText(lbl, 10.5f, 13.5f, wrap: true);
                lbl.rectTransform.pivot = new Vector2(0f, 1f);
                BindLoc(lbl, () => LocalizationManager.Get(locKey));
            }

            void AddStepperRow(Transform host, string baseName, string locKey, float y,
                out Button prevBtn, out Button nextBtn, out TextMeshProUGUI valueText,
                UnityEngine.Events.UnityAction onPrev, UnityEngine.Events.UnityAction onNext)
            {
                AddRowLabel(host, baseName + "Label", locKey, y);

                prevBtn = CreateSciFiButton(baseName + "PrevBtn", host, "<", 15f,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(ctrlX, y), new Vector2(44f, rowH),
                    out _, out _);
                prevBtn.GetComponent<RectTransform>().pivot = new Vector2(0f, 1f);
                prevBtn.onClick.AddListener(() => { PrimordiaAudio.Instance?.PlayUiClick(); onPrev?.Invoke(); });

                var valPanel = CreateSciFiPanel(baseName + "ValueBg", host,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(ctrlX + 50f, y), new Vector2(ctrlW - 100f, rowH),
                    out _, pivot: new Vector2(0f, 1f));
                valPanel.GetComponent<Image>().color = new Color(0.04f, 0.08f, 0.11f, 0.84f);
                valueText = CreateText(baseName + "Value", valPanel.transform, "-", 13.5f, FontStyles.Bold, PrimordiaPalette.UiTextPrimary,
                    Vector2.zero, Vector2.zero, TextAlignmentOptions.Center, Vector2.zero, Vector2.one);
                ConfigureFitText(valueText, 11f, 13.5f);

                nextBtn = CreateSciFiButton(baseName + "NextBtn", host, ">", 15f,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(ctrlX + ctrlW - 44f, y), new Vector2(44f, rowH),
                    out _, out _);
                nextBtn.GetComponent<RectTransform>().pivot = new Vector2(0f, 1f);
                nextBtn.onClick.AddListener(() => { PrimordiaAudio.Instance?.PlayUiClick(); onNext?.Invoke(); });
            }

            void AddToggleRow(Transform host, string baseName, string locKey, float y,
                out Button btn, out Image border, out TextMeshProUGUI label,
                UnityEngine.Events.UnityAction onClick)
            {
                AddRowLabel(host, baseName + "Label", locKey, y);
                btn = CreateSciFiButton(baseName + "Btn", host, LocalizationManager.Get("common.on"), 13.5f,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(ctrlX, y), new Vector2(ctrlW, rowH),
                    out border, out label);
                btn.GetComponent<RectTransform>().pivot = new Vector2(0f, 1f);
                btn.onClick.AddListener(() => { PrimordiaAudio.Instance?.PlayUiClick(); onClick?.Invoke(); });
            }

            // ---- PESTANA GENERAL (IDIOMA Y TRADUCCIONES) ----
            AddStepperRow(_optionsGenGroup.transform, "GenLanguage", "options.language", -138f,
                out _genLangPrevBtn, out _genLangNextBtn, out _genLangValueText,
                () => GraphicsSettingsManager.Instance?.StepLanguage(-1),
                () => GraphicsSettingsManager.Instance?.StepLanguage(1));

            _genLangInfoText = CreateText("GenLanguageInfo", _optionsGenGroup.transform, "", 12.5f, FontStyles.Normal, PrimordiaPalette.UiTextSecondary,
                new Vector2(ctrlX, -184f), new Vector2(ctrlW, 22f), TextAlignmentOptions.Center,
                new Vector2(0f, 1f), new Vector2(0f, 1f));
            ConfigureFitText(_genLangInfoText, 10f, 12.5f);
            _genLangInfoText.rectTransform.pivot = new Vector2(0f, 1f);

            _genReloadLangsBtn = CreateSciFiButton("GenReloadLangsBtn", _optionsGenGroup.transform, LocalizationManager.Get("options.reload_languages"), 13.5f,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(ctrlX, -226f), new Vector2(ctrlW, rowH),
                out Image reloadLangBorder, out TextMeshProUGUI reloadLangLbl);
            BindLoc(reloadLangLbl, () => LocalizationManager.Get("options.reload_languages"));
            _genReloadLangsBtn.GetComponent<RectTransform>().pivot = new Vector2(0f, 1f);
            reloadLangBorder.color = PrimordiaPalette.AnomalocarisGold;
            _genReloadLangsBtn.onClick.AddListener(() =>
            {
                PrimordiaAudio.Instance?.PlayUiClick();
                GraphicsSettingsManager.Instance?.ReloadLanguages();
            });

            var reloadSub = BindLoc(CreateText("GenReloadLangsSub", _optionsGenGroup.transform, "", 12f, FontStyles.Normal, PrimordiaPalette.UiTextSecondary,
                new Vector2(ctrlX, -270f), new Vector2(ctrlW, 22f), TextAlignmentOptions.Center,
                new Vector2(0f, 1f), new Vector2(0f, 1f)), () => LocalizationManager.Get("options.reload_languages_sub"));
            ConfigureFitText(reloadSub, 10f, 12f);
            reloadSub.rectTransform.pivot = new Vector2(0f, 1f);

            // ---- PESTANA GRAFICOS ----
            // 1. Preset de Calidad
            AddRowLabel(_optionsGfxGroup.transform, "GfxPresetLabel", "options.gfx.preset", rowY);
            string[] presetKeys = { "options.gfx.preset_low", "options.gfx.preset_med", "options.gfx.preset_high" };
            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                float bw = 131f;
                float bx = ctrlX + i * (bw + 8.5f);
                _gfxPresetBtns[i] = CreateSciFiButton($"GfxPresetBtn_{i}", _optionsGfxGroup.transform, LocalizationManager.Get(presetKeys[idx]), 13.5f,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(bx, rowY), new Vector2(bw, rowH),
                    out _gfxPresetBorders[i], out TextMeshProUGUI pLbl);
                BindLoc(pLbl, () => LocalizationManager.Get(presetKeys[idx]));
                _gfxPresetBtns[i].GetComponent<RectTransform>().pivot = new Vector2(0f, 1f);
                _gfxPresetBtns[i].onClick.AddListener(() =>
                {
                    PrimordiaAudio.Instance?.PlayUiClick();
                    GraphicsSettingsManager.Instance?.SetQualityPreset((QualityPreset)idx);
                });
            }
            rowY -= stepY;

            // 2. Modo de Pantalla
            AddStepperRow(_optionsGfxGroup.transform, "GfxScreenMode", "options.gfx.screen_mode", rowY,
                out _gfxScreenModePrevBtn, out _gfxScreenModeNextBtn, out _gfxScreenModeValueText,
                () => StepDisplayScreenMode(-1), () => StepDisplayScreenMode(1));
            rowY -= stepY;

            // 3. Resolucion
            AddStepperRow(_optionsGfxGroup.transform, "GfxResolution", "options.gfx.resolution", rowY,
                out _gfxResPrevBtn, out _gfxResNextBtn, out _gfxResValueText,
                () => StepResolution(-1), () => StepResolution(1));
            rowY -= stepY;

            // 4. VSync
            AddToggleRow(_optionsGfxGroup.transform, "GfxVsync", "options.gfx.vsync", rowY,
                out _gfxVsyncBtn, out _gfxVsyncBorder, out _gfxVsyncText,
                () =>
                {
                    GraphicsSettingsManager gsm = GraphicsSettingsManager.Instance;
                    if (gsm != null) gsm.SetVSync(!gsm.VSyncEnabled);
                });
            rowY -= stepY;

            // 5. Limite de FPS directo (6 botones siempre activos; clic en limite apaga VSync automaticamente)
            AddRowLabel(_optionsGfxGroup.transform, "GfxFpsLabel", "options.gfx.fps_limit", rowY);
            string[] fpsLabels = { "30", "60", "90", "120", "144", LocalizationManager.Get("options.gfx.fps_unlimited") };
            int[] fpsOpts = GraphicsSettingsManager.FpsOptions;
            for (int i = 0; i < fpsOpts.Length; i++)
            {
                int val = fpsOpts[i];
                string tag = val < 0 ? "UNLIM" : val.ToString(CultureInfo.InvariantCulture);
                float fw = i == 1 ? 66f : 63f;
                float fx = ctrlX + i * 69f;
                _gfxFpsBtns[i] = CreateSciFiButton($"GfxFpsBtn_{tag}", _optionsGfxGroup.transform, fpsLabels[i], 12.5f,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(fx, rowY), new Vector2(fw, rowH),
                    out _gfxFpsBorders[i], out _gfxFpsBtnTexts[i]);
                if (val < 0)
                    BindLoc(_gfxFpsBtnTexts[i], () => LocalizationManager.Get("options.gfx.fps_unlimited"));
                _gfxFpsBtns[i].GetComponent<RectTransform>().pivot = new Vector2(0f, 1f);
                _gfxFpsBtns[i].onClick.AddListener(() =>
                {
                    PrimordiaAudio.Instance?.PlayUiClick();
                    GraphicsSettingsManager gsm = GraphicsSettingsManager.Instance;
                    if (gsm != null)
                    {
                        if (gsm.VSyncEnabled && val < 0)
                            gsm.SetVSync(false, save: false);
                        gsm.SetFpsLimit(val);
                    }
                });
            }
            rowY -= stepY;

            // 6. Escala de Render
            AddRowLabel(_optionsGfxGroup.transform, "GfxRenderScaleLabel", "options.gfx.render_scale", rowY);
            string[] scaleLabels = { "70%", "80%", "90%", "100%" };
            for (int i = 0; i < 4; i++)
            {
                int idx = i;
                float sw = 97f;
                float sx = ctrlX + i * (sw + 7.3f);
                _gfxScaleBtns[i] = CreateSciFiButton($"GfxScaleBtn_{scaleLabels[i]}", _optionsGfxGroup.transform, scaleLabels[i], 13f,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(sx, rowY), new Vector2(sw, rowH),
                    out _gfxScaleBorders[i], out _);
                _gfxScaleBtns[i].GetComponent<RectTransform>().pivot = new Vector2(0f, 1f);
                _gfxScaleBtns[i].onClick.AddListener(() =>
                {
                    PrimordiaAudio.Instance?.PlayUiClick();
                    float val = GraphicsSettingsManager.RenderScaleOptions[idx];
                    GraphicsSettingsManager.Instance?.SetRenderScale(val);
                });
            }
            rowY -= stepY;

            // 7. Bloom
            AddToggleRow(_optionsGfxGroup.transform, "GfxBloom", "options.gfx.bloom", rowY,
                out _gfxBloomBtn, out _gfxBloomBorder, out _gfxBloomText,
                () =>
                {
                    GraphicsSettingsManager gsm = GraphicsSettingsManager.Instance;
                    if (gsm != null) gsm.SetBloomEnabled(!gsm.BloomEnabled);
                });
            rowY -= stepY;

            // 8. Fauna/Particulas Ambientales
            AddToggleRow(_optionsGfxGroup.transform, "GfxAmbientFx", "options.gfx.ambient_fx", rowY,
                out _gfxAmbientBtn, out _gfxAmbientBorder, out _gfxAmbientText,
                () =>
                {
                    GraphicsSettingsManager gsm = GraphicsSettingsManager.Instance;
                    if (gsm != null) gsm.SetAmbientFxHigh(!gsm.AmbientFxHigh);
                });
            rowY -= stepY;

            // 9. Mostrar FPS
            AddToggleRow(_optionsGfxGroup.transform, "GfxShowFps", "options.gfx.show_fps", rowY,
                out _gfxShowFpsBtn, out _gfxShowFpsBorder, out _gfxShowFpsText,
                () =>
                {
                    GraphicsSettingsManager gsm = GraphicsSettingsManager.Instance;
                    if (gsm != null) gsm.SetShowFpsCounter(!gsm.ShowFpsCounter);
                });

            // ---- PESTANA AUDIO ----
            void AddAudioSliderRow(string baseName, string locKey, float y, float initVal,
                out Slider slider, out TextMeshProUGUI pctText, UnityEngine.Events.UnityAction<float> onVal)
            {
                AddRowLabel(_optionsAudioGroup.transform, baseName + "Label", locKey, y);
                slider = CreateSciFiSlider(baseName + "Slider", _optionsAudioGroup.transform,
                    new Vector2(ctrlX, y - 7f), new Vector2(ctrlW - 74f, 24f), initVal,
                    v =>
                    {
                        if (_optionsSuppressSliderCb) return;
                        onVal?.Invoke(v);
                    });
                pctText = CreateText(baseName + "Pct", _optionsAudioGroup.transform, $"{Mathf.RoundToInt(initVal * 100f)}%",
                    13.5f, FontStyles.Bold, PrimordiaPalette.UiAccentCyan,
                    new Vector2(ctrlX + ctrlW - 64f, y), new Vector2(64f, rowH), TextAlignmentOptions.Right,
                    new Vector2(0f, 1f), new Vector2(0f, 1f));
                ConfigureFitText(pctText, 11f, 13.5f);
                pctText.rectTransform.pivot = new Vector2(0f, 1f);
            }

            float audioY = -138f;
            float masterInit = GraphicsSettingsManager.Instance != null ? GraphicsSettingsManager.Instance.MasterVolume : 1f;
            float ambInit = GraphicsSettingsManager.Instance != null ? GraphicsSettingsManager.Instance.AmbientVolume : 0.58f;
            float sfxInit = GraphicsSettingsManager.Instance != null ? GraphicsSettingsManager.Instance.SfxVolume : 0.80f;

            AddAudioSliderRow("AudioMaster", "options.audio.master", audioY, masterInit,
                out _audioMasterSlider, out _audioMasterValText,
                v => GraphicsSettingsManager.Instance?.SetMasterVolume(v));
            audioY -= 66f;

            AddAudioSliderRow("AudioAmbient", "options.audio.ambient", audioY, ambInit,
                out _audioAmbientSlider, out _audioAmbientValText,
                v => GraphicsSettingsManager.Instance?.SetAmbientVolume(v));
            audioY -= 66f;

            AddAudioSliderRow("AudioSfx", "options.audio.sfx", audioY, sfxInit,
                out _audioSfxSlider, out _audioSfxValText,
                v => GraphicsSettingsManager.Instance?.SetSfxVolume(v));
            audioY -= 72f;

            AddRowLabel(_optionsAudioGroup.transform, "AudioMuteAllLabel", "options.audio.mute_all", audioY);
            _audioMuteBtn = CreateSciFiButton("AudioMuteAllBtn", _optionsAudioGroup.transform, LocalizationManager.Get("common.off"), 13.5f,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(ctrlX, audioY), new Vector2(ctrlW, rowH),
                out _audioMuteBorder, out _audioMuteText);
            _audioMuteBtn.GetComponent<RectTransform>().pivot = new Vector2(0f, 1f);
            _audioMuteBtn.onClick.AddListener(ToggleAudioMutedFromUI);

            var resetGfxBtn = CreateSciFiButton("GfxResetDefaultsBtn", modal.transform, LocalizationManager.Get("options.reset_defaults"), 14f,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-150f, 22f), new Vector2(246f, 44f),
                out Image rstGfxBorder, out TextMeshProUGUI rstDefaultsLbl);
            BindLoc(rstDefaultsLbl, () => LocalizationManager.Get("options.reset_defaults"));
            rstGfxBorder.color = PrimordiaPalette.UiAccentAmber;
            resetGfxBtn.onClick.AddListener(() =>
            {
                PrimordiaAudio.Instance?.PlayUiClick();
                GraphicsSettingsManager.Instance?.ResetToDefaults();
            });

            var closeGfxBtn = CreateSciFiButton("GfxCloseBtn", modal.transform, LocalizationManager.Get("common.back"), 14.5f,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(150f, 22f), new Vector2(246f, 44f),
                out Image closeGfxBorder, out TextMeshProUGUI closeGfxLbl);
            BindLoc(closeGfxLbl, () => LocalizationManager.Get("common.back"));
            closeGfxBorder.color = PrimordiaPalette.UiAccentCyan;
            closeGfxBtn.onClick.AddListener(CloseGraphicsPanel);

            SelectOptionsTab(0, playAudio: false);
            _graphicsScreen.SetActive(false);
        }

        private void StepDisplayScreenMode(int delta)
        {
            GraphicsSettingsManager gsm = GraphicsSettingsManager.Instance;
            if (gsm == null) return;
            int next = (((int)gsm.ScreenMode + delta) % 3 + 3) % 3;
            gsm.SetDisplayScreenMode((DisplayScreenMode)next);
        }

        private void StepResolution(int delta)
        {
            GraphicsSettingsManager gsm = GraphicsSettingsManager.Instance;
            if (gsm == null || gsm.AvailableResolutions.Count == 0) return;
            int idx = gsm.GetCurrentResolutionIndex();
            gsm.SetResolutionByIndex(idx + delta);
        }

        private void RefreshGraphicsUI()
        {
            GraphicsSettingsManager gsm = GraphicsSettingsManager.Instance;
            if (gsm == null) return;

            if (_genLangValueText != null)
                _genLangValueText.text = LocalizationManager.ActiveLanguageName;
            if (_genLangInfoText != null)
            {
                var info = LocalizationManager.GetActiveLanguageInfo();
                string author = info != null && !string.IsNullOrEmpty(info.Author) ? info.Author : "PRIMORDIA Team";
                int count = info != null ? info.KeyCount : 0;
                _genLangInfoText.text = LocalizationManager.Format("options.language_info", author, count);
            }

            for (int i = 0; i < 3; i++)
            {
                bool sel = (int)gsm.Preset == i;
                if (_gfxPresetBtns[i] != null)
                    _gfxPresetBtns[i].GetComponent<Image>().color = sel ? PrimordiaPalette.UiPanelBgStrong : PrimordiaPalette.UiButtonNormal;
                if (_gfxPresetBorders[i] != null)
                    _gfxPresetBorders[i].color = sel ? PrimordiaPalette.UiAccentEmerald : new Color(0.24f, 0.36f, 0.42f, 0.45f);
            }

            if (_gfxScreenModeValueText != null)
            {
                _gfxScreenModeValueText.text = LocalizationManager.Get(gsm.ScreenMode switch
                {
                    DisplayScreenMode.ExclusiveFullScreen => "options.gfx.mode_fullscreen",
                    DisplayScreenMode.Windowed => "options.gfx.mode_windowed",
                    _ => "options.gfx.mode_borderless"
                });
            }

            if (_gfxResValueText != null)
            {
                var list = gsm.AvailableResolutions;
                if (list.Count > 0)
                {
                    var r = list[gsm.GetCurrentResolutionIndex()];
                    _gfxResValueText.text = $"{r.width} × {r.height}";
                }
                else
                {
                    _gfxResValueText.text = $"{gsm.Current.resolutionWidth} × {gsm.Current.resolutionHeight}";
                }
            }

            bool vsync = gsm.VSyncEnabled;
            if (_gfxVsyncText != null) _gfxVsyncText.text = LocalizationManager.Get(vsync ? "common.on" : "common.off");
            if (_gfxVsyncBorder != null) _gfxVsyncBorder.color = vsync ? PrimordiaPalette.UiAccentEmerald : PrimordiaPalette.UiAccentAmber;

            int[] fpsOpts = GraphicsSettingsManager.FpsOptions;
            for (int i = 0; i < fpsOpts.Length; i++)
            {
                if (_gfxFpsBtns[i] == null) continue;
                _gfxFpsBtns[i].interactable = true;
                bool sel = !vsync && gsm.FpsLimit == fpsOpts[i];
                _gfxFpsBtns[i].GetComponent<Image>().color = sel ? PrimordiaPalette.UiPanelBgStrong : PrimordiaPalette.UiButtonNormal;
                if (_gfxFpsBorders[i] != null)
                {
                    _gfxFpsBorders[i].color = sel
                        ? PrimordiaPalette.UiAccentEmerald
                        : (fpsOpts[i] == 60 ? new Color(0.28f, 0.65f, 0.72f, 0.75f) : new Color(0.24f, 0.36f, 0.42f, 0.45f));
                }
                if (_gfxFpsBtnTexts[i] != null)
                    _gfxFpsBtnTexts[i].color = vsync && !sel ? PrimordiaPalette.UiTextSecondary : PrimordiaPalette.UiTextPrimary;
            }

            for (int i = 0; i < 4; i++)
            {
                bool sel = Mathf.Abs(gsm.RenderScale - GraphicsSettingsManager.RenderScaleOptions[i]) < 0.03f;
                if (_gfxScaleBtns[i] != null)
                    _gfxScaleBtns[i].GetComponent<Image>().color = sel ? PrimordiaPalette.UiPanelBgStrong : PrimordiaPalette.UiButtonNormal;
                if (_gfxScaleBorders[i] != null)
                    _gfxScaleBorders[i].color = sel ? PrimordiaPalette.UiAccentCyan : new Color(0.24f, 0.36f, 0.42f, 0.45f);
            }

            if (_gfxBloomText != null) _gfxBloomText.text = LocalizationManager.Get(gsm.BloomEnabled ? "common.on" : "common.off");
            if (_gfxBloomBorder != null) _gfxBloomBorder.color = gsm.BloomEnabled ? PrimordiaPalette.UiAccentEmerald : PrimordiaPalette.UiAccentAmber;

            if (_gfxAmbientText != null) _gfxAmbientText.text = LocalizationManager.Get(gsm.AmbientFxHigh ? "common.high" : "common.low");
            if (_gfxAmbientBorder != null) _gfxAmbientBorder.color = gsm.AmbientFxHigh ? PrimordiaPalette.UiAccentEmerald : PrimordiaPalette.UiAccentAmber;

            if (_gfxShowFpsText != null) _gfxShowFpsText.text = LocalizationManager.Get(gsm.ShowFpsCounter ? "common.on" : "common.off");
            if (_gfxShowFpsBorder != null) _gfxShowFpsBorder.color = gsm.ShowFpsCounter ? PrimordiaPalette.UiAccentCyan : new Color(0.24f, 0.36f, 0.42f, 0.45f);
            if (_fpsCounterText != null) _fpsCounterText.gameObject.SetActive(gsm.ShowFpsCounter);

            _optionsSuppressSliderCb = true;
            if (_audioMasterSlider != null) _audioMasterSlider.value = gsm.MasterVolume;
            if (_audioAmbientSlider != null) _audioAmbientSlider.value = gsm.AmbientVolume;
            if (_audioSfxSlider != null) _audioSfxSlider.value = gsm.SfxVolume;
            if (_ambientSlider != null) _ambientSlider.value = gsm.AmbientVolume;
            if (_sfxSlider != null) _sfxSlider.value = gsm.SfxVolume;
            _optionsSuppressSliderCb = false;

            if (_audioMasterValText != null) _audioMasterValText.text = $"{Mathf.RoundToInt(gsm.MasterVolume * 100f)}%";
            if (_audioAmbientValText != null) _audioAmbientValText.text = $"{Mathf.RoundToInt(gsm.AmbientVolume * 100f)}%";
            if (_audioSfxValText != null) _audioSfxValText.text = $"{Mathf.RoundToInt(gsm.SfxVolume * 100f)}%";
            if (_audioMuteText != null) _audioMuteText.text = LocalizationManager.Get(gsm.AudioMuted ? "common.on" : "common.off");
            if (_audioMuteBorder != null) _audioMuteBorder.color = gsm.AudioMuted ? PrimordiaPalette.PredatorCrimson : PrimordiaPalette.UiAccentEmerald;
            RefreshMuteLabel();
        }

        private void RefreshAllData()
        {
            EconomyManager eco = EconomyManager.Instance;
            if (eco == null) return;

            int rawScale = ScaleSpaceManager.Instance != null ? ScaleSpaceManager.Instance.ActiveScaleIndex : 1;
            int activeScale = _pendingTransitionScale > 0
                ? _pendingTransitionScale
                : ((ScaleSpaceManager.Instance != null && ScaleSpaceManager.Instance.IsTransitioning && eco.CurrentScaleIndex > rawScale)
                    ? eco.CurrentScaleIndex
                    : rawScale);
            ScaleRig activeRig = ScaleSpaceManager.Instance != null ? ScaleSpaceManager.Instance.ActiveRig : null;

            if (eco.DisplayLevel > _lastObservedLevel)
            {
                _lastObservedLevel = eco.DisplayLevel;
                _levelUpGlowTimer = 0.55f;
            }
            else if (eco.DisplayLevel < _lastObservedLevel)
            {
                _lastObservedLevel = eco.DisplayLevel;
            }

            if (_scaleHeaderText != null)
            {
                string eraTitle = activeScale >= 3
                    ? LocalizationManager.Get("hud.era3_name")
                    : (activeScale >= 2 ? LocalizationManager.Get("hud.era2_name") : LocalizationManager.Get("hud.era1_name"));
                _scaleHeaderText.text = eraTitle;
            }
            if (_timelineHudEpochText != null)
            {
                int curYearM = GetEvolutionYearMillions(activeScale, eco.CurrentTaxonomicStage);
                _timelineHudEpochText.text = FormatTimelineYear(curYearM, compactHud: true);
            }
            if (_scaleSubtitleText != null)
            {
                _scaleSubtitleText.text = eco.CurrentSpeciesName.ToUpperInvariant();
                _scaleSubtitleText.color = eco.CurrentTaxonomicStage >= 3
                    ? PrimordiaPalette.AnomalocarisGold
                    : GetDynamicEmblemColor(activeScale, eco.CurrentTaxonomicStage);
            }

            if (_biomassValueText != null)
                _biomassValueText.text = LocalizationManager.Format("common.level_short", eco.DisplayLevel);

            if (_xpBarFill != null)
                _xpBarFill.fillAmount = eco.CurrentLevelXpNormalized;

            if (_nextEvolutionText != null && _nextEvolutionBarFill != null)
            {
                int targetLvl = eco.NextEvolutionTargetLevel;
                if (targetLvl <= 0)
                {
                    _nextEvolutionText.text = LocalizationManager.Get("hud.apex_reached");
                    _nextEvolutionText.color = PrimordiaPalette.AnomalocarisGold;
                    _nextEvolutionBarFill.fillAmount = 1f;
                    _nextEvolutionBarFill.color = PrimordiaPalette.AnomalocarisGold;
                }
                else
                {
                    string nextName = eco.NextEvolutionSpeciesName.ToUpperInvariant();
                    int nextDispLvl = eco.NextEvolutionTargetDisplayLevel;
                    _nextEvolutionText.text = !string.IsNullOrEmpty(nextName) && nextDispLvl > 0
                        ? LocalizationManager.Format("hud.next_evo_named", nextName, nextDispLvl)
                        : LocalizationManager.Get("hud.next_evo");
                    _nextEvolutionText.color = PrimordiaPalette.Hex("#C084FC");
                    _nextEvolutionBarFill.fillAmount = eco.NextEvolutionProgressNormalized;
                    _nextEvolutionBarFill.color = PrimordiaPalette.Hex("#A855F7");
                }
            }

            if (_masteryText != null)
            {
                int totalAdaptations = eco.TotalPurchasedLevelsInScale;
                _masteryText.text = eco.HasPendingSkillPoints
                    ? LocalizationManager.Format("hud.pending_points", eco.PendingSkillPoints)
                    : LocalizationManager.Format("hud.adaptations_count", totalAdaptations);
                _masteryText.color = eco.HasPendingSkillPoints ? PrimordiaPalette.AnomalocarisGold : PrimordiaPalette.UiAccentCyan;
            }

            if (_dnaHudBadgeText != null)
            {
                int ksCount = eco.UnlockedKeystones != null ? eco.UnlockedKeystones.Count : 0;
                EvolutionBranch dom = eco.DominantBranch;
                if (ksCount == 0 && dom == EvolutionBranch.None)
                {
                    _dnaHudBadgeText.text = LocalizationManager.Get("hud.dna_badge_base");
                    _dnaHudBadgeText.color = new Color(0.60f, 0.86f, 0.91f, 0.88f);
                }
                else
                {
                    string pName = GetPathShortName(dom);
                    _dnaHudBadgeText.text = LocalizationManager.Format("hud.dna_badge_path", pName, ksCount);
                    _dnaHudBadgeText.color = EconomyManager.GetBranchAccentColor(dom);
                }
            }

            if (_expandScaleButton != null)
            {
                bool isPlaying = PrimordiaGameController.Instance == null || PrimordiaGameController.Instance.Mode == PrimordiaMode.Playing;
                bool showAscend12 = (activeScale == 1 || activeScale == 2) && eco.CanAscendNextEra;
                bool showFinalE3 = activeScale >= 3 && eco.CanOpenEra3FinalBifurcation;
                bool showExpand = isPlaying && !_dnaAnimActive && (showAscend12 || showFinalE3) && (ScaleSpaceManager.Instance == null || !ScaleSpaceManager.Instance.IsTransitioning);
                _expandScaleButton.gameObject.SetActive(showExpand);
                if (showExpand && _expandButtonLabel != null)
                    _expandButtonLabel.text = LocalizationManager.Get(
                        activeScale == 1 ? "hud.ascend_era2_btn" : (activeScale == 2 ? "hud.ascend_era3_btn" : "hud.era3_final_bifurcation_btn"));
            }

            if (_mycorrhizalHudText != null)
            {
                EvolutionBranch e3Path = PlayerOrganismController.ResolveEra3Pathway(eco);
                bool showNet = activeScale >= 3 && Scale3MycorrhizalRig.Instance != null && e3Path == EvolutionBranch.Symbiotic;
                if (_mycorrhizalHudText.gameObject.activeSelf != showNet)
                    _mycorrhizalHudText.gameObject.SetActive(showNet);
                if (showNet)
                {
                    var rig3 = Scale3MycorrhizalRig.Instance;
                    int pct = Mathf.RoundToInt(rig3.CurrentTerraformProgress * 100f);
                    string bonus = rig3.IsPlayerOnLitVeinNow ? LocalizationManager.Get("hud.mycorrhizal_bonus") : "";
                    _mycorrhizalHudText.text = LocalizationManager.Format("hud.mycorrhizal_net", rig3.AwakeMotherNodeCount, rig3.TotalMotherNodes, pct) + bonus;
                }
            }

            if (_era3GoalHudText != null)
            {
                bool showGoal = activeScale >= 3 && (Scale3MycorrhizalRig.Instance != null || Scale3ChunkManager.Instance != null);
                if (_era3GoalHudText.gameObject.activeSelf != showGoal)
                    _era3GoalHudText.gameObject.SetActive(showGoal);
                if (showGoal)
                {
                    EvolutionBranch e3Path = PlayerOrganismController.ResolveEra3Pathway(eco);
                    bool pathGoalDone = PrimordiaGameController.Instance != null && PrimordiaGameController.Instance.IsEra3PathwayGoalMet(eco);
                    string doneMark = pathGoalDone ? "  " + LocalizationManager.Get("hud.check_done") : string.Empty;
                    string line1;
                    if (e3Path == EvolutionBranch.Seismic)
                    {
                        int colDef = PredatorManager.Instance != null ? Mathf.Min(1, PredatorManager.Instance.Era3ColossiDefeated) : 0;
                        int pSlain = PredatorManager.Instance != null ? Mathf.Min(10, PredatorManager.Instance.Era3PredatorsSlain) : 0;
                        line1 = LocalizationManager.Format("hud.era3_goal_sei", colDef, 1, pSlain, 10) + doneMark;
                    }
                    else if (e3Path == EvolutionBranch.TechRadioactive)
                    {
                        Scale3ChunkManager cm = Scale3ChunkManager.Instance;
                        int assim = cm != null ? Mathf.Min(Scale3ChunkManager.TargetAssimilatedRuins, cm.AssimilatedRuinCount) : 0;
                        string corePart = string.Empty;
                        if (cm != null && PlayerOrganismController.Instance != null
                            && cm.IsInRadioactiveCore(PlayerOrganismController.Instance.transform.position, out _, out _, out int rIdx)
                            && rIdx >= 0 && !cm.IsRuinAssimilated(rIdx))
                        {
                            corePart = " · " + LocalizationManager.Format("hud.era3_ruin_core_progress", cm.GetRuinShardProgress(rIdx), Scale3ChunkManager.ShardsRequiredPerRuin);
                        }
                        line1 = LocalizationManager.Format("hud.era3_goal_bio", assim, Scale3ChunkManager.TargetAssimilatedRuins) + corePart + doneMark;
                    }
                    else
                    {
                        var rig3 = Scale3MycorrhizalRig.Instance;
                        int awake = rig3 != null ? rig3.AwakeMotherNodeCount : 0;
                        int total = rig3 != null ? rig3.TotalMotherNodes : 7;
                        line1 = LocalizationManager.Format("hud.era3_goal_sym", awake, total) + doneMark;
                    }

                    if (!eco.Era3ClimaxSeen)
                    {
                        string ok = LocalizationManager.Get("hud.check_done");
                        string pend = LocalizationManager.Get("hud.check_pending");
                        string line2 = LocalizationManager.Format("hud.era3_climax_checklist",
                            eco.HasEra3FinalForm ? ok : pend,
                            eco.HasEra3ThirdMutation ? ok : pend);
                        _era3GoalHudText.text = $"{line1}\n{line2}";
                    }
                    else
                    {
                        _era3GoalHudText.text = line1;
                    }
                }
            }

            RefreshPendingPointsPill(PrimordiaGameController.Instance == null || PrimordiaGameController.Instance.Mode == PrimordiaMode.Playing);

            RefreshDevOverlay(PrimordiaGameController.Instance != null && PrimordiaGameController.Instance.DevModeEnabled);
            RefreshInspectorButtons(activeScale);
            RefreshMuteLabel();
            RefreshCodexUI();
        }

        private void RefreshPendingPointsPill(bool playingMode)
        {
            if (_pendingPointsPillObj == null || _pendingPointsPillText == null) return;
            EconomyManager eco = EconomyManager.Instance;
            int pts = eco != null ? eco.PendingSkillPoints : 0;
            bool hasBranch = eco != null && eco.HasAnyUpgradeablePassiveBranch;
            bool ksPending = PrimordiaGameController.Instance != null && PrimordiaGameController.Instance.HasPendingKeystoneChoice;
            _lastPendingPointsPillCount = pts;
            _lastPendingKeystonePillVisible = ksPending;
            _lastPendingPillPlaying = playingMode;
            _lastPendingPillHasBranch = hasBranch;
            bool showPill = playingMode && eco != null && eco.HasPendingSkillPoints && hasBranch;
            if (_pendingPointsPillObj.activeSelf != showPill)
                _pendingPointsPillObj.SetActive(showPill);
            if (showPill)
            {
                _pendingPointsPillObj.transform.SetAsLastSibling();
                _pendingPointsPillText.text = pts == 1
                    ? LocalizationManager.Get("hud.pill_single")
                    : LocalizationManager.Format("hud.pill_multi", pts);
            }

            if (_pendingKeystonePillObj != null && _pendingKeystonePillObj.activeSelf)
                _pendingKeystonePillObj.SetActive(false);

            if (_toxicWarningText != null)
            {
                float warnY = -320f;
                _toxicWarningText.rectTransform.anchoredPosition = new Vector2(28f, warnY);
            }
        }

        private void RefreshDevOverlay(bool devEnabled)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (_devOverlayObj != null && _devOverlayObj.activeSelf != devEnabled)
                _devOverlayObj.SetActive(devEnabled);
#endif
        }

        private void OnAbilityUpgraded(bool isVortex, int newLevel)
        {
            PrimordiaAudio.Instance?.PlayMutationChord();
            RefreshAllData();
        }

        private void OnActiveAbilityUpgraded(int abilitySlot, int newLevel)
        {
            PrimordiaAudio.Instance?.PlayMutationChord();
            RefreshAllData();
        }

        private void OnBichopediaEntryDiscovered(CodexEntry entry)
        {
            if (entry == null) return;
            PrimordiaAudio.Instance?.PlayBichopediaRegister();
            RefreshCodexUI();
        }

        private void OnLeviathanEntered(string headline, string leviathanName)
        {
            RefreshCodexUI();
        }

        private void RefreshInspectorButtons(int activeScale)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (_inspect1Text != null)
                _inspect1Text.color = activeScale == 1 ? PrimordiaPalette.UiAccentCyan : PrimordiaPalette.UiTextSecondary;
            if (_inspect2Text != null)
                _inspect2Text.color = activeScale == 2 ? PrimordiaPalette.UiAccentCyan : PrimordiaPalette.UiTextSecondary;
            if (_inspect3Text != null)
                _inspect3Text.color = activeScale == 3 ? PrimordiaPalette.UiAccentCyan : PrimordiaPalette.UiTextSecondary;
#endif
        }

        public void SyncAudioControlsFromSettings()
        {
            RefreshGraphicsUI();
            RefreshMuteLabel();
        }

        private void ToggleAudioMutedFromUI()
        {
            GraphicsSettingsManager gsm = GraphicsSettingsManager.Instance;
            bool nextMuted = gsm != null
                ? !gsm.AudioMuted
                : (PrimordiaAudio.Instance != null && !PrimordiaAudio.Instance.IsMuted);

            if (gsm != null)
                gsm.SetAudioMuted(nextMuted, save: true);
            else
                PrimordiaAudio.Instance?.SetMuted(nextMuted);

            if (!nextMuted)
                PrimordiaAudio.Instance?.PlayUiClick();

            RefreshGraphicsUI();
            RefreshMuteLabel();
        }

        private void RefreshMuteLabel()
        {
            bool muted = GraphicsSettingsManager.Instance != null
                ? GraphicsSettingsManager.Instance.AudioMuted
                : (PrimordiaAudio.Instance != null && PrimordiaAudio.Instance.IsMuted);
            string label = LocalizationManager.Get(muted ? "hud.audio_muted" : "hud.audio_active");
            Color borderCol = muted ? PrimordiaPalette.PredatorCrimson : PrimordiaPalette.UiAccentEmerald;
            if (_muteLabelText != null) _muteLabelText.text = label;
            if (_titleMuteLabel != null) _titleMuteLabel.text = label;
            if (_titleMuteBorder != null) _titleMuteBorder.color = borderCol;
            if (_pauseMuteLabel != null) _pauseMuteLabel.text = label;
            if (_pauseMuteBorder != null) _pauseMuteBorder.color = borderCol;
        }

        private void OnUpgradePurchased(UpgradeBranchId id, int newLevel)
        {
            RefreshAllData();
        }

        private void OnScaleChanged(int scaleIdx)
        {
            _pendingTransitionScale = -1;
            if (scaleIdx == 2 && _lastSeenScale == 1)
            {
                EvolutionBranch e2Br = PlayerOrganismController.ResolveEra2SpacePathway(EconomyManager.Instance);
                string e2Suf = e2Br == EvolutionBranch.Seismic ? "sei" : (e2Br == EvolutionBranch.TechRadioactive ? "bio" : "sym");
                Color tCol = e2Br == EvolutionBranch.Seismic
                    ? PrimordiaPalette.Hex("#D9534F")
                    : (e2Br == EvolutionBranch.TechRadioactive ? PrimordiaPalette.Hex("#6BFF38") : PrimordiaPalette.Hex("#1FE0D4"));
                ShowCelebrationToast(
                    LocalizationManager.Get($"toast.unlock_space_{e2Suf}_title"),
                    LocalizationManager.Get($"toast.unlock_space_{e2Suf}_desc"),
                    tCol);
            }
            else if (scaleIdx >= 3 && _lastSeenScale < 3)
            {
                ShowCelebrationToast(
                    LocalizationManager.Get("toast.unlock_leap_title"),
                    LocalizationManager.Get("toast.unlock_leap_desc"),
                    PrimordiaPalette.Hex("#84CC16"));
            }
            _lastSeenScale = scaleIdx;
            RefreshCodexUI();
            RefreshAllData();
        }

        private void OnTransitionChanged(bool transitioning)
        {
            if (!transitioning)
                _pendingTransitionScale = -1;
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
            bg.sprite = _glassPanelSprite != null ? _glassPanelSprite : _solidSprite;
            bg.type = _glassPanelSprite != null ? Image.Type.Sliced : Image.Type.Simple;
            bg.color = PrimordiaPalette.UiPanelBg;

            var accentGo = new GameObject("TopAccentGlow");
            accentGo.transform.SetParent(go.transform, false);
            var aRt = accentGo.AddComponent<RectTransform>();
            aRt.anchorMin = new Vector2(0.05f, 1f);
            aRt.anchorMax = new Vector2(0.95f, 1f);
            aRt.pivot = new Vector2(0.5f, 1f);
            aRt.anchoredPosition = new Vector2(0f, -1f);
            aRt.sizeDelta = new Vector2(0f, 3f);
            borderImage = accentGo.AddComponent<Image>();
            borderImage.sprite = _accentHorizSprite != null ? _accentHorizSprite : _solidSprite;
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
            bg.sprite = _glassPanelSprite != null ? _glassPanelSprite : _solidSprite;
            bg.type = _glassPanelSprite != null ? Image.Type.Sliced : Image.Type.Simple;
            bg.color = PrimordiaPalette.UiButtonNormal;

            var btn = go.AddComponent<Button>();
            btn.targetGraphic = bg;
            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.15f, 1.35f, 1.4f, 1f);
            colors.pressedColor = new Color(0.8f, 0.9f, 0.95f, 1f);
            colors.disabledColor = new Color(0.45f, 0.50f, 0.52f, 0.55f);
            btn.colors = colors;

            var accentGo = new GameObject("SideAccentGlow");
            accentGo.transform.SetParent(go.transform, false);
            var aRt = accentGo.AddComponent<RectTransform>();
            aRt.anchorMin = new Vector2(0f, 0.16f);
            aRt.anchorMax = new Vector2(0f, 0.84f);
            aRt.pivot = new Vector2(0f, 0.5f);
            aRt.anchoredPosition = new Vector2(6f, 0f);
            aRt.sizeDelta = new Vector2(3f, 0f);
            borderImage = accentGo.AddComponent<Image>();
            borderImage.sprite = _accentVertSprite != null ? _accentVertSprite : _solidSprite;
            borderImage.color = PrimordiaPalette.UiBorderCyan;
            borderImage.raycastTarget = false;

            labelText = CreateText("Label", go.transform, label, fontSize, FontStyles.Bold, PrimordiaPalette.UiTextPrimary,
                Vector2.zero, Vector2.zero, TextAlignmentOptions.Center, Vector2.zero, Vector2.one);
            if (size.x <= 72f)
                SetEdgeOffsets(labelText.rectTransform, 4f, 2f, -4f, -2f);
            else
                SetEdgeOffsets(labelText.rectTransform, 12f, 3f, -10f, -3f);
            ConfigureFitText(labelText, Mathf.Max(8.8f, fontSize * 0.72f), fontSize, wrap: false);
            return btn;
        }

        private static void ConfigureFitText(TextMeshProUGUI tmp, float minSize, float maxSize, bool wrap = false, bool ellipsis = false)
        {
            if (tmp == null) return;
            tmp.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            // Usar siempre Truncate: LiberationSans SDF no incluye el glifo Ellipsis y TMP loguearia warning en cada rebuild
            tmp.overflowMode = TextOverflowModes.Truncate;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = minSize;
            tmp.fontSizeMax = maxSize;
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

            var hitImg = go.AddComponent<Image>();
            hitImg.sprite = _solidSprite;
            hitImg.color = new Color(0f, 0f, 0f, 0f);
            hitImg.raycastTarget = true;

            var bg = CreateRectImage("Background", go.transform, new Vector2(0f, 0.35f), new Vector2(1f, 0.65f), Vector2.zero, Vector2.zero,
                new Color(0.08f, 0.16f, 0.21f, 1f), _solidSprite);
            bg.raycastTarget = true;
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
            handle.raycastTarget = true;

            var slider = go.AddComponent<Slider>();
            slider.targetGraphic = handle;
            var sCols = slider.colors;
            sCols.normalColor = Color.white;
            sCols.highlightedColor = new Color(0.82f, 1.0f, 1.0f, 1f);
            sCols.pressedColor = PrimordiaPalette.UiAccentCyan;
            slider.colors = sCols;
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.value = initialValue;
            slider.onValueChanged.AddListener(onChanged);
            return slider;
        }

        private GameObject BuildCompassWidget(
            string name,
            Transform parent,
            Color bgCol,
            Color borderCol,
            string initialLabel,
            Color textCol,
            out Image bgImg,
            out Image borderImg,
            out RectTransform arrowRt,
            out Image arrowImg,
            out TextMeshProUGUI distText)
        {
            var obj = CreateSciFiPanel(name, parent,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(188f, 48f),
                out borderImg, pivot: new Vector2(0.5f, 0.5f));
            bgImg = obj.GetComponent<Image>();
            bgImg.color = bgCol;
            borderImg.color = borderCol;

            var arrowGo = new GameObject("CompassArrow");
            arrowGo.transform.SetParent(obj.transform, false);
            arrowRt = arrowGo.AddComponent<RectTransform>();
            arrowRt.anchorMin = new Vector2(0.5f, 0.5f);
            arrowRt.anchorMax = new Vector2(0.5f, 0.5f);
            arrowRt.pivot = new Vector2(0.5f, 0.5f);
            arrowRt.sizeDelta = new Vector2(28f, 28f);
            arrowImg = arrowGo.AddComponent<Image>();
            arrowImg.sprite = _arrowSprite;
            arrowImg.color = borderCol;
            arrowImg.raycastTarget = false;

            distText = CreateText("DistLabel", obj.transform, initialLabel,
                14f, FontStyles.Bold, textCol,
                Vector2.zero, Vector2.zero, TextAlignmentOptions.Center, Vector2.zero, Vector2.one);
            SetEdgeOffsets(distText.rectTransform, 14f, 2f, -14f, -2f);
            ConfigureFitText(distText, 10f, 14f, wrap: false);
            obj.SetActive(false);
            return obj;
        }

        // ------------------------------------------------------------------ Bloque 4 & 5: Impulso Alar, Susurros de Climax y Revelacion de Era IV

        private void UpdateWingImpulseUI()
        {
            if (_wingImpulseBarObj == null) return;
            EconomyManager eco = EconomyManager.Instance;
            PlayerOrganismController pl = PlayerOrganismController.Instance;
            PrimordiaGameController gc = PrimordiaGameController.Instance;
            bool playing = gc == null || gc.Mode == PrimordiaMode.Playing;
            int activeScale = ScaleSpaceManager.Instance != null ? ScaleSpaceManager.Instance.ActiveScaleIndex : 1;
            bool show = playing && activeScale >= 3 && eco != null && eco.SecretFlightUnlocked && pl != null
                && (pl.IsAirborneFlight || pl.WingImpulseNormalized < 0.995f);
            if (_wingImpulseBarObj.activeSelf != show)
                _wingImpulseBarObj.SetActive(show);
            if (!show) return;
            if (_wingImpulseFill != null)
            {
                _wingImpulseFill.fillAmount = pl.WingImpulseNormalized;
                _wingImpulseFill.color = Color.Lerp(PrimordiaPalette.UiAccentCyan, PrimordiaPalette.AnomalocarisGold, pl.WingImpulseNormalized);
            }
            if (_wingImpulseText != null)
                _wingImpulseText.text = $"{LocalizationManager.Get("hud.wing_impulse")} · {Mathf.RoundToInt(pl.WingImpulseNormalized * 100f)}%";
        }

        private void BuildEra3ClimaxOverlay(Transform parent)
        {
            _era3ClimaxOverlay = CreateFullscreenLayer("Era3ClimaxOverlay", parent);
            var dim = _era3ClimaxOverlay.AddComponent<Image>();
            dim.sprite = _solidSprite;
            dim.color = new Color(0.01f, 0.04f, 0.06f, 0.36f);
            dim.raycastTarget = false;

            var wrap = new GameObject("WhisperWrap");
            wrap.transform.SetParent(_era3ClimaxOverlay.transform, false);
            var wRt = wrap.AddComponent<RectTransform>();
            wRt.anchorMin = new Vector2(0.5f, 0.5f);
            wRt.anchorMax = new Vector2(0.5f, 0.5f);
            wRt.pivot = new Vector2(0.5f, 0.5f);
            wRt.anchoredPosition = new Vector2(0f, -18f);
            wRt.sizeDelta = new Vector2(920f, 160f);
            _climaxWhisperGroup = wrap.AddComponent<CanvasGroup>();

            _climaxWhisperText = CreateText("WhisperText", wrap.transform, "",
                28f, FontStyles.Italic, new Color(0.88f, 0.98f, 0.95f, 1f),
                Vector2.zero, Vector2.zero, TextAlignmentOptions.Center, Vector2.zero, Vector2.one);
            ConfigureFitText(_climaxWhisperText, 18f, 28f, wrap: true);

            _climaxSkipHintText = BindLoc(CreateText("ClimaxSkipHint", _era3ClimaxOverlay.transform, "",
                13f, FontStyles.Bold, new Color(0.76f, 0.92f, 0.90f, 0.72f),
                new Vector2(0f, 44f), new Vector2(460f, 28f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f)), () => LocalizationManager.Get("climax.skip_hint"));
            _climaxSkipHintText.rectTransform.pivot = new Vector2(0.5f, 0f);
            _climaxSkipHintText.gameObject.SetActive(false);

            _era3ClimaxOverlay.SetActive(false);
        }

        private void UpdateEra3ClimaxOverlay()
        {
            if (_era3ClimaxOverlay == null || !_era3ClimaxOverlay.activeSelf) return;
            PrimordiaGameController gc = PrimordiaGameController.Instance;
            if (gc == null || gc.Mode != PrimordiaMode.Era3Climax) return;

            int idx = gc.CurrentClimaxWhisperIndex;
            if (idx != _lastClimaxWhisperIdx && _climaxWhisperText != null)
            {
                _lastClimaxWhisperIdx = idx;
                EconomyManager eco = EconomyManager.Instance;
                EvolutionBranch cPath = PlayerOrganismController.ResolveEra3Pathway(eco);
                bool hasFlight = eco != null && eco.SecretFlightUnlocked;
                string w2Key = cPath == EvolutionBranch.TechRadioactive
                    ? "climax.whisper_2_tech"
                    : (cPath == EvolutionBranch.Seismic ? "climax.whisper_2_pred" : "climax.whisper_2_pure");
                string key = idx == 0 ? "climax.whisper_1"
                    : (idx == 1 ? w2Key
                    : (hasFlight ? "climax.whisper_3_flight" : "climax.whisper_3_earth"));
                _climaxWhisperText.text = LocalizationManager.Get(key);
            }

            if (_climaxWhisperGroup != null)
            {
                float segT = (gc.ClimaxElapsed % 1.4f) / 1.4f;
                float fade = segT < 0.2f ? segT / 0.2f : (segT > 0.82f ? (1f - segT) / 0.18f : 1f);
                _climaxWhisperGroup.alpha = Mathf.Clamp01(fade);
            }

            if (_climaxSkipHintText != null && _climaxSkipHintText.gameObject.activeSelf != gc.CanSkipClimax)
                _climaxSkipHintText.gameObject.SetActive(gc.CanSkipClimax);
        }

        private static string FormatCompactBiomass(double value)
        {
            if (value >= 1_000_000_000.0) return $"{value / 1_000_000_000.0:0.00}B";
            if (value >= 1_000_000.0) return $"{value / 1_000_000.0:0.00}M";
            if (value >= 10_000.0) return $"{value / 1_000.0:0.0}K";
            return $"{System.Math.Round(value):N0}";
        }

        private void BuildEra4RevealScreen(Transform parent)
        {
            _era4RevealScreen = CreateFullscreenLayer("Era4RevealScreen", parent);
            var dim = _era4RevealScreen.AddComponent<Image>();
            dim.sprite = _solidSprite;
            dim.color = new Color(0.01f, 0.025f, 0.042f, 0.92f);

            var modal = CreateSciFiPanel("Era4RevealModal", _era4RevealScreen.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1140f, 840f),
                out _era4ModalBorder, pivot: new Vector2(0.5f, 0.5f));
            modal.GetComponent<Image>().color = PrimordiaPalette.UiPanelBgStrong;
            _era4ModalBorder.color = PrimordiaPalette.AnomalocarisGold;

            // Cabecera de Fin de Demo
            var hdr = BindLoc(CreateText("Era4Header", modal.transform, "",
                25f, FontStyles.Bold, PrimordiaPalette.AnomalocarisGold,
                new Vector2(0f, -18f), new Vector2(1070f, 34f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f)), () => LocalizationManager.Get("era4.header"));
            hdr.rectTransform.pivot = new Vector2(0.5f, 1f);
            ConfigureFitText(hdr, 16f, 25f, wrap: false);

            var sub = BindLoc(CreateText("Era4Sub", modal.transform, "",
                12.5f, FontStyles.Bold, PrimordiaPalette.UiAccentCyan,
                new Vector2(0f, -52f), new Vector2(1040f, 20f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f)), () => LocalizationManager.Get("era4.subtitle"));
            sub.rectTransform.pivot = new Vector2(0.5f, 1f);
            ConfigureFitText(sub, 9.5f, 12.5f, wrap: false);

            // Izquierda cabecera: Emblema + Destino alcanzado
            var embBg = CreateRectImage("ApexEmblemRing", modal.transform,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(36f, -86f), new Vector2(64f, 64f),
                new Color(0.05f, 0.12f, 0.15f, 0.92f), _circleDiscSprite);
            embBg.rectTransform.pivot = new Vector2(0f, 1f);
            _era4ApexEmblemImg = CreateRectImage("ApexEmblemIcon", embBg.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(44f, 44f),
                PrimordiaPalette.AnomalocarisGold, _circleGlowRingSprite);
            _era4ApexEmblemImg.rectTransform.pivot = new Vector2(0.5f, 0.5f);

            _era4ApexTitleText = CreateText("ApexTitle", modal.transform, "",
                22f, FontStyles.Bold, PrimordiaPalette.UiTextPrimary,
                new Vector2(114f, -84f), new Vector2(548f, 30f), TextAlignmentOptions.Left);
            ConfigureFitText(_era4ApexTitleText, 14f, 22f, wrap: false);

            _era4ApexDescText = CreateText("ApexDesc", modal.transform, "",
                13f, FontStyles.Normal, new Color(0.84f, 0.92f, 0.94f, 0.95f),
                new Vector2(114f, -114f), new Vector2(548f, 42f), TextAlignmentOptions.TopLeft);
            ConfigureFitText(_era4ApexDescText, 10f, 13f, wrap: true);

            // Derecha cabecera: Insignia destacada de Forma Secreta
            var secretBadge = CreateSciFiPanel("Era4SecretBadge", modal.transform,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-30f, -80f), new Vector2(438f, 94f),
                out _era4SecretBadgeBorder, pivot: new Vector2(1f, 1f));
            _era4SecretBadgeBg = secretBadge.GetComponent<Image>();
            _era4SecretBadgeBg.color = new Color(0.06f, 0.08f, 0.10f, 0.94f);
            _era4SecretBadgeBorder.color = new Color(0.45f, 0.52f, 0.56f, 0.72f);

            _era4SecretBadgeTitleText = CreateText("SecretTitle", secretBadge.transform, "",
                13.5f, FontStyles.Bold, PrimordiaPalette.AnomalocarisGold,
                new Vector2(14f, -10f), new Vector2(410f, 24f), TextAlignmentOptions.Center);
            ConfigureFitText(_era4SecretBadgeTitleText, 9.8f, 13.5f, wrap: false);

            _era4SecretBadgeHintText = CreateText("SecretHint", secretBadge.transform, "",
                11.5f, FontStyles.Normal, PrimordiaPalette.UiTextSecondary,
                new Vector2(14f, -36f), new Vector2(410f, 50f), TextAlignmentOptions.Center);
            ConfigureFitText(_era4SecretBadgeHintText, 9.0f, 11.5f, wrap: true);

            // Divisor superior
            var topDiv = CreateRectImage("Era4TopDiv", modal.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -180f), new Vector2(1080f, 1.5f),
                new Color(0.32f, 0.72f, 0.78f, 0.40f), _solidSprite);
            topDiv.rectTransform.pivot = new Vector2(0.5f, 0.5f);

            // COLUMNA IZQUIERDA: Bloque 1 (Ramas y Evolucion) + Bloque 2 (Tiempos por Era)
            var evoBlock = CreateSciFiPanel("Era4BlockEvolution", modal.transform,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -192f), new Vector2(560f, 344f),
                out Image evoBorder, pivot: new Vector2(0f, 1f));
            evoBlock.GetComponent<Image>().color = new Color(0.024f, 0.064f, 0.092f, 0.94f);
            evoBorder.color = new Color(0.20f, 0.62f, 0.66f, 0.68f);

            var evoHdr = BindLoc(CreateText("EvoHdr", evoBlock.transform, "",
                12.5f, FontStyles.Bold, PrimordiaPalette.UiAccentCyan,
                new Vector2(18f, -12f), new Vector2(524f, 20f), TextAlignmentOptions.Left),
                () => LocalizationManager.Get("era4.block.evolution"));
            ConfigureFitText(evoHdr, 10f, 12.5f, wrap: false);

            _era4PathwayLineText = CreateText("PathwayLine", evoBlock.transform, "",
                15f, FontStyles.Bold, PrimordiaPalette.UiTextPrimary,
                new Vector2(18f, -38f), new Vector2(524f, 24f), TextAlignmentOptions.Left);
            ConfigureFitText(_era4PathwayLineText, 11f, 15f, wrap: false);

            _era4AffinityLineText = CreateText("AffinityLine", evoBlock.transform, "",
                12.5f, FontStyles.Bold, PrimordiaPalette.UiTextSecondary,
                new Vector2(18f, -64f), new Vector2(524f, 20f), TextAlignmentOptions.Left);
            ConfigureFitText(_era4AffinityLineText, 10f, 12.5f, wrap: false);

            var mutHdr = BindLoc(CreateText("MutHdr", evoBlock.transform, "",
                11f, FontStyles.Bold, PrimordiaPalette.AnomalocarisGold,
                new Vector2(18f, -94f), new Vector2(524f, 18f), TextAlignmentOptions.Left),
                () => LocalizationManager.Get("era4.block.mutations"));
            ConfigureFitText(mutHdr, 9f, 11f, wrap: false);

            _era4MutationsBodyText = CreateText("MutBody", evoBlock.transform, "",
                13f, FontStyles.Normal, PrimordiaPalette.UiTextPrimary,
                new Vector2(18f, -114f), new Vector2(524f, 106f), TextAlignmentOptions.TopLeft);
            ConfigureFitText(_era4MutationsBodyText, 10f, 13f, wrap: true);

            var skHdr = BindLoc(CreateText("SkHdr", evoBlock.transform, "",
                11f, FontStyles.Bold, PrimordiaPalette.UiAccentEmerald,
                new Vector2(18f, -228f), new Vector2(524f, 18f), TextAlignmentOptions.Left),
                () => LocalizationManager.Get("era4.block.max_skills"));
            ConfigureFitText(skHdr, 9f, 11f, wrap: false);

            _era4MaxSkillsBodyText = CreateText("SkBody", evoBlock.transform, "",
                12.5f, FontStyles.Normal, new Color(0.86f, 0.94f, 0.95f, 0.95f),
                new Vector2(18f, -248f), new Vector2(524f, 84f), TextAlignmentOptions.TopLeft);
            ConfigureFitText(_era4MaxSkillsBodyText, 9.5f, 12.5f, wrap: true);

            // Bloque 2: Tiempos por Era
            var timeBlock = CreateSciFiPanel("Era4BlockTimes", modal.transform,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -548f), new Vector2(560f, 198f),
                out Image timeBorder, pivot: new Vector2(0f, 1f));
            timeBlock.GetComponent<Image>().color = new Color(0.024f, 0.064f, 0.092f, 0.94f);
            timeBorder.color = new Color(0.84f, 0.68f, 0.28f, 0.68f);

            var timeHdr = BindLoc(CreateText("TimeHdr", timeBlock.transform, "",
                12.5f, FontStyles.Bold, PrimordiaPalette.AnomalocarisGold,
                new Vector2(18f, -12f), new Vector2(524f, 20f), TextAlignmentOptions.Left),
                () => LocalizationManager.Get("era4.block.times"));
            ConfigureFitText(timeHdr, 10f, 12.5f, wrap: false);

            _era4TimeEra1Text = CreateText("TimeE1", timeBlock.transform, "",
                14f, FontStyles.Normal, PrimordiaPalette.UiTextPrimary,
                new Vector2(18f, -44f), new Vector2(524f, 26f), TextAlignmentOptions.Left);
            ConfigureFitText(_era4TimeEra1Text, 11f, 14f, wrap: false);

            _era4TimeEra2Text = CreateText("TimeE2", timeBlock.transform, "",
                14f, FontStyles.Normal, PrimordiaPalette.UiTextPrimary,
                new Vector2(18f, -76f), new Vector2(524f, 26f), TextAlignmentOptions.Left);
            ConfigureFitText(_era4TimeEra2Text, 11f, 14f, wrap: false);

            _era4TimeEra3Text = CreateText("TimeE3", timeBlock.transform, "",
                14f, FontStyles.Normal, PrimordiaPalette.UiTextPrimary,
                new Vector2(18f, -108f), new Vector2(524f, 26f), TextAlignmentOptions.Left);
            ConfigureFitText(_era4TimeEra3Text, 11f, 14f, wrap: false);

            var tDiv = CreateRectImage("TimeDiv", timeBlock.transform,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -142f), new Vector2(-36f, 1.5f),
                new Color(0.95f, 0.78f, 0.35f, 0.50f), _solidSprite);
            tDiv.rectTransform.offsetMin = new Vector2(18f, -143f);
            tDiv.rectTransform.offsetMax = new Vector2(-18f, -141.5f);

            _era4TimeTotalText = CreateText("TimeTotal", timeBlock.transform, "",
                17f, FontStyles.Bold, PrimordiaPalette.AnomalocarisGold,
                new Vector2(18f, -152f), new Vector2(524f, 32f), TextAlignmentOptions.Left);
            ConfigureFitText(_era4TimeTotalText, 12.5f, 17f, wrap: false);

            // COLUMNA DERECHA: Bloque 3 — Registro Completo de la Partida (grid 2x4 = 8 tarjetas)
            var statsBlock = CreateSciFiPanel("Era4BlockStats", modal.transform,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-30f, -192f), new Vector2(506f, 556f),
                out Image statsBorder, pivot: new Vector2(1f, 1f));
            statsBlock.GetComponent<Image>().color = new Color(0.024f, 0.064f, 0.092f, 0.94f);
            statsBorder.color = new Color(0.20f, 0.62f, 0.66f, 0.68f);

            var statsHdr = BindLoc(CreateText("StatsHdr", statsBlock.transform, "",
                12.5f, FontStyles.Bold, PrimordiaPalette.UiAccentCyan,
                new Vector2(18f, -12f), new Vector2(470f, 20f), TextAlignmentOptions.Left),
                () => LocalizationManager.Get("era4.block.stats"));
            ConfigureFitText(statsHdr, 10f, 12.5f, wrap: false);

            for (int i = 0; i < 8; i++)
            {
                int col = i % 2;
                int row = i / 2;
                float px = 18f + col * 240f;
                float py = -44f - row * 124f;
                var tile = CreateSciFiPanel($"Era4Stat_{i}", statsBlock.transform,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(px, py), new Vector2(230f, 108f),
                    out Image tb, pivot: new Vector2(0f, 1f));
                tile.GetComponent<Image>().color = new Color(0.03f, 0.085f, 0.118f, 0.94f);
                tb.color = new Color(0.16f, 0.56f, 0.58f, 0.60f);
                var h = CreateText("Hdr", tile.transform, "", 11f, FontStyles.Bold, PrimordiaPalette.UiTextSecondary,
                    new Vector2(10f, -14f), new Vector2(210f, 26f), TextAlignmentOptions.Center);
                ConfigureFitText(h, 8.5f, 11f, wrap: true);
                var v = CreateText("Val", tile.transform, "--", 22f, FontStyles.Bold, PrimordiaPalette.UiTextPrimary,
                    new Vector2(10f, -46f), new Vector2(210f, 44f), TextAlignmentOptions.Center);
                ConfigureFitText(v, 13f, 22f, wrap: false);
                _era4StatHeaders[i] = h;
                _era4StatValues[i] = v;
            }

            // Pie: botones de salida
            var contBtn = CreateSciFiButton("Era4ContinueBtn", modal.transform, LocalizationManager.Get("era4.btn.continue"), 15f,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-192f, 28f), new Vector2(360f, 48f),
                out Image contB, out TextMeshProUGUI contLbl);
            BindLoc(contLbl, () => LocalizationManager.Get("era4.btn.continue"));
            contB.color = PrimordiaPalette.UiAccentEmerald;
            contBtn.GetComponent<RectTransform>().pivot = new Vector2(0.5f, 0f);
            contBtn.onClick.AddListener(() => PrimordiaGameController.Instance?.ContinueExploringAfterEra4Reveal());

            var menuBtn = CreateSciFiButton("Era4MenuBtn", modal.transform, LocalizationManager.Get("era4.btn.menu"), 15f,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(192f, 28f), new Vector2(360f, 48f),
                out Image menuB, out TextMeshProUGUI menuLbl);
            BindLoc(menuLbl, () => LocalizationManager.Get("era4.btn.menu"));
            menuB.color = PrimordiaPalette.UiAccentCyan;
            menuBtn.GetComponent<RectTransform>().pivot = new Vector2(0.5f, 0f);
            menuBtn.onClick.AddListener(() => PrimordiaGameController.Instance?.ReturnToMainMenuWithoutDeletingSave());

            _era4RevealScreen.SetActive(false);
        }

        private static string FormatPlayTime(float totalSeconds)
        {
            int secs = Mathf.Max(0, Mathf.FloorToInt(totalSeconds));
            int h = secs / 3600;
            int m = (secs % 3600) / 60;
            int s = secs % 60;
            return h > 0 ? $"{h}:{m:00}:{s:00}" : $"{m:00}:{s:00}";
        }

        private void PopulateEra4RevealScreen()
        {
            EconomyManager eco = EconomyManager.Instance;
            Scale3MycorrhizalRig rig = Scale3MycorrhizalRig.Instance;
            bool hasFlight = eco != null && eco.SecretFlightUnlocked;
            EvolutionBranch dom = PlayerOrganismController.ResolveEra3Pathway(eco);

            string titleKey, descKey;
            Color accent;
            Sprite emblem;
            if (dom == EvolutionBranch.Symbiotic)
            {
                titleKey = "era4.apex.symbiotic.title";
                descKey = "era4.apex.symbiotic.desc";
                accent = EconomyManager.GetBranchAccentColor(EvolutionBranch.Symbiotic);
                emblem = _iconVortexSprite;
            }
            else if (dom == EvolutionBranch.Seismic)
            {
                titleKey = "era4.apex.seismic.title";
                descKey = "era4.apex.seismic.desc";
                accent = EconomyManager.GetBranchAccentColor(EvolutionBranch.Seismic);
                emblem = _iconSpineVolleySprite != null ? _iconSpineVolleySprite : _iconLeapSprite;
            }
            else if (dom == EvolutionBranch.TechRadioactive)
            {
                titleKey = "era4.apex.techrad.title";
                descKey = "era4.apex.techrad.desc";
                accent = EconomyManager.GetBranchAccentColor(EvolutionBranch.TechRadioactive);
                emblem = _iconElectrolyticSprite != null ? _iconElectrolyticSprite : _iconVenomSprite;
            }
            else if (hasFlight)
            {
                titleKey = "era4.apex.aerial.title";
                descKey = "era4.apex.aerial.desc";
                accent = PrimordiaPalette.AnomalocarisGold;
                emblem = _iconLeapSprite;
            }
            else
            {
                titleKey = "era4.apex.none.title";
                descKey = "era4.apex.none.desc";
                accent = PrimordiaPalette.UiAccentCyan;
                emblem = _iconDashSprite;
            }

            if (_era4ModalBorder != null) _era4ModalBorder.color = accent;
            if (_era4ApexTitleText != null)
            {
                _era4ApexTitleText.text = LocalizationManager.Get(titleKey);
                _era4ApexTitleText.color = accent;
            }
            if (_era4ApexDescText != null) _era4ApexDescText.text = LocalizationManager.Get(descKey);
            if (_era4ApexEmblemImg != null)
            {
                _era4ApexEmblemImg.sprite = emblem != null ? emblem : _circleGlowRingSprite;
                _era4ApexEmblemImg.color = accent;
            }

            // Insignia destacada de Forma Secreta
            if (_era4SecretBadgeBorder != null)
                _era4SecretBadgeBorder.color = hasFlight ? PrimordiaPalette.AnomalocarisGold : new Color(0.45f, 0.52f, 0.56f, 0.72f);
            if (_era4SecretBadgeBg != null)
                _era4SecretBadgeBg.color = hasFlight ? new Color(0.14f, 0.11f, 0.03f, 0.96f) : new Color(0.05f, 0.07f, 0.09f, 0.94f);
            if (_era4SecretBadgeTitleText != null)
            {
                _era4SecretBadgeTitleText.text = LocalizationManager.Get(hasFlight ? "era4.secret.unlocked_title" : "era4.secret.locked_title");
                _era4SecretBadgeTitleText.color = hasFlight ? PrimordiaPalette.AnomalocarisGold : new Color(0.72f, 0.78f, 0.82f, 0.90f);
            }
            if (_era4SecretBadgeHintText != null)
            {
                if (hasFlight)
                {
                    _era4SecretBadgeHintText.text = LocalizationManager.Get("era4.secret.unlocked_hint");
                    _era4SecretBadgeHintText.color = new Color(0.95f, 0.88f, 0.65f, 0.95f);
                }
                else
                {
                    int e1m = eco != null ? eco.Era1MaxedBranches : 0;
                    int e2m = eco != null ? eco.Era2MaxedBranches : 0;
                    int e3m = eco != null ? eco.Era3MaxedBranches : 0;
                    string breakdown = LocalizationManager.Format("era4.secret.breakdown", e1m, e2m, e3m);
                    string hintKey = (e1m >= EconomyManager.TotalBranches && e2m >= EconomyManager.TotalBranches && e3m < EconomyManager.TotalBranches)
                        ? "era4.secret.locked_hint_e3_continue"
                        : "era4.secret.locked_hint_all_eras";
                    _era4SecretBadgeHintText.text = $"{breakdown}\n{LocalizationManager.Get(hintKey)}";
                    _era4SecretBadgeHintText.color = PrimordiaPalette.UiTextSecondary;
                }
            }

            // Bloque 1: Ramas y Evolucion Seleccionada
            if (_era4PathwayLineText != null)
            {
                _era4PathwayLineText.text = LocalizationManager.Format("era4.pathway_line", EconomyManager.GetBranchDisplayName(dom, 3));
                _era4PathwayLineText.color = accent;
            }
            if (_era4AffinityLineText != null && eco != null)
            {
                _era4AffinityLineText.text = LocalizationManager.Format("levelup.affinity_bar", eco.SymbioticAffinity, eco.SeismicAffinity, eco.TechRadAffinity);
            }
            if (_era4MutationsBodyText != null && eco != null)
            {
                var sb = new System.Text.StringBuilder();
                string pendingTxt = LocalizationManager.Get("era4.mutation.pending");
                for (int e = 1; e <= 3; e++)
                {
                    string mId = eco.GetMutationIdForEra(e);
                    KeystoneDefinition kd = EconomyManager.FindKeystone(mId);
                    string mName = kd != null
                        ? $"<color=#{ColorUtility.ToHtmlStringRGB(kd.AccentColor)}><b>{LocalizationManager.Get(kd.TitleKey)}</b></color>"
                        : $"<color=#8EA3AD>{pendingTxt}</color>";
                    string eraLabel = LocalizationManager.Get(e == 1 ? "hud.era1_short" : (e == 2 ? "hud.era2_short" : "hud.era3_short"));
                    if (sb.Length > 0) sb.Append('\n');
                    sb.Append(LocalizationManager.Format("era4.mutation.line", eraLabel, mName));
                }
                int ampStacks = eco.GetBranchAmplificationStacks(dom);
                if (ampStacks > 0)
                {
                    sb.Append('\n');
                    sb.Append(LocalizationManager.Format("era4.mutation.amps", ampStacks));
                }
                _era4MutationsBodyText.text = sb.ToString();
            }
            if (_era4MaxSkillsBodyText != null && eco != null)
            {
                List<string> maxLabels = eco.GetMaxedSkillLabelsForScale(3);
                int maxPassives = eco.GetMaxedPassiveCountForScale(3);
                int maxActives = eco.GetMaxedActiveCountForScale(3);
                string headerLine = LocalizationManager.Format("era4.max_skills.summary", maxPassives, EconomyManager.TotalBranches, maxActives, 3);
                _era4MaxSkillsBodyText.text = maxLabels.Count > 0
                    ? $"{headerLine}\n{string.Join("  ·  ", maxLabels)}"
                    : $"{headerLine}\n{LocalizationManager.Get("era4.max_skills.none")}";
            }

            // Bloque 2: Tiempos por Era
            float e1Secs = eco != null ? eco.Era1PlayTimeSeconds : 0f;
            float e2Secs = eco != null ? eco.Era2PlayTimeSeconds : 0f;
            float e3Secs = eco != null ? eco.Era3PlayTimeSeconds : 0f;
            float playSecs = e1Secs + e2Secs + e3Secs;
            if (_era4TimeEra1Text != null) _era4TimeEra1Text.text = LocalizationManager.Format("era4.time.era1", FormatPlayTime(e1Secs));
            if (_era4TimeEra2Text != null) _era4TimeEra2Text.text = LocalizationManager.Format("era4.time.era2", FormatPlayTime(e2Secs));
            if (_era4TimeEra3Text != null) _era4TimeEra3Text.text = LocalizationManager.Format("era4.time.era3", FormatPlayTime(e3Secs));
            if (_era4TimeTotalText != null) _era4TimeTotalText.text = LocalizationManager.Format("era4.time.total", FormatPlayTime(playSecs));

            // Bloque 3: Registro Completo (8 tarjetas)
            int lvl = eco != null ? eco.DisplayLevel : 1;
            double totalBio = eco != null ? eco.TotalBiomass : 0.0;
            int predatorsHunted = PredatorManager.Instance != null ? PredatorManager.Instance.TotalDevoured : 0;
            int colossiSlain = PredatorManager.Instance != null ? Mathf.Max(PredatorManager.Instance.TotalLeviathansDefeated, PredatorManager.Instance.Era3ColossiDefeated) : 0;
            int microplastics = eco != null ? eco.MicroplasticsCollected : 0;
            int allyNuts = eco != null ? eco.BroodAllyNutrientsCollected : 0;
            int codexDisc = BiologicalCodex.GetDiscoveredCountForProgress(3, hasFlight);
            int codexTot = BiologicalCodex.GetTotalCountForProgress(3, hasFlight);

            SetEra4StatTile(0, LocalizationManager.Get("era4.stat.level"), LocalizationManager.Format("common.level_short", lvl), PrimordiaPalette.UiTextPrimary);
            SetEra4StatTile(1, LocalizationManager.Get("era4.stat.total_biomass"), FormatCompactBiomass(totalBio), PrimordiaPalette.UiAccentCyan);

            if (dom == EvolutionBranch.Seismic)
            {
                int e3Hunts = PredatorManager.Instance != null ? PredatorManager.Instance.Era3PredatorsSlain : 0;
                SetEra4StatTile(2, LocalizationManager.Get("era4.stat.goal_sei"), $"{e3Hunts}/10", accent);
            }
            else if (dom == EvolutionBranch.TechRadioactive)
            {
                int ruins = Scale3ChunkManager.Instance != null ? Scale3ChunkManager.Instance.AssimilatedRuinCount : 0;
                SetEra4StatTile(2, LocalizationManager.Get("era4.stat.ruins"), $"{Mathf.Min(ruins, Scale3ChunkManager.TargetAssimilatedRuins)}/{Scale3ChunkManager.TargetAssimilatedRuins}", accent);
            }
            else
            {
                int awake = rig != null ? rig.AwakeMotherNodeCount : 0;
                int totalNodes = rig != null ? rig.TotalMotherNodes : 7;
                SetEra4StatTile(2, LocalizationManager.Get("era4.stat.nodes"), $"{awake}/{totalNodes}", accent);
            }

            SetEra4StatTile(3, LocalizationManager.Get("era4.stat.prey_hunted"), $"{predatorsHunted}", PrimordiaPalette.UiTextPrimary);
            SetEra4StatTile(4, LocalizationManager.Get("era4.stat.colossi"), $"{colossiSlain}", PrimordiaPalette.UiTextPrimary);
            SetEra4StatTile(5, LocalizationManager.Get("era4.stat.microplastics"), $"{microplastics}", PrimordiaPalette.Hex("#6BFF38"));
            SetEra4StatTile(6, LocalizationManager.Get("era4.stat.ally_nutrients"), $"{allyNuts}", PrimordiaPalette.Hex("#1FE0D4"));
            SetEra4StatTile(7, LocalizationManager.Get("era4.stat.codex"), $"{codexDisc}/{codexTot}", PrimordiaPalette.AnomalocarisGold);

            _lastEra4StatHash = lvl + Mathf.FloorToInt(playSecs) * 31 + (hasFlight ? 997 : 0);
        }

        private void SetEra4StatTile(int idx, string header, string val, Color valColor)
        {
            if (idx < 0 || idx >= _era4StatHeaders.Length) return;
            if (_era4StatHeaders[idx] != null) _era4StatHeaders[idx].text = header;
            if (_era4StatValues[idx] != null)
            {
                _era4StatValues[idx].text = val;
                _era4StatValues[idx].color = valColor;
            }
        }

        // ------------------------------------------------------------------ Pestana MI ORGANISMO (Visor 3D en vivo + Mapa radial)

        private void BuildMyOrganismPanel(Transform modalParent)
        {
            _myOrganismPanel = new GameObject("MyOrganismPanel");
            _myOrganismPanel.transform.SetParent(modalParent, false);
            var pRt = _myOrganismPanel.AddComponent<RectTransform>();
            pRt.anchorMin = Vector2.zero;
            pRt.anchorMax = Vector2.one;
            pRt.offsetMin = new Vector2(26f, 26f);
            pRt.offsetMax = new Vector2(-26f, -126f);

            var bg = _myOrganismPanel.AddComponent<Image>();
            bg.sprite = _glassPanelSprite;
            bg.type = Image.Type.Sliced;
            bg.color = new Color(0.02f, 0.05f, 0.075f, 0.82f);

            // Encabezado superior: MEJORAS DE ESTA ERA (Temporales)
            var eraHdr = BindLoc(CreateText("EraUpgradesHeader", _myOrganismPanel.transform, string.Empty,
                12f, FontStyles.Bold, PrimordiaPalette.UiAccentCyan,
                new Vector2(28f, -8f), new Vector2(820f, 18f), TextAlignmentOptions.Left),
                () => LocalizationManager.Get("myorg.section.era_upgrades"));
            ConfigureFitText(eraHdr, 9.5f, 12f);

            // Estudio 3D central en vivo
            var viewerFrame = CreateSciFiPanel("OrgViewerFrame", _myOrganismPanel.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 146f), new Vector2(204f, 204f),
                out Image viewerBorder, pivot: new Vector2(0.5f, 0.5f));
            viewerFrame.GetComponent<Image>().color = new Color(0.015f, 0.045f, 0.075f, 0.98f);
            viewerBorder.color = PrimordiaPalette.UiAccentCyan;

            var haloBg = CreateRectImage("ViewerSoftHalo", viewerFrame.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(186f, 186f),
                new Color(0.10f, 0.80f, 0.88f, 0.14f), _softOrbSprite);
            haloBg.rectTransform.pivot = new Vector2(0.5f, 0.5f);

            EnsureOrgPreviewStudio();
            var rawGo = new GameObject("OrgLive3DRawImage");
            rawGo.transform.SetParent(viewerFrame.transform, false);
            var rawRt = rawGo.AddComponent<RectTransform>();
            rawRt.anchorMin = Vector2.zero;
            rawRt.anchorMax = Vector2.one;
            rawRt.offsetMin = new Vector2(6f, 6f);
            rawRt.offsetMax = new Vector2(-6f, -6f);
            _orgPreviewRawImage = rawGo.AddComponent<RawImage>();
            _orgPreviewRawImage.texture = _orgPreviewRt;
            _orgPreviewRawImage.color = Color.white;
            var drag = rawGo.AddComponent<OrgPreviewDragHandler>();
            drag.OnDragged = delta =>
            {
                _orgPreviewYaw -= delta.x * 0.55f;
                _orgPreviewPitch = Mathf.Clamp(_orgPreviewPitch + delta.y * 0.35f, -40f, 65f);
                _orgPreviewInertiaX = -delta.x * 2.2f;
            };

            _myOrgSpeciesText = CreateText("OrgSpeciesLabel", _myOrganismPanel.transform, string.Empty,
                14f, FontStyles.Bold, PrimordiaPalette.UiAccentCyan,
                new Vector2(0f, 26f), new Vector2(540f, 20f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            _myOrgSpeciesText.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            ConfigureFitText(_myOrgSpeciesText, 10.5f, 14f);

            _myOrgLevelText = CreateText("OrgContinuousLevel", _myOrganismPanel.transform, string.Empty,
                11.5f, FontStyles.Bold, PrimordiaPalette.AnomalocarisGold,
                new Vector2(0f, 6f), new Vector2(460f, 18f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            _myOrgLevelText.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            ConfigureFitText(_myOrgLevelText, 9f, 11.5f);

            // Mapa de 6 habilidades en 3 filas horizontales por Vía Evolutiva y color:
            // Fila 1 (Cian — Simbiótica): Fecundidad (izq) / Colonia Simbiótica (der)
            // Fila 2 (Ámbar — Depredadora): Propulsión (izq) / Metabolismo (der)
            // Fila 3 (Verde — Biomecánica): Resistencia (izq) / Quimiotaxis (der)
            _myOrgBranchNodes.Clear();
            UpgradeBranchId[] orderedBranches =
            {
                UpgradeBranchId.Fecundity,
                UpgradeBranchId.SymbioticColony,
                UpgradeBranchId.Motility,
                UpgradeBranchId.Metabolism,
                UpgradeBranchId.Resistance,
                UpgradeBranchId.Chemotaxis
            };
            Vector2[] nodePositions =
            {
                new Vector2(-366f, 224f),
                new Vector2(366f, 224f),
                new Vector2(-384f, 136f),
                new Vector2(384f, 136f),
                new Vector2(-366f, 48f),
                new Vector2(366f, 48f)
            };

            Vector2 centerHub = new Vector2(0f, 146f);
            for (int i = 0; i < orderedBranches.Length; i++)
            {
                Vector2 nPos = nodePositions[i];
                Vector2 dir = nPos - centerHub;
                float len = Mathf.Max(40f, dir.magnitude - 135f);
                float angDeg = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
                Color pathCol = EconomyManager.GetBranchAccentColor(UpgradeBranchDefinition.GetEvolutionPathway(orderedBranches[i]));
                var lineImg = CreateRectImage($"FilamentConn_{i}", _myOrganismPanel.transform,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    Vector2.Lerp(centerHub, nPos, 0.52f), new Vector2(len, 2.5f),
                    new Color(pathCol.r, pathCol.g, pathCol.b, 0.42f), _accentHorizSprite);
                lineImg.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                lineImg.rectTransform.localRotation = Quaternion.Euler(0f, 0f, angDeg);

                var cardGo = CreateSciFiPanel($"OrgBranchNode_{i}", _myOrganismPanel.transform,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), nPos, new Vector2(292f, 76f),
                    out Image bBorder, pivot: new Vector2(0.5f, 0.5f));
                cardGo.GetComponent<Image>().color = new Color(0.03f, 0.075f, 0.11f, 0.94f);

                var bTitle = CreateText("BranchName", cardGo.transform, string.Empty, 12.5f, FontStyles.Bold, PrimordiaPalette.UiTextPrimary,
                    new Vector2(12f, -6f), new Vector2(204f, 19f), TextAlignmentOptions.Left);
                ConfigureFitText(bTitle, 9.2f, 12.5f, wrap: false, ellipsis: true);

                var bLvlTag = CreateText("BranchLvlTag", cardGo.transform, "0 / 5", 12f, FontStyles.Bold, PrimordiaPalette.AnomalocarisGold,
                    new Vector2(-12f, -6f), new Vector2(62f, 19f), TextAlignmentOptions.Right,
                    new Vector2(1f, 1f), new Vector2(1f, 1f));
                ConfigureFitText(bLvlTag, 9f, 12f);
                bLvlTag.rectTransform.pivot = new Vector2(1f, 1f);

                var nodeUi = new MyOrgBranchNodeUI
                {
                    branchId = orderedBranches[i],
                    borderImage = bBorder,
                    titleText = bTitle,
                    levelTagText = bLvlTag
                };

                for (int p = 0; p < EconomyManager.MaxPassiveBranchLevel; p++)
                {
                    var pipBg = CreateRectImage($"OrbPip_{p}", cardGo.transform,
                        new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(14f + p * 24f, -29f), new Vector2(14f, 14f),
                        new Color(0.14f, 0.22f, 0.28f, 0.55f), _softOrbSprite);
                    nodeUi.orbFills.Add(pipBg);
                }

                nodeUi.statText = CreateText("BranchStat", cardGo.transform, "", 12f, FontStyles.Bold, PrimordiaPalette.UiTextSecondary,
                    new Vector2(12f, -49f), new Vector2(268f, 20f), TextAlignmentOptions.Left);
                ConfigureFitText(nodeUi.statText, 9.2f, 12f);

                _myOrgBranchNodes.Add(nodeUi);
            }

            // Divisor luminoso claro entre Temporales (arriba) y ADN Permanente (abajo)
            var divider = CreateRectImage("GenomeSectionDivider", _myOrganismPanel.transform,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 220f), new Vector2(1028f, 2.5f),
                new Color(0.95f, 0.78f, 0.35f, 0.55f), _accentHorizSprite);
            divider.rectTransform.pivot = new Vector2(0.5f, 0.5f);

            // Bloque inferior: ADN PERMANENTE (Viaja contigo a todas las Eras)
            var genomeStrip = CreateSciFiPanel("MyOrgGenomeStrip", _myOrganismPanel.transform,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(1028f, 198f),
                out Image gStripBorder, pivot: new Vector2(0.5f, 0f));
            genomeStrip.GetComponent<Image>().color = new Color(0.016f, 0.032f, 0.072f, 0.96f);
            gStripBorder.color = new Color(0.88f, 0.72f, 0.32f, 0.62f);

            var dnaSecHdr = BindLoc(CreateText("DnaSectionHdr", genomeStrip.transform, string.Empty,
                12.5f, FontStyles.Bold, PrimordiaPalette.AnomalocarisGold,
                new Vector2(18f, -12f), new Vector2(416f, 22f), TextAlignmentOptions.Left),
                () => LocalizationManager.Get("myorg.section.permanent_dna"));
            ConfigureFitText(dnaSecHdr, 9.5f, 12.5f);

            // Mini doble hélice viva (8 pares de bases pre-alocados)
            _myOrgMiniHelixPairs.Clear();
            var miniRoot = new GameObject("MyOrgMiniHelix");
            miniRoot.transform.SetParent(genomeStrip.transform, false);
            var miniRt = miniRoot.AddComponent<RectTransform>();
            miniRt.anchorMin = new Vector2(0.5f, 1f);
            miniRt.anchorMax = new Vector2(0.5f, 1f);
            miniRt.pivot = new Vector2(0.5f, 0.5f);
            miniRt.anchoredPosition = new Vector2(0f, -26f);
            miniRt.sizeDelta = new Vector2(180f, 34f);
            for (int p = 0; p < 8; p++)
            {
                _myOrgMiniHelixPairs.Add(CreateHelixPairUI(miniRoot.transform, $"MiniPair_{p}", 6.5f, 2.0f));
            }

            _myOrgDominantLineageText = CreateText("DomLineage", genomeStrip.transform, string.Empty,
                12f, FontStyles.Bold, PrimordiaPalette.AnomalocarisGold,
                new Vector2(-18f, -9f), new Vector2(360f, 20f), TextAlignmentOptions.Right,
                new Vector2(1f, 1f), new Vector2(1f, 1f));
            _myOrgDominantLineageText.rectTransform.pivot = new Vector2(1f, 1f);
            ConfigureFitText(_myOrgDominantLineageText, 9.2f, 12f);

            _myOrgDestinyLineText = CreateText("DomDestiny", genomeStrip.transform, string.Empty,
                10.5f, FontStyles.Italic, PrimordiaPalette.UiTextSecondary,
                new Vector2(-18f, -28f), new Vector2(360f, 18f), TextAlignmentOptions.Right,
                new Vector2(1f, 1f), new Vector2(1f, 1f));
            _myOrgDestinyLineText.rectTransform.pivot = new Vector2(1f, 1f);
            ConfigureFitText(_myOrgDestinyLineText, 8.8f, 10.5f);

            // Columna Izquierda: 3 Barras de Afinidad de Vías Evolutivas + contadores X/Y (2 columnas equilibradas, sin Sellos)
            CreateAffinityBar(genomeStrip.transform, "Sym", new Vector2(24f, -60f), EvolutionBranch.Symbiotic, out _myOrgSymLabel, out _myOrgSymFill, out _myOrgSymCounterText);
            CreateAffinityBar(genomeStrip.transform, "Sei", new Vector2(24f, -102f), EvolutionBranch.Seismic, out _myOrgSeiLabel, out _myOrgSeiFill, out _myOrgSeiCounterText);
            CreateAffinityBar(genomeStrip.transform, "Rad", new Vector2(24f, -144f), EvolutionBranch.TechRadioactive, out _myOrgRadLabel, out _myOrgRadFill, out _myOrgRadCounterText);

            // Divisor vertical sutil entre ADN Permanente y Rasgos Permanentes
            var vDiv = CreateRectImage("GenomeVertDivider", genomeStrip.transform,
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(514f, -14f), new Vector2(1.5f, -72f),
                new Color(0.28f, 0.52f, 0.62f, 0.36f), _solidSprite);
            vDiv.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            vDiv.raycastTarget = false;

            // Columna Derecha: Rasgos Permanentes equipados (amplio espacio legible)
            var ksHdr = BindLoc(CreateText("KeystonesHdr", genomeStrip.transform, string.Empty,
                12.5f, FontStyles.Bold, PrimordiaPalette.UiAccentCyan,
                new Vector2(540f, -62f), new Vector2(464f, 22f), TextAlignmentOptions.Left),
                () => LocalizationManager.Get("myorg.genome.keystones_header"));
            ConfigureFitText(ksHdr, 9.5f, 12.5f);
            _myOrgKeystonesListText = CreateText("KeystonesList", genomeStrip.transform, string.Empty,
                13f, FontStyles.Normal, PrimordiaPalette.UiTextPrimary,
                new Vector2(540f, -88f), new Vector2(464f, 96f), TextAlignmentOptions.TopLeft);
            ConfigureFitText(_myOrgKeystonesListText, 10f, 13f, wrap: true);

            // Habilidades Activas de esta Era (encima del divisor, y = 232..300)
            _myOrgDashCard = CreateSciFiPanel("MyOrgDashCard", _myOrganismPanel.transform,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-248f, 232f), new Vector2(468f, 68f),
                out _myOrgDashBorder, pivot: new Vector2(0.5f, 0f));
            _myOrgDashBorder.color = PrimordiaPalette.UiAccentEmerald;
            _myOrgDashTitle = CreateText("DashTitle", _myOrgDashCard.transform, string.Empty,
                12.5f, FontStyles.Bold, PrimordiaPalette.UiAccentEmerald,
                Vector2.zero, Vector2.zero, TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(1f, 1f));
            _myOrgDashTitle.rectTransform.pivot = new Vector2(0.5f, 1f);
            SetEdgeOffsets(_myOrgDashTitle.rectTransform, 12f, -24f, -12f, -6f);
            ConfigureFitText(_myOrgDashTitle, 9f, 12.5f);
            _myOrgDashStat = CreateText("DashStat", _myOrgDashCard.transform, string.Empty,
                11.5f, FontStyles.Normal, PrimordiaPalette.UiTextPrimary,
                Vector2.zero, Vector2.zero, TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(1f, 1f));
            _myOrgDashStat.rectTransform.pivot = new Vector2(0.5f, 1f);
            SetEdgeOffsets(_myOrgDashStat.rectTransform, 12f, -46f, -12f, -26f);
            ConfigureFitText(_myOrgDashStat, 9f, 11.5f);
            var dashTrack = CreateRectImage("DashTrack", _myOrgDashCard.transform,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 10f), new Vector2(-28f, 7f),
                new Color(0.05f, 0.13f, 0.16f, 0.95f), _solidSprite);
            dashTrack.rectTransform.anchoredPosition = new Vector2(0f, 10f);
            dashTrack.rectTransform.offsetMin = new Vector2(14f, 10f);
            dashTrack.rectTransform.offsetMax = new Vector2(-14f, 17f);
            _myOrgDashFill = CreateRectImage("DashFill", dashTrack.transform,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                PrimordiaPalette.UiAccentEmerald, _solidSprite);
            _myOrgDashFill.type = Image.Type.Filled;
            _myOrgDashFill.fillMethod = Image.FillMethod.Horizontal;

            _myOrgVortexCard = CreateSciFiPanel("MyOrgVortexCard", _myOrganismPanel.transform,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(248f, 232f), new Vector2(468f, 68f),
                out _myOrgVortexBorder, pivot: new Vector2(0.5f, 0f));
            _myOrgVortexBorder.color = PrimordiaPalette.MedusaMagenta;
            _myOrgVortexTitle = CreateText("VortexTitle", _myOrgVortexCard.transform, string.Empty,
                12.5f, FontStyles.Bold, PrimordiaPalette.MedusaMagenta,
                Vector2.zero, Vector2.zero, TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(1f, 1f));
            _myOrgVortexTitle.rectTransform.pivot = new Vector2(0.5f, 1f);
            SetEdgeOffsets(_myOrgVortexTitle.rectTransform, 12f, -24f, -12f, -6f);
            ConfigureFitText(_myOrgVortexTitle, 9f, 12.5f);
            _myOrgVortexStat = CreateText("VortexStat", _myOrgVortexCard.transform, string.Empty,
                11.5f, FontStyles.Normal, PrimordiaPalette.UiTextPrimary,
                Vector2.zero, Vector2.zero, TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(1f, 1f));
            _myOrgVortexStat.rectTransform.pivot = new Vector2(0.5f, 1f);
            SetEdgeOffsets(_myOrgVortexStat.rectTransform, 12f, -46f, -12f, -26f);
            ConfigureFitText(_myOrgVortexStat, 9f, 11.5f);
            var vTrack = CreateRectImage("VortexTrack", _myOrgVortexCard.transform,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 10f), new Vector2(-28f, 7f),
                new Color(0.11f, 0.05f, 0.16f, 0.95f), _solidSprite);
            vTrack.rectTransform.offsetMin = new Vector2(14f, 10f);
            vTrack.rectTransform.offsetMax = new Vector2(-14f, 17f);
            _myOrgVortexFill = CreateRectImage("VortexFill", vTrack.transform,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                PrimordiaPalette.MedusaMagenta, _solidSprite);
            _myOrgVortexFill.type = Image.Type.Filled;
            _myOrgVortexFill.fillMethod = Image.FillMethod.Horizontal;

            _myOrgLeapCard = CreateSciFiPanel("MyOrgLeapCard", _myOrganismPanel.transform,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(332f, 232f), new Vector2(314f, 68f),
                out _myOrgLeapBorder, pivot: new Vector2(0.5f, 0f));
            _myOrgLeapBorder.color = PrimordiaPalette.Hex("#84CC16");
            _myOrgLeapTitle = CreateText("LeapTitle", _myOrgLeapCard.transform, string.Empty,
                12.5f, FontStyles.Bold, PrimordiaPalette.Hex("#A3E635"),
                Vector2.zero, Vector2.zero, TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(1f, 1f));
            _myOrgLeapTitle.rectTransform.pivot = new Vector2(0.5f, 1f);
            SetEdgeOffsets(_myOrgLeapTitle.rectTransform, 12f, -24f, -12f, -6f);
            ConfigureFitText(_myOrgLeapTitle, 9f, 12.5f);
            _myOrgLeapStat = CreateText("LeapStat", _myOrgLeapCard.transform, string.Empty,
                11.5f, FontStyles.Normal, PrimordiaPalette.UiTextPrimary,
                Vector2.zero, Vector2.zero, TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(1f, 1f));
            _myOrgLeapStat.rectTransform.pivot = new Vector2(0.5f, 1f);
            SetEdgeOffsets(_myOrgLeapStat.rectTransform, 12f, -46f, -12f, -26f);
            ConfigureFitText(_myOrgLeapStat, 9f, 11.5f);
            var lTrack = CreateRectImage("LeapTrack", _myOrgLeapCard.transform,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 10f), new Vector2(-24f, 7f),
                new Color(0.08f, 0.14f, 0.05f, 0.95f), _solidSprite);
            lTrack.rectTransform.offsetMin = new Vector2(12f, 10f);
            lTrack.rectTransform.offsetMax = new Vector2(-12f, 17f);
            _myOrgLeapFill = CreateRectImage("LeapFill", lTrack.transform,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                PrimordiaPalette.Hex("#84CC16"), _solidSprite);
            _myOrgLeapFill.type = Image.Type.Filled;
            _myOrgLeapFill.fillMethod = Image.FillMethod.Horizontal;
        }

        private void RefreshMyOrganismTab()
        {
            EconomyManager eco = EconomyManager.Instance;
            int activeScale = ScaleSpaceManager.Instance != null ? ScaleSpaceManager.Instance.ActiveScaleIndex : (eco != null ? eco.CurrentScaleIndex : 1);
            int stage = eco != null ? eco.CurrentTaxonomicStage : 0;
            Color stageCol = GetDynamicEmblemColor(activeScale, stage);

            if (_myOrgSpeciesText != null)
            {
                string eraShort = LocalizationManager.Get(activeScale >= 3
                    ? "hud.era3_name"
                    : (activeScale >= 2 ? "hud.era2_name" : "hud.era1_name"));
                string sp = eco != null ? eco.CurrentSpeciesName.ToUpperInvariant() : LocalizationManager.Get("species.s1_f1").ToUpperInvariant();
                _myOrgSpeciesText.text = LocalizationManager.Format("myorg.species_era", sp, eraShort);
                _myOrgSpeciesText.color = stage >= 3 ? PrimordiaPalette.AnomalocarisGold : stageCol;
            }
            if (_myOrgLevelText != null)
            {
                int dispLvl = eco != null ? eco.DisplayLevel : 1;
                _myOrgLevelText.text = LocalizationManager.Format("myorg.subtitle", dispLvl);
            }

            if (eco != null)
            {
                for (int i = 0; i < _myOrgBranchNodes.Count; i++)
                {
                    MyOrgBranchNodeUI node = _myOrgBranchNodes[i];
                    UpgradeBranchDefinition def = eco.FindDefinition(node.branchId);
                    Color acc = def != null ? def.GetAccentColor(activeScale) : PrimordiaPalette.UiAccentCyan;
                    int lvl = Mathf.Clamp(eco.GetLevel(node.branchId), 0, EconomyManager.MaxPassiveBranchLevel);
                    node.borderImage.color = lvl > 0 ? acc : PrimordiaPalette.UiBorderMuted;
                    node.titleText.text = def != null ? def.GetDisplayName(activeScale).ToUpperInvariant() : node.branchId.ToString().ToUpperInvariant();
                    node.titleText.color = Color.Lerp(acc, Color.white, 0.35f);
                    bool isMaxBranch = lvl >= EconomyManager.MaxPassiveBranchLevel;
                    string maxSuffix = LocalizationManager.GetOrFallback("common.max", "MÁX");
                    node.levelTagText.text = isMaxBranch ? $"{lvl} / {EconomyManager.MaxPassiveBranchLevel} · {maxSuffix}" : $"{lvl} / {EconomyManager.MaxPassiveBranchLevel}";
                    node.levelTagText.color = lvl >= EconomyManager.MaxPassiveBranchLevel ? PrimordiaPalette.AnomalocarisGold : acc;

                    for (int p = 0; p < node.orbFills.Count; p++)
                    {
                        bool lit = p < lvl;
                        node.orbFills[p].color = lit ? Color.Lerp(acc, Color.white, 0.22f) : new Color(0.12f, 0.20f, 0.26f, 0.42f);
                        node.orbFills[p].rectTransform.localScale = Vector3.one * (lit ? 1.08f : 0.78f);
                    }

                    node.statText.text = GetLiveBranchStatLine(eco, node.branchId);
                    node.statText.color = lvl >= EconomyManager.MaxPassiveBranchLevel ? PrimordiaPalette.AnomalocarisGold : PrimordiaPalette.UiTextPrimary;
                }

                int dLvl = eco.DashAbilityLevel;
                string abilityMaxSuffix = LocalizationManager.GetOrFallback("common.max", "MÁX");
                if (_myOrgDashTitle != null)
                {
                    string baseDashTitle = LocalizationManager.Format(activeScale >= 3 ? "myorg.dash_title_e3" : "myorg.dash_title", dLvl, EconomyManager.MaxAbilityLevel);
                    _myOrgDashTitle.text = dLvl >= EconomyManager.MaxAbilityLevel ? $"{baseDashTitle} · {abilityMaxSuffix}" : baseDashTitle;
                }
                if (_myOrgDashStat != null)
                    _myOrgDashStat.text = LocalizationManager.Format("myorg.dash_stat",
                        eco.DashSpeedMultiplier,
                        eco.DashBaseCooldown * eco.AbilityCooldownMultiplier,
                        dLvl >= 4 ? LocalizationManager.Get("myorg.dash_prow") : "");
                if (_myOrgDashFill != null)
                    _myOrgDashFill.fillAmount = dLvl / (float)EconomyManager.MaxAbilityLevel;

                bool showVortex = activeScale >= 2;
                bool showLeap = activeScale >= 3;
                if (_myOrgVortexCard != null) _myOrgVortexCard.SetActive(showVortex);
                if (_myOrgLeapCard != null) _myOrgLeapCard.SetActive(showLeap);

                if (showLeap && _myOrgDashCard != null && _myOrgVortexCard != null && _myOrgLeapCard != null)
                {
                    var dRt = _myOrgDashCard.GetComponent<RectTransform>();
                    var vRt = _myOrgVortexCard.GetComponent<RectTransform>();
                    var lRt = _myOrgLeapCard.GetComponent<RectTransform>();
                    dRt.anchoredPosition = new Vector2(-332f, 232f);
                    dRt.sizeDelta = new Vector2(314f, 68f);
                    vRt.anchoredPosition = new Vector2(0f, 232f);
                    vRt.sizeDelta = new Vector2(314f, 68f);
                    lRt.anchoredPosition = new Vector2(332f, 232f);
                    lRt.sizeDelta = new Vector2(314f, 68f);
                }
                else
                {
                    if (_myOrgDashCard != null)
                    {
                        var dRt = _myOrgDashCard.GetComponent<RectTransform>();
                        dRt.anchoredPosition = showVortex ? new Vector2(-248f, 232f) : new Vector2(0f, 232f);
                        dRt.sizeDelta = new Vector2(468f, 68f);
                    }
                    if (_myOrgVortexCard != null && showVortex)
                    {
                        var vRt = _myOrgVortexCard.GetComponent<RectTransform>();
                        vRt.anchoredPosition = new Vector2(248f, 232f);
                        vRt.sizeDelta = new Vector2(468f, 68f);
                    }
                }

                if (showVortex)
                {
                    int vLvl = eco.VortexAbilityLevel;
                    bool era3Venom = activeScale >= 3;
                    EvolutionBranch spBr = era3Venom
                        ? PlayerOrganismController.ResolveEra3Pathway(eco)
                        : PlayerOrganismController.ResolveEra2SpacePathway(eco);
                    string spSuf = spBr == EvolutionBranch.Seismic ? "sei" : (spBr == EvolutionBranch.TechRadioactive ? "bio" : "sym");
                    Color spaceCol = spBr == EvolutionBranch.Seismic
                        ? PrimordiaPalette.Hex("#D9534F")
                        : (spBr == EvolutionBranch.TechRadioactive ? PrimordiaPalette.Hex("#6BFF38") : PrimordiaPalette.Hex("#1FE0D4"));
                    string titleKey = era3Venom ? $"myorg.e3_{spSuf}_title" : $"myorg.space_{spSuf}_title";
                    string statKey = era3Venom ? $"myorg.e3_{spSuf}_stat" : $"myorg.space_{spSuf}_stat";
                    if (_myOrgVortexBorder != null) _myOrgVortexBorder.color = spaceCol;
                    if (_myOrgVortexTitle != null)
                    {
                        _myOrgVortexTitle.color = spaceCol;
                        string baseVTitle = LocalizationManager.Format(titleKey, vLvl, EconomyManager.MaxAbilityLevel);
                        _myOrgVortexTitle.text = vLvl >= EconomyManager.MaxAbilityLevel ? $"{baseVTitle} · {abilityMaxSuffix}" : baseVTitle;
                    }
                    if (_myOrgVortexStat != null)
                    {
                        if (era3Venom)
                        {
                            float lvlT = (Mathf.Clamp(vLvl, 1, EconomyManager.MaxAbilityLevel) - 1) / (float)(EconomyManager.MaxAbilityLevel - 1);
                            if (spBr == EvolutionBranch.Symbiotic)
                                _myOrgVortexStat.text = LocalizationManager.Format(statKey, Mathf.Clamp(3 + (vLvl - 1) / 2, 3, 5), eco.VortexBaseCooldown * eco.AbilityCooldownMultiplier);
                            else if (spBr == EvolutionBranch.Seismic)
                                _myOrgVortexStat.text = LocalizationManager.Format(statKey, Mathf.Lerp(8.5f, 13.5f, lvlT), eco.VortexBaseCooldown * eco.AbilityCooldownMultiplier);
                            else
                                _myOrgVortexStat.text = LocalizationManager.Format(statKey, Mathf.Lerp(9.5f, 12.5f, lvlT), eco.VortexBaseCooldown * eco.AbilityCooldownMultiplier);
                        }
                        else
                        {
                            _myOrgVortexStat.text = LocalizationManager.Format(statKey,
                                eco.VortexRadius,
                                eco.VortexBaseCooldown * eco.AbilityCooldownMultiplier);
                        }
                    }
                    if (_myOrgVortexFill != null)
                    {
                        _myOrgVortexFill.color = spaceCol;
                        _myOrgVortexFill.fillAmount = vLvl / (float)EconomyManager.MaxAbilityLevel;
                    }
                }

                if (showLeap)
                {
                    int lLvl = eco.LeapAbilityLevel;
                    if (_myOrgLeapTitle != null)
                    {
                        string baseLTitle = LocalizationManager.Format("myorg.leap_title", lLvl, EconomyManager.MaxAbilityLevel);
                        _myOrgLeapTitle.text = lLvl >= EconomyManager.MaxAbilityLevel ? $"{baseLTitle} · {abilityMaxSuffix}" : baseLTitle;
                    }
                    if (_myOrgLeapStat != null)
                        _myOrgLeapStat.text = LocalizationManager.Format("myorg.leap_stat",
                            eco.LeapDistance,
                            eco.LeapImpactRadius,
                            eco.LeapBaseCooldown * eco.AbilityCooldownMultiplier);
                    if (_myOrgLeapFill != null)
                        _myOrgLeapFill.fillAmount = lLvl / (float)EconomyManager.MaxAbilityLevel;
                }

                // Actualizar franja de ADN Permanente (anti-spoilers: en Era I sin vía elegida muestra "Sin elegir" y "Destino: ???")
                if (_myOrgDominantLineageText != null)
                {
                    if (eco.LockedEvolutionBranch == EvolutionBranch.None)
                    {
                        _myOrgDominantLineageText.text = LocalizationManager.Format("myorg.genome.definitive_path", LocalizationManager.Get("myorg.genome.not_chosen"));
                        _myOrgDominantLineageText.color = PrimordiaPalette.UiTextSecondary;
                    }
                    else
                    {
                        string domName = GetPathShortName(eco.LockedEvolutionBranch);
                        _myOrgDominantLineageText.text = LocalizationManager.Format("myorg.genome.definitive_path", domName);
                        _myOrgDominantLineageText.color = EconomyManager.GetBranchAccentColor(eco.LockedEvolutionBranch);
                    }
                }
                if (_myOrgDestinyLineText != null)
                {
                    if (eco.LockedEvolutionBranch == EvolutionBranch.None || eco.HighestScaleReached < 3)
                        _myOrgDestinyLineText.text = LocalizationManager.Get("myorg.genome.destiny_unknown");
                    else
                        _myOrgDestinyLineText.text = GetPathDestinyText(eco.DominantBranch);
                }
                UpdateAffinityBar(_myOrgSymLabel, _myOrgSymFill, "myorg.genome.path_sym_val", eco.SymbioticAffinity);
                UpdateAffinityBar(_myOrgSeiLabel, _myOrgSeiFill, "myorg.genome.path_sei_val", eco.SeismicAffinity);
                UpdateAffinityBar(_myOrgRadLabel, _myOrgRadFill, "myorg.genome.path_rad_val", eco.TechRadAffinity);
                if (_myOrgSymCounterText != null)
                {
                    if (eco.CurrentScaleIndex >= 3)
                    {
                        var rig3 = Scale3MycorrhizalRig.Instance;
                        int awake = rig3 != null ? rig3.AwakeMotherNodeCount : 0;
                        int total = rig3 != null ? rig3.TotalMotherNodes : 7;
                        _myOrgSymCounterText.text = LocalizationManager.Format("myorg.genome.cnt_sym_e3", eco.EraSymbioticSkillsMastered, awake, total);
                    }
                    else
                    {
                        _myOrgSymCounterText.text = eco.EraAllyAffinityGranted >= 2
                            ? LocalizationManager.Format("myorg.genome.cnt_sym_early_max", eco.EraSymbioticSkillsMastered)
                            : LocalizationManager.Format("myorg.genome.cnt_sym_early", eco.EraSymbioticSkillsMastered, eco.EraAllyHarvestProgress, eco.EraAllyAffinityGranted);
                    }
                }
                if (_myOrgSeiCounterText != null)
                {
                    _myOrgSeiCounterText.text = eco.EraPredatorAffinityGranted >= 2
                        ? LocalizationManager.Format("myorg.genome.cnt_sei_max", eco.EraPredatorySkillsMastered)
                        : LocalizationManager.Format("myorg.genome.cnt_sei", eco.EraPredatorySkillsMastered, eco.EraPredatorHuntProgress, eco.EraPredatorAffinityGranted);
                }
                if (_myOrgRadCounterText != null)
                {
                    _myOrgRadCounterText.text = eco.CurrentScaleIndex >= 3
                        ? LocalizationManager.Format("myorg.genome.cnt_bio_e3", eco.EraBiomechSkillsMastered, eco.Era3RadShardProgress)
                        : (eco.EraMicroplasticAffinityGranted >= 2
                            ? LocalizationManager.Format("myorg.genome.cnt_bio_early_max", eco.EraBiomechSkillsMastered)
                            : LocalizationManager.Format("myorg.genome.cnt_bio_early", eco.EraBiomechSkillsMastered, eco.EraMicroplasticProgress, eco.EraMicroplasticAffinityGranted));
                }

                if (_myOrgKeystonesListText != null)
                {
                    IReadOnlyList<string> ks = eco.UnlockedKeystones;
                    if (ks == null || ks.Count == 0)
                    {
                        _myOrgKeystonesListText.text = LocalizationManager.Get("myorg.genome.keystones_empty");
                        _myOrgKeystonesListText.color = PrimordiaPalette.UiTextSecondary;
                    }
                    else
                    {
                        var sb = new System.Text.StringBuilder();
                        for (int k = 0; k < ks.Count; k++)
                        {
                            KeystoneDefinition kd = EconomyManager.FindKeystone(ks[k]);
                            if (kd == null) continue;
                            string hex = ColorUtility.ToHtmlStringRGB(kd.AccentColor);
                            if (sb.Length > 0) sb.Append("  ·  ");
                            sb.Append($"<color=#{hex}><b>{LocalizationManager.Get(kd.TitleKey)}</b></color>");
                        }
                        _myOrgKeystonesListText.text = sb.ToString();
                        _myOrgKeystonesListText.color = Color.white;
                    }
                }
            }

            SyncOrgPreviewSubject(eco);
        }

        private void CreateAffinityBar(Transform parent, string suffix, Vector2 pos, EvolutionBranch branch, out TextMeshProUGUI label, out Image fill, out TextMeshProUGUI counter)
        {
            Color col = EconomyManager.GetBranchAccentColor(branch);
            label = CreateText($"PathLabel_{suffix}", parent, string.Empty, 12f, FontStyles.Bold, col,
                pos, new Vector2(168f, 18f), TextAlignmentOptions.Left);
            ConfigureFitText(label, 9.5f, 12f, wrap: false, ellipsis: true);
            var track = CreateRectImage($"PathTrack_{suffix}", parent,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(pos.x + 178f, pos.y - 4f), new Vector2(280f, 11f),
                new Color(0.05f, 0.10f, 0.14f, 0.95f), _solidSprite);
            fill = CreateRectImage($"PathFill_{suffix}", track.transform,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, col, _solidSprite);
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            counter = CreateText($"PathCounter_{suffix}", parent, string.Empty, 10.5f, FontStyles.Normal,
                new Color(0.68f, 0.80f, 0.86f, 0.92f),
                new Vector2(pos.x, pos.y - 19f), new Vector2(458f, 16f), TextAlignmentOptions.Left);
            ConfigureFitText(counter, 8.5f, 10.5f, wrap: false, ellipsis: true);
        }

        private static void UpdateAffinityBar(TextMeshProUGUI label, Image fill, string locKey, int affValue)
        {
            if (label != null) label.text = LocalizationManager.Format(locKey, affValue);
            if (fill != null) fill.fillAmount = Mathf.Clamp01(affValue / 9f);
        }

        private static string GetPathCompactBadge(EvolutionBranch branch)
        {
            return branch switch
            {
                EvolutionBranch.Symbiotic => LocalizationManager.Get("pathway.badge.symbiotic"),
                EvolutionBranch.Seismic => LocalizationManager.Get("pathway.badge.seismic"),
                EvolutionBranch.TechRadioactive => LocalizationManager.Get("pathway.badge.techrad"),
                _ => LocalizationManager.Get("keystone.path.base")
            };
        }

        private static string GetPathShortName(EvolutionBranch branch)
        {
            bool era3 = ScaleSpaceManager.Instance != null && ScaleSpaceManager.Instance.ActiveScaleIndex >= 3;
            return branch switch
            {
                EvolutionBranch.Symbiotic => LocalizationManager.Get("keystone.path.symbiotic"),
                EvolutionBranch.Seismic => LocalizationManager.Get("keystone.path.seismic"),
                EvolutionBranch.TechRadioactive => LocalizationManager.Get(era3 ? "keystone.path.techrad" : "keystone.path.techrad_early"),
                EvolutionBranch.ApexAerial => LocalizationManager.Get("keystone.path.apex"),
                _ => LocalizationManager.Get("keystone.path.base")
            };
        }

        private void UpdateMotherNodeProximityHint()
        {
            if (_motherNodeHintObj == null || _motherNodeHintText == null) return;
            bool playing = PrimordiaGameController.Instance == null || PrimordiaGameController.Instance.Mode == PrimordiaMode.Playing;
            bool era3 = ScaleSpaceManager.Instance != null && ScaleSpaceManager.Instance.ActiveScaleIndex >= 3;
            bool show = false;
            float dist = 0f;
            if (playing && era3 && Scale3MycorrhizalRig.Instance != null && PlayerOrganismController.Instance != null)
                show = Scale3MycorrhizalRig.Instance.TryGetNearbyDormantMotherNode(PlayerOrganismController.Instance.transform.position, 18f, out dist);
            if (_motherNodeHintObj.activeSelf != show)
                _motherNodeHintObj.SetActive(show);
            if (show)
            {
                int rounded = Mathf.RoundToInt(dist);
                if (rounded != _lastMotherNodeHintDist)
                {
                    _lastMotherNodeHintDist = rounded;
                    _motherNodeHintText.text = LocalizationManager.Format("era3.mother_node.nearby_hint", rounded);
                }
            }
            else
            {
                _lastMotherNodeHintDist = -1;
            }
        }

        private static string GetPathDestinyText(EvolutionBranch branch)
        {
            return branch switch
            {
                EvolutionBranch.Symbiotic => LocalizationManager.Get("keystone.dest.symbiotic"),
                EvolutionBranch.Seismic => LocalizationManager.Get("keystone.dest.seismic"),
                EvolutionBranch.TechRadioactive => LocalizationManager.Get("keystone.dest.techrad"),
                EvolutionBranch.ApexAerial => LocalizationManager.Get("keystone.dest.apex"),
                _ => string.Empty
            };
        }

        private DnaBasePairUI CreateHelixPairUI(Transform parent, string name, float nodeSize, float connWidth)
        {
            var connImg = CreateRectImage($"{name}_Conn", parent,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(connWidth, 12f),
                new Color(1f, 1f, 1f, 0.35f), _solidSprite);
            connImg.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            connImg.raycastTarget = false;

            Sprite dotSprite = _circleDiscSprite != null ? _circleDiscSprite : _solidSprite;
            var nodeAImg = CreateRectImage($"{name}_A", parent,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(nodeSize, nodeSize),
                Color.white, dotSprite);
            nodeAImg.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            nodeAImg.raycastTarget = false;

            var nodeBImg = CreateRectImage($"{name}_B", parent,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(nodeSize, nodeSize),
                Color.white, dotSprite);
            nodeBImg.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            nodeBImg.raycastTarget = false;

            return new DnaBasePairUI
            {
                connectorRt = connImg.rectTransform,
                connectorImg = connImg,
                nodeARt = nodeAImg.rectTransform,
                nodeAImg = nodeAImg,
                nodeBRt = nodeBImg.rectTransform,
                nodeBImg = nodeBImg
            };
        }

        private void BuildKeystoneChoiceScreen(Transform parent)
        {
            _keystoneChoiceScreen = CreateFullscreenLayer("KeystoneChoiceScreen", parent);
            var dim = _keystoneChoiceScreen.AddComponent<Image>();
            dim.sprite = _solidSprite;
            dim.color = new Color(0.008f, 0.016f, 0.036f, 0.90f);

            var modal = CreateSciFiPanel("KeystoneChoiceModal", _keystoneChoiceScreen.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1060f, 514f),
                out Image modalBorder, pivot: new Vector2(0.5f, 0.5f));
            modal.GetComponent<Image>().color = new Color(0.016f, 0.031f, 0.078f, 0.98f);
            modalBorder.color = new Color(0.45f, 0.85f, 0.96f, 0.72f);

            // Franja superior luminosa / iridiscente
            _keystoneTopStripImg = CreateRectImage("KeystoneTopStrip", modal.transform,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -2f), new Vector2(0f, 5f),
                new Color(0.28f, 0.88f, 0.95f, 0.95f), _accentHorizSprite != null ? _accentHorizSprite : _solidSprite);
            _keystoneTopStripImg.rectTransform.pivot = new Vector2(0.5f, 1f);
            _keystoneTopStripImg.raycastTarget = false;

            // Grupo de cabecera compacto (Título + 1 línea de subtítulo dinámico)
            var headerGo = new GameObject("KeystoneHeaderGroup", typeof(RectTransform), typeof(CanvasGroup));
            headerGo.transform.SetParent(modal.transform, false);
            var headerRt = headerGo.GetComponent<RectTransform>();
            headerRt.anchorMin = new Vector2(0f, 1f);
            headerRt.anchorMax = new Vector2(1f, 1f);
            headerRt.pivot = new Vector2(0.5f, 1f);
            headerRt.anchoredPosition = new Vector2(0f, -16f);
            headerRt.sizeDelta = new Vector2(0f, 68f);
            _keystoneHeaderGroup = headerGo.GetComponent<CanvasGroup>();

            var title = BindLoc(CreateText("KeystoneTitle", headerGo.transform, string.Empty,
                27f, FontStyles.Bold, Color.white,
                new Vector2(0f, -2f), new Vector2(780f, 34f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f)), () => LocalizationManager.Get("keystone.modal.title"));
            title.rectTransform.pivot = new Vector2(0.5f, 1f);
            ConfigureFitText(title, 20f, 27f);

            _keystoneSubtitleText = CreateText("KeystoneSub", headerGo.transform, string.Empty,
                13.5f, FontStyles.Bold, PrimordiaPalette.AnomalocarisGold,
                new Vector2(0f, -40f), new Vector2(920f, 22f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f));
            _keystoneSubtitleText.rectTransform.pivot = new Vector2(0.5f, 1f);
            ConfigureFitText(_keystoneSubtitleText, 10.5f, 13.5f, wrap: false, ellipsis: true);

            _keystoneCards.Clear();
            float[] xOffsets = { -340f, 0f, 340f };
            for (int i = 0; i < 3; i++)
            {
                var cardGo = CreateSciFiPanel($"KeystoneCard_{i}", modal.transform,
                    new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(xOffsets[i], -92f), new Vector2(318f, 322f),
                    out Image cBorder, pivot: new Vector2(0.5f, 1f));
                cardGo.GetComponent<Image>().color = new Color(0.024f, 0.052f, 0.098f, 0.97f);
                var cg = cardGo.AddComponent<CanvasGroup>();

                var btn = cardGo.AddComponent<Button>();
                var colors = btn.colors;
                colors.normalColor = Color.white;
                colors.highlightedColor = new Color(1.14f, 1.20f, 1.28f, 1f);
                colors.pressedColor = new Color(0.86f, 0.92f, 1f, 1f);
                btn.colors = colors;
                int captured = i;
                btn.onClick.AddListener(() => SelectKeystoneCard(captured));

                // Encabezado coloreado de la vía + destino evolutivo (sin insignias [1..3])
                var headerBand = CreateRectImage("CardHeaderBand", cardGo.transform,
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -2f), new Vector2(-4f, 52f),
                    new Color(0.10f, 0.24f, 0.30f, 0.48f), _solidSprite);
                headerBand.rectTransform.pivot = new Vector2(0.5f, 1f);
                headerBand.raycastTarget = false;

                var branchTag = CreateText("BranchTag", headerBand.transform, string.Empty, 12.5f, FontStyles.Bold, Color.white,
                    new Vector2(14f, -6f), new Vector2(290f, 22f), TextAlignmentOptions.Center);
                ConfigureFitText(branchTag, 9.5f, 12.5f, wrap: false, ellipsis: true);

                var destinyTxt = CreateText("DestinyTag", headerBand.transform, string.Empty, 10.5f, FontStyles.Italic, new Color(0.86f, 0.92f, 0.97f, 0.92f),
                    new Vector2(14f, -29f), new Vector2(290f, 18f), TextAlignmentOptions.Center);
                ConfigureFitText(destinyTxt, 8.5f, 10.5f, wrap: false, ellipsis: true);

                var kTitle = CreateText("KsTitle", cardGo.transform, string.Empty, 20.5f, FontStyles.Bold, PrimordiaPalette.UiTextPrimary,
                    new Vector2(16f, -64f), new Vector2(286f, 46f), TextAlignmentOptions.Center);
                ConfigureFitText(kTitle, 14f, 20.5f, wrap: true);

                var kDesc = CreateText("KsDesc", cardGo.transform, string.Empty, 14.5f, FontStyles.Normal, new Color(0.84f, 0.91f, 0.96f, 0.95f),
                    new Vector2(18f, -120f), new Vector2(282f, 108f), TextAlignmentOptions.TopLeft);
                ConfigureFitText(kDesc, 11.5f, 14.5f, wrap: true);

                var affLbl = CreateText("KsAffinity", cardGo.transform, string.Empty, 11f, FontStyles.Bold, new Color(0.78f, 0.90f, 0.96f, 0.92f),
                    new Vector2(0f, 84f), new Vector2(260f, 18f), TextAlignmentOptions.Center,
                    new Vector2(0.5f, 0f), new Vector2(0.5f, 0f));
                affLbl.rectTransform.pivot = new Vector2(0.5f, 0f);
                ConfigureFitText(affLbl, 9f, 11f, wrap: false);

                // Puntos de progreso visual de vía (6 puntos)
                var cardUi = new KeystoneCardUI
                {
                    go = cardGo,
                    rt = cardGo.GetComponent<RectTransform>(),
                    canvasGroup = cg,
                    button = btn,
                    borderImage = cBorder,
                    headerBgImage = headerBand,
                    keyBadgeText = null,
                    branchTagText = branchTag,
                    destinyText = destinyTxt,
                    titleText = kTitle,
                    powerHeaderText = null,
                    descText = kDesc,
                    affinityLabelText = affLbl,
                    keptTagText = null
                };

                Sprite dotSprite = _circleDiscSprite != null ? _circleDiscSprite : _solidSprite;
                float dotsStartX = -50f;
                for (int d = 0; d < 6; d++)
                {
                    var dotImg = CreateRectImage($"PathDot_{d}", cardGo.transform,
                        new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                        new Vector2(dotsStartX + d * 20f, 68f), new Vector2(11f, 11f),
                        new Color(0.18f, 0.28f, 0.34f, 0.85f), dotSprite);
                    dotImg.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                    dotImg.raycastTarget = false;
                    cardUi.pathDots[d] = dotImg;
                }

                var pickHint = CreateRectImage("PickHintBg", cardGo.transform,
                    new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(252f, 34f),
                    new Color(0.08f, 0.22f, 0.29f, 0.95f), _glassPanelSprite);
                pickHint.type = Image.Type.Sliced;
                pickHint.rectTransform.pivot = new Vector2(0.5f, 0f);
                var pickLbl = BindLoc(CreateText("PickLbl", pickHint.transform, string.Empty, 13.5f, FontStyles.Bold, Color.white,
                    Vector2.zero, Vector2.zero, TextAlignmentOptions.Center, Vector2.zero, Vector2.one),
                    () => LocalizationManager.Get("keystone.modal.pick_hint"));
                ConfigureFitText(pickLbl, 10.5f, 13.5f);
                cardUi.pickHintBg = pickHint;
                cardUi.pickHintText = pickLbl;

                // Overlay de candado para vías no cultivadas o selladas definitivamente (sin emojis)
                var lockObj = new GameObject("LockOverlay", typeof(RectTransform), typeof(Image));
                lockObj.transform.SetParent(cardGo.transform, false);
                var lockRt = lockObj.GetComponent<RectTransform>();
                lockRt.anchorMin = Vector2.zero;
                lockRt.anchorMax = Vector2.one;
                lockRt.offsetMin = new Vector2(2f, 2f);
                lockRt.offsetMax = new Vector2(-2f, -54f);
                var lockDim = lockObj.GetComponent<Image>();
                lockDim.sprite = _solidSprite;
                lockDim.color = new Color(0.012f, 0.022f, 0.042f, 0.92f);
                lockDim.raycastTarget = true;

                // Icono de candado geométrico limpio (arco de 3 trazos + cuerpo sólido + cerradura)
                Color steelCol = new Color(0.76f, 0.83f, 0.90f, 0.96f);
                var shackleLeft = CreateRectImage("LockShackleL", lockObj.transform,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-9f, 58f), new Vector2(4.5f, 20f),
                    steelCol, _solidSprite);
                shackleLeft.raycastTarget = false;
                var shackleRight = CreateRectImage("LockShackleR", lockObj.transform,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(9f, 58f), new Vector2(4.5f, 20f),
                    steelCol, _solidSprite);
                shackleRight.raycastTarget = false;
                var shackleTop = CreateRectImage("LockShackleT", lockObj.transform,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 67f), new Vector2(22.5f, 4.5f),
                    steelCol, _solidSprite);
                shackleTop.raycastTarget = false;

                var lockBody = CreateRectImage("LockBody", lockObj.transform,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 36f), new Vector2(38f, 28f),
                    new Color(0.30f, 0.37f, 0.46f, 1f), _solidSprite);
                lockBody.raycastTarget = false;
                var lockRim = CreateRectImage("LockBodyTopRim", lockBody.transform,
                    new Vector2(0f, 1f), new Vector2(1f, 1f), Vector2.zero, new Vector2(0f, 2f),
                    new Color(0.62f, 0.72f, 0.82f, 0.75f), _solidSprite);
                lockRim.rectTransform.pivot = new Vector2(0.5f, 1f);
                lockRim.raycastTarget = false;
                var keyhole = CreateRectImage("LockKeyhole", lockBody.transform,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 2f), new Vector2(6f, 6f),
                    new Color(0.03f, 0.05f, 0.09f, 1f), _circleDiscSprite != null ? _circleDiscSprite : _solidSprite);
                keyhole.raycastTarget = false;
                var keyholeStem = CreateRectImage("LockKeyholeStem", lockBody.transform,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -4f), new Vector2(3.5f, 7f),
                    new Color(0.03f, 0.05f, 0.09f, 1f), _solidSprite);
                keyholeStem.raycastTarget = false;

                var lockBadge = CreateText("LockBadge", lockObj.transform, string.Empty, 14f, FontStyles.Bold, PrimordiaPalette.Hex("#94A3B8"),
                    new Vector2(0f, -4f), new Vector2(276f, 24f), TextAlignmentOptions.Center,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
                lockBadge.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                ConfigureFitText(lockBadge, 11f, 14f, wrap: false);

                var lockReason = CreateText("LockReason", lockObj.transform, string.Empty, 13f, FontStyles.Normal, new Color(0.86f, 0.91f, 0.96f, 0.98f),
                    new Vector2(0f, -52f), new Vector2(268f, 68f), TextAlignmentOptions.Center,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
                lockReason.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                ConfigureFitText(lockReason, 10.5f, 13f, wrap: true);

                lockObj.SetActive(false);
                cardUi.lockOverlayObj = lockObj;
                cardUi.lockBadgeText = lockBadge;
                cardUi.lockReasonText = lockReason;

                _keystoneCards.Add(cardUi);
            }

            // Boton SIEMPRE disponible para aplazar y seguir explorando
            _keystoneContinueBtn = CreateSciFiButton("KeystoneContinueBtn", modal.transform,
                LocalizationManager.Get("keystone.modal.continue_exploring"), 14.5f,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 22f), new Vector2(316f, 44f),
                out Image contBorder, out TextMeshProUGUI contLbl);
            BindLoc(contLbl, () => LocalizationManager.Get("keystone.modal.continue_exploring"));
            _keystoneContinueBtn.GetComponent<RectTransform>().pivot = new Vector2(0.5f, 0f);
            _keystoneContinueBtn.GetComponent<Image>().color = new Color(0.05f, 0.14f, 0.19f, 0.96f);
            contBorder.color = PrimordiaPalette.UiAccentCyan;
            contLbl.color = Color.white;
            _keystoneContinueBtn.onClick.AddListener(() => PrimordiaGameController.Instance?.DeferKeystoneChoice());

            // Capa pre-alocada de animación de reescritura de ADN (0 GC por frame, unscaledDeltaTime)
            _dnaAnimRootObj = new GameObject("DnaMutationAnimOverlay", typeof(RectTransform), typeof(CanvasGroup));
            _dnaAnimRootObj.transform.SetParent(modal.transform, false);
            var animRt = _dnaAnimRootObj.GetComponent<RectTransform>();
            animRt.anchorMin = Vector2.zero;
            animRt.anchorMax = Vector2.one;
            animRt.offsetMin = Vector2.zero;
            animRt.offsetMax = Vector2.zero;
            _dnaAnimCanvasGroup = _dnaAnimRootObj.GetComponent<CanvasGroup>();
            _dnaAnimCanvasGroup.alpha = 0f;

            var helixContainer = new GameObject("DnaHelix16", typeof(RectTransform));
            helixContainer.transform.SetParent(_dnaAnimRootObj.transform, false);
            var helixRt = helixContainer.GetComponent<RectTransform>();
            helixRt.anchorMin = new Vector2(0.5f, 0.5f);
            helixRt.anchorMax = new Vector2(0.5f, 0.5f);
            helixRt.pivot = new Vector2(0.5f, 0.5f);
            helixRt.anchoredPosition = new Vector2(0f, 22f);
            helixRt.sizeDelta = new Vector2(760f, 128f);

            _dnaHelixPairs.Clear();
            for (int p = 0; p < 16; p++)
            {
                _dnaHelixPairs.Add(CreateHelixPairUI(helixContainer.transform, $"HelixPair_{p}", 16f, 3.2f));
            }

            _dnaAnimTransitionText = CreateText("DnaAnimTransition", _dnaAnimRootObj.transform, string.Empty,
                21f, FontStyles.Bold, Color.white,
                new Vector2(0f, -84f), new Vector2(920f, 32f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            _dnaAnimTransitionText.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            ConfigureFitText(_dnaAnimTransitionText, 14f, 21f, wrap: false);

            _dnaAnimTraitText = CreateText("DnaAnimTrait", _dnaAnimRootObj.transform, string.Empty,
                25f, FontStyles.Bold, PrimordiaPalette.AnomalocarisGold,
                new Vector2(0f, -124f), new Vector2(920f, 36f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            _dnaAnimTraitText.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            ConfigureFitText(_dnaAnimTraitText, 16f, 25f, wrap: false);

            _dnaAnimFutureText = CreateText("DnaAnimFuture", _dnaAnimRootObj.transform, string.Empty,
                14.5f, FontStyles.Italic, new Color(0.80f, 0.91f, 0.97f, 0.95f),
                new Vector2(0f, -162f), new Vector2(900f, 26f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            _dnaAnimFutureText.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            ConfigureFitText(_dnaAnimFutureText, 11f, 14.5f, wrap: false);

            _dnaAnimSkipHintText = BindLoc(CreateText("DnaAnimSkipHint", _dnaAnimRootObj.transform, string.Empty,
                11.5f, FontStyles.Normal, new Color(0.66f, 0.80f, 0.88f, 0.72f),
                new Vector2(0f, 24f), new Vector2(520f, 20f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f)),
                () => LocalizationManager.Get("keystone.anim.skip_hint"));
            _dnaAnimSkipHintText.rectTransform.pivot = new Vector2(0.5f, 0f);
            ConfigureFitText(_dnaAnimSkipHintText, 9.5f, 11.5f, wrap: false);

            var skipBtnGo = new GameObject("DnaAnimSkipCatcher", typeof(RectTransform), typeof(Image), typeof(Button));
            skipBtnGo.transform.SetParent(_dnaAnimRootObj.transform, false);
            var skipRt = skipBtnGo.GetComponent<RectTransform>();
            skipRt.anchorMin = Vector2.zero;
            skipRt.anchorMax = Vector2.one;
            skipRt.offsetMin = Vector2.zero;
            skipRt.offsetMax = Vector2.zero;
            var skipImg = skipBtnGo.GetComponent<Image>();
            skipImg.color = new Color(0f, 0f, 0f, 0f);
            _dnaAnimSkipBtn = skipBtnGo.GetComponent<Button>();
            _dnaAnimSkipBtn.transition = Selectable.Transition.None;
            _dnaAnimSkipBtn.onClick.AddListener(TrySkipDnaMutationAnimation);

            _dnaAnimRootObj.SetActive(false);
            _keystoneChoiceScreen.SetActive(false);
        }

        private void PopulateKeystoneChoiceModal()
        {
            EconomyManager eco = EconomyManager.Instance;
            if (eco == null || _keystoneChoiceScreen == null) return;

            _dnaAnimActive = false;
            _dnaAnimElapsed = 0f;
            _selectedKeystoneCardIndex = -1;
            if (_dnaAnimRootObj != null) _dnaAnimRootObj.SetActive(false);
            if (_keystoneHeaderGroup != null) _keystoneHeaderGroup.alpha = 1f;
            if (_keystoneContinueBtn != null) _keystoneContinueBtn.gameObject.SetActive(true);

            int activeScale = ScaleSpaceManager.Instance != null ? ScaleSpaceManager.Instance.ActiveScaleIndex : eco.CurrentScaleIndex;
            List<KeystoneDefinition> choices = eco.GetAvailableKeystoneChoices(activeScale);
            _currentKeystoneOffers.Clear();
            _currentKeystoneOffers.AddRange(choices);

            if (_currentKeystoneOffers.Count == 0)
            {
                PrimordiaGameController.Instance?.CompleteKeystoneChoice();
                return;
            }

            if (_keystoneSubtitleText != null)
            {
                _keystoneSubtitleText.text = eco.LockedEvolutionBranch != EvolutionBranch.None
                    ? LocalizationManager.Format("keystone.modal.subtitle_locked", GetPathShortName(eco.LockedEvolutionBranch))
                    : LocalizationManager.Get("keystone.modal.subtitle");
                _keystoneSubtitleText.color = eco.LockedEvolutionBranch != EvolutionBranch.None
                    ? EconomyManager.GetBranchAccentColor(eco.LockedEvolutionBranch)
                    : PrimordiaPalette.AnomalocarisGold;
            }

            int count = Mathf.Min(_currentKeystoneOffers.Count, _keystoneCards.Count);
            float[] xLayout = count == 1 ? new[] { 0f } : (count == 2 ? new[] { -172f, 172f } : new[] { -340f, 0f, 340f });

            for (int i = 0; i < _keystoneCards.Count; i++)
            {
                KeystoneCardUI ui = _keystoneCards[i];
                bool show = i < count;
                ui.go.SetActive(show);
                if (!show) continue;

                KeystoneDefinition def = _currentKeystoneOffers[i];
                bool eligible = eco.CanChooseEvolutionBranch(def.Branch);
                bool isLockedToThis = eco.LockedEvolutionBranch == def.Branch;
                bool isSealed = eco.LockedEvolutionBranch != EvolutionBranch.None && !isLockedToThis;

                ui.rt.anchoredPosition = new Vector2(xLayout[i], -92f);
                if (ui.canvasGroup != null)
                {
                    ui.canvasGroup.alpha = 1f;
                    ui.canvasGroup.blocksRaycasts = true;
                }
                if (ui.button != null)
                    ui.button.interactable = eligible;
                ui.borderImage.color = eligible ? def.AccentColor : new Color(0.32f, 0.38f, 0.44f, 0.65f);
                if (ui.headerBgImage != null)
                {
                    Color darkBand = Color.Lerp(new Color(0.02f, 0.04f, 0.08f, 1f), eligible ? def.AccentColor : new Color(0.35f, 0.40f, 0.46f, 1f), 0.24f);
                    ui.headerBgImage.color = new Color(darkBand.r, darkBand.g, darkBand.b, 0.92f);
                }
                if (ui.keyBadgeText != null) ui.keyBadgeText.color = Color.white;
                ui.branchTagText.text = GetPathShortName(def.Branch);
                ui.branchTagText.color = eligible ? Color.Lerp(def.AccentColor, Color.white, 0.58f) : new Color(0.68f, 0.74f, 0.80f, 0.85f);
                if (ui.destinyText != null)
                {
                    if (isLockedToThis)
                    {
                        ui.destinyText.text = LocalizationManager.Get("keystone.state.active_definitive");
                    }
                    else if (activeScale <= 1)
                    {
                        string mottoKey = def.Branch switch
                        {
                            EvolutionBranch.Symbiotic => "keystone.era1_motto.symbiotic",
                            EvolutionBranch.Seismic => "keystone.era1_motto.seismic",
                            EvolutionBranch.TechRadioactive => "keystone.era1_motto.techrad",
                            _ => "keystone.era1_motto.symbiotic"
                        };
                        ui.destinyText.text = LocalizationManager.Get(mottoKey);
                    }
                    else
                    {
                        ui.destinyText.text = GetPathDestinyText(def.Branch);
                    }
                }
                ui.titleText.text = LocalizationManager.Get(def.TitleKey).ToUpperInvariant();
                ui.titleText.color = eligible ? Color.Lerp(def.AccentColor, Color.white, 0.42f) : new Color(0.50f, 0.56f, 0.62f, 0.70f);
                ui.descText.text = LocalizationManager.Get(def.DescKey);
                ui.descText.gameObject.SetActive(eligible);

                int curAff = eco.GetAffinity(def.Branch);
                if (ui.affinityLabelText != null)
                {
                    ui.affinityLabelText.text = LocalizationManager.Format("keystone.card.affinity", curAff);
                    ui.affinityLabelText.color = eligible ? Color.Lerp(def.AccentColor, Color.white, 0.45f) : new Color(0.60f, 0.66f, 0.72f, 0.85f);
                    ui.affinityLabelText.gameObject.SetActive(eligible);
                }

                int deltaAff = def.IsGeneticAmplification ? 1 : 0;
                int afterAff = Mathf.Clamp(curAff + deltaAff, 0, 9);
                for (int d = 0; d < ui.pathDots.Length; d++)
                {
                    if (ui.pathDots[d] == null) continue;
                    ui.pathDots[d].gameObject.SetActive(eligible);
                    if (d < curAff)
                        ui.pathDots[d].color = eligible ? def.AccentColor : new Color(0.45f, 0.50f, 0.56f, 0.75f);
                    else if (eligible && d < afterAff)
                        ui.pathDots[d].color = Color.Lerp(def.AccentColor, Color.white, 0.45f);
                    else
                        ui.pathDots[d].color = new Color(0.16f, 0.26f, 0.34f, 0.65f);
                }

                if (ui.lockOverlayObj != null)
                    ui.lockOverlayObj.SetActive(!eligible);
                if (!eligible)
                {
                    if (ui.lockBadgeText != null)
                    {
                        if (isSealed)
                            ui.lockBadgeText.text = LocalizationManager.Get("keystone.card.sealed_badge");
                        else
                        {
                            int minReq = eco.GetMinBranchAffinityThreshold(activeScale);
                            int targetReq = curAff < minReq ? minReq : eco.GetMaxAffinity();
                            ui.lockBadgeText.text = LocalizationManager.Format("keystone.card.locked_progress", curAff, targetReq);
                        }
                    }
                    if (ui.lockReasonText != null)
                        ui.lockReasonText.text = eco.GetBranchUnlockRequirementText(def.Branch);
                }
                if (ui.pickHintBg != null)
                    ui.pickHintBg.gameObject.SetActive(eligible);
                if (eligible && ui.pickHintText != null)
                    ui.pickHintText.text = LocalizationManager.Get("keystone.modal.pick_hint");
            }
        }

        public void SelectKeystoneCard(int index)
        {
            if (_dnaAnimActive) return;
            if (index < 0 || index >= _currentKeystoneOffers.Count) return;
            EconomyManager eco = EconomyManager.Instance;
            if (eco == null) return;

            KeystoneDefinition def = _currentKeystoneOffers[index];
            if (!eco.CanChooseEvolutionBranch(def.Branch)) return;
            EvolutionBranch prevBranch = eco.DominantBranch;
            Color prevColor = prevBranch == EvolutionBranch.None
                ? new Color(0.60f, 0.86f, 0.91f, 1f)
                : EconomyManager.GetBranchAccentColor(prevBranch);

            if (!eco.TryUnlockKeystone(def.Id)) return;

            PrimordiaAudio.Instance?.PlayMutationChord();
            _edgePulseColor = def.AccentColor;
            _edgePulseTimer = 0.85f;

            _dnaAnimActive = true;
            _dnaAnimElapsed = 0f;
            _selectedKeystoneCardIndex = index;
            _dnaAnimFromColor = prevColor;
            _dnaAnimToColor = def.AccentColor;
            _dnaAnimTraitName = LocalizationManager.Get(def.TitleKey).ToUpperInvariant();

            string prevLabel = GetPathShortName(prevBranch);
            string targetLabel = GetPathShortName(def.Branch);
            if (_dnaAnimTransitionText != null)
            {
                if (prevBranch == def.Branch && prevBranch != EvolutionBranch.None)
                {
                    int rank = 0;
                    IReadOnlyList<string> ks = eco.UnlockedKeystones;
                    for (int k = 0; k < ks.Count; k++)
                    {
                        KeystoneDefinition kd = EconomyManager.FindKeystone(ks[k]);
                        if (kd != null && kd.Branch == def.Branch) rank++;
                    }
                    string roman = rank switch { 1 => "I", 2 => "II", 3 => "III", _ => rank.ToString() };
                    _dnaAnimTransitionText.text = LocalizationManager.Format("keystone.anim.same_path", targetLabel, roman);
                }
                else
                {
                    _dnaAnimTransitionText.text = LocalizationManager.Format("keystone.anim.transition", prevLabel, targetLabel);
                }
                _dnaAnimTransitionText.color = Color.Lerp(_dnaAnimToColor, Color.white, 0.35f);
            }
            if (_dnaAnimTraitText != null)
            {
                _dnaAnimTraitText.text = LocalizationManager.Format("keystone.anim.trait_acquired", _dnaAnimTraitName);
                _dnaAnimTraitText.color = Color.Lerp(_dnaAnimToColor, PrimordiaPalette.AnomalocarisGold, 0.45f);
            }
            if (_dnaAnimFutureText != null)
            {
                string destRaw = GetPathDestinyText(def.Branch);
                int colon = destRaw.IndexOf(':');
                string destClean = colon >= 0 && colon + 1 < destRaw.Length ? destRaw.Substring(colon + 1).Trim() : destRaw;
                _dnaAnimFutureText.text = LocalizationManager.Format("keystone.anim.future_shift", destClean);
            }
            if (_dnaAnimSkipHintText != null) _dnaAnimSkipHintText.alpha = 0f;

            if (_dnaAnimRootObj != null) _dnaAnimRootObj.SetActive(true);
            if (_dnaAnimCanvasGroup != null) _dnaAnimCanvasGroup.alpha = 0f;
            if (_keystoneContinueBtn != null) _keystoneContinueBtn.gameObject.SetActive(false);
            for (int i = 0; i < _keystoneCards.Count; i++)
            {
                KeystoneCardUI ui = _keystoneCards[i];
                if (ui.go.TryGetComponent<Button>(out var cardBtn))
                    cardBtn.interactable = false;
                if (ui.canvasGroup != null)
                    ui.canvasGroup.blocksRaycasts = false;
            }
            UpdateDnaHelixVisuals(0f);
        }

        private void UpdateDnaHelixVisuals(float elapsed)
        {
            int count = _dnaHelixPairs.Count;
            if (count == 0) return;

            float waveProgress = Mathf.InverseLerp(0.15f, 1.15f, elapsed);
            float halfWidth = 350f;
            float phase = elapsed * 3.1f;

            for (int i = 0; i < count; i++)
            {
                DnaBasePairUI pair = _dnaHelixPairs[i];
                float u = count > 1 ? i / (float)(count - 1) : 0.5f;
                float x = Mathf.Lerp(-halfWidth, halfWidth, u);
                float angle = u * Mathf.PI * 3.2f + phase;
                float yA = Mathf.Sin(angle) * 44f;
                float yB = -yA;
                float depthA = 0.5f + 0.5f * Mathf.Cos(angle);
                float depthB = 1f - depthA;

                float rewritten = Mathf.Clamp01((waveProgress - u + 0.08f) / 0.14f);
                float distToWave = Mathf.Abs(waveProgress - u);
                float pulse = (waveProgress > 0f && waveProgress < 1.05f)
                    ? Mathf.Exp(-distToWave * distToWave * 60f)
                    : 0f;

                Color c = Color.Lerp(_dnaAnimFromColor, _dnaAnimToColor, rewritten);
                if (pulse > 0.01f) c = Color.Lerp(c, Color.white, pulse * 0.72f);

                float scaleBoost = 1f + pulse * 0.38f;
                pair.nodeARt.anchoredPosition = new Vector2(x, yA);
                pair.nodeARt.localScale = Vector3.one * (Mathf.Lerp(0.68f, 1.24f, depthA) * scaleBoost);
                pair.nodeAImg.color = new Color(c.r, c.g, c.b, Mathf.Lerp(0.45f, 1f, depthA));

                pair.nodeBRt.anchoredPosition = new Vector2(x, yB);
                pair.nodeBRt.localScale = Vector3.one * (Mathf.Lerp(0.68f, 1.24f, depthB) * scaleBoost);
                pair.nodeBImg.color = new Color(c.r, c.g, c.b, Mathf.Lerp(0.45f, 1f, depthB));

                pair.connectorRt.anchoredPosition = new Vector2(x, 0f);
                pair.connectorRt.sizeDelta = new Vector2(Mathf.Lerp(2.4f, 4.4f, pulse), Mathf.Max(4f, Mathf.Abs(yA - yB)));
                pair.connectorImg.color = new Color(c.r, c.g, c.b, Mathf.Lerp(0.32f, 0.85f, pulse));
            }
        }

        private void UpdateDnaMutationAnimation()
        {
            if (!_keystoneChoiceScreen || !_keystoneChoiceScreen.activeSelf) return;

            if (_keystoneTopStripImg != null)
            {
                float s = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 2.1f);
                Color stripBase = _dnaAnimActive ? _dnaAnimToColor : Color.Lerp(new Color(0.24f, 0.86f, 0.94f), PrimordiaPalette.AnomalocarisGold, s);
                _keystoneTopStripImg.color = stripBase;
            }

            if (!_dnaAnimActive) return;

            _dnaAnimElapsed += Time.unscaledDeltaTime;
            float fadeOutCards = 1f - Mathf.Clamp01(_dnaAnimElapsed / 0.12f);
            for (int i = 0; i < _keystoneCards.Count; i++)
            {
                KeystoneCardUI ui = _keystoneCards[i];
                if (!ui.go.activeSelf) continue;
                if (_dnaAnimElapsed >= 0.12f)
                {
                    ui.go.SetActive(false);
                }
                else if (ui.canvasGroup != null)
                {
                    ui.canvasGroup.alpha = fadeOutCards;
                }
            }
            if (_keystoneHeaderGroup != null)
                _keystoneHeaderGroup.alpha = Mathf.Lerp(1f, 0.35f, Mathf.Clamp01(_dnaAnimElapsed / 0.16f));

            if (_dnaAnimCanvasGroup != null)
                _dnaAnimCanvasGroup.alpha = Mathf.InverseLerp(0.13f, 0.30f, _dnaAnimElapsed);

            if (_dnaAnimSkipHintText != null)
                _dnaAnimSkipHintText.alpha = _dnaAnimElapsed >= DnaAnimSkipThreshold
                    ? Mathf.Lerp(0f, 0.78f, Mathf.InverseLerp(DnaAnimSkipThreshold, DnaAnimSkipThreshold + 0.22f, _dnaAnimElapsed))
                    : 0f;

            UpdateDnaHelixVisuals(_dnaAnimElapsed);

            if (_dnaAnimElapsed >= DnaAnimDuration)
            {
                FinishDnaMutationAnimation();
            }
        }

        public void TrySkipDnaMutationAnimation()
        {
            if (!_dnaAnimActive || _dnaAnimElapsed < DnaAnimSkipThreshold) return;
            FinishDnaMutationAnimation();
        }

        private void FinishDnaMutationAnimation()
        {
            if (!_dnaAnimActive) return;
            Color echoCol = _dnaAnimToColor;
            string traitName = _dnaAnimTraitName;
            _dnaAnimActive = false;
            _dnaAnimElapsed = 0f;
            _selectedKeystoneCardIndex = -1;
            if (_dnaAnimRootObj != null) _dnaAnimRootObj.SetActive(false);

            bool wasAscending = PrimordiaGameController.Instance != null && PrimordiaGameController.Instance.IsAscensionKeystonePending;
            PrimordiaGameController.Instance?.CompleteKeystoneChoice();
            PlayerOrganismController.Instance?.TriggerDnaMutationEcho(echoCol);
            if (!string.IsNullOrEmpty(traitName))
            {
                string rewrittenMsg = LocalizationManager.Format("keystone.banner.rewritten", traitName);
                if (wasAscending)
                {
                    _delayedCombatBannerTimer = 1.65f;
                    _delayedCombatBannerText = rewrittenMsg;
                    _delayedCombatBannerColor = echoCol;
                }
                else
                {
                    ShowCombatBanner(rewrittenMsg, echoCol);
                }
            }
            RefreshAllData();
        }

        private static string GetLiveBranchStatLine(EconomyManager eco, UpgradeBranchId id)
        {
            return id switch
            {
                UpgradeBranchId.Motility => LocalizationManager.Format("myorg.branch.motility", eco.MoveSpeed),
                UpgradeBranchId.Chemotaxis => LocalizationManager.Format("myorg.branch.chemotaxis", eco.AbsorptionRadius),
                UpgradeBranchId.Metabolism => LocalizationManager.Format("myorg.branch.metabolism", eco.NodeYieldMultiplier),
                UpgradeBranchId.Resistance => LocalizationManager.Format("myorg.branch.resistance", Mathf.RoundToInt(eco.ResistanceFactor * 100f)),
                UpgradeBranchId.Fecundity => LocalizationManager.Format("myorg.branch.fecundity", eco.MaxActiveNodes, eco.EffectiveFecundityMultiplier),
                UpgradeBranchId.SymbioticColony => LocalizationManager.Format("myorg.branch.symbiotic", eco.SymbioticAllyCount),
                _ => string.Empty
            };
        }

        private void EnsureOrgPreviewStudio()
        {
            if (_orgPreviewStudioRoot != null) return;

            _orgPreviewRt = new RenderTexture(512, 512, 24, RenderTextureFormat.ARGB32)
            {
                antiAliasing = 4,
                filterMode = FilterMode.Bilinear
            };
            _orgPreviewRt.Create();

            _orgPreviewStudioRoot = new GameObject("__MyOrganismPreviewStudio");
            _orgPreviewStudioRoot.transform.position = new Vector3(0f, -600f, 0f);

            var pivotGo = new GameObject("SubjectPivot");
            pivotGo.transform.SetParent(_orgPreviewStudioRoot.transform, false);
            _orgPreviewPivot = pivotGo;

            var camGo = new GameObject("PreviewCamera");
            camGo.transform.SetParent(_orgPreviewStudioRoot.transform, false);
            _orgPreviewCamera = camGo.AddComponent<Camera>();
            _orgPreviewCamera.clearFlags = CameraClearFlags.SolidColor;
            _orgPreviewCamera.backgroundColor = new Color(0.015f, 0.045f, 0.075f, 1f);
            _orgPreviewCamera.orthographic = true;
            _orgPreviewCamera.nearClipPlane = 0.05f;
            _orgPreviewCamera.farClipPlane = 60f;
            _orgPreviewCamera.cullingMask = 1 << OrgPreviewLayer;
            _orgPreviewCamera.allowHDR = false;
            _orgPreviewCamera.allowMSAA = true;
            _orgPreviewCamera.targetTexture = _orgPreviewRt;
            _orgPreviewCamera.enabled = false;

            var urpCam = camGo.AddComponent<UniversalAdditionalCameraData>();
            urpCam.renderPostProcessing = false;
            urpCam.antialiasing = AntialiasingMode.None;

            var keyGo = new GameObject("PreviewKeyLight");
            keyGo.transform.SetParent(_orgPreviewStudioRoot.transform, false);
            keyGo.transform.rotation = Quaternion.Euler(46f, -32f, 0f);
            var keyLight = keyGo.AddComponent<Light>();
            keyLight.type = LightType.Directional;
            keyLight.color = new Color(0.95f, 0.98f, 1.0f, 1f);
            keyLight.intensity = 1.52f;
            keyLight.cullingMask = 1 << OrgPreviewLayer;

            var rimGo = new GameObject("PreviewRimLight");
            rimGo.transform.SetParent(_orgPreviewStudioRoot.transform, false);
            rimGo.transform.rotation = Quaternion.Euler(-22f, 145f, 0f);
            var rimLight = rimGo.AddComponent<Light>();
            rimLight.type = LightType.Directional;
            rimLight.color = new Color(0.32f, 0.88f, 1.0f, 1f);
            rimLight.intensity = 0.65f;
            rimLight.cullingMask = 1 << OrgPreviewLayer;
        }

        private void UpdateMyOrganismMiniHelix(float unscaledTime, EconomyManager eco)
        {
            int count = _myOrgMiniHelixPairs.Count;
            if (count == 0) return;
            Color neutral = new Color(0.60f, 0.86f, 0.91f, 0.92f);
            IReadOnlyList<string> ks = eco != null ? eco.UnlockedKeystones : null;
            int ksCount = ks != null ? ks.Count : 0;
            float phase = unscaledTime * 1.45f;
            float halfW = 80f;

            for (int i = 0; i < count; i++)
            {
                DnaBasePairUI pair = _myOrgMiniHelixPairs[i];
                float u = count > 1 ? i / (float)(count - 1) : 0.5f;
                float x = Mathf.Lerp(-halfW, halfW, u);
                float angle = u * Mathf.PI * 2.4f + phase;
                float yA = Mathf.Sin(angle) * 11f;
                float yB = -yA;
                float depthA = 0.5f + 0.5f * Mathf.Cos(angle);
                float depthB = 1f - depthA;

                Color c = neutral;
                if (ksCount > 0)
                {
                    KeystoneDefinition kd = EconomyManager.FindKeystone(ks[i % ksCount]);
                    if (kd != null) c = kd.AccentColor;
                }

                pair.nodeARt.anchoredPosition = new Vector2(x, yA);
                pair.nodeARt.localScale = Vector3.one * Mathf.Lerp(0.65f, 1.15f, depthA);
                pair.nodeAImg.color = new Color(c.r, c.g, c.b, Mathf.Lerp(0.45f, 1f, depthA));

                pair.nodeBRt.anchoredPosition = new Vector2(x, yB);
                pair.nodeBRt.localScale = Vector3.one * Mathf.Lerp(0.65f, 1.15f, depthB);
                pair.nodeBImg.color = new Color(c.r, c.g, c.b, Mathf.Lerp(0.45f, 1f, depthB));

                pair.connectorRt.anchoredPosition = new Vector2(x, 0f);
                pair.connectorRt.sizeDelta = new Vector2(pair.connectorRt.sizeDelta.x, Mathf.Max(2f, Mathf.Abs(yA - yB)));
                pair.connectorImg.color = new Color(c.r, c.g, c.b, 0.35f);
            }
        }

        private void SyncOrgPreviewSubject(EconomyManager eco)
        {
            EnsureOrgPreviewStudio();
            int curScale = ScaleSpaceManager.Instance != null ? ScaleSpaceManager.Instance.ActiveScaleIndex : (eco != null ? eco.CurrentScaleIndex : 1);
            int curStage = eco != null ? eco.CurrentTaxonomicStage : 0;

            if (_orgPreviewSubject != null && _orgPreviewBuiltScale == curScale && _orgPreviewBuiltStage == curStage)
            {
                ApplyBranchTintToOrgPreview(_orgPreviewSubject, curScale);
                return;
            }

            if (_orgPreviewSubject != null)
            {
                Destroy(_orgPreviewSubject);
                _orgPreviewSubject = null;
                _orgPreviewLocomotion = null;
            }

            PlayerOrganismController pc = PlayerOrganismController.Instance;
            if (pc != null && curScale >= 3)
                pc.EnsureEra3PbrFormsInstalled();
            Transform visualRoot = pc != null ? pc.transform.Find("VisualRoot") : null;
            if (visualRoot == null) return;

            Transform src = null;
            string prefix = $"Era{curScale}_{curStage}_";
            for (int i = 0; i < visualRoot.childCount; i++)
            {
                Transform ch = visualRoot.GetChild(i);
                if (ch.name.StartsWith(prefix) || (ch.gameObject.activeSelf && ch.name.StartsWith($"Era{curScale}_")))
                {
                    src = ch;
                    if (ch.name.StartsWith(prefix)) break;
                }
            }
            if (src == null) return;

            var clone = Instantiate(src.gameObject);
            clone.name = "OrgPreviewSubject";
            clone.SetActive(true);
            clone.transform.SetParent(_orgPreviewPivot.transform, false);
            clone.transform.localPosition = Vector3.zero;
            clone.transform.localRotation = Quaternion.identity;
            clone.transform.localScale = Vector3.one;

            MeshRenderer[] srcMrs = src.GetComponentsInChildren<MeshRenderer>(true);
            MeshRenderer[] dstMrs = clone.GetComponentsInChildren<MeshRenderer>(true);
            var mpb = new MaterialPropertyBlock();
            int count = Mathf.Min(srcMrs.Length, dstMrs.Length);
            for (int i = 0; i < count; i++)
            {
                MeshRenderer dr = dstMrs[i];
                if (dr == null) continue;
                if (dr.sharedMaterial != null && dr.sharedMaterial.HasProperty("_MembraneColor"))
                {
                    PlayerOrganismController.ResolveChildTint(curScale, curStage, dr.gameObject.name, i, out Color tint, out float boost);
                    mpb.Clear();
                    mpb.SetColor("_InstanceTint", tint);
                    mpb.SetFloat("_InstanceBoost", boost);
                    dr.SetPropertyBlock(mpb);
                }
                else if (srcMrs[i].HasPropertyBlock())
                {
                    srcMrs[i].GetPropertyBlock(mpb);
                    dr.SetPropertyBlock(mpb);
                }
            }

            Collider[] cloneCols = clone.GetComponentsInChildren<Collider>(true);
            for (int c = 0; c < cloneCols.Length; c++)
                if (cloneCols[c] != null) Destroy(cloneCols[c]);

            SetLayerRecursive(clone, OrgPreviewLayer);
            ApplyBranchTintToOrgPreview(clone, curScale);
            _orgPreviewSubject = clone;
            _orgPreviewLocomotion = clone.GetComponentInChildren<ProceduralRigLocomotion>(false);
            if (_orgPreviewLocomotion != null)
                _orgPreviewLocomotion.EnsureInitialized();
            _orgPreviewBuiltScale = curScale;
            _orgPreviewBuiltStage = curStage;

            // Encuadrar camara automaticamente segun bounds reales activos del organismo (excluye mallas procedurales ocultas)
            Renderer[] rends = clone.GetComponentsInChildren<Renderer>(false);
            Bounds b = default;
            bool hasBounds = false;
            for (int i = 0; i < rends.Length; i++)
            {
                if (rends[i] == null) continue;
                if (rends[i] is SkinnedMeshRenderer smr && smr.sharedMesh != null)
                {
                    smr.updateWhenOffscreen = true;
                    Mesh baked = new Mesh();
                    smr.BakeMesh(baked, false);
                    Vector3[] verts = baked.vertices;
                    Matrix4x4 trs = Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
                    for (int v = 0; v < verts.Length; v++)
                    {
                        Vector3 wp = trs.MultiplyPoint3x4(verts[v]);
                        if (!hasBounds) { b = new Bounds(wp, Vector3.zero); hasBounds = true; }
                        else b.Encapsulate(wp);
                    }
                    DestroyImmediate(baked);
                }
                else
                {
                    if (!hasBounds) { b = rends[i].bounds; hasBounds = true; }
                    else b.Encapsulate(rends[i].bounds);
                }
            }
            if (!hasBounds || b.size.sqrMagnitude < 0.0001f)
                b = new Bounds(_orgPreviewStudioRoot.transform.position, Vector3.one);

            Vector3 camDir = new Vector3(0.32f, 0.72f, -0.62f).normalized;
            _orgPreviewCamera.transform.position = b.center + camDir * 12f;
            _orgPreviewCamera.transform.LookAt(b.center, Vector3.up);
            _orgPreviewCamera.orthographicSize = Mathf.Max(0.42f, b.extents.magnitude * 1.15f);
        }

        private void UpdateMyOrganismLivePreview()
        {
            bool active = _bichopediaScreen != null && _bichopediaScreen.activeSelf && _selectedBichopediaCategory == BichopediaCategory.MyOrganism;
            if (_orgPreviewCamera != null && _orgPreviewCamera.enabled != active)
                _orgPreviewCamera.enabled = active;
            if (!active) return;

            UpdateMyOrganismMiniHelix(Time.unscaledTime, EconomyManager.Instance);
            SyncOrgPreviewSubject(EconomyManager.Instance);
            if (_orgPreviewPivot == null) return;

            float dt = Time.unscaledDeltaTime;
            float t = Time.unscaledTime;
            if (Mathf.Abs(_orgPreviewInertiaX) > 0.05f)
            {
                _orgPreviewYaw += _orgPreviewInertiaX * dt;
                _orgPreviewInertiaX = Mathf.Lerp(_orgPreviewInertiaX, 0f, 1f - Mathf.Exp(-6f * dt));
            }
            else
            {
                _orgPreviewYaw += dt * 22f;
            }

            _orgPreviewPivot.transform.localRotation = Quaternion.Euler(_orgPreviewPitch, _orgPreviewYaw, 0f);
            float breath = 1f + Mathf.Sin(t * 2.6f) * 0.04f;
            _orgPreviewPivot.transform.localScale = Vector3.one * breath;

            if (_orgPreviewLocomotion != null)
            {
                _orgPreviewLocomotion.TickLocomotion(dt, 0.28f, 0f, false);
            }
            else if (_orgPreviewSubject != null)
            {
                for (int i = 0; i < _orgPreviewSubject.transform.childCount; i++)
                {
                    Transform ch = _orgPreviewSubject.transform.GetChild(i);
                    string n = ch.name;
                    if (n.StartsWith("Cerata"))
                    {
                        float side = (i % 2 == 0) ? 1f : -1f;
                        int pair = i / 2;
                        float ph = t * 4.8f - pair * 0.8f;
                        ch.localRotation = Quaternion.Euler(-8f + Mathf.Sin(ph) * 24f, side * 22f, side * (-46f + Mathf.Cos(ph) * 20f));
                    }
                    else if (n.StartsWith("Flagellum") || n.StartsWith("Tentacle"))
                        ch.localRotation = Quaternion.Euler(Mathf.Sin(t * 4.5f + i) * 14f, Mathf.Cos(t * 3.8f + i) * 12f, 0f);
                    else if (n.StartsWith("Fin") || n.StartsWith("Lobe"))
                        ch.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 5.2f + i * 0.5f) * 16f);
                    else if (n.StartsWith("Leg_") || n.StartsWith("Crest") || n.StartsWith("Tail"))
                        ch.localRotation = Quaternion.Euler(Mathf.Sin(t * 4.0f + i * 0.9f) * 8f, Mathf.Cos(t * 3.2f + i) * 6f, 0f);
                    else if (n.StartsWith("Mitochondrion_") || n.StartsWith("DaughterColony_"))
                    {
                        float r = n.StartsWith("Mito") ? 0.52f : 0.36f;
                        float ang = t * 1.8f + i * 1.15f;
                        ch.localPosition = new Vector3(Mathf.Cos(ang) * r, Mathf.Sin(ang * 2f + i) * 0.14f, Mathf.Sin(ang) * r);
                    }
                }
            }
        }

        // ------------------------------------------------------------------ Tutorial Interactivo y Discovery Spotlight (Vidrio Organico)

        private void BuildPathwaysTutorialScreen(Transform parent)
        {
            _pathwaysTutorialScreen = CreateFullscreenLayer("PathwaysTutorialScreen", parent);
            var dim = _pathwaysTutorialScreen.AddComponent<Image>();
            dim.sprite = _solidSprite;
            dim.color = new Color(0.01f, 0.025f, 0.05f, 0.86f);

            var modal = CreateSciFiPanel("PathwaysTutorialModal", _pathwaysTutorialScreen.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(840f, 434f),
                out Image modalBorder, pivot: new Vector2(0.5f, 0.5f));
            modal.GetComponent<Image>().color = new Color(0.018f, 0.042f, 0.082f, 0.98f);
            modalBorder.color = PrimordiaPalette.Hex("#1FE0D4");

            var title = BindLoc(CreateText("PathTutTitle", modal.transform, string.Empty,
                26f, FontStyles.Bold, Color.white,
                new Vector2(0f, -22f), new Vector2(760f, 34f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f)), () => LocalizationManager.Get("pathways.tut.title"));
            title.rectTransform.pivot = new Vector2(0.5f, 1f);
            ConfigureFitText(title, 18f, 26f);

            var intro = BindLoc(CreateText("PathTutIntro", modal.transform, string.Empty,
                14f, FontStyles.Normal, new Color(0.80f, 0.90f, 0.96f, 0.95f),
                new Vector2(0f, -60f), new Vector2(760f, 22f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f)), () => LocalizationManager.Get("pathways.tut.intro"));
            intro.rectTransform.pivot = new Vector2(0.5f, 1f);
            ConfigureFitText(intro, 10.5f, 14f, wrap: false);

            void AddPathwayRow(string id, float yOffset, Color col, string titleKey, string bodyKey)
            {
                var row = CreateSciFiPanel($"PathTutRow_{id}", modal.transform,
                    new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, yOffset), new Vector2(772f, 58f),
                    out Image rBorder, pivot: new Vector2(0.5f, 1f));
                Color darkBg = Color.Lerp(new Color(0.02f, 0.045f, 0.075f, 1f), col, 0.14f);
                row.GetComponent<Image>().color = new Color(darkBg.r, darkBg.g, darkBg.b, 0.96f);
                rBorder.color = new Color(col.r, col.g, col.b, 0.78f);

                var strip = CreateRectImage("AccentStrip", row.transform,
                    new Vector2(0f, 0f), new Vector2(0f, 1f), Vector2.zero, new Vector2(8f, 0f),
                    col, _solidSprite);
                strip.rectTransform.pivot = new Vector2(0f, 0.5f);
                strip.raycastTarget = false;

                var rTitle = BindLoc(CreateText("RowTitle", row.transform, string.Empty,
                    14.5f, FontStyles.Bold, Color.Lerp(col, Color.white, 0.25f),
                    new Vector2(22f, -8f), new Vector2(728f, 20f), TextAlignmentOptions.Left),
                    () => LocalizationManager.Get(titleKey));
                ConfigureFitText(rTitle, 11.5f, 14.5f, wrap: false);

                var rBody = BindLoc(CreateText("RowBody", row.transform, string.Empty,
                    13.2f, FontStyles.Normal, new Color(0.88f, 0.93f, 0.97f, 0.96f),
                    new Vector2(22f, -30f), new Vector2(728f, 22f), TextAlignmentOptions.Left),
                    () => LocalizationManager.Get(bodyKey));
                ConfigureFitText(rBody, 10f, 13.2f, wrap: false);
            }

            AddPathwayRow("Sym", -98f, PrimordiaPalette.Hex("#1FE0D4"), "pathways.tut.sym.title", "pathways.tut.sym.body");
            AddPathwayRow("Sei", -166f, PrimordiaPalette.Hex("#D9534F"), "pathways.tut.sei.title", "pathways.tut.sei.body");
            AddPathwayRow("Bio", -234f, PrimordiaPalette.Hex("#6BFF38"), "pathways.tut.bio.title", "pathways.tut.bio.body");

            var noteBox = CreateSciFiPanel("PathTutNote", modal.transform,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 76f), new Vector2(772f, 40f),
                out Image noteBorder, pivot: new Vector2(0.5f, 0f));
            noteBox.GetComponent<Image>().color = new Color(0.12f, 0.09f, 0.02f, 0.94f);
            noteBorder.color = PrimordiaPalette.AnomalocarisGold;
            var noteTxt = BindLoc(CreateText("NoteTxt", noteBox.transform, string.Empty,
                12.8f, FontStyles.Bold, new Color(1f, 0.93f, 0.72f, 0.98f),
                Vector2.zero, Vector2.zero, TextAlignmentOptions.Center, Vector2.zero, Vector2.one),
                () => LocalizationManager.Get("pathways.tut.note"));
            SetEdgeOffsets(noteTxt.rectTransform, 14f, 4f, -14f, -4f);
            ConfigureFitText(noteTxt, 9.5f, 12.8f, wrap: false);

            var okBtn = CreateSciFiButton("PathTutOkBtn", modal.transform,
                LocalizationManager.Get("pathways.tut.ok"), 15f,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 18f), new Vector2(288f, 44f),
                out Image okBorder, out TextMeshProUGUI okLbl);
            BindLoc(okLbl, () => LocalizationManager.Get("pathways.tut.ok"));
            okBtn.GetComponent<RectTransform>().pivot = new Vector2(0.5f, 0f);
            okBorder.color = PrimordiaPalette.Hex("#1FE0D4");
            okBtn.onClick.AddListener(() => PrimordiaGameController.Instance?.ClosePathwaysTutorial());

            _pathwaysTutorialScreen.SetActive(false);
        }

        private void BuildTutorialOverlay(Transform parent)
        {
            _tutorialPanelObj = CreateSciFiPanel("TutorialDialoguePanel", parent,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -18f), new Vector2(680f, 120f),
                out _tutorialAccentBar, pivot: new Vector2(0.5f, 1f));
            _tutorialPanelObj.GetComponent<Image>().color = new Color(0.02f, 0.06f, 0.09f, 0.90f);
            _tutorialCanvasGroup = _tutorialPanelObj.AddComponent<CanvasGroup>();
            _tutorialCanvasGroup.alpha = 1f;
            _tutorialCanvasGroup.interactable = true;
            _tutorialCanvasGroup.blocksRaycasts = true;
            _tutorialAccentBar.color = PrimordiaPalette.UiAccentCyan;

            _tutorialStepTagText = CreateText("TutorialStepTag", _tutorialPanelObj.transform, string.Empty,
                12f, FontStyles.Bold, PrimordiaPalette.UiAccentCyan,
                new Vector2(22f, -12f), new Vector2(260f, 20f), TextAlignmentOptions.Left);
            ConfigureFitText(_tutorialStepTagText, 10f, 12f);

            _tutorialTitleText = CreateText("TutorialTitle", _tutorialPanelObj.transform, string.Empty,
                17.5f, FontStyles.Bold, PrimordiaPalette.UiTextPrimary,
                new Vector2(22f, -32f), new Vector2(490f, 24f), TextAlignmentOptions.Left);
            ConfigureFitText(_tutorialTitleText, 13.5f, 17.5f);

            _tutorialBodyText = CreateText("TutorialBody", _tutorialPanelObj.transform, string.Empty,
                13.5f, FontStyles.Normal, PrimordiaPalette.UiTextSecondary,
                new Vector2(22f, -56f), new Vector2(636f, 26f), TextAlignmentOptions.Left);
            ConfigureFitText(_tutorialBodyText, 11f, 13.5f, wrap: false);

            var objBg = CreateRectImage("TutorialObjectiveBg", _tutorialPanelObj.transform,
                new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, Vector2.zero,
                new Color(0.03f, 0.11f, 0.15f, 0.85f), _glassPanelSprite);
            objBg.type = Image.Type.Sliced;
            objBg.rectTransform.offsetMin = new Vector2(18f, 10f);
            objBg.rectTransform.offsetMax = new Vector2(-18f, 38f);

            _tutorialObjectiveText = CreateText("TutorialObjectiveText", objBg.transform, string.Empty,
                13f, FontStyles.Bold, PrimordiaPalette.UiAccentEmerald,
                Vector2.zero, Vector2.zero, TextAlignmentOptions.Center, Vector2.zero, Vector2.one);
            ConfigureFitText(_tutorialObjectiveText, 10.5f, 13f);

            _tutorialSkipBtn = CreateSciFiButton("TutorialSkipBtn", _tutorialPanelObj.transform, LocalizationManager.Get("tutorial.skip"),
                11.5f, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-16f, -10f), new Vector2(142f, 30f),
                out Image skipBorder, out TextMeshProUGUI skipLbl);
            BindLoc(skipLbl, () => LocalizationManager.Get("tutorial.skip"));
            _tutorialSkipBtn.GetComponent<RectTransform>().pivot = new Vector2(1f, 1f);
            _tutorialSkipBtn.GetComponent<Image>().color = new Color(0.04f, 0.09f, 0.12f, 0.72f);
            skipBorder.color = new Color(0.45f, 0.65f, 0.75f, 0.45f);
            skipLbl.color = PrimordiaPalette.UiTextSecondary;
            _tutorialSkipBtn.onClick.AddListener(() => _tutorialSkipCallback?.Invoke());

            _tutorialPanelObj.SetActive(false);
        }

        private void BuildEraAbilityRevealScreen(Transform parent)
        {
            _eraAbilityRevealScreen = CreateFullscreenLayer("EraAbilityRevealScreen", parent);
            var dim = _eraAbilityRevealScreen.AddComponent<Image>();
            dim.sprite = _solidSprite;
            dim.color = new Color(0.01f, 0.03f, 0.05f, 0.84f);

            var modal = CreateSciFiPanel("EraAbilityRevealModal", _eraAbilityRevealScreen.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(960f, 492f),
                out Image modalBorder, pivot: new Vector2(0.5f, 0.5f));
            modal.GetComponent<Image>().color = PrimordiaPalette.UiPanelBgStrong;
            modalBorder.color = PrimordiaPalette.UiAccentCyan;

            var hdr = BindLoc(CreateText("Header", modal.transform, "", 28f, FontStyles.Bold, PrimordiaPalette.AnomalocarisGold,
                new Vector2(0f, -24f), new Vector2(880f, 38f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f)), () => LocalizationManager.Get("ability_reveal.header"));
            ConfigureFitText(hdr, 20f, 28f);
            hdr.rectTransform.pivot = new Vector2(0.5f, 1f);

            _eraRevealSubtitleText = CreateText("Subtitle", modal.transform, "", 14.5f, FontStyles.Bold, PrimordiaPalette.UiAccentEmerald,
                new Vector2(0f, -66f), new Vector2(860f, 24f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f));
            ConfigureFitText(_eraRevealSubtitleText, 11f, 14.5f);
            _eraRevealSubtitleText.rectTransform.pivot = new Vector2(0.5f, 1f);

            // Card 1
            var c1 = CreateSciFiPanel("AbCard1", modal.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(-225f, -108f), new Vector2(420f, 144f), out Image b1, pivot: new Vector2(0.5f, 1f));
            _eraRevealAb1CardBg = c1.GetComponent<Image>();
            _eraRevealAb1CardBg.color = new Color(0.03f, 0.10f, 0.08f, 0.94f);
            _eraRevealAb1Border = b1;
            b1.color = PrimordiaPalette.Hex("#6BFF3B");
            _eraRevealAb1KeyText = CreateText("Key1", c1.transform, "", 15f, FontStyles.Bold, PrimordiaPalette.AnomalocarisGold,
                new Vector2(18f, -14f), new Vector2(160f, 24f), TextAlignmentOptions.Left);
            _eraRevealAb1TitleText = CreateText("Title1", c1.transform, "", 20f, FontStyles.Bold, PrimordiaPalette.UiTextPrimary,
                new Vector2(18f, -42f), new Vector2(384f, 30f), TextAlignmentOptions.Left);
            ConfigureFitText(_eraRevealAb1TitleText, 15f, 20f);
            _eraRevealAb1DescText = CreateText("Desc1", c1.transform, "", 14f, FontStyles.Normal, PrimordiaPalette.UiTextSecondary,
                new Vector2(18f, -76f), new Vector2(384f, 76f), TextAlignmentOptions.TopLeft);
            ConfigureFitText(_eraRevealAb1DescText, 11.5f, 14f, wrap: true);

            // Card 2
            var c2 = CreateSciFiPanel("AbCard2", modal.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(225f, -108f), new Vector2(420f, 144f), out Image b2, pivot: new Vector2(0.5f, 1f));
            c2.GetComponent<Image>().color = new Color(0.04f, 0.09f, 0.14f, 0.94f);
            b2.color = PrimordiaPalette.UiAccentCyan;
            _eraRevealAb2KeyText = CreateText("Key2", c2.transform, "", 15f, FontStyles.Bold, PrimordiaPalette.AnomalocarisGold,
                new Vector2(18f, -14f), new Vector2(160f, 24f), TextAlignmentOptions.Left);
            _eraRevealAb2TitleText = CreateText("Title2", c2.transform, "", 20f, FontStyles.Bold, PrimordiaPalette.UiTextPrimary,
                new Vector2(18f, -42f), new Vector2(384f, 30f), TextAlignmentOptions.Left);
            ConfigureFitText(_eraRevealAb2TitleText, 15f, 20f);
            _eraRevealAb2DescText = CreateText("Desc2", c2.transform, "", 14f, FontStyles.Normal, PrimordiaPalette.UiTextSecondary,
                new Vector2(18f, -76f), new Vector2(384f, 76f), TextAlignmentOptions.TopLeft);
            ConfigureFitText(_eraRevealAb2DescText, 11.5f, 14f, wrap: true);

            _eraRevealAb3NoteText = CreateText("Ab3Note", modal.transform, "", 13f, FontStyles.Italic, PrimordiaPalette.UiTextSecondary,
                new Vector2(0f, -264f), new Vector2(860f, 22f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f));
            _eraRevealAb3NoteText.rectTransform.pivot = new Vector2(0.5f, 1f);

            var tipsBox = CreateSciFiPanel("TipsBox", modal.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -290f), new Vector2(870f, 88f), out Image tipsBorder, pivot: new Vector2(0.5f, 1f));
            tipsBox.GetComponent<Image>().color = new Color(0.03f, 0.08f, 0.11f, 0.90f);
            tipsBorder.color = PrimordiaPalette.AnomalocarisGold;
            BindLoc(CreateText("TipsHdr", tipsBox.transform, "", 13f, FontStyles.Bold, PrimordiaPalette.AnomalocarisGold,
                new Vector2(20f, -10f), new Vector2(830f, 20f), TextAlignmentOptions.Left),
                () => LocalizationManager.Get("ability_reveal.tips_header"));
            _eraRevealTipsText = CreateText("TipsBody", tipsBox.transform, "", 12.5f, FontStyles.Normal, PrimordiaPalette.UiTextPrimary,
                new Vector2(20f, -32f), new Vector2(830f, 50f), TextAlignmentOptions.TopLeft);
            ConfigureFitText(_eraRevealTipsText, 10.5f, 12.5f, wrap: true);

            var okBtn = CreateSciFiButton("EraRevealOkBtn", modal.transform, "", 16f,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 24f), new Vector2(290f, 46f),
                out Image okBorder, out TextMeshProUGUI okLbl);
            okBorder.color = PrimordiaPalette.UiAccentEmerald;
            BindLoc(okLbl, () => LocalizationManager.Get("ability_reveal.continue"));
            okBtn.onClick.AddListener(() => PrimordiaGameController.Instance?.CloseEraAbilityRevealModal());

            _eraAbilityRevealScreen.SetActive(false);
        }

        private void PopulateEraAbilityRevealModal(int scaleIndex)
        {
            if (_eraAbilityRevealScreen == null) return;
            string p;
            Color card1Accent;
            if (scaleIndex >= 3)
            {
                EvolutionBranch e3Br = PlayerOrganismController.ResolveEra3Pathway(EconomyManager.Instance);
                string suf = e3Br == EvolutionBranch.Seismic ? "sei" : (e3Br == EvolutionBranch.TechRadioactive ? "bio" : "sym");
                p = $"ability_reveal.e3_{suf}";
                card1Accent = e3Br == EvolutionBranch.Seismic
                    ? PrimordiaPalette.Hex("#D9534F")
                    : (e3Br == EvolutionBranch.TechRadioactive ? PrimordiaPalette.Hex("#6BFF38") : PrimordiaPalette.Hex("#1FE0D4"));
            }
            else
            {
                EvolutionBranch e2Br = PlayerOrganismController.ResolveEra2SpacePathway(EconomyManager.Instance);
                string suf = e2Br == EvolutionBranch.Seismic ? "sei" : (e2Br == EvolutionBranch.TechRadioactive ? "bio" : "sym");
                p = $"ability_reveal.e2_{suf}";
                card1Accent = e2Br == EvolutionBranch.Seismic
                    ? PrimordiaPalette.Hex("#D9534F")
                    : (e2Br == EvolutionBranch.TechRadioactive ? PrimordiaPalette.Hex("#6BFF38") : PrimordiaPalette.Hex("#1FE0D4"));
            }
            if (_eraRevealAb1Border != null) _eraRevealAb1Border.color = card1Accent;
            if (_eraRevealAb1CardBg != null) _eraRevealAb1CardBg.color = Color.Lerp(new Color(0.02f, 0.05f, 0.08f, 0.95f), card1Accent, 0.16f);
            if (_eraRevealSubtitleText != null) _eraRevealSubtitleText.text = LocalizationManager.Get($"{p}.subtitle");
            if (_eraRevealAb1KeyText != null) _eraRevealAb1KeyText.text = LocalizationManager.Get($"{p}.ab1_key");
            if (_eraRevealAb1TitleText != null) _eraRevealAb1TitleText.text = LocalizationManager.Get($"{p}.ab1_title");
            if (_eraRevealAb1DescText != null) _eraRevealAb1DescText.text = LocalizationManager.Get($"{p}.ab1_desc");
            if (_eraRevealAb2KeyText != null) _eraRevealAb2KeyText.text = LocalizationManager.Get($"{p}.ab2_key");
            if (_eraRevealAb2TitleText != null) _eraRevealAb2TitleText.text = LocalizationManager.Get($"{p}.ab2_title");
            if (_eraRevealAb2DescText != null) _eraRevealAb2DescText.text = LocalizationManager.Get($"{p}.ab2_desc");
            if (_eraRevealAb3NoteText != null)
            {
                bool hasNote = LocalizationManager.HasKey($"{p}.ab3_note");
                _eraRevealAb3NoteText.gameObject.SetActive(hasNote);
                if (hasNote) _eraRevealAb3NoteText.text = LocalizationManager.Get($"{p}.ab3_note");
            }
            if (_eraRevealTipsText != null)
            {
                string tips = $"{LocalizationManager.Get($"{p}.tip1")}\n{LocalizationManager.Get($"{p}.tip2")}";
                if (LocalizationManager.HasKey($"{p}.tip3"))
                    tips += $"\n{LocalizationManager.Get($"{p}.tip3")}";
                _eraRevealTipsText.text = tips;
            }
        }

        private static void ApplyBranchTintToOrgPreview(GameObject subject, int curScale)
        {
            if (subject == null) return;
            EconomyManager eco = EconomyManager.Instance;
            EvolutionBranch branch = eco != null ? eco.DominantBranch : EvolutionBranch.None;
            if (curScale < 3) return;
            var mpb = new MaterialPropertyBlock();
            Renderer[] rends = subject.GetComponentsInChildren<Renderer>(true);
            if (branch == EvolutionBranch.None)
            {
                for (int i = 0; i < rends.Length; i++)
                    if (rends[i] != null) rends[i].SetPropertyBlock(null);
                return;
            }
            Color col = PlayerOrganismController.GetBranchBaseColor(branch, Time.unscaledTime);
            Color hdr = new Color(col.r * 2.40f, col.g * 2.40f, col.b * 2.40f, 1f);
            for (int i = 0; i < rends.Length; i++)
            {
                Renderer r = rends[i];
                if (r == null || r.sharedMaterial == null || !r.sharedMaterial.HasProperty("_EmissionColor")) continue;
                mpb.Clear();
                mpb.SetColor("_EmissionColor", hdr);
                r.SetPropertyBlock(mpb);
            }
        }

        public void ShowTutorialDialogue(int step, int totalSteps, string title, string body, string objective, bool canSkip, System.Action onSkip)
        {
            if (_tutorialPanelObj == null) return;
            if (ScaleSpaceManager.Instance != null && ScaleSpaceManager.Instance.ActiveScaleIndex > 1)
            {
                _tutorialPanelObj.SetActive(false);
                return;
            }
            _tutorialSkipCallback = onSkip;
            if (_tutorialStepTagText != null) _tutorialStepTagText.text = LocalizationManager.Format("tutorial.tag", step, totalSteps);
            if (_tutorialTitleText != null) _tutorialTitleText.text = title;
            if (_tutorialBodyText != null) _tutorialBodyText.text = body;
            if (_tutorialObjectiveText != null) _tutorialObjectiveText.text = objective;
            if (_tutorialSkipBtn != null) _tutorialSkipBtn.interactable = canSkip;
            if (_tutorialCanvasGroup != null) _tutorialCanvasGroup.alpha = 1f;
            _tutorialPanelObj.SetActive(true);
        }

        public void UpdateTutorialObjective(string objective)
        {
            if (_tutorialObjectiveText != null)
                _tutorialObjectiveText.text = objective;
        }

        public void SetTutorialSkipInteractable(bool interactable)
        {
            if (_tutorialSkipBtn != null)
                _tutorialSkipBtn.interactable = interactable;
        }

        public void HideTutorialDialogue()
        {
            if (_tutorialPanelObj != null)
                _tutorialPanelObj.SetActive(false);
            _tutorialSkipCallback = null;
        }

        private void BuildDiscoverySpotlightOverlay(Transform parent)
        {
            _spotlightScreenObj = CreateFullscreenLayer("DiscoverySpotlightScreen", parent);
            var dimImg = _spotlightScreenObj.AddComponent<Image>();
            dimImg.sprite = _solidSprite;
            dimImg.color = new Color(0.01f, 0.03f, 0.05f, 0.14f);

            _spotlightBackdropBtn = _spotlightScreenObj.AddComponent<Button>();
            _spotlightBackdropBtn.transition = Selectable.Transition.None;
            _spotlightBackdropBtn.onClick.AddListener(() => _spotlightContinueCallback?.Invoke());

            var card = CreateSciFiPanel("DiscoverySpotlightCard", _spotlightScreenObj.transform,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 34f), new Vector2(680f, 204f),
                out _spotlightAccentBar, pivot: new Vector2(0.5f, 0f));
            card.GetComponent<Image>().color = new Color(0.02f, 0.06f, 0.09f, 0.94f);
            _spotlightAccentBar.color = PrimordiaPalette.UiAccentCyan;

            var spotTag = BindLoc(CreateText("SpotlightTag", card.transform, "",
                12f, FontStyles.Bold, PrimordiaPalette.AnomalocarisGold,
                new Vector2(24f, -14f), new Vector2(400f, 20f), TextAlignmentOptions.Left),
                () => LocalizationManager.Get("spotlight.tag"));
            ConfigureFitText(spotTag, 10f, 12f);

            _spotlightTitleText = CreateText("SpotlightTitle", card.transform, string.Empty,
                21f, FontStyles.Bold, PrimordiaPalette.UiAccentCyan,
                new Vector2(24f, -36f), new Vector2(632f, 28f), TextAlignmentOptions.Left);
            ConfigureFitText(_spotlightTitleText, 15f, 21f);

            _spotlightWhatItIsText = CreateText("SpotlightWhatItIs", card.transform, string.Empty,
                14.5f, FontStyles.Normal, PrimordiaPalette.UiTextPrimary,
                new Vector2(24f, -68f), new Vector2(632f, 38f), TextAlignmentOptions.TopLeft);
            ConfigureFitText(_spotlightWhatItIsText, 11.5f, 14.5f, wrap: true);

            _spotlightWhatToDoText = CreateText("SpotlightWhatToDo", card.transform, string.Empty,
                14f, FontStyles.Bold, PrimordiaPalette.UiAccentEmerald,
                new Vector2(24f, -108f), new Vector2(632f, 38f), TextAlignmentOptions.TopLeft);
            ConfigureFitText(_spotlightWhatToDoText, 11.5f, 14f, wrap: true);

            _spotlightContinueBtn = CreateSciFiButton("SpotlightContinueBtn", card.transform, LocalizationManager.Get("common.continue"),
                14f, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(330f, 38f),
                out Image contBorder, out _spotlightContinueLabel);
            BindLoc(_spotlightContinueLabel, () => LocalizationManager.Get("common.continue"));
            _spotlightContinueBtn.GetComponent<RectTransform>().pivot = new Vector2(0.5f, 0f);
            contBorder.color = PrimordiaPalette.UiAccentCyan;
            _spotlightContinueBtn.onClick.AddListener(() => _spotlightContinueCallback?.Invoke());

            _spotlightScreenObj.SetActive(false);
        }

        public void ShowDiscoverySpotlightCard(string title, string whatItIs, string whatToDo, Color accent, System.Action onContinue)
        {
            if (_spotlightScreenObj == null) return;
            _spotlightContinueCallback = onContinue;
            if (_spotlightAccentBar != null) _spotlightAccentBar.color = accent;
            if (_spotlightTitleText != null)
            {
                _spotlightTitleText.text = title;
                _spotlightTitleText.color = accent;
            }
            if (_spotlightWhatItIsText != null) _spotlightWhatItIsText.text = whatItIs;
            if (_spotlightWhatToDoText != null) _spotlightWhatToDoText.text = whatToDo;
            SetDiscoverySpotlightContinueInteractable(false);
            _spotlightScreenObj.SetActive(true);
        }

        public void SetDiscoverySpotlightContinueInteractable(bool interactable)
        {
            if (_spotlightContinueBtn != null) _spotlightContinueBtn.interactable = interactable;
            if (_spotlightBackdropBtn != null) _spotlightBackdropBtn.interactable = interactable;
            if (_spotlightContinueLabel != null)
            {
                _spotlightContinueLabel.color = interactable
                    ? PrimordiaPalette.UiTextPrimary
                    : new Color(0.55f, 0.65f, 0.72f, 0.45f);
            }
        }

        public void HideDiscoverySpotlightCard()
        {
            if (_spotlightScreenObj != null)
                _spotlightScreenObj.SetActive(false);
            _spotlightContinueCallback = null;
        }

        private void BuildEvolutionShowcaseOverlay(Transform parent)
        {
            _evolutionScreenObj = CreateFullscreenLayer("EvolutionShowcaseScreen", parent);
            var dimImg = _evolutionScreenObj.AddComponent<Image>();
            dimImg.sprite = _solidSprite;
            dimImg.color = new Color(0.01f, 0.02f, 0.04f, 0.08f);

            _evolutionBackdropBtn = _evolutionScreenObj.AddComponent<Button>();
            _evolutionBackdropBtn.transition = Selectable.Transition.None;
            _evolutionBackdropBtn.onClick.AddListener(() => _evolutionContinueCallback?.Invoke());

            var card = CreateSciFiPanel("EvolutionShowcaseCard", _evolutionScreenObj.transform,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 32f), new Vector2(710f, 184f),
                out _evolutionAccentBar, pivot: new Vector2(0.5f, 0f));
            card.GetComponent<Image>().color = new Color(0.02f, 0.06f, 0.09f, 0.94f);
            _evolutionAccentBar.color = PrimordiaPalette.UiAccentCyan;

            _evolutionHeaderText = CreateText("EvolutionHeader", card.transform, string.Empty,
                13.5f, FontStyles.Bold, PrimordiaPalette.AnomalocarisGold,
                new Vector2(24f, -14f), new Vector2(662f, 22f), TextAlignmentOptions.Left);
            ConfigureFitText(_evolutionHeaderText, 11f, 13.5f);

            _evolutionSpeciesText = CreateText("EvolutionSpecies", card.transform, string.Empty,
                23f, FontStyles.Bold, PrimordiaPalette.UiAccentCyan,
                new Vector2(24f, -38f), new Vector2(662f, 30f), TextAlignmentOptions.Left);
            ConfigureFitText(_evolutionSpeciesText, 16f, 23f);

            _evolutionBenefitText = CreateText("EvolutionBenefit", card.transform, string.Empty,
                14.5f, FontStyles.Normal, PrimordiaPalette.UiTextPrimary,
                new Vector2(24f, -74f), new Vector2(662f, 52f), TextAlignmentOptions.TopLeft);
            ConfigureFitText(_evolutionBenefitText, 11.5f, 14.5f, wrap: true);

            _evolutionContinueBtn = CreateSciFiButton("EvolutionContinueBtn", card.transform, LocalizationManager.Get("common.continue"),
                14f, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(330f, 38f),
                out Image contBorder, out _evolutionContinueLabel);
            BindLoc(_evolutionContinueLabel, () => LocalizationManager.Get("common.continue"));
            _evolutionContinueBtn.GetComponent<RectTransform>().pivot = new Vector2(0.5f, 0f);
            contBorder.color = PrimordiaPalette.UiAccentCyan;
            _evolutionContinueBtn.onClick.AddListener(() => _evolutionContinueCallback?.Invoke());

            _evolutionScreenObj.SetActive(false);
        }

        public void ShowEvolutionShowcaseCard(string header, string speciesName, string benefitSummary, Color accent, bool isApex, System.Action onContinue)
        {
            if (_evolutionScreenObj == null) return;
            _evolutionContinueCallback = onContinue;
            if (_evolutionAccentBar != null) _evolutionAccentBar.color = accent;
            if (_evolutionHeaderText != null)
            {
                _evolutionHeaderText.text = header;
                _evolutionHeaderText.color = isApex ? PrimordiaPalette.PredatorCrimson : PrimordiaPalette.AnomalocarisGold;
            }
            if (_evolutionSpeciesText != null)
            {
                _evolutionSpeciesText.text = speciesName;
                _evolutionSpeciesText.color = accent;
            }
            if (_evolutionBenefitText != null)
                _evolutionBenefitText.text = benefitSummary;

            SetEvolutionShowcaseContinueInteractable(false);
            _evolutionScreenObj.SetActive(true);
        }

        public void SetEvolutionShowcaseContinueInteractable(bool interactable)
        {
            if (_evolutionContinueBtn != null) _evolutionContinueBtn.interactable = interactable;
            if (_evolutionBackdropBtn != null) _evolutionBackdropBtn.interactable = interactable;
            if (_evolutionContinueLabel != null)
            {
                _evolutionContinueLabel.color = interactable
                    ? PrimordiaPalette.UiTextPrimary
                    : new Color(0.55f, 0.65f, 0.72f, 0.45f);
            }
        }

        public void HideEvolutionShowcaseCard()
        {
            if (_evolutionScreenObj != null)
                _evolutionScreenObj.SetActive(false);
            _evolutionContinueCallback = null;
            ReleaseEvolutionTimelineShowcaseHold();
        }

        // ------------------------------------------------------------------ Barra Visual de Linea Temporal Evolutiva (EvolutionTimelineUI)

        public static int GetEvolutionYearMillions(int scaleIndex, int stageIndex)
        {
            int s = Mathf.Clamp(scaleIndex - 1, 0, EvolutionaryYearTableM.Length - 1);
            int[] row = EvolutionaryYearTableM[s];
            int st = Mathf.Clamp(stageIndex, 0, row.Length - 1);
            return row[st];
        }

        private static string FormatTimelineYear(int millions, bool compactHud)
        {
            if (millions <= 0)
                return LocalizationManager.Get(compactHud ? "timeline.hud_zero" : "timeline.year_zero");
            string num = millions.ToString("#,0", CultureInfo.InvariantCulture);
            return LocalizationManager.Format(compactHud ? "timeline.hud_m" : "timeline.year_m", num);
        }

        private void BuildEvolutionTimelineOverlay(Transform parent)
        {
            var barGo = new GameObject("EvolutionTimelineBar");
            barGo.transform.SetParent(parent, false);
            _timelineBarRt = barGo.AddComponent<RectTransform>();
            _timelineBarRt.anchorMin = new Vector2(0.5f, 1f);
            _timelineBarRt.anchorMax = new Vector2(0.5f, 1f);
            _timelineBarRt.pivot = new Vector2(0.5f, 1f);
            _timelineBarRt.anchoredPosition = new Vector2(0f, -26f);
            _timelineBarRt.sizeDelta = new Vector2(620f, 94f);
            _timelineBarObj = barGo;

            _timelineCanvasGroup = barGo.AddComponent<CanvasGroup>();
            _timelineCanvasGroup.alpha = 0f;
            _timelineCanvasGroup.interactable = false;
            _timelineCanvasGroup.blocksRaycasts = false;

            var bg = barGo.AddComponent<Image>();
            bg.sprite = _glassPanelSprite;
            bg.type = Image.Type.Sliced;
            bg.color = new Color(0.025f, 0.068f, 0.095f, 0.88f);
            bg.raycastTarget = false;

            _timelineTopFilament = CreateRectImage("TimelineTopFilament", barGo.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -2f), new Vector2(560f, 3f),
                new Color(0.22f, 0.90f, 0.85f, 0.72f), _accentHorizSprite);
            _timelineTopFilament.rectTransform.pivot = new Vector2(0.5f, 1f);
            _timelineTopFilament.raycastTarget = false;

            _timelineTagText = CreateText("TimelineTag", barGo.transform, string.Empty,
                11.5f, FontStyles.Bold, PrimordiaPalette.UiTextSecondary,
                new Vector2(20f, -11f), new Vector2(210f, 22f), TextAlignmentOptions.Left,
                new Vector2(0f, 1f), new Vector2(0f, 1f));
            _timelineTagText.rectTransform.pivot = new Vector2(0f, 1f);
            ConfigureFitText(_timelineTagText, 9f, 11.5f);
            _timelineTagText.raycastTarget = false;

            _timelineCounterText = CreateText("TimelineCounter", barGo.transform, string.Empty,
                19f, FontStyles.Bold, PrimordiaPalette.UiTextPrimary,
                new Vector2(0f, -8f), new Vector2(250f, 28f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f));
            _timelineCounterText.rectTransform.pivot = new Vector2(0.5f, 1f);
            ConfigureFitText(_timelineCounterText, 13.5f, 19f);
            _timelineCounterText.raycastTarget = false;

            _timelineDeltaText = CreateText("TimelineDelta", barGo.transform, string.Empty,
                12.5f, FontStyles.Bold, PrimordiaPalette.AnomalocarisGold,
                new Vector2(-20f, -11f), new Vector2(150f, 22f), TextAlignmentOptions.Right,
                new Vector2(1f, 1f), new Vector2(1f, 1f));
            _timelineDeltaText.rectTransform.pivot = new Vector2(1f, 1f);
            ConfigureFitText(_timelineDeltaText, 9.5f, 12.5f);
            _timelineDeltaText.raycastTarget = false;

            // Pista graduada horizontal con mascara y marcador central bioluminiscente
            var trackGo = new GameObject("TimelineRulerTrack");
            trackGo.transform.SetParent(barGo.transform, false);
            _timelineTrackRt = trackGo.AddComponent<RectTransform>();
            _timelineTrackRt.anchorMin = new Vector2(0.5f, 0f);
            _timelineTrackRt.anchorMax = new Vector2(0.5f, 0f);
            _timelineTrackRt.pivot = new Vector2(0.5f, 0f);
            _timelineTrackRt.anchoredPosition = new Vector2(0f, 12f);
            _timelineTrackRt.sizeDelta = new Vector2(564f, 34f);
            trackGo.AddComponent<RectMask2D>();

            var baseLine = CreateRectImage("BaseLine", _timelineTrackRt,
                new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(0f, 2f),
                new Color(0.32f, 0.65f, 0.75f, 0.30f), _solidSprite);
            baseLine.raycastTarget = false;

            _timelineTicks.Clear();
            const int tickCount = 29;
            for (int i = 0; i < tickCount; i++)
            {
                bool major = (i % 4) == 0;
                var tickImg = CreateRectImage($"Tick_{i}", _timelineTrackRt,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero,
                    new Vector2(major ? 2.5f : 1.5f, major ? 18f : 10f),
                    major ? new Color(0.58f, 0.92f, 0.95f, 0.62f) : new Color(0.38f, 0.72f, 0.80f, 0.32f),
                    _solidSprite);
                tickImg.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                tickImg.raycastTarget = false;
                _timelineTicks.Add(tickImg.rectTransform);
            }

            _timelineCenterGlow = CreateRectImage("CenterMarkerGlow", _timelineTrackRt,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(22f, 34f),
                new Color(0.25f, 0.95f, 0.85f, 0.55f), _softOrbSprite);
            _timelineCenterGlow.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            _timelineCenterGlow.raycastTarget = false;

            var centerNeedle = CreateRectImage("CenterNeedle", _timelineTrackRt,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(3f, 28f),
                PrimordiaPalette.Hex("#E8FFFF", 0.95f), _solidSprite);
            centerNeedle.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            centerNeedle.raycastTarget = false;

            _timelineBarObj.SetActive(false);
        }

        public void SyncTimelineToState(int scaleIndex, int stageIndex)
        {
            int y = GetEvolutionYearMillions(scaleIndex, stageIndex);
            _currentTimelineYearM = y;
            _timelineFromYearM = y;
            _timelineToYearM = y;
            _timelineDisplayedYearM = y;
            _timelineAnimating = false;
            _timelineHoldUntilHidden = false;
            if (_timelineHudEpochText != null)
                _timelineHudEpochText.text = FormatTimelineYear(y, compactHud: true);
        }

        public void TriggerTimelineOriginStamp()
        {
            if (_timelineBarObj == null) return;
            _currentTimelineYearM = 0;
            _timelineFromYearM = 0f;
            _timelineToYearM = 0f;
            _timelineDisplayedYearM = 0f;
            _timelineAnimating = false;
            _timelineHoldUntilHidden = false;
            _timelineHoldTimer = 3.0f;
            _timelineFadeTimer = TimelineFadeDuration;
            _timelineAccent = PrimordiaPalette.S1BioCyan;

            if (_timelineHudEpochText != null)
                _timelineHudEpochText.text = FormatTimelineYear(0, compactHud: true);
            if (_timelineTagText != null)
                _timelineTagText.text = LocalizationManager.Get("timeline.origin_badge");
            if (_timelineCounterText != null)
                _timelineCounterText.text = FormatTimelineYear(0, compactHud: false);
            if (_timelineDeltaText != null)
                _timelineDeltaText.text = string.Empty;

            ApplyTimelineVisualProgress(0f, _timelineAccent);
            PositionTimelineBar();
            _timelineBarObj.SetActive(true);
            if (_timelineCanvasGroup != null) _timelineCanvasGroup.alpha = 1f;
        }

        public void PlayEvolutionTimelineTransition(int fromScale, int fromStage, int toScale, int toStage, Color accent, bool holdUntilHidden)
        {
            if (_timelineBarObj == null) return;
            int fromY = _currentTimelineYearM > 0 || (fromScale == 1 && fromStage == 0)
                ? _currentTimelineYearM
                : GetEvolutionYearMillions(fromScale, fromStage);
            int toY = GetEvolutionYearMillions(toScale, toStage);
            if (toY < fromY)
                fromY = GetEvolutionYearMillions(fromScale, fromStage);

            _currentTimelineYearM = toY;
            _timelineFromYearM = fromY;
            _timelineToYearM = toY;
            _timelineDisplayedYearM = fromY;
            _timelineAnimElapsed = 0f;
            _timelineAnimating = true;
            _timelineHoldUntilHidden = holdUntilHidden;
            _timelineHoldTimer = holdUntilHidden ? 0f : 1.65f;
            _timelineFadeTimer = TimelineFadeDuration;
            _timelineAccent = accent;

            if (_scaleHeaderText != null)
            {
                _scaleHeaderText.text = LocalizationManager.Get(
                    toScale >= 3 ? "hud.era3_name" : (toScale >= 2 ? "hud.era2_name" : "hud.era1_name"));
            }
            if (_timelineHudEpochText != null)
                _timelineHudEpochText.text = FormatTimelineYear(toY, compactHud: true);
            if (_timelineTagText != null)
                _timelineTagText.text = LocalizationManager.Get("timeline.era_jump_tag");

            int delta = Mathf.Max(0, toY - fromY);
            if (_timelineDeltaText != null)
            {
                _timelineDeltaText.text = delta > 0
                    ? LocalizationManager.Format("timeline.delta_m", delta.ToString("#,0", CultureInfo.InvariantCulture))
                    : string.Empty;
            }
            if (_timelineCounterText != null)
                _timelineCounterText.text = FormatTimelineYear(fromY, compactHud: false);

            ApplyTimelineVisualProgress(0f, accent);
            PositionTimelineBar();
            _timelineBarObj.SetActive(true);
            if (_timelineCanvasGroup != null) _timelineCanvasGroup.alpha = 1f;
        }

        private void ReleaseEvolutionTimelineShowcaseHold()
        {
            if (!_timelineHoldUntilHidden) return;
            _timelineHoldUntilHidden = false;
            _timelineHoldTimer = Mathf.Max(_timelineHoldTimer, 0.25f);
        }

        private void OnScaleTransitionStarted(int fromScale, int toScale)
        {
            _pendingTransitionScale = toScale;
            RefreshAllData();
            int targetStage = EconomyManager.Instance != null ? EconomyManager.Instance.CurrentTaxonomicStage : 0;
            Color accent = toScale >= 3
                ? PrimordiaPalette.Hex("#84CC16")
                : (toScale == 2 ? PrimordiaPalette.S2AlgaeBio : PrimordiaPalette.S1BioCyan);
            PlayEvolutionTimelineTransition(fromScale, 3, toScale, targetStage, accent, holdUntilHidden: false);
        }

        private void PositionTimelineBar()
        {
            if (_timelineBarRt == null) return;
            bool inShowcase = PrimordiaGameController.Instance != null && PrimordiaGameController.Instance.Mode == PrimordiaMode.EvolutionShowcase;
            bool tutShowing = _tutorialPanelObj != null && _tutorialPanelObj.activeSelf;
            float y = inShowcase ? -26f : (tutShowing ? -168f : -86f);
            _timelineBarRt.anchoredPosition = new Vector2(0f, y);
        }

        private void ApplyTimelineVisualProgress(float scrollCycles, Color accent)
        {
            if (_timelineTopFilament != null)
                _timelineTopFilament.color = new Color(accent.r, accent.g, accent.b, 0.78f);
            if (_timelineCenterGlow != null)
                _timelineCenterGlow.color = new Color(accent.r, accent.g, accent.b, 0.62f);
            if (_timelineCounterText != null)
                _timelineCounterText.color = Color.Lerp(PrimordiaPalette.UiTextPrimary, accent, 0.28f);
            if (_timelineDeltaText != null)
                _timelineDeltaText.color = Color.Lerp(PrimordiaPalette.AnomalocarisGold, accent, 0.25f);

            int count = _timelineTicks.Count;
            if (count == 0) return;
            int half = count / 2;
            float span = count * TimelineTickSpacing;
            float pxShift = (scrollCycles * 180f) % TimelineTickSpacing;
            for (int i = 0; i < count; i++)
            {
                float rawX = (i - half) * TimelineTickSpacing - pxShift;
                if (rawX < -span * 0.5f) rawX += span;
                if (rawX > span * 0.5f) rawX -= span;
                _timelineTicks[i].anchoredPosition = new Vector2(rawX, 0f);
            }
        }

        private void UpdateEvolutionTimelineUI()
        {
            if (_timelineBarObj == null || !_timelineBarObj.activeSelf)
                return;

            float dt = Time.unscaledDeltaTime;
            PositionTimelineBar();

            if (_timelineAnimating)
            {
                _timelineAnimElapsed += dt;
                float u = Mathf.Clamp01(_timelineAnimElapsed / TimelineAnimDuration);
                float eased = 1f - Mathf.Pow(1f - u, 3f);
                _timelineDisplayedYearM = Mathf.Lerp(_timelineFromYearM, _timelineToYearM, eased);
                int shownInt = Mathf.RoundToInt(_timelineDisplayedYearM);
                if (_timelineCounterText != null)
                    _timelineCounterText.text = FormatTimelineYear(shownInt, compactHud: false);

                float scrollOffset = (_timelineDisplayedYearM - _timelineFromYearM) * 0.0042f;
                ApplyTimelineVisualProgress(scrollOffset, _timelineAccent);

                if (u >= 1f)
                {
                    _timelineAnimating = false;
                    _timelineDisplayedYearM = _timelineToYearM;
                    if (_timelineCounterText != null)
                        _timelineCounterText.text = FormatTimelineYear(Mathf.RoundToInt(_timelineToYearM), compactHud: false);
                }
                return;
            }

            if (_timelineHoldUntilHidden)
                return;

            if (_timelineHoldTimer > 0f)
            {
                _timelineHoldTimer = Mathf.Max(0f, _timelineHoldTimer - dt);
                return;
            }

            if (_timelineFadeTimer > 0f)
            {
                _timelineFadeTimer = Mathf.Max(0f, _timelineFadeTimer - dt);
                float a = Mathf.Clamp01(_timelineFadeTimer / TimelineFadeDuration);
                if (_timelineCanvasGroup != null) _timelineCanvasGroup.alpha = a;
                if (_timelineFadeTimer <= 0f)
                    _timelineBarObj.SetActive(false);
            }
            else
            {
                _timelineBarObj.SetActive(false);
            }
        }

        private static void SetLayerRecursive(GameObject go, int layer)
        {
            go.layer = layer;
            Transform t = go.transform;
            for (int i = 0; i < t.childCount; i++)
                SetLayerRecursive(t.GetChild(i).gameObject, layer);
        }
    }
}
