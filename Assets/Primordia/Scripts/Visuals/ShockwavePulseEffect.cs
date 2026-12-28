using System.Collections.Generic;
using UnityEngine;
using Primordia.Core;
using Primordia.Economy;

namespace Primordia.Visuals
{
    /// <summary>
    /// Pool visual de ondas de choque 3D organicas y etereas (ShockwavePulse.shader) + particulas circulares suaves:
    /// - Onda del Pulso de Absorcion [Espacio] delgada y translucida con anillo secundario de micro-particulas
    /// - Destello contenido de Metamorfosis al desbloquear una nueva Forma Taxonomica
    /// </summary>
    public class ShockwavePulseEffect : MonoBehaviour
    {
        public static ShockwavePulseEffect Instance { get; private set; }

        private class ActiveWave
        {
            public GameObject go;
            public Material mat;
            public Light flashLight;
            public float age;
            public float duration;
            public float maxRadius;
            public float peakLightIntensity;
            public Color baseColor;
        }

        private class ActiveVortex
        {
            public GameObject go;
            public Material mat;
            public Light coreLight;
            public Transform follow;
            public Vector3 anchor;
            public float age;
            public float delay;
            public float duration;
            public float radius;
            public int level;
            public float nextSpiralEmit;
            public Color primary;
            public Color secondary;
        }

        private class ActiveCavitation
        {
            public GameObject go;
            public Material mat;
            public float age;
            public float delay;
            public float duration;
            public float maxScale;
            public Color color;
            public Vector3 forward;
        }

        private class ActivePathwayRing
        {
            public GameObject go;
            public MeshRenderer mr;
            public MaterialPropertyBlock mpb;
            public float age;
            public float delay;
            public float duration;
            public float startRadius;
            public float endRadius;
            public Color color;
            public bool inwardEaseIn;
            public bool active;
        }

        [Header("Serialized VFX Assets (Build Safe)")]
        [SerializeField] private Mesh discMesh;
        [SerializeField] private Mesh cavitationMesh;
        [SerializeField] private Material pulseMaterial;
        [SerializeField] private Material vortexMaterial;
        [SerializeField] private Material burstParticleMaterial;

        private readonly List<ActiveWave> _pool = new List<ActiveWave>();
        private readonly List<ActiveVortex> _vortexPool = new List<ActiveVortex>();
        private readonly List<ActiveCavitation> _cavitationPool = new List<ActiveCavitation>();
        private readonly List<ActivePathwayRing> _pathwayRingPool = new List<ActivePathwayRing>();
        private Material _pathwayRingSharedMat;
        private Mesh _discMesh;
        private Mesh _cavitationMesh;
        private Shader _pulseShader;
        private Shader _vortexShader;
        private Shader _fallbackShader;
        private ParticleSystem _burstParticles;

        public const float VortexWavePhaseSeconds = 0.25f;
        public const float VortexImplosionEndSeconds = 1.10f;

        public void InitializeAssets(Mesh disc, Mesh cavitation, Material pulseMat, Material vortexMat, Material burstMat)
        {
            discMesh = disc;
            cavitationMesh = cavitation;
            pulseMaterial = pulseMat;
            vortexMaterial = vortexMat;
            burstParticleMaterial = burstMat;
        }

        private void Awake()
        {
            Instance = this;
            _discMesh = discMesh != null ? discMesh : ProceduralMeshFactory.CreateDiscMesh(1.0f, 64);
            _cavitationMesh = cavitationMesh != null ? cavitationMesh : ProceduralMeshFactory.CreateCavitationRingMesh(0.68f, 1.0f, 40);
            _pulseShader = pulseMaterial != null ? pulseMaterial.shader : Shader.Find("Primordia/ShockwavePulse");
            _vortexShader = vortexMaterial != null ? vortexMaterial.shader : Shader.Find("Primordia/VortexSwirl");
            _fallbackShader = Shader.Find("Universal Render Pipeline/Unlit");
            BuildParticleBurst();
        }

        private void OnDestroy()
        {
            if (_pathwayRingSharedMat != null)
                Destroy(_pathwayRingSharedMat);
            if (Instance == this)
                Instance = null;
        }

        private void BuildParticleBurst()
        {
            var go = new GameObject("PulseBurstParticles");
            go.transform.SetParent(transform, false);
            _burstParticles = go.AddComponent<ParticleSystem>();
            _burstParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = _burstParticles.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.72f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 3.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.30f);
            main.maxParticles = 360;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = _burstParticles.emission;
            emission.enabled = false;

            var shape = _burstParticles.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.18f;

