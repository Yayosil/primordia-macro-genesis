using System;
using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;

namespace Primordia.Visuals
{
    /// <summary>
    /// Locomocion organica determinista guiada por distancia real recorrida (strideLength) sobre esqueletos Generic:
    /// - Selecciona extremidades y rodillas mediante masa real de vertices (GetAllBoneWeights >= 0.25).
    /// - Aplica toda rotacion de huesos en LateUpdate() (tras Animator/Update) proyectada sobre ejes del root.
    /// - Emite eventos OnFootPlant(footWorldPos, legIndex) exactos al apoyar cada pata en stance.
    /// - Soporta capas suaves de animacion de estado (Idle vivo, Salto [E], Dash [Shift], Veneno, Comer, Embestida, Golpe, Flinch y Muerte).
    /// </summary>
    [DefaultExecutionOrder(500)]
    public sealed class ProceduralRigLocomotion : MonoBehaviour
    {
        public enum LocomotionStyle
        {
            Quadruped = 0,
            Isopod = 1,
            Centipede = 2,
            Colossus = 3,
            Arachnid = 4
        }

        [Serializable]
        private struct FrozenBoneTrack
        {
            public Transform bone;
            public Quaternion restLocalRot;
        }

        [Serializable]
        private struct RootAxisBoneTrack
        {
            public Transform bone;
            public Vector3 restLocalPos;
            public Quaternion restLocalRot;
            public Vector3 restLocalScale;
            public Vector3 parentLocalRightAxis;
            public Vector3 parentLocalUpAxis;
            public Vector3 parentLocalForwardAxis;
            public float zOrder;
            public float sideSign;
            public int pairIndex;
            public float currentDeg;

            // Articulacion secundaria (rodilla / tibia) y punta del pie para pisadas reales
            public Transform kneeBone;
            public Vector3 kneeRestLocalPos;
            public Quaternion kneeRestLocalRot;
            public Vector3 kneeRestLocalScale;
            public Vector3 kneeParentLocalRightAxis;
            public float kneeCurrentDeg;
            public Transform footTipBone;
            public float prevCycle;
            public bool hasPrevCycle;
        }

        private struct BoneWeightStats
        {
            public int vertexCount;
            public Vector3 centroidLocal;
            public float weightedMinY;
            public float weightedMaxY;
            public float subtreeMinY;
            public int subtreeVertCount;
        }

        private struct LegCandidateInfo
        {
            public Transform bone;
            public Vector3 localPos;
            public Vector3 centroidLocal;
            public float weightedMinY;
            public float score;
        }

        [Header("Configuracion de Locomocion por Distancia")]
        [SerializeField] private LocomotionStyle style = LocomotionStyle.Quadruped;
        [SerializeField] private float strideLength = 2.0f;
        [SerializeField] private float referenceSpeed = 5.6f;
        [SerializeField] private float maxLegDeg = 31.0f;
        [SerializeField] private float maxKneeDeg = 18.0f;
        [SerializeField] private float maxTailSpineDeg = 16.0f;
        [SerializeField] private float rootSwayDeg = 1.6f;
        [SerializeField] private float walkPitchDeg = 1.2f;
        [SerializeField] private float stepBobAmplitude = 0.016f;
        [SerializeField] private float breathAmplitude = 0.014f;

        private readonly List<FrozenBoneTrack> _frozenFrontBones = new List<FrozenBoneTrack>(32);
        private readonly List<RootAxisBoneTrack> _headNeckBones = new List<RootAxisBoneTrack>(6);
        private readonly List<RootAxisBoneTrack> _counterSpineBones = new List<RootAxisBoneTrack>(6);
        private readonly List<RootAxisBoneTrack> _antennaBones = new List<RootAxisBoneTrack>(6);
        private readonly List<RootAxisBoneTrack> _legRoots = new List<RootAxisBoneTrack>(32);
        private readonly List<RootAxisBoneTrack> _tailSpineBones = new List<RootAxisBoneTrack>(24);
        private readonly List<Animator> _controllerlessAnimators = new List<Animator>(4);
        private readonly List<Animation> _legacyAnimations = new List<Animation>(2);
        private Animator _hybridAnimator;
        private float _smoothedAnimSpeed;
        private float _prevRootYaw;
        private bool _hasPrevRootYaw;
        private float _prevHybridClipCycles;
        private bool _hasPrevHybridClipCycles;
        private float _hybridReferenceWalkSpeed = 4.8f;

        private Transform _visualRoot;
        private Vector3 _visualBindPos;
        private Quaternion _visualBindRot = Quaternion.identity;
        private Vector3 _visualBindScale = Vector3.one;

        // Estado continuo de locomocion
        private float _gaitPhase;
        private float _idleTime;
        private float _smoothedMoveAmp;
        private float _ampSmoothVel;
        private float _smoothedTurn;
        private float _airborneBlend;
        private float _aliveBlend = 1f;
        private Vector3 _lastWorldPos;
        private bool _hasLastWorldPos;
        private bool _initialized;

        // Capas suaves de estados de accion
        private bool _isDashing;
        private float _dashBlend;
        private bool _isCharging;
        private float _chargeBlend;
        private bool _isVenomSlowed;
        private float _venomSlowBlend;
        private float _airborneVerticalVel;

        private float _leapLaunchTimer;
        private float _leapLandTimer;
        private float _venomPulseTimer;
        private float _eatBiteTimer;
        private float _hitFlinchTimer;
        private float _sweepTimer;
        private float _sweepDuration = 0.55f;
        private float _sweepSideSign = 1f;

        private bool _isDyingCollapse;
        private float _deathCollapseElapsed;
        private float _deathCollapseDuration = 0.85f;
        private float _deathCollapseSide = 1f;

        private float _headExploreYaw;
        private float _headExploreTargetYaw;
        private float _headExploreTimer = 2.5f;

        private float _pendingDt;
        private float _pendingNormalizedSpeed;
        private float _pendingTurnBias;
        private bool _pendingIsAirborne;
        private bool _pendingIsCharging;
        private float _pendingDecay01;
        private float _pendingWorldSpeedXZ = -1f;
        private bool _hasTickedThisFrame;

        public event Action<Vector3, int> OnFootPlant;

        public int DiscoveredBoneCount { get; private set; }
        public int FrontFrozenBoneCount => _frozenFrontBones.Count;
        public int LegRootBoneCount => _legRoots.Count;
        public int LegKneeBoneCount { get; private set; }
        public int TailSpineBoneCount => _tailSpineBones.Count;
        public int SpineBoneCount => _tailSpineBones.Count;
        public int TailBoneCount => _tailSpineBones.Count;
        public int LegBoneCount => _legRoots.Count;
        public float LastMaxAppliedLegDeg { get; private set; }
        public float LastMaxAppliedKneeDeg { get; private set; }
        public float LastMaxAppliedTailDeg { get; private set; }
        public float LastVisualPitchDeg { get; private set; }
        public float LastVisualRollDeg { get; private set; }
        public float LastVisualScaleY { get; private set; } = 1f;
        public float GaitPhase => _gaitPhase;
        public float StrideLength => strideLength;
        public float ReferenceSpeed => referenceSpeed;
        public float LastWorldSpeedXZ { get; private set; }
        public bool StepFootfallTriggeredThisFrame { get; private set; }
        public int StepFootfallSide { get; private set; }
        public int TotalFootPlantsDebug { get; private set; }
        public bool IsDeathCollapseComplete => _isDyingCollapse && _deathCollapseElapsed >= _deathCollapseDuration;
        public bool IsInitialized => _initialized;
        public LocomotionStyle Style => style;
        public bool IsHybridAnimatorActive => _hybridAnimator != null && _hybridAnimator.enabled && _hybridAnimator.runtimeAnimatorController != null;
        public float CurrentAnimatorSpeed => _hybridAnimator != null ? _hybridAnimator.speed : 0f;
        public float HybridNormalizedClipTime { get; private set; }

        private void Awake()
        {
            EnsureInitialized();
            SuppressControllerlessAnimators();
        }

        private void OnEnable()
        {
            SuppressControllerlessAnimators();
        }

        public void ConfigureStyle(LocomotionStyle newStyle)
        {
            style = newStyle;
            switch (newStyle)
            {
                case LocomotionStyle.Colossus:
                    strideLength = 3.65f;
                    referenceSpeed = 3.45f;
                    maxLegDeg = 17.5f;
                    maxKneeDeg = 9.5f;
                    maxTailSpineDeg = 0f;
                    rootSwayDeg = 2.4f;
                    walkPitchDeg = 1.6f;
                    stepBobAmplitude = 0.032f;
                    breathAmplitude = 0.010f;
                    break;
                case LocomotionStyle.Arachnid:
                    strideLength = 1.65f;
                    referenceSpeed = 4.6f;
                    maxLegDeg = 22.0f;
                    maxKneeDeg = 14.0f;
                    maxTailSpineDeg = 0f;
                    rootSwayDeg = 1.4f;
                    walkPitchDeg = 1.0f;
                    stepBobAmplitude = 0.012f;
                    breathAmplitude = 0.012f;
                    break;
                case LocomotionStyle.Isopod:
                    strideLength = 1.25f;       // 1.1m - 1.4m
                    referenceSpeed = 5.0f;
                    maxLegDeg = 26.0f;          // +-26 deg
                    maxKneeDeg = 14.0f;
                    maxTailSpineDeg = 0f;
                    rootSwayDeg = 1.8f;         // <= 2.5 deg
                    walkPitchDeg = 1.4f;
                    stepBobAmplitude = 0.010f;
                    breathAmplitude = 0.012f;
                    break;
                case LocomotionStyle.Centipede:
                    strideLength = 2.2f;        // 2.0m - 2.4m
                    referenceSpeed = 4.6f;
                    maxLegDeg = 24.0f;          // +-24 deg
                    maxKneeDeg = 12.0f;
                    maxTailSpineDeg = 9.0f;     // 6 - 10 deg progresivo
                    rootSwayDeg = 0.9f;
                    walkPitchDeg = 0.6f;
                    stepBobAmplitude = 0.006f;
                    breathAmplitude = 0.010f;
                    break;
                default: // Quadruped (FungalSalamander)
                    strideLength = 2.0f;        // 1.8m - 2.2m
                    referenceSpeed = 5.6f;
                    maxLegDeg = 31.0f;          // 28 - 34 deg
                    maxKneeDeg = 18.0f;
                    maxTailSpineDeg = 16.0f;    // 14 - 18 deg progresivo
                    rootSwayDeg = 1.6f;
                    walkPitchDeg = 1.2f;
                    stepBobAmplitude = 0.016f;
                    breathAmplitude = 0.014f;
                    break;
            }
        }

