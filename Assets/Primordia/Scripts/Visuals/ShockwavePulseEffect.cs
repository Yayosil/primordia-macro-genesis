using System.Collections.Generic;
using UnityEngine;
using Primordia.Core;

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
            public float nextSpiralEmit;
            public Color primary;
            public Color secondary;
        }

        private readonly List<ActiveWave> _pool = new List<ActiveWave>();
        private readonly List<ActiveVortex> _vortexPool = new List<ActiveVortex>();
        private Mesh _discMesh;
        private Shader _pulseShader;
        private Shader _vortexShader;
        private Shader _fallbackShader;
        private ParticleSystem _burstParticles;

        public const float VortexWavePhaseSeconds = 0.25f;
        public const float VortexImplosionEndSeconds = 1.10f;

        private void Awake()
        {
            Instance = this;
            _discMesh = ProceduralMeshFactory.CreateDiscMesh(1.0f, 64);
            _pulseShader = Shader.Find("Primordia/ShockwavePulse");
            _vortexShader = Shader.Find("Primordia/VortexSwirl");
            _fallbackShader = Shader.Find("Universal Render Pipeline/Unlit");
            BuildParticleBurst();
        }

        private void OnDestroy()
        {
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
        /// Impulso Flagelar [Shift]: destello direccional + chorro de micro-burbujas tenidas por especie.
        /// </summary>
        public void SpawnDashFlash(Vector3 worldPos, Vector3 dir, Color tint)
        {
            Vector3 d = new Vector3(dir.x, 0f, dir.z);
            if (d.sqrMagnitude < 0.0001f) d = Vector3.forward;
            d.Normalize();

            SpawnEtherealWave(worldPos - d * 0.25f, 2.6f, 0.30f, tint, 1.2f);

            if (_burstParticles == null) return;
            Vector3 side = new Vector3(-d.z, 0f, d.x);
            const int bubbles = 26;
            for (int i = 0; i < bubbles; i++)
            {
                float spread = Random.Range(-1f, 1f);
                Vector3 vel = (-d * Random.Range(1.8f, 4.6f)) + side * spread * Random.Range(0.8f, 2.2f) + Vector3.up * Random.Range(0.1f, 0.6f);
                var ep = new ParticleSystem.EmitParams
                {
                    position = worldPos + Vector3.up * 0.14f + side * spread * 0.22f,
                    velocity = vel,
                    startSize = Random.Range(0.10f, 0.26f),
                    startLifetime = Random.Range(0.32f, 0.62f),
                    startColor = new Color(tint.r, tint.g, tint.b, 0.78f)
                };
                _burstParticles.Emit(ep, 1);
            }

            // Destello frontal: chispas cortas en la direccion del impulso
            for (int i = 0; i < 8; i++)
            {
                var ep = new ParticleSystem.EmitParams
                {
                    position = worldPos + Vector3.up * 0.16f + d * 0.35f,
                    velocity = d * Random.Range(3.5f, 6.0f) + side * Random.Range(-1.2f, 1.2f),
                    startSize = Random.Range(0.12f, 0.20f),
                    startLifetime = Random.Range(0.18f, 0.30f),
                    startColor = new Color(1f, 1f, 1f, 0.70f) * 0.5f + new Color(tint.r, tint.g, tint.b, 0.70f) * 0.5f
                };
                _burstParticles.Emit(ep, 1);
            }
        }

        /// <summary>
        /// Vortice de Absorcion [Espacio] (Era II): fase 1 onda prismatica fina (0-0.35s) +
        /// fase 2 espiral giratoria que implosiona hacia el avatar (0.35-1.1s) con particulas en espiral.
        /// </summary>
        public void SpawnVortexImplosion(Transform follow, Vector3 worldPos, float radius, Color primary, Color secondary)
        {
            float r = Mathf.Max(2.5f, radius);
            SpawnEtherealWave(worldPos, r * 1.05f, VortexWavePhaseSeconds + 0.12f, secondary, 1.6f);
            SpawnEtherealWave(worldPos + Vector3.up * 0.03f, r * 0.82f, VortexWavePhaseSeconds, primary, 0f);

            ActiveVortex v = AcquireVortex();
            v.follow = follow;
            v.anchor = worldPos;
            v.age = 0f;
            v.delay = VortexWavePhaseSeconds;
            v.duration = VortexImplosionEndSeconds - VortexWavePhaseSeconds;
            v.radius = r;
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
            }
            if (v.coreLight != null)
            {
                v.coreLight.color = Color.Lerp(primary, secondary, 0.4f);
                v.coreLight.intensity = 0f;
                v.coreLight.range = Mathf.Clamp(r * 1.2f, 4f, 14f);
            }
        }

        private void EmitInwardSpiral(ActiveVortex v, Vector3 center, float u)
        {
            if (_burstParticles == null) return;
            const int perBurst = 10;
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
            if (_vortexShader != null)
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
            if (_pulseShader != null)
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
