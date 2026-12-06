using Unity.Cinemachine;
using UnityEngine;

namespace MicroPlanet
{
    /// <summary>
    /// Controls the Title backdrop camera orbit and Cinemachine priority handoff to the gameplay follow rig.
    /// </summary>
    public class TitleCameraRig : MonoBehaviour
    {
        [SerializeField] private CinemachineCamera titleCamera;
        [SerializeField] private CinemachineCamera playCamera;
        [SerializeField] private Transform orbitPivot;
        [SerializeField] private float orbitSpeedDeg = 5f;

        public void Configure(CinemachineCamera titleCam, CinemachineCamera playCam, Transform pivot)
        {
            titleCamera = titleCam;
            playCamera = playCam;
            orbitPivot = pivot;
        }

        private void OnEnable()
        {
            if (GameLoop.Instance != null)
                GameLoop.Instance.StateChanged += OnStateChanged;
        }

        private void OnDisable()
        {
            if (GameLoop.Instance != null)
                GameLoop.Instance.StateChanged -= OnStateChanged;
        }

        private void Start()
        {
            if (GameLoop.Instance != null)
            {
                GameLoop.Instance.StateChanged -= OnStateChanged;
                GameLoop.Instance.StateChanged += OnStateChanged;
                OnStateChanged(GameLoop.Instance.State);
            }
        }

        private void Update()
        {
            if (orbitPivot == null) return;
            if (GameLoop.Instance == null || GameLoop.Instance.State == RunState.Ready)
            {
                orbitPivot.Rotate(Vector3.up, orbitSpeedDeg * Time.unscaledDeltaTime, Space.World);
            }
        }

        private void OnStateChanged(RunState state)
        {
            bool showTitle = state == RunState.Ready;
            if (titleCamera != null) titleCamera.Priority = showTitle ? 20 : 5;
            if (playCamera != null) playCamera.Priority = showTitle ? 10 : 20;
        }
    }
}
