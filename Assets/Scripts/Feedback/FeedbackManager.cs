using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Pool;
using UnityEngine.UI;

namespace MicroPlanet
{
    /// <summary>
    /// Pooled VFX (pickup burst, milestone confetti, ambient drifting motes), floating "+N" text,
    /// hero scale-pop, and full worked Evolution milestone celebration.
    /// </summary>
    public class FeedbackManager : MonoBehaviour
    {
        public static FeedbackManager Instance { get; private set; }

        [Header("Milestone UI")]
        [SerializeField] private Image flashOverlay;
        [SerializeField] private RectTransform milestoneBanner;
        [SerializeField] private TextMeshProUGUI milestoneText;

        private ParticleSystem _pickupBurstPs;
        private ParticleSystem _confettiPs;
        private ParticleSystem _ambientMotesPs;
        private ObjectPool<TextMeshPro> _floatingTextPool;
        private Material _particleMat;
        private Coroutine _milestoneRoutine;

        public int PickupParticleCount => _pickupBurstPs != null ? _pickupBurstPs.particleCount : 0;
        public int ConfettiParticleCount => _confettiPs != null ? _confettiPs.particleCount : 0;
        public int ActiveFloatingTextCount { get; private set; }

        public void BindMilestoneUI(Image flash, RectTransform banner, TextMeshProUGUI label)
        {
            flashOverlay = flash;
            milestoneBanner = banner;
            milestoneText = label;
            if (flashOverlay != null)
            {
                Color c = Palette.Accent;
                c.a = 0f;
                flashOverlay.color = c;
                flashOverlay.raycastTarget = false;
            }
            if (milestoneBanner != null)
                milestoneBanner.localScale = Vector3.zero;
        }

        private void Awake()
        {
            Instance = this;
            Shader sprShader = Shader.Find("Sprites/Default");
            _particleMat = new Material(sprShader != null ? sprShader : Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            _particleMat.mainTexture = CreateSoftCircleTexture(32);
            _particleMat.color = Palette.TextPrimary;

            _pickupBurstPs = CreatePickupBurstSystem();
            _confettiPs = CreateConfettiSystem();
            _ambientMotesPs = CreateAmbientMotesSystem();

            _floatingTextPool = new ObjectPool<TextMeshPro>(
                createFunc: CreateFloatingText,
                actionOnGet: tmp => { tmp.gameObject.SetActive(true); ActiveFloatingTextCount++; },
                actionOnRelease: tmp => { tmp.gameObject.SetActive(false); ActiveFloatingTextCount = Mathf.Max(0, ActiveFloatingTextCount - 1); },
                actionOnDestroy: tmp => { if (tmp != null) Destroy(tmp.gameObject); },
                collectionCheck: false,
                defaultCapacity: 8,
                maxSize: 20);
        }

        private void OnEnable()
        {
            BindEvents();
        }

        private void Start()
        {
            BindEvents();
        }

        private void BindEvents()
        {
            if (GameLoop.Instance == null) return;
            GameLoop.Instance.BiomassCollected -= OnBiomassCollected;
            GameLoop.Instance.BiomassCollected += OnBiomassCollected;
            GameLoop.Instance.Evolved -= OnEvolved;
            GameLoop.Instance.Evolved += OnEvolved;
            GameLoop.Instance.UpgradePurchased -= OnUpgradePurchased;
            GameLoop.Instance.UpgradePurchased += OnUpgradePurchased;
        }

        private void OnDisable()
        {
            if (GameLoop.Instance != null)
            {
                GameLoop.Instance.BiomassCollected -= OnBiomassCollected;
                GameLoop.Instance.Evolved -= OnEvolved;
                GameLoop.Instance.UpgradePurchased -= OnUpgradePurchased;
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        private void OnBiomassCollected(int amount, Vector3 worldPos)
        {
            TriggerPickupFeedback(amount, worldPos);
        }

        private void OnUpgradePurchased(string upgradeName)
        {
            if (AudioSynthesizer.Instance != null)
                AudioSynthesizer.Instance.PlayUpgrade();
            if (MicrobeController.Instance != null)
            {
                var motion = MicrobeController.Instance.GetComponent<MicrobeMotion>();
                if (motion != null) motion.TriggerPickupPop();
            }
        }

        private void OnEvolved(int newStage)
        {
            TriggerMilestoneCelebration($"EVOLVED · STAGE {newStage}");
        }

        public void TriggerPickupFeedback(int amount, Vector3 worldPos)
        {
            if (MicrobeController.Instance != null)
            {
                var motion = MicrobeController.Instance.GetComponent<MicrobeMotion>();
                if (motion != null) motion.TriggerPickupPop();
            }

            if (_pickupBurstPs != null)
            {
                _pickupBurstPs.transform.position = worldPos + Vector3.up * 0.25f;
                _pickupBurstPs.Emit(10);
            }

            if (AudioSynthesizer.Instance != null)
                AudioSynthesizer.Instance.PlayPickup(worldPos);

            StartCoroutine(ShowFloatingTextRoutine($"+{amount}", worldPos + Vector3.up * 0.65f));
        }

        public void TriggerMilestoneCelebration(string message)
        {
            if (_milestoneRoutine != null)
                StopCoroutine(_milestoneRoutine);
            _milestoneRoutine = StartCoroutine(MilestoneRoutine(message));
        }

        private IEnumerator MilestoneRoutine(string message)
        {
            // 0 ms: Flash overlay + 3-note ascending sting
            if (AudioSynthesizer.Instance != null)
                AudioSynthesizer.Instance.PlayMilestone();

            if (flashOverlay != null)
                StartCoroutine(Ease.Tween(0.12f, u =>
                {
                    Color c = Palette.Accent;
                    c.a = Mathf.Lerp(0.55f, 0f, u);
                    flashOverlay.color = c;
                }, Ease.OutCubic, unscaled: true));

            yield return new WaitForSecondsRealtime(0.05f);

            // 50 ms: Confetti burst + Banner OutBack
            if (_confettiPs != null)
            {
                Vector3 origin = MicrobeController.Instance != null ? MicrobeController.Instance.transform.position : Vector3.zero;
                _confettiPs.transform.position = origin + Vector3.up * 0.6f;
                _confettiPs.Emit(40);
            }

            if (milestoneBanner != null && milestoneText != null)
            {
                milestoneText.text = message;
                yield return Ease.Tween(0.35f, u =>
                {
                    milestoneBanner.localScale = Vector3.one * u;
                }, Ease.OutBack, unscaled: true);

                yield return new WaitForSecondsRealtime(1.1f);

                yield return Ease.Tween(0.20f, u =>
                {
                    milestoneBanner.localScale = Vector3.one * (1f - u);
                }, Ease.OutCubic, unscaled: true);
            }
        }

        private IEnumerator ShowFloatingTextRoutine(string text, Vector3 startPos)
        {
            TextMeshPro tmp = _floatingTextPool.Get();
            tmp.text = text;
            tmp.color = Palette.AccentBright;
            tmp.transform.position = startPos;

            Camera cam = Camera.main;
            const float duration = 0.6f;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float u = Mathf.Clamp01(elapsed / duration);
                tmp.transform.position = startPos + Vector3.up * (0.85f * Ease.OutCubic(u));
                if (cam != null)
                    tmp.transform.rotation = cam.transform.rotation;

                Color c = Palette.AccentBright;
                c.a = 1f - u * u;
                tmp.color = c;
                yield return null;
            }

            _floatingTextPool.Release(tmp);
        }

        private TextMeshPro CreateFloatingText()
        {
            GameObject go = new GameObject("FloatingPopup");
            go.transform.SetParent(transform, false);
            TextMeshPro tmp = go.AddComponent<TextMeshPro>();
            tmp.fontSize = 4.5f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Palette.AccentBright;
            tmp.outlineWidth = 0.2f;
            tmp.outlineColor = Palette.ShadowDark;
            tmp.raycastTarget = false;
            return tmp;
        }

        private ParticleSystem CreatePickupBurstSystem()
        {
            GameObject go = new GameObject("VFX_PickupBurst");
            go.transform.SetParent(transform, false);
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.6f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.32f, 0.55f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.0f, 3.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.22f);
            main.gravityModifier = 0.45f;
            main.startColor = Palette.Accent;

            var emission = ps.emission;
            emission.enabled = false;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.2f;

            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));