        public void SetStrideLength(float meters)
        {
            strideLength = Mathf.Clamp(meters, 0.35f, 16.0f);
        }

        public void TriggerLeapLaunch()
        {
            _leapLaunchTimer = 0.10f;
            _leapLandTimer = 0f;
        }

        public void SetAirborneVerticalVelocity(float verticalVel)
        {
            _airborneVerticalVel = verticalVel;
        }

        public void TriggerLeapLand()
        {
            _leapLandTimer = 0.18f;
            _leapLaunchTimer = 0f;
            _airborneVerticalVel = 0f;
        }

        public void SetDashing(bool dashing)
        {
            _isDashing = dashing;
        }

        public void TriggerVenomPulse()
        {
            _venomPulseTimer = 0.28f;
        }

        public void TriggerEatBite()
        {
            _eatBiteTimer = 0.18f;
        }

        public void SetColossusChargeState(bool charging)
        {
            _isCharging = charging;
        }

        public void TriggerLeviathanSweep(float sideSign = 1f)
        {
            _sweepTimer = 0.55f;
            _sweepDuration = 0.55f;
            _sweepSideSign = sideSign >= 0f ? 1f : -1f;
        }

        public void TriggerHitFlinch()
        {
            _hitFlinchTimer = 0.15f;
        }

        public void SetVenomSlowed(bool slowed)
        {
            _isVenomSlowed = slowed;
        }

        public void TriggerDeathCollapse(float duration = 0.85f)
        {
            _isDyingCollapse = true;
            _deathCollapseElapsed = 0f;
            _deathCollapseDuration = Mathf.Max(0.25f, duration);
            _deathCollapseSide = (UnityEngine.Random.value >= 0.5f) ? 1f : -1f;
        }

        public void ResetGaitState()
        {
            _gaitPhase = 0f;
            _idleTime = 0f;
            _smoothedMoveAmp = 0f;
            _ampSmoothVel = 0f;
            _smoothedTurn = 0f;
            _airborneBlend = 0f;
            _aliveBlend = 1f;
            _hasLastWorldPos = false;
            _isDashing = false;
            _dashBlend = 0f;
            _isCharging = false;
            _chargeBlend = 0f;
            _isVenomSlowed = false;
            _venomSlowBlend = 0f;
            _airborneVerticalVel = 0f;
            _leapLaunchTimer = 0f;
            _leapLandTimer = 0f;
            _venomPulseTimer = 0f;
            _eatBiteTimer = 0f;
            _hitFlinchTimer = 0f;
            _sweepTimer = 0f;
            _isDyingCollapse = false;
            _deathCollapseElapsed = 0f;
            _headExploreYaw = 0f;
            _headExploreTargetYaw = 0f;
            _headExploreTimer = 2.5f;
            _hasTickedThisFrame = false;
            _smoothedAnimSpeed = 0f;
            _hasPrevRootYaw = false;
            _prevHybridClipCycles = 0f;
            _hasPrevHybridClipCycles = false;
            HybridNormalizedClipTime = 0f;
            if (_hybridAnimator != null)
                _hybridAnimator.speed = 0f;

            LastWorldSpeedXZ = 0f;
            LastMaxAppliedLegDeg = 0f;
            LastMaxAppliedKneeDeg = 0f;
            LastMaxAppliedTailDeg = 0f;
            LastVisualPitchDeg = 0f;
            LastVisualRollDeg = 0f;
            LastVisualScaleY = 1f;
            StepFootfallTriggeredThisFrame = false;
            StepFootfallSide = 0;

            for (int i = 0; i < _frozenFrontBones.Count; i++)
                if (_frozenFrontBones[i].bone != null) _frozenFrontBones[i].bone.localRotation = _frozenFrontBones[i].restLocalRot;
            for (int i = 0; i < _headNeckBones.Count; i++)
            {
                var hb = _headNeckBones[i];
                hb.currentDeg = 0f;
                _headNeckBones[i] = hb;
                if (hb.bone != null) hb.bone.localRotation = hb.restLocalRot;
            }
            for (int i = 0; i < _counterSpineBones.Count; i++)
            {
                var cb = _counterSpineBones[i];
                cb.currentDeg = 0f;
                _counterSpineBones[i] = cb;
                if (cb.bone != null) cb.bone.localRotation = cb.restLocalRot;
            }
            for (int i = 0; i < _antennaBones.Count; i++)
            {
                var ab = _antennaBones[i];
                ab.currentDeg = 0f;
                _antennaBones[i] = ab;
                if (ab.bone != null) ab.bone.localRotation = ab.restLocalRot;
            }
            for (int i = 0; i < _legRoots.Count; i++)
            {
                RootAxisBoneTrack tr = _legRoots[i];
                tr.currentDeg = 0f;
                tr.kneeCurrentDeg = 0f;
                tr.hasPrevCycle = false;
                tr.prevCycle = 0f;
                _legRoots[i] = tr;
                if (tr.bone != null) tr.bone.localRotation = tr.restLocalRot;
                if (tr.kneeBone != null) tr.kneeBone.localRotation = tr.kneeRestLocalRot;
            }
            for (int i = 0; i < _tailSpineBones.Count; i++)
            {
                RootAxisBoneTrack tr = _tailSpineBones[i];
                tr.currentDeg = 0f;
                _tailSpineBones[i] = tr;
                if (tr.bone != null) tr.bone.localRotation = tr.restLocalRot;
            }
            if (_visualRoot != null)
            {
                _visualRoot.localPosition = _visualBindPos;
                _visualRoot.localRotation = _visualBindRot;
                _visualRoot.localScale = _visualBindScale;
            }
        }

        public void EnsureInitialized()
        {
            if (_initialized) return;
            InitializeRig();
        }

