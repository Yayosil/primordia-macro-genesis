using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Primordia.Audio;
using Primordia.Gameplay;
using Primordia.Visuals;

namespace Primordia.Core
{
    public enum QualityPreset
    {
        Low = 0,
        Medium = 1,
        High = 2
    }

    public enum DisplayScreenMode
    {
        ExclusiveFullScreen = 0,
        FullScreenWindow = 1,
        Windowed = 2
    }

    [Serializable]
    public class GraphicsSettingsData
    {
        public int settingsVersion = 2;
        public bool vSyncEnabled = false;
        public int fpsLimit = 90;
        public QualityPreset qualityPreset = QualityPreset.High;
        public float renderScale = 1.0f;
        public bool bloomEnabled = true;
        public bool ambientFxHigh = true;
        public bool showFpsCounter = false;
        public DisplayScreenMode screenMode = DisplayScreenMode.FullScreenWindow;
        public int resolutionWidth = 0;
        public int resolutionHeight = 0;
        public float masterVolume = 1.0f;
        public float ambientVolume = 0.58f;
        public float sfxVolume = 0.80f;
        public bool audioMuted = false;
        public string languageCode = "es";
    }

    /// <summary>
    /// Gestor persistente de ajustes gráficos y limitación de FPS (independiente de primoria_save.json).
    /// Resuelve uso 100% de GPU por framerate sin tope, respeta VSync, aplica tope suave 60 FPS en menús
    /// y restaura el asset URP original al salir de Play Mode en Editor.
    /// </summary>
    public sealed class GraphicsSettingsManager : MonoBehaviour
    {
        public static GraphicsSettingsManager Instance { get; private set; }

        public struct ResolutionOption
        {
            public int width;
            public int height;
            public RefreshRate refreshRate;
        }

        private const string SettingsFileName = "primordia_settings.json";
        public static readonly int[] FpsOptions = { 30, 60, 90, 120, 144, -1 };
        public static readonly float[] RenderScaleOptions = { 0.70f, 0.80f, 0.90f, 1.00f };

        private GraphicsSettingsData _data = new GraphicsSettingsData();
        private readonly List<ResolutionOption> _resolutions = new List<ResolutionOption>(16);

        private bool _urpSnapshotCaptured;
        private UniversalRenderPipelineAsset _snapAsset;
        private float _snapRenderScale = 1f;
        private int _snapMsaa = 4;
        private float _snapShadowDistance = 85f;
        private int _effectiveTargetFps = -1;

        public event Action SettingsChanged;

        public GraphicsSettingsData Current => _data;
        public QualityPreset Preset => _data.qualityPreset;
        public bool VSyncEnabled => _data.vSyncEnabled;
        public int FpsLimit => _data.fpsLimit;
        public int EffectiveTargetFps => _effectiveTargetFps;
        public float RenderScale => _data.renderScale;
        public bool BloomEnabled => _data.bloomEnabled;
        public bool AmbientFxHigh => _data.ambientFxHigh;
        public bool ShowFpsCounter => _data.showFpsCounter;
        public DisplayScreenMode ScreenMode => _data.screenMode;
        public float MasterVolume => _data.masterVolume;
        public float AmbientVolume => _data.ambientVolume;
        public float SfxVolume => _data.sfxVolume;
        public bool AudioMuted => _data.audioMuted;
        public string LanguageCode => string.IsNullOrEmpty(_data.languageCode) ? "es" : _data.languageCode;
        public IReadOnlyList<ResolutionOption> AvailableResolutions => _resolutions;

        public static string SettingsPath => Path.Combine(Application.persistentDataPath, SettingsFileName);

        public static GraphicsSettingsManager EnsureInitialized(GameObject host)
        {
            if (Instance != null)
                return Instance;

            if (host == null)
                return null;

            GraphicsSettingsManager existing = host.GetComponent<GraphicsSettingsManager>();
            if (existing == null)
                existing = host.AddComponent<GraphicsSettingsManager>();
            return existing;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }

            Instance = this;
            CacheAvailableResolutions();
            LoadOrCreateDefaults();
            LocalizationManager.Initialize(_data.languageCode);
            _data.languageCode = LocalizationManager.ActiveLanguageCode;
            ApplyAll(applyDisplayMode: !Application.isEditor);
        }

