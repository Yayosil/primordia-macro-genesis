using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Primordia.Audio;
using Primordia.Economy;
using Primordia.Scales;
using Primordia.Visuals;

namespace Primordia.Core
{
    public enum PrimordiaMode
    {
        Title = 0,
        Playing = 1,
        Paused = 2
    }

    /// <summary>
    /// Controlador principal 100% PC de PRIMORDIA: Macro-Genesis.
    /// Gestiona estados (Titulo vivo -> Simulacion -> Pausa ESC), clic izquierdo para Pulso Quimico 3D
    /// y atajos [1]/[2] de inspeccion escalar.
    /// </summary>
    [DefaultExecutionOrder(-90)]
    public class PrimordiaGameController : MonoBehaviour
    {
        public static PrimordiaGameController Instance { get; private set; }

        [SerializeField] private Camera mainCamera;

        public PrimordiaMode Mode { get; private set; } = PrimordiaMode.Title;

        public event Action<PrimordiaMode> ModeChanged;

        private void Awake()
        {
            Instance = this;
            Time.timeScale = 1f;
            if (mainCamera == null)
                mainCamera = Camera.main;
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        private void Update()
        {
            if (mainCamera == null)
                mainCamera = Camera.main;

            HandleKeyboardShortcuts();

            if (Mode != PrimordiaMode.Playing)
                return;

            EconomyManager.Instance?.Tick(Time.deltaTime);
            HandleLeftClickPulse();
        }

        public void BeginGenesis()
        {
            if (Mode != PrimordiaMode.Title) return;
            Time.timeScale = 1f;
            Mode = PrimordiaMode.Playing;
            PrimordiaAudio.Instance?.PlayMutationChord();
            ModeChanged?.Invoke(Mode);
        }

        public void TogglePause()
        {
            if (Mode == PrimordiaMode.Playing)
            {
                Mode = PrimordiaMode.Paused;
                Time.timeScale = 0f;
                ModeChanged?.Invoke(Mode);
            }
            else if (Mode == PrimordiaMode.Paused)
            {
                Mode = PrimordiaMode.Playing;
                Time.timeScale = 1f;
                ModeChanged?.Invoke(Mode);
            }
        }

        public void RestartSimulation()
        {
            Time.timeScale = 1f;
            Scene active = SceneManager.GetActiveScene();
            SceneManager.LoadScene(active.buildIndex);
        }

        public void TriggerScaleExpansion()
        {
            if (Mode != PrimordiaMode.Playing) return;
            if (ScaleSpaceManager.Instance == null || EconomyManager.Instance == null) return;
            if (!EconomyManager.Instance.CanExpandScale) return;

            ScaleSpaceManager.Instance.TransitionToScale(2);
            PrimordiaAudio.Instance?.PlayScaleExpansion();
        }

        public void InspectScale(int scaleIndex)
        {
            if (ScaleSpaceManager.Instance == null) return;
            ScaleSpaceManager.Instance.TransitionToScale(scaleIndex);
            PrimordiaAudio.Instance?.PlayScaleExpansion();
        }

        private void HandleKeyboardShortcuts()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null) return;

            if (kb.escapeKey.wasPressedThisFrame && (Mode == PrimordiaMode.Playing || Mode == PrimordiaMode.Paused))
            {
                TogglePause();
                return;
            }

            // Atajos [1] y [2] para inspeccion rapida del Director en Play Mode
            if (Mode == PrimordiaMode.Playing)
            {
                if (kb.digit1Key.wasPressedThisFrame)
                    InspectScale(1);
                else if (kb.digit2Key.wasPressedThisFrame)
                    InspectScale(2);
            }
        }

        private void HandleLeftClickPulse()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null || !mouse.leftButton.wasPressedThisFrame)
                return;

            // No disparar pulso 3D cuando el cursor hace clic sobre paneles de UI
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
                return;

            if (mainCamera == null || ScaleSpaceManager.Instance == null)
                return;

            ScaleRig activeRig = ScaleSpaceManager.Instance.ActiveRig;
            if (activeRig == null)
                return;

            Vector2 mousePos = mouse.position.ReadValue();
            Ray ray = mainCamera.ScreenPointToRay(mousePos);

            Collider targetCollider = activeRig.PulseSurfaceCollider;
            Vector3 hitPoint;
            if (targetCollider != null && targetCollider.Raycast(ray, out RaycastHit hit, 250f))
            {
                hitPoint = hit.point;
            }
            else if (Physics.Raycast(ray, out RaycastHit anyHit, 250f))
            {
                hitPoint = anyHit.point;
            }
            else
            {
                Plane fallbackPlane = new Plane(Vector3.up, Vector3.zero);
                if (!fallbackPlane.Raycast(ray, out float enter))
                    return;
                hitPoint = ray.GetPoint(enter);
            }

            EconomyManager.Instance?.TriggerChemicalPulse(hitPoint);
            activeRig.ReceiveChemicalPulse(hitPoint);
            ShockwavePulseEffect.Instance?.SpawnPulse(hitPoint, EconomyManager.Instance != null ? EconomyManager.Instance.BioluminescenceFactor : 0.25f);
            PrimordiaAudio.Instance?.PlayLiquidPulse();
        }
    }
}
