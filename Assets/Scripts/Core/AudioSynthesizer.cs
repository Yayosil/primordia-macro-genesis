using UnityEngine;

namespace MicroPlanet
{
    /// <summary>
    /// Synthesizes procedural PCM audio clips (pickup blip, dash, upgrade, milestone sting, ambient bed, UI click)
    /// and routes MusicVol / SFXVol cleanly via a unified gain layer.
    /// </summary>
    public class AudioSynthesizer : MonoBehaviour
    {
        public static AudioSynthesizer Instance { get; private set; }

        [Range(0f, 1f)] [SerializeField] private float musicVolume = 0.65f;
        [Range(0f, 1f)] [SerializeField] private float sfxVolume = 0.85f;

        private AudioSource _ambientSource;
        private AudioSource _uiSource;
        private AudioSource _sfxSource;

        private AudioClip _pickupClip;
        private AudioClip _dashClip;
        private AudioClip _upgradeClip;
        private AudioClip _milestoneClip;
        private AudioClip _uiClickClip;
        private AudioClip _ambientClip;

        public float MusicVolume => musicVolume;
        public float SfxVolume => sfxVolume;
        public AudioSource AmbientSource => _ambientSource;
        public AudioSource SfxSource => _sfxSource;
        public AudioSource UiSource => _uiSource;

