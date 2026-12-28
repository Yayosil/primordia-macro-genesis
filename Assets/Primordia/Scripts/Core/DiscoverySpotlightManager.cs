using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Primordia.Audio;
using Primordia.Persistence;
using Primordia.Player;
using Primordia.UI;
using Primordia.Visuals;

namespace Primordia.Core
{
    /// <summary>
    /// Foco cinematografico unico por tipo de elemento biologico o evento.
    /// Pausa la simulacion, enfoca con OrbitalCameraRig en unscaledDeltaTime,
    /// muestra una tarjeta de vidrio organico con seguro anti-skip (0.45s) y registra el ID en seenDiscoveries.
    /// </summary>
    public class DiscoverySpotlightManager : MonoBehaviour
    {
        public static DiscoverySpotlightManager Instance { get; private set; }

        private sealed class DiscoveryDefinition
        {
            public string Id;
            public string Title;
            public string WhatItIs;
            public string WhatToDo;
            public Color AccentColor;
            public float CameraDistance;
        }

        private struct SpotlightRequest
        {
            public string id;
            public Transform target;
            public Vector3 fallbackPos;
        }

        private enum SpotlightState
        {
            Inactive = 0,
            Focusing = 1,
            WaitingContinue = 2,
            Returning = 3
        }

        private const float CameraFocusDuration = 0.45f;
        private const float AntiSkipDuration = 0.45f;
        private const float CameraReturnDuration = 0.35f;

        private static readonly Dictionary<string, DiscoveryDefinition> Catalog = new Dictionary<string, DiscoveryDefinition>
        {
            ["Node_Tier2_ARN"] = new DiscoveryDefinition
            {
                Id = "Node_Tier2_ARN",
                Title = "CADENA DE ARN (TIER 2)",
                WhatItIs = "Polímero genético en doble hélice móvil de la zona intermedia.",
                WhatToDo = "Absórbelo para obtener mucha más biomasa y XP que el ATP básico.",
                AccentColor = PrimordiaPalette.S1BioEmerald,
                CameraDistance = 11.5f
            },
            ["Node_Tier3_Plasmid"] = new DiscoveryDefinition
            {
                Id = "Node_Tier3_Plasmid",
                Title = "PLÁSMIDO MUTAGÉNICO (TIER 3)",
                WhatItIs = "Cristal genético de alta densidad en la periferia tóxica.",
                WhatToDo = "Mantente cerca para canalizarlo y acelera tu evolución.",
                AccentColor = PrimordiaPalette.Hex("#FFD166"),
                CameraDistance = 12.0f
            },
            ["Predator_Amoeba"] = new DiscoveryDefinition
            {
                Id = "Predator_Amoeba",
                Title = "AMEBA FAGOCÍTICA",
                WhatItIs = "Depredador unicelular con pseudópodos contráctiles en zona media y exterior.",
                WhatToDo = "Esquiva sus embestidas telegrafiadas hasta alcanzar tu forma Ápice.",
                AccentColor = PrimordiaPalette.AmoebaAmber,
                CameraDistance = 12.0f
            },
            ["Predator_Chaetognath"] = new DiscoveryDefinition
            {
                Id = "Predator_Chaetognath",
                Title = "QUETOGNATO",
                WhatItIs = "Cazador metazoo segmentado de rápida embestida direccional.",
                WhatToDo = "Esquívalo con [Shift] o vuelve vulnerables a los depredadores con Vórtice [Espacio].",
                AccentColor = PrimordiaPalette.PredatorVolcanic,
                CameraDistance = 13.0f
            },
            ["Predator_Hydra"] = new DiscoveryDefinition
            {
                Id = "Predator_Hydra",
                Title = "HIDRA CAZADORA",
                WhatItIs = "Organismo depredador armado con corona de tentáculos urticantes.",
                WhatToDo = "Evita su línea de ataque carmesí o atráelo al Vórtice para devorarlo.",
                AccentColor = PrimordiaPalette.HydraCrimson,
                CameraDistance = 13.0f
            },
            ["Event_NutrientCyst"] = new DiscoveryDefinition
            {
                Id = "Event_NutrientCyst",
                Title = "QUISTE NUTRITIVO",
                WhatItIs = "Depósito biológico pulsante rico en cadenas genéticas concentradas.",
                WhatToDo = "Acércate a su aura y permanece dentro hasta drenarlo por completo.",
                AccentColor = PrimordiaPalette.Hex("#FFD166"),
                CameraDistance = 13.5f
            },
            ["Event_SporeCurrent"] = new DiscoveryDefinition
            {
                Id = "Event_SporeCurrent",
                Title = "CORRIENTE DE ESPORAS",
                WhatItIs = "Flujo hidrodinámico temporal que arrastra esporas nutritivas en arco.",
                WhatToDo = "Intercepta el flujo para absorber esporas en cadena rápidamente.",
                AccentColor = PrimordiaPalette.UiAccentCyan,
                CameraDistance = 15.0f
            },
            ["Event_DetritusFall"] = new DiscoveryDefinition
            {
                Id = "Event_DetritusFall",
                Title = "CAÍDA DE DETRITO",
                WhatItIs = "Sedimento orgánico denso que libera nutrientes de alto valor y atrae depredadores.",
                WhatToDo = "Recoge los brotes alrededor manteniendo distancia de la fauna hostil.",
                AccentColor = PrimordiaPalette.Hex("#F59E0B"),
                CameraDistance = 14.0f
            },
            ["Pickup_MutagenicCore"] = new DiscoveryDefinition
            {
                Id = "Pickup_MutagenicCore",
                Title = "NÚCLEO MUTAGÉNICO",
                WhatItIs = "Catalizador dorado-magenta codiciado por ti y por los Leviatanes.",
                WhatToDo = "Alcánzalo antes que los colosos para potenciar tus habilidades activas.",
                AccentColor = PrimordiaPalette.Hex("#FF4AD8"),
                CameraDistance = 13.0f
            },
            ["Pickup_CatalyticEnzyme"] = new DiscoveryDefinition
            {
                Id = "Pickup_CatalyticEnzyme",
                Title = "ENZIMA CATALÍTICA",
                WhatItIs = "Doble hélice bioluminiscente que acelera tu síntesis metabólica.",
                WhatToDo = "Recógela para multiplicar toda la biomasa y XP obtenida temporalmente.",
                AccentColor = PrimordiaPalette.Hex("#34F5B2"),
                CameraDistance = 12.5f
            },
            ["Leviathan_Era1"] = new DiscoveryDefinition
            {
                Id = "Leviathan_Era1",
                Title = "COLOSO METAZOO (LEVIATÁN)",
                WhatItIs = "Organismo gigante de la era venidera que patrulla con descargas de área.",
                WhatToDo = "No puedes dañarlo aún: mantente fuera de su estela y campo bioeléctrico.",
                AccentColor = PrimordiaPalette.Leviathan1Rib,
                CameraDistance = 20.5f
            },
            ["Leviathan_Era2"] = new DiscoveryDefinition
            {
                Id = "Leviathan_Era2",
                Title = "COLOSO EURÍPTERIDO (LEVIATÁN)",
                WhatItIs = "Artrópodo acorazado colosal con descargas orgánicas territoriales.",
                WhatToDo = "Esquiva sus pulsos; desde formas avanzadas podrás dañarlo con tus activas.",
                AccentColor = PrimordiaPalette.MedusaMagenta,
                CameraDistance = 22.0f
            }
        };