        public void InitializeRig()
        {
            _frozenFrontBones.Clear();
            _headNeckBones.Clear();
            _counterSpineBones.Clear();
            _antennaBones.Clear();
            _legRoots.Clear();
            _tailSpineBones.Clear();
            _controllerlessAnimators.Clear();
            _legacyAnimations.Clear();

            DiscoveredBoneCount = 0;
            LegKneeBoneCount = 0;
            LastMaxAppliedLegDeg = 0f;
            LastMaxAppliedKneeDeg = 0f;
            LastMaxAppliedTailDeg = 0f;
            _hasLastWorldPos = false;

            _visualRoot = transform.Find("Visual");
            if (_visualRoot == null && transform.childCount > 0)
                _visualRoot = transform.GetChild(0);

            if (_visualRoot != null)
            {
                _visualBindPos = _visualRoot.localPosition;
                _visualBindRot = _visualRoot.localRotation;
                _visualBindScale = _visualRoot.localScale;
            }

            _hybridAnimator = null;
            _hybridReferenceWalkSpeed = style == LocomotionStyle.Colossus ? 2.15f : (style == LocomotionStyle.Isopod ? 2.6f : 4.2f);
            Animator[] anims = GetComponentsInChildren<Animator>(true);
            for (int i = 0; i < anims.Length; i++)
            {
                if (anims[i] == null) continue;
                if (anims[i].runtimeAnimatorController != null)
                {
                    if (_hybridAnimator == null)
                    {
                        _hybridAnimator = anims[i];
                        _hybridAnimator.enabled = true;
                        _hybridAnimator.applyRootMotion = false;
                        _hybridAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    }
                }
                else
                {
                    _controllerlessAnimators.Add(anims[i]);
                    anims[i].enabled = false;
                }
            }
            Animation[] legAnims = GetComponentsInChildren<Animation>(true);
            for (int i = 0; i < legAnims.Length; i++)
            {
                if (legAnims[i] != null)
                {
                    _legacyAnimations.Add(legAnims[i]);
                    legAnims[i].enabled = false;
                }
            }

            var uniqueBones = new List<Transform>(96);
            var boneSet = new HashSet<Transform>();
            var boneStats = new Dictionary<Transform, BoneWeightStats>(96);
            SkinnedMeshRenderer[] smrs = GetComponentsInChildren<SkinnedMeshRenderer>(true);

            for (int r = 0; r < smrs.Length; r++)
            {
                SkinnedMeshRenderer smr = smrs[r];
                if (smr == null) continue;
                if (style == LocomotionStyle.Arachnid)
                {
                    smr.updateWhenOffscreen = false;
                    Bounds lb = smr.localBounds;
                    lb.Expand(0.75f);
                    smr.localBounds = lb;
                }
                else
                {
                    smr.updateWhenOffscreen = true;
                }
                Transform[] bones = smr.bones;
                if (bones == null || bones.Length == 0) continue;

                for (int b = 0; b < bones.Length; b++)
                {
                    Transform bt = bones[b];
                    if (bt != null && bt != transform && boneSet.Add(bt))
                        uniqueBones.Add(bt);
                }

                AccumulateBoneWeightStats(smr, bones, boneStats);
            }

            DiscoveredBoneCount = uniqueBones.Count;
            if (uniqueBones.Count == 0)
            {
                _initialized = true;
                return;
            }

            // Medir posiciones de huesos en espacio local del root
            float minZ = float.MaxValue, maxZ = float.MinValue;
            float minY = float.MaxValue, maxY = float.MinValue;
            float maxAbsX = 0f;
            var localPositions = new Dictionary<Transform, Vector3>(uniqueBones.Count);
            for (int i = 0; i < uniqueBones.Count; i++)
            {
                Transform b = uniqueBones[i];
                Vector3 lp = transform.InverseTransformPoint(b.position);
                localPositions[b] = lp;
                if (lp.z < minZ) minZ = lp.z;
                if (lp.z > maxZ) maxZ = lp.z;
                if (lp.y < minY) minY = lp.y;
                if (lp.y > maxY) maxY = lp.y;
                float ax = Mathf.Abs(lp.x);
                if (ax > maxAbsX) maxAbsX = ax;

                if (!boneStats.TryGetValue(b, out BoneWeightStats st))
                {
                    st = new BoneWeightStats
                    {
                        vertexCount = 0,
                        centroidLocal = lp,
                        weightedMinY = lp.y,
                        weightedMaxY = lp.y,
                        subtreeMinY = lp.y,
                        subtreeVertCount = 0
                    };
                }
                else
                {
                    st.subtreeMinY = st.vertexCount > 0 ? st.weightedMinY : lp.y;
                    st.subtreeVertCount = st.vertexCount;
                }
                boneStats[b] = st;
            }

            // Propagar subtreeMinY y subtreeVertCount hacia ancestros
            for (int i = 0; i < uniqueBones.Count; i++)
            {
                Transform b = uniqueBones[i];
                BoneWeightStats childSt = boneStats[b];
                Transform p = b.parent;
                while (p != null && p != transform)
                {
                    if (boneStats.TryGetValue(p, out BoneWeightStats pst))
                    {
                        if (childSt.subtreeVertCount > 0 && childSt.subtreeMinY < pst.subtreeMinY)
                            pst.subtreeMinY = childSt.subtreeMinY;
                        pst.subtreeVertCount += childSt.vertexCount;
                        boneStats[p] = pst;
                    }
                    p = p.parent;
                }
            }

            float spanZ = Mathf.Max(0.05f, maxZ - minZ);
            float spanY = Mathf.Max(0.05f, maxY - minY);
            float midZ = (minZ + maxZ) * 0.5f;
            float lateralRatio = (style == LocomotionStyle.Colossus || style == LocomotionStyle.Quadruped) ? 0.24f : 0.24f;
            float lateralThreshold = Mathf.Max(0.03f, maxAbsX * lateralRatio);
            bool hasRealWeights = false;
            foreach (var kv in boneStats)
            {
                if (kv.Value.vertexCount > 0) { hasRealWeights = true; break; }
            }

            // 1. Filtrar candidatos de patas reales combinando posicion, alcance al suelo y masa real de vertices (boneWeights)
            var legCandidateSet = new HashSet<Transform>();
            bool isQuadLike = style == LocomotionStyle.Colossus || style == LocomotionStyle.Quadruped;

            for (int i = 0; i < uniqueBones.Count; i++)
            {
                Transform b = uniqueBones[i];
                if (b.parent == null) continue;
                string n = b.name.ToLowerInvariant();
                Vector3 lp = localPositions[b];
                BoneWeightStats st = boneStats[b];

                if (IsRootOrSpineOrFrontName(n) || n.Contains("tail"))
                    continue;

                // Usar centroide ponderado si tiene vertices reales para corregir nombres L/R invertidos
                Vector3 effPos = (hasRealWeights && st.vertexCount >= 12) ? st.centroidLocal : lp;
                float boneOrCentX = Mathf.Max(Mathf.Abs(lp.x), Mathf.Abs(effPos.x));
                if (boneOrCentX < lateralThreshold)
                    continue;

                if (hasRealWeights && st.subtreeVertCount < 16)
                    continue;

                if (isQuadLike)
                {
                    if (st.subtreeMinY > minY + spanY * 0.35f)
                        continue;
                    if (lp.y > minY + spanY * 0.78f)
                        continue;
                }
                else if (style == LocomotionStyle.Arachnid)
                {
                    if (n.Contains("antenna") || n.Contains("fang") || n.Contains("mandible") || n.Contains("palp") || n.Contains("chelicera") || n.Contains("eye"))
                        continue;
                    if (st.subtreeMinY > minY + spanY * 0.42f)
                        continue;
                }
                else
                {
                    // Excluir antenas delanteras y cercos traseros estrechos
                    if (lp.z > maxZ - 0.12f * spanZ && Mathf.Abs(lp.x) < maxAbsX * 0.58f)
                        continue;
                    if (style == LocomotionStyle.Centipede)
                    {
                        if (lp.z < minZ + 0.08f * spanZ && Mathf.Abs(lp.x) < maxAbsX * 0.55f)
                            continue;
                        if (st.subtreeMinY > minY + spanY * 0.32f)
                            continue;
                    }
                    else if (st.subtreeMinY > minY + spanY * 0.36f)
                    {
                        continue;
                    }
                }

                legCandidateSet.Add(b);
            }

            // En cuadrupedos, si un candidato interior/alto (ej. clavicula/escapula) tiene un unico hijo mas bajo/lateral que tambien baja al suelo, saltar al hueso cadera/hombro real
            if (isQuadLike && legCandidateSet.Count > 4)
            {
                var skipCollars = new List<Transform>(6);
                foreach (Transform b in legCandidateSet)
                {
                    Vector3 lp = localPositions[b];
                    if (lp.y <= minY + spanY * 0.52f) continue;

                    int validChildren = 0;
                    for (int c = 0; c < b.childCount; c++)
                    {
                        Transform ch = b.GetChild(c);
                        if (legCandidateSet.Contains(ch) && ch.childCount > 0)
                            validChildren++;
                    }
                    if (validChildren == 1)
                        skipCollars.Add(b);
                }
                for (int i = 0; i < skipCollars.Count; i++)
                    legCandidateSet.Remove(skipCollars[i]);
            }

            // 2. Poda estricta de ancestros + seleccion por cuadrante/lado usando boneWeights reales
            var leftCandidates = new List<LegCandidateInfo>(16);
            var rightCandidates = new List<LegCandidateInfo>(16);

            foreach (Transform b in legCandidateSet)
            {
                bool hasCandidateAncestor = false;
                Transform p = b.parent;
                while (p != null && p != transform)
                {
                    if (legCandidateSet.Contains(p))
                    {
                        hasCandidateAncestor = true;
                        break;
                    }
                    p = p.parent;
                }
                if (hasCandidateAncestor) continue;

                Vector3 lp = localPositions[b];
                BoneWeightStats st = boneStats[b];
                Vector3 cent = (hasRealWeights && st.vertexCount >= 12) ? st.centroidLocal : lp;
                float sideX = Mathf.Abs(cent.x) > 0.005f ? cent.x : lp.x;
                float reachBonus = Mathf.Clamp01(1f - (st.subtreeMinY - minY) / spanY);
                float massBonus = hasRealWeights ? Mathf.Clamp01(st.subtreeVertCount / 650f) : 0.5f;
                float latBonus = Mathf.Clamp01(Mathf.Abs(sideX) / Mathf.Max(0.03f, maxAbsX));

                var info = new LegCandidateInfo
                {
                    bone = b,
                    localPos = lp,
                    centroidLocal = cent,
                    weightedMinY = st.subtreeMinY,
                    score = reachBonus * 2.4f + massBonus * 1.4f + latBonus * 1.1f + (b.childCount > 0 ? 0.5f : 0f)
                };
                if (sideX < 0f) leftCandidates.Add(info);
                else rightCandidates.Add(info);
            }

            var chosenLeft = SelectSideLegs(leftCandidates, style, midZ);
            var chosenRight = SelectSideLegs(rightCandidates, style, midZ);

            var rootLegSet = new HashSet<Transform>();
            float minLegZ = maxZ;

            for (int i = 0; i < chosenLeft.Count; i++)
            {
                LegCandidateInfo info = chosenLeft[i];
                if (info.localPos.z < minLegZ) minLegZ = info.localPos.z;
                rootLegSet.Add(info.bone);
                RootAxisBoneTrack tr = CreateLegTrackWithKnee(info.bone, -1f, info.localPos.z, i, boneSet, localPositions, boneStats, hasRealWeights);
                if (tr.kneeBone != null) LegKneeBoneCount++;
                _legRoots.Add(tr);
            }
            for (int i = 0; i < chosenRight.Count; i++)
            {
                LegCandidateInfo info = chosenRight[i];
                if (info.localPos.z < minLegZ) minLegZ = info.localPos.z;
                rootLegSet.Add(info.bone);
                RootAxisBoneTrack tr = CreateLegTrackWithKnee(info.bone, 1f, info.localPos.z, i, boneSet, localPositions, boneStats, hasRealWeights);
                if (tr.kneeBone != null) LegKneeBoneCount++;
                _legRoots.Add(tr);
            }

            // 3. Clasificar huesos centrales: cabeza/cuello, antenas, contrarrotacion de hombros, cola/espalda vs torso congelado
            for (int i = 0; i < uniqueBones.Count; i++)
            {
                Transform b = uniqueBones[i];
                if (b.parent == null || rootLegSet.Contains(b))
                    continue;

                bool underLeg = false;
                Transform p = b.parent;
                while (p != null && p != transform)
                {
                    if (rootLegSet.Contains(p)) { underLeg = true; break; }
                    p = p.parent;
                }
                if (underLeg) continue;

                string n = b.name.ToLowerInvariant();
                Vector3 lp = localPositions[b];
                if (IsRootContainerName(n))
                    continue;

                bool isHeadName = n.Contains("head") || n.Contains("neck");
                bool isAntenna = n.Contains("antenna") || n.Contains("feeler") ||
                    ((style == LocomotionStyle.Isopod || style == LocomotionStyle.Centipede) && lp.z > maxZ - 0.14f * spanZ && Mathf.Abs(lp.x) > maxAbsX * 0.15f);

                if (isAntenna)
                {
                    _antennaBones.Add(CreateRootAxisTrack(b, lp.x < 0f ? -1f : 1f, lp.z));
                    continue;
                }

                if (isHeadName)
                {
                    _headNeckBones.Add(CreateRootAxisTrack(b, 0f, lp.z));
                    continue;
                }

                bool explicitFront = IsFrontHeadChestName(n);
                bool isTailName = n.Contains("tail");
                bool isMidline = Mathf.Abs(lp.x) < lateralThreshold;

                if (explicitFront)
                {
                    _frozenFrontBones.Add(new FrozenBoneTrack { bone = b, restLocalRot = b.localRotation });
                    continue;
                }

                if (style == LocomotionStyle.Quadruped)
                {
                    bool behindHindLegs = isMidline && lp.z < Mathf.Min(midZ - 0.08f * spanZ, minLegZ - 0.02f * spanZ);
                    if (isTailName || behindHindLegs)
                        _tailSpineBones.Add(CreateRootAxisTrack(b, 0f, lp.z));
                    else if (isMidline && lp.z >= midZ - 0.06f * spanZ && lp.z <= midZ + 0.25f * spanZ)
                        _counterSpineBones.Add(CreateRootAxisTrack(b, 0f, lp.z));
                    else if (isMidline)
                        _frozenFrontBones.Add(new FrozenBoneTrack { bone = b, restLocalRot = b.localRotation });
                }
                else if (style == LocomotionStyle.Centipede)
                {
                    if (isMidline && lp.z < midZ + 0.08f * spanZ)
                        _tailSpineBones.Add(CreateRootAxisTrack(b, 0f, lp.z));
                    else if (isMidline)
                        _frozenFrontBones.Add(new FrozenBoneTrack { bone = b, restLocalRot = b.localRotation });
                }
                else
                {
                    // Colossus, Isopod & Arachnid: todos los huesos centrales/escapulares descartados quedan estables en reposo
                    if (isMidline || style == LocomotionStyle.Colossus || style == LocomotionStyle.Arachnid)
                        _frozenFrontBones.Add(new FrozenBoneTrack { bone = b, restLocalRot = b.localRotation });
                }
            }

            _tailSpineBones.Sort((a, b) => b.zOrder.CompareTo(a.zOrder));
            _initialized = true;
        }

