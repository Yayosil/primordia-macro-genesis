using System.Collections.Generic;
using UnityEngine;
using Primordia.Core;

namespace Primordia.Visuals
{
    /// <summary>
    /// Pool visual de ondas de choque 3D luminosas + estallido de particulas y luz dinamica
    /// al activar Pulsos Quimicos/Termicos sobre el diorama.
    /// </summary>
    public class ShockwavePulseEffect : MonoBehaviour
    {
        public static ShockwavePulseEffect Instance { get; private set; }

        private class ActiveRing
        {
            public GameObject go;
            public Material mat;
            public Light flashLight;
            public float age;
            public float duration;
            public float maxRadius;
            public Color baseColor;
        }

        private readonly List<ActiveRing> _pool = new List<ActiveRing>();
        private Mesh _ringMesh;
        private Shader _unlitShader;
        private ParticleSystem _burstParticles;

        private void Awake()
        {
            Instance = this;
            _ringMesh = ProceduralMeshFactory.CreateShockwaveRingMesh(0.84f, 1.0f, 64);
            _unlitShader = Shader.Find("Universal Render Pipeline/Unlit");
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
            main.maxParticles = 280;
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
                new[]
                {
                    new GradientColorKey(Color.white, 0f),
                    new GradientColorKey(Color.white, 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0.90f, 0f),
                    new GradientAlphaKey(0.0f, 1f)
                }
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
                pMat.SetFloat("_MaxHdr", 1.55f);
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
            ActiveRing ring = AcquireRing();
            ring.go.SetActive(true);
            ring.go.transform.position = worldPos + Vector3.up * 0.10f;
            ring.go.transform.localScale = Vector3.one * 0.5f;
            ring.age = 0f;
            ring.duration = 0.68f;
            ring.maxRadius = Mathf.Max(2.5f, maxRadius);
            ring.baseColor = PrimordiaPalette.S1BioCyan * 1.45f;

            if (ring.flashLight != null)
            {
                ring.flashLight.enabled = true;
                ring.flashLight.color = PrimordiaPalette.S1BioCyan;
                ring.flashLight.intensity = 2.0f;
                ring.flashLight.range = Mathf.Clamp(maxRadius * 1.15f, 4f, 12f);
            }

            if (_burstParticles != null)
            {
                _burstParticles.transform.position = worldPos + Vector3.up * 0.12f;
                var emit = new ParticleSystem.EmitParams
                {
                    startColor = new Color(PrimordiaPalette.S1BioCyan.r, PrimordiaPalette.S1BioCyan.g, PrimordiaPalette.S1BioCyan.b, 0.8f),
                    applyShapeToPosition = true
                };
                _burstParticles.Emit(emit, 18);
            }
        }

        private void Update()
        {
            for (int i = 0; i < _pool.Count; i++)
            {
                ActiveRing r = _pool[i];
                if (!r.go.activeSelf) continue;

                r.age += Time.deltaTime;
                float u = Mathf.Clamp01(r.age / r.duration);
                if (u >= 1f)
                {
                    r.go.SetActive(false);
                    continue;
                }

                float easeOut = 1f - Mathf.Pow(1f - u, 3f);
                float radius = Mathf.Lerp(0.25f, r.maxRadius, easeOut);
                r.go.transform.localScale = new Vector3(radius, 1f, radius);

                float alpha = (1f - u) * (1f - u);
                if (r.mat != null)
                {
                    Color c = r.baseColor;
                    c.a = alpha;
                    r.mat.SetColor("_BaseColor", c);
                }

                if (r.flashLight != null)
                {
                    r.flashLight.intensity = (1f - u) * 2.0f;
                }
            }
        }

        private ActiveRing AcquireRing()
        {
            for (int i = 0; i < _pool.Count; i++)
            {
                if (!_pool[i].go.activeSelf)
                    return _pool[i];
            }

            var go = new GameObject($"PulseRing_{_pool.Count}");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = _ringMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;

            Material mat = _unlitShader != null ? new Material(_unlitShader) : new Material(Shader.Find("Sprites/Default"));
            mat.SetFloat("_Surface", 1f);
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.renderQueue = 3105;
            mr.sharedMaterial = mat;

            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = 7f;
            light.intensity = 4f;
            light.shadows = LightShadows.None;

            var entry = new ActiveRing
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