            var col = ps.colorOverLifetime;
            col.enabled = true;
            Gradient grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Palette.AccentBright, 0f), new GradientColorKey(Palette.EnergyCyan, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = _particleMat;
            return ps;
        }

        private ParticleSystem CreateConfettiSystem()
        {
            GameObject go = new GameObject("VFX_MilestoneConfetti");
            go.transform.SetParent(transform, false);
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 1.4f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.3f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(4.0f, 7.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.16f, 0.30f);
            main.gravityModifier = 0.85f;
            main.startColor = new ParticleSystem.MinMaxGradient(Palette.Accent, Palette.EnergyCyan);

            var emission = ps.emission;
            emission.enabled = false;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 32f;
            shape.radius = 0.35f;
            shape.rotation = new Vector3(-90f, 0f, 0f);

            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));

            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = _particleMat;
            return ps;
        }

        private ParticleSystem CreateAmbientMotesSystem()
        {
            GameObject go = new GameObject("VFX_AmbientMotes");
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(0f, 2.2f, 0f);
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = true;
            main.loop = true;
            main.maxParticles = 24;
            main.startLifetime = new ParticleSystem.MinMaxCurve(4.0f, 7.0f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.55f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.10f, 0.18f);
            Color moteColor = Palette.AccentBright;
            moteColor.a = 0.55f;
            main.startColor = moteColor;

            var emission = ps.emission;
            emission.rateOverTime = 4.5f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(24f, 3.5f, 24f);

            var col = ps.colorOverLifetime;
            col.enabled = true;
            Gradient grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Palette.AccentBright, 0f), new GradientColorKey(Palette.EnergyCyan, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.65f, 0.35f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = _particleMat;
            ps.Play();
            return ps;
        }

        private static Texture2D CreateSoftCircleTexture(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - r);
                    a = a * a;
                    Color c = Palette.TextPrimary;
                    c.a = a;
                    tex.SetPixel(x, y, c);
                }
            }
            tex.Apply();
            return tex;
        }
    }
}
