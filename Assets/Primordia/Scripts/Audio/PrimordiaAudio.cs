using UnityEngine;

namespace Primordia.Audio
{
    /// <summary>
    /// Sintesis procedural atmosferica de ciencia ficcion biologica:
    /// dron subacuatico grave, pulso liquido organico al hacer clic y acordes armonicos al mutar o expandir escala.
    /// </summary>
    public class PrimordiaAudio : MonoBehaviour
    {
        public static PrimordiaAudio Instance { get; private set; }

        [Range(0f, 1f)] [SerializeField] private float ambientVolume = 0.58f;
        [Range(0f, 1f)] [SerializeField] private float sfxVolume = 0.80f;

        private AudioSource _ambientSource;
        private AudioSource _sfxSource;
        private bool _muted;

        private AudioClip _ambientDroneClip;
        private AudioClip _liquidPulseClip;
        private AudioClip _collectPopClip;
        private AudioClip _flowHarmonicClip;
        private AudioClip _eventAlertClip;
        private AudioClip _cystBurstClip;
        private AudioClip _mutationChordClip;
        private AudioClip _scaleExpandClip;
        private AudioClip _uiSubtleClip;
        private AudioClip _dashWhooshClip;
        private AudioClip _milestoneFanfareClip;
        private float _lastPopTime;

        public float AmbientVolume => ambientVolume;
        public float SfxVolume => sfxVolume;
        public bool IsMuted => _muted;