        private void AccumulateBoneWeightStats(SkinnedMeshRenderer smr, Transform[] bones, Dictionary<Transform, BoneWeightStats> boneStats)
        {
            Mesh mesh = smr.sharedMesh;
            if (mesh == null) return;

            NativeArray<BoneWeight1> allWeights = mesh.GetAllBoneWeights();
            NativeArray<byte> bonesPerVertex = mesh.GetBonesPerVertex();
            if (!allWeights.IsCreated || !bonesPerVertex.IsCreated || allWeights.Length == 0 || bonesPerVertex.Length == 0)
                return;

            Mesh baked = new Mesh();
            smr.BakeMesh(baked, true);
            Vector3[] verts = baked.vertices;
            if (verts == null || verts.Length == 0)
            {
                DestroyImmediate(baked);
                return;
            }

            Matrix4x4 smrToRoot = transform.worldToLocalMatrix * Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
            var sumPos = new Vector3[bones.Length];
            var sumW = new float[bones.Length];
            var counts = new int[bones.Length];
            var wMinY = new float[bones.Length];
            var wMaxY = new float[bones.Length];
            for (int b = 0; b < bones.Length; b++)
            {
                wMinY[b] = float.MaxValue;
                wMaxY[b] = float.MinValue;
            }

            int wOff = 0;
            int vLimit = Mathf.Min(verts.Length, bonesPerVertex.Length);
            for (int v = 0; v < vLimit; v++)
            {
                byte nb = bonesPerVertex[v];
                Vector3 lp = smrToRoot.MultiplyPoint3x4(verts[v]);
                for (int k = 0; k < nb && (wOff + k) < allWeights.Length; k++)
                {
                    BoneWeight1 bw = allWeights[wOff + k];
                    if (bw.boneIndex >= 0 && bw.boneIndex < bones.Length && bw.weight >= 0.25f)
                    {
                        int bi = bw.boneIndex;
                        counts[bi]++;
                        sumPos[bi] += lp * bw.weight;
                        sumW[bi] += bw.weight;
                        if (lp.y < wMinY[bi]) wMinY[bi] = lp.y;
                        if (lp.y > wMaxY[bi]) wMaxY[bi] = lp.y;
                    }
                }
                wOff += nb;
            }
            DestroyImmediate(baked);

            for (int b = 0; b < bones.Length; b++)
            {
                Transform bt = bones[b];
                if (bt == null || counts[b] == 0) continue;
                Vector3 centroid = sumW[b] > 0.0001f ? sumPos[b] / sumW[b] : transform.InverseTransformPoint(bt.position);
                boneStats[bt] = new BoneWeightStats
                {
                    vertexCount = counts[b],
                    centroidLocal = centroid,
                    weightedMinY = wMinY[b],
                    weightedMaxY = wMaxY[b],
                    subtreeMinY = wMinY[b],
                    subtreeVertCount = counts[b]
                };
            }
        }

        private static List<LegCandidateInfo> SelectSideLegs(List<LegCandidateInfo> candidates, LocomotionStyle locomotionStyle, float midZ)
        {
            var result = new List<LegCandidateInfo>(candidates.Count);
            if (candidates.Count == 0) return result;

            if (locomotionStyle == LocomotionStyle.Colossus || locomotionStyle == LocomotionStyle.Quadruped)
            {
                if (candidates.Count <= 2)
                {
                    result.AddRange(candidates);
                }
                else
                {
                    candidates.Sort((a, b) => a.localPos.z.CompareTo(b.localPos.z));
                    float minZ = candidates[0].localPos.z;
                    float maxZ = candidates[candidates.Count - 1].localPos.z;
                    float spanZ = Mathf.Max(0.05f, maxZ - minZ);

                    int bestRearIdx = 0;
                    float bestRearScore = float.MinValue;
                    for (int i = 0; i < candidates.Count; i++)
                    {
                        float rearZ01 = 1f - (candidates[i].localPos.z - minZ) / spanZ;
                        float s = rearZ01 * 2.5f + candidates[i].score;
                        if (s > bestRearScore) { bestRearScore = s; bestRearIdx = i; }
                    }

                    int bestFrontIdx = candidates.Count - 1;
                    float bestFrontScore = float.MinValue;
                    for (int i = 0; i < candidates.Count; i++)
                    {
                        if (i == bestRearIdx) continue;
                        float frontZ01 = (candidates[i].localPos.z - minZ) / spanZ;
                        float s = frontZ01 * 2.5f + candidates[i].score;
                        if (s > bestFrontScore) { bestFrontScore = s; bestFrontIdx = i; }
                    }

                    result.Add(candidates[bestFrontIdx]);
                    if (bestRearIdx != bestFrontIdx)
                        result.Add(candidates[bestRearIdx]);
                }
            }
            else if ((locomotionStyle == LocomotionStyle.Isopod || locomotionStyle == LocomotionStyle.Arachnid) && candidates.Count > 4)
            {
                candidates.Sort((a, b) => b.score.CompareTo(a.score));
                for (int i = 0; i < 4; i++)
                    result.Add(candidates[i]);
            }
            else
            {
                result.AddRange(candidates);
            }

            result.Sort((a, b) => b.localPos.z.CompareTo(a.localPos.z));
            return result;
        }

        public void TickLocomotion(
            float dt,
            float normalizedSpeed,
            float turnBias,
            bool isAirborne,
            bool isCharging = false,
            float decay01 = 0f,
            float worldSpeedXZ = -1f)
        {
            EnsureInitialized();
            _pendingDt = Mathf.Clamp(dt, 0f, 0.05f);
            _pendingNormalizedSpeed = normalizedSpeed;
            _pendingTurnBias = turnBias;
            _pendingIsAirborne = isAirborne;
            _pendingIsCharging = isCharging;
            _pendingDecay01 = decay01;
            _pendingWorldSpeedXZ = worldSpeedXZ;
            _hasTickedThisFrame = true;

            AdvancePhaseAndStates(_pendingDt, normalizedSpeed, turnBias, isAirborne, isCharging, decay01, worldSpeedXZ);
        }

        /// <summary>Aplica de inmediato la pose actual (util en pruebas unitarias sin esperar a LateUpdate).</summary>
        public void ApplyPoseNow(float dt = 0.02f)
        {
            EnsureInitialized();
            ApplyCurrentPose(Mathf.Clamp(dt, 0f, 0.05f));
        }

