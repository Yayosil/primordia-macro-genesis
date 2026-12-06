using System.Globalization;
using Unity.Insights.Events;
using UnityEngine;

namespace MicroPlanet
{
    /// <summary>
    /// Centralized lifecycle &amp; telemetry helper owning the strict LIFO context stack
    /// (Session -> Play -> Attempt / Phase, plus Screens).
    /// </summary>
    public static class Telemetry
    {
        private static bool _configured;
        private static bool _sessionOpen;
        private static bool _playOpen;
        private static bool _attemptOpen;
        private static string _openPhaseId;
        private static bool _titleOpen;
        private static bool _hudOpen;
        private static bool _pauseOverlayOpen;
        private static bool _endOpen;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _configured = false;
            _sessionOpen = false;
            _playOpen = false;
            _attemptOpen = false;
            _openPhaseId = null;
            _titleOpen = false;
            _hudOpen = false;
            _pauseOverlayOpen = false;
            _endOpen = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Bootstrap()
        {
            if (_configured) return;
            _configured = true;

            Events.Configure()
                .WithSandbox(Debug.isDebugBuild || Application.isEditor)
                .Add(Collectors.Log())
                .Add(Collectors.GameTelemetry())
                .Apply();

#if UNITY_WEBGL && !UNITY_EDITOR
            Application.quitting -= HandleWebGLQuit;
            Application.quitting += HandleWebGLQuit;
#endif
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void FallbackSessionOpener()
        {
            EnsureSessionOpen();
        }

        public static void EnsureSessionOpen()
        {
            if (!_configured || _sessionOpen) return;
            _sessionOpen = true;
            Events.EnterSession();
        }

        public static void OnTitleShown()
        {
            if (!_configured) return;
            EnsureSessionOpen();

            if (_titleOpen) return;
            CloseGameplayStack(Outcome.Completed, null, 0);
            if (_endOpen)
            {
                Events.ExitScreen(Outcome.Completed);
                _endOpen = false;
            }
            Events.EnterScreen("scr_title", NavDirection.Replace, overlay: false);
            _titleOpen = true;
        }

        public static void OnRunStarted()
        {
            if (!_configured) return;
            EnsureSessionOpen();

            if (_titleOpen)
            {
                Events.ExitScreen(Outcome.Completed);
                _titleOpen = false;
            }
            if (_endOpen)
            {
                Events.ExitScreen(Outcome.Completed);
                _endOpen = false;
            }
            if (!_playOpen)
            {
                Events.EnterPlay("mode_cozy_collector");
                _playOpen = true;
            }
            if (!_hudOpen)
            {
                Events.EnterScreen("scr_hud", NavDirection.DrillIn, overlay: false);
                _hudOpen = true;
            }
            if (!_attemptOpen)
            {
                Events.EnterAttempt("node_micro_planet");
                _attemptOpen = true;
            }
            if (string.IsNullOrEmpty(_openPhaseId))
            {
                _openPhaseId = "phase_stage_1";
                Events.EnterPhase(_openPhaseId);
            }
        }

        public static void OnPaused()
        {
            if (!_configured || !_hudOpen || _pauseOverlayOpen) return;
            EnsureSessionOpen();
            Events.EnterScreen("scr_pause", NavDirection.DrillIn, overlay: true);
            _pauseOverlayOpen = true;
        }

        public static void OnResumed()
        {
            if (!_configured || !_pauseOverlayOpen) return;
            Events.ExitScreen(Outcome.Completed);
            _pauseOverlayOpen = false;
        }

        public static void OnEvolved(int newStage)
        {
            if (!_configured || !_attemptOpen) return;
            if (!string.IsNullOrEmpty(_openPhaseId))
            {
                Events.ExitPhase(Outcome.Completed);
                _openPhaseId = null;
            }
            if (newStage >= 1 && newStage <= 3 && GameLoop.Instance != null && GameLoop.Instance.State == RunState.Running)
            {
                _openPhaseId = $"phase_stage_{newStage}";
                Events.EnterPhase(_openPhaseId);
            }
        }

        public static void OnRunEnded(bool won, int totalBiomass)
        {
            if (!_configured) return;
            EnsureSessionOpen();

            Outcome outcome = won ? Outcome.Completed : Outcome.Failed;
            string reason = won ? null : "run_ended";
            CloseGameplayStack(outcome, reason, totalBiomass);

            if (!_endOpen)
            {
                Events.EnterScreen("scr_end", NavDirection.DrillIn, overlay: false);
                _endOpen = true;
            }
        }

        public static void OnBeforeSceneReload(string reason)
        {
            if (!_configured) return;

            if (_playOpen)
            {
                int score = GameLoop.Instance != null ? GameLoop.Instance.TotalBiomass : 0;
                CloseGameplayStack(Outcome.Abandoned, reason, score);
            }
            if (_endOpen)
            {
                Events.ExitScreen(Outcome.Completed);
                _endOpen = false;
            }
            if (_titleOpen)
            {
                Events.ExitScreen(Outcome.Completed);
                _titleOpen = false;
            }
        }

        public static void TrackBiomassEarned(int amount, int balanceAfter)
        {
            if (!_configured) return;
            EnsureSessionOpen();
            Events.SendResourceEarn("res_biomass", amount, balanceAfter: balanceAfter, reason: "spore_collect");
        }

        public static void TrackUpgradeSpent(string upgradeName, int cost, int balanceAfter)
        {
            if (!_configured) return;
            EnsureSessionOpen();
            Events.SendResourceSpend("res_biomass", cost, balanceAfter: balanceAfter, reason: "upgrade_" + upgradeName);
        }

        public static void TrackSettingChanged(string setting, float normalized)
        {
            if (!_configured) return;
            EnsureSessionOpen();
            Events.SendSettingsChanged(setting, normalized.ToString("F2", CultureInfo.InvariantCulture));
        }

        private static void CloseGameplayStack(Outcome outcome, string reason, int totalBiomass)
        {
            if (_pauseOverlayOpen)
            {
                Events.ExitScreen(Outcome.Completed);
                _pauseOverlayOpen = false;
            }
            if (!string.IsNullOrEmpty(_openPhaseId))
            {
                Events.ExitPhase(outcome, reason);
                _openPhaseId = null;
            }
            if (_attemptOpen)
            {
                Events.ExitAttempt(outcome, outcomeReason: reason, score: totalBiomass);
                _attemptOpen = false;
            }
            if (_hudOpen)
            {
                Events.ExitScreen(Outcome.Completed);
                _hudOpen = false;
            }
            if (_playOpen)
            {
                Events.ExitPlay(outcome, outcomeReason: reason);
                _playOpen = false;
            }
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        private static void HandleWebGLQuit()
        {
            if (!_configured || !_sessionOpen) return;
            OnBeforeSceneReload("run_ended");
            Events.ExitSession(Outcome.Quit);
            _sessionOpen = false;
        }
#endif
    }
}
