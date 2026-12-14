using System.Collections.Generic;
using UnityEngine;
using Primordia.Core;
using Primordia.Economy;
using Primordia.Player;

namespace Primordia.Gameplay
{
    /// <summary>
    /// Ecosistema ambiental vivo y reactivo para Eras I y II:
    /// - 42 grupos de flora bentonica translucida que se apartan y doblan elasticamente al paso del jugador/aliados
    /// - 60 micro-plancton decorativos (GPU Instancing en 1 draw call) que se dispersan al pasar por ellos
    /// </summary>
    public class AmbientEcosystemController : MonoBehaviour
    {
        public static AmbientEcosystemController Instance { get; private set; }

        private struct BenthicFloraUnit
        {
            public Transform tf;
            public Vector3 basePos;
            public float baseYaw;
            public float baseScale;
            public float phase;
            public Vector2 bend;
            public Vector2 bendVel;
        }

        private struct PlanktonSwimmer
        {
            public Vector3 pos;
            public Vector3 vel;
            public Vector3 homeOffset;
            public int schoolIdx;
            public float scale;
            public float phase;
        }

        private const int FloraCount = 42;
        private const int PlanktonCount = 60;
        private const int SchoolCount = 6;

        [SerializeField] private Mesh filamentMesh;
        [SerializeField] private Mesh algaeMesh;
        [SerializeField] private Mesh anemoneMesh;
        [SerializeField] private Mesh planktonMesh;
        [SerializeField] private Mesh fernMesh;
        [SerializeField] private Material floraMaterial;
        [SerializeField] private Material solidFloraMaterial;
        [SerializeField] private Material planktonMaterial;

        private readonly List<BenthicFloraUnit> _flora = new List<BenthicFloraUnit>(FloraCount);
        private readonly PlanktonSwimmer[] _plankton = new PlanktonSwimmer[PlanktonCount];
        private readonly Matrix4x4[] _planktonMatrices = new Matrix4x4[PlanktonCount];
        private readonly Vector4[] _planktonTints = new Vector4[PlanktonCount];
        private MaterialPropertyBlock _planktonMpb;

        private readonly Vector3[] _schoolCenters = new Vector3[SchoolCount];
        private readonly List<Vector3> _allyBuffer = new List<Vector3>(16);
        private readonly List<Vector4> _leviathanPushZones = new List<Vector4>(8);
        private Transform _floraRoot;
        private ScaleConfig _cfg;
        private int _scaleIndex = 1;
        private bool _initialized;
        private bool _ambientFxHigh = true;

        public void SetAmbientDensity(bool high)
        {
            _ambientFxHigh = high;
            for (int i = 0; i < _flora.Count; i++)
            {
                if (_flora[i].tf != null)
                    _flora[i].tf.gameObject.SetActive(high || (i % 2 == 0));
            }
        }

        private void Awake()
        {
            Instance = this;
            _planktonMpb = new MaterialPropertyBlock();
            EnsureInitialized();
        }