        private void Awake()
        {
            Instance = this;
            SynthesizeClips();
            SetupSources();
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        public void ToggleMute()
        {
            _muted = !_muted;
            ApplyVolumes();
        }

        public void SetMuted(bool muted)
        {
            _muted = muted;
            ApplyVolumes();
        }

        public void SetAmbientVolume(float v)
        {
            ambientVolume = Mathf.Clamp01(v);
            ApplyVolumes();
        }

        public void SetSfxVolume(float v)
        {
            sfxVolume = Mathf.Clamp01(v);
            ApplyVolumes();
        }

        private void ApplyVolumes()
        {
            float muteFactor = _muted ? 0f : 1f;
            if (_ambientSource != null)
                _ambientSource.volume = 0.34f * ambientVolume * muteFactor;
            if (_sfxSource != null)
                _sfxSource.volume = 0.85f * sfxVolume * muteFactor;
        }

        private void SetupSources()
        {
            _ambientSource = gameObject.AddComponent<AudioSource>();
            _ambientSource.clip = _ambientDroneClip;
            _ambientSource.loop = true;
            _ambientSource.spatialBlend = 0f;
            _ambientSource.playOnAwake = false;

            _sfxSource = gameObject.AddComponent<AudioSource>();
            _sfxSource.spatialBlend = 0f;
            _sfxSource.playOnAwake = false;

            ApplyVolumes();
            _ambientSource.Play();
        }

        public void PlayAbsorptionPulse()
        {
            PlayLiquidPulse();
        }

        public void PlayCollectPop(int tier, bool highFlow = false)
        {
            if (_muted || _sfxSource == null || _collectPopClip == null) return;
            if (Time.unscaledTime - _lastPopTime < 0.065f) return;
            _lastPopTime = Time.unscaledTime;
            float basePitch = tier >= 3 ? 1.28f : (tier == 2 ? 1.10f : 0.94f);
            _sfxSource.pitch = basePitch + Random.Range(-0.04f, 0.04f);
            _sfxSource.PlayOneShot(_collectPopClip, (tier >= 3 ? 0.55f : 0.36f) * sfxVolume);
            if (highFlow && _flowHarmonicClip != null)
            {
                _sfxSource.PlayOneShot(_flowHarmonicClip, 0.22f * sfxVolume);
            }
        }

        public void PlayEventAlert()
        {
            if (_muted || _sfxSource == null || _eventAlertClip == null) return;
            _sfxSource.pitch = 1.0f;
            _sfxSource.PlayOneShot(_eventAlertClip, 0.70f * sfxVolume);
        }

        public void PlayCystBurst()
        {
            if (_muted || _sfxSource == null || _cystBurstClip == null) return;
            _sfxSource.pitch = 1.0f;
            _sfxSource.PlayOneShot(_cystBurstClip, 0.82f * sfxVolume);
        }

        public void PlayLiquidPulse()
        {
            if (_muted || _sfxSource == null || _liquidPulseClip == null) return;
            _sfxSource.pitch = Random.Range(0.92f, 1.08f);
            _sfxSource.PlayOneShot(_liquidPulseClip, 0.72f * sfxVolume);
        }

        public void PlayMutationChord()
        {
            if (_muted || _sfxSource == null || _mutationChordClip == null) return;
            _sfxSource.pitch = Random.Range(0.98f, 1.03f);
            _sfxSource.PlayOneShot(_mutationChordClip, 0.80f * sfxVolume);
        }

        public void PlayScaleExpansion()
        {
            if (_muted || _sfxSource == null || _scaleExpandClip == null) return;
            _sfxSource.pitch = 1.0f;
            _sfxSource.PlayOneShot(_scaleExpandClip, 0.92f * sfxVolume);
        }

        public void PlayUiClick()
        {
            if (_muted || _sfxSource == null || _uiSubtleClip == null) return;
            _sfxSource.pitch = 1.0f;
            _sfxSource.PlayOneShot(_uiSubtleClip, 0.45f * sfxVolume);
        }

        public void PlayDashWhoosh()
        {
            if (_muted || _sfxSource == null || _dashWhooshClip == null) return;
            _sfxSource.pitch = Random.Range(0.95f, 1.06f);
            _sfxSource.PlayOneShot(_dashWhooshClip, 0.68f * sfxVolume);
        }

        public void PlayMilestoneFanfare()
        {
            if (_muted || _sfxSource == null || _milestoneFanfareClip == null) return;
            _sfxSource.pitch = 1.0f;
            _sfxSource.PlayOneShot(_milestoneFanfareClip, 0.82f * sfxVolume);
        }

        private void SynthesizeClips()
        {
            const int sr = 44100;
            _ambientDroneClip = CreateSubAquaticDrone("Primordia_AmbientDrone", sr, 8.0f);
            _liquidPulseClip = CreateLiquidPulse("Primordia_LiquidPulse", sr, 0.24f);
            _collectPopClip = CreateLiquidPulse("Primordia_CollectPop", sr, 0.09f, 440f, 760f, 0.36f);
            _flowHarmonicClip = CreateHarmonicPad("Primordia_FlowHarmonic", sr, new[] { 587.33f, 880f }, 0.14f);
            _eventAlertClip = CreateHarmonicPad("Primordia_EventAlert", sr, new[] { 392f, 523.25f }, 0.45f);
            _cystBurstClip = CreateHarmonicPad("Primordia_CystBurst", sr, new[] { 261.63f, 329.63f, 392f, 523.25f, 659.25f }, 0.65f);
            _mutationChordClip = CreateHarmonicPad("Primordia_MutationChord", sr, new[] { 220f, 277.18f, 329.63f, 440f }, 0.72f);
            _scaleExpandClip = CreateScaleExpansionSweep("Primordia_ScaleExpand", sr, 2.2f);
            _uiSubtleClip = CreateLiquidPulse("Primordia_UiClick", sr, 0.055f, 520f, 290f, 0.22f);
            _dashWhooshClip = CreateDashSurgeClip("Primordia_DashWhoosh", sr, 0.26f);
            _milestoneFanfareClip = CreateHarmonicPad("Primordia_MilestoneFanfare", sr, new[] { 261.63f, 329.63f, 392f, 523.25f, 783.99f }, 0.85f);
        }

        private static AudioClip CreateDashSurgeClip(string name, int sr, float dur)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(sr * dur));
            float[] data = new float[n];
            double phase = 0.0;
            for (int i = 0; i < n; i++)
            {
                float u = (float)i / n;
                float f = u < 0.35f
                    ? Mathf.Lerp(190f, 420f, u / 0.35f)
                    : Mathf.Lerp(420f, 160f, (u - 0.35f) / 0.65f);
                phase += (2.0 * System.Math.PI * f) / sr;
                float env = Mathf.Sin(Mathf.Min(1f, u * 7f) * Mathf.PI * 0.5f) * Mathf.Exp(-u * 3.8f);
                float wave = Mathf.Sin((float)phase) * 0.68f + Mathf.Sin((float)phase * 2.02f) * 0.22f;
                data[i] = Mathf.Clamp(wave * env * 0.52f, -0.95f, 0.95f);
            }
            AudioClip clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateSubAquaticDrone(string name, int sr, float dur)
        {
            int n = Mathf.RoundToInt(sr * dur);
            float[] data = new float[n];
            // Armonicos perfectamente periodicos sobre la ventana de 8s para bucle sin costuras
            float baseFreq = 55f; // La1 profundo
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / sr;
                float u = (float)i / n;
                float mod = 0.65f + 0.35f * Mathf.Sin(2f * Mathf.PI * u * 2f);
                float sub = Mathf.Sin(2f * Mathf.PI * baseFreq * t) * 0.36f;
                float fifth = Mathf.Sin(2f * Mathf.PI * (baseFreq * 1.5f) * t + 0.4f) * 0.16f * mod;
                float octave = Mathf.Sin(2f * Mathf.PI * (baseFreq * 2.0f) * t + 1.1f) * 0.11f;
                float breath = Mathf.Sin(2f * Mathf.PI * (baseFreq * 3.0f) * t) * 0.05f * Mathf.Sin(2f * Mathf.PI * u);
                data[i] = Mathf.Clamp((sub + fifth + octave + breath) * 0.45f, -0.9f, 0.9f);
            }
            AudioClip clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateLiquidPulse(string name, int sr, float dur, float fStart = 310f, float fEnd = 135f, float gain = 0.48f)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(sr * dur));
            float[] data = new float[n];
            double phase = 0.0;
            double subPhase = 0.0;