        private void LateUpdate()
        {
            if (!_initialized) return;
            if (Time.timeScale <= 0f)
            {
                if (_hybridAnimator != null && _hybridAnimator.speed != 0f)
                    _hybridAnimator.speed = 0f;
                return;
            }
            SuppressControllerlessAnimators();

            if (_hasTickedThisFrame)
            {
                _hasTickedThisFrame = false;
                ApplyCurrentPose(_pendingDt);
            }
            else if (Application.isPlaying)
            {
                float dt = Mathf.Clamp(Time.deltaTime, 0f, 0.05f);
                AdvancePhaseAndStates(dt, _pendingNormalizedSpeed, _pendingTurnBias, _pendingIsAirborne, _pendingIsCharging, _pendingDecay01, _pendingWorldSpeedXZ);
                ApplyCurrentPose(dt);
            }
        }

        private void SuppressControllerlessAnimators()
        {
            for (int i = 0; i < _controllerlessAnimators.Count; i++)
            {
                if (_controllerlessAnimators[i] != null && _controllerlessAnimators[i].enabled && _controllerlessAnimators[i].runtimeAnimatorController == null)
                    _controllerlessAnimators[i].enabled = false;
            }
            for (int i = 0; i < _legacyAnimations.Count; i++)
            {
                if (_legacyAnimations[i] != null && _legacyAnimations[i].enabled)
                    _legacyAnimations[i].enabled = false;
            }
        }

        private void AdvancePhaseAndStates(
            float clampedDt,
            float normalizedSpeed,
            float turnBias,
            bool isAirborne,
            bool isCharging,
            float decay01,
            float worldSpeedXZ)
        {
            float targetAlive = 1f - Mathf.Clamp01(decay01);

            Vector3 curWorldPos = transform.position;
            float effectiveSpeedXZ;
            if (worldSpeedXZ >= 0f)
            {
                effectiveSpeedXZ = worldSpeedXZ;
            }
            else if (_hasLastWorldPos && clampedDt > 0.0001f)
            {
                Vector3 fwdXZ = transform.forward;
                fwdXZ.y = 0f;
                if (fwdXZ.sqrMagnitude > 0.0001f) fwdXZ.Normalize();

                Vector3 delta = curWorldPos - _lastWorldPos;
                delta.y = 0f;
                float movedDist = delta.magnitude;
                if (movedDist > strideLength * 4f)
                    movedDist = 0f;

                float fwdMoved = fwdXZ.sqrMagnitude > 0.0001f ? Mathf.Max(0f, Vector3.Dot(delta, fwdXZ)) : movedDist;
                if (fwdMoved > 0.0002f)
                    effectiveSpeedXZ = fwdMoved / clampedDt;
                else if (normalizedSpeed > 0.001f)
                    effectiveSpeedXZ = Mathf.Clamp01(normalizedSpeed) * referenceSpeed;
                else
                    effectiveSpeedXZ = 0f;
            }
            else
            {
                effectiveSpeedXZ = normalizedSpeed > 0.001f ? Mathf.Clamp01(normalizedSpeed) * referenceSpeed : 0f;
            }

            _lastWorldPos = curWorldPos;
            _hasLastWorldPos = true;
            LastWorldSpeedXZ = effectiveSpeedXZ;

            _idleTime += clampedDt;
            _smoothedTurn = Mathf.Lerp(_smoothedTurn, Mathf.Clamp(turnBias, -1f, 1f), 1f - Mathf.Exp(-8f * clampedDt));
            _airborneBlend = Mathf.Lerp(_airborneBlend, isAirborne ? 1f : 0f, 1f - Mathf.Exp(-14f * clampedDt));
            _aliveBlend = Mathf.MoveTowards(_aliveBlend, targetAlive, clampedDt * 3.0f);

            // Actualizar blends de estado
            _dashBlend = Mathf.MoveTowards(_dashBlend, _isDashing ? 1f : 0f, clampedDt * 8.5f);
            _chargeBlend = Mathf.MoveTowards(_chargeBlend, (_isCharging || isCharging) ? 1f : 0f, clampedDt * 6.5f);
            _venomSlowBlend = Mathf.MoveTowards(_venomSlowBlend, _isVenomSlowed ? 1f : 0f, clampedDt * 5.0f);

            if (_leapLaunchTimer > 0f) _leapLaunchTimer = Mathf.Max(0f, _leapLaunchTimer - clampedDt);
            if (_leapLandTimer > 0f) _leapLandTimer = Mathf.Max(0f, _leapLandTimer - clampedDt);
            if (_venomPulseTimer > 0f) _venomPulseTimer = Mathf.Max(0f, _venomPulseTimer - clampedDt);
            if (_eatBiteTimer > 0f) _eatBiteTimer = Mathf.Max(0f, _eatBiteTimer - clampedDt);
            if (_hitFlinchTimer > 0f) _hitFlinchTimer = Mathf.Max(0f, _hitFlinchTimer - clampedDt);
            if (_sweepTimer > 0f) _sweepTimer = Mathf.Max(0f, _sweepTimer - clampedDt);

            if (_isDyingCollapse)
                _deathCollapseElapsed = Mathf.Min(_deathCollapseDuration, _deathCollapseElapsed + clampedDt);

            // Giros exploratorios suaves de cabeza en Idle
            if (effectiveSpeedXZ < 0.08f && !_isDyingCollapse && !isAirborne)
            {
                _headExploreTimer -= clampedDt;
                if (_headExploreTimer <= 0f)
                {
                    _headExploreTimer = UnityEngine.Random.Range(2.8f, 4.8f);
                    _headExploreTargetYaw = _headExploreTargetYaw > 1f ? -6.0f : (_headExploreTargetYaw < -1f ? 0f : (UnityEngine.Random.value >= 0.5f ? 6.0f : -6.0f));
                }
            }
            else
            {
                _headExploreTargetYaw = 0f;
            }
            _headExploreYaw = Mathf.MoveTowards(_headExploreYaw, _headExploreTargetYaw, clampedDt * 18f);

            // Avance de fase guiado 1:1 por distancia frontal real
            float speedGate = style == LocomotionStyle.Centipede ? 0.05f : 0.08f;
            bool isMovingOnGround = !isAirborne && !_isDyingCollapse && effectiveSpeedXZ >= speedGate && _aliveBlend > 0.02f;
            StepFootfallTriggeredThisFrame = false;
            StepFootfallSide = 0;

            if (isMovingOnGround && clampedDt > 0f)
            {
                float dashCadenceMult = 1f + _dashBlend * 0.28f;
                float chargeBrake = isCharging ? 0.15f : 1f;
                float deltaDistXZ = effectiveSpeedXZ * clampedDt * dashCadenceMult * chargeBrake;
                float prevPhase = _gaitPhase;
                _gaitPhase += (deltaDistXZ / Mathf.Max(0.25f, strideLength)) * (Mathf.PI * 2f);

                int prevHalf = Mathf.FloorToInt(prevPhase / Mathf.PI);
                int curHalf = Mathf.FloorToInt(_gaitPhase / Mathf.PI);
                if (curHalf > prevHalf)
                {
                    StepFootfallTriggeredThisFrame = true;
                    StepFootfallSide = (curHalf % 2 == 0) ? 1 : -1;
                }
            }

            float targetMoveAmp = effectiveSpeedXZ < speedGate
                ? 0f
                : Mathf.Lerp(0.42f, 1.0f, Mathf.Clamp01(effectiveSpeedXZ / Mathf.Max(0.25f, referenceSpeed)));
            if (_isDashing) targetMoveAmp = Mathf.Max(targetMoveAmp, 1.0f);
            if (isCharging) targetMoveAmp *= 0.22f;
            if (_isDyingCollapse) targetMoveAmp = 0f;

            if (clampedDt > 0f)
                _smoothedMoveAmp = Mathf.SmoothDamp(_smoothedMoveAmp, targetMoveAmp, ref _ampSmoothVel, 0.11f, 9f, clampedDt);

            // Modo Hibrido: sincronizar Animator.speed con velocidad real + cadencia de giro en el sitio + OnFootPlant del clip Walk
            float curYaw = transform.eulerAngles.y;
            float turnDegPerSec = (_hasPrevRootYaw && clampedDt > 0.0001f)
                ? Mathf.Abs(Mathf.DeltaAngle(_prevRootYaw, curYaw)) / clampedDt
                : 0f;
            if (turnDegPerSec > 540f) turnDegPerSec = 0f;
            _prevRootYaw = curYaw;
            _hasPrevRootYaw = true;

            if (IsHybridAnimatorActive)
            {
                float moveRatio = effectiveSpeedXZ / Mathf.Max(0.5f, _hybridReferenceWalkSpeed);
                float turnCadence = 0f;
                if (style == LocomotionStyle.Colossus && turnDegPerSec > 6f)
                {
                    turnCadence = Mathf.Clamp01(turnDegPerSec / 45f) * 0.90f;
                    if (turnDegPerSec > 16f)
                        turnCadence = Mathf.Max(turnCadence, 0.85f);
                }

                float targetAnimSpeed;
                if (_isDyingCollapse || _aliveBlend <= 0.02f)
                {
                    targetAnimSpeed = 0f;
                }
                else if (isAirborne)
                {
                    targetAnimSpeed = 0.14f;
                }
                else if (isCharging)
                {
                    targetAnimSpeed = 0.06f;
                }
                else
                {
                    if (style == LocomotionStyle.Colossus)
                    {
                        if (effectiveSpeedXZ >= speedGate)
                        {
                            float walkNorm = Mathf.Clamp01(moveRatio);
                            float baseWalk = Mathf.Lerp(0.85f, 1.15f, walkNorm);
                            float overRun = moveRatio > 1.15f ? Mathf.Clamp((moveRatio - 1.15f) * 0.45f, 0f, 0.42f) : 0f;
                            targetAnimSpeed = Mathf.Max(baseWalk + overRun, turnCadence);
                        }
                        else
                        {
                            targetAnimSpeed = turnCadence;
                        }
                    }
                    else
                    {
                        targetAnimSpeed = Mathf.Max(effectiveSpeedXZ >= speedGate ? moveRatio : 0f, turnCadence);
                    }
                    if (_isDashing)
                        targetAnimSpeed = Mathf.Max(targetAnimSpeed, 1.85f);
                    targetAnimSpeed = Mathf.Clamp(targetAnimSpeed, 0f, 2.4f);
                }

                _smoothedAnimSpeed = clampedDt > 0f
                    ? Mathf.Lerp(_smoothedAnimSpeed, targetAnimSpeed, 1f - Mathf.Exp(-7.5f * clampedDt))
                    : targetAnimSpeed;
                _hybridAnimator.speed = _smoothedAnimSpeed;

                AnimatorStateInfo st = _hybridAnimator.GetCurrentAnimatorStateInfo(0);
                HybridNormalizedClipTime = st.normalizedTime;
                int stepsPerLoop = 4;
                float cycleSteps = st.normalizedTime * stepsPerLoop;
                if (_hasPrevHybridClipCycles && _smoothedAnimSpeed > 0.10f && !isAirborne && !_isDyingCollapse && _aliveBlend > 0.1f)
                {
                    int prevStep = Mathf.FloorToInt(_prevHybridClipCycles);
                    int curStep = Mathf.FloorToInt(cycleSteps);
                    if (curStep > prevStep)
                    {
                        StepFootfallTriggeredThisFrame = true;
                        StepFootfallSide = (curStep % 2 == 0) ? 1 : -1;
                        int legIdx = _legRoots.Count > 0 ? Mathf.Abs(curStep) % _legRoots.Count : 0;
                        Vector3 footPos = transform.position;
                        if (_legRoots.Count > 0)
                        {
                            RootAxisBoneTrack tr = _legRoots[legIdx];
                            Transform tip = tr.footTipBone != null ? tr.footTipBone : (tr.kneeBone != null ? tr.kneeBone : tr.bone);
                            if (tip != null) footPos = tip.position;
                        }
                        TotalFootPlantsDebug++;
                        OnFootPlant?.Invoke(footPos, legIdx);
                    }
                }
                _prevHybridClipCycles = cycleSteps;
                _hasPrevHybridClipCycles = true;
            }

            ApplyCurrentPose(clampedDt);
        }