        private void Awake()
        {
            Instance = this;
            BuildClips();
            SetupSources();
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        public void SetMusicVolume(float normalized)
        {
            musicVolume = Mathf.Clamp01(normalized);
            ApplyGains();
        }

        public void SetSfxVolume(float normalized)
        {
            sfxVolume = Mathf.Clamp01(normalized);
            ApplyGains();
        }

        private void ApplyGains()
        {
            if (_ambientSource != null)
                _ambientSource.volume = 0.28f * musicVolume;
            if (_sfxSource != null)
                _sfxSource.volume = 0.80f * sfxVolume;
            if (_uiSource != null)
                _uiSource.volume = 0.70f * sfxVolume;
        }

        private void SetupSources()
        {
            _ambientSource = gameObject.AddComponent<AudioSource>();
            _ambientSource.clip = _ambientClip;
            _ambientSource.loop = true;
            _ambientSource.spatialBlend = 0f;
            _ambientSource.playOnAwake = false;

            _sfxSource = gameObject.AddComponent<AudioSource>();
            _sfxSource.spatialBlend = 0f;
            _sfxSource.playOnAwake = false;

            _uiSource = gameObject.AddComponent<AudioSource>();
            _uiSource.spatialBlend = 0f;
            _uiSource.playOnAwake = false;

            ApplyGains();
            _ambientSource.Play();
        }

        public void PlayPickup(Vector3 worldPos)
        {
            if (_sfxSource == null || _pickupClip == null) return;
            _sfxSource.pitch = Random.Range(0.92f, 1.08f);
            _sfxSource.PlayOneShot(_pickupClip, 0.75f * sfxVolume);
        }

        public void PlayDash()
        {
            if (_sfxSource == null || _dashClip == null) return;
            _sfxSource.pitch = Random.Range(0.95f, 1.05f);
            _sfxSource.PlayOneShot(_dashClip, 0.55f * sfxVolume);
        }

        public void PlayUpgrade()
        {
            if (_uiSource == null || _upgradeClip == null) return;
            _uiSource.pitch = 1f;
            _uiSource.PlayOneShot(_upgradeClip, 0.75f * sfxVolume);
        }

        public void PlayMilestone()
        {
            if (_uiSource == null || _milestoneClip == null) return;
            _uiSource.pitch = 1f;
            _uiSource.PlayOneShot(_milestoneClip, 0.85f * sfxVolume);
        }

        public void PlayUiClick()
        {
            if (_uiSource == null || _uiClickClip == null) return;
            _uiSource.pitch = Random.Range(0.97f, 1.03f);
            _uiSource.PlayOneShot(_uiClickClip, 0.55f * sfxVolume);
        }

        private void BuildClips()
        {
            const int sr = 44100;
            _pickupClip = CreateSweepClip("PickupBlip", sr, 0.09f, 880f, 1320f, 0.35f);
            _dashClip = CreateSweepClip("DashWhoosh", sr, 0.14f, 440f, 210f, 0.30f);
            _upgradeClip = CreateTriadClip("UpgradeChime", sr, new[] { 587.33f, 880f }, 0.10f, 0.32f);
            _milestoneClip = CreateTriadClip("MilestoneSting", sr, new[] { 523.25f, 659.25f, 783.99f }, 0.14f, 0.42f);
            _uiClickClip = CreateClickClip("UiClick", sr, 0.024f, 0.30f);
            _ambientClip = CreateAmbientClip("AmbientBed", sr, 5.0f, 0.25f);
        }

        private static AudioClip CreateSweepClip(string name, int sr, float duration, float fStart, float fEnd, float gain)
        {
            int count = Mathf.Max(1, Mathf.RoundToInt(sr * duration));
            float[] data = new float[count];
            int fade = Mathf.Min(count / 2, Mathf.RoundToInt(sr * 0.005f));
            double phase = 0.0;

            for (int i = 0; i < count; i++)
            {
                float u = (float)i / count;
                float freq = Mathf.Lerp(fStart, fEnd, u);
                phase += (2.0 * System.Math.PI * freq) / sr;
                float decay = 1f - u * 0.65f;
                float s = Mathf.Sin((float)phase) * gain * decay;
                s *= FadeEnvelope(i, count, fade);
                data[i] = s;
            }

            AudioClip clip = AudioClip.Create(name, count, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateTriadClip(string name, int sr, float[] notes, float noteDur, float gain)
        {
            float overlap = 0.03f;
            float totalDur = notes.Length * noteDur - Mathf.Max(0, notes.Length - 1) * overlap + 0.08f;
            int count = Mathf.RoundToInt(sr * totalDur);
            float[] data = new float[count];
            int fade = Mathf.RoundToInt(sr * 0.005f);

            for (int n = 0; n < notes.Length; n++)
            {
                int startSample = Mathf.RoundToInt(n * (noteDur - overlap) * sr);
                int noteSamples = Mathf.RoundToInt((noteDur + 0.06f) * sr);
                double phase = 0.0;
                for (int i = 0; i < noteSamples && startSample + i < count; i++)
                {
                    float u = (float)i / noteSamples;
                    phase += (2.0 * System.Math.PI * notes[n]) / sr;
                    float tone = Mathf.Sin((float)phase) * 0.75f + Mathf.Sin((float)phase * 2f) * 0.18f;
                    float env = (1f - u * 0.7f) * FadeEnvelope(i, noteSamples, fade);
                    data[startSample + i] += tone * gain * env;
                }
            }

            for (int i = 0; i < count; i++)
                data[i] = Mathf.Clamp(data[i], -0.95f, 0.95f);

            AudioClip clip = AudioClip.Create(name, count, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateClickClip(string name, int sr, float duration, float gain)
        {
            int count = Mathf.Max(1, Mathf.RoundToInt(sr * duration));
            float[] data = new float[count];
            int fade = Mathf.Min(count / 2, Mathf.RoundToInt(sr * 0.005f));
            var rng = new System.Random(1337);
            float lp = 0f;

            for (int i = 0; i < count; i++)
            {
                float u = (float)i / count;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = Mathf.Lerp(lp, white, 0.35f);
                float tone = Mathf.Sin(2f * Mathf.PI * 620f * i / sr) * 0.45f;
                data[i] = (lp * 0.55f + tone) * gain * (1f - u) * FadeEnvelope(i, count, fade);
            }

            AudioClip clip = AudioClip.Create(name, count, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateAmbientClip(string name, int sr, float duration, float gain)
        {
            int count = Mathf.RoundToInt(sr * duration);
            float[] data = new float[count];
            int fade = Mathf.RoundToInt(sr * 0.05f);
            var rng = new System.Random(42);
            float brown = 0f;

            for (int i = 0; i < count; i++)
            {
                float u = (float)i / count;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                brown = Mathf.Clamp(brown + white * 0.015f, -0.35f, 0.35f);
                float swell = Mathf.Sin(2f * Mathf.PI * 110f * i / sr) * 0.08f
                            * (0.6f + 0.4f * Mathf.Sin(2f * Mathf.PI * u * 2f));
                data[i] = (brown * 0.6f + swell) * gain * FadeEnvelope(i, count, fade);
            }

            AudioClip clip = AudioClip.Create(name, count, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static float FadeEnvelope(int index, int length, int fadeSamples)
        {
            if (fadeSamples <= 0) return 1f;
            float env = 1f;
            if (index < fadeSamples) env = Mathf.Min(env, (float)index / fadeSamples);
            if (index >= length - fadeSamples) env = Mathf.Min(env, (float)(length - 1 - index) / fadeSamples);
            return Mathf.Clamp01(env);
        }
    }
}
