using UnityEngine;

namespace MicroPlanet
{
    /// <summary>
    /// Procedural locomotion, idle breathing, gait bob, squash &amp; stretch, and secondary flagella sway.
    /// </summary>
    public class MicrobeMotion : MonoBehaviour
    {
        [Header("Hierarchy References")]
        [SerializeField] private Transform visualRoot;
        [SerializeField] private Transform headPivot;
        [SerializeField] private Transform tailBase;
        [SerializeField] private Transform tailTip;
        [SerializeField] private Transform leftFeeler;
        [SerializeField] private Transform rightFeeler;

        [Header("Motion Tuning")]
        [SerializeField] private float bobAmp = 0.055f;
        [SerializeField] private float stepFreq = 2.6f;
        [SerializeField] private float leanDeg = 9f;
        [SerializeField] private float bankDeg = 6f;

        private float _gaitTime;
        private float _idleTime;
        private float _gaitWeight;
        private Vector3 _baseScale = Vector3.one;
        private float _popTimer;
        private float _popDuration = 0.15f;
        private float _popPeak = 1.25f;
        private Vector3 _squashOffset = Vector3.one;
        private float _squashTimer;
        private Vector3 _lastVelocity;

        public Transform VisualRoot => visualRoot;
        public Transform LeftFeeler => leftFeeler;

        public void Initialize(
            Transform root,
            Transform head,
            Transform tailA,
            Transform tailB,
            Transform feelerL,
            Transform feelerR)
        {
            visualRoot = root;
            headPivot = head;
            tailBase = tailA;
            tailTip = tailB;
            leftFeeler = feelerL;
            rightFeeler = feelerR;
            if (visualRoot != null)
                _baseScale = visualRoot.localScale;
        }

        public void TriggerPickupPop()
        {
            _popDuration = 0.15f;
            _popPeak = 1.25f;
            _popTimer = _popDuration;
        }

        public void TriggerDashSquash()
        {
            _squashTimer = 0.14f;
            _squashOffset = new Vector3(0.86f, 0.88f, 1.18f);
        }

        public void UpdateMotion(Vector3 velocity, float maxSpeed, float dt)
        {
            if (visualRoot == null || dt <= 0f) return;

            float speed = new Vector3(velocity.x, 0f, velocity.z).magnitude;
            float speedN = maxSpeed > 0.01f ? Mathf.Clamp01(speed / maxSpeed) : 0f;

            _idleTime += dt;
            float targetGait = speedN > 0.05f ? speedN : 0f;
            _gaitWeight = Mathf.MoveTowards(_gaitWeight, targetGait, dt / 0.30f);

            if (speedN > 0.05f)
                _gaitTime += dt * stepFreq * Mathf.Lerp(0.6f, 1.3f, speedN) * Mathf.PI * 2f;

            // Idle breathe + gait bob
            float idleBob = Mathf.Sin(_idleTime * 0.65f * Mathf.PI * 2f) * 0.022f;
            float gaitBob = Mathf.Abs(Mathf.Sin(_gaitTime)) * bobAmp * _gaitWeight;
            Vector3 lp = visualRoot.localPosition;
            lp.y = idleBob * (1f - _gaitWeight * 0.5f) + gaitBob;
            visualRoot.localPosition = lp;

            // Lean forward into acceleration and bank into turns
            Vector3 accel = (velocity - _lastVelocity) / Mathf.Max(dt, 0.001f);
            _lastVelocity = velocity;
            Vector3 localVel = transform.InverseTransformDirection(velocity);
            Vector3 localAccel = transform.InverseTransformDirection(accel);

            float targetPitch = Mathf.Clamp((localVel.z / Mathf.Max(maxSpeed, 0.1f)) * leanDeg + localAccel.z * 0.25f, -12f, 14f);
            float rollGait = Mathf.Sin(_gaitTime * 0.5f) * 2.5f * _gaitWeight;
            float targetRoll = Mathf.Clamp(-localVel.x * 1.2f, -bankDeg, bankDeg) + rollGait;

            Quaternion targetRot = Quaternion.Euler(targetPitch, 0f, targetRoll);
            visualRoot.localRotation = Quaternion.Slerp(visualRoot.localRotation, targetRot, 1f - Mathf.Exp(-10f * dt));

            // Secondary motion: feelers & tail lag
            float feelerSwing = Mathf.Sin(_gaitTime + 0.5f) * 16f * _gaitWeight + Mathf.Sin(_idleTime * 2.2f) * 5f;
            if (leftFeeler != null)
                leftFeeler.localRotation = Quaternion.Slerp(leftFeeler.localRotation, Quaternion.Euler(18f + feelerSwing, 0f, 16f), 1f - Mathf.Exp(-14f * dt));
            if (rightFeeler != null)
                rightFeeler.localRotation = Quaternion.Slerp(rightFeeler.localRotation, Quaternion.Euler(18f - feelerSwing, 0f, -16f), 1f - Mathf.Exp(-14f * dt));

            float tailSway = Mathf.Sin(_idleTime * 0.45f * Mathf.PI * 2f) * 9f + Mathf.Sin(_gaitTime * 0.5f) * 14f * _gaitWeight;
            if (tailBase != null)
                tailBase.localRotation = Quaternion.Slerp(tailBase.localRotation, Quaternion.Euler(58f, tailSway, 0f), 1f - Mathf.Exp(-12f * dt));
            if (tailTip != null)
                tailTip.localRotation = Quaternion.Slerp(tailTip.localRotation, Quaternion.Euler(12f, tailSway * 0.8f, 0f), 1f - Mathf.Exp(-9f * dt));

            if (headPivot != null)
            {
                float headBob = Mathf.Sin(_idleTime * 0.65f * Mathf.PI * 2f + 0.4f) * 3f;
                headPivot.localRotation = Quaternion.Euler(headBob, Mathf.Clamp(localVel.x * 4f, -20f, 20f), 0f);
            }

            // Squash & stretch + pickup pop
            Vector3 scaleMult = Vector3.one;
            if (_squashTimer > 0f)
            {
                _squashTimer = Mathf.Max(0f, _squashTimer - dt);
                float u = 1f - (_squashTimer / 0.14f);
                scaleMult = Vector3.Lerp(_squashOffset, Vector3.one, Ease.OutCubic(u));
            }

            if (_popTimer > 0f)
            {
                _popTimer = Mathf.Max(0f, _popTimer - dt);
                float u = 1f - (_popTimer / _popDuration);
                float popCurve = u < 0.35f
                    ? Mathf.Lerp(1f, _popPeak, Ease.OutBack(u / 0.35f))
                    : Mathf.Lerp(_popPeak, 1f, Ease.OutCubic((u - 0.35f) / 0.65f));
                scaleMult *= popCurve;
            }

            visualRoot.localScale = Vector3.Scale(_baseScale, scaleMult);
        }
    }
}