        private void ApplyCurrentPose(float clampedDt)
        {
            float groundStride = _smoothedMoveAmp * (1f - _airborneBlend * 0.94f) * _aliveBlend;
            float breathWave = Mathf.Sin(_idleTime * (style == LocomotionStyle.Colossus ? 1.35f : 2.0f));
            float idleFrac = 1f - Mathf.Clamp01(_smoothedMoveAmp * 1.8f);
            if (_isDyingCollapse) idleFrac = 0f;

            // Calcular capas de pitch, roll, yaw y squash/stretch de acciones
            float actionPitch = 0f;
            float actionRoll = 0f;
            float actionYaw = 0f;
            float actionScaleXZ = 1f;
            float actionScaleY = 1f;
            float actionScaleZ = 1f;

            // Dash [Shift]
            if (_dashBlend > 0.001f)
            {
                actionPitch += 7.0f * _dashBlend;
                actionScaleZ = Mathf.Lerp(actionScaleZ, 1.08f, _dashBlend);
                actionScaleY = Mathf.Lerp(actionScaleY, 0.94f, _dashBlend);
            }

            // Salto Anfibio [E] (Despegue + Vuelo + Aterrizaje)
            if (_leapLaunchTimer > 0f)
            {
                float lu = Mathf.Sin((1f - _leapLaunchTimer / 0.10f) * Mathf.PI);
                actionPitch += -16.0f * lu;
                actionScaleY *= 1f - 0.14f * lu;
                actionScaleXZ *= 1f + 0.09f * lu;
            }
            if (_airborneBlend > 0.01f)
            {
                float airPitch = Mathf.Clamp(-_airborneVerticalVel * 1.35f, -18.0f, 14.0f);
                actionPitch += airPitch * _airborneBlend;
            }
            if (_leapLandTimer > 0f)
            {
                float landU = Mathf.Sin((1f - _leapLandTimer / 0.18f) * Mathf.PI);
                actionScaleY *= 1f - 0.18f * landU;
                actionScaleXZ *= 1f + 0.12f * landU;
                actionPitch += 4.5f * landU;
            }

            // Nube Venenosa [Espacio]
            if (_venomPulseTimer > 0f)
            {
                float vu = 1f - (_venomPulseTimer / 0.28f);
                float dorsalExpand = vu < 0.32f ? -Mathf.Sin((vu / 0.32f) * Mathf.PI) * 0.10f : Mathf.Sin(((vu - 0.32f) / 0.68f) * Mathf.PI) * 0.14f;
                actionScaleY *= 1f + dorsalExpand;
                actionScaleXZ *= 1f + dorsalExpand * 0.6f;
                actionPitch += vu < 0.32f ? 5f : -8f * Mathf.Sin(((vu - 0.32f) / 0.68f) * Mathf.PI);
            }

            // Comer / Recolectar
            float bitePitch = 0f;
            if (_eatBiteTimer > 0f)
            {
                float bu = Mathf.Sin((1f - _eatBiteTimer / 0.18f) * Mathf.PI);
                bitePitch = 14.0f * bu;
                actionPitch += 3.0f * bu;
            }

            // Embestida Colosal + Veneno lento + Hit Flinch + Golpe de Leviatan
            if (_chargeBlend > 0.001f && style == LocomotionStyle.Colossus)
                actionPitch += 9.0f * _chargeBlend;
            if (_venomSlowBlend > 0.001f)
                actionPitch += 4.0f * _venomSlowBlend;
            if (_hitFlinchTimer > 0f)
            {
                float fu = Mathf.Sin((1f - _hitFlinchTimer / 0.15f) * Mathf.PI);
                actionPitch += -6.5f * fu;
                actionRoll += 5.5f * fu;
            }
            if (_sweepTimer > 0f)
            {
                float su = 1f - (_sweepTimer / _sweepDuration);
                // Anticipacion hacia un lado (0..0.32) -> barrido potente (0.32..0.68) -> recuperacion
                float sweepAngle = su < 0.32f
                    ? Mathf.Lerp(0f, -14f * _sweepSideSign, su / 0.32f)
                    : (su < 0.68f ? Mathf.Lerp(-14f * _sweepSideSign, 22f * _sweepSideSign, (su - 0.32f) / 0.36f) : Mathf.Lerp(22f * _sweepSideSign, 0f, (su - 0.68f) / 0.32f));
                actionYaw += sweepAngle;
                actionRoll += sweepAngle * 0.16f;
            }

            // Secuencia dramatica de muerte (0.85s)
            float collapseFrac = 0f;
            if (_isDyingCollapse)
            {
                float u = Mathf.Clamp01(_deathCollapseElapsed / _deathCollapseDuration);
                collapseFrac = u * u * (3f - 2f * u);
                actionRoll = Mathf.Lerp(actionRoll, 82f * _deathCollapseSide, collapseFrac);
                actionPitch = Mathf.Lerp(actionPitch, 6f, collapseFrac);
            }

            bool hybridActive = IsHybridAnimatorActive;

            // 1. Mantener huesos de torso/pecho congelados (solo modo procedural puro; modo hibrido respeta el Animator)
            if (!hybridActive)
            {
                for (int i = 0; i < _frozenFrontBones.Count; i++)
                {
                    FrozenBoneTrack fb = _frozenFrontBones[i];
                    if (fb.bone != null) fb.bone.localRotation = fb.restLocalRot;
                }

                // 2. Cabeza/cuello: estable en marcha (<= 2 deg), giros exploratorios en Idle (+-6 deg), y respuesta a Comer/Veneno/Golpe
                for (int i = 0; i < _headNeckBones.Count; i++)
                {
                    RootAxisBoneTrack hb = _headNeckBones[i];
                    if (hb.bone == null) continue;
                    float headWeight = 1f / Mathf.Max(1, _headNeckBones.Count);
                    float yaw = (_headExploreYaw * idleFrac + actionYaw * 0.45f) * headWeight;
                    float pitch = (bitePitch + (_venomPulseTimer > 0f ? -10f * Mathf.Sin((1f - _venomPulseTimer / 0.28f) * Mathf.PI) : 0f)) * headWeight;
                    Quaternion qYaw = Quaternion.AngleAxis(yaw, hb.parentLocalUpAxis);
                    Quaternion qPitch = Quaternion.AngleAxis(pitch, hb.parentLocalRightAxis);
                    hb.bone.localRotation = qYaw * qPitch * hb.restLocalRot;
                }

                // 3. Antenas del Isopodo (vibracion sutil solo al correr)
                for (int i = 0; i < _antennaBones.Count; i++)
                {
                    RootAxisBoneTrack ab = _antennaBones[i];
                    if (ab.bone == null) continue;
                    float run01 = Mathf.Clamp01((_smoothedMoveAmp - 0.45f) / 0.55f);
                    float vib = Mathf.Sin(_idleTime * 18f + i * 1.4f) * 5.0f * run01 * (1f - collapseFrac);
                    ab.bone.localRotation = Quaternion.AngleAxis(vib, ab.parentLocalRightAxis) * ab.restLocalRot;
                }
            }

            // 4. Visual root: respiracion en idle, balanceo de peso + cabeceo de marcha + capas de estado aditivas
            if (_visualRoot != null)
            {
                float breathScale = 1f + breathWave * breathAmplitude * idleFrac * _aliveBlend;
                float gaitPitch = hybridActive ? 0f : Mathf.Cos(_gaitPhase * 2f) * walkPitchDeg * groundStride;
                float idlePitch = breathWave * 0.8f * idleFrac * _aliveBlend;
                float stepRoll = hybridActive ? 0f : Mathf.Sin(_gaitPhase) * rootSwayDeg * groundStride;
                float stepBobY = (!hybridActive && _legRoots.Count > 0)
                    ? Mathf.Abs(Mathf.Sin(_gaitPhase)) * stepBobAmplitude * groundStride * (1f - collapseFrac)
                    : 0f;
                float deathDropY = -collapseFrac * (style == LocomotionStyle.Colossus ? 0.06f : 0.04f);

                float totalPitch = gaitPitch + idlePitch + actionPitch;
                float totalRoll = stepRoll + actionRoll;
                if (style == LocomotionStyle.Colossus && !_isDyingCollapse)
                {
                    totalRoll = Mathf.Clamp(totalRoll, -5.5f, 5.5f);
                }

                LastVisualPitchDeg = totalPitch;
                LastVisualRollDeg = totalRoll;
                LastVisualScaleY = actionScaleY * (1f + breathWave * breathAmplitude * 1.05f * idleFrac * _aliveBlend);

                _visualRoot.localScale = new Vector3(
                    _visualBindScale.x * breathScale * actionScaleXZ,
                    _visualBindScale.y * LastVisualScaleY,
                    _visualBindScale.z * breathScale * actionScaleZ);
                _visualRoot.localRotation = _visualBindRot * Quaternion.Euler(totalPitch, actionYaw * 0.65f, totalRoll);
                _visualRoot.localPosition = _visualBindPos + new Vector3(0f, stepBobY + deathDropY, 0f);
            }

            if (hybridActive)
                return;

            // 5. Extremidades de 2 niveles: cadera/hombro + rodilla en mid-swing (cos) para elevacion real sin recortar alcance frontal!
            float maxLegApplied = 0f;
            float maxKneeApplied = 0f;
            float maxLegStep = Mathf.Max(1.2f, clampedDt * 420f);
            float maxKneeStep = Mathf.Max(1.2f, clampedDt * 380f);

            for (int i = 0; i < _legRoots.Count; i++)
            {
                RootAxisBoneTrack tr = _legRoots[i];
                if (tr.bone == null) continue;

                float pairPhase;
                if (style == LocomotionStyle.Centipede)
                    pairPhase = tr.pairIndex * 0.78f;
                else if (style == LocomotionStyle.Isopod)
                    pairPhase = tr.pairIndex * 0.92f;
                else if (style == LocomotionStyle.Arachnid)
                    pairPhase = (tr.pairIndex % 2) * Mathf.PI;
                else
                    pairPhase = tr.pairIndex * Mathf.PI;

                float sidePhase = tr.sideSign >= 0f ? 0f : Mathf.PI;
                float cycle = _gaitPhase + pairPhase + sidePhase;

                // Detectar evento OnFootPlant al cruzar el punto de apoyo frontal (heel strike: cycle cruza PI/2 + 2PI*k)
                if (tr.hasPrevCycle && !_pendingIsAirborne && !_isDyingCollapse && LastWorldSpeedXZ >= 0.12f && _aliveBlend > 0.1f)
                {
                    float prevMod = Mathf.Floor((tr.prevCycle - Mathf.PI * 0.5f) / (Mathf.PI * 2f));
                    float curMod = Mathf.Floor((cycle - Mathf.PI * 0.5f) / (Mathf.PI * 2f));
                    if (curMod > prevMod)
                    {
                        Transform tip = tr.footTipBone != null ? tr.footTipBone : (tr.kneeBone != null ? tr.kneeBone : tr.bone);
                        TotalFootPlantsDebug++;
                        OnFootPlant?.Invoke(tip.position, i);
                    }
                }
                tr.prevCycle = cycle;
                tr.hasPrevCycle = true;

                bool isRigidColossus = style == LocomotionStyle.Colossus;
                bool lockLegPosScale = isRigidColossus || style == LocomotionStyle.Arachnid;
                if (lockLegPosScale)
                {
                    tr.bone.localPosition = tr.restLocalPos;
                    tr.bone.localScale = tr.restLocalScale;
                }

                // sin(cycle) = +1 en apoyo frontal, -1 en empuje trasero; cos(cycle) = +1 en mid-swing (elevacion maxima de pie)
                float swingSin = Mathf.Sin(cycle);
                float liftCos = Mathf.Max(0f, Mathf.Cos(cycle));
                float effStride = (isRigidColossus && _smoothedMoveAmp < 0.06f) ? 0f : groundStride;
                float tuckHipLift = liftCos * (isRigidColossus ? 3.5f : 4.0f) * effStride;
                float swingDeg = (-swingSin * maxLegDeg * effStride) - tuckHipLift;

                float airTuckDeg = isRigidColossus ? 0f : _airborneBlend * (-Mathf.Min(22f, maxLegDeg * 0.72f)) * _aliveBlend;
                float deathRelaxDeg = collapseFrac * (tr.sideSign * _deathCollapseSide > 0f ? -14f : 12f);
                float legClamp = isRigidColossus ? maxLegDeg : maxLegDeg * 1.15f;
                float targetDeg = Mathf.Clamp(swingDeg + airTuckDeg + deathRelaxDeg, -legClamp, legClamp);

                float legStepRate = isRigidColossus ? Mathf.Max(0.8f, clampedDt * 180f) : maxLegStep;
                tr.currentDeg = Mathf.MoveTowards(tr.currentDeg, targetDeg, legStepRate);
                tr.bone.localRotation = Quaternion.AngleAxis(tr.currentDeg, tr.parentLocalRightAxis) * tr.restLocalRot;

                float absDeg = Mathf.Abs(tr.currentDeg);
                if (absDeg > maxLegApplied) maxLegApplied = absDeg;

                if (tr.kneeBone != null)
                {
                    if (lockLegPosScale)
                    {
                        tr.kneeBone.localPosition = tr.kneeRestLocalPos;
                        tr.kneeBone.localScale = tr.kneeRestLocalScale;
                    }
                    // La rodilla flexiona en mid-swing (liftCos) para elevar claramente el pie y se extiende (0 deg) al apoyar
                    float kneeClamp = isRigidColossus ? maxKneeDeg : maxKneeDeg * 1.15f;
                    float targetKneeDeg = Mathf.Clamp(
                        liftCos * maxKneeDeg * effStride + (isRigidColossus ? 0f : _airborneBlend * (maxKneeDeg * 0.9f) * _aliveBlend),
                        0f,
                        kneeClamp);
                    float kneeStepRate = isRigidColossus ? Mathf.Max(0.8f, clampedDt * 160f) : maxKneeStep;
                    tr.kneeCurrentDeg = Mathf.MoveTowards(tr.kneeCurrentDeg, targetKneeDeg, kneeStepRate);
                    tr.kneeBone.localRotation = Quaternion.AngleAxis(tr.kneeCurrentDeg, tr.kneeParentLocalRightAxis) * tr.kneeRestLocalRot;

                    float absKnee = Mathf.Abs(tr.kneeCurrentDeg);
                    if (absKnee > maxKneeApplied) maxKneeApplied = absKnee;
                }

                _legRoots[i] = tr;
            }
            LastMaxAppliedLegDeg = maxLegApplied;
            LastMaxAppliedKneeDeg = maxKneeApplied;

            // 6. Contrarrotacion de hombros/caderas en Salamandra (+-6 deg en root.up)
            for (int i = 0; i < _counterSpineBones.Count; i++)
            {
                RootAxisBoneTrack cb = _counterSpineBones[i];
                if (cb.bone == null) continue;
                float counterYaw = Mathf.Sin(_gaitPhase) * 6.0f * groundStride * (1f - collapseFrac) + actionYaw * 0.35f;
                cb.currentDeg = Mathf.MoveTowards(cb.currentDeg, counterYaw, maxLegStep);
                _counterSpineBones[i] = cb;
                cb.bone.localRotation = Quaternion.AngleAxis(cb.currentDeg, cb.parentLocalUpAxis) * cb.restLocalRot;
            }

            // 7. Ondulacion lateral en root.up (Salamandra: mov + vaiven perezoso idle; Ciempies: estrictamente acoplado a avance frontal)
            float maxTailApplied = 0f;
            int tailCount = _tailSpineBones.Count;
            if (maxTailSpineDeg > 0.01f && tailCount > 0)
            {
                bool isCentipede = style == LocomotionStyle.Centipede;
                float moveWeight = isCentipede
                    ? Mathf.Clamp01(_smoothedMoveAmp) * _aliveBlend * (1f - collapseFrac)
                    : Mathf.Lerp(0.22f, 1.0f, _smoothedMoveAmp) * _aliveBlend * (1f - collapseFrac);
                float waveStretch = isCentipede ? 3.1f : 2.0f;

                for (int i = 0; i < tailCount; i++)
                {
                    RootAxisBoneTrack tr = _tailSpineBones[i];
                    if (tr.bone == null) continue;

                    float u = tailCount > 1 ? i / (float)(tailCount - 1) : 0.5f;
                    float atten = isCentipede
                        ? Mathf.Lerp(0.65f, 1.0f, u)
                        : Mathf.Lerp(0.55f, 1.0f, u);

                    float wave;
                    if (!isCentipede && _smoothedMoveAmp < 0.08f && _airborneBlend < 0.1f)
                    {
                        // Vaiven perezoso de cola en Idle para Salamandra
                        wave = Mathf.Sin(_idleTime * 1.45f - u * 1.8f) * (maxTailSpineDeg * 0.24f) * u * idleFrac;
                    }
                    else if (_airborneBlend > 0.2f && !isCentipede)
                    {
                        // Cola extendida estabilizando en salto
                        wave = -_smoothedTurn * 2.5f * u;
                    }
                    else
                    {
                        float phase = _gaitPhase - u * waveStretch;
                        wave = Mathf.Sin(phase) * maxTailSpineDeg * atten * moveWeight - _smoothedTurn * 4.5f * u;
                    }

                    float targetYaw = Mathf.Clamp(wave, -maxTailSpineDeg, maxTailSpineDeg);
                    tr.currentDeg = Mathf.MoveTowards(tr.currentDeg, targetYaw, maxLegStep);
                    _tailSpineBones[i] = tr;

                    tr.bone.localRotation = Quaternion.AngleAxis(tr.currentDeg, tr.parentLocalUpAxis) * tr.restLocalRot;
                    float absDeg = Mathf.Abs(tr.currentDeg);
                    if (absDeg > maxTailApplied) maxTailApplied = absDeg;
                }
            }
            LastMaxAppliedTailDeg = maxTailApplied;
        }

