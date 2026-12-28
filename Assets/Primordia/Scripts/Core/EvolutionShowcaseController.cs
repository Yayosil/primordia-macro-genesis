using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Primordia.Audio;
using Primordia.Economy;
using Primordia.Player;
using Primordia.Scales;
using Primordia.UI;
using Primordia.Visuals;

namespace Primordia.Core
{
    /// <summary>
    /// Controlador cinematográfico para cada evolución taxonómica (Formas 2, 3 y 4 en Eras I–III).
    /// Pausa la simulación manteniendo la animación viva del jugador en unscaledDeltaTime,
    /// acerca la cámara en 0.40s, dispara la metamorfosis en el clímax (0.25s) y muestra
    /// una tarjeta inferior de vidrio orgánico con seguro anti-skip de 0.60s.
    /// </summary>
    public class EvolutionShowcaseController : MonoBehaviour
    {
        public static EvolutionShowcaseController Instance { get; private set; }

        public sealed class EvolutionShowcaseDefinition
        {
            public string Key;
            public int ScaleIndex;
            public int StageIndex;
            public string Header;
            public string SpeciesName;
            public string BenefitSummary;
            public Color AccentColor;
            public float FocusDistance;
            public bool IsApex;
        }

        private struct EvolutionRequest
        {
            public int scaleIndex;
            public int stageIndex;
            public string speciesFallback;
        }

        private enum ShowcaseState
        {
            Inactive = 0,
            Focusing = 1,
            WaitingContinue = 2,
            Returning = 3
        }

        private const float CameraFocusDuration = 0.40f;
        private const float ClimaxTransformDelay = 0.25f;
        private const float AntiSkipDuration = 0.60f;
        private const float CameraReturnDuration = 0.35f;

        // Tabla centralizada lista para migración futura a LocalizationManager
        private static readonly Dictionary<string, EvolutionShowcaseDefinition> Catalog = new Dictionary<string, EvolutionShowcaseDefinition>
        {
            ["evo_s1_f2"] = new EvolutionShowcaseDefinition
            {
                Key = "evo_s1_f2",
                ScaleIndex = 1,
                StageIndex = 1,
                Header = "NUEVA EVOLUCIÓN",
                SpeciesName = "ARQUEA FLAGELADA",
                BenefitSummary = "Mayor tamaño, mejor campo de visión y más presencia en el ecosistema.",
                AccentColor = PrimordiaPalette.S1BioCyan,
                FocusDistance = 9.5f,
                IsApex = false
            },
            ["evo_s1_f3"] = new EvolutionShowcaseDefinition
            {
                Key = "evo_s1_f3",
                ScaleIndex = 1,
                StageIndex = 2,
                Header = "NUEVA EVOLUCIÓN",
                SpeciesName = "EUCARIOTA ENDOSIMBIÓTICO",
                BenefitSummary = "Mayor tamaño y alcance para dominar zonas más peligrosas del caldo primordial.",
                AccentColor = PrimordiaPalette.S1BioEmerald,
                FocusDistance = 10.2f,
                IsApex = false
            },
            ["evo_s1_f4"] = new EvolutionShowcaseDefinition
            {
                Key = "evo_s1_f4",
                ScaleIndex = 1,
                StageIndex = 3,
                Header = "¡FORMA ÁPICE ALCANZADA!",
                SpeciesName = "DIATOMEA CRISTALINA",
                BenefitSummary = "Forma máxima de Era I. Máxima presencia y velocidad.",
                AccentColor = PrimordiaPalette.PredatorCrimson,
                FocusDistance = 10.8f,
                IsApex = true
            },
            ["evo_s2_f2"] = new EvolutionShowcaseDefinition
            {
                Key = "evo_s2_f2",
                ScaleIndex = 2,
                StageIndex = 1,
                Header = "NUEVA EVOLUCIÓN",
                SpeciesName = "MEDUSA CNIDARIA",
                BenefitSummary = "Mayor tamaño, mejor campo de visión y más presencia en el ecosistema.",
                AccentColor = PrimordiaPalette.MedusaMagenta,
                FocusDistance = 10.0f,
                IsApex = false
            },
            ["evo_s2_f3"] = new EvolutionShowcaseDefinition
            {
                Key = "evo_s2_f3",
                ScaleIndex = 2,
                StageIndex = 2,
                Header = "NUEVA EVOLUCIÓN",
                SpeciesName = "NUDIBRANQUIO ABISAL",
                BenefitSummary = "Mayor alcance y presencia en la zona abisal.",
                AccentColor = PrimordiaPalette.S2AlgaeBio,
                FocusDistance = 10.8f,
                IsApex = false
            },
            ["evo_s2_f4"] = new EvolutionShowcaseDefinition
            {
                Key = "evo_s2_f4",
                ScaleIndex = 2,
                StageIndex = 3,
                Header = "¡FORMA ÁPICE ALCANZADA!",
                SpeciesName = "ANOMALOCARIS PRIMORDIAL",
                BenefitSummary = "Forma máxima de Era II. Domina la zona abisal junto a tu vía.",
                AccentColor = PrimordiaPalette.PredatorCrimson,
                FocusDistance = 11.4f,
                IsApex = true
            },
            ["evo_s3_f2"] = new EvolutionShowcaseDefinition
            {
                Key = "evo_s3_f2",
                ScaleIndex = 3,
                StageIndex = 1,
                Header = "NUEVA EVOLUCIÓN",
                SpeciesName = "ISÓPODO ACORAZADO",
                BenefitSummary = "Mayor tamaño, mejor campo de visión y más presencia en el ecosistema.",
                AccentColor = PrimordiaPalette.IsopodFungi,
                FocusDistance = 10.4f,
                IsApex = false
            },
            ["evo_s3_f3"] = new EvolutionShowcaseDefinition
            {
                Key = "evo_s3_f3",
                ScaleIndex = 3,
                StageIndex = 2,
                Header = "NUEVA EVOLUCIÓN",
                SpeciesName = "SALAMANDRA PRIMORDIAL",
                BenefitSummary = "Mayor tamaño y poder para enfrentarte a amenazas mayores del bosque fúngico.",
                AccentColor = PrimordiaPalette.SalamanderGills,
                FocusDistance = 11.0f,
                IsApex = false
            },
            ["evo_s3_f4"] = new EvolutionShowcaseDefinition
            {
                Key = "evo_s3_f4",
                ScaleIndex = 3,
                StageIndex = 3,
                Header = "¡FORMA ÁPICE ALCANZADA!",
                SpeciesName = "SOBERANO MICORRÍZICO",
                BenefitSummary = "Forma máxima de Era III. Expresa la cumbre de tu vía evolutiva.",
                AccentColor = PrimordiaPalette.Hex("#FFD166"),
                FocusDistance = 11.6f,
                IsApex = true
            }
        };

