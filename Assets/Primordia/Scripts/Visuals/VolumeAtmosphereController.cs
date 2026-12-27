using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Primordia.Economy;

namespace Primordia.Visuals
{
    /// <summary>
    /// Sincroniza el Global Volume URP (Bloom, DepthOfField macro dinamico, Vignette, ACES)
    /// y la niebla exponencial segun la escala activa, la simbiosis bioluminiscente
    /// y el puente volumetrico de Scale-Space Swapping.
    /// </summary>
    public class VolumeAtmosphereController : MonoBehaviour
    {
        public static VolumeAtmosphereController Instance { get; private set; }

        [SerializeField] private Volume globalVolume;
        [SerializeField] private Camera targetCamera;
        [SerializeField] private Light keyLight;

        private Bloom _bloom;
        private DepthOfField _dof;
        private Vignette _vignette;
        private ColorAdjustments _colorAdj;

        private ScriptableRendererFeature _ssaoFeature;
        private bool _ssaoCached;
        private bool _origSsaoActive = true;
        private bool _hasOrigSsaoState;

        private ScaleConfig _fromConfig;
        private ScaleConfig _toConfig;
        private float _blend = 1f;
        private float _transitionFogSurge;
        private float _tutorialIsolation01;
        private float _predatorTensionBlend;
        private bool _bloomUserEnabled = true;
        private float _bloomIntensityScale = 1f;

        public void SetBloomQualityOverride(bool enabled, float intensityScale)
        {
            _bloomUserEnabled = enabled;
            _bloomIntensityScale = Mathf.Clamp01(intensityScale);
            if (_toConfig != null)
            {
                float focusDist = OrbitalCameraRig.Instance != null ? OrbitalCameraRig.Instance.CurrentFocusDistance : 12.5f;
                ApplyAtmosphere(focusDist);
            }
        }

        private void Awake()
        {
            Instance = this;
            if (targetCamera == null)
                targetCamera = Camera.main;
            CacheOverrides();
        }

        private void OnDestroy()
        {
            if (_ssaoFeature != null && _hasOrigSsaoState)
                _ssaoFeature.SetActive(_origSsaoActive);
            if (Instance == this)
                Instance = null;
        }

        private void EnsureSsaoFeatureCached()
        {
            if (_ssaoCached) return;
            _ssaoCached = true;
            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset
                ?? QualitySettings.renderPipeline as UniversalRenderPipelineAsset
                ?? GraphicsSettings.defaultRenderPipeline as UniversalRenderPipelineAsset;
            if (urp == null) return;
            var field = typeof(UniversalRenderPipelineAsset).GetField("m_RendererDataList", BindingFlags.Instance | BindingFlags.NonPublic);
            if (field?.GetValue(urp) is ScriptableRendererData[] arr)
            {
                for (int i = 0; i < arr.Length; i++)
                {
                    if (arr[i] == null) continue;
                    var feats = arr[i].rendererFeatures;
                    for (int f = 0; f < feats.Count; f++)
                    {
                        if (feats[f] != null && feats[f].GetType().Name.Contains("AmbientOcclusion"))
                        {
                            _ssaoFeature = feats[f];
                            _origSsaoActive = _ssaoFeature.isActive;
                            _hasOrigSsaoState = true;
                            return;
                        }
                    }
                }
            }
        }

        public void BindReferences(Volume vol, Camera cam, Light dirLight)
        {
            globalVolume = vol;
            targetCamera = cam;
            keyLight = dirLight;
            if (Application.isPlaying)
                CacheOverrides();
        }

        private void CacheOverrides()
        {
            if (globalVolume == null)
                globalVolume = FindAnyObjectByType<Volume>();

            if (globalVolume == null)
                return;

            VolumeProfile prof = Application.isPlaying ? globalVolume.profile : globalVolume.sharedProfile;
            if (prof == null)
                return;

            prof.TryGet(out _bloom);
            prof.TryGet(out _dof);
            prof.TryGet(out _vignette);
            prof.TryGet(out _colorAdj);
        }

        public void SetScaleImmediate(ScaleConfig cfg)
        {
            if (cfg == null) return;
            _fromConfig = cfg;
            _toConfig = cfg;
            _blend = 1f;
            _transitionFogSurge = 0f;
            ApplyAtmosphere(0f);
        }

        public void SetTransitionState(ScaleConfig fromCfg, ScaleConfig toCfg, float progress, float fogBridgeSurge)
        {
            _fromConfig = fromCfg;
            _toConfig = toCfg;
            _blend = Mathf.Clamp01(progress);
            _transitionFogSurge = Mathf.Max(0f, fogBridgeSurge);
        }

        public void SetTutorialIsolation(float isolation01)
        {
            _tutorialIsolation01 = Mathf.Clamp01(isolation01);
            if (_toConfig != null)
            {
                float focusDist = OrbitalCameraRig.Instance != null ? OrbitalCameraRig.Instance.CurrentFocusDistance : 12.5f;
                ApplyAtmosphere(focusDist);
            }
        }

