using System;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Leaderboards;
using UnityEngine;

namespace MicroPlanet
{
    [Serializable]
    public class MicroPlanetSaveData
    {
        public int totalBiomass;
        public int evolutionStage = 1;
        public int speedLevel;
        public int magnetLevel;
        public int yieldLevel;
        public float musicVolume = 0.65f;
        public float sfxVolume = 0.85f;
    }

    /// <summary>
    /// Live Floor: verifies anonymous identity probe, gates features on Remote Config `liveops_enabled`
    /// (with periodic re-fetch), persists progress via Cloud Save, and submits/reads leaderboard rank.
    /// </summary>
    public class LiveFloorManager : MonoBehaviour
    {
        public static LiveFloorManager Instance { get; private set; }

        private const string LeaderboardId = "microplanet_biomass";
        private const float RefetchIntervalSeconds = 60f;

        private bool _identityReady;
        private bool _liveOpsEnabled = true;
        private float _nextRefetchTime;

        public bool IdentityReady => _identityReady;
        public bool LiveOpsEnabled => _liveOpsEnabled;
        public string PlayerId { get; private set; } = string.Empty;
        public string LastRankDisplay { get; private set; } = "Rank: connecting...";

        public event Action<string> RankUpdated;

        private void Awake()
        {
            Instance = this;
        }

        private void OnEnable()
        {
            if (GameLoop.Instance != null)
            {
                GameLoop.Instance.Evolved += OnEvolved;
                GameLoop.Instance.StateChanged += OnStateChanged;
            }
        }

        private void OnDisable()
        {
            if (GameLoop.Instance != null)
            {
                GameLoop.Instance.Evolved -= OnEvolved;
                GameLoop.Instance.StateChanged -= OnStateChanged;
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        private async void Start()
        {
            if (GameLoop.Instance != null)
            {
                GameLoop.Instance.Evolved -= OnEvolved;
                GameLoop.Instance.Evolved += OnEvolved;
                GameLoop.Instance.StateChanged -= OnStateChanged;
                GameLoop.Instance.StateChanged += OnStateChanged;
            }
            await InitializeLiveFloorAsync();
        }

        private async void Update()
        {
            if (_identityReady && Time.unscaledTime >= _nextRefetchTime)
            {
                _nextRefetchTime = Time.unscaledTime + RefetchIntervalSeconds;
                await RefreshLiveOpsFlagAsync();
            }
        }

        private async void OnApplicationFocus(bool hasFocus)
        {
            if (hasFocus && _identityReady)
            {
                await RefreshLiveOpsFlagAsync();
            }
        }

        private async void OnApplicationQuit()
        {
            if (_identityReady && _liveOpsEnabled)
            {
                await SaveProgressAsync();
            }
        }

        private async Task InitializeLiveFloorAsync()
        {
            bool signedIn = await PlayerAuthentication.SignedIn;
            _identityReady = signedIn
                && UnityServices.State == ServicesInitializationState.Initialized
                && AuthenticationService.Instance.IsSignedIn
                && !string.IsNullOrEmpty(AuthenticationService.Instance.PlayerId);

            if (!_identityReady)
            {
                LastRankDisplay = "Rank: offline (sign-in unavailable)";
                RankUpdated?.Invoke(LastRankDisplay);
                return;
            }

            PlayerId = AuthenticationService.Instance.PlayerId;
            _nextRefetchTime = Time.unscaledTime + RefetchIntervalSeconds;

            await RefreshLiveOpsFlagAsync();
            if (!_liveOpsEnabled)
            {
                LastRankDisplay = "Rank: paused by LiveOps";
                RankUpdated?.Invoke(LastRankDisplay);
                return;
            }

            MicroPlanetSaveData loaded = await PlayerSave.LoadAsync<MicroPlanetSaveData>(null);
            if (loaded != null && AudioSynthesizer.Instance != null)
            {
                AudioSynthesizer.Instance.SetMusicVolume(loaded.musicVolume);
                AudioSynthesizer.Instance.SetSfxVolume(loaded.sfxVolume);
            }
            LastRankDisplay = "Rank: ready (submit on evolution)";
            RankUpdated?.Invoke(LastRankDisplay);
        }

        public async Task<bool> RefreshLiveOpsFlagAsync()
        {
            _liveOpsEnabled = await LiveOps.IsEnabledAsync();
            return _liveOpsEnabled;
        }

        private async void OnEvolved(int newStage)
        {
            await SaveProgressAsync();
            if (GameLoop.Instance != null && GameLoop.Instance.State == RunState.Running)
                await SubmitScoreAndFetchRankAsync();
        }

        private async void OnStateChanged(RunState state)
        {
            if (state == RunState.Won || state == RunState.Lost)
            {
                await SaveProgressAsync();
                await SubmitScoreAndFetchRankAsync();
            }
        }

        public async Task<bool> SaveProgressAsync()
        {
            if (!_identityReady || !_liveOpsEnabled || GameLoop.Instance == null)
                return false;

            var data = new MicroPlanetSaveData
            {
                totalBiomass = GameLoop.Instance.TotalBiomass,
                evolutionStage = GameLoop.Instance.EvolutionStage,
                speedLevel = GameLoop.Instance.SpeedLevel,
                magnetLevel = GameLoop.Instance.MagnetLevel,
                yieldLevel = GameLoop.Instance.YieldLevel,
                musicVolume = AudioSynthesizer.Instance != null ? AudioSynthesizer.Instance.MusicVolume : 0.65f,
                sfxVolume = AudioSynthesizer.Instance != null ? AudioSynthesizer.Instance.SfxVolume : 0.85f
            };
            return await PlayerSave.SaveAsync(data);
        }

        public async Task SubmitScoreAndFetchRankAsync()
        {
            if (!_identityReady || !_liveOpsEnabled || GameLoop.Instance == null)
            {
                LastRankDisplay = _liveOpsEnabled ? "Rank: offline" : "Rank: disabled via LiveOps";
                RankUpdated?.Invoke(LastRankDisplay);
                return;
            }

            try
            {
                int score = Mathf.Max(0, GameLoop.Instance.TotalBiomass);
                Telemetry.EnsureSessionOpen();
                Unity.Insights.Events.Events.SendPostScore(score: score, node: "node_micro_planet", board: LeaderboardId);
                var entry = await LeaderboardsService.Instance.AddPlayerScoreAsync(LeaderboardId, score);
                var playerScore = await LeaderboardsService.Instance.GetPlayerScoreAsync(LeaderboardId);
                int displayRank = (playerScore != null ? playerScore.Rank : entry.Rank) + 1;
                LastRankDisplay = $"Cloud Rank: #{displayRank} ({score} Biomass)";
            }
            catch (Exception)
            {
                LastRankDisplay = "Rank: unavailable (deploy leaderboard in Dashboard)";
            }

            RankUpdated?.Invoke(LastRankDisplay);
        }
    }
}
