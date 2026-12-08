using System;
using System.Collections.Generic;
using UnityEngine;
using Primordia.Audio;
using Primordia.Core;
using Primordia.Economy;
using Primordia.Gameplay;
using Primordia.Player;
using Primordia.Visuals;

namespace Primordia.Scales
{
    /// <summary>
    /// Escala 3 - III. Era Micorrizica:
    /// - Terreno PBR opaco (MycelialTerrain.shader) con relieve normal, charcos especulares y Desierto de Ceniza Seca exterior
    /// - Terraforming vivo (barren gris -> musgo verde vivo + venas iluminadas + helechos y esporas)
    /// - Red Micorrizica Viva: 7 Nodos Madre Fungicos conectados por venas luminosas que otorgan +22% velocidad y brotan nutrientes
    /// - Vegetacion reactiva al paso del jugador y de los Leviatanes
    /// </summary>
    public class Scale3MycorrhizalRig : ScaleRig
    {
        public static Scale3MycorrhizalRig Instance { get; private set; }

        [Serializable]
        public sealed class MotherNodeData
        {
            public Vector3 position;
            public Transform nodeTf;
            public MeshRenderer nodeMr;
            public bool awake;
            public int neighborA = -1;
            public int neighborB = -1;
        }

        [Serializable]
        public sealed class VeinSegmentData
        {
            public int nodeFrom;
            public int nodeTo;
            public LineRenderer line;
            public float growthSpawnCooldown;
        }

        [SerializeField] private MeshRenderer terrainRenderer;
        [SerializeField] private Material terrainMaterial;
        [SerializeField] private Material veinMaterial;
        [SerializeField] private ParticleSystem ashEmberParticles;
        [SerializeField] private ParticleSystem livingSporeParticles;
        [SerializeField] private List<Transform> fernClusters = new List<Transform>();
        [SerializeField] private List<MotherNodeData> motherNodes = new List<MotherNodeData>();
        [SerializeField] private List<VeinSegmentData> veinSegments = new List<VeinSegmentData>();

        private MaterialPropertyBlock _terrainMpb;
        private MaterialPropertyBlock _nodeMpb;
        private float _veinNutrientTimer = 3.5f;
        private bool _networkDiscovered;

        public const float VeinSpeedBonusRatio = 0.22f;

        public int TotalMotherNodes => motherNodes.Count;
        public int AwakeMotherNodeCount
        {
            get
            {
                int c = 0;
                for (int i = 0; i < motherNodes.Count; i++)
                    if (motherNodes[i].awake) c++;
                return c;
            }
        }
        public float ActiveNodeRatio => TotalMotherNodes > 0 ? AwakeMotherNodeCount / (float)TotalMotherNodes : 0f;
        public float CurrentTerraformProgress
        {
            get
            {
                EconomyManager eco = EconomyManager.Instance;
                float ecoProg = eco != null ? eco.MasteryProgressNormalized : 0f;
                return Mathf.Clamp01(ecoProg * 0.65f + ActiveNodeRatio * 0.45f);
            }
        }

        public bool IsPlayerOnLitVeinNow { get; private set; }

        public Vector3 GetMotherNodePosition(int index)
        {
            if (index < 0 || index >= motherNodes.Count) return Vector3.zero;
            return motherNodes[index].position;
        }

        public event Action<int, int> MotherNodeAwakened;

        public void BindRuntimeAssets(
            MeshRenderer terrainMr,
            Material tMat,
            Material vMat,
            ParticleSystem ashPs,
            ParticleSystem sporePs,
            List<Transform> ferns,
            List<MotherNodeData> nodes,
            List<VeinSegmentData> veins)
        {
            terrainRenderer = terrainMr;
            terrainMaterial = tMat;
            veinMaterial = vMat;
            ashEmberParticles = ashPs;
            livingSporeParticles = sporePs;
            fernClusters.Clear();
            if (ferns != null) fernClusters.AddRange(ferns);
            motherNodes.Clear();
            if (nodes != null) motherNodes.AddRange(nodes);
            veinSegments.Clear();
            if (veins != null) veinSegments.AddRange(veins);
            RefreshVeinVisuals();
        }