        private void LateUpdate()
        {
            float focusDist = OrbitalCameraRig.Instance != null ? OrbitalCameraRig.Instance.CurrentFocusDistance : 12.5f;
            ApplyAtmosphere(focusDist);
        }

        private void ApplyAtmosphere(float focusDist)
        {
            if (_toConfig == null) return;
            ScaleConfig a = _fromConfig != null ? _fromConfig : _toConfig;
            ScaleConfig b = _toConfig;

            Color bg = Color.Lerp(a.backgroundColor, b.backgroundColor, _blend);
            Color fogCol = Color.Lerp(a.fogColor, b.fogColor, _blend);
            float baseFogDensity = Mathf.Lerp(a.fogDensity, b.fogDensity, _blend);

            bool era3A = a.scaleIndex >= 3;
            bool era3B = b.scaleIndex >= 3;
            float t3 = Mathf.Lerp(era3A ? 1f : 0f, era3B ? 1f : 0f, _blend);

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            float tutorialFog = _tutorialIsolation01 * 0.068f;
            float restorationMult = (t3 > 0.01f && Primordia.Scales.Scale3MycorrhizalRig.Instance != null)
                ? Mathf.Lerp(1.0f, 0.68f, Primordia.Scales.Scale3MycorrhizalRig.Instance.ActiveNodeRatio * t3)
                : 1.0f;
            float borderFog = 0f;
            if (t3 > 0.01f && Primordia.Player.PlayerOrganismController.Instance != null)
                borderFog = Primordia.Scales.Scale3MycorrhizalRig.ComputeBorderFogFactor01(
                    Primordia.Player.PlayerOrganismController.Instance.transform.position) * t3;
            float borderFogMult = Mathf.Lerp(1.0f, 3.6f, borderFog);
            Color finalFogCol = Color.Lerp(fogCol, new Color(0.44f, 0.56f, 0.54f, 1f), borderFog * 0.65f);
            float targetPredTension = 0f;
            if (t3 > 0.01f && EconomyManager.Instance != null)
            {
                var e3Path = Primordia.Player.PlayerOrganismController.ResolveEra3Pathway(EconomyManager.Instance);
                if (e3Path == EvolutionBranch.Symbiotic && Primordia.Scales.Scale3MycorrhizalRig.Instance != null)
                {
                    float nodeRatio = Primordia.Scales.Scale3MycorrhizalRig.Instance.ActiveNodeRatio;
                    Color vitalCyanEmerald = new Color(0.12f, 0.34f, 0.33f, 1f);
                    finalFogCol = Color.Lerp(finalFogCol, vitalCyanEmerald, nodeRatio * t3 * 0.55f);
                }
                else if (e3Path == EvolutionBranch.Seismic && Primordia.Player.PlayerOrganismController.Instance != null)
                {
                    var pl = Primordia.Player.PlayerOrganismController.Instance;
                    if (pl.IsBloodFrenzyActiveDebug)
                        targetPredTension = 1.0f;
                    if (Primordia.Gameplay.PredatorManager.Instance != null
                        && Primordia.Gameplay.PredatorManager.Instance.TryGetNearestActiveLeviathanDistance(pl.transform.position, out float levDist, out _))
                    {
                        float prox = Mathf.Clamp01(Mathf.InverseLerp(44f, 14f, levDist));
                        targetPredTension = Mathf.Max(targetPredTension, prox * 0.85f);
                    }
                }
            }
            _predatorTensionBlend = Mathf.Lerp(_predatorTensionBlend, targetPredTension, 1f - Mathf.Exp(-3.5f * Time.unscaledDeltaTime));
            if (_predatorTensionBlend > 0.01f && t3 > 0.01f)
            {
                float tensionPulse = 0.84f + 0.16f * Mathf.Sin(Time.unscaledTime * 4.2f);
                finalFogCol = Color.Lerp(finalFogCol, new Color(0.28f, 0.12f, 0.13f, 1f), _predatorTensionBlend * tensionPulse * 0.22f * t3);
            }
            RenderSettings.fogColor = finalFogCol;
            RenderSettings.fogDensity = baseFogDensity * restorationMult * borderFogMult + _transitionFogSurge + tutorialFog;

            bool era2A = a.scaleIndex == 2;
            bool era2B = b.scaleIndex == 2;
            float t2 = Mathf.Lerp(era2A ? 1f : 0f, era2B ? 1f : 0f, _blend);

            RenderSettings.ambientMode = AmbientMode.Trilight;
            Color ambSky = Color.Lerp(a.ambientSky, b.ambientSky, _blend);
            Color ambEq = Color.Lerp(a.ambientEquator, b.ambientEquator, _blend);
            Color ambGr = Color.Lerp(a.ambientGround, b.ambientGround, _blend);
            if (t2 > 0.01f)
            {
                ambSky = Color.Lerp(ambSky, new Color(Mathf.Max(ambSky.r, 0.15f), Mathf.Max(ambSky.g, 0.25f), Mathf.Max(ambSky.b, 0.28f), 1f), t2);
                ambEq = Color.Lerp(ambEq, new Color(Mathf.Max(ambEq.r, 0.10f), Mathf.Max(ambEq.g, 0.16f), Mathf.Max(ambEq.b, 0.19f), 1f), t2);
                ambGr = Color.Lerp(ambGr, new Color(Mathf.Max(ambGr.r, 0.06f), Mathf.Max(ambGr.g, 0.09f), Mathf.Max(ambGr.b, 0.11f), 1f), t2);
            }
            if (t3 > 0.01f)
            {
                ambSky = Color.Lerp(ambSky, new Color(0.24f, 0.36f, 0.42f, 1f), t3);
                ambEq = Color.Lerp(ambEq, new Color(0.14f, 0.21f, 0.24f, 1f), t3);
                ambGr = Color.Lerp(ambGr, new Color(0.07f, 0.11f, 0.12f, 1f), t3);
            }
            RenderSettings.ambientSkyColor = ambSky;
            RenderSettings.ambientEquatorColor = ambEq;
            RenderSettings.ambientGroundColor = ambGr;

            if (Application.isPlaying)
            {
                EnsureSsaoFeatureCached();
                if (_ssaoFeature != null)
                {
                    bool wantSsao = t3 > 0.35f;
                    if (_ssaoFeature.isActive != wantSsao)
                        _ssaoFeature.SetActive(wantSsao);
                }
            }

            if (targetCamera != null)
            {
                targetCamera.clearFlags = CameraClearFlags.SolidColor;
                targetCamera.backgroundColor = bg;
            }

            float masteryRatio = EconomyManager.Instance != null ? EconomyManager.Instance.MasteryProgressNormalized : 0f;
            if (_bloom != null)
            {
                bool activeBloom = _bloomUserEnabled && _bloomIntensityScale > 0.01f;
                _bloom.active = activeBloom;
                if (activeBloom)
                {
                    _bloom.threshold.Override(Mathf.Lerp(1.25f, 1.08f, t3));
                    _bloom.clamp.Override(3.2f);
                    _bloom.scatter.Override(Mathf.Lerp(0.55f, 0.64f, t3));
                    float baseBloom = Mathf.Lerp(a.baseBloomIntensity, b.baseBloomIntensity, _blend);
                    float maxBloom = Mathf.Lerp(0.52f, 0.62f, t3);
                    float scaled = Mathf.Clamp(baseBloom + masteryRatio * 0.08f + t3 * 0.06f, 0.35f, maxBloom) * _bloomIntensityScale;
                    _bloom.intensity.Override(scaled);
                }
                else
                {
                    _bloom.intensity.Override(0f);
                }
            }

            if (_dof != null)
            {
                _dof.active = true;
                _dof.mode.Override(DepthOfFieldMode.Bokeh);
                _dof.focusDistance.Override(Mathf.Max(3.0f, focusDist));
                float aperture = Mathf.Lerp(a.dofAperture, b.dofAperture, _blend) + _transitionFogSurge * 18f;
                float focalLen = Mathf.Lerp(a.dofFocalLength, b.dofFocalLength, _blend);
                _dof.aperture.Override(Mathf.Clamp(aperture, 3.5f, 16f));
                _dof.focalLength.Override(focalLen);
            }

            if (_vignette != null)
            {
                _vignette.active = true;
                float tensionPulse = 0.84f + 0.16f * Mathf.Sin(Time.unscaledTime * 4.2f);
                float tensionVig = _predatorTensionBlend * tensionPulse * 0.11f * t3;
                _vignette.color.Override(Color.Lerp(Color.black, new Color(0.36f, 0.07f, 0.08f, 1f), _predatorTensionBlend * 0.72f * t3));
                _vignette.intensity.Override(0.28f + _transitionFogSurge * 0.4f + _tutorialIsolation01 * 0.18f + tensionVig);
            }

            if (_colorAdj != null)
            {
                _colorAdj.active = true;
                _colorAdj.contrast.Override(Mathf.Lerp(10f, 5.5f, t3));
            }

            if (keyLight != null)
            {
                if (targetCamera != null && t3 > 0.05f && targetCamera.farClipPlane < 320f)
                    targetCamera.farClipPlane = 320f;
                keyLight.color = Color.Lerp(new Color(0.65f, 0.88f, 0.96f, 1f), new Color(0.76f, 0.90f, 1.00f, 1f), t3);
                keyLight.intensity = Mathf.Lerp(1.08f + t2 * 0.18f, 2.35f, t3);
                keyLight.shadowStrength = Mathf.Lerp(0.45f, 0.76f, t3);
                if (t3 > 0.05f)
                    keyLight.shadows = LightShadows.Soft;
                keyLight.transform.rotation = Quaternion.Slerp(
                    Quaternion.Euler(52f, -34f, 0f),
                    Quaternion.Euler(27f, -64f, 0f),
                    t3);
                Shader.SetGlobalVector("_PrimordiaHeightFogParams", new Vector4(0.58f, 1.35f, 0.21f * t3, t3));
            }
            else
            {
                Shader.SetGlobalVector("_PrimordiaHeightFogParams", Vector4.zero);
            }
        }
    }
}
