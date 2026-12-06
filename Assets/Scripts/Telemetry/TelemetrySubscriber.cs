using UnityEngine;

namespace MicroPlanet
{
    /// <summary>
    /// Subscribes to GameLoop events and AudioSynthesizer changes to drive Telemetry calls
    /// from one single bus subscriber.
    /// </summary>
    public class TelemetrySubscriber : MonoBehaviour
    {
        private RunState _lastState = (RunState)(-1);
        private float _pauseMusicVol;
        private float _pauseSfxVol;

        private void OnEnable()
        {
            BindEvents();
        }

        private void Start()
        {
            BindEvents();
            if (GameLoop.Instance != null && _lastState != GameLoop.Instance.State)
                OnStateChanged(GameLoop.Instance.State);
        }

        private void OnDisable()
        {
            if (GameLoop.Instance != null)
            {
                GameLoop.Instance.StateChanged -= OnStateChanged;
                GameLoop.Instance.BiomassCollected -= OnBiomassCollected;
                GameLoop.Instance.UpgradePurchased -= OnUpgradePurchased;
                GameLoop.Instance.Evolved -= OnEvolved;
            }
        }

        private void BindEvents()
        {
            if (GameLoop.Instance == null) return;
            GameLoop.Instance.StateChanged -= OnStateChanged;
            GameLoop.Instance.StateChanged += OnStateChanged;
            GameLoop.Instance.BiomassCollected -= OnBiomassCollected;
            GameLoop.Instance.BiomassCollected += OnBiomassCollected;
            GameLoop.Instance.UpgradePurchased -= OnUpgradePurchased;
            GameLoop.Instance.UpgradePurchased += OnUpgradePurchased;
            GameLoop.Instance.Evolved -= OnEvolved;
            GameLoop.Instance.Evolved += OnEvolved;
        }

        private void OnStateChanged(RunState state)
        {
            if (state == _lastState) return;
            RunState prev = _lastState;
            _lastState = state;

            switch (state)
            {
                case RunState.Ready:
                    Telemetry.OnTitleShown();
                    break;
                case RunState.Running:
                    if (prev == RunState.Paused)
                    {
                        EmitSettingsDiffIfChanged();
                        Telemetry.OnResumed();
                    }
                    else
                    {
                        Telemetry.OnRunStarted();
                    }
                    break;
                case RunState.Paused:
                    if (AudioSynthesizer.Instance != null)
                    {
                        _pauseMusicVol = AudioSynthesizer.Instance.MusicVolume;
                        _pauseSfxVol = AudioSynthesizer.Instance.SfxVolume;
                    }
                    Telemetry.OnPaused();
                    break;
                case RunState.Won:
                    Telemetry.OnRunEnded(true, GameLoop.Instance != null ? GameLoop.Instance.TotalBiomass : 0);
                    break;
                case RunState.Lost:
                    Telemetry.OnRunEnded(false, GameLoop.Instance != null ? GameLoop.Instance.TotalBiomass : 0);
                    break;
            }
        }

        private void OnBiomassCollected(int amount, Vector3 worldPos)
        {
            int bal = GameLoop.Instance != null ? GameLoop.Instance.Biomass : amount;
            Telemetry.TrackBiomassEarned(amount, bal);
        }

        private void OnUpgradePurchased(string upgradeName)
        {
            if (GameLoop.Instance == null) return;
            Telemetry.TrackUpgradeSpent(upgradeName, GameLoop.Instance.LastUpgradeCost, GameLoop.Instance.Biomass);
        }

        private void OnEvolved(int newStage)
        {
            Telemetry.OnEvolved(newStage);
        }

        private void EmitSettingsDiffIfChanged()
        {
            if (AudioSynthesizer.Instance == null) return;
            float curMus = AudioSynthesizer.Instance.MusicVolume;
            float curSfx = AudioSynthesizer.Instance.SfxVolume;
            if (!Mathf.Approximately(curMus, _pauseMusicVol))
                Telemetry.TrackSettingChanged("music_volume", curMus);
            if (!Mathf.Approximately(curSfx, _pauseSfxVol))
                Telemetry.TrackSettingChanged("sfx_volume", curSfx);
        }
    }
}