        private void EnsureInitialized()
        {
            if (planktonMaterial != null)
                planktonMaterial.enableInstancing = true;
            if (filamentMesh != null && planktonMesh != null && floraMaterial != null && planktonMaterial != null)
                _initialized = true;
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        public void InitializeAssets(
            Mesh filMesh,
            Mesh algMesh,
            Mesh anemMesh,
            Mesh plankMesh,
            Material floraMat,
            Material plankMat,
            Mesh frnMesh = null,
            Material solFloraMat = null)
        {
            filamentMesh = filMesh;
            algaeMesh = algMesh;
            anemoneMesh = anemMesh;
            planktonMesh = plankMesh;
            floraMaterial = floraMat;
            planktonMaterial = plankMat;
            if (frnMesh != null) fernMesh = frnMesh;
            if (solFloraMat != null) solidFloraMaterial = solFloraMat;
            if (planktonMaterial != null)
                planktonMaterial.enableInstancing = true;
            _initialized = true;
        }

        public void ConfigureForScale(int scaleIndex, ScaleConfig cfg)
        {
            _scaleIndex = Mathf.Clamp(scaleIndex, 1, 3);
            _cfg = cfg;
            EnsureInitialized();
            if (!_initialized || _cfg == null) return;

            RebuildBenthicFlora();
            InitPlanktonSchools();
        }

        private void RebuildBenthicFlora()
        {
            if (_floraRoot != null)
                Destroy(_floraRoot.gameObject);

            _flora.Clear();
            var rootGo = new GameObject($"BenthicFlora_Era{_scaleIndex}");
            rootGo.transform.SetParent(transform, false);
            _floraRoot = rootGo.transform;

            var mpbEra1 = new MaterialPropertyBlock();
            mpbEra1.SetColor("_BaseColor", new Color(0.10f, 0.56f, 0.54f, 0.62f));
            var mpbEra2 = new MaterialPropertyBlock();
            mpbEra2.SetColor("_BaseColor", new Color(0.16f, 0.66f, 0.44f, 0.68f));
            var mpbEra3 = new MaterialPropertyBlock();
            mpbEra3.SetColor("_InstanceTint", new Color(0.18f, 0.56f, 0.24f, 1.0f));
            mpbEra3.SetFloat("_InstanceBoost", 0.14f);

            float rMin = _scaleIndex >= 3 ? 6.5f : (_scaleIndex == 2 ? 5.2f : 2.8f);
            float rMax = Mathf.Max(rMin + 2f, _cfg.playableRadius - 1.5f);

            for (int i = 0; i < FloraCount; i++)
            {
                float ang = (i / (float)FloraCount) * Mathf.PI * 2f + Mathf.Sin(i * 1.7f) * 0.25f;
                float u = (i * 0.6180339887f) % 1f;
                float r = Mathf.Lerp(rMin, rMax, Mathf.Sqrt(u));
                float yBase = _scaleIndex >= 3 ? _cfg.playPlaneHeight : (_scaleIndex == 2 ? 0.08f : 0.02f);
                Vector3 pos = new Vector3(Mathf.Cos(ang) * r, yBase, Mathf.Sin(ang) * r);

                Mesh chosenMesh = _scaleIndex >= 3
                    ? (fernMesh != null ? fernMesh : algaeMesh)
                    : (_scaleIndex == 1
                        ? filamentMesh
                        : ((i % 3 == 0 && anemoneMesh != null) ? anemoneMesh : algaeMesh));

                var go = new GameObject($"Flora_{i}");
                go.transform.SetParent(_floraRoot, false);
                go.transform.localPosition = pos;
                float yaw = i * 47f;
                go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
                float sc = (_scaleIndex >= 3 ? 0.85f : (_scaleIndex == 2 ? 0.92f : 0.65f)) + (i % 4) * 0.14f;
                go.transform.localScale = Vector3.one * sc;

                go.AddComponent<MeshFilter>().sharedMesh = chosenMesh;
                var mr = go.AddComponent<MeshRenderer>();
                bool useSolidPbr = _scaleIndex >= 3 && solidFloraMaterial != null;
                mr.sharedMaterial = useSolidPbr ? solidFloraMaterial : floraMaterial;
                mr.shadowCastingMode = useSolidPbr ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = useSolidPbr;
                mr.SetPropertyBlock(useSolidPbr ? mpbEra3 : (_scaleIndex == 1 ? mpbEra1 : mpbEra2));

                _flora.Add(new BenthicFloraUnit
                {
                    tf = go.transform,
                    basePos = pos,
                    baseYaw = yaw,
                    baseScale = sc,
                    phase = i * 0.63f
                });
            }

            SetAmbientDensity(_ambientFxHigh);
        }

        private void InitPlanktonSchools()
        {
            float maxR = _cfg.zone2Radius * 0.88f;
            for (int s = 0; s < SchoolCount; s++)
            {
                float ang = (s / (float)SchoolCount) * Mathf.PI * 2f;
                float dist = (s == 0 || s == 3) ? UnityEngine.Random.Range(2.6f, 4.6f) : Mathf.Lerp(5.5f, maxR, (s % 2 == 0) ? 0.45f : 0.82f);
                _schoolCenters[s] = new Vector3(Mathf.Cos(ang) * dist, _cfg.playPlaneHeight + 0.18f, Mathf.Sin(ang) * dist);
            }

            for (int i = 0; i < PlanktonCount; i++)
            {
                int sch = i % SchoolCount;
                Vector2 jitter = new Vector2(Mathf.Cos(i * 2.1f), Mathf.Sin(i * 1.7f)) * (0.8f + (i % 5) * 0.45f);
                Vector3 off = new Vector3(jitter.x, ((i % 3) - 1) * 0.08f, jitter.y);
                Vector3 pos = _schoolCenters[sch] + off;

                _plankton[i] = new PlanktonSwimmer
                {
                    pos = pos,
                    vel = Vector3.zero,
                    homeOffset = off,
                    schoolIdx = sch,
                    scale = (_scaleIndex >= 2 ? 0.14f : 0.095f) + (i % 3) * 0.015f,
                    phase = i * 0.42f
                };

                Color c = _scaleIndex >= 3
                    ? ((i % 3 == 0) ? new Color(0.92f, 0.78f, 0.34f, 0.55f) : new Color(0.26f, 0.88f, 0.58f, 0.50f))
                    : ((i % 3 == 0) ? new Color(0.10f, 0.72f, 0.78f, 0.65f) : new Color(0.16f, 0.78f, 0.56f, 0.60f));
                _planktonTints[i] = c;
            }
            _planktonMpb.SetVectorArray("_InstanceTint", _planktonTints);
        }

        private void Update()
        {
            if (!_initialized || _cfg == null) return;
            if (PrimordiaGameController.Instance != null && PrimordiaGameController.Instance.Mode == PrimordiaMode.Title)
                return;

            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            Vector3 playerPos = PlayerOrganismController.Instance != null
                ? PlayerOrganismController.Instance.transform.position
                : new Vector3(9999f, 0f, 9999f);

            _allyBuffer.Clear();
            ResourceNodeManager.Instance?.GetActiveAllyPositions(_allyBuffer);
            _leviathanPushZones.Clear();
            PredatorManager.Instance?.GetActiveLeviathanPushZones(_leviathanPushZones);

            UpdateBenthicFlora(dt, playerPos);
            UpdateAndDrawPlankton(dt, playerPos);
        }

        private void UpdateBenthicFlora(float dt, Vector3 playerPos)
        {
            const float pushRadius = 3.2f;
            float t = Time.time;

            for (int i = 0; i < _flora.Count; i++)
            {
                BenthicFloraUnit u = _flora[i];
                if (u.tf == null) continue;

                Vector2 push = ComputeSwimmerPush(u.basePos, playerPos, pushRadius, 1.0f);
                for (int a = 0; a < _allyBuffer.Count; a++)
                    push += ComputeSwimmerPush(u.basePos, _allyBuffer[a], 2.2f, 0.55f);
                for (int l = 0; l < _leviathanPushZones.Count; l++)
                {
                    Vector4 pz = _leviathanPushZones[l];
                    push += ComputeSwimmerPush(u.basePos, new Vector3(pz.x, u.basePos.y, pz.y), pz.z, pz.w);
                }

                // Muelle-amortiguador elastico suave
                Vector2 target = Vector2.ClampMagnitude(push, 1.0f);
                Vector2 force = (target - u.bend) * 28f - u.bendVel * 7.5f;
                u.bendVel += force * dt;
                u.bend += u.bendVel * dt;

                float swayX = Mathf.Sin(t * 1.6f + u.phase) * 5.0f;
                float swayZ = Mathf.Cos(t * 1.3f + u.phase) * 5.0f;
                // Inclinar alejandose del nadador (+Z tilt para empujar en Z, -X tilt para empujar en X)
                float tiltX = swayX + u.bend.y * 36f;
                float tiltZ = swayZ - u.bend.x * 36f;
                u.tf.localRotation = Quaternion.Euler(tiltX, u.baseYaw, tiltZ);

                _flora[i] = u;
            }
        }

        private static Vector2 ComputeSwimmerPush(Vector3 floraPos, Vector3 swimmerPos, float radius, float weight)
        {
            Vector2 d = new Vector2(floraPos.x - swimmerPos.x, floraPos.z - swimmerPos.z);
            float dist = d.magnitude;
            if (dist >= radius || dist < 0.001f)
                return Vector2.zero;
            float strength = (1f - dist / radius) * weight;
            return (d / dist) * strength;
        }

        private void UpdateAndDrawPlankton(float dt, Vector3 playerPos)
        {
            if (planktonMesh == null || planktonMaterial == null) return;

            float t = Time.time;
            float orbitR = _cfg.zone2Radius * 0.68f;
            for (int s = 0; s < SchoolCount; s++)
            {
                float ang = (s / (float)SchoolCount) * Mathf.PI * 2f + t * (0.09f + (s % 2) * 0.04f);
                float r = (s == 0 || s == 3)
                    ? Mathf.Lerp(3.8f, 6.5f, 0.5f + 0.5f * Mathf.Sin(t * 0.35f + s))
                    : orbitR * (0.42f + 0.45f * Mathf.Sin(t * 0.25f + s));
                _schoolCenters[s] = new Vector3(Mathf.Cos(ang) * r, _cfg.playPlaneHeight + 0.16f, Mathf.Sin(ang) * r);
                if (Vector2.Distance(new Vector2(_schoolCenters[s].x, _schoolCenters[s].z), new Vector2(playerPos.x, playerPos.z)) <= 6.0f)
                    BiologicalCodex.Discover("a_plankton");
            }

            const float scatterR = 5.0f;
            for (int i = 0; i < PlanktonCount; i++)
            {
                PlanktonSwimmer p = _plankton[i];
                Vector3 goal = _schoolCenters[p.schoolIdx] + p.homeOffset;
                goal.y += Mathf.Sin(t * 2.2f + p.phase) * 0.06f;

                Vector3 steer = (goal - p.pos) * 3.2f;

                Vector3 away = p.pos - playerPos;
                away.y = 0f;
                float d = away.magnitude;
                if (d < scatterR && d > 0.01f)
                {
                    steer += (away / d) * ((1f - d / scatterR) * 18.0f);
                    BiologicalCodex.Discover("a_plankton");
                }

                p.vel = Vector3.Lerp(p.vel, steer, 1f - Mathf.Exp(-6.0f * dt));
                p.pos += p.vel * dt;
                _plankton[i] = p;

                Quaternion rot = p.vel.sqrMagnitude > 0.02f
                    ? Quaternion.LookRotation(p.vel.normalized, Vector3.up)
                    : Quaternion.Euler(0f, p.phase * 40f, 0f);
                _planktonMatrices[i] = Matrix4x4.TRS(p.pos, rot, new Vector3(p.scale, p.scale, p.scale * 1.45f));
            }

            int drawCount = _ambientFxHigh ? PlanktonCount : (PlanktonCount / 2);
            Graphics.DrawMeshInstanced(planktonMesh, 0, planktonMaterial, _planktonMatrices, drawCount, _planktonMpb);
        }
    }
}
