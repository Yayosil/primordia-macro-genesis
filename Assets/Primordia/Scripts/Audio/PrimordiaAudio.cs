using UnityEngine;

namespace Primordia.Audio
{
    /// <summary>
    /// Sintesis procedural musical de dopamina para PRIMORDIA:
    /// - Escala pentatonica ascendente en 8 pasos segun racha de Flujo y timbre por Tier (ATP / ARN / Plasmidos)
    /// - Golpe sub-grave + chispa armonica al comprar mejoras
    /// - Pulsos ritmicos ascendentes al drenar Quiste / Nodulo y estallido liquido + lluvia de tintineos
    /// - Fanfarria eterea de Metamorfosis al desbloquear una nueva Forma Taxonomica
    /// </summary>
    public class PrimordiaAudio : MonoBehaviour
    {
        public static PrimordiaAudio Instance { get; private set; }

        [Range(0f, 1f)] [SerializeField] private float ambientVolume = 0.58f;
        [Range(0f, 1f)] [SerializeField] private float sfxVolume = 0.80f;

        private static readonly float[] PentatonicHz =
        {
            523.25f, // C5
            587.33f, // D5
            659.25f, // E5
            783.99f, // G5
            880.00f, // A5
            1046.50f, // C6
            1174.66f, // D6
            1318.51f  // E6
        };

        private AudioSource _ambientSource;
        private AudioSource _sfxSource;
        private bool _muted;

        private AudioClip _ambientDroneClip;
        private AudioClip _liquidPulseClip;
        private readonly AudioClip[] _atpNotes = new AudioClip[8];
        private readonly AudioClip[] _arnNotes = new AudioClip[8];
        private readonly AudioClip[] _plasmidNotes = new AudioClip[8];
        private AudioClip _flowHarmonicClip;
        private AudioClip _eventAlertClip;
        private AudioClip _drainPulseClip;
        private AudioClip _cystBurstClip;
        private AudioClip _mutationChordClip;
        private AudioClip _metamorphosisClip;
        private AudioClip _scaleExpandClip;
        private AudioClip _uiSubtleClip;
        private AudioClip _dashWhooshClip;
        private AudioClip _milestoneFanfareClip;
        private AudioClip _vortexImplosionClip;
        private AudioClip _predatorWarningClip;
        private AudioClip _predatorHitClip;
        private AudioClip _predatorDevourClip;
        private AudioClip _orbRecoverClip;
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

        public void PlayCollectPop(int tier, bool highFlow = false, int comboStep = 0)
        {
            if (_muted || _sfxSource == null) return;
            if (Time.unscaledTime - _lastPopTime < 0.075f) return;
            _lastPopTime = Time.unscaledTime;

            int noteIdx = Mathf.Clamp(comboStep, 0, PentatonicHz.Length - 1);
            AudioClip clip = tier >= 3 ? _plasmidNotes[noteIdx] : (tier == 2 ? _arnNotes[noteIdx] : _atpNotes[noteIdx]);
            if (clip == null) return;

            _sfxSource.pitch = 1.0f + Random.Range(-0.012f, 0.012f);
            float gain = tier >= 3 ? 0.44f : (tier == 2 ? 0.36f : 0.30f);
            _sfxSource.PlayOneShot(clip, gain * sfxVolume);
            if (highFlow && _flowHarmonicClip != null)
                _sfxSource.PlayOneShot(_flowHarmonicClip, 0.16f * sfxVolume);
        }

        public void PlayEventAlert()
        {
            if (_muted || _sfxSource == null || _eventAlertClip == null) return;
            _sfxSource.pitch = 1.0f;
            _sfxSource.PlayOneShot(_eventAlertClip, 0.70f * sfxVolume);
        }

        public void PlayCystDrainPulse(float progress01)
        {
            if (_muted || _sfxSource == null || _drainPulseClip == null) return;
            _sfxSource.pitch = Mathf.Lerp(0.85f, 1.65f, Mathf.Clamp01(progress01));
            _sfxSource.PlayOneShot(_drainPulseClip, 0.40f * sfxVolume);
        }

