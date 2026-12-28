using System;
using System.Collections;
using UnityEngine;
using Primordia.Economy;
using Primordia.Gameplay;
using Primordia.Player;
using Primordia.Visuals;

namespace Primordia.Scales
{
    /// <summary>
    /// Motor Scale-Space Swapping preparado para los 5 actos espaciales (Escala 1 y 2 conectadas):
    /// realiza zoom out volumetrico sin pantallas de carga transfiriendo jugador, nodos y camara.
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
        public int MaxRegisteredScaleIndex
        {
            get
            {
                int maxIdx = 1;
                if (scaleRigs != null)
                {
                    for (int i = 0; i < scaleRigs.Length; i++)
                    {
                        if (scaleRigs[i] != null) maxIdx = i + 1;
                    }
                }
                return maxIdx;
            }
        }

        public event Action<int> ScaleChanged;
        public event Action<int, int> ScaleTransitionStarted;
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

        private void OnEnable()
        {
            if (EconomyManager.Instance != null)
            {
                EconomyManager.Instance.UpgradePurchased -= OnUpgradePurchased;
                EconomyManager.Instance.UpgradePurchased += OnUpgradePurchased;
            }
        }

        private void OnDisable()
        {
            if (EconomyManager.Instance != null)
                EconomyManager.Instance.UpgradePurchased -= OnUpgradePurchased;
        }

        public void RegisterScaleRigs(ScaleRig rig1, ScaleRig rig2, ScaleRig rig3 = null)
        {
            scaleRigs = new ScaleRig[5];
            scaleRigs[0] = rig1;
            scaleRigs[1] = rig2;
            scaleRigs[2] = rig3;
        }

        public void RegisterScaleRig(int scaleIndex1Based, ScaleRig rig)
        {
            int idx = scaleIndex1Based - 1;
            if (idx < 0) return;
            if (scaleRigs == null || scaleRigs.Length <= idx)
            {
                int newLen = Mathf.Max(5, idx + 1);
                var next = new ScaleRig[newLen];
                if (scaleRigs != null) Array.Copy(scaleRigs, next, scaleRigs.Length);
                scaleRigs = next;
            }
            scaleRigs[idx] = rig;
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
            _activeScaleIndex = Mathf.Clamp(scaleIndex1Based, 1, MaxRegisteredScaleIndex);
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
                EconomyManager.Instance?.ConfigureForScale(_activeScaleIndex, active.Config);
                PlayerOrganismController.Instance?.ConfigureForScale(_activeScaleIndex, active.Config, active.Obstacles, active.ObbObstacles);
                ResourceNodeManager.Instance?.ConfigureForScale(_activeScaleIndex, active.Config);
                AmbientEcosystemController.Instance?.ConfigureForScale(_activeScaleIndex, active.Config);
                PredatorManager.Instance?.ConfigureForScale(_activeScaleIndex, active.Config);
                OrbitalCameraRig.Instance?.ConfigureForScale(active.Config, snapImmediately: true);
                VolumeAtmosphereController.Instance?.SetScaleImmediate(active.Config);
                Primordia.Audio.PrimordiaAudio.Instance?.SetScaleAudioContext(_activeScaleIndex);
                EcosystemEventManager.Instance?.ResetForScale();
                if (active is Scale3MycorrhizalRig rig3Active)
                    rig3Active.ResetNetworkForScale();
            }

            ScaleChanged?.Invoke(_activeScaleIndex);
        }

        public void AdvanceToNextScale()
        {
            if (_isTransitioning) return;
            int nextScale = Mathf.Clamp(_activeScaleIndex + 1, 2, MaxRegisteredScaleIndex);
            if (nextScale == _activeScaleIndex) return;
            // Evaluar y registrar ramas maximizadas (0..6) antes de transicionar
            EconomyManager.Instance?.CaptureEraMaxedBranchesOnAscension(_activeScaleIndex);
            EconomyManager.Instance?.EvaluateAndRecordMasterySealForScale(_activeScaleIndex);
            TransitionToScale(nextScale);
        }

        public void TransitionToScale(int targetScaleIndex1Based)
        {
            targetScaleIndex1Based = Mathf.Clamp(targetScaleIndex1Based, 1, MaxRegisteredScaleIndex);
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
                toRig.SetTransitionScale(zoomingOut ? 3.8f : 0.08f);
            }

            if (toCfg != null)
            {
                if (toIdx > fromIdx)
                    EconomyManager.Instance?.ResetEraUpgradesForNewEra(toIdx);
                EconomyManager.Instance?.ConfigureForScale(toIdx, toCfg);
                OrbitalCameraRig.Instance?.ConfigureForScale(toCfg, snapImmediately: false);
                PlayerOrganismController.Instance?.ConfigureForScale(toIdx, toCfg, toRig != null ? toRig.Obstacles : null, toRig != null ? toRig.ObbObstacles : null);
                ScaleTransitionStarted?.Invoke(fromIdx, toIdx);
                ResourceNodeManager.Instance?.ConfigureForScale(toIdx, toCfg);
                AmbientEcosystemController.Instance?.ConfigureForScale(toIdx, toCfg);
                PredatorManager.Instance?.ConfigureForScale(toIdx, toCfg);
                Primordia.Audio.PrimordiaAudio.Instance?.SetScaleAudioContext(toIdx);
                EcosystemEventManager.Instance?.ResetForScale();
                if (toRig is Scale3MycorrhizalRig rig3Target)
                    rig3Target.ResetNetworkForScale();
            }

            float elapsed = 0f;
            float dur = Mathf.Max(1.0f, transitionDuration);

            while (elapsed < dur)
            {
                elapsed += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(elapsed / dur);
                float smooth = u * u * (3f - 2f * u);

                float fogBridge = Mathf.Sin(u * Mathf.PI);
                float fogSurge = fogBridge * 0.032f;

                if (zoomingOut)
                {
                    fromRig?.SetTransitionScale(Mathf.Lerp(1.0f, 0.04f, Mathf.Pow(smooth, 0.72f)));
                    toRig?.SetTransitionScale(Mathf.Lerp(3.8f, 1.0f, Mathf.Pow(smooth, 0.65f)));
                }
                else
                {
                    fromRig?.SetTransitionScale(Mathf.Lerp(1.0f, 3.8f, Mathf.Pow(smooth, 1.15f)));
                    toRig?.SetTransitionScale(Mathf.Lerp(0.04f, 1.0f, Mathf.Pow(smooth, 0.85f)));
                }

                float camZoomImpulse = zoomingOut
                    ? 1f + Mathf.Sin(u * Mathf.PI) * 0.45f
                    : 1f - Mathf.Sin(u * Mathf.PI) * 0.30f;
                float fovImpulse = Mathf.Sin(u * Mathf.PI) * (zoomingOut ? 14f : -8f);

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
                VolumeAtmosphereController.Instance?.SetScaleImmediate(toCfg);

            _isTransitioning = false;
            ScaleChanged?.Invoke(_activeScaleIndex);
            TransitionStateChanged?.Invoke(false);
        }

        private void OnUpgradePurchased(UpgradeBranchId id, int newLevel)
        {
            ActiveRig?.OnUpgradePurchased(id, newLevel);
        }
    }
}
