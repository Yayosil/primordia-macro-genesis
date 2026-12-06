using System;
using UnityEngine;

namespace MicroPlanet
{
    /// <summary>
    /// Collectible nutrient spore that bobs gently, drifts toward Micro within magnet radius,
    /// and notifies SporeSpawner + GameLoop + FeedbackManager on pickup.
    /// </summary>
    public class NutrientSpore : MonoBehaviour
    {
        [SerializeField] private int biomassValue = 2;
        [SerializeField] private float bobSpeed = 2.4f;
        [SerializeField] private float bobHeight = 0.14f;
        [SerializeField] private float spinSpeed = 70f;

        private Vector3 _anchorPos;
        private float _phaseOffset;
        private bool _collected;
        private Action<NutrientSpore> _onCollected;

        public void Activate(Vector3 pos, int value, Action<NutrientSpore> onCollectedCallback)
        {
            _anchorPos = pos;
            transform.position = pos;
            biomassValue = value;
            _onCollected = onCollectedCallback;
            _phaseOffset = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            _collected = false;
            gameObject.SetActive(true);
        }

        private void Update()
        {
            if (_collected) return;

            GameLoop loop = GameLoop.Instance;
            MicrobeController hero = MicrobeController.Instance;
            if (loop != null && loop.State == RunState.Running && hero != null)
            {
                Vector3 toHero = hero.transform.position + Vector3.up * 0.45f - transform.position;
                float dist = toHero.magnitude;
                if (dist <= loop.MagnetRadius && dist > 0.05f)
                {
                    _anchorPos = Vector3.MoveTowards(_anchorPos, hero.transform.position + Vector3.up * 0.45f, 9.5f * Time.deltaTime);
                }
            }

            float bob = Mathf.Sin(Time.time * bobSpeed + _phaseOffset) * bobHeight;
            transform.position = _anchorPos + Vector3.up * bob;
            transform.Rotate(Vector3.up, spinSpeed * Time.deltaTime, Space.World);
        }

        private void OnTriggerEnter(Collider other)
        {
            if (_collected) return;
            if (other.GetComponentInParent<MicrobeController>() == null) return;

            _collected = true;
            if (GameLoop.Instance != null)
                GameLoop.Instance.CollectBiomass(biomassValue, transform.position);

            gameObject.SetActive(false);
            _onCollected?.Invoke(this);
        }
    }
}