        private void OnEnable()
        {
            if (PrimordiaGameController.Instance != null)
            {
                PrimordiaGameController.Instance.ModeChanged -= OnGameModeChanged;
                PrimordiaGameController.Instance.ModeChanged += OnGameModeChanged;
            }
#if UNITY_EDITOR
            UnityEditor.EditorApplication.playModeStateChanged -= OnEditorPlayModeChanged;
            UnityEditor.EditorApplication.playModeStateChanged += OnEditorPlayModeChanged;
#endif
        }

        private void Start()
        {
            if (PrimordiaGameController.Instance != null)
            {
                PrimordiaGameController.Instance.ModeChanged -= OnGameModeChanged;
                PrimordiaGameController.Instance.ModeChanged += OnGameModeChanged;
            }
            ApplyAllToSceneControllers();
        }

        private void OnDisable()
        {
            if (PrimordiaGameController.Instance != null)
                PrimordiaGameController.Instance.ModeChanged -= OnGameModeChanged;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.playModeStateChanged -= OnEditorPlayModeChanged;
#endif
        }

        private void OnApplicationQuit()
        {
            RestoreUrpAssetSnapshot();
        }

        private void OnDestroy()
        {
            RestoreUrpAssetSnapshot();
            if (Instance == this)
                Instance = null;
        }

#if UNITY_EDITOR
        private void OnEditorPlayModeChanged(UnityEditor.PlayModeStateChange state)
        {
            if (state == UnityEditor.PlayModeStateChange.ExitingPlayMode)
                RestoreUrpAssetSnapshot();
        }
#endif

