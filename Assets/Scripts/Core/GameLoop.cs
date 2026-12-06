using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MicroPlanet
{
    public enum RunState
    {
        Ready,
        Running,
        Paused,
        Won,
        Lost
    }

    /// <summary>
    /// Single run-state and incremental progression owner for MicroPlanet.
    /// Cozy collector: no fail state during play (Win/Lose stay public for loop verification &amp; milestones).
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class GameLoop : MonoBehaviour
    {
        public static GameLoop Instance { get; private set; }

        [Header("Progression Tuning")]
        [SerializeField] private int baseEvolutionTarget = 25;
        [SerializeField] private int targetStageGoal = 3;

        public RunState State { get; private set; } = RunState.Ready;
        public int Biomass { get; private set; }
        public int TotalBiomass { get; private set; }
        public int StageBiomass { get; private set; }
        public int EvolutionStage { get; private set; } = 1;
        public int EvolutionTarget => baseEvolutionTarget * EvolutionStage;
        public int TargetStageGoal => targetStageGoal;
        public bool CanEvolve => StageBiomass >= EvolutionTarget;

        public int SpeedLevel { get; private set; }
        public int MagnetLevel { get; private set; }
        public int YieldLevel { get; private set; }
        public int LastUpgradeCost { get; private set; }

        public int SpeedCost => 8 + SpeedLevel * 7;
        public int MagnetCost => 10 + MagnetLevel * 8;
        public int YieldCost => 12 + YieldLevel * 10;

        public float MoveSpeedMultiplier => 1f + SpeedLevel * 0.18f;
        public float MagnetRadius => 1.6f + MagnetLevel * 1.1f;
        public int BonusYield => YieldLevel;

        public event Action<RunState> StateChanged;
        public event Action ProgressChanged;
        public event Action<int, Vector3> BiomassCollected;
        public event Action<string> UpgradePurchased;
        public event Action<int> Evolved;

        private void Awake()
        {
            Instance = this;
            Time.timeScale = 1f;
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        public void StartRun()
        {
            if (State == RunState.Ready || State == RunState.Paused)
            {
                Time.timeScale = 1f;
                SetState(RunState.Running);
            }
        }

        public void Pause()
        {
            if (State == RunState.Running)
            {
                Time.timeScale = 0f;
                SetState(RunState.Paused);
            }
        }

        public void Resume()
        {
            if (State == RunState.Paused)
            {
                Time.timeScale = 1f;
                SetState(RunState.Running);
            }
        }

        public void Win()
        {
            if (State == RunState.Running || State == RunState.Paused)
            {
                Time.timeScale = 1f;
                SetState(RunState.Won);
            }
        }

        public void Lose()
        {
            if (State == RunState.Running || State == RunState.Paused)
            {
                Time.timeScale = 1f;
                SetState(RunState.Lost);
            }
        }

        public void RestartRun()
        {
            Telemetry.OnBeforeSceneReload(State == RunState.Running || State == RunState.Paused ? "user_restart" : "user_return_title");
            Time.timeScale = 1f;
            Scene active = SceneManager.GetActiveScene();
            SceneManager.LoadScene(active.buildIndex);
        }

        public void ReturnToTitle()
        {
            Telemetry.OnBeforeSceneReload(State == RunState.Running || State == RunState.Paused ? "user_return_title" : "user_return_title");
            Time.timeScale = 1f;
            Scene active = SceneManager.GetActiveScene();
            SceneManager.LoadScene(active.buildIndex);
        }

        public void CollectBiomass(int baseAmount, Vector3 worldPos)
        {
            if (State != RunState.Running)
                return;

            int gained = Mathf.Max(1, baseAmount + BonusYield);
            Biomass += gained;
            TotalBiomass += gained;
            StageBiomass += gained;

            BiomassCollected?.Invoke(gained, worldPos);
            ProgressChanged?.Invoke();
        }

        public bool TryBuySpeed()
        {
            if (State != RunState.Running || Biomass < SpeedCost) return false;
            LastUpgradeCost = SpeedCost;
            Biomass -= LastUpgradeCost;
            SpeedLevel++;
            UpgradePurchased?.Invoke("speed");
            ProgressChanged?.Invoke();
            return true;
        }

        public bool TryBuyMagnet()
        {
            if (State != RunState.Running || Biomass < MagnetCost) return false;
            LastUpgradeCost = MagnetCost;
            Biomass -= LastUpgradeCost;
            MagnetLevel++;
            UpgradePurchased?.Invoke("magnet");
            ProgressChanged?.Invoke();
            return true;
        }

        public bool TryBuyYield()
        {
            if (State != RunState.Running || Biomass < YieldCost) return false;
            LastUpgradeCost = YieldCost;
            Biomass -= LastUpgradeCost;
            YieldLevel++;
            UpgradePurchased?.Invoke("yield");
            ProgressChanged?.Invoke();
            return true;
        }

        public bool TryEvolve()
        {
            if (State != RunState.Running || !CanEvolve) return false;

            StageBiomass -= EvolutionTarget;
            EvolutionStage++;
            Evolved?.Invoke(EvolutionStage);
            ProgressChanged?.Invoke();

            if (EvolutionStage >= targetStageGoal)
                Win();

            return true;
        }

        public void ApplyLoadedProgress(int totalBiomass, int evolutionStage, int speedLv, int magnetLv, int yieldLv)
        {
            TotalBiomass = Mathf.Max(0, totalBiomass);
            EvolutionStage = Mathf.Max(1, evolutionStage);
            SpeedLevel = Mathf.Max(0, speedLv);
            MagnetLevel = Mathf.Max(0, magnetLv);
            YieldLevel = Mathf.Max(0, yieldLv);
            ProgressChanged?.Invoke();
        }

        public void SetStageBiomassForTest(int value)
        {
            StageBiomass = Mathf.Max(0, value);
            ProgressChanged?.Invoke();
        }

        private void SetState(RunState next)
        {
            if (State == next) return;
            State = next;
            StateChanged?.Invoke(next);
        }
    }
}