            for (int i = 0; i < n; i++)
            {
                float u = (float)i / n;
                // Barrido liquido resonante (gota + sub-presion)
                float f = Mathf.Lerp(fStart, fEnd, Mathf.Sqrt(u));
                phase += (2.0 * System.Math.PI * f) / sr;
                subPhase += (2.0 * System.Math.PI * (f * 0.5f)) / sr;

                float env = Mathf.Sin(Mathf.Min(1f, u * 12f) * Mathf.PI * 0.5f) * Mathf.Exp(-u * 4.2f);
                float s = (Mathf.Sin((float)phase) * 0.72f + Mathf.Sin((float)subPhase) * 0.28f) * env * gain;
                data[i] = Mathf.Clamp(s, -0.95f, 0.95f);
            }

            AudioClip clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateHarmonicPad(string name, int sr, float[] freqs, float dur)
        {
            int n = Mathf.RoundToInt(sr * dur);
            float[] data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / sr;
                float u = (float)i / n;
                float attack = Mathf.Clamp01(u / 0.08f);
                float release = Mathf.Exp(-Mathf.Max(0f, u - 0.08f) * 3.4f);
                float env = attack * release;

                float mix = 0f;
                for (int k = 0; k < freqs.Length; k++)
                {
                    float voiceDelay = k * 0.04f;
                    if (t >= voiceDelay)
                    {
                        float lt = t - voiceDelay;
                        mix += Mathf.Sin(2f * Mathf.PI * freqs[k] * lt) * (0.28f / (1f + k * 0.25f));
                    }
                }
                data[i] = Mathf.Clamp(mix * env * 0.85f, -0.95f, 0.95f);
            }
            AudioClip clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateScaleExpansionSweep(string name, int sr, float dur)
        {
            int n = Mathf.RoundToInt(sr * dur);
            float[] data = new float[n];
            double p1 = 0.0;
            double p2 = 0.0;
            for (int i = 0; i < n; i++)
            {
                float u = (float)i / n;
                float f1 = Mathf.Lerp(65f, 196f, u * u);
                float f2 = Mathf.Lerp(130.81f, 392f, Mathf.Pow(u, 1.4f));
                p1 += (2.0 * System.Math.PI * f1) / sr;
                p2 += (2.0 * System.Math.PI * f2) / sr;
                float env = Mathf.Sin(u * Mathf.PI) * 0.65f;
                float s = (Mathf.Sin((float)p1) * 0.65f + Mathf.Sin((float)p2) * 0.35f) * env;
                data[i] = Mathf.Clamp(s, -0.95f, 0.95f);
            }
            AudioClip clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