        private readonly HashSet<string> _seenIds = new HashSet<string>();
        private readonly HashSet<string> _queuedIds = new HashSet<string>();
        private readonly Queue<SpotlightRequest> _queue = new Queue<SpotlightRequest>();

        private SpotlightState _state = SpotlightState.Inactive;
        private string _activeId;
        private Transform _activeTarget;
        private float _antiSkipTimer;
        private float _returnFallbackTimer;

        public bool IsActive => _state != SpotlightState.Inactive;
        public string ActiveDiscoveryId => _activeId;
        public int QueuedCount => _queue.Count;

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        public static bool HasSeen(string discoveryId)
        {
            return Instance != null && Instance.IsSeen(discoveryId);
        }

        public bool IsSeen(string discoveryId)
        {
            return !string.IsNullOrEmpty(discoveryId) && _seenIds.Contains(discoveryId);
        }

        public void LoadSeenIds(List<string> ids)
        {
            _seenIds.Clear();
            _queuedIds.Clear();
            _queue.Clear();
            if (ids == null) return;
            for (int i = 0; i < ids.Count; i++)
            {
                string id = ids[i];
                if (!string.IsNullOrEmpty(id))
                    _seenIds.Add(id);
            }
        }

        public List<string> ExportSeenIds()
        {
            return new List<string>(_seenIds);
        }

        public void ResetSeenDiscoveries()
        {
            _seenIds.Clear();
            _queuedIds.Clear();
            _queue.Clear();
        }

        public void RequestDiscovery(string discoveryId, Transform target)
        {
            if (string.IsNullOrEmpty(discoveryId)) return;
            if (!Catalog.ContainsKey(discoveryId)) return;
            if (_seenIds.Contains(discoveryId) || _queuedIds.Contains(discoveryId) || _activeId == discoveryId)
                return;
            if (target == null || !target.gameObject.activeInHierarchy)
                return;

            _queuedIds.Add(discoveryId);
            _queue.Enqueue(new SpotlightRequest
            {
                id = discoveryId,
                target = target,
                fallbackPos = target.position
            });
        }