        public void PlayCystBurst()
        {
            if (_muted || _sfxSource == null || _cystBurstClip == null) return;
            _sfxSource.pitch = 1.0f;
            _sfxSource.PlayOneShot(_cystBurstClip, 0.85f * sfxVolume);
        }

        public void PlayLiquidPulse()
        {
            if (_muted || _sfxSource == null || _liquidPulseClip == null) return;
            _sfxSource.pitch = Random.Range(0.94f, 1.06f);
            _sfxSource.PlayOneShot(_liquidPulseClip, 0.68f * sfxVolume);
        }

        public void PlayMutationChord()
        {
            if (_muted || _sfxSource == null || _mutationChordClip == null) return;
            _sfxSource.pitch = Random.Range(0.99f, 1.02f);
            _sfxSource.PlayOneShot(_mutationChordClip, 0.82f * sfxVolume);
        }

        public void PlayMetamorphosisFanfare()
        {
            if (_muted || _sfxSource == null || _metamorphosisClip == null) return;
            _sfxSource.pitch = 1.0f;
            _sfxSource.PlayOneShot(_metamorphosisClip, 0.90f * sfxVolume);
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

        public void PlayVortexImplosion()
        {
            if (_muted || _sfxSource == null || _vortexImplosionClip == null) return;
            _sfxSource.pitch = Random.Range(0.96f, 1.04f);
            _sfxSource.PlayOneShot(_vortexImplosionClip, 0.86f * sfxVolume);
        }

        public void PlayPredatorWarning()
        {
            if (_muted || _sfxSource == null || _predatorWarningClip == null) return;
            _sfxSource.pitch = Random.Range(0.97f, 1.05f);
            _sfxSource.PlayOneShot(_predatorWarningClip, 0.56f * sfxVolume);
        }

        public void PlayPredatorHit()
        {
            if (_muted || _sfxSource == null || _predatorHitClip == null) return;
            _sfxSource.pitch = 1.0f;
            _sfxSource.PlayOneShot(_predatorHitClip, 0.72f * sfxVolume);
        }

        public void PlayPredatorDevour()
        {
            if (_muted || _sfxSource == null || _predatorDevourClip == null) return;
            _sfxSource.pitch = 1.0f;
            _sfxSource.PlayOneShot(_predatorDevourClip, 0.88f * sfxVolume);
        }

        public void PlayOrbRecover()
        {
            if (_muted || _sfxSource == null || _orbRecoverClip == null) return;
            _sfxSource.pitch = Random.Range(0.96f, 1.08f);
            _sfxSource.PlayOneShot(_orbRecoverClip, 0.42f * sfxVolume);
        }

        private void SynthesizeClips()
        {
            const int sr = 44100;
            _ambientDroneClip = CreateSubAquaticDrone("Primordia_AmbientDrone", sr, 8.0f);
            _liquidPulseClip = CreateLiquidPulse("Primordia_LiquidPulse", sr, 0.24f);

            for (int i = 0; i < PentatonicHz.Length; i++)
            {
                float f = PentatonicHz[i];
                _atpNotes[i] = CreatePentatonicDroplet($"Primordia_ATP_{i}", sr, f * 0.5f, 0.13f, warm: true);
                _arnNotes[i] = CreatePentatonicDroplet($"Primordia_ARN_{i}", sr, f, 0.18f, warm: false);
                _plasmidNotes[i] = CreatePentatonicPlasmid($"Primordia_Plasmid_{i}", sr, f, 0.26f);
            }

            _flowHarmonicClip = CreateHarmonicPad("Primordia_FlowHarmonic", sr, new[] { 783.99f, 1046.50f }, 0.14f);
            _eventAlertClip = CreateHarmonicPad("Primordia_EventAlert", sr, new[] { 392f, 523.25f, 659.25f }, 0.48f);
            _drainPulseClip = CreateLiquidPulse("Primordia_CystDrainPulse", sr, 0.12f, 220f, 340f, 0.34f);
            _cystBurstClip = CreateCystBurstShower("Primordia_CystBurst", sr, 0.85f);
            _mutationChordClip = CreateUpgradeImpactChord("Primordia_MutationChord", sr, 0.56f);
            _metamorphosisClip = CreateMetamorphosisChord("Primordia_Metamorphosis", sr, 1.45f);
            _scaleExpandClip = CreateScaleExpansionSweep("Primordia_ScaleExpand", sr, 2.2f);
            _uiSubtleClip = CreateLiquidPulse("Primordia_UiClick", sr, 0.055f, 520f, 290f, 0.22f);
            _dashWhooshClip = CreateDashSurgeClip("Primordia_DashWhoosh", sr, 0.26f);
            _milestoneFanfareClip = CreateHarmonicPad("Primordia_MilestoneFanfare", sr, new[] { 261.63f, 329.63f, 392f, 523.25f, 783.99f }, 0.85f);
            _vortexImplosionClip = CreateVortexImplosionClip("Primordia_VortexImplosion", sr, 0.92f);
            _predatorWarningClip = CreateLiquidPulse("Primordia_PredatorWarn", sr, 0.22f, 580f, 290f, 0.52f);
            _predatorHitClip = CreateLiquidPulse("Primordia_PredatorHit", sr, 0.26f, 210f, 75f, 0.68f);
            _predatorDevourClip = CreateUpgradeImpactChord("Primordia_PredatorDevour", sr, 0.62f);
            _orbRecoverClip = CreatePentatonicDroplet("Primordia_OrbRecover", sr, 987.77f, 0.14f, warm: false);
        }

        private static AudioClip CreatePentatonicDroplet(string name, int sr, float freq, float dur, bool warm)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(sr * dur));
            float[] data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / sr;
                float u = (float)i / n;
                float attack = Mathf.Clamp01(u / 0.06f);
                float env = attack * Mathf.Pow(1f - u, warm ? 2.4f : 2.8f);
                float fundamental = Mathf.Sin(2f * Mathf.PI * freq * t) * 0.72f;
                float overtone = Mathf.Sin(2f * Mathf.PI * freq * (warm ? 1.5f : 2.0f) * t) * (warm ? 0.14f : 0.24f);
                data[i] = Mathf.Clamp((fundamental + overtone) * env * 0.75f, -0.9f, 0.9f);
            }
            AudioClip clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreatePentatonicPlasmid(string name, int sr, float freq, float dur)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(sr * dur));
            float[] data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / sr;
                float u = (float)i / n;
                float env = Mathf.Clamp01(u / 0.04f) * Mathf.Pow(1f - u, 2.2f);
                float v1 = Mathf.Sin(2f * Mathf.PI * freq * t) * 0.50f;
                float v2 = Mathf.Sin(2f * Mathf.PI * (freq * 1.498f) * t) * 0.30f;
                float v3 = Mathf.Sin(2f * Mathf.PI * (freq * 2.0f) * t) * 0.20f;
                data[i] = Mathf.Clamp((v1 + v2 + v3) * env * 0.80f, -0.9f, 0.9f);
            }
            AudioClip clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateUpgradeImpactChord(string name, int sr, float dur)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(sr * dur));
            float[] data = new float[n];
            double subPhase = 0.0;
            float[] sparkFreqs = { 523.25f, 783.99f, 1046.50f };
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / sr;
                float u = (float)i / n;

                // Sub-grave organico limpio (72Hz -> 40Hz)
                float fSub = Mathf.Lerp(72f, 40f, Mathf.Sqrt(u));
                subPhase += (2.0 * System.Math.PI * fSub) / sr;
                float subEnv = Mathf.Clamp01(u / 0.03f) * Mathf.Exp(-u * 6.5f);
                float sub = Mathf.Sin((float)subPhase) * subEnv * 0.65f;

                // Chispa armonica ascendente
                float spark = 0f;
                for (int k = 0; k < sparkFreqs.Length; k++)
                {
                    float dly = 0.02f + k * 0.055f;
                    if (t >= dly)
                    {
                        float lt = t - dly;
                        float sEnv = Mathf.Exp(-lt * 8.5f);
                        spark += Mathf.Sin(2f * Mathf.PI * sparkFreqs[k] * lt) * sEnv * 0.24f;
                    }
                }
                data[i] = Mathf.Clamp(sub + spark, -0.92f, 0.92f);
            }
            AudioClip clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateCystBurstShower(string name, int sr, float dur)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(sr * dur));
            float[] data = new float[n];
            double boomPhase = 0.0;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / sr;
                float u = (float)i / n;
                float fBoom = Mathf.Lerp(110f, 38f, Mathf.Sqrt(u));
                boomPhase += (2.0 * System.Math.PI * fBoom) / sr;
                float boom = Mathf.Sin((float)boomPhase) * Mathf.Exp(-u * 5.2f) * 0.65f;

                float chimes = 0f;
                for (int k = 0; k < 6; k++)
                {
                    float dly = 0.05f + k * 0.065f;
                    if (t >= dly)
                    {
                        float lt = t - dly;
                        chimes += Mathf.Sin(2f * Mathf.PI * PentatonicHz[k + 1] * lt) * Mathf.Exp(-lt * 7.0f) * 0.20f;
                    }
                }
                data[i] = Mathf.Clamp(boom + chimes, -0.92f, 0.92f);
            }
            AudioClip clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateMetamorphosisChord(string name, int sr, float dur)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(sr * dur));
            float[] data = new float[n];
            float[] freqs = { 196.00f, 293.66f, 392.00f, 493.88f, 659.25f, 880.00f };
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / sr;
                float u = (float)i / n;
                float env = Mathf.Sin(Mathf.Min(1f, u * 5f) * Mathf.PI * 0.5f) * Mathf.Pow(1f - u, 1.4f);
                float mix = 0f;
                for (int k = 0; k < freqs.Length; k++)
                {
                    float delay = k * 0.06f;
                    if (t >= delay)
                        mix += Mathf.Sin(2f * Mathf.PI * freqs[k] * (t - delay)) * (0.24f / (1f + k * 0.16f));
                }
                data[i] = Mathf.Clamp(mix * env * 0.90f, -0.95f, 0.95f);
            }
            AudioClip clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateSubAquaticDrone(string name, int sr, float dur)
        {
            int n = Mathf.RoundToInt(sr * dur);
            float[] data = new float[n];
            float baseFreq = 55f;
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

        private static AudioClip CreateVortexImplosionClip(string name, int sr, float dur)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(sr * dur));
            float[] data = new float[n];
            double p1 = 0.0;
            double p2 = 0.0;
            for (int i = 0; i < n; i++)
            {
                float u = (float)i / n;
                float subF = u < 0.36f
                    ? Mathf.Lerp(110f, 64f, u / 0.36f)
                    : Mathf.Lerp(64f, 523.25f, Mathf.Pow((u - 0.36f) / 0.64f, 1.8f));
                float shimmerF = Mathf.Lerp(680f, 1174.66f, u);
                p1 += (2.0 * System.Math.PI * subF) / sr;
                p2 += (2.0 * System.Math.PI * shimmerF) / sr;
                float env = Mathf.Sin(Mathf.Min(1f, u * 5f) * Mathf.PI * 0.5f) * Mathf.Exp(-Mathf.Max(0f, u - 0.4f) * 3.1f);
                float wave = Mathf.Sin((float)p1) * 0.62f + Mathf.Sin((float)p2) * 0.28f;
                data[i] = Mathf.Clamp(wave * env * 0.72f, -0.95f, 0.95f);
            }
            AudioClip clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