        private void Awake()
        {
            Instance = this;
            _terrainMpb = new MaterialPropertyBlock();
            _nodeMpb = new MaterialPropertyBlock();
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        public override void OnScaleActivated()
        {
            base.OnScaleActivated();
            Instance = this;
            RefreshVeinVisuals();
        }

        public void ResetNetworkForScale()
        {
            for (int i = 0; i < motherNodes.Count; i++)
                motherNodes[i].awake = false;
            _networkDiscovered = false;
            IsPlayerOnLitVeinNow = false;
            RefreshVeinVisuals();
        }

        public int AwakenNodesInRadius(Vector3 worldPos, float radius)
        {
            int count = 0;
            float rSqr = radius * radius;
            for (int i = 0; i < motherNodes.Count; i++)
            {
                MotherNodeData node = motherNodes[i];
                if (node.awake) continue;
                float dx = worldPos.x - node.position.x;
                float dz = worldPos.z - node.position.z;
                if (dx * dx + dz * dz <= rSqr)
                {
                    if (AwakenMotherNode(i))
                        count++;
                }
            }
            return count;
        }

        public bool AwakenMotherNode(int index)
        {
            if (index < 0 || index >= motherNodes.Count) return false;
            MotherNodeData node = motherNodes[index];
            if (node.awake) return false;

            node.awake = true;
            if (!_networkDiscovered)
            {
                _networkDiscovered = true;
                BiologicalCodex.Discover("g_mycorrhizal_network");
            }

            PrimordiaAudio.Instance?.PlayCystBurst();
            ShockwavePulseEffect.Instance?.SpawnPulse(node.position, 8.2f);
            ShockwavePulseEffect.Instance?.EmitOrganicAreaSpores(
                node.position + Vector3.up * 0.4f, 4.5f,
                PrimordiaPalette.MycelialVein, PrimordiaPalette.SovereignCrest, 32, 2.5f, 8.5f);

            // Brotar nutrientes ricos en los tramos conectados al nodo recién despertado
            for (int v = 0; v < veinSegments.Count; v++)
            {
                VeinSegmentData seg = veinSegments[v];
                if (seg.nodeFrom == index || seg.nodeTo == index)
                {
                    Vector3 a = motherNodes[seg.nodeFrom].position;
                    Vector3 b = motherNodes[seg.nodeTo].position;
                    Vector3 mid = Vector3.Lerp(a, b, 0.5f);
                    ResourceNodeManager.Instance?.SpawnBurstNodesAround(mid, 4, minTier: 2, maxTier: 3, spreadRadius: 2.8f);
                }
            }

            RefreshVeinVisuals();
            MotherNodeAwakened?.Invoke(index, AwakeMotherNodeCount);
            return true;
        }

        private void Update()
        {
            if (!gameObject.activeInHierarchy) return;

            float terra = CurrentTerraformProgress;
            float netRatio = ActiveNodeRatio;

            if (terrainRenderer != null && _terrainMpb != null)
            {
                _terrainMpb.SetFloat("_TerraformProgress", terra);
                _terrainMpb.SetFloat("_ActiveNodeRatio", netRatio);
                terrainRenderer.SetPropertyBlock(_terrainMpb);
            }

            if (terrainMaterial != null)
            {
                terrainMaterial.SetFloat("_TerraformProgress", terra);
                terrainMaterial.SetFloat("_ActiveNodeRatio", netRatio);
            }

            // Actualizar vectores globales de vegetacion reactiva (_PrimordiaBendActor0..2)
            PlayerOrganismController player = PlayerOrganismController.Instance;
            Vector3 pPos = player != null ? player.transform.position : new Vector3(9999f, 0f, 9999f);
            Shader.SetGlobalVector("_PrimordiaBendActor0", new Vector4(pPos.x, pPos.z, player != null ? 2.6f : 0f, player != null && player.IsLeaping ? 0.35f : 1.0f));

            var levBuffer = _sharedActorBuffer;
            levBuffer.Clear();
            PredatorManager.Instance?.GetActiveLeviathanPositions(levBuffer);
            Vector4 a1 = levBuffer.Count > 0 ? new Vector4(levBuffer[0].x, levBuffer[0].z, 4.4f, 1.35f) : Vector4.zero;
            Vector4 a2 = levBuffer.Count > 1 ? new Vector4(levBuffer[1].x, levBuffer[1].z, 4.4f, 1.35f) : Vector4.zero;
            Shader.SetGlobalVector("_PrimordiaBendActor1", a1);
            Shader.SetGlobalVector("_PrimordiaBendActor2", a2);

            // Crecimiento vivo de helechos con terraformacion
            float fernScale = Mathf.Lerp(0.42f, 1.35f, terra);
            for (int i = 0; i < fernClusters.Count; i++)
            {
                Transform f = fernClusters[i];
                if (f != null)
                    f.localScale = Vector3.one * fernScale;
            }

            // Despertar nodos madre al pasar cerca en modo Jugando
            if (player != null && !player.IsRespawning && (PrimordiaGameController.Instance == null || PrimordiaGameController.Instance.Mode == PrimordiaMode.Playing))
            {
                AwakenNodesInRadius(pPos, 3.4f);
                IsPlayerOnLitVeinNow = !player.IsLeaping && IsPositionOnLitVein(pPos);
            }
            else
            {
                IsPlayerOnLitVeinNow = false;
            }

            // Generacion periodica de nutrientes valiosos sobre venas encendidas
            if (AwakeMotherNodeCount > 0 && (PrimordiaGameController.Instance == null || PrimordiaGameController.Instance.Mode == PrimordiaMode.Playing))
            {
                _veinNutrientTimer -= Time.deltaTime;
                if (_veinNutrientTimer <= 0f)
                {
                    _veinNutrientTimer = Mathf.Lerp(5.5f, 2.8f, netRatio);
                    SpawnNutrientAlongLitVein();
                }
            }

            // Actualizar brillo pulsante en nodos madre y venas
            UpdateNodeGlowVisuals();

            if (livingSporeParticles != null)
            {
                var em = livingSporeParticles.emission;
                em.rateOverTime = Mathf.Lerp(4f, 36f, terra);
            }
            if (ashEmberParticles != null)
            {
                var em = ashEmberParticles.emission;
                em.rateOverTime = Mathf.Lerp(28f, 14f, terra);
            }
        }

        private static readonly List<Vector3> _sharedActorBuffer = new List<Vector3>(4);

        public bool IsPositionOnLitVein(Vector3 worldPos)
        {
            Vector2 p = new Vector2(worldPos.x, worldPos.z);
            for (int i = 0; i < veinSegments.Count; i++)
            {
                VeinSegmentData seg = veinSegments[i];
                if (!IsVeinLit(seg)) continue;
                Vector3 a3 = motherNodes[seg.nodeFrom].position;
                Vector3 b3 = motherNodes[seg.nodeTo].position;
                Vector2 a = new Vector2(a3.x, a3.z);
                Vector2 b = new Vector2(b3.x, b3.z);
                if (DistancePointToSegmentSq(p, a, b) <= 4.4f) // <= ~2.1m de ancho de vena
                    return true;
            }
            return false;
        }

        private bool IsVeinLit(VeinSegmentData seg)
        {
            if (seg == null) return false;
            if (seg.nodeFrom < 0 || seg.nodeFrom >= motherNodes.Count || seg.nodeTo < 0 || seg.nodeTo >= motherNodes.Count)
                return false;
            return motherNodes[seg.nodeFrom].awake || motherNodes[seg.nodeTo].awake;
        }

        private void SpawnNutrientAlongLitVein()
        {
            for (int attempt = 0; attempt < veinSegments.Count; attempt++)
            {
                int idx = UnityEngine.Random.Range(0, veinSegments.Count);
                VeinSegmentData seg = veinSegments[idx];
                if (!IsVeinLit(seg)) continue;
                Vector3 a = motherNodes[seg.nodeFrom].position;
                Vector3 b = motherNodes[seg.nodeTo].position;
                Vector3 pt = Vector3.Lerp(a, b, UnityEngine.Random.Range(0.18f, 0.82f));
                ResourceNodeManager.Instance?.SpawnBurstNodesAround(pt, 2, minTier: 2, maxTier: 3, spreadRadius: 1.8f);
                return;
            }
        }

        private void RefreshVeinVisuals()
        {
            for (int i = 0; i < veinSegments.Count; i++)
            {
                VeinSegmentData seg = veinSegments[i];
                if (seg.line == null) continue;
                bool lit = IsVeinLit(seg);
                seg.line.enabled = lit;
                if (!lit) continue;
                bool both = motherNodes[seg.nodeFrom].awake && motherNodes[seg.nodeTo].awake;
                seg.line.startWidth = both ? 0.22f : 0.14f;
                seg.line.endWidth = seg.line.startWidth;
                Color c = both
                    ? new Color(0.16f, 0.90f, 0.62f, 0.56f)
                    : new Color(0.56f, 0.86f, 0.22f, 0.36f);
                seg.line.startColor = c;
                seg.line.endColor = c;
            }
        }

        private void UpdateNodeGlowVisuals()
        {
            if (_nodeMpb == null) return;
            float t = Time.time;
            for (int i = 0; i < motherNodes.Count; i++)
            {
                MotherNodeData node = motherNodes[i];
                if (node.nodeMr == null) continue;
                float pulse = 0.5f + 0.5f * Mathf.Sin(t * (node.awake ? 4.2f : 1.6f) + i);
                Color col = node.awake
                    ? Color.Lerp(PrimordiaPalette.MycelialVein, PrimordiaPalette.SovereignCrest, pulse * 0.45f)
                    : new Color(0.32f, 0.36f, 0.34f, 1f);
                _nodeMpb.SetColor("_InstanceTint", col);
                _nodeMpb.SetFloat("_InstanceBoost", node.awake ? (0.85f + pulse * 0.45f) : 0.10f);
                _nodeMpb.SetFloat("_InstanceEmission", node.awake ? 0.90f : 0.04f);
                node.nodeMr.SetPropertyBlock(_nodeMpb);
            }
        }

        private static float DistancePointToSegmentSq(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float lenSq = Vector2.Dot(ab, ab);
            if (lenSq < 0.0001f) return Vector2.SqrMagnitude(p - a);
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / lenSq);
            Vector2 proj = a + ab * t;
            return Vector2.SqrMagnitude(p - proj);
        }

        public override void OnUpgradePurchased(UpgradeBranchId id, int newLevel)
        {
        }
    }
}
