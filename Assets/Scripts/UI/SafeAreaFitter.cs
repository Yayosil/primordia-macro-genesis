using UnityEngine;

namespace MicroPlanet
{
    /// <summary>
    /// Keeps HUD and menu panels inside Screen.safeArea, with a public ApplySafeArea(Rect) method for testing.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public class SafeAreaFitter : MonoBehaviour
    {
        private RectTransform _rect;
        private Rect _lastApplied;

        private void Awake()
        {
            _rect = GetComponent<RectTransform>();
            ApplySafeArea(Screen.safeArea);
        }

        private void Update()
        {
            if (Screen.safeArea != _lastApplied)
                ApplySafeArea(Screen.safeArea);
        }

        public void ApplySafeArea(Rect safeArea)
        {
            if (_rect == null) _rect = GetComponent<RectTransform>();
            _lastApplied = safeArea;

            float w = Mathf.Max(1f, Screen.width);
            float h = Mathf.Max(1f, Screen.height);

            Vector2 anchorMin = new Vector2(safeArea.x / w, safeArea.y / h);
            Vector2 anchorMax = new Vector2((safeArea.x + safeArea.width) / w, (safeArea.y + safeArea.height) / h);

            _rect.anchorMin = anchorMin;
            _rect.anchorMax = anchorMax;
            _rect.offsetMin = Vector2.zero;
            _rect.offsetMax = Vector2.zero;
        }
    }
}