        public bool HasDuplicateParentChildLegs()
        {
            var rootSet = new HashSet<Transform>();
            for (int i = 0; i < _legRoots.Count; i++)
                if (_legRoots[i].bone != null) rootSet.Add(_legRoots[i].bone);

            for (int i = 0; i < _legRoots.Count; i++)
            {
                Transform b = _legRoots[i].bone;
                if (b == null) continue;
                Transform p = b.parent;
                while (p != null && p != transform)
                {
                    if (rootSet.Contains(p)) return true;
                    p = p.parent;
                }
            }
            return false;
        }

        public float MeasureMaxFrontBoneDeviationDeg()
        {
            float maxDeg = 0f;
            for (int i = 0; i < _frozenFrontBones.Count; i++)
            {
                FrozenBoneTrack fb = _frozenFrontBones[i];
                if (fb.bone == null) continue;
                float ang = Quaternion.Angle(fb.bone.localRotation, fb.restLocalRot);
                if (ang > maxDeg) maxDeg = ang;
            }
            return maxDeg;
        }

        public float MeasureMaxLegRootDeviationDeg()
        {
            float maxDeg = 0f;
            for (int i = 0; i < _legRoots.Count; i++)
            {
                RootAxisBoneTrack tr = _legRoots[i];
                if (tr.bone == null) continue;
                float ang = Quaternion.Angle(tr.bone.localRotation, tr.restLocalRot);
                if (ang > maxDeg) maxDeg = ang;
            }
            return maxDeg;
        }