        private readonly Queue<EvolutionRequest> _queue = new Queue<EvolutionRequest>(4);
        private ShowcaseState _state = ShowcaseState.Inactive;
        private EvolutionShowcaseDefinition _activeDef;
        private float _focusElapsed;
        private float _antiSkipTimer;
        private float _returnFallbackTimer;
        private bool _climaxTriggered;

        public bool IsActive => _state != ShowcaseState.Inactive;
        public bool HasPendingOrActive => IsActive || _queue.Count > 0;
        public string ActiveDefinitionKey => _activeDef != null ? _activeDef.Key : string.Empty;

        private void Awake()
        {
            Instance = this;
        }

        private void OnEnable()
        {
            Subscribe();
        }

        private void Start()
        {
            Subscribe();
        }

        private void OnDisable()
        {
            Unsubscribe();
        }

        private void OnDestroy()
        {
            Unsubscribe();
            if (Instance == this)
                Instance = null;
        }

        private void Subscribe()
        {
            if (EconomyManager.Instance != null)
            {
                EconomyManager.Instance.TaxonomicFormUnlocked -= OnTaxonomicFormUnlocked;
                EconomyManager.Instance.TaxonomicFormUnlocked += OnTaxonomicFormUnlocked;
            }
        }

        private void Unsubscribe()
        {
            if (EconomyManager.Instance != null)
                EconomyManager.Instance.TaxonomicFormUnlocked -= OnTaxonomicFormUnlocked;
        }

