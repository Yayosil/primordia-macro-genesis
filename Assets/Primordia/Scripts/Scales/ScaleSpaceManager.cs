using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Primordia.Economy;
using Primordia.Visuals;

namespace Primordia.Scales
{
    /// <summary>
    /// Motor Scale-Space Swapping preparado para los 5 actos espaciales (con Escala 1 y 2 conectadas):
    /// ejecuta un zoom out volumetrico sin pantallas de carga usando niebla atmosferica, FOV y escalado simultaneo.
    /// </summary>
    public class ScaleSpaceManager : MonoBehaviour
    {
        public static ScaleSpaceManager Instance { get; private set; }

        [SerializeField] private ScaleRig[] scaleRigs = new ScaleRig[5];
        [SerializeField] private float transitionDuration = 2.6f;

        private int _activeScaleIndex = 1;
        private bool _isTransitioning;
        private Coroutine _transitionRoutine;

        public int ActiveScaleIndex => _activeScaleIndex;
        public bool IsTransitioning => _isTransitioning;
        public ScaleRig ActiveRig => GetRig(_activeScaleIndex);

        public event Action<int> ScaleChanged;
        public event Action<bool> TransitionStateChanged;

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        private void Start()
        {
            if (EconomyManager.Instance != null)
            {
                EconomyManager.Instance.ChemicalPulseTriggered += OnChemicalPulse;
                EconomyManager.Instance.MutationPurchased += OnMutationPurchased;
            }

            InitializeScaleState(1);
        }

        private void OnDisable()
        {
            if (EconomyManager.Instance != null)
            {
                EconomyManager.Instance.ChemicalPulseTriggered -= OnChemicalPulse;
                EconomyManager.Instance.MutationPurchased -= OnMutationPurchased;
            }
        }

        public void RegisterScaleRigs(ScaleRig rig1, ScaleRig rig2)
        {
            scaleRigs = new ScaleRig[5];
            scaleRigs[0] = rig1;
            scaleRigs[1] = rig2;
        }

        public ScaleRig GetRig(int scaleIndex1Based)
        {
            int idx = scaleIndex1Based - 1;
            if (scaleRigs == null || idx < 0 || idx >= scaleRigs.Length)
                return null;
            return scaleRigs[idx];
        }

        public void InitializeScaleState(int scaleIndex1Based)
        {
            _activeScaleIndex = Mathf.Clamp(scaleIndex1Based, 1, 2);
            for (int i = 0; i < scaleRigs.Length; i++)
            {
                if (scaleRigs[i] == null) continue;
                if (i == _activeScaleIndex - 1)
                    scaleRigs[i].OnScaleActivated();
                else
                    scaleRigs[i].OnScaleDeactivated();
            }

            ScaleRig active = ActiveRig;
            if (active != null && active.Config != null)
            {
                OrbitalCameraRig.Instance?.ConfigureForScale(active.Config, snapImmediately: true);
                VolumeAtmosphereController.Instance?.SetScaleImmediate(active.Config);
                EconomyManager.Instance?.SetActiveScaleThreshold(_activeScaleIndex, active.Config.unlockBiomassThreshold);
            }

            ScaleChanged?.Invoke(_activeScaleIndex);
        }

        public void TransitionToScale(int targetScaleIndex1Based)
        {
            targetScaleIndex1Based = Mathf.Clamp(targetScaleIndex1Based, 1, 2);
            if (_isTransitioning || targetScaleIndex1Based == _activeScaleIndex)
                return;

            if (GetRig(targetScaleIndex1Based) == null)
                return;

            if (_transitionRoutine != null)
                StopCoroutine(_transitionRoutine);
            _transitionRoutine = StartCoroutine(RunScaleSwapRoutine(_activeScaleIndex, targetScaleIndex1Based));
        }

        private IEnumerator RunScaleSwapRoutine(int fromIdx, int toIdx)
        {
            _isTransitioning = true;
            TransitionStateChanged?.Invoke(true);

            ScaleRig fromRig = GetRig(fromIdx);
            ScaleRig toRig = GetRig(toIdx);
            ScaleConfig fromCfg = fromRig != null ? fromRig.Config : null;
            ScaleConfig toCfg = toRig != null ? toRig.Config : null;

            bool zoomingOut = toIdx > fromIdx;
            if (toRig != null)
            {
                toRig.OnScaleActivated();
                toRig.SetTransitionScale(zoomingOut ? 4.2f : 0.08f);
            }

            if (toCfg != null)
                OrbitalCameraRig.Instance?.ConfigureForScale(toCfg, snapImmediately: false);

            float elapsed = 0f;
            float dur = Mathf.Max(1.0f, transitionDuration);

            while (elapsed < dur)
            {
                elapsed += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(elapsed / dur);
                float smooth = u * u * (3f - 2f * u);

                // Puente de niebla acampanado en el punto medio para evitar cortes secos
                float fogBridge = Mathf.Sin(u * Mathf.PI);
                float fogSurge = fogBridge * 0.045f;

                if (zoomingOut)
                {
                    // Escala 1 se encoge hacia la placa de Petri central de Escala 2 mientras Escala 2 converge a 1.0
                    fromRig?.SetTransitionScale(Mathf.Lerp(1.0f, 0.04f, Mathf.Pow(smooth, 0.72f)));
                    toRig?.SetTransitionScale(Mathf.Lerp(4.2f, 1.0f, Mathf.Pow(smooth, 0.65f)));
                }
                else
                {
                    // Zoom In inverso (para inspeccion [2] -> [1])
                    fromRig?.SetTransitionScale(Mathf.Lerp(1.0f, 4.2f, Mathf.Pow(smooth, 1.15f)));
                    toRig?.SetTransitionScale(Mathf.Lerp(0.04f, 1.0f, Mathf.Pow(smooth, 0.85f)));
                }

                // Efecto volumetrico de lente durante el cruce de escala
                float camZoomImpulse = zoomingOut
                    ? 1f + Mathf.Sin(u * Mathf.PI) * 0.55f
                    : 1f - Mathf.Sin(u * Mathf.PI) * 0.35f;
                float fovImpulse = Mathf.Sin(u * Mathf.PI) * (zoomingOut ? 18f : -10f);

                OrbitalCameraRig.Instance?.SetTransitionOverride(camZoomImpulse, fovImpulse);
                VolumeAtmosphereController.Instance?.SetTransitionState(fromCfg, toCfg, smooth, fogSurge);

                yield return null;
            }

            if (fromRig != null)
                fromRig.OnScaleDeactivated();

            if (toRig != null)
                toRig.OnScaleActivated();

            _activeScaleIndex = toIdx;
            OrbitalCameraRig.Instance?.SetTransitionOverride(1f, 0f);

            if (toCfg != null)
            {
                VolumeAtmosphereController.Instance?.SetScaleImmediate(toCfg);
                EconomyManager.Instance?.SetActiveScaleThreshold(_activeScaleIndex, toCfg.unlockBiomassThreshold);
            }

            _isTransitioning = false;
            ScaleChanged?.Invoke(_activeScaleIndex);
            TransitionStateChanged?.Invoke(false);
        }

        private void OnChemicalPulse(Vector3 worldPos, double gained)
        {
            // Delegado directamente desde PrimordiaGameController a ActiveRig
        }

        private void OnMutationPurchased(MutationId id, int newLevel)
        {
            ActiveRig?.OnMutationUpgraded(id, newLevel);
            // Notifica tambien a la escala vecina si es necesario al entrar luego
            ScaleRig other = GetRig(_activeScaleIndex == 1 ? 2 : 1);
            other?.OnMutationUpgraded(id, newLevel);
        }
    }
}
