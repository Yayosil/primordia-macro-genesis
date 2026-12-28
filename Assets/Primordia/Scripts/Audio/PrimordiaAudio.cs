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

        [Range(0f, 1f)] [SerializeField] private float masterVolume = 1.0f;
        [Range(0f, 1f)] [SerializeField] private float ambientVolume = 0.58f;
        [Range(0f, 1f)] [SerializeField] private float sfxVolume = 0.80f;

        private static readonly float[] PentatonicHz =
        {
            261.63f, // C4
            293.66f, // D4
            329.63f, // E4
            392.00f, // G4
            440.00f, // A4
            523.25f, // C5
            587.33f, // D5
            659.25f  // E5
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
        private AudioClip _leviathanCallClip;
        private AudioClip _bichopediaChimeClip;
        private AudioClip _levelUpClip;
        private AudioClip _dashKnockbackClip;
        private AudioClip _leviathanChargeClip;
        private AudioClip _leviathanDischargeClip;
        private AudioClip _lethalWarningClip;
        private AudioClip _lethalLysisClip;
        private AudioClip _abilityGlintClip;
        private AudioClip _mutagenicSpawnClip;
        private AudioClip _mutagenicPickupClip;
        private AudioClip _leviathanDevourMutagenicClip;
        private AudioClip _demoEndFanfareClip;
        private AudioClip _mutagenicFrenzyClip;
        private AudioClip _leviathanDamageClip;
        private AudioClip _leviathanDefeatedClip;
        private AudioClip _detritusImpactClip;
        private AudioClip _catalyticPickupClip;
        private AudioClip _duelRoarClip;
        private AudioClip _duelImpactClip;
        private AudioClip _branchMasteredClip;
        private AudioClip _apexPredatorClip;
        private AudioClip _leapLaunchClip;
        private AudioClip _leapLandClip;
        private AudioClip _heavyFootstepClip;
        private AudioClip _terrestrialForestAmbientClip;
        private AudioClip _terrestrialFootstepClip;
        private AudioClip _terrestrialSkidClip;
        private AudioClip _terrestrialDashClip;
        private readonly AudioClip[] _terrestrialAtpNotes = new AudioClip[8];
        private readonly AudioClip[] _terrestrialArnNotes = new AudioClip[8];
        private readonly AudioClip[] _terrestrialPlasmidNotes = new AudioClip[8];
        private AudioClip _canopyTruffleClip;
        private AudioClip _colossalTruffleClip;
        private AudioClip _motherNodeAwakenClip;
        private AudioClip _colossusQuakeTelegraphClip;
        private AudioClip _colossusQuakeSlamClip;
        private AudioClip _rockImpactThudClip;
        private AudioClip _venomSprayClip;
        private AudioClip _propCrushClip;
        private AudioClip _spineVolleyCrackClip;
        private AudioClip _bleedKillSnapClip;
        private AudioClip _broodDispatchChimeClip;
        private AudioClip _electrolyticZapClip;
        private AudioClip _sanctuaryBloomChimeClip;

        private int _activeScaleIndex = 1;
        private float _lastPopTime;
        private float _lastAllyPopTime;
        private float _lastFootstepTime;
        private float _lastSkidTime;
        private float _lastPropCrushTime;

        public float MasterVolume => masterVolume;
        public float AmbientVolume => ambientVolume;
        public float SfxVolume => sfxVolume;
        public bool IsMuted => _muted;
        public bool HasVenomSprayClipReady => _venomSprayClip != null;
        public int VenomSprayPlayCountDebug { get; private set; }
        public bool HasPropCrushClipReady => _propCrushClip != null;
        public int PropCrushPlayCountDebug { get; private set; }
        public bool HasAllTerrestrialClipsReady =>
            _terrestrialForestAmbientClip != null &&
            _terrestrialFootstepClip != null &&
            _terrestrialSkidClip != null &&
            _terrestrialDashClip != null &&
            _terrestrialAtpNotes[0] != null &&
            _terrestrialArnNotes[0] != null &&
            _terrestrialPlasmidNotes[0] != null &&
            _canopyTruffleClip != null &&
            _colossalTruffleClip != null &&
            _motherNodeAwakenClip != null &&
            _colossusQuakeTelegraphClip != null &&
            _colossusQuakeSlamClip != null &&
            _rockImpactThudClip != null &&
            _venomSprayClip != null &&
            _propCrushClip != null;

        private void Awake()
        {
            Instance = this;
            SynthesizeClips();
            SetupSources();
        }

        private void OnDestroy()
        {
            AudioListener.volume = 1f;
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

        public void SetMasterVolume(float v)
        {
            masterVolume = Mathf.Clamp01(v);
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
            AudioListener.volume = masterVolume * muteFactor;
            if (_ambientSource != null)
            {
                _ambientSource.mute = _muted;
                _ambientSource.volume = 0.26f * ambientVolume * muteFactor;
            }
            if (_sfxSource != null)
            {
                _sfxSource.mute = _muted;
                _sfxSource.volume = 0.85f * sfxVolume * muteFactor;
            }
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

        public void SetScaleAudioContext(int scaleIndex)
        {
            _activeScaleIndex = Mathf.Max(1, scaleIndex);
            if (_ambientSource == null) return;
            AudioClip desired = _activeScaleIndex >= 3 && _terrestrialForestAmbientClip != null
                ? _terrestrialForestAmbientClip
                : _ambientDroneClip;
            if (desired != null && _ambientSource.clip != desired)
            {
                _ambientSource.clip = desired;
                _ambientSource.Play();
            }
        }

        public void PlayAbsorptionPulse()
        {
            PlayLiquidPulse();
        }

        public void PlayCollectPop(int tier, bool highFlow = false, int comboStep = 0, bool byPlayer = true)
        {
            if (_muted || _sfxSource == null) return;
            float now = Time.unscaledTime;
            if (byPlayer)
            {
                if (now - _lastPopTime < 0.085f) return;
                _lastPopTime = now;
            }
            else
            {
                if (now - _lastAllyPopTime < 0.18f) return;
                _lastAllyPopTime = now;
            }

            int noteIdx = Mathf.Clamp(comboStep, 0, PentatonicHz.Length - 1);
            bool terra = _activeScaleIndex >= 3;
            AudioClip clip = terra
                ? (tier >= 3 ? _terrestrialPlasmidNotes[noteIdx] : (tier == 2 ? _terrestrialArnNotes[noteIdx] : _terrestrialAtpNotes[noteIdx]))
                : (tier >= 3 ? _plasmidNotes[noteIdx] : (tier == 2 ? _arnNotes[noteIdx] : _atpNotes[noteIdx]));
            if (clip == null) return;

            float baseGain = tier >= 3 ? 0.38f : (tier == 2 ? 0.30f : 0.25f);
            if (!byPlayer)
            {
                _sfxSource.pitch = 0.76f + Random.Range(-0.02f, 0.02f);
                _sfxSource.PlayOneShot(clip, baseGain * 0.22f * sfxVolume);
                return;
            }

            _sfxSource.pitch = 1.0f + Random.Range(-0.015f, 0.015f);
            _sfxSource.PlayOneShot(clip, baseGain * sfxVolume);
            if (highFlow && _flowHarmonicClip != null)
                _sfxSource.PlayOneShot(_flowHarmonicClip, 0.11f * sfxVolume);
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

        public void PlayDashWhoosh(int dashLevel = 1)
        {
            if (_muted || _sfxSource == null || _dashWhooshClip == null) return;
            float t = (Mathf.Clamp(dashLevel, 1, 10) - 1) / 9f;
            _sfxSource.pitch = Mathf.Lerp(1.08f, 0.88f, t) + Random.Range(-0.02f, 0.02f);
            float vol = Mathf.Lerp(0.56f, 0.88f, t);
            _sfxSource.PlayOneShot(_dashWhooshClip, vol * sfxVolume);
        }

        public void PlayLeviathanCall()
        {
            if (_muted || _sfxSource == null || _leviathanCallClip == null) return;
            _sfxSource.pitch = Random.Range(0.95f, 1.03f);
            _sfxSource.PlayOneShot(_leviathanCallClip, 0.90f * sfxVolume);
        }

        public void PlayBichopediaRegister()
        {
            if (_muted || _sfxSource == null || _bichopediaChimeClip == null) return;
            _sfxSource.pitch = 1.0f;
            _sfxSource.PlayOneShot(_bichopediaChimeClip, 0.44f * sfxVolume);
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

        public void PlayLevelUpFanfare()
        {
            if (_muted || _sfxSource == null || _levelUpClip == null) return;
            _sfxSource.pitch = 1.0f;
            _sfxSource.PlayOneShot(_levelUpClip, 0.84f * sfxVolume);
        }

        public void PlayDashKnockbackImpact()
        {
            if (_muted || _sfxSource == null || _dashKnockbackClip == null) return;
            _sfxSource.pitch = Random.Range(0.95f, 1.06f);
            _sfxSource.PlayOneShot(_dashKnockbackClip, 0.88f * sfxVolume);
        }

        public void PlayLeviathanCharge()
        {
            if (_muted || _sfxSource == null || _leviathanChargeClip == null) return;
            _sfxSource.pitch = Random.Range(0.96f, 1.03f);
            _sfxSource.PlayOneShot(_leviathanChargeClip, 0.78f * sfxVolume);
        }

        public void PlayLeviathanDischarge()
        {
            if (_muted || _sfxSource == null || _leviathanDischargeClip == null) return;
            _sfxSource.pitch = 1.0f;
            _sfxSource.PlayOneShot(_leviathanDischargeClip, 0.94f * sfxVolume);
        }

        public void PlayLethalWarningTick(float danger01)
        {
            if (_muted || _sfxSource == null || _lethalWarningClip == null) return;
            float d = Mathf.Clamp01(danger01);
            _sfxSource.pitch = Mathf.Lerp(0.84f, 1.38f, d);
            _sfxSource.PlayOneShot(_lethalWarningClip, Mathf.Lerp(0.32f, 0.72f, d) * sfxVolume);
        }

        public void PlayLethalLysis()
        {
            if (_muted || _sfxSource == null || _lethalLysisClip == null) return;
            _sfxSource.pitch = 1.0f;
            _sfxSource.PlayOneShot(_lethalLysisClip, 0.92f * sfxVolume);
        }

        public void PlayAbilityReadyGlint()
        {
            if (_muted || _sfxSource == null || _abilityGlintClip == null) return;
            _sfxSource.pitch = Random.Range(0.98f, 1.04f);
            _sfxSource.PlayOneShot(_abilityGlintClip, 0.34f * sfxVolume);
        }

        public void PlayMutagenicSpawn()
        {
            if (_muted || _sfxSource == null || _mutagenicSpawnClip == null) return;
            _sfxSource.pitch = 1.0f;
            _sfxSource.PlayOneShot(_mutagenicSpawnClip, 0.88f * sfxVolume);
        }

        public void PlayMutagenicPickup()
        {
            if (_muted || _sfxSource == null || _mutagenicPickupClip == null) return;
            _sfxSource.pitch = 1.02f;
            _sfxSource.PlayOneShot(_mutagenicPickupClip, 0.90f * sfxVolume);
        }

        public void PlayLeviathanMutagenicDevour()
        {
            if (_muted || _sfxSource == null || _leviathanDevourMutagenicClip == null) return;
            _sfxSource.pitch = 0.94f;
            _sfxSource.PlayOneShot(_leviathanDevourMutagenicClip, 0.96f * sfxVolume);
        }

        public void PlayDemoEndFanfare()
        {
            if (_muted || _sfxSource == null || _demoEndFanfareClip == null) return;
            _sfxSource.pitch = 1.0f;
            _sfxSource.PlayOneShot(_demoEndFanfareClip, 0.92f * sfxVolume);
        }

        public void PlayMutagenicFrenzyStart()
        {
            if (_muted || _sfxSource == null || _mutagenicFrenzyClip == null) return;
            _sfxSource.pitch = 1.0f;
            _sfxSource.PlayOneShot(_mutagenicFrenzyClip, 0.96f * sfxVolume);
        }

        public void PlayLeviathanDamageHit()
        {
            if (_muted || _sfxSource == null || _leviathanDamageClip == null) return;
            _sfxSource.pitch = Random.Range(0.92f, 1.08f);
            _sfxSource.PlayOneShot(_leviathanDamageClip, 0.88f * sfxVolume);
        }

        public void PlayLeviathanDefeated()
        {
            if (_muted || _sfxSource == null || _leviathanDefeatedClip == null) return;
            _sfxSource.pitch = 1.0f;
            _sfxSource.PlayOneShot(_leviathanDefeatedClip, 0.98f * sfxVolume);
        }

        public void PlayDetritusImpact()
        {
            if (_muted || _sfxSource == null || _detritusImpactClip == null) return;
            _sfxSource.pitch = Random.Range(0.94f, 1.04f);
            _sfxSource.PlayOneShot(_detritusImpactClip, 0.88f * sfxVolume);
        }

        public void PlayCatalyticEnzymePickup()
        {
            if (_muted || _sfxSource == null || _catalyticPickupClip == null) return;
            _sfxSource.pitch = 1.0f;
            _sfxSource.PlayOneShot(_catalyticPickupClip, 0.90f * sfxVolume);
        }

        public void PlayLeviathanDuelRoar()
        {
            if (_muted || _sfxSource == null || _duelRoarClip == null) return;
            _sfxSource.pitch = Random.Range(0.95f, 1.03f);
            _sfxSource.PlayOneShot(_duelRoarClip, 0.94f * sfxVolume);
        }

        public void PlayLeviathanDuelImpact()
        {
            if (_muted || _sfxSource == null || _duelImpactClip == null) return;
            _sfxSource.pitch = Random.Range(0.92f, 1.08f);
            _sfxSource.PlayOneShot(_duelImpactClip, 0.86f * sfxVolume);
        }

        public void PlayBranchMasteredFanfare()
        {
            if (_muted || _sfxSource == null || _branchMasteredClip == null) return;
            _sfxSource.pitch = 1.0f;
            _sfxSource.PlayOneShot(_branchMasteredClip, 0.94f * sfxVolume);
        }

        public void PlayApexPredatorFanfare()
        {
            if (_muted || _sfxSource == null || _apexPredatorClip == null) return;
            _sfxSource.pitch = 1.0f;
            _sfxSource.PlayOneShot(_apexPredatorClip, 0.98f * sfxVolume);
        }

        public void PlaySeismicLeapLaunch()
        {
            if (_muted || _sfxSource == null || _leapLaunchClip == null) return;
            _sfxSource.pitch = Random.Range(0.95f, 1.06f);
            _sfxSource.PlayOneShot(_leapLaunchClip, 0.85f * sfxVolume);
        }

        public void PlaySeismicLeapLanding()
        {
            if (_muted || _sfxSource == null || _leapLandClip == null) return;
            _sfxSource.pitch = Random.Range(0.92f, 1.02f);
            _sfxSource.PlayOneShot(_leapLandClip, 0.96f * sfxVolume);
        }

        public void PlayLeviathanHeavyFootstep(float attenuation01)
        {
            float att = Mathf.Clamp01(attenuation01);
            if (_muted || _sfxSource == null || _heavyFootstepClip == null || att <= 0.02f) return;
            _sfxSource.pitch = Random.Range(0.84f, 0.98f);
            _sfxSource.PlayOneShot(_heavyFootstepClip, (0.34f + 0.66f * att) * sfxVolume);
        }

        public void PlayTerrestrialFootstep(float speedNorm = 0.5f)
        {
            if (_muted || _sfxSource == null || _terrestrialFootstepClip == null) return;
            float now = Time.unscaledTime;
            if (now - _lastFootstepTime < 0.16f) return;
            _lastFootstepTime = now;
            _sfxSource.pitch = Random.Range(0.90f, 1.12f);
            _sfxSource.PlayOneShot(_terrestrialFootstepClip, Mathf.Lerp(0.22f, 0.42f, Mathf.Clamp01(speedNorm)) * sfxVolume);
        }

        public void PlayTerrestrialSkid()
        {
            if (_muted || _sfxSource == null || _terrestrialSkidClip == null) return;
            float now = Time.unscaledTime;
            if (now - _lastSkidTime < 0.22f) return;
            _lastSkidTime = now;
            _sfxSource.pitch = Random.Range(0.94f, 1.08f);
            _sfxSource.PlayOneShot(_terrestrialSkidClip, 0.46f * sfxVolume);
        }

        public void PlayTerrestrialDash(int dashLevel = 1)
        {
            if (_muted || _sfxSource == null || _terrestrialDashClip == null) return;
            float t = (Mathf.Clamp(dashLevel, 1, 10) - 1) / 9f;
            _sfxSource.pitch = Mathf.Lerp(1.06f, 0.88f, t) + Random.Range(-0.02f, 0.02f);
            _sfxSource.PlayOneShot(_terrestrialDashClip, Mathf.Lerp(0.62f, 0.92f, t) * sfxVolume);
        }

        public void PlayCanopyTrufflePickup()
        {
            if (_muted || _sfxSource == null || _canopyTruffleClip == null) return;
            _sfxSource.pitch = Random.Range(0.98f, 1.04f);
            _sfxSource.PlayOneShot(_canopyTruffleClip, 0.88f * sfxVolume);
        }

        public void PlayColossalTrufflePickup()
        {
            if (_muted || _sfxSource == null || _colossalTruffleClip == null) return;
            _sfxSource.pitch = Random.Range(0.98f, 1.02f);
            _sfxSource.PlayOneShot(_colossalTruffleClip, 0.94f * sfxVolume);
        }

        public void PlayMotherNodeAwaken()
        {
            if (_muted || _sfxSource == null || _motherNodeAwakenClip == null) return;
            _sfxSource.pitch = Random.Range(0.97f, 1.03f);
            _sfxSource.PlayOneShot(_motherNodeAwakenClip, 0.90f * sfxVolume);
        }

        public void PlayColossusQuakeTelegraph()
        {
            if (_muted || _sfxSource == null || _colossusQuakeTelegraphClip == null) return;
            _sfxSource.pitch = Random.Range(0.94f, 1.02f);
            _sfxSource.PlayOneShot(_colossusQuakeTelegraphClip, 0.92f * sfxVolume);
        }

        public void PlayColossusQuakeSlam()
        {
            if (_muted || _sfxSource == null || _colossusQuakeSlamClip == null) return;
            _sfxSource.pitch = Random.Range(0.93f, 1.02f);
            _sfxSource.PlayOneShot(_colossusQuakeSlamClip, 0.98f * sfxVolume);
        }

        public void PlayRockImpactThud()
        {
            if (_muted || _sfxSource == null || _rockImpactThudClip == null) return;
            _sfxSource.pitch = Random.Range(0.88f, 1.08f);
            _sfxSource.PlayOneShot(_rockImpactThudClip, 0.86f * sfxVolume);
        }

        public void PlayVenomSpray()
        {
            VenomSprayPlayCountDebug++;
            if (_muted || _sfxSource == null || _venomSprayClip == null) return;
            _sfxSource.pitch = Random.Range(0.95f, 1.05f);
            _sfxSource.PlayOneShot(_venomSprayClip, 0.88f * sfxVolume);
        }

        public void PlayPropCrush(float attenuation01 = 1f)
        {
            PropCrushPlayCountDebug++;
            if (_muted || _sfxSource == null || _propCrushClip == null) return;
            float now = Time.unscaledTime;
            if (now - _lastPropCrushTime < 0.08f) return;
            _lastPropCrushTime = now;
            float att = Mathf.Clamp01(attenuation01);
            _sfxSource.pitch = Random.Range(0.86f, 1.04f);
            _sfxSource.PlayOneShot(_propCrushClip, Mathf.Lerp(0.28f, 0.95f, att) * sfxVolume);
        }

        public void PlaySpineVolleyCrack()
        {
            if (_muted || _sfxSource == null || _spineVolleyCrackClip == null) return;
            _sfxSource.pitch = Random.Range(0.95f, 1.07f);
            _sfxSource.PlayOneShot(_spineVolleyCrackClip, 0.88f * sfxVolume);
        }

        public void PlayBleedKillImpact()
        {
            if (_muted || _sfxSource == null || _bleedKillSnapClip == null) return;
            _sfxSource.pitch = Random.Range(0.90f, 1.05f);
            _sfxSource.PlayOneShot(_bleedKillSnapClip, 0.82f * sfxVolume);
        }

        public void PlayBroodDispatchChime()
        {
            if (_muted || _sfxSource == null || _broodDispatchChimeClip == null) return;
            _sfxSource.pitch = Random.Range(0.98f, 1.04f);
            _sfxSource.PlayOneShot(_broodDispatchChimeClip, 0.72f * sfxVolume);
        }

        public void PlayElectrolyticZap(bool isOverload = false)
        {
            if (_muted || _sfxSource == null || _electrolyticZapClip == null) return;
            _sfxSource.pitch = isOverload ? Random.Range(0.86f, 0.95f) : Random.Range(1.02f, 1.14f);
            _sfxSource.PlayOneShot(_electrolyticZapClip, (isOverload ? 0.92f : 0.76f) * sfxVolume);
        }

        public void PlaySanctuaryBloomChime()
        {
            if (_muted || _sfxSource == null || _sanctuaryBloomChimeClip == null) return;
            _sfxSource.pitch = Random.Range(0.98f, 1.03f);
            _sfxSource.PlayOneShot(_sanctuaryBloomChimeClip, 0.68f * sfxVolume);
        }

        private void SynthesizeClips()
        {
            const int sr = 44100;
            _ambientDroneClip = CreateSubAquaticDrone("Primordia_AmbientDrone", sr, 8.0f);
            _liquidPulseClip = CreateLiquidPulse("Primordia_LiquidPulse", sr, 0.24f);

            for (int i = 0; i < PentatonicHz.Length; i++)
            {
                float f = PentatonicHz[i];
                _atpNotes[i] = CreatePentatonicDroplet($"Primordia_ATP_{i}", sr, f * 0.75f, 0.14f, warm: true);
                _arnNotes[i] = CreatePentatonicDroplet($"Primordia_ARN_{i}", sr, f, 0.19f, warm: false);
                _plasmidNotes[i] = CreatePentatonicPlasmid($"Primordia_Plasmid_{i}", sr, f, 0.28f);
            }

            _flowHarmonicClip = CreateHarmonicPad("Primordia_FlowHarmonic", sr, new[] { 392.00f, 523.25f }, 0.14f);
            _eventAlertClip = CreateHarmonicPad("Primordia_EventAlert", sr, new[] { 261.63f, 329.63f, 392.00f }, 0.48f);
            _drainPulseClip = CreateLiquidPulse("Primordia_CystDrainPulse", sr, 0.12f, 180f, 260f, 0.30f);
            _cystBurstClip = CreateCystBurstShower("Primordia_CystBurst", sr, 0.85f);
            _mutationChordClip = CreateUpgradeImpactChord("Primordia_MutationChord", sr, 0.56f);
            _metamorphosisClip = CreateMetamorphosisChord("Primordia_Metamorphosis", sr, 1.45f);
            _scaleExpandClip = CreateScaleExpansionSweep("Primordia_ScaleExpand", sr, 2.2f);
            _uiSubtleClip = CreateLiquidPulse("Primordia_UiClick", sr, 0.055f, 360f, 210f, 0.20f);
            _dashWhooshClip = CreateDashSurgeClip("Primordia_DashWhoosh", sr, 0.34f);
            _milestoneFanfareClip = CreateHarmonicPad("Primordia_MilestoneFanfare", sr, new[] { 196.00f, 261.63f, 329.63f, 392.00f, 523.25f }, 0.85f);
            _vortexImplosionClip = CreateVortexImplosionClip("Primordia_VortexImplosion", sr, 0.92f);
            _predatorWarningClip = CreateLiquidPulse("Primordia_PredatorWarn", sr, 0.22f, 410f, 210f, 0.46f);
            _predatorHitClip = CreateLiquidPulse("Primordia_PredatorHit", sr, 0.26f, 190f, 68f, 0.68f);
            _predatorDevourClip = CreateUpgradeImpactChord("Primordia_PredatorDevour", sr, 0.62f);
            _orbRecoverClip = CreatePentatonicDroplet("Primordia_OrbRecover", sr, 587.33f, 0.15f, warm: false);
            _leviathanCallClip = CreateLeviathanCallClip("Primordia_LeviathanCall", sr, 2.35f);
            _bichopediaChimeClip = CreateHarmonicPad("Primordia_BichopediaChime", sr, new[] { 392.00f, 523.25f }, 0.24f);
            _levelUpClip = CreateHarmonicPad("Primordia_LevelUpFanfare", sr, new[] { 293.66f, 392.00f, 493.88f, 587.33f, 783.99f }, 0.78f);
            _dashKnockbackClip = CreateLiquidPulse("Primordia_DashKnockback", sr, 0.24f, 240f, 54f, 0.84f);
            _leviathanChargeClip = CreateLeviathanChargeClip("Primordia_LeviathanCharge", sr, 2.15f);
            _leviathanDischargeClip = CreateCystBurstShower("Primordia_LeviathanDischarge", sr, 1.05f);
            _lethalWarningClip = CreateLethalWarningClip("Primordia_LethalWarn", sr, 0.24f);
            _lethalLysisClip = CreateLethalLysisClip("Primordia_LethalLysis", sr, 0.72f);
            _abilityGlintClip = CreatePentatonicDroplet("Primordia_AbilityGlint", sr, 783.99f, 0.16f, warm: false);
            _mutagenicSpawnClip = CreateHarmonicPad("Primordia_MutagenicSpawn", sr, new[] { 329.63f, 440.00f, 659.25f, 880.00f }, 0.92f);
            _mutagenicPickupClip = CreateHarmonicPad("Primordia_MutagenicPickup", sr, new[] { 392.00f, 523.25f, 659.25f, 783.99f }, 0.72f);
            _leviathanDevourMutagenicClip = CreateLeviathanCallClip("Primordia_LeviathanMutagenicDevour", sr, 1.55f);
            _demoEndFanfareClip = CreateHarmonicPad("Primordia_DemoEndFanfare", sr, new[] { 261.63f, 329.63f, 392.00f, 523.25f, 659.25f }, 1.65f);
            _mutagenicFrenzyClip = CreateHarmonicPad("Primordia_MutagenicFrenzy", sr, new[] { 392.00f, 523.25f, 659.25f, 783.99f, 1046.50f }, 1.25f);
            _leviathanDamageClip = CreateLiquidPulse("Primordia_LeviathanHit", sr, 0.22f, 160f, 52f, 0.86f);
            _leviathanDefeatedClip = CreateCystBurstShower("Primordia_LeviathanDefeated", sr, 1.45f);
            _detritusImpactClip = CreateDetritusImpactClip("Primordia_DetritusImpact", sr, 0.68f);
            _catalyticPickupClip = CreateHarmonicPad("Primordia_CatalyticEnzyme", sr, new[] { 440.00f, 554.37f, 659.25f, 880.00f, 1108.73f }, 0.62f);
            _duelRoarClip = CreateLeviathanDuelRoarClip("Primordia_DuelRoar", sr, 1.45f);
            _duelImpactClip = CreateDuelImpactClip("Primordia_DuelImpact", sr, 0.46f);
            _branchMasteredClip = CreateBranchMasteredClip("Primordia_BranchMastered", sr, 1.38f);
            _apexPredatorClip = CreateApexPredatorClip("Primordia_ApexPredator", sr, 1.52f);
            _leapLaunchClip = CreateTerrestrialLeapLaunchClip("Primordia_LeapLaunch", sr, 0.28f);
            _leapLandClip = CreateTerrestrialLeapLandClip("Primordia_SeismicLeapLand", sr, 0.56f);
            _heavyFootstepClip = CreateHeavyFootstepClip("Primordia_HeavyFootstep", sr, 0.52f);

            // Banco terrestre exclusivo de III. Era Micorrizica (cero drone submarino / cero burbujas)
            _terrestrialForestAmbientClip = CreateTerrestrialForestAmbient("Primordia_ForestAmbient", sr, 8.0f);
            _terrestrialFootstepClip = CreateTerrestrialFootstepClip("Primordia_EarthFootstep", sr, 0.14f);
            _terrestrialSkidClip = CreateTerrestrialSkidClip("Primordia_EarthSkid", sr, 0.24f);
            _terrestrialDashClip = CreateTerrestrialDashClip("Primordia_EarthDash", sr, 0.36f);
            for (int i = 0; i < PentatonicHz.Length; i++)
            {
                float f = PentatonicHz[i];
                _terrestrialAtpNotes[i] = CreateTerrestrialOrganicPluck($"Primordia_EarthSpore_{i}", sr, f * 0.75f, 0.15f, earthyBody: true);
                _terrestrialArnNotes[i] = CreateTerrestrialOrganicPluck($"Primordia_EarthHypha_{i}", sr, f, 0.20f, earthyBody: false);
                _terrestrialPlasmidNotes[i] = CreateTerrestrialTruffleChime($"Primordia_EarthTruffle_{i}", sr, f, 0.28f);
            }
            _canopyTruffleClip = CreateHarmonicPad("Primordia_CanopyTruffle", sr, new[] { 329.63f, 440.00f, 587.33f, 783.99f }, 0.62f);
            _colossalTruffleClip = CreateHarmonicPad("Primordia_ColossalTruffle", sr, new[] { 293.66f, 440.00f, 587.33f, 880.00f }, 0.78f);
            _motherNodeAwakenClip = CreateMotherNodeResonanceClip("Primordia_MotherNodeAwaken", sr, 1.10f);
            _colossusQuakeTelegraphClip = CreateColossusQuakeTelegraphClip("Primordia_QuakeTelegraph", sr, 1.05f);
            _colossusQuakeSlamClip = CreateColossusQuakeSlamClip("Primordia_QuakeSlam", sr, 0.92f);
            _rockImpactThudClip = CreateRockImpactThudClip("Primordia_RockImpactThud", sr, 0.38f);
            _venomSprayClip = CreateVenomSprayClip("Primordia_VenomSpray", sr, 1.35f);
            _propCrushClip = CreatePropCrushClip("Primordia_PropCrush", sr, 0.52f);
            _spineVolleyCrackClip = CreateSpineVolleyCrackClip("Primordia_SpineVolleyCrack", sr, 0.24f);
            _bleedKillSnapClip = CreateBleedKillSnapClip("Primordia_BleedKillSnap", sr, 0.30f);
            _broodDispatchChimeClip = CreateBroodDispatchChimeClip("Primordia_BroodDispatchChime", sr, 0.52f);
            _electrolyticZapClip = CreateElectrolyticZapClip("Primordia_ElectrolyticZap", sr, 0.32f);
            _sanctuaryBloomChimeClip = CreateHarmonicPad("Primordia_SanctuaryBloom", sr, new[] { 261.63f, 392.00f, 523.25f, 659.25f }, 0.72f);
        }

        private static AudioClip CreatePentatonicDroplet(string name, int sr, float freq, float dur, bool warm)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(sr * dur));
            float[] data = new float[n];
            double phase = 0.0;
            for (int i = 0; i < n; i++)
            {
                float u = (float)i / n;
                // Gota organica / marimba subacuatica: leve curvatura liquida al inicio sin pitido senoidal agudo
                float fInst = freq * (u < 0.18f ? Mathf.Lerp(1.08f, 1.0f, u / 0.18f) : 1.0f);
                phase += (2.0 * System.Math.PI * fInst) / sr;
                float attack = Mathf.Clamp01(u / 0.075f);
                float env = attack * Mathf.Pow(1f - u, warm ? 2.6f : 3.0f);
                float fundamental = Mathf.Sin((float)phase) * 0.78f;
                float overtone = Mathf.Sin((float)(phase * (warm ? 1.5 : 2.0))) * (warm ? 0.10f : 0.14f) * Mathf.Exp(-u * 6.0f);
                data[i] = Mathf.Clamp((fundamental + overtone) * env * 0.68f, -0.9f, 0.9f);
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
                float env = Mathf.Clamp01(u / 0.055f) * Mathf.Pow(1f - u, 2.4f);
                float v1 = Mathf.Sin(2f * Mathf.PI * freq * t) * 0.58f;
                float v2 = Mathf.Sin(2f * Mathf.PI * (freq * 1.498f) * t) * 0.24f;
                float v3 = Mathf.Sin(2f * Mathf.PI * (freq * 2.0f) * t) * 0.12f * Mathf.Exp(-u * 4.5f);
                data[i] = Mathf.Clamp((v1 + v2 + v3) * env * 0.72f, -0.9f, 0.9f);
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
            float baseFreq = 52f;
            float lp = 0f;
            uint rng = 0x9E3779B9u;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / sr;
                float u = (float)i / n;
                float mod = 0.65f + 0.35f * Mathf.Sin(2f * Mathf.PI * u * 2f);
                float sub = Mathf.Sin(2f * Mathf.PI * baseFreq * t) * 0.30f;
                float fifth = Mathf.Sin(2f * Mathf.PI * (baseFreq * 1.5f) * t + 0.4f) * 0.14f * mod;
                float octave = Mathf.Sin(2f * Mathf.PI * (baseFreq * 2.0f) * t + 1.1f) * 0.07f;
                rng = rng * 1664525u + 1013904223u;
                float white = ((rng & 0xFFFFu) / 32767.5f) - 1f;
                lp = Mathf.Lerp(lp, white, 0.015f);
                float currentFlow = lp * (0.12f + 0.06f * Mathf.Sin(2f * Mathf.PI * u));
                data[i] = Mathf.Clamp((sub + fifth + octave + currentFlow) * 0.42f, -0.9f, 0.9f);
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
            // Whoosh hidrodinamico con cuerpo (ruido de agua filtrado + pulso sub-grave, sin silbido agudo)
            int n = Mathf.Max(1, Mathf.RoundToInt(sr * dur));
            float[] data = new float[n];
            double subPhase = 0.0;
            float lp1 = 0f;
            float lp2 = 0f;
            uint rng = 0x6A09E667u;
            for (int i = 0; i < n; i++)
            {
                float u = (float)i / n;
                float fSub = Mathf.Lerp(82f, 38f, Mathf.Sqrt(u));
                subPhase += (2.0 * System.Math.PI * fSub) / sr;
                float subEnv = Mathf.Clamp01(u / 0.08f) * Mathf.Exp(-u * 6.5f);
                float sub = Mathf.Sin((float)subPhase) * subEnv * 0.56f;

                rng = rng * 1664525u + 1013904223u;
                float white = ((rng & 0xFFFFu) / 32767.5f) - 1f;
                float cutoff = Mathf.Lerp(0.16f, 0.035f, u);
                lp1 = Mathf.Lerp(lp1, white, cutoff);
                lp2 = Mathf.Lerp(lp2, lp1, 0.14f);
                float rushEnv = Mathf.Sin(Mathf.Min(1f, u * 5.5f) * Mathf.PI * 0.5f) * Mathf.Pow(1f - u, 1.55f);
                float waterRush = lp2 * rushEnv * 0.85f;

                data[i] = Mathf.Clamp(sub + waterRush, -0.92f, 0.92f);
            }
            AudioClip clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateLeviathanCallClip(string name, int sr, float dur)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(sr * dur));
            float[] data = new float[n];
            double pSub = 0.0;
            double pCall = 0.0;
            for (int i = 0; i < n; i++)
            {
                float u = (float)i / n;
                float fSub = Mathf.Lerp(50f, 34f, u);
                float fCall = Mathf.Lerp(118f, 82f, Mathf.Pow(u, 0.8f));
                pSub += (2.0 * System.Math.PI * fSub) / sr;
                pCall += (2.0 * System.Math.PI * fCall) / sr;
                float env = Mathf.Sin(Mathf.Min(1f, u * 4.5f) * Mathf.PI * 0.5f) * Mathf.Pow(1f - u, 1.35f);
                float s = Mathf.Sin((float)pSub) * 0.62f + Mathf.Sin((float)pCall) * 0.28f + Mathf.Sin((float)(pCall * 1.5)) * 0.10f;
                data[i] = Mathf.Clamp(s * env * 0.84f, -0.95f, 0.95f);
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

        private static AudioClip CreateLeviathanChargeClip(string name, int sr, float dur)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(sr * dur));
            float[] data = new float[n];
            double pLow = 0.0;
            double pMid = 0.0;
            for (int i = 0; i < n; i++)
            {
                float u = (float)i / n;
                float fLow = Mathf.Lerp(42f, 92f, u * u);
                float fMid = Mathf.Lerp(96f, 224f, Mathf.Pow(u, 1.4f));
                pLow += (2.0 * System.Math.PI * fLow) / sr;
                pMid += (2.0 * System.Math.PI * fMid) / sr;
                float env = Mathf.Pow(u, 0.75f) * Mathf.Clamp01((1f - u) / 0.08f);
                float rumble = Mathf.Sin((float)pLow) * 0.62f + Mathf.Sin((float)pMid) * 0.26f;
                data[i] = Mathf.Clamp(rumble * env * 0.82f, -0.94f, 0.94f);
            }
            AudioClip clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateLethalWarningClip(string name, int sr, float dur)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(sr * dur));
            float[] data = new float[n];
            uint rng = 0x517CC1B7u;
            float lp = 0f;
            double pLow = 0.0;
            for (int i = 0; i < n; i++)
            {
                float u = (float)i / n;
                float env = Mathf.Clamp01(u / 0.12f) * Mathf.Exp(-u * 5.2f);
                pLow += (2.0 * System.Math.PI * Mathf.Lerp(95f, 62f, u)) / sr;
                rng = rng * 1664525u + 1013904223u;
                float white = ((rng & 0xFFFFu) / 32767.5f) - 1f;
                lp = Mathf.Lerp(lp, white, 0.18f);
                data[i] = Mathf.Clamp((Mathf.Sin((float)pLow) * 0.52f + lp * 0.44f) * env, -0.9f, 0.9f);
            }
            AudioClip clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateLethalLysisClip(string name, int sr, float dur)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(sr * dur));
            float[] data = new float[n];
            uint rng = 0xA24BAED4u;
            float lp = 0f;
            double pSub = 0.0;
            for (int i = 0; i < n; i++)
            {
                float u = (float)i / n;
                float env = Mathf.Clamp01(u / 0.04f) * Mathf.Pow(1f - u, 1.85f);
                float fSub = Mathf.Lerp(135f, 34f, Mathf.Sqrt(u));
                pSub += (2.0 * System.Math.PI * fSub) / sr;
                rng = rng * 1664525u + 1013904223u;
                float white = ((rng & 0xFFFFu) / 32767.5f) - 1f;
                lp = Mathf.Lerp(lp, white, Mathf.Lerp(0.28f, 0.05f, u));
                data[i] = Mathf.Clamp((Mathf.Sin((float)pSub) * 0.65f + lp * 0.55f) * env, -0.94f, 0.94f);
            }
            AudioClip clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateDetritusImpactClip(string name, int sr, float dur)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(sr * dur));
            float[] data = new float[n];
            double pSub = 0.0;
            uint rng = 0x3C6EF372u;
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / sr;
                float u = (float)i / n;
                float fSub = Mathf.Lerp(96f, 34f, Mathf.Sqrt(u));
                pSub += (2.0 * System.Math.PI * fSub) / sr;
                float subEnv = Mathf.Clamp01(u / 0.04f) * Mathf.Exp(-u * 4.8f);
                float thud = Mathf.Sin((float)pSub) * subEnv * 0.62f;

                rng = rng * 1664525u + 1013904223u;
                float white = ((rng & 0xFFFFu) / 32767.5f) - 1f;
                lp = Mathf.Lerp(lp, white, 0.08f);
                float splash = lp * Mathf.Exp(-u * 6.0f) * 0.36f;

                float bubbles = 0f;
                for (int b = 0; b < 4; b++)
                {
                    float dly = 0.09f + b * 0.11f;
                    if (t >= dly)
                    {
                        float lt = t - dly;
                        float bf = Mathf.Lerp(170f + b * 55f, 320f + b * 70f, Mathf.Clamp01(lt / 0.10f));
                        bubbles += Mathf.Sin(2f * Mathf.PI * bf * lt) * Mathf.Exp(-lt * 18f) * 0.18f;
                    }
                }
                data[i] = Mathf.Clamp(thud + splash + bubbles, -0.94f, 0.94f);
            }
            AudioClip clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateLeviathanDuelRoarClip(string name, int sr, float dur)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(sr * dur));
            float[] data = new float[n];
            double pA = 0.0;
            double pB = 0.0;
            for (int i = 0; i < n; i++)
            {
                float u = (float)i / n;
                float fA = Mathf.Lerp(56f, 36f, u) + Mathf.Sin(u * 14f) * 3.5f;
                float fB = Mathf.Lerp(92f, 64f, Mathf.Pow(u, 0.7f));
                pA += (2.0 * System.Math.PI * fA) / sr;
                pB += (2.0 * System.Math.PI * fB) / sr;
                float env = Mathf.Sin(Mathf.Min(1f, u * 5.2f) * Mathf.PI * 0.5f) * Mathf.Pow(1f - u, 1.15f);
                float s = Mathf.Sin((float)pA) * 0.56f + Mathf.Sin((float)pB) * 0.30f + Mathf.Sin((float)(pB * 1.498)) * 0.14f;
                data[i] = Mathf.Clamp(s * env * 0.88f, -0.95f, 0.95f);
            }
            AudioClip clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateDuelImpactClip(string name, int sr, float dur)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(sr * dur));
            float[] data = new float[n];
            double pSub = 0.0;
            double pCrack = 0.0;
            for (int i = 0; i < n; i++)
            {
                float u = (float)i / n;
                float fSub = Mathf.Lerp(120f, 30f, Mathf.Sqrt(u));
                float fCrack = Mathf.Lerp(520f, 180f, u);
                pSub += (2.0 * System.Math.PI * fSub) / sr;
                pCrack += (2.0 * System.Math.PI * fCrack) / sr;
                float sub = Mathf.Sin((float)pSub) * Mathf.Exp(-u * 6.2f) * 0.72f;
                float crack = Mathf.Sin((float)pCrack) * Mathf.Exp(-u * 13.0f) * 0.28f;
                data[i] = Mathf.Clamp(sub + crack, -0.94f, 0.94f);
            }
            AudioClip clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateBranchMasteredClip(string name, int sr, float dur)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(sr * dur));
            float[] data = new float[n];
            float[] notes = { 261.63f, 329.63f, 392.00f, 523.25f, 659.25f, 783.99f };
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / sr;
                float u = (float)i / n;
                float masterEnv = Mathf.Sin(Mathf.Min(1f, u * 6.5f) * Mathf.PI * 0.5f) * Mathf.Pow(Mathf.Max(0f, 1f - u), 1.35f);
                float mix = Mathf.Sin(2f * Mathf.PI * 130.81f * t) * 0.22f * Mathf.Exp(-u * 2.2f);
                for (int k = 0; k < notes.Length; k++)
                {
                    float dly = k * 0.055f;
                    if (t >= dly)
                    {
                        float lt = t - dly;
                        float chime = Mathf.Sin(2f * Mathf.PI * notes[k] * lt) + 0.25f * Mathf.Sin(2f * Mathf.PI * (notes[k] * 2f) * lt) * Mathf.Exp(-lt * 4.5f);
                        mix += chime * (0.20f / (1f + k * 0.10f));
                    }
                }
                data[i] = Mathf.Clamp(mix * masterEnv * 0.90f, -0.95f, 0.95f);
            }
            AudioClip clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateApexPredatorClip(string name, int sr, float dur)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(sr * dur));
            float[] data = new float[n];
            double pSub = 0.0;
            double pHorn = 0.0;
            float[] fanfare = { 196.00f, 293.66f, 392.00f, 587.33f };
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / sr;
                float u = (float)i / n;
                float fSub = Mathf.Lerp(118f, 44f, Mathf.Sqrt(u));
                float fHorn = Mathf.Lerp(146.83f, 220.00f, Mathf.Clamp01(u * 1.4f));
                pSub += (2.0 * System.Math.PI * fSub) / sr;
                pHorn += (2.0 * System.Math.PI * fHorn) / sr;

                float punch = Mathf.Sin((float)pSub) * Mathf.Exp(-u * 4.2f) * 0.56f;
                float brass = (Mathf.Sin((float)pHorn) * 0.34f + Mathf.Sin((float)(pHorn * 1.498)) * 0.18f) * Mathf.Clamp01(u / 0.08f) * Mathf.Pow(Mathf.Max(0f, 1f - u), 1.45f);
                float crest = 0f;
                for (int k = 0; k < fanfare.Length; k++)
                {
                    float dly = 0.08f + k * 0.075f;
                    if (t >= dly)
                    {
                        float lt = t - dly;
                        crest += Mathf.Sin(2f * Mathf.PI * fanfare[k] * lt) * Mathf.Exp(-lt * 2.8f) * 0.22f;
                    }
                }
                data[i] = Mathf.Clamp((punch + brass + crest) * 0.92f, -0.95f, 0.95f);
            }
            AudioClip clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateHeavyFootstepClip(string name, int sr, float dur)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(sr * dur));
            float[] data = new float[n];
            double phase = 0.0;
            uint rng = 0x517CC1B7u;
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float u = (float)i / n;
                float freq = Mathf.Lerp(78f, 22f, Mathf.Pow(u, 0.55f));
                phase += (2.0 * System.Math.PI * freq) / sr;
                float subEnv = Mathf.Clamp01(u / 0.025f) * Mathf.Exp(-u * 6.0f);
                float sub = Mathf.Sin((float)phase) * subEnv * 0.92f;
                rng = rng * 1664525u + 1013904223u;
                float white = ((rng & 0xFFFFu) / 32767.5f) - 1f;
                lp = Mathf.Lerp(lp, white, 0.07f);
                float crunch = lp * Mathf.Exp(-u * 9.0f) * 0.48f;
                data[i] = Mathf.Clamp(sub + crunch, -0.95f, 0.95f);
            }
            AudioClip clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateTerrestrialForestAmbient(string name, int sr, float dur)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(sr * dur));
            float[] raw = new float[n];
            uint rng = 0x9E3779B9u;
            float breezeLp = 0f;
            float leafBp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / sr;
                float swell = 0.55f + 0.45f * Mathf.Sin(2f * Mathf.PI * t * (2f / dur));
                // Resonancia profunda de bosque humedo (frecuencias enteras sobre dur=8s -> loop sin saltos)
                float cavern = Mathf.Sin(2f * Mathf.PI * 55.0f * t) * 0.14f +
                               Mathf.Sin(2f * Mathf.PI * 82.5f * t) * 0.09f +
                               Mathf.Sin(2f * Mathf.PI * 110.0f * t) * 0.05f * swell;
                rng = rng * 1664525u + 1013904223u;
                float white = ((rng & 0xFFFFu) / 32767.5f) - 1f;
                breezeLp = Mathf.Lerp(breezeLp, white, 0.028f);
                leafBp = Mathf.Lerp(leafBp, white - breezeLp, 0.08f);
                float wind = (breezeLp * 0.24f + leafBp * 0.16f) * (0.65f + 0.35f * swell);
                raw[i] = cavern + wind;
            }
            // Crossfade de bordes para loop 100% libre de clic
            int fadeLen = Mathf.Min(n / 8, sr / 2);
            float[] data = new float[n];
            for (int i = 0; i < n; i++) data[i] = raw[i];
            for (int i = 0; i < fadeLen; i++)
            {
                float w = i / (float)fadeLen;
                data[i] = Mathf.Lerp(raw[n - fadeLen + i], raw[i], w);
            }
            for (int i = 0; i < n; i++)
                data[i] = Mathf.Clamp(data[i] * 0.72f, -0.85f, 0.85f);
            AudioClip clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateTerrestrialFootstepClip(string name, int sr, float dur)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(sr * dur));
            float[] data = new float[n];
            uint rng = 0x243F6A88u;
            float lp = 0f;
            double thumpPhase = 0.0;
            for (int i = 0; i < n; i++)
            {
                float u = (float)i / n;
                float f = Mathf.Lerp(135f, 58f, u);
                thumpPhase += (2.0 * System.Math.PI * f) / sr;
                rng = rng * 1664525u + 1013904223u;
                float white = ((rng & 0xFFFFu) / 32767.5f) - 1f;
                lp = Mathf.Lerp(lp, white, 0.18f);
                float soil = lp * Mathf.Exp(-u * 14f) * 0.65f;
                float leaf = (white - lp) * Mathf.Exp(-u * 20f) * 0.32f;
                float step = Mathf.Sin((float)thumpPhase) * Mathf.Exp(-u * 16f) * 0.42f;
                data[i] = Mathf.Clamp((soil + leaf + step) * 0.85f, -0.92f, 0.92f);
            }
            AudioClip clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateTerrestrialSkidClip(string name, int sr, float dur)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(sr * dur));
            float[] data = new float[n];
            uint rng = 0x85A308D3u;
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float u = (float)i / n;
                rng = rng * 1664525u + 1013904223u;
                float white = ((rng & 0xFFFFu) / 32767.5f) - 1f;
                lp = Mathf.Lerp(lp, white, 0.14f);
                float scrape = (lp * 0.72f + (white - lp) * 0.35f) * Mathf.Sin(Mathf.Min(1f, u * 5f) * Mathf.PI * 0.5f) * Mathf.Exp(-u * 5.2f);
                data[i] = Mathf.Clamp(scrape * 0.88f, -0.92f, 0.92f);
            }
            AudioClip clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateTerrestrialDashClip(string name, int sr, float dur)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(sr * dur));
            float[] data = new float[n];
            uint rng = 0x13198A2Eu;
            double subP = 0.0;
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float u = (float)i / n;
                float f = Mathf.Lerp(95f, 42f, Mathf.Sqrt(u));
                subP += (2.0 * System.Math.PI * f) / sr;
                rng = rng * 1664525u + 1013904223u;
                float white = ((rng & 0xFFFFu) / 32767.5f) - 1f;
                lp = Mathf.Lerp(lp, white, 0.15f);
                float push = Mathf.Sin((float)subP) * Mathf.Exp(-u * 5.5f) * 0.62f;
                float dirt = lp * Mathf.Sin(Mathf.Min(1f, u * 6f) * Mathf.PI * 0.5f) * Mathf.Exp(-u * 4.5f) * 0.58f;
                data[i] = Mathf.Clamp((push + dirt) * 0.92f, -0.95f, 0.95f);
            }
            AudioClip clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateTerrestrialLeapLaunchClip(string name, int sr, float dur)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(sr * dur));
            float[] data = new float[n];
            double p = 0.0;
            uint rng = 0xA4093822u;
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float u = (float)i / n;
                float f = Mathf.Lerp(110f, 360f, Mathf.Sqrt(u));
                p += (2.0 * System.Math.PI * f) / sr;
                rng = rng * 1664525u + 1013904223u;
                float white = ((rng & 0xFFFFu) / 32767.5f) - 1f;
                lp = Mathf.Lerp(lp, white, 0.16f);
                float spring = Mathf.Sin((float)p) * Mathf.Clamp01(u / 0.06f) * Mathf.Exp(-u * 5.0f) * 0.65f;
                float kick = lp * Mathf.Exp(-u * 12f) * 0.45f;
                data[i] = Mathf.Clamp(spring + kick, -0.94f, 0.94f);
            }
            AudioClip clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateTerrestrialLeapLandClip(string name, int sr, float dur)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(sr * dur));
            float[] data = new float[n];
            double p = 0.0;
            uint rng = 0x299F31D0u;
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float u = (float)i / n;
                float f = Mathf.Lerp(118f, 28f, Mathf.Sqrt(u));
                p += (2.0 * System.Math.PI * f) / sr;
                rng = rng * 1664525u + 1013904223u;
                float white = ((rng & 0xFFFFu) / 32767.5f) - 1f;
                lp = Mathf.Lerp(lp, white, 0.12f);
                float sub = Mathf.Sin((float)p) * Mathf.Exp(-u * 5.2f) * 0.85f;
                float crunch = (lp * 0.55f + (white - lp) * 0.25f) * Mathf.Exp(-u * 9.5f);
                data[i] = Mathf.Clamp((sub + crunch) * 0.95f, -0.95f, 0.95f);
            }
            AudioClip clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateTerrestrialOrganicPluck(string name, int sr, float freq, float dur, bool earthyBody)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(sr * dur));
            float[] data = new float[n];
            uint rng = 0x082EFA98u;
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / sr;
                float u = (float)i / n;
                rng = rng * 1664525u + 1013904223u;
                float white = ((rng & 0xFFFFu) / 32767.5f) - 1f;
                lp = Mathf.Lerp(lp, white, 0.14f);
                float env = Mathf.Clamp01(u / 0.03f) * Mathf.Pow(1f - u, earthyBody ? 3.2f : 2.5f);
                float wood = Mathf.Sin(2f * Mathf.PI * freq * t) * 0.66f + Mathf.Sin(2f * Mathf.PI * (freq * 1.98f) * t) * 0.20f * Mathf.Exp(-u * 8f);
                float crisp = lp * Mathf.Exp(-u * 26f) * (earthyBody ? 0.28f : 0.16f);
                data[i] = Mathf.Clamp((wood * env + crisp) * 0.78f, -0.92f, 0.92f);
            }
            AudioClip clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateTerrestrialTruffleChime(string name, int sr, float freq, float dur)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(sr * dur));
            float[] data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / sr;
                float u = (float)i / n;
                float env = Mathf.Clamp01(u / 0.04f) * Mathf.Pow(1f - u, 2.2f);
                float chord = Mathf.Sin(2f * Mathf.PI * freq * t) * 0.50f
                            + Mathf.Sin(2f * Mathf.PI * (freq * 1.25f) * t) * 0.28f
                            + Mathf.Sin(2f * Mathf.PI * (freq * 1.50f) * t) * 0.22f;
                data[i] = Mathf.Clamp(chord * env * 0.80f, -0.92f, 0.92f);
            }
            AudioClip clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateMotherNodeResonanceClip(string name, int sr, float dur)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(sr * dur));
            float[] data = new float[n];
            float[] freqs = { 130.81f, 196.00f, 261.63f, 329.63f, 392.00f };
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / sr;
                float u = (float)i / n;
                float env = Mathf.Clamp01(u / 0.05f) * Mathf.Pow(1f - u, 1.45f);
                float mix = 0f;
                for (int k = 0; k < freqs.Length; k++)
                {
                    float dly = k * 0.06f;
                    if (t >= dly)
                    {
                        float lt = t - dly;
                        mix += Mathf.Sin(2f * Mathf.PI * freqs[k] * lt) * (0.28f / (1f + k * 0.15f)) * Mathf.Exp(-lt * 1.9f);
                    }
                }
                data[i] = Mathf.Clamp(mix * env * 1.15f, -0.95f, 0.95f);
            }
            AudioClip clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateColossusQuakeTelegraphClip(string name, int sr, float dur)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(sr * dur));
            float[] data = new float[n];
            double p = 0.0;
            uint rng = 0xEC4E6C89u;
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float u = (float)i / n;
                float f = Mathf.Lerp(42f, 76f, u) + Mathf.Sin(u * 22f) * 3f;
                p += (2.0 * System.Math.PI * f) / sr;
                rng = rng * 1664525u + 1013904223u;
                float white = ((rng & 0xFFFFu) / 32767.5f) - 1f;
                lp = Mathf.Lerp(lp, white, 0.08f);
                float build = Mathf.Sin(u * Mathf.PI) * 0.85f + u * 0.25f;
                float roar = Mathf.Sin((float)p) * 0.62f + Mathf.Sin((float)(p * 1.5)) * 0.24f;
                float crack = lp * (0.25f + 0.35f * Mathf.Sin(u * 35f) * Mathf.Sin(u * 35f));
                data[i] = Mathf.Clamp((roar + crack) * build * 0.90f, -0.95f, 0.95f);
            }
            AudioClip clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateColossusQuakeSlamClip(string name, int sr, float dur)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(sr * dur));
            float[] data = new float[n];
            double p = 0.0;
            uint rng = 0x452821E6u;
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float u = (float)i / n;
                float f = Mathf.Lerp(108f, 20f, Mathf.Pow(u, 0.45f));
                p += (2.0 * System.Math.PI * f) / sr;
                rng = rng * 1664525u + 1013904223u;
                float white = ((rng & 0xFFFFu) / 32767.5f) - 1f;
                lp = Mathf.Lerp(lp, white, 0.09f);
                float sub = Mathf.Sin((float)p) * Mathf.Exp(-u * 3.8f) * 0.92f;
                float rumble = lp * Mathf.Exp(-u * 4.5f) * 0.65f;
                float rockSnap = (white - lp) * Mathf.Exp(-u * 14f) * 0.32f;
                data[i] = Mathf.Clamp(sub + rumble + rockSnap, -0.96f, 0.96f);
            }
            AudioClip clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateRockImpactThudClip(string name, int sr, float dur)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(sr * dur));
            float[] data = new float[n];
            double p = 0.0;
            uint rng = 0x38D01377u;
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float u = (float)i / n;
                float f = Mathf.Lerp(155f, 34f, Mathf.Sqrt(u));
                p += (2.0 * System.Math.PI * f) / sr;
                rng = rng * 1664525u + 1013904223u;
                float white = ((rng & 0xFFFFu) / 32767.5f) - 1f;
                lp = Mathf.Lerp(lp, white, 0.14f);
                float thud = Mathf.Sin((float)p) * Mathf.Exp(-u * 7.5f) * 0.78f;
                float grit = (lp * 0.55f + (white - lp) * 0.25f) * Mathf.Exp(-u * 13f);
                data[i] = Mathf.Clamp((thud + grit) * 0.92f, -0.95f, 0.95f);
            }
            AudioClip clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateVenomSprayClip(string name, int sr, float dur)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(sr * dur));
            float[] data = new float[n];
            uint rng = 0x71A9C35Du;
            double glandPhase = 0.0;
            float bpLow = 0f;
            float bpBand = 0f;
            float prevWhite = 0f;
            float acidEnv = 0f;

            for (int i = 0; i < n; i++)
            {
                float t = (float)i / sr;
                float u = (float)i / n;

                rng = rng * 1664525u + 1013904223u;
                float white = ((rng & 0xFFFFu) / 32767.5f) - 1f;

                // Barrido pasabanda tipo rocio presurizado (2600 Hz -> 880 Hz)
                float centerHz = Mathf.Lerp(2600f, 880f, Mathf.Pow(u, 0.65f));
                float f = Mathf.Min(0.85f, 2f * Mathf.Sin(Mathf.PI * centerHz / sr));
                float q = 1f / 1.4f;
                float hp = white - bpLow - q * bpBand;
                bpBand += f * hp;
                bpLow += f * bpBand;

                float attack = Mathf.Clamp01(t / 0.025f);
                float sprayEnv = attack * (u < 0.22f ? 1.0f : Mathf.Exp(-(u - 0.22f) * 3.4f));

                // Expulsion glandular sub-grave
                float fGland = Mathf.Lerp(145f, 58f, Mathf.Sqrt(u));
                glandPhase += (2.0 * System.Math.PI * fGland) / sr;
                float gland = Mathf.Sin((float)glandPhase) * Mathf.Exp(-u * 14f) * 0.28f;

                // Crepitacion acida decreciente
                float fizzProb = Mathf.Lerp(0.032f, 0.002f, u);
                rng = rng * 1664525u + 1013904223u;
                float rnd01 = (rng & 0xFFFFu) / 65535f;
                if (u > 0.14f && rnd01 < fizzProb)
                    acidEnv = Mathf.Max(acidEnv, Mathf.Lerp(0.55f, 0.14f, u));
                acidEnv *= Mathf.Exp(-380f / sr);
                float hpCrisp = white - prevWhite;
                prevWhite = white;
                float acidCrackle = hpCrisp * acidEnv * 0.45f;

                float hiss = bpBand * sprayEnv * 0.92f;
                data[i] = Mathf.Clamp(hiss + gland + acidCrackle, -0.95f, 0.95f);
            }

            AudioClip clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreatePropCrushClip(string name, int sr, float dur)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(sr * dur));
            float[] data = new float[n];
            double subPhase = 0.0;
            uint rng = 0x9E3779B9u;
            float lp = 0f;
            float bpLow = 0f;
            float bpBand = 0f;
            float[] snapTimes = { 0.02f, 0.11f, 0.21f };

            for (int i = 0; i < n; i++)
            {
                float t = (float)i / sr;
                float u = (float)i / n;

                // Impacto sub-grave de colapso organico (125 Hz -> 32 Hz)
                float fSub = Mathf.Lerp(125f, 32f, Mathf.Pow(u, 0.5f));
                subPhase += (2.0 * System.Math.PI * fSub) / sr;
                float thud = Mathf.Sin((float)subPhase) * Mathf.Clamp01(u / 0.02f) * Mathf.Exp(-u * 5.2f) * 0.78f;

                rng = rng * 1664525u + 1013904223u;
                float white = ((rng & 0xFFFFu) / 32767.5f) - 1f;
                lp = Mathf.Lerp(lp, white, 0.085f);
                float rumble = lp * Mathf.Exp(-u * 4.2f) * 0.48f;

                // 3 chasquidos escalonados de fibra/madera fungica (band-pass ~650 Hz)
                float fSnap = 2f * Mathf.Sin(Mathf.PI * 650f / sr);
                float hp = white - bpLow - 0.85f * bpBand;
                bpBand += fSnap * hp;
                bpLow += fSnap * bpBand;

                float crackEnv = 0f;
                for (int s = 0; s < snapTimes.Length; s++)
                {
                    float dtSnap = t - snapTimes[s];
                    if (dtSnap >= 0f && dtSnap < 0.09f)
                        crackEnv += Mathf.Exp(-dtSnap * 36f) * (s == 0 ? 1.0f : (s == 1 ? 0.78f : 0.58f));
                }
                float crackle = bpBand * crackEnv * 0.95f;

                data[i] = Mathf.Clamp(thud + rumble + crackle, -0.95f, 0.95f);
            }

            AudioClip clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateSpineVolleyCrackClip(string name, int sr, float dur)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(sr * dur));
            float[] data = new float[n];
            uint rng = 0x51A7E21Fu;
            double whipPhase = 0.0;
            float bpLow = 0f, bpBand = 0f;
            for (int i = 0; i < n; i++)
            {
                float u = (float)i / n;
                rng = rng * 1664525u + 1013904223u;
                float white = ((rng & 0xFFFFu) / 32767.5f) - 1f;
                float fBand = 2f * Mathf.Sin(Mathf.PI * Mathf.Lerp(3400f, 1600f, u) / sr);
                float hp = white - bpLow - 0.75f * bpBand;
                bpBand += fBand * hp;
                bpLow += fBand * bpBand;
                float crack = bpBand * Mathf.Exp(-u * 18f) * 1.15f;

                float fWhip = Mathf.Lerp(620f, 125f, Mathf.Sqrt(u));
                whipPhase += (2.0 * System.Math.PI * fWhip) / sr;
                float body = Mathf.Sin((float)whipPhase) * Mathf.Clamp01(u / 0.02f) * Mathf.Exp(-u * 11f) * 0.58f;
                data[i] = Mathf.Clamp(crack + body, -0.95f, 0.95f);
            }
            AudioClip clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateBleedKillSnapClip(string name, int sr, float dur)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(sr * dur));
            float[] data = new float[n];
            uint rng = 0x3C6EF372u;
            double subPhase = 0.0;
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float u = (float)i / n;
                rng = rng * 1664525u + 1013904223u;
                float white = ((rng & 0xFFFFu) / 32767.5f) - 1f;
                lp = Mathf.Lerp(lp, white, 0.16f);
                float fSub = Mathf.Lerp(150f, 44f, Mathf.Pow(u, 0.55f));
                subPhase += (2.0 * System.Math.PI * fSub) / sr;
                float thud = Mathf.Sin((float)subPhase) * Mathf.Clamp01(u / 0.02f) * Mathf.Exp(-u * 8.5f) * 0.85f;
                float bite = (white - lp) * Mathf.Exp(-u * 22f) * 0.42f;
                data[i] = Mathf.Clamp(thud + bite, -0.95f, 0.95f);
            }
            AudioClip clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateBroodDispatchChimeClip(string name, int sr, float dur)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(sr * dur));
            float[] data = new float[n];
            float[] notes = { 523.25f, 659.25f, 783.99f };
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / sr;
                float mix = 0f;
                for (int k = 0; k < notes.Length; k++)
                {
                    float dly = k * 0.065f;
                    if (t >= dly)
                    {
                        float lt = t - dly;
                        float env = Mathf.Clamp01(lt / 0.018f) * Mathf.Exp(-lt * 6.2f);
                        float f = notes[k] * (1f + 0.025f * Mathf.Exp(-lt * 18f));
                        mix += (Mathf.Sin(2f * Mathf.PI * f * lt) * 0.72f + Mathf.Sin(4f * Mathf.PI * f * lt) * 0.16f) * env * 0.34f;
                    }
                }
                data[i] = Mathf.Clamp(mix, -0.92f, 0.92f);
            }
            AudioClip clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateElectrolyticZapClip(string name, int sr, float dur)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(sr * dur));
            float[] data = new float[n];
            uint rng = 0x8F4C2A9Bu;
            double fmPhase = 0.0;
            float bpLow = 0f, bpBand = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / sr;
                float u = (float)i / n;
                rng = rng * 1664525u + 1013904223u;
                float white = ((rng & 0xFFFFu) / 32767.5f) - 1f;
                float gate = 0.45f + 0.55f * Mathf.Abs(Mathf.Sin(2f * Mathf.PI * 92f * t));
                float mod = Mathf.Sin(2f * Mathf.PI * 190f * t) * 420f;
                float fInst = Mathf.Lerp(1750f, 780f, u) + mod;
                fmPhase += (2.0 * System.Math.PI * fInst) / sr;
                float zap = Mathf.Sin((float)fmPhase) * gate * Mathf.Clamp01(u / 0.015f) * Mathf.Exp(-u * 6.8f) * 0.46f;

                float fB = 2f * Mathf.Sin(Mathf.PI * 2900f / sr);
                float hp = white - bpLow - 0.65f * bpBand;
                bpBand += fB * hp;
                bpLow += fB * bpBand;
                float crackle = bpBand * gate * Mathf.Exp(-u * 7.8f) * 0.68f;
                data[i] = Mathf.Clamp(zap + crackle, -0.95f, 0.95f);
            }
            AudioClip clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