        public static EvolutionShowcaseDefinition GetDefinition(int scaleIndex, int stageIndex, string fallbackSpecies = null)
        {
            int s = Mathf.Clamp(scaleIndex, 1, 3);
            int f = Mathf.Clamp(stageIndex + 1, 2, 4);
            string key = $"evo_s{s}_f{f}";
            string locPrefix = $"evo.s{s}_f{f}";
            bool isApex = stageIndex >= 3;
            string header = LocalizationManager.Get(isApex ? "evo.header_apex" : "evo.header_normal");

            if (Catalog.TryGetValue(key, out EvolutionShowcaseDefinition def))
            {
                string benefitKey = $"{locPrefix}.benefit";
                if (s == 2 && f == 3)
                {
                    EvolutionBranch e2Br = PlayerOrganismController.ResolveEra2SpacePathway(EconomyManager.Instance);
                    string suf = e2Br == EvolutionBranch.Seismic ? "sei" : (e2Br == EvolutionBranch.TechRadioactive ? "bio" : "sym");
                    string brKey = $"{benefitKey}_{suf}";
                    if (LocalizationManager.HasKey(brKey)) benefitKey = brKey;
                }
                return new EvolutionShowcaseDefinition
                {
                    Key = def.Key,
                    ScaleIndex = def.ScaleIndex,
                    StageIndex = def.StageIndex,
                    Header = header,
                    SpeciesName = LocalizationManager.GetOrFallback($"{locPrefix}.species", def.SpeciesName),
                    BenefitSummary = LocalizationManager.GetOrFallback(benefitKey, def.BenefitSummary),
                    AccentColor = def.AccentColor,
                    FocusDistance = def.FocusDistance,
                    IsApex = def.IsApex
                };
            }

            return new EvolutionShowcaseDefinition
            {
                Key = key,
                ScaleIndex = scaleIndex,
                StageIndex = stageIndex,
                Header = header,
                SpeciesName = string.IsNullOrEmpty(fallbackSpecies) ? header : fallbackSpecies.ToUpperInvariant(),
                BenefitSummary = LocalizationManager.GetOrFallback($"{locPrefix}.benefit", string.Empty),
                AccentColor = isApex ? PrimordiaPalette.PredatorCrimson : PrimordiaPalette.UiAccentCyan,
                FocusDistance = 10.5f,
                IsApex = isApex
            };
        }

        public void ResetForNewRun()
        {
            _queue.Clear();
            _state = ShowcaseState.Inactive;
            _activeDef = null;
            _climaxTriggered = false;
            PlayerOrganismController.Instance?.SetEvolutionShowcaseStageOverride(-1);
            PlayerOrganismController.Instance?.SetTrailsSuppressed(false);
            PlayerOrganismController.Instance?.SetVenomCloudsHiddenForShowcase(false);
            Primordia.Gameplay.PredatorManager.Instance?.SetNearbyEnemiesHiddenForShowcase(Vector3.zero, 0f, false);
            PrimordiaHUD.Instance?.HideEvolutionShowcaseCard();
            OrbitalCameraRig.Instance?.CancelSpotlightImmediate();
            PrimordiaGameController.Instance?.ExitEvolutionShowcase();
        }

        private void OnTaxonomicFormUnlocked(int scaleIndex, int stageIndex, string speciesName, string scientificFact)
        {
            if (stageIndex <= 0)
                return;

            // Retener forma anterior hasta el climax del acercamiento visual (0.25s)
            if (_state == ShowcaseState.Inactive)
                PlayerOrganismController.Instance?.SetEvolutionShowcaseStageOverride(Mathf.Max(0, stageIndex - 1));

            _queue.Enqueue(new EvolutionRequest
            {
                scaleIndex = scaleIndex,
                stageIndex = stageIndex,
                speciesFallback = speciesName
            });
        }

        public bool TryContinueShowcase()
        {
            if (_state != ShowcaseState.WaitingContinue)
                return false;

            EnsureClimaxApplied();
            PrimordiaAudio.Instance?.PlayUiClick();
            PrimordiaHUD.Instance?.HideEvolutionShowcaseCard();

            PlayerOrganismController.Instance?.GrantSilentProtection(1.8f);
            _state = ShowcaseState.Returning;
            _returnFallbackTimer = CameraReturnDuration + 0.30f;

            if (OrbitalCameraRig.Instance != null)
                OrbitalCameraRig.Instance.EndSpotlightFocus(CameraReturnDuration, CompleteReturnToPlaying);
            else
                CompleteReturnToPlaying();

            return true;
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;

            if (_state == ShowcaseState.Inactive)
            {
                TryDequeueNextShowcase();
                return;
            }

            if (_state == ShowcaseState.Focusing)
            {
                _focusElapsed += dt;
                if (!_climaxTriggered && _focusElapsed >= ClimaxTransformDelay)
                    TriggerClimaxTransform();

                _antiSkipTimer = Mathf.Max(0f, _antiSkipTimer - dt);
                if (_antiSkipTimer <= 0f)
                {
                    EnsureClimaxApplied();
                    _state = ShowcaseState.WaitingContinue;
                    PrimordiaHUD.Instance?.SetEvolutionShowcaseContinueInteractable(true);
                }
                return;
            }

            if (_state == ShowcaseState.WaitingContinue)
            {
                Keyboard kb = Keyboard.current;
                if (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame))
                    TryContinueShowcase();
                return;
            }

