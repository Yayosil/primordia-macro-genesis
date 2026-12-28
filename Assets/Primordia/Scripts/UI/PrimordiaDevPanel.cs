#pragma warning disable UAC0009
#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections.Generic;
using Primordia.Core;
using Primordia.Economy;
using Primordia.Gameplay;
using Primordia.Player;
using Primordia.Scales;
using Primordia.Visuals;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Primordia.UI
{
    /// <summary>
    /// Panel lateral de desarrollador desplegable con [F12] (excluido de builds Release).
    /// Permite probar en tiempo real formas, vias de ADN, Vuelo Secreto, camara de inspeccion,
    /// progresion, teletransporte de Era III y climax de Era IV.
    /// </summary>
    public sealed class PrimordiaDevPanel : MonoBehaviour
    {
        public static PrimordiaDevPanel Instance { get; private set; }
        public bool IsPanelOpen => _panelRoot != null && _panelRoot.activeSelf;

        private Canvas _canvas;
        private GameObject _panelRoot;
        private TextMeshProUGUI _statusText;
        private TextMeshProUGUI _formsSectionHeader;
        private RectTransform _contentRt;
        private GameObject _apexFormBtnGo;
        private int _lastRefreshedScale = -1;
        private EvolutionBranch _lastSelectedBranch = EvolutionBranch.Symbiotic;
        private PrimordiaGameController _hookedController;
        private readonly Dictionary<string, Button> _buttons = new Dictionary<string, Button>();
        private readonly Dictionary<string, TextMeshProUGUI> _buttonLabels = new Dictionary<string, TextMeshProUGUI>();
        private float _refreshTimer;
        private float _smoothedFps = 60f;

        private static readonly int[] StageTargetLevels = { 1, 6, 12, 17 };
        private static readonly string[] Era3ScaleTags = { "1.00×", "1.10×", "1.22×", "1.35×" };

        private static readonly Color ColBg = new Color(0.03f, 0.05f, 0.07f, 0.90f);
        private static readonly Color ColHeader = new Color(0.06f, 0.14f, 0.16f, 0.95f);
        private static readonly Color ColSection = new Color(0.32f, 0.88f, 0.80f, 1f);
        private static readonly Color ColBtnIdle = new Color(0.09f, 0.13f, 0.17f, 0.95f);
        private static readonly Color ColBtnOn = new Color(0.11f, 0.36f, 0.25f, 0.98f);
        private static readonly Color ColBtnEraOn = new Color(0.12f, 0.42f, 0.44f, 0.98f);
        private static readonly Color ColBtnSeismicOn = new Color(0.50f, 0.20f, 0.20f, 0.98f);
        private static readonly Color ColBtnApexOn = new Color(0.46f, 0.36f, 0.12f, 0.98f);
        private static readonly Color ColBtnDanger = new Color(0.28f, 0.16f, 0.09f, 0.96f);

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            SceneManager.sceneLoaded += OnSceneLoaded;
            BuildUI();
            if (_panelRoot != null) _panelRoot.SetActive(false);
        }

        private void Start()
        {
            BindGameController(PrimordiaGameController.Instance);
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (_hookedController != null)
                _hookedController.DevModeChanged -= OnDevModeChanged;
            if (Instance == this) Instance = null;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            BindGameController(PrimordiaGameController.Instance);
        }

        public void BindGameController(PrimordiaGameController ctrl)
        {
            if (_hookedController != null && _hookedController != ctrl)
                _hookedController.DevModeChanged -= OnDevModeChanged;
            _hookedController = ctrl;
            if (_hookedController != null)
            {
                _hookedController.DevModeChanged -= OnDevModeChanged;
                _hookedController.DevModeChanged += OnDevModeChanged;
                OnDevModeChanged(_hookedController.DevModeEnabled);
            }
        }

        private void OnDevModeChanged(bool open)
        {
            if (_panelRoot != null)
                _panelRoot.SetActive(open);
            if (open)
                RefreshStatusAndToggles();
        }

        private void Update()
        {
            if (PrimordiaGameController.Instance != null && _hookedController != PrimordiaGameController.Instance)
                BindGameController(PrimordiaGameController.Instance);

            float dt = Time.unscaledDeltaTime;
            if (dt > 0.0001f)
                _smoothedFps = Mathf.Lerp(_smoothedFps, 1f / dt, 0.12f);

            if (!IsPanelOpen) return;
            _refreshTimer -= dt;
            if (_refreshTimer <= 0f)
            {
                _refreshTimer = 0.20f;
                RefreshStatusAndToggles();
            }
        }

        private void BuildUI()
        {
            var canvasGo = new GameObject("DevPanelCanvas");
            canvasGo.transform.SetParent(transform, false);
            _canvas = canvasGo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 500;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            _panelRoot = new GameObject("DevPanelRoot");
            _panelRoot.transform.SetParent(canvasGo.transform, false);
            var rootRt = _panelRoot.AddComponent<RectTransform>();
            rootRt.anchorMin = new Vector2(0f, 0f);
            rootRt.anchorMax = new Vector2(0f, 1f);
            rootRt.pivot = new Vector2(0f, 0.5f);
            rootRt.anchoredPosition = new Vector2(12f, 0f);
            rootRt.sizeDelta = new Vector2(292f, -24f);
            var rootImg = _panelRoot.AddComponent<Image>();
            rootImg.color = ColBg;
            rootImg.raycastTarget = true;

            var outline = _panelRoot.AddComponent<Outline>();
            outline.effectColor = new Color(0.22f, 0.85f, 0.78f, 0.42f);
            outline.effectDistance = new Vector2(1.5f, -1.5f);

            // Cabecera fija
            var headerGo = new GameObject("Header");
            headerGo.transform.SetParent(_panelRoot.transform, false);
            var hRt = headerGo.AddComponent<RectTransform>();
            hRt.anchorMin = new Vector2(0f, 1f);
            hRt.anchorMax = new Vector2(1f, 1f);
            hRt.pivot = new Vector2(0.5f, 1f);
            hRt.anchoredPosition = Vector2.zero;
            hRt.sizeDelta = new Vector2(0f, 78f);
            headerGo.AddComponent<Image>().color = ColHeader;

            var title = CreateLabel(headerGo.transform, "Title", "DEV PANEL [F12]", 16, FontStyles.Bold, new Color(0.95f, 0.86f, 0.46f, 1f), TextAlignmentOptions.Left);
            var tRt = title.rectTransform;
            tRt.anchorMin = new Vector2(0f, 1f); tRt.anchorMax = new Vector2(1f, 1f);
            tRt.pivot = new Vector2(0.5f, 1f);
            tRt.anchoredPosition = new Vector2(0f, -8f);
            tRt.sizeDelta = new Vector2(-20f, 22f);

            _statusText = CreateLabel(headerGo.transform, "Status", "Forma: - | Via: -\nVuelo: - | FPS: -", 12, FontStyles.Normal, new Color(0.84f, 0.94f, 0.96f, 1f), TextAlignmentOptions.Left);
            var sRt = _statusText.rectTransform;
            sRt.anchorMin = new Vector2(0f, 0f); sRt.anchorMax = new Vector2(1f, 0f);
            sRt.pivot = new Vector2(0.5f, 0f);
            sRt.anchoredPosition = new Vector2(0f, 8f);
            sRt.sizeDelta = new Vector2(-20f, 40f);

            // ScrollRect
            var scrollGo = new GameObject("Scroll");
            scrollGo.transform.SetParent(_panelRoot.transform, false);
            var scRt = scrollGo.AddComponent<RectTransform>();
            scRt.anchorMin = new Vector2(0f, 0f);
            scRt.anchorMax = new Vector2(1f, 1f);
            scRt.offsetMin = new Vector2(6f, 8f);
            scRt.offsetMax = new Vector2(-6f, -84f);
            var scroll = scrollGo.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.scrollSensitivity = 28f;
            var vpImg = scrollGo.AddComponent<Image>();
            vpImg.color = new Color(0f, 0f, 0f, 0.01f);
            scrollGo.AddComponent<Mask>().showMaskGraphic = false;

            var contentGo = new GameObject("Content");
            contentGo.transform.SetParent(scrollGo.transform, false);
            var cRt = contentGo.AddComponent<RectTransform>();
            _contentRt = cRt;
            cRt.anchorMin = new Vector2(0f, 1f);
            cRt.anchorMax = new Vector2(1f, 1f);
            cRt.pivot = new Vector2(0.5f, 1f);
            cRt.anchoredPosition = Vector2.zero;
            cRt.sizeDelta = new Vector2(0f, 0f);
            var vlg = contentGo.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(4, 4, 3, 10);
            vlg.spacing = 3f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            contentGo.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scroll.viewport = scRt;
            scroll.content = cRt;

            // SECCION 0: ERA
            AddSectionHeader(contentGo.transform, "[ERA]");
            AddHorizontalButtonRow(contentGo.transform, "RowEra", 28f,
                ("era_1", "Era I", () => SelectEra(1)),
                ("era_2", "Era II", () => SelectEra(2)),
                ("era_3", "Era III", () => SelectEra(3)));

            // SECCION 1: FORMAS POR ERA
            _formsSectionHeader = AddSectionHeader(contentGo.transform, "[FORMAS · ERA I]");
            for (int f = 0; f < 4; f++)
            {
                int stageIdx = f;
                AddButton(contentGo.transform, $"form_{stageIdx}", $"F{stageIdx + 1} (Nvl {StageTargetLevels[stageIdx]})", ColBtnIdle, () => SelectForm(stageIdx));
            }
            _apexFormBtnGo = AddButton(contentGo.transform, "form_apex", "Ápice · Alado (1.38× + Vuelo)", ColBtnIdle, SelectApexFormEra3);

            // SECCION 2: VIAS Y VUELO
            AddSectionHeader(contentGo.transform, "[VÍAS Y VUELO]");
            AddButton(contentGo.transform, "branch_sym", "Vía: Simbiótica", ColBtnIdle, () =>
            {
                _lastSelectedBranch = EvolutionBranch.Symbiotic;
                EconomyManager.Instance?.SetDevDominantBranch(EvolutionBranch.Symbiotic, 0);
                var p = PlayerOrganismController.Instance;
                if (p != null)
                {
                    p.SetDevApexVisualOverride(false);
                    int st = EconomyManager.Instance != null ? EconomyManager.Instance.CurrentTaxonomicStage : 0;
                    p.ForceRefreshDevFormVisuals(st, snapGroundAndScale: false);
                }
                RefreshStatusAndToggles();
            });
            AddButton(contentGo.transform, "branch_sei", "Vía: Depredadora", ColBtnIdle, () =>
            {
                _lastSelectedBranch = EvolutionBranch.Seismic;
                EconomyManager.Instance?.SetDevDominantBranch(EvolutionBranch.Seismic, 0);
                var p = PlayerOrganismController.Instance;
                if (p != null)
                {
                    p.SetDevApexVisualOverride(false);
                    int st = EconomyManager.Instance != null ? EconomyManager.Instance.CurrentTaxonomicStage : 0;
                    p.ForceRefreshDevFormVisuals(st, snapGroundAndScale: false);
                }
                RefreshStatusAndToggles();
            });
            AddButton(contentGo.transform, "branch_bio", "Vía: Biomecánica", ColBtnIdle, () =>
            {
                _lastSelectedBranch = EvolutionBranch.TechRadioactive;
                EconomyManager.Instance?.SetDevDominantBranch(EvolutionBranch.TechRadioactive, 6);
                var p = PlayerOrganismController.Instance;
                if (p != null)
                {
                    p.SetDevApexVisualOverride(false);
                    int st = EconomyManager.Instance != null ? EconomyManager.Instance.CurrentTaxonomicStage : 0;
                    p.ForceRefreshDevFormVisuals(st, snapGroundAndScale: false);
                }
                RefreshStatusAndToggles();
            });
            AddButton(contentGo.transform, "toggle_flight", "Vuelo Secreto [OFF]", ColBtnIdle, () =>
            {
                var eco = EconomyManager.Instance;
                if (eco != null) eco.SetDevSecretFlightEnabled(!eco.SecretFlightUnlocked);
                PlayerOrganismController.Instance?.SetDevApexVisualOverride(null);
                RefreshStatusAndToggles();
            });
            AddButton(contentGo.transform, "toggle_inf_impulse", "Impulso Alar Infinito [OFF]", ColBtnIdle, () =>
            {
                var p = PlayerOrganismController.Instance;
                if (p != null) p.DevInfiniteWingImpulse = !p.DevInfiniteWingImpulse;
                RefreshStatusAndToggles();
            });
            AddButton(contentGo.transform, "toggle_inspect", "Zoom Inspección [OFF]", ColBtnIdle, () =>
            {
                var rig = OrbitalCameraRig.Instance;
                if (rig != null) rig.SetInspectionZoom(!rig.IsInspectionZoomActive);
                RefreshStatusAndToggles();
            });

            // SECCION 2: PROGRESION Y COMBATE
            AddSectionHeader(contentGo.transform, "[PROGRESIÓN Y COMBATE]");
            AddButton(contentGo.transform, "add_levels", "+5 Niveles", ColBtnIdle, () =>
            {
                EconomyManager.Instance?.GrantDebugLevelUp(5, openCardModal: false, autoDistributePassives: false);
                RefreshStatusAndToggles();
            });
            AddButton(contentGo.transform, "add_upgrades", "+3 Mejoras [TAB]", ColBtnIdle, () =>
            {
                EconomyManager.Instance?.AddDevPendingSkillPoints(3);
                RefreshStatusAndToggles();
            });
            AddButton(contentGo.transform, "open_dna", "Abrir Bifurcación ADN", ColBtnIdle, () =>
            {
                PrimordiaGameController.Instance?.ForceOpenKeystoneChoiceDev();
            });
            AddButton(contentGo.transform, "add_rad", "+5 Asimilación Rad.", ColBtnIdle, () =>
            {
                EconomyManager.Instance?.AddTechAssimilation(5);
                PlayerOrganismController.Instance?.ForceRefreshAssimilationVisuals();
                RefreshStatusAndToggles();
            });
            AddButton(contentGo.transform, "add_microplastics_tp", "+5 Microplásticos / TP Zona Tóxica", ColBtnIdle, () =>
            {
                if (TutorialDirector.Instance != null && TutorialDirector.Instance.IsTutorialActive)
                    TutorialDirector.Instance.ForceSkipTutorialForQA();
                var gc = PrimordiaGameController.Instance;
                if (gc != null && gc.Mode == PrimordiaMode.Title)
                    gc.BeginGenesis();
                if (ScaleSpaceManager.Instance != null && ScaleSpaceManager.Instance.ActiveScaleIndex >= 3)
                    ScaleSpaceManager.Instance.InitializeScaleState(1);
                Time.timeScale = 1f;
                EconomyManager.Instance?.AddDevMicroplastics(5);
                var p = PlayerOrganismController.Instance;
                if (p != null)
                {
                    if (ResourceNodeManager.Instance != null && ResourceNodeManager.Instance.TryGetNearestMicroplastic(p.transform.position, out Vector3 mpPos))
                    {
                        Vector3 dir = new Vector3(mpPos.x, 0f, mpPos.z).normalized;
                        Vector3 dest = mpPos - dir * 2.4f;
                        dest.y = p.transform.position.y;
                        p.transform.position = dest;
                    }
                    else if (ScaleSpaceManager.Instance != null && ScaleSpaceManager.Instance.ActiveRig != null && ScaleSpaceManager.Instance.ActiveRig.Config != null)
                    {
                        var cfg = ScaleSpaceManager.Instance.ActiveRig.Config;
                        float r = cfg.zone2Radius + 2.2f;
                        p.transform.position = new Vector3(r, cfg.playPlaneHeight, 0f);
                    }
                }
                RefreshStatusAndToggles();
            });
            AddButton(contentGo.transform, "heal_full", "Curar HP 100%", ColBtnIdle, () =>
            {
                PlayerOrganismController.Instance?.HealToFullDev();
                RefreshStatusAndToggles();
            });
            AddButton(contentGo.transform, "toggle_god", "Inmortalidad [OFF]", ColBtnIdle, () =>
            {
                var p = PlayerOrganismController.Instance;
                if (p != null) p.DevGodMode = !p.DevGodMode;
                RefreshStatusAndToggles();
            });

            // SECCION 3: MUNDO ERA III Y CLIMAX
            AddSectionHeader(contentGo.transform, "[MUNDO ERA III Y CLÍMAX]");
            AddButton(contentGo.transform, "tp_battery", "TP: Batería Colosal", ColBtnIdle, () => TeleportToRuinSlot(0));
            AddButton(contentGo.transform, "tp_solar", "TP: Panel Solar", ColBtnIdle, () => TeleportToRuinSlot(1));
            AddButton(contentGo.transform, "tp_pipe", "TP: Tuberías", ColBtnIdle, () => TeleportToRuinSlot(2));
            AddButton(contentGo.transform, "tp_mother", "TP: Nodo Madre", ColBtnIdle, TeleportToMotherNode);
            AddButton(contentGo.transform, "purify_all", "Purificar 7/7 Nodos", ColBtnIdle, () =>
            {
                EnsureEra3AndPlaying();
                var rig = Scale3MycorrhizalRig.Instance;
                if (rig != null)
                {
                    for (int i = 0; i < rig.TotalMotherNodes; i++)
                        rig.AwakenMotherNode(i);
                }
                RefreshStatusAndToggles();
            });
            AddButton(contentGo.transform, "summon_colossus", "Ir / Invocar Coloso", ColBtnDanger, SummonOrTeleportToColossus);
            AddButton(contentGo.transform, "trigger_climax", "Disparar Clímax Era IV", ColBtnDanger, () =>
            {
                EnsureEra3AndPlaying();
                var rig = Scale3MycorrhizalRig.Instance;
                if (rig != null)
                    for (int i = 0; i < rig.TotalMotherNodes; i++)
                        rig.AwakenMotherNode(i);
                PrimordiaGameController.Instance?.BeginEra3Climax(force: true);
            });
        }

        public bool InvokeButtonForQA(string key)
        {
            if (!_buttons.TryGetValue(key, out Button btn) || btn == null) return false;
            btn.onClick.Invoke();
            return true;
        }

        private void SelectEra(int scaleIndex)
        {
            PrimordiaGameController.Instance?.JumpToEraDev(scaleIndex, _lastSelectedBranch);
            RefreshStatusAndToggles();
        }

        private void SelectForm(int stageIndex)
        {
            int clamped = Mathf.Clamp(stageIndex, 0, 3);
            var gc = PrimordiaGameController.Instance;
            int activeScale = ScaleSpaceManager.Instance != null ? ScaleSpaceManager.Instance.ActiveScaleIndex : 1;
            if (gc != null && gc.Mode == PrimordiaMode.Title)
                gc.JumpToEraDev(activeScale, _lastSelectedBranch);

            EvolutionShowcaseController.Instance?.ResetForNewRun();
            Time.timeScale = 1f;

            int lvl = StageTargetLevels[clamped];
            var eco = EconomyManager.Instance;
            eco?.SetDevEraStageAndLevel(clamped, lvl);

            int curScale = eco != null ? eco.CurrentScaleIndex : activeScale;
            var p = PlayerOrganismController.Instance;
            if (p != null)
            {
                if (curScale >= 3)
                    p.SetDevApexVisualOverride(false);
                p.ForceRefreshDevFormVisuals(clamped, snapGroundAndScale: true);
            }

            PrimordiaHUD.Instance?.SyncTimelineToState(curScale, clamped);
            RefreshStatusAndToggles();
        }

        private void SelectApexFormEra3()
        {
            EnsureEra3AndPlaying();
            var eco = EconomyManager.Instance;
            var p = PlayerOrganismController.Instance;
            if (eco != null)
            {
                if (!eco.SecretFlightUnlocked)
                    eco.UnlockApexFlightFromEra3Climax(forceDev: true);
                eco.SetDevEraStageAndLevel(3, 17);
            }
            if (p != null)
            {
                p.SetDevApexVisualOverride(true);
                p.ForceRefreshDevFormVisuals(3, snapGroundAndScale: true);
            }
            PrimordiaHUD.Instance?.SyncTimelineToState(3, 3);
            RefreshStatusAndToggles();
        }

        private void EnsureEra3AndPlaying()
        {
            PrimordiaGameController.Instance?.JumpToEraDev(3, _lastSelectedBranch);
        }

        private void TeleportToRuinSlot(int slot)
        {
            EnsureEra3AndPlaying();
            var cm = Scale3ChunkManager.Instance;
            var p = PlayerOrganismController.Instance;
            if (cm == null || p == null) return;
            Vector3 rp = cm.GetRuinWorldPosition(slot);
            float baseY = Scale3MycorrhizalRig.Instance != null && Scale3MycorrhizalRig.Instance.Config != null
                ? Scale3MycorrhizalRig.Instance.Config.playPlaneHeight : 0.70f;
            float offset = slot == 0 ? 11.5f : (slot == 1 ? 12.5f : 13.5f);
            float tx = rp.x + offset;
            float tz = rp.z - offset;
            Vector3 dest = new Vector3(tx, baseY + TerrainRelief.SampleHeight(tx, tz), tz);
            p.transform.position = dest;
            cm.UpdateForPlayerPosition(dest, forceRefresh: false);
            Scale3MycorrhizalRig.Instance?.SyncSlidingTerrainToPlayer(dest);
        }

        private void TeleportToMotherNode()
        {
            EnsureEra3AndPlaying();
            var cm = Scale3ChunkManager.Instance;
            var p = PlayerOrganismController.Instance;
            if (cm == null || p == null) return;
            Vector3 target = cm.TryGetNearestUnpurifiedMotherNode(p.transform.position, out Vector3 nPos, out _)
                ? nPos : cm.GetSanctuaryWorldPosition(0);
            float baseY = Scale3MycorrhizalRig.Instance != null && Scale3MycorrhizalRig.Instance.Config != null
                ? Scale3MycorrhizalRig.Instance.Config.playPlaneHeight : 0.70f;
            float tx = target.x + 8.5f;
            float tz = target.z - 8.5f;
            Vector3 dest = new Vector3(tx, baseY + TerrainRelief.SampleHeight(tx, tz), tz);
            p.transform.position = dest;
            cm.UpdateForPlayerPosition(dest, forceRefresh: false);
            Scale3MycorrhizalRig.Instance?.SyncSlidingTerrainToPlayer(dest);
        }

        private void SummonOrTeleportToColossus()
        {
            EnsureEra3AndPlaying();
            var pm = PredatorManager.Instance;
            var p = PlayerOrganismController.Instance;
            if (pm == null || p == null) return;
            Transform bossTf = pm.GetFirstActiveLeviathanTransformDebug();
            if (bossTf == null)
            {
                pm.SpawnLeviathanDebug();
                bossTf = pm.GetFirstActiveLeviathanTransformDebug();
            }
            if (bossTf != null)
            {
                Vector3 bp = bossTf.position;
                float baseY = Scale3MycorrhizalRig.Instance != null && Scale3MycorrhizalRig.Instance.Config != null
                    ? Scale3MycorrhizalRig.Instance.Config.playPlaneHeight : 0.70f;
                Vector3 dest = new Vector3(bp.x + 12f, baseY + TerrainRelief.SampleHeight(bp.x + 12f, bp.z - 12f), bp.z - 12f);
                p.transform.position = dest;
                Scale3ChunkManager.Instance?.UpdateForPlayerPosition(dest, forceRefresh: false);
                Scale3MycorrhizalRig.Instance?.SyncSlidingTerrainToPlayer(dest);
            }
        }

        private void RefreshStatusAndToggles()
        {
            var eco = EconomyManager.Instance;
            var p = PlayerOrganismController.Instance;
            var rig = OrbitalCameraRig.Instance;

            int scale = eco != null
                ? eco.CurrentScaleIndex
                : (ScaleSpaceManager.Instance != null ? ScaleSpaceManager.Instance.ActiveScaleIndex : 1);
            int stage = eco != null ? Mathf.Clamp(eco.CurrentTaxonomicStage, 0, 3) : 0;
            bool isApex = scale >= 3 && p != null && p.IsApexVisualActive;
            string eraRoman = scale == 1 ? "I" : (scale == 2 ? "II" : "III");
            string speciesActive = isApex ? "Ápice" : EconomyManager.GetSpeciesName(scale, stage);
            int level = eco != null ? eco.EraLevel : 1;

            // Resaltar boton de Era activa
            for (int e = 1; e <= 3; e++)
            {
                if (_buttons.TryGetValue($"era_{e}", out Button eBtn) && eBtn != null && eBtn.targetGraphic is Image eImg)
                    eImg.color = (scale == e) ? ColBtnEraOn : ColBtnIdle;
            }

            // Actualizar cabecera y botones de Formas de la Era activa
            if (_formsSectionHeader != null)
                _formsSectionHeader.text = $"[FORMAS · ERA {eraRoman}]";

            for (int f = 0; f < 4; f++)
            {
                string key = $"form_{f}";
                string spName = EconomyManager.GetSpeciesName(scale, f);
                if (_buttonLabels.TryGetValue(key, out TextMeshProUGUI fLbl) && fLbl != null)
                {
                    fLbl.text = scale >= 3
                        ? $"F{f + 1} (Nvl {StageTargetLevels[f]}) · {spName} ({Era3ScaleTags[f]})"
                        : $"F{f + 1} (Nvl {StageTargetLevels[f]}) · {spName}";
                }
                if (_buttons.TryGetValue(key, out Button fBtn) && fBtn != null && fBtn.targetGraphic is Image fImg)
                    fImg.color = (!isApex && stage == f) ? ColBtnOn : ColBtnIdle;
            }

            if (_apexFormBtnGo != null)
                _apexFormBtnGo.SetActive(scale >= 3);

            string branch = isApex ? "ÁPICE (Plata/Oro)" : (eco != null ? eco.DominantBranch switch
            {
                EvolutionBranch.Symbiotic => "Simbiótica",
                EvolutionBranch.Seismic => "Depredadora",
                EvolutionBranch.TechRadioactive => "Biomecánica",
                EvolutionBranch.ApexAerial => "Ápice",
                _ => "Base"
            } : "-");
            bool flightUnlocked = eco != null && eco.SecretFlightUnlocked;
            bool infImpulse = p != null && p.DevInfiniteWingImpulse;
            bool inspect = rig != null && rig.IsInspectionZoomActive;
            bool god = p != null && p.DevGodMode;

            if (_statusText != null)
            {
                string flightState = p != null && p.IsAirborneFlight ? $"AIRE {p.CurrentFlightAltitude:F1}m" : (flightUnlocked ? "LISTO" : "BLOQ");
                _statusText.text = $"Era {eraRoman} · {speciesActive} (F{stage + 1}/N{level})\nVía: {branch} · Vuelo: {flightState} · {_smoothedFps:F0} FPS";
            }

            SetToggleVisual("toggle_flight", flightUnlocked, "Vuelo Secreto");
            SetToggleVisual("toggle_inf_impulse", infImpulse, "Impulso Alar Infinito");
            SetToggleVisual("toggle_inspect", inspect, "Zoom Inspección");
            SetToggleVisual("toggle_god", god, "Inmortalidad");

            string activeVis = p != null ? p.ActiveAssimilationVisualDebug : "None";
            if (_buttons.TryGetValue("branch_sym", out Button bSym) && bSym.targetGraphic is Image iSym)
                iSym.color = (!isApex && activeVis == "Symbiotic") ? ColBtnOn : ColBtnIdle;
            if (_buttons.TryGetValue("branch_sei", out Button bSei) && bSei.targetGraphic is Image iSei)
                iSei.color = (!isApex && activeVis == "Seismic") ? ColBtnSeismicOn : ColBtnIdle;
            if (_buttons.TryGetValue("branch_bio", out Button bBio) && bBio.targetGraphic is Image iBio)
                iBio.color = (!isApex && activeVis == "Biomech") ? ColBtnOn : ColBtnIdle;
            if (_buttons.TryGetValue("form_apex", out Button bApex) && bApex.targetGraphic is Image iApex)
                iApex.color = isApex ? ColBtnApexOn : ColBtnIdle;

            if (_lastRefreshedScale != scale)
            {
                _lastRefreshedScale = scale;
                if (_contentRt != null)
                    LayoutRebuilder.ForceRebuildLayoutImmediate(_contentRt);
            }
        }

        private void SetToggleVisual(string key, bool on, string baseLabel)
        {
            if (_buttonLabels.TryGetValue(key, out TextMeshProUGUI lbl) && lbl != null)
                lbl.text = $"{baseLabel} [{(on ? "ON" : "OFF")}]";
            if (_buttons.TryGetValue(key, out Button btn) && btn != null && btn.targetGraphic is Image img)
                img.color = on ? ColBtnOn : ColBtnIdle;
        }

        private TextMeshProUGUI AddSectionHeader(Transform parent, string text)
        {
            var go = new GameObject("Sec_" + text);
            go.transform.SetParent(parent, false);
            var le = go.AddComponent<LayoutElement>();
            le.preferredHeight = 20f;
            var txt = go.AddComponent<TextMeshProUGUI>();
            txt.text = text;
            txt.fontSize = 11;
            txt.fontStyle = FontStyles.Bold;
            txt.color = ColSection;
            txt.alignment = TextAlignmentOptions.BottomLeft;
            txt.raycastTarget = false;
            return txt;
        }

        private void AddHorizontalButtonRow(Transform parent, string rowName, float height, params (string key, string label, UnityEngine.Events.UnityAction onClick)[] items)
        {
            var rowGo = new GameObject(rowName);
            rowGo.transform.SetParent(parent, false);
            var rowLe = rowGo.AddComponent<LayoutElement>();
            rowLe.preferredHeight = height;
            var hlg = rowGo.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 4f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;

            for (int i = 0; i < items.Length; i++)
            {
                var item = items[i];
                AddButton(rowGo.transform, item.key, item.label, ColBtnIdle, item.onClick, height);
            }
        }

        private GameObject AddButton(Transform parent, string key, string label, Color bgCol, UnityEngine.Events.UnityAction onClick, float preferredHeight = 27f)
        {
            var go = new GameObject("DevBtn_" + key);
            go.transform.SetParent(parent, false);
            var le = go.AddComponent<LayoutElement>();
            le.preferredHeight = preferredHeight;
            le.flexibleWidth = 1f;
            var img = go.AddComponent<Image>();
            img.color = bgCol;
            img.raycastTarget = true;
            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(onClick);
            var lbl = CreateLabel(go.transform, "Txt", label, 11.5f, FontStyles.Bold, new Color(0.92f, 0.96f, 0.98f, 1f), TextAlignmentOptions.Center);
            var lRt = lbl.rectTransform;
            lRt.anchorMin = Vector2.zero;
            lRt.anchorMax = Vector2.one;
            lRt.offsetMin = new Vector2(6f, 0f);
            lRt.offsetMax = new Vector2(-6f, 0f);

            _buttons[key] = btn;
            _buttonLabels[key] = lbl;
            return go;
        }

        private static TextMeshProUGUI CreateLabel(Transform parent, string name, string text, float size, FontStyles style, Color col, TextAlignmentOptions align)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = size;
            tmp.fontStyle = style;
            tmp.color = col;
            tmp.alignment = align;
            tmp.raycastTarget = false;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.overflowMode = TextOverflowModes.Truncate;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 9.5f;
            tmp.fontSizeMax = size;
            return tmp;
        }
    }
}
#endif