        public string GetRigBoneSummary()
        {
            var legs = new System.Text.StringBuilder();
            for (int i = 0; i < _legRoots.Count; i++)
            {
                if (i > 0) legs.Append(", ");
                legs.Append(_legRoots[i].bone != null ? _legRoots[i].bone.name : "null");
                if (_legRoots[i].kneeBone != null)
                    legs.Append("->").Append(_legRoots[i].kneeBone.name);
            }
            return $"{style}: legs={_legRoots.Count}, knees={LegKneeBoneCount}, tail={_tailSpineBones.Count}, heads={_headNeckBones.Count}, frozen={_frozenFrontBones.Count} [{legs}]";
        }

        private RootAxisBoneTrack CreateLegTrackWithKnee(
            Transform bone,
            float sideSign,
            float zOrder,
            int pairIndex,
            HashSet<Transform> boneSet,
            Dictionary<Transform, Vector3> localPositions,
            Dictionary<Transform, BoneWeightStats> boneStats,
            bool hasRealWeights)
        {
            RootAxisBoneTrack tr = CreateRootAxisTrack(bone, sideSign, zOrder);
            tr.pairIndex = pairIndex;

            Transform bestKnee = null;
            float bestScore = float.MinValue;
            Vector3 rootLp = localPositions.TryGetValue(bone, out Vector3 rlp) ? rlp : transform.InverseTransformPoint(bone.position);

            for (int c = 0; c < bone.childCount; c++)
            {
                Transform ch = bone.GetChild(c);
                if (ch == null) continue;
                if (!boneSet.Contains(ch) && ch.childCount == 0) continue;

                Vector3 clp = localPositions.TryGetValue(ch, out Vector3 cachedLp)
                    ? cachedLp
                    : transform.InverseTransformPoint(ch.position);
                float dropY = rootLp.y - clp.y;
                float dist = Vector3.Distance(rootLp, clp);
                float weightBonus = 0f;
                if (hasRealWeights && boneStats.TryGetValue(ch, out BoneWeightStats chSt))
                    weightBonus = Mathf.Clamp01(chSt.subtreeVertCount / 250f) * 0.6f + (chSt.subtreeMinY < rootLp.y * 0.5f ? 0.5f : 0f);

                float score = dropY * 2.0f + dist + weightBonus + (boneSet.Contains(ch) ? 0.35f : 0f);
                if (score > bestScore)
                {
                    bestScore = score;
                    bestKnee = ch;
                }
            }

            if (bestKnee != null)
            {
                tr.kneeBone = bestKnee;
                tr.kneeRestLocalPos = bestKnee.localPosition;
                tr.kneeRestLocalRot = bestKnee.localRotation;
                tr.kneeRestLocalScale = bestKnee.localScale;
                tr.kneeParentLocalRightAxis = ComputeParentLocalAxis(bestKnee.parent, Vector3.right);
                tr.kneeCurrentDeg = 0f;
            }

            // Buscar punta inferior del pie para emitir particulas de pisada exactamente donde pisa el pie
            Transform tip = bestKnee != null ? bestKnee : bone;
            float lowestY = localPositions.TryGetValue(tip, out Vector3 tlp) ? tlp.y : transform.InverseTransformPoint(tip.position).y;
            Transform walk = tip;
            for (int depth = 0; depth < 4 && walk != null && walk.childCount > 0; depth++)
            {
                Transform nextLow = null;
                float minChildY = float.MaxValue;
                for (int c = 0; c < walk.childCount; c++)
                {
                    Transform ch = walk.GetChild(c);
                    float cy = localPositions.TryGetValue(ch, out Vector3 chlp) ? chlp.y : transform.InverseTransformPoint(ch.position).y;
                    if (cy <= minChildY)
                    {
                        minChildY = cy;
                        nextLow = ch;
                    }
                }
                if (nextLow != null && minChildY <= lowestY + 0.02f)
                {
                    lowestY = minChildY;
                    tip = nextLow;
                    walk = nextLow;
                }
                else break;
            }
            tr.footTipBone = tip;

            return tr;
        }

        private RootAxisBoneTrack CreateRootAxisTrack(Transform bone, float sideSign, float zOrder)
        {
            return new RootAxisBoneTrack
            {
                bone = bone,
                restLocalPos = bone.localPosition,
                restLocalRot = bone.localRotation,
                restLocalScale = bone.localScale,
                parentLocalRightAxis = ComputeParentLocalAxis(bone.parent, Vector3.right),
                parentLocalUpAxis = ComputeParentLocalAxis(bone.parent, Vector3.up),
                parentLocalForwardAxis = ComputeParentLocalAxis(bone.parent, Vector3.forward),
                zOrder = zOrder,
                sideSign = sideSign,
                pairIndex = 0,
                currentDeg = 0f,
                kneeBone = null,
                kneeRestLocalPos = Vector3.zero,
                kneeRestLocalRot = Quaternion.identity,
                kneeRestLocalScale = Vector3.one,
                kneeParentLocalRightAxis = Vector3.right,
                kneeCurrentDeg = 0f,
                footTipBone = bone,
                prevCycle = 0f,
                hasPrevCycle = false
            };
        }

        private Vector3 ComputeParentLocalAxis(Transform parent, Vector3 rootAxis)
        {
            if (parent == null) return rootAxis;
            Quaternion parentRestRootRot = Quaternion.Inverse(transform.rotation) * parent.rotation;
            Vector3 localAxis = Quaternion.Inverse(parentRestRootRot) * rootAxis;
            if (localAxis.sqrMagnitude < 0.0001f) return rootAxis;
            return localAxis.normalized;
        }

        private static bool IsRootContainerName(string n)
        {
            return n == "root" || n == "tripo::root" || n.Contains("armature") || n.Contains("origin");
        }

        private static bool IsFrontHeadChestName(string n)
        {
            return n.Contains("head")
                || n.Contains("neck")
                || n.Contains("jaw")
                || n.Contains("mouth")
                || n.Contains("snout")
                || n.Contains("antenna")
                || n.Contains("mandible")
                || n.Contains("chest")
                || n.Contains("collar")
                || n.Contains("clavicle")
                || n.Contains("scapula")
                || n.Contains("thorax")
                || n.Contains("mantle")
                || n.Contains("crest")
                || n.Contains("shell")
                || n.Contains("carapace")
                || n.Contains("horn")
                || n.Contains("tusk")
                || n.Contains("pincer")
                || n.Contains("feeler");
        }

        private static bool IsRootOrSpineOrFrontName(string n)
        {
            return IsRootContainerName(n)
                || IsFrontHeadChestName(n)
                || n.Contains("hips")
                || n.Contains("pelvis")
                || n.Contains("spine")
                || n.Contains("torso")
                || n.Contains("body")
                || n.Contains("back")
                || n.Contains("abdomen")
                || n.Contains("moss")
                || n.Contains("frond")
                || n.Contains("cercus")
                || n.Contains("cerci");
        }
    }
}