        public bool TryContinueSpotlight()
        {
            if (_state != SpotlightState.WaitingContinue)
                return false;

            PrimordiaAudio.Instance?.PlayUiClick();
            PrimordiaHUD.Instance?.HideDiscoverySpotlightCard();

            if (!string.IsNullOrEmpty(_activeId))
                _seenIds.Add(_activeId);
            SaveSystem.Instance?.SaveNow();

            PlayerOrganismController.Instance?.GrantSilentProtection(1.6f);
            _state = SpotlightState.Returning;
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

            if (_state == SpotlightState.Inactive)
            {
                TryDequeueNextSpotlight();
                return;
            }

            if (_state == SpotlightState.Focusing)
            {
                _antiSkipTimer = Mathf.Max(0f, _antiSkipTimer - dt);
                if (_antiSkipTimer <= 0f)
                {
                    _state = SpotlightState.WaitingContinue;
                    PrimordiaHUD.Instance?.SetDiscoverySpotlightContinueInteractable(true);
                }
                return;
            }

            if (_state == SpotlightState.WaitingContinue)
            {
                Keyboard kb = Keyboard.current;
                if (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame))
                    TryContinueSpotlight();
                return;
            }

            if (_state == SpotlightState.Returning)
            {
                _returnFallbackTimer -= dt;
                if (_returnFallbackTimer <= 0f)
                {
                    OrbitalCameraRig.Instance?.CancelSpotlightImmediate();
                    CompleteReturnToPlaying();
                }
            }
        }

        private void TryDequeueNextSpotlight()
        {
            if (_queue.Count == 0)
                return;

            PrimordiaGameController ctrl = PrimordiaGameController.Instance;
            if (ctrl == null || !ctrl.CanStartDiscoverySpotlight)
                return;

            while (_queue.Count > 0)
            {
                SpotlightRequest req = _queue.Dequeue();
                _queuedIds.Remove(req.id);

                if (_seenIds.Contains(req.id))
                    continue;
                if (!Catalog.TryGetValue(req.id, out DiscoveryDefinition def))
                    continue;
                if (req.target == null || !req.target.gameObject.activeInHierarchy)
                    continue;

                StartSpotlight(def, req.target, req.fallbackPos);
                return;
            }
        }

        private void StartSpotlight(DiscoveryDefinition def, Transform target, Vector3 fallbackPos)
        {
            _activeId = def.Id;
            _activeTarget = target;
            _antiSkipTimer = AntiSkipDuration;
            _state = SpotlightState.Focusing;

            PlayerOrganismController.Instance?.GrantSilentProtection(3.0f);
            PrimordiaGameController.Instance?.EnterDiscoverySpotlight();

            OrbitalCameraRig.Instance?.BeginSpotlightFocus(target, fallbackPos, def.CameraDistance, CameraFocusDuration);
            int scale = Primordia.Scales.ScaleSpaceManager.Instance != null ? Primordia.Scales.ScaleSpaceManager.Instance.ActiveScaleIndex : 1;
            string titleKey = $"spotlight.{def.Id}.title";
            string whatKey = $"spotlight.{def.Id}.what";
            string todoKey = $"spotlight.{def.Id}.todo";
            if (def.Id == "Leviathan_Era2")
            {
                Primordia.Economy.EvolutionBranch e2Br = PlayerOrganismController.ResolveEra2SpacePathway(Primordia.Economy.EconomyManager.Instance);
                string suf = e2Br == Primordia.Economy.EvolutionBranch.Seismic ? "sei" : (e2Br == Primordia.Economy.EvolutionBranch.TechRadioactive ? "bio" : "sym");
                string brTodoKey = $"{todoKey}_{suf}";
                if (LocalizationManager.HasKey(brTodoKey)) todoKey = brTodoKey;
            }
            if (scale >= 3)
            {
                if (LocalizationManager.HasKey($"{titleKey}_e3")) titleKey += "_e3";
                if (LocalizationManager.HasKey($"{whatKey}_e3")) whatKey += "_e3";
                if (LocalizationManager.HasKey($"{todoKey}_e3")) todoKey += "_e3";
            }
            string title = LocalizationManager.GetOrFallback(titleKey, def.Title);
            string what = LocalizationManager.GetOrFallback(whatKey, def.WhatItIs);
            string todo = LocalizationManager.GetOrFallback(todoKey, def.WhatToDo);
            PrimordiaHUD.Instance?.ShowDiscoverySpotlightCard(
                title,
                what,
                todo,
                def.AccentColor,
                () => TryContinueSpotlight());
        }

        private void CompleteReturnToPlaying()
        {
            if (_state != SpotlightState.Returning && _state != SpotlightState.Inactive)
                return;

            _state = SpotlightState.Inactive;
            _activeId = null;
            _activeTarget = null;
            PrimordiaGameController.Instance?.ExitDiscoverySpotlight();
        }
    }
}