            if (_state == ShowcaseState.Returning)
            {
                _returnFallbackTimer -= dt;
                if (_returnFallbackTimer <= 0f)
                {
                    OrbitalCameraRig.Instance?.CancelSpotlightImmediate();
                    CompleteReturnToPlaying();
                }
            }
        }

        private void TryDequeueNextShowcase()
        {
            if (_queue.Count == 0)
                return;

            PrimordiaGameController ctrl = PrimordiaGameController.Instance;
            if (ctrl == null || !ctrl.CanStartEvolutionShowcase)
                return;

            EvolutionRequest req = _queue.Dequeue();
            EvolutionShowcaseDefinition def = GetDefinition(req.scaleIndex, req.stageIndex, req.speciesFallback);
            StartShowcase(def);
        }

        private void StartShowcase(EvolutionShowcaseDefinition def)
        {
            _activeDef = def;
            _focusElapsed = 0f;
            _antiSkipTimer = AntiSkipDuration;
            _climaxTriggered = false;
            _state = ShowcaseState.Focusing;

            PlayerOrganismController player = PlayerOrganismController.Instance;
            Transform playerTf = player != null ? player.transform : null;
            Vector3 playerPos = playerTf != null ? playerTf.position : Vector3.zero;
            player?.SetEvolutionShowcaseStageOverride(Mathf.Max(0, def.StageIndex - 1));
            player?.SetTrailsSuppressed(true);
            player?.SetVenomCloudsHiddenForShowcase(true);
            player?.GrantSilentProtection(4.0f);
            Primordia.Gameplay.PredatorManager.Instance?.SetNearbyEnemiesHiddenForShowcase(playerPos, 12.0f, true);

            PrimordiaGameController.Instance?.EnterEvolutionShowcase();
            OrbitalCameraRig.Instance?.BeginSpotlightFocus(playerTf, playerPos, def.FocusDistance, CameraFocusDuration);
            PrimordiaHUD.Instance?.ShowEvolutionShowcaseCard(
                def.Header,
                def.SpeciesName,
                def.BenefitSummary,
                def.AccentColor,
                def.IsApex,
                () => TryContinueShowcase());
            PrimordiaHUD.Instance?.PlayEvolutionTimelineTransition(
                def.ScaleIndex,
                Mathf.Max(0, def.StageIndex - 1),
                def.ScaleIndex,
                def.StageIndex,
                def.AccentColor,
                holdUntilHidden: true);
        }

        private void TriggerClimaxTransform()
        {
            if (_climaxTriggered)
                return;

            _climaxTriggered = true;
            PlayerOrganismController player = PlayerOrganismController.Instance;
            player?.SetEvolutionShowcaseStageOverride(-1);

            if (_activeDef != null)
            {
                player?.TriggerEvolutionClimaxVisuals(_activeDef.ScaleIndex, _activeDef.StageIndex);
                if (_activeDef.IsApex)
                    PrimordiaAudio.Instance?.PlayApexPredatorFanfare();
                else
                    PrimordiaAudio.Instance?.PlayMetamorphosisFanfare();
            }
        }

        private void EnsureClimaxApplied()
        {
            if (!_climaxTriggered)
                TriggerClimaxTransform();
        }

        private void CompleteReturnToPlaying()
        {
            _state = ShowcaseState.Inactive;
            _activeDef = null;
            _climaxTriggered = false;
            PlayerOrganismController.Instance?.SetTrailsSuppressed(false);
            PlayerOrganismController.Instance?.SetVenomCloudsHiddenForShowcase(false);
            PlayerOrganismController.Instance?.SetEvolutionShowcaseStageOverride(-1);
            Primordia.Gameplay.PredatorManager.Instance?.SetNearbyEnemiesHiddenForShowcase(Vector3.zero, 0f, false);
            PrimordiaGameController.Instance?.ExitEvolutionShowcase();
        }
    }
}
