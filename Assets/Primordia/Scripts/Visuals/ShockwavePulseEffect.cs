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

        private readonly List<ActiveWave> _pool = new List<ActiveWave>();
        private Mesh _discMesh;
        private Shader _pulseShader;
        private Shader _fallbackShader;
        private ParticleSystem _burstParticles;

        private void Awake()
        {
            Instance = this;
            _discMesh = ProceduralMeshFactory.CreateDiscMesh(1.0f, 64);
            _pulseShader = Shader.Find("Primordia/ShockwavePulse");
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