        public void LoadOrCreateDefaults()
        {
            bool loaded = false;
            try
            {
                string path = SettingsPath;
                if (File.Exists(path))
                {
                    string json = File.ReadAllText(path);
                    if (!string.IsNullOrWhiteSpace(json))
                    {
                        GraphicsSettingsData parsed = JsonUtility.FromJson<GraphicsSettingsData>(json);
                        if (parsed != null)
                        {
                            _data = SanitizeData(parsed);
                            loaded = true;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[GraphicsSettingsManager] Error leyendo {SettingsFileName}; restaurando valores seguros. {ex.Message}");
            }

            if (!loaded)
            {
                _data = CreateSafeDefaults();
                SaveSettings();
            }
        }

        public GraphicsSettingsData CreateSafeDefaults()
        {
            ResolutionOption topRes = _resolutions.Count > 0
                ? _resolutions[_resolutions.Count - 1]
                : new ResolutionOption { width = Screen.currentResolution.width, height = Screen.currentResolution.height, refreshRate = Screen.currentResolution.refreshRateRatio };

            return new GraphicsSettingsData
            {
                settingsVersion = 2,
                vSyncEnabled = false,
                fpsLimit = 90,
                qualityPreset = QualityPreset.High,
                renderScale = 1.0f,
                bloomEnabled = true,
                ambientFxHigh = true,
                showFpsCounter = false,
                screenMode = DisplayScreenMode.FullScreenWindow,
                resolutionWidth = topRes.width,
                resolutionHeight = topRes.height,
                masterVolume = 1.0f,
                ambientVolume = 0.58f,
                sfxVolume = 0.80f,
                audioMuted = false,
                languageCode = "es"
            };
        }

        private GraphicsSettingsData SanitizeData(GraphicsSettingsData d)
        {
            if (d.settingsVersion < 2)
            {
                d.settingsVersion = 2;
                d.vSyncEnabled = false;
                d.fpsLimit = 90;
            }
            d.settingsVersion = 2;
            d.renderScale = Mathf.Clamp(d.renderScale, 0.70f, 1.00f);
            d.masterVolume = Mathf.Clamp01(d.masterVolume);
            d.ambientVolume = Mathf.Clamp01(d.ambientVolume);
            d.sfxVolume = Mathf.Clamp01(d.sfxVolume);
            bool validFps = false;
            for (int i = 0; i < FpsOptions.Length; i++)
            {
                if (FpsOptions[i] == d.fpsLimit)
                {
                    validFps = true;
                    break;
                }
            }
            if (!validFps)
                d.fpsLimit = 90;

            if (!Enum.IsDefined(typeof(QualityPreset), d.qualityPreset))
                d.qualityPreset = QualityPreset.High;
            if (!Enum.IsDefined(typeof(DisplayScreenMode), d.screenMode))
                d.screenMode = DisplayScreenMode.FullScreenWindow;

            if (d.resolutionWidth <= 0 || d.resolutionHeight <= 0)
            {
                if (_resolutions.Count > 0)
                {
                    var top = _resolutions[_resolutions.Count - 1];
                    d.resolutionWidth = top.width;
                    d.resolutionHeight = top.height;
                }
                else
                {
                    d.resolutionWidth = Mathf.Max(1280, Screen.width);
                    d.resolutionHeight = Mathf.Max(720, Screen.height);
                }
            }
            if (string.IsNullOrWhiteSpace(d.languageCode))
                d.languageCode = "es";
            return d;
        }

        public void SaveSettings()
        {
            try
            {
                string dir = Path.GetDirectoryName(SettingsPath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    Directory.CreateDirectory(dir);
                File.WriteAllText(SettingsPath, JsonUtility.ToJson(_data, true));
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[GraphicsSettingsManager] No se pudo guardar {SettingsFileName}: {ex.Message}");
            }
        }

        public void SetQualityPreset(QualityPreset preset, bool save = true)
        {
            _data.qualityPreset = preset;
            switch (preset)
            {
                case QualityPreset.Low:
                    _data.renderScale = 0.75f;
                    _data.bloomEnabled = false;
                    _data.ambientFxHigh = false;
                    break;
                case QualityPreset.Medium:
                    _data.renderScale = 0.90f;
                    _data.bloomEnabled = true;
                    _data.ambientFxHigh = true;
                    break;
                default:
                    _data.renderScale = 1.00f;
                    _data.bloomEnabled = true;
                    _data.ambientFxHigh = true;
                    break;
            }

            ApplyAll(applyDisplayMode: false);
            if (save) SaveSettings();
            SettingsChanged?.Invoke();
        }

        public void SetVSync(bool enabled, bool save = true)
        {
            _data.vSyncEnabled = enabled;
            PrimordiaMode mode = PrimordiaGameController.Instance != null ? PrimordiaGameController.Instance.Mode : PrimordiaMode.Title;
            ApplyFrameRatePolicy(mode);
            if (save) SaveSettings();
            SettingsChanged?.Invoke();
        }

        public void SetFpsLimit(int fps, bool save = true)
        {
            if (_data.vSyncEnabled && fps > 0)
                _data.vSyncEnabled = false;
            _data.fpsLimit = fps;
            PrimordiaMode mode = PrimordiaGameController.Instance != null ? PrimordiaGameController.Instance.Mode : PrimordiaMode.Title;
            ApplyFrameRatePolicy(mode);
            if (save) SaveSettings();
            SettingsChanged?.Invoke();
        }

        public void SetMasterVolume(float v, bool save = true)
        {
            _data.masterVolume = Mathf.Clamp01(v);
            ApplySceneOverrides();
            if (save) SaveSettings();
            SettingsChanged?.Invoke();
        }

        public void SetAmbientVolume(float v, bool save = true)
        {
            _data.ambientVolume = Mathf.Clamp01(v);
            ApplySceneOverrides();
            if (save) SaveSettings();
            SettingsChanged?.Invoke();
        }

        public void SetSfxVolume(float v, bool save = true)
        {
            _data.sfxVolume = Mathf.Clamp01(v);
            ApplySceneOverrides();
            if (save) SaveSettings();
            SettingsChanged?.Invoke();
        }

        public void SetAudioMuted(bool muted, bool save = true)
        {
            _data.audioMuted = muted;
            ApplySceneOverrides();
            if (save) SaveSettings();
            SettingsChanged?.Invoke();
        }

        public void SetRenderScale(float scale, bool save = true)
        {
            _data.renderScale = Mathf.Clamp(scale, 0.70f, 1.00f);
            ApplyUrpSettings();
            if (save) SaveSettings();
            SettingsChanged?.Invoke();
        }

        public void SetBloomEnabled(bool enabled, bool save = true)
        {
            _data.bloomEnabled = enabled;
            ApplySceneOverrides();
            if (save) SaveSettings();
            SettingsChanged?.Invoke();
        }

        public void SetAmbientFxHigh(bool high, bool save = true)
        {
            _data.ambientFxHigh = high;
            ApplySceneOverrides();
            if (save) SaveSettings();
            SettingsChanged?.Invoke();
        }

        public void SetShowFpsCounter(bool show, bool save = true)
        {
            _data.showFpsCounter = show;
            if (save) SaveSettings();
            SettingsChanged?.Invoke();
        }

        public void SetDisplayScreenMode(DisplayScreenMode mode, bool save = true)
        {
            _data.screenMode = mode;
            ApplyDisplaySettings();
            if (save) SaveSettings();
            SettingsChanged?.Invoke();
        }

        public void SetResolutionByIndex(int index, bool save = true)
        {
            if (_resolutions.Count == 0) return;
            int clamped = ((index % _resolutions.Count) + _resolutions.Count) % _resolutions.Count;
            ResolutionOption opt = _resolutions[clamped];
            _data.resolutionWidth = opt.width;
            _data.resolutionHeight = opt.height;
            ApplyDisplaySettings();
            if (save) SaveSettings();
            SettingsChanged?.Invoke();
        }

        public int GetCurrentResolutionIndex()
        {
            if (_resolutions.Count == 0) return 0;
            for (int i = 0; i < _resolutions.Count; i++)
            {
                if (_resolutions[i].width == _data.resolutionWidth && _resolutions[i].height == _data.resolutionHeight)
                    return i;
            }
            return _resolutions.Count - 1;
        }

        public void SetLanguage(string code, bool save = true)
        {
            LocalizationManager.SetLanguage(code);
            _data.languageCode = LocalizationManager.ActiveLanguageCode;
            if (save) SaveSettings();
            SettingsChanged?.Invoke();
        }

        public void StepLanguage(int delta, bool save = true)
        {
            var langs = LocalizationManager.AvailableLanguages;
            if (langs == null || langs.Count == 0) return;
            int idx = 0;
            for (int i = 0; i < langs.Count; i++)
            {
                if (string.Equals(langs[i].Code, _data.languageCode, StringComparison.OrdinalIgnoreCase))
                {
                    idx = i;
                    break;
                }
            }
            int next = ((idx + delta) % langs.Count + langs.Count) % langs.Count;
            SetLanguage(langs[next].Code, save);
        }

        public void ReloadLanguages(bool save = true)
        {
            LocalizationManager.ReloadLanguages(_data.languageCode);
            _data.languageCode = LocalizationManager.ActiveLanguageCode;
            if (save) SaveSettings();
            SettingsChanged?.Invoke();
        }

        public void ResetToDefaults()
        {
            _data = CreateSafeDefaults();
            LocalizationManager.SetLanguage(_data.languageCode);
            ApplyAll(applyDisplayMode: !Application.isEditor);
            SaveSettings();
            SettingsChanged?.Invoke();
        }

        public void ApplyAllToSceneControllers()
        {
            ApplyAll(applyDisplayMode: false);
        }

        private void OnGameModeChanged(PrimordiaMode newMode)
        {
            ApplyFrameRatePolicy(newMode);
        }

        public void ApplyAll(bool applyDisplayMode)
        {
            PrimordiaMode mode = PrimordiaGameController.Instance != null ? PrimordiaGameController.Instance.Mode : PrimordiaMode.Title;
            ApplyFrameRatePolicy(mode);
            ApplyUrpSettings();
            ApplySceneOverrides();
            if (applyDisplayMode)
                ApplyDisplaySettings();
        }

        public void ApplyFrameRatePolicy(PrimordiaMode mode)
        {
            if (_data.vSyncEnabled)
            {
                QualitySettings.vSyncCount = 1;
                Application.targetFrameRate = -1;
                _effectiveTargetFps = -1;
                return;
            }

            QualitySettings.vSyncCount = 0;
            bool isInactiveMenu = mode == PrimordiaMode.Title || mode == PrimordiaMode.Paused || mode == PrimordiaMode.DemoEnd;
            int target = _data.fpsLimit;
            if (isInactiveMenu && (target < 0 || target > 60))
                target = 60;

            Application.targetFrameRate = target;
            _effectiveTargetFps = target;
        }

        private UniversalRenderPipelineAsset ResolveUrpAsset()
        {
            UniversalRenderPipelineAsset asset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (asset == null)
                asset = QualitySettings.renderPipeline as UniversalRenderPipelineAsset;
            if (asset == null)
                asset = GraphicsSettings.defaultRenderPipeline as UniversalRenderPipelineAsset;
            return asset;
        }

        private void CaptureUrpSnapshotIfNeeded(UniversalRenderPipelineAsset asset)
        {
#if UNITY_EDITOR
            if (_urpSnapshotCaptured || asset == null)
                return;

            _urpSnapshotCaptured = true;
            _snapAsset = asset;
            _snapRenderScale = asset.renderScale;
            _snapMsaa = asset.msaaSampleCount;
            _snapShadowDistance = asset.shadowDistance;
#endif
        }

        private void RestoreUrpAssetSnapshot()
        {
#if UNITY_EDITOR
            if (!_urpSnapshotCaptured || _snapAsset == null)
                return;

            _snapAsset.renderScale = _snapRenderScale;
            _snapAsset.msaaSampleCount = _snapMsaa;
            _snapAsset.shadowDistance = _snapShadowDistance;
            _urpSnapshotCaptured = false;
#endif
        }

        private void ApplyUrpSettings()
        {
            UniversalRenderPipelineAsset asset = ResolveUrpAsset();
            if (asset == null)
                return;

            CaptureUrpSnapshotIfNeeded(asset);

            int msaa = _data.qualityPreset == QualityPreset.Low ? 1 : (_data.qualityPreset == QualityPreset.Medium ? 2 : 4);
            float shadowDist = _data.qualityPreset == QualityPreset.Low ? 0f : (_data.qualityPreset == QualityPreset.Medium ? 45f : 85f);

            asset.renderScale = Mathf.Clamp(_data.renderScale, 0.70f, 1.00f);
            asset.msaaSampleCount = msaa;
            asset.shadowDistance = shadowDist;
        }

        private void ApplySceneOverrides()
        {
            float bloomScale = _data.qualityPreset == QualityPreset.Low
                ? 0f
                : (_data.qualityPreset == QualityPreset.Medium ? 0.70f : 1.0f);

            if (VolumeAtmosphereController.Instance != null)
                VolumeAtmosphereController.Instance.SetBloomQualityOverride(_data.bloomEnabled, bloomScale);

            if (AmbientEcosystemController.Instance != null)
                AmbientEcosystemController.Instance.SetAmbientDensity(_data.ambientFxHigh);

            if (PrimordiaAudio.Instance != null)
            {
                PrimordiaAudio.Instance.SetMasterVolume(_data.masterVolume);
                PrimordiaAudio.Instance.SetAmbientVolume(_data.ambientVolume);
                PrimordiaAudio.Instance.SetSfxVolume(_data.sfxVolume);
                PrimordiaAudio.Instance.SetMuted(_data.audioMuted);
            }
        }

        private void ApplyDisplaySettings()
        {
            if (Application.isEditor)
                return;

            FullScreenMode mode = _data.screenMode switch
            {
                DisplayScreenMode.ExclusiveFullScreen => FullScreenMode.ExclusiveFullScreen,
                DisplayScreenMode.Windowed => FullScreenMode.Windowed,
                _ => FullScreenMode.FullScreenWindow
            };

            int w = Mathf.Max(640, _data.resolutionWidth);
            int h = Mathf.Max(360, _data.resolutionHeight);

            int idx = GetCurrentResolutionIndex();
            if (_resolutions.Count > 0 && idx >= 0 && idx < _resolutions.Count)
            {
                ResolutionOption opt = _resolutions[idx];
                Screen.SetResolution(opt.width, opt.height, mode, opt.refreshRate);
            }
            else
            {
                Screen.SetResolution(w, h, mode);
            }
        }

        private void CacheAvailableResolutions()
        {
            _resolutions.Clear();
            Resolution[] raw = Screen.resolutions;
            if (raw != null)
            {
                var bestBySize = new Dictionary<long, ResolutionOption>(raw.Length);
                for (int i = 0; i < raw.Length; i++)
                {
                    Resolution r = raw[i];
                    if (r.width < 800 || r.height < 600)
                        continue;

                    long key = ((long)r.width << 32) | (uint)r.height;
                    if (!bestBySize.TryGetValue(key, out ResolutionOption existing)
                        || r.refreshRateRatio.value > existing.refreshRate.value)
                    {
                        bestBySize[key] = new ResolutionOption
                        {
                            width = r.width,
                            height = r.height,
                            refreshRate = r.refreshRateRatio
                        };
                    }
                }

                foreach (var kvp in bestBySize)
                    _resolutions.Add(kvp.Value);

                _resolutions.Sort((a, b) =>
                {
                    int cmp = a.width.CompareTo(b.width);
                    return cmp != 0 ? cmp : a.height.CompareTo(b.height);
                });
            }

            if (_resolutions.Count == 0)
            {
                _resolutions.Add(new ResolutionOption
                {
                    width = Mathf.Max(1280, Screen.currentResolution.width),
                    height = Mathf.Max(720, Screen.currentResolution.height),
                    refreshRate = Screen.currentResolution.refreshRateRatio
                });
            }
        }
    }
}