            var colorLife = _burstParticles.colorOverLifetime;
            colorLife.enabled = true;
            Gradient grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0.88f, 0f), new GradientAlphaKey(0f, 1f) }
            );
            colorLife.color = grad;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            if (burstParticleMaterial != null)
            {
                Material pMat = new Material(burstParticleMaterial);
                if (pMat.GetTexture("_BaseMap") == null)
                    pMat.SetTexture("_BaseMap", ProceduralTextureFactory.CreateSoftGlowCircleTexture(128));
                pMat.SetColor("_BaseColor", Color.white);
                pMat.SetFloat("_HdrScale", 1.12f);
                pMat.SetFloat("_MaxHdr", 1.40f);
                renderer.sharedMaterial = pMat;
            }
            else
            {
                Shader spShader = Shader.Find("Primordia/SoftParticle");
                if (spShader != null)
                {
                    Material pMat = new Material(spShader);
                    pMat.SetTexture("_BaseMap", ProceduralTextureFactory.CreateSoftGlowCircleTexture(128));
                    pMat.SetColor("_BaseColor", Color.white);
                    pMat.SetFloat("_HdrScale", 1.15f);
                    pMat.SetFloat("_MaxHdr", 1.45f);
                    renderer.sharedMaterial = pMat;
                }
            }
        }

        public void SpawnCollectPop(Vector3 worldPos, Color tint)
        {
            if (_burstParticles == null) return;
            _burstParticles.transform.position = worldPos + Vector3.up * 0.08f;
            var emit = new ParticleSystem.EmitParams
            {
                startColor = new Color(tint.r, tint.g, tint.b, 0.85f),
                applyShapeToPosition = true
            };
            _burstParticles.Emit(emit, 6);
        }

        public void SpawnPulse(Vector3 worldPos, float maxRadius)
        {
            if (Primordia.Scales.ScaleSpaceManager.Instance != null && Primordia.Scales.ScaleSpaceManager.Instance.ActiveScaleIndex >= 3)
            {
                if (_burstParticles != null)
                {
                    _burstParticles.transform.position = worldPos + Vector3.up * 0.10f;
                    const int e3RingParticles = 18;
                    Color dustBrown = new Color(0.32f, 0.25f, 0.17f, 0.44f);
                    Color sporeTeal = new Color(0.24f, 0.56f, 0.46f, 0.38f);
                    for (int i = 0; i < e3RingParticles; i++)
                    {
                        float ang = (i / (float)e3RingParticles) * Mathf.PI * 2f + Random.Range(-0.14f, 0.14f);
                        Vector3 dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                        var ep = new ParticleSystem.EmitParams
                        {
                            position = worldPos + Vector3.up * Random.Range(0.08f, 0.24f) + dir * 0.45f,
                            velocity = dir * Mathf.Clamp(maxRadius * Random.Range(0.55f, 0.85f), 2.0f, 6.2f) + Vector3.up * Random.Range(0.35f, 1.15f),
                            startSize = Random.Range(0.36f, 0.68f),
                            startLifetime = Random.Range(0.45f, 0.72f),
                            startColor = (i % 3 == 0) ? sporeTeal : dustBrown
                        };
                        _burstParticles.Emit(ep, 1);
                    }
                }
                return;
            }

            SpawnEtherealWave(worldPos, maxRadius, 0.58f, PrimordiaPalette.S1BioCyan, 1.4f);

            // Anillo secundario tenue de 20 micro-particulas circulares alrededor del perimetro
            if (_burstParticles != null)
            {
                _burstParticles.transform.position = worldPos + Vector3.up * 0.10f;
                const int ringParticles = 20;
                for (int i = 0; i < ringParticles; i++)
                {
                    float ang = (i / (float)ringParticles) * Mathf.PI * 2f;
                    Vector3 dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                    var ep = new ParticleSystem.EmitParams
                    {
                        position = worldPos + Vector3.up * 0.12f + dir * 0.65f,
                        velocity = dir * Mathf.Clamp(maxRadius * 0.82f, 2.8f, 7.5f),
                        startSize = 0.22f,
                        startLifetime = 0.56f,
                        startColor = new Color(PrimordiaPalette.S1BioCyan.r, PrimordiaPalette.S1BioCyan.g, PrimordiaPalette.S1BioCyan.b, 0.68f)
                    };
                    _burstParticles.Emit(ep, 1);
                }
            }
        }

        /// <summary>
        /// Impulso Flagelar [Shift]: anillos de cavitacion perpendiculares al avance, espiral de burbujas y destello proa escalado de Nivel 1 a 10.
        /// </summary>
        public void SpawnDashFlash(Vector3 worldPos, Vector3 dir, Color primary, Color accent, int dashLevel = 1)
        {
            Vector3 d = new Vector3(dir.x, 0f, dir.z);
            if (d.sqrMagnitude < 0.0001f) d = Vector3.forward;
            d.Normalize();

            float lvlT = (Mathf.Clamp(dashLevel, 1, 10) - 1) / 9f;
            float ringRadius = Mathf.Lerp(1.25f, 3.40f, lvlT);

            // Anillo de cavitacion perpendicular al movimiento en el punto de arranque
            SpawnCavitationRing(worldPos + Vector3.up * 0.16f - d * 0.15f, d, ringRadius, 0.40f, accent, 0f);
            if (dashLevel >= 5)
                SpawnCavitationRing(worldPos + Vector3.up * 0.16f + d * 0.25f, d, ringRadius * 1.25f, 0.44f, primary, 0.09f);

            SpawnEtherealWave(worldPos - d * 0.20f, Mathf.Lerp(2.1f, 4.8f, lvlT), 0.34f, accent, Mathf.Lerp(0.9f, 2.0f, lvlT));

            if (_burstParticles == null) return;
            Vector3 side = new Vector3(-d.z, 0f, d.x);

            // Espiral helicoidal de micro-burbujas y chispas alrededor del eje del Impulso
            int bubbles = Mathf.RoundToInt(Mathf.Lerp(12f, 42f, lvlT));
            for (int i = 0; i < bubbles; i++)
            {
                float u = i / (float)Mathf.Max(1, bubbles);
                float spiralAng = u * Mathf.PI * Mathf.Lerp(4f, 8f, lvlT);
                Vector3 radial = side * Mathf.Cos(spiralAng) + Vector3.up * (Mathf.Sin(spiralAng) * 0.45f + 0.2f);
                float rOff = Mathf.Lerp(0.18f, 0.58f, lvlT);
                Vector3 vel = (-d * Random.Range(2.2f, 5.2f)) + radial * Random.Range(1.2f, 3.0f);
                Color col = (i % 2 == 0) ? accent : primary;
                var ep = new ParticleSystem.EmitParams
                {
                    position = worldPos + Vector3.up * 0.16f + radial * rOff - d * (u * 0.6f),
                    velocity = vel,
                    startSize = Random.Range(0.11f, Mathf.Lerp(0.22f, 0.36f, lvlT)),
                    startLifetime = Random.Range(0.32f, Mathf.Lerp(0.55f, 0.82f, lvlT)),
                    startColor = new Color(col.r, col.g, col.b, 0.84f)
                };
                _burstParticles.Emit(ep, 1);
            }

            // Destello de proa hidrodinamica en niveles medios/altos
            if (dashLevel >= 3)
            {
                int prowSparks = Mathf.RoundToInt(Mathf.Lerp(6f, 18f, lvlT));
                for (int i = 0; i < prowSparks; i++)
                {
                    float spread = Random.Range(-0.9f, 0.9f);
                    var ep = new ParticleSystem.EmitParams
                    {
                        position = worldPos + Vector3.up * 0.18f + d * 0.42f + side * spread * 0.25f,
                        velocity = (d * Random.Range(4.2f, 8.0f)) + side * spread * 2.2f,
                        startSize = Random.Range(0.12f, 0.24f),
                        startLifetime = Random.Range(0.18f, 0.34f),
                        startColor = Color.Lerp(accent, Color.white, 0.35f)
                    };
                    _burstParticles.Emit(ep, 1);
                }
            }
        }

        /// <summary>
        /// Onda expansiva y destello de impacto al arrollar y empujar depredadores con Impulso Flagelar (Nivel 7+).
        /// </summary>
        public void SpawnDashImpactWave(Vector3 worldPos, Vector3 dir, Color tint)
        {
            Vector3 d = new Vector3(dir.x, 0f, dir.z);
            if (d.sqrMagnitude < 0.0001f) d = Vector3.forward;
            d.Normalize();

            if (Primordia.Scales.ScaleSpaceManager.Instance != null && Primordia.Scales.ScaleSpaceManager.Instance.ActiveScaleIndex >= 3)
            {
                if (_burstParticles == null) return;
                Vector3 e3Side = new Vector3(-d.z, 0f, d.x);
                Color humusDust = new Color(0.34f, 0.27f, 0.18f, 0.48f);
                Color mossSpore = new Color(0.36f, 0.48f, 0.28f, 0.40f);
                for (int i = 0; i < 16; i++)
                {
                    float spread = Random.Range(-1f, 1f);
                    Vector3 vel = (d * Random.Range(2.2f, 5.4f)) + (e3Side * spread * 3.2f) + Vector3.up * Random.Range(0.45f, 1.85f);
                    var ep = new ParticleSystem.EmitParams
                    {
                        position = worldPos + Vector3.up * Random.Range(0.10f, 0.26f),
                        velocity = vel,
                        startSize = Random.Range(0.34f, 0.66f),
                        startLifetime = Random.Range(0.36f, 0.62f),
                        startColor = i % 2 == 0 ? humusDust : mossSpore
                    };
                    _burstParticles.Emit(ep, 1);
                }
                return;
            }

            SpawnEtherealWave(worldPos + d * 0.2f, 3.8f, 0.36f, tint, 1.9f);
            SpawnCavitationRing(worldPos + Vector3.up * 0.18f, d, 2.5f, 0.32f, Color.Lerp(tint, Color.white, 0.25f), 0f);

            if (_burstParticles == null) return;
            Vector3 side = new Vector3(-d.z, 0f, d.x);
            for (int i = 0; i < 16; i++)
            {
                float spread = Random.Range(-1f, 1f);
                Vector3 vel = (d * Random.Range(3.2f, 7.2f)) + (side * spread * 4.5f) + Vector3.up * Random.Range(0.5f, 2.2f);
                var ep = new ParticleSystem.EmitParams
                {
                    position = worldPos + Vector3.up * 0.16f,
                    velocity = vel,
                    startSize = Random.Range(0.14f, 0.28f),
                    startLifetime = Random.Range(0.24f, 0.45f),
                    startColor = i % 2 == 0 ? tint : PrimordiaPalette.Hex("#FFD166")
                };
                _burstParticles.Emit(ep, 1);
            }
        }

        /// <summary>
        /// Emite esporas circulares incandescentes dentro del campo organico de descarga de un Leviatan.
        /// </summary>
        public void EmitOrganicAreaSpores(Vector3 center, float radius, Color primary, Color secondary, int count, float minSpeed, float maxSpeed)
        {
            if (_burstParticles == null || count <= 0) return;
            for (int i = 0; i < count; i++)
            {
                float ang = Random.Range(0f, Mathf.PI * 2f);
                float rr = Mathf.Sqrt(Random.Range(0.05f, 0.95f)) * radius;
                Vector3 dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                Vector3 pos = center + dir * rr + Vector3.up * Random.Range(0.08f, 0.45f);
                Vector3 vel = dir * Random.Range(minSpeed, maxSpeed) + Vector3.up * Random.Range(0.6f, 2.4f);
                var ep = new ParticleSystem.EmitParams
                {
                    position = pos,
                    velocity = vel,
                    startSize = Random.Range(0.22f, 0.56f),
                    startLifetime = Random.Range(0.42f, 0.95f),
                    startColor = Color.Lerp(primary, secondary, Random.value)
                };
                _burstParticles.Emit(ep, 1);
            }
        }

        private void SpawnCavitationRing(Vector3 worldPos, Vector3 dir, float maxScale, float duration, Color color, float delay)
        {
            ActiveCavitation c = AcquireCavitation();
            c.go.transform.position = worldPos;
            c.go.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
            c.go.transform.localScale = Vector3.one * 0.3f;
            c.age = 0f;
            c.delay = delay;
            c.duration = duration;
            c.maxScale = maxScale;
            c.color = color;
            c.forward = dir;
            c.go.SetActive(delay <= 0.001f);
            if (c.mat != null)
            {
                if (_pulseShader != null && c.mat.shader == _pulseShader)
                {
                    c.mat.SetColor("_Color", color);
                    c.mat.SetFloat("_Alpha", delay <= 0.001f ? 0.95f : 0f);
                }
                else
                {
                    Color col = color;
                    col.a = 0.85f;
                    c.mat.SetColor("_BaseColor", col);
                }
            }
        }

        private ActiveCavitation AcquireCavitation()
        {
            for (int i = 0; i < _cavitationPool.Count; i++)
            {
                if (!_cavitationPool[i].go.activeSelf && _cavitationPool[i].age >= _cavitationPool[i].duration + _cavitationPool[i].delay)
                    return _cavitationPool[i];
            }

            var go = new GameObject($"CavitationRing_{_cavitationPool.Count}");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = _cavitationMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            Material mat = pulseMaterial != null
                ? new Material(pulseMaterial)
                : (_pulseShader != null ? new Material(_pulseShader) : (_fallbackShader != null ? new Material(_fallbackShader) : null));
            if (mat != null && mat.HasProperty("_MaxHdr"))
                mat.SetFloat("_MaxHdr", 1.45f);
            mr.sharedMaterial = mat;
            go.SetActive(false);

            var entry = new ActiveCavitation { go = go, mat = mat };
            _cavitationPool.Add(entry);
            return entry;
        }

        /// <summary>
        /// Vortice de Absorcion [Espacio] (Era II): escalado visible de Nivel 1 a 10 en brazos espirales, velocidad, opacidad y particulas.
        /// </summary>
        public void SpawnVortexImplosion(Transform follow, Vector3 worldPos, float radius, Color primary, Color secondary, int vortexLevel = 1)
        {
            float lvlT = (Mathf.Clamp(vortexLevel, 1, 10) - 1) / 9f;
            float r = Mathf.Max(2.5f, radius);
            // Solo un anillo perimetral tenue para dejar protagonismo limpio a los brazos espirales y al nucleo hueco
            SpawnEtherealWave(worldPos, r * 1.04f, VortexWavePhaseSeconds + 0.10f, secondary, Mathf.Lerp(1.0f, 1.9f, lvlT));

            ActiveVortex v = AcquireVortex();
            v.follow = follow;
            v.anchor = worldPos;
            v.age = 0f;
            v.delay = VortexWavePhaseSeconds;
            v.duration = VortexImplosionEndSeconds - VortexWavePhaseSeconds;
            v.radius = r;
            v.level = Mathf.Clamp(vortexLevel, 1, 10);
            v.primary = primary;
            v.secondary = secondary;
            v.nextSpiralEmit = 0f;
            v.go.SetActive(true);
            v.go.transform.position = worldPos + Vector3.up * 0.22f;
            v.go.transform.localScale = new Vector3(r, 1f, r);
            if (v.mat != null)
            {
                v.mat.SetColor("_PrimaryColor", primary);
                v.mat.SetColor("_SecondaryColor", secondary);
                v.mat.SetFloat("_Progress", 0f);
                v.mat.SetFloat("_Arms", Mathf.Round(Mathf.Lerp(3f, 7f, lvlT)));
                v.mat.SetFloat("_SwirlSpeed", Mathf.Lerp(5.5f, 11.5f, lvlT));
                v.mat.SetFloat("_Opacity", Mathf.Lerp(0.68f, 0.98f, lvlT));
            }
            if (v.coreLight != null)
            {
                v.coreLight.color = Color.Lerp(primary, secondary, 0.4f);
                v.coreLight.intensity = 0f;
                v.coreLight.range = Mathf.Clamp(r * 1.25f, 4f, 18f);
            }
        }

        private void EmitInwardSpiral(ActiveVortex v, Vector3 center, float u)
        {
            if (_burstParticles == null) return;
            float lvlT = (Mathf.Clamp(v.level, 1, 10) - 1) / 9f;
            int perBurst = Mathf.RoundToInt(Mathf.Lerp(6f, 20f, lvlT));
            for (int i = 0; i < perBurst; i++)
            {
                float ang = Random.Range(0f, Mathf.PI * 2f);
                float startR = v.radius * Random.Range(0.55f, 1.0f) * (1f - u * 0.45f);
                Vector3 radial = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                Vector3 tangent = new Vector3(-radial.z, 0f, radial.x);
                float life = Random.Range(0.32f, 0.48f);
                Vector3 vel = (-radial * (startR / life) * 0.85f) + tangent * (startR / life) * 0.55f;
                Color c = Random.value > 0.5f ? v.primary : v.secondary;
                var ep = new ParticleSystem.EmitParams
                {
                    position = center + Vector3.up * 0.15f + radial * startR,
                    velocity = vel,
                    startSize = Random.Range(0.14f, 0.28f),
                    startLifetime = life,
                    startColor = new Color(c.r, c.g, c.b, 0.80f)
                };
                _burstParticles.Emit(ep, 1);
            }
        }

        private ActiveVortex AcquireVortex()
        {
            for (int i = 0; i < _vortexPool.Count; i++)
            {
                if (!_vortexPool[i].go.activeSelf)
                    return _vortexPool[i];
            }

            var go = new GameObject($"VortexSwirl_{_vortexPool.Count}");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = _discMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;

            Material mat = null;
            if (vortexMaterial != null)
            {
                mat = new Material(vortexMaterial);
                mat.SetFloat("_Opacity", 0.85f);
            }
            else if (_vortexShader != null)
            {
                mat = new Material(_vortexShader);
                mat.SetFloat("_Opacity", 0.85f);
            }
            else if (_fallbackShader != null)
            {
                mat = new Material(_fallbackShader);
            }
            mr.sharedMaterial = mat;

            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.intensity = 0f;
            light.shadows = LightShadows.None;

            var entry = new ActiveVortex { go = go, mat = mat, coreLight = light };
            go.SetActive(false);
            _vortexPool.Add(entry);
            return entry;
        }

        public void SpawnLethalLysisBurst(Vector3 worldPos, Color tint)
        {
            SpawnEtherealWave(worldPos, 5.8f, 0.55f, tint, 2.2f);
            if (_burstParticles == null) return;
            for (int i = 0; i < 42; i++)
            {
                float ang = (i / 42f) * Mathf.PI * 2f + Random.Range(-0.12f, 0.12f);
                Vector3 dir = new Vector3(Mathf.Cos(ang), Random.Range(0.08f, 0.45f), Mathf.Sin(ang)).normalized;
                var ep = new ParticleSystem.EmitParams
                {
                    position = worldPos + Vector3.up * 0.20f,
                    velocity = dir * Random.Range(2.8f, 7.2f),
                    startSize = Random.Range(0.18f, 0.40f),
                    startLifetime = Random.Range(0.38f, 0.78f),
                    startColor = Color.Lerp(tint, PrimordiaPalette.Hex("#FFD166"), Random.value * 0.35f)
                };
                _burstParticles.Emit(ep, 1);
            }
        }

        public void SpawnRespawnBloom(Vector3 worldPos, Color tint)
        {
            SpawnEtherealWave(worldPos, 6.4f, 0.65f, tint, 2.4f);
            SpawnEtherealWave(worldPos + Vector3.up * 0.04f, 4.2f, 0.48f, Color.white, 0f);
            EmitOrganicAreaSpores(worldPos + Vector3.up * 0.18f, 1.2f, tint, Color.white, 24, 1.4f, 4.2f);
        }

        public void SpawnMetamorphosisFlash(Vector3 worldPos, Color tint)
        {
            SpawnEtherealWave(worldPos, 7.2f, 0.82f, tint, 2.4f);
            SpawnEtherealWave(worldPos + Vector3.up * 0.04f, 4.8f, 0.60f, PrimordiaPalette.S1BioEmerald, 0f);

            if (_burstParticles != null)
            {
                const int count = 36;
                for (int i = 0; i < count; i++)
                {
                    float ang = (i / (float)count) * Mathf.PI * 2f + Random.Range(-0.08f, 0.08f);
                    Vector3 dir = new Vector3(Mathf.Cos(ang), Random.Range(0.05f, 0.35f), Mathf.Sin(ang)).normalized;
                    var ep = new ParticleSystem.EmitParams
                    {
                        position = worldPos + Vector3.up * 0.18f,
                        velocity = dir * Random.Range(2.4f, 6.2f),
                        startSize = Random.Range(0.22f, 0.42f),
                        startLifetime = Random.Range(0.50f, 0.85f),
                        startColor = new Color(tint.r, tint.g, tint.b, 0.82f)
                    };
                    _burstParticles.Emit(ep, 1);
                }
            }
        }

        /// <summary>
        /// Anillo pooled 0-PointLights con 1 material compartido + MaterialPropertyBlock.
        /// Soporta expansión ease-out o contracción ease-in (Succión Nutritiva Simbiótica).
        /// </summary>
        public void SpawnPathwayAbilityRing(Vector3 worldPos, float maxRadius, Color color, float duration = 0.48f, bool inwardEaseIn = false, float delay = 0f, float yOffset = 0.14f)
        {
            ActivePathwayRing ring = AcquirePathwayRing();
            ring.age = 0f;
            ring.delay = Mathf.Max(0f, delay);
            ring.duration = Mathf.Max(0.18f, duration);
            float rMax = Mathf.Max(1.6f, maxRadius);
            ring.startRadius = inwardEaseIn ? rMax : 0.45f;
            ring.endRadius = inwardEaseIn ? 0.45f : rMax;
            ring.color = color;
            ring.inwardEaseIn = inwardEaseIn;
            ring.active = true;
            ring.go.transform.position = worldPos + Vector3.up * yOffset;
            ring.go.transform.localScale = new Vector3(ring.startRadius, 1f, ring.startRadius);
            ring.go.SetActive(ring.delay <= 0.001f);
            ApplyPathwayRingMpb(ring, ring.delay <= 0.001f ? (inwardEaseIn ? 0f : 0.92f) : 0f);
        }

        /// <summary>
        /// Onda de aterrizaje diferenciada por vía al caer con [E] en Era III (0 PointLights, 100% pooled).
        /// </summary>
        public void SpawnPathwayLandingWave(Vector3 worldPos, float maxRadius, EvolutionBranch pathway)
        {
            float r = Mathf.Max(2.8f, maxRadius);
            if (pathway == EvolutionBranch.Seismic)
            {
                Color crimson = PrimordiaPalette.Hex("#D9534F");
                Color ember = PrimordiaPalette.Hex("#FF8A65");
                SpawnPathwayAbilityRing(worldPos, r * 1.08f, crimson, 0.54f, inwardEaseIn: false, delay: 0f, yOffset: 0.13f);
                SpawnPathwayAbilityRing(worldPos, r * 0.72f, ember, 0.36f, inwardEaseIn: false, delay: 0.04f, yOffset: 0.18f);
                EmitOrganicAreaSpores(worldPos + Vector3.up * 0.15f, 0.8f, crimson, ember, 18, 2.2f, 5.8f);
            }
            else if (pathway == EvolutionBranch.TechRadioactive)
            {
                Color acid = PrimordiaPalette.Hex("#6BFF38");
                Color neon = PrimordiaPalette.Hex("#38E8FF");
                SpawnPathwayAbilityRing(worldPos, r, acid, 0.44f, inwardEaseIn: false, delay: 0f, yOffset: 0.14f);
                SpawnPathwayAbilityRing(worldPos, r * 0.76f, neon, 0.34f, inwardEaseIn: false, delay: 0.05f, yOffset: 0.20f);
                EmitOrganicAreaSpores(worldPos + Vector3.up * 0.18f, 0.7f, neon, acid, 16, 2.6f, 6.2f);
            }
            else
            {
                Color cyan = PrimordiaPalette.Hex("#1FE0D4");
                Color softMint = PrimordiaPalette.Hex("#A7F3D0");
                SpawnPathwayAbilityRing(worldPos, r * 0.96f, cyan, 0.58f, inwardEaseIn: false, delay: 0f, yOffset: 0.14f);
                EmitOrganicAreaSpores(worldPos + Vector3.up * 0.20f, 0.9f, cyan, softMint, 18, 1.4f, 4.2f);
            }
        }

        public void SpawnElectromagneticLandingWave(Vector3 worldPos, float radius = 9.0f)
        {
            Color acid = PrimordiaPalette.Hex("#6BFF38");
            Color neon = PrimordiaPalette.Hex("#38E8FF");
            SpawnPathwayAbilityRing(worldPos, radius, acid, 0.48f, inwardEaseIn: false, delay: 0f, yOffset: 0.14f);
            SpawnPathwayAbilityRing(worldPos, radius * 0.82f, neon, 0.38f, inwardEaseIn: false, delay: 0.05f, yOffset: 0.20f);
            if (_burstParticles == null) return;
            for (int i = 0; i < 24; i++)
            {
                float ang = (i / 24f) * Mathf.PI * 2f + Random.Range(-0.12f, 0.12f);
                Vector3 dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                Color col = (i % 2 == 0) ? neon : acid;
                var ep = new ParticleSystem.EmitParams
                {
                    position = worldPos + Vector3.up * 0.22f + dir * 0.55f,
                    velocity = dir * Random.Range(3.2f, 7.2f) + Vector3.up * Random.Range(0.8f, 2.8f),
                    startSize = Random.Range(0.14f, 0.26f),
                    startLifetime = Random.Range(0.28f, 0.48f),
                    startColor = new Color(col.r, col.g, col.b, 0.92f)
                };
                _burstParticles.Emit(ep, 1);
            }
        }

        public void SpawnWorkerCallPulse(Vector3 worldPos, float radius = 6.0f)
        {
            Color cyan = PrimordiaPalette.Hex("#1FE0D4");
            SpawnPathwayAbilityRing(worldPos, radius, cyan, 0.55f, inwardEaseIn: false, delay: 0f, yOffset: 0.10f);
            if (_burstParticles == null) return;
            for (int i = 0; i < 8; i++)
            {
                float ang = (i / 8f) * Mathf.PI * 2f;
                Vector3 dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                var ep = new ParticleSystem.EmitParams
                {
                    position = worldPos + Vector3.up * 0.16f + dir * 0.45f,
                    velocity = dir * Random.Range(1.8f, 3.6f) + Vector3.up * Random.Range(0.4f, 1.1f),
                    startSize = Random.Range(0.10f, 0.18f),
                    startLifetime = Random.Range(0.32f, 0.55f),
                    startColor = new Color(cyan.r, cyan.g, cyan.b, 0.78f)
                };
                _burstParticles.Emit(ep, 1);
            }
        }

        public void SpawnWebTearBurst(Vector3 worldPos)
        {
            if (_burstParticles == null) return;
            Color silkLight = PrimordiaPalette.Hex("#F1F5F9");
            Color silkMid = PrimordiaPalette.Hex("#CBD5E1");
            for (int i = 0; i < 18; i++)
            {
                float ang = (i / 18f) * Mathf.PI * 2f + Random.Range(-0.2f, 0.2f);
                Vector3 dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                Color col = (i % 2 == 0) ? silkLight : silkMid;
                var ep = new ParticleSystem.EmitParams
                {
                    position = worldPos + Vector3.up * 0.25f + dir * Random.Range(0.15f, 0.75f),
                    velocity = dir * Random.Range(2.4f, 5.8f) + Vector3.up * Random.Range(0.6f, 2.2f),
                    startSize = Random.Range(0.12f, 0.24f),
                    startLifetime = Random.Range(0.28f, 0.52f),
                    startColor = new Color(col.r, col.g, col.b, 0.88f)
                };
                _burstParticles.Emit(ep, 1);
            }
        }

        public void SpawnIonizedBrushSparks(Vector3 worldPos, int count = 6)
        {
            if (_burstParticles == null) return;
            Color neon = PrimordiaPalette.Hex("#38E8FF");
            Color ice = PrimordiaPalette.Hex("#A5F3FC");
            int n = Mathf.Clamp(count, 1, 16);
            for (int i = 0; i < n; i++)
            {
                float ang = Random.Range(0f, Mathf.PI * 2f);
                Vector3 dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                Color col = (i % 2 == 0) ? neon : ice;
                var ep = new ParticleSystem.EmitParams
                {
                    position = worldPos + Vector3.up * 0.25f + dir * Random.Range(0.08f, 0.35f),
                    velocity = dir * Random.Range(1.6f, 4.2f) + Vector3.up * Random.Range(0.7f, 2.4f),
                    startSize = Random.Range(0.10f, 0.20f),
                    startLifetime = Random.Range(0.22f, 0.38f),
                    startColor = new Color(col.r, col.g, col.b, 0.92f)
                };
                _burstParticles.Emit(ep, 1);
            }
        }

        private ActivePathwayRing AcquirePathwayRing()
        {
            for (int i = 0; i < _pathwayRingPool.Count; i++)
            {
                if (!_pathwayRingPool[i].active)
                    return _pathwayRingPool[i];
            }

            if (_pathwayRingSharedMat == null)
            {
                if (pulseMaterial != null)
                {
                    _pathwayRingSharedMat = new Material(pulseMaterial) { enableInstancing = true };
                    if (_pathwayRingSharedMat.HasProperty("_MaxHdr"))
                        _pathwayRingSharedMat.SetFloat("_MaxHdr", 1.45f);
                }
                else if (_pulseShader != null)
                {
                    _pathwayRingSharedMat = new Material(_pulseShader) { enableInstancing = true };
                    _pathwayRingSharedMat.SetFloat("_MaxHdr", 1.45f);
                }
                else
                {
                    _pathwayRingSharedMat = _fallbackShader != null ? new Material(_fallbackShader) : new Material(Shader.Find("Sprites/Default"));
                    _pathwayRingSharedMat.SetFloat("_Surface", 1f);
                    _pathwayRingSharedMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                    _pathwayRingSharedMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                    _pathwayRingSharedMat.SetInt("_ZWrite", 0);
                    _pathwayRingSharedMat.renderQueue = 3006;
                }
            }

            var go = new GameObject($"PathwayRing_{_pathwayRingPool.Count}");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = _discMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.sharedMaterial = _pathwayRingSharedMat;
            go.SetActive(false);

            var entry = new ActivePathwayRing
            {
                go = go,
                mr = mr,
                mpb = new MaterialPropertyBlock()
            };
            _pathwayRingPool.Add(entry);
            return entry;
        }

        private void ApplyPathwayRingMpb(ActivePathwayRing ring, float alpha)
        {
            if (ring == null || ring.mr == null || ring.mpb == null) return;
            ring.mr.GetPropertyBlock(ring.mpb);
            if (_pulseShader != null && _pathwayRingSharedMat != null && _pathwayRingSharedMat.shader == _pulseShader)
            {
                ring.mpb.SetColor("_Color", ring.color);
                ring.mpb.SetFloat("_Alpha", alpha);
            }
            else
            {
                Color c = ring.color;
                c.a = alpha * 0.68f;
                ring.mpb.SetColor("_BaseColor", c);
            }
            ring.mr.SetPropertyBlock(ring.mpb);
        }

        private void SpawnEtherealWave(Vector3 worldPos, float maxRadius, float duration, Color color, float lightIntensity)
        {
            ActiveWave wave = AcquireWave();
            wave.go.SetActive(true);
            wave.go.transform.position = worldPos + Vector3.up * 0.12f;
            wave.go.transform.localScale = Vector3.one * 0.45f;
            wave.age = 0f;
            wave.duration = Mathf.Max(0.25f, duration);
            wave.maxRadius = Mathf.Max(2.2f, maxRadius);
            wave.baseColor = color;
            wave.peakLightIntensity = lightIntensity;

            if (wave.flashLight != null)
            {
                wave.flashLight.enabled = lightIntensity > 0.05f;
                wave.flashLight.color = color;
                wave.flashLight.intensity = lightIntensity;
                wave.flashLight.range = Mathf.Clamp(maxRadius * 1.1f, 4f, 12f);
            }
        }

        private void Update()
        {
            for (int i = 0; i < _pool.Count; i++)
            {
                ActiveWave r = _pool[i];
                if (!r.go.activeSelf) continue;

                r.age += Time.deltaTime;
                float u = Mathf.Clamp01(r.age / r.duration);
                if (u >= 1f)
                {
                    r.go.SetActive(false);
                    continue;
                }

                float easeOut = 1f - Mathf.Pow(1f - u, 2.8f);
                float radius = Mathf.Lerp(0.4f, r.maxRadius, easeOut);
                r.go.transform.localScale = new Vector3(radius, 1f, radius);

                float alpha = Mathf.Pow(1f - u, 1.6f);
                if (r.mat != null)
                {
                    if (_pulseShader != null && r.mat.shader == _pulseShader)
                    {
                        r.mat.SetColor("_Color", r.baseColor);
                        r.mat.SetFloat("_Alpha", alpha);
                    }
                    else
                    {
                        Color c = r.baseColor;
                        c.a = alpha * 0.55f;
                        r.mat.SetColor("_BaseColor", c);
                    }
                }

                if (r.flashLight != null && r.flashLight.enabled)
                    r.flashLight.intensity = (1f - u) * r.peakLightIntensity;
            }

            for (int i = 0; i < _vortexPool.Count; i++)
            {
                ActiveVortex v = _vortexPool[i];
                if (!v.go.activeSelf) continue;

                v.age += Time.deltaTime;
                Vector3 center = v.follow != null ? v.follow.position : v.anchor;
                v.go.transform.position = new Vector3(center.x, center.y + 0.22f, center.z);

                float local = v.age - v.delay;
                if (local < 0f)
                {
                    // Fase 1: la espiral aun no es visible (solo la onda prismatica fina)
                    if (v.mat != null) v.mat.SetFloat("_Progress", 0f);
                    continue;
                }

                float u = Mathf.Clamp01(local / Mathf.Max(0.1f, v.duration));
                if (u >= 1f)
                {
                    v.go.SetActive(false);
                    continue;
                }

                float shrink = Mathf.Lerp(1f, 0.35f, u * u);
                v.go.transform.localScale = new Vector3(v.radius * shrink, 1f, v.radius * shrink);
                v.go.transform.Rotate(Vector3.up, -420f * Time.deltaTime, Space.World);
                if (v.mat != null) v.mat.SetFloat("_Progress", u);
                if (v.coreLight != null) v.coreLight.intensity = Mathf.Sin(u * Mathf.PI) * 1.8f;

                if (v.age >= v.nextSpiralEmit)
                {
                    v.nextSpiralEmit = v.age + 0.06f;
                    EmitInwardSpiral(v, center, u);
                }
            }

            for (int i = 0; i < _cavitationPool.Count; i++)
            {
                ActiveCavitation c = _cavitationPool[i];
                if (c.age >= c.duration + c.delay)
                {
                    if (c.go.activeSelf) c.go.SetActive(false);
                    continue;
                }

                c.age += Time.deltaTime;
                if (c.age < c.delay)
                    continue;

                if (!c.go.activeSelf) c.go.SetActive(true);
                float u = Mathf.Clamp01((c.age - c.delay) / Mathf.Max(0.05f, c.duration));
                if (u >= 1f)
                {
                    c.go.SetActive(false);
                    continue;
                }

                float easeOut = 1f - Mathf.Pow(1f - u, 2.4f);
                float s = Mathf.Lerp(0.35f, c.maxScale, easeOut);
                c.go.transform.localScale = new Vector3(s, s, s);
                c.go.transform.position += c.forward * (Time.deltaTime * 0.65f);
                float alpha = Mathf.Pow(1f - u, 1.5f);
                if (c.mat != null)
                {
                    if (_pulseShader != null && c.mat.shader == _pulseShader)
                    {
                        c.mat.SetColor("_Color", c.color);
                        c.mat.SetFloat("_Alpha", alpha);
                    }
                    else
                    {
                        Color col = c.color;
                        col.a = alpha * 0.72f;
                        c.mat.SetColor("_BaseColor", col);
                    }
                }
            }

            for (int i = 0; i < _pathwayRingPool.Count; i++)
            {
                ActivePathwayRing pr = _pathwayRingPool[i];
                if (!pr.active) continue;

                pr.age += Time.deltaTime;
                if (pr.age < pr.delay)
                    continue;

                if (!pr.go.activeSelf) pr.go.SetActive(true);
                float u = Mathf.Clamp01((pr.age - pr.delay) / Mathf.Max(0.05f, pr.duration));
                if (u >= 1f)
                {
                    pr.active = false;
                    pr.go.SetActive(false);
                    continue;
                }

                float eased = pr.inwardEaseIn ? (u * u) : (1f - Mathf.Pow(1f - u, 3.0f));
                float radius = Mathf.Lerp(pr.startRadius, pr.endRadius, eased);
                pr.go.transform.localScale = new Vector3(radius, 1f, radius);
                float alpha = pr.inwardEaseIn ? Mathf.Sin(u * Mathf.PI) * 0.88f : Mathf.Pow(1f - u, 1.55f) * 0.94f;
                ApplyPathwayRingMpb(pr, alpha);
            }
        }

        private ActiveWave AcquireWave()
        {
            for (int i = 0; i < _pool.Count; i++)
            {
                if (!_pool[i].go.activeSelf)
                    return _pool[i];
            }

            var go = new GameObject($"PulseWave_{_pool.Count}");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = _discMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;

            Material mat;
            if (pulseMaterial != null)
            {
                mat = new Material(pulseMaterial);
                if (mat.HasProperty("_MaxHdr"))
                    mat.SetFloat("_MaxHdr", 1.45f);
            }
            else if (_pulseShader != null)
            {
                mat = new Material(_pulseShader);
                mat.SetFloat("_MaxHdr", 1.45f);
            }
            else
            {
                mat = _fallbackShader != null ? new Material(_fallbackShader) : new Material(Shader.Find("Sprites/Default"));
                mat.SetFloat("_Surface", 1f);
                mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                mat.SetInt("_ZWrite", 0);
                mat.renderQueue = 3005;
            }
            mr.sharedMaterial = mat;

            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = 7f;
            light.intensity = 1.4f;
            light.shadows = LightShadows.None;

            var entry = new ActiveWave
            {
                go = go,
                mat = mat,
                flashLight = light
            };
            _pool.Add(entry);
            return entry;
        }
    }
}
