using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;

namespace MicroPlanet
{
    /// <summary>
    /// Maintains a pooled population of collectible nutrient spores inside the micro-planet arena.
    /// </summary>
    public class SporeSpawner : MonoBehaviour
    {
        [SerializeField] private int targetSporeCount = 14;
        [SerializeField] private float spawnRadius = 13.5f;
        [SerializeField] private float respawnDelay = 1.4f;
        [SerializeField] private Material goldMaterial;
        [SerializeField] private Material cyanMaterial;

        private ObjectPool<NutrientSpore> _pool;
        private readonly List<NutrientSpore> _active = new List<NutrientSpore>();
        private Transform _container;

        public void Configure(Material goldMat, Material cyanMat)
        {
            goldMaterial = goldMat;
            cyanMaterial = cyanMat;
        }

        private void Awake()
        {
            _container = new GameObject("Spores").transform;
            _container.SetParent(transform, false);

            _pool = new ObjectPool<NutrientSpore>(
                createFunc: CreateSpore,
                actionOnGet: s => { },
                actionOnRelease: s => s.gameObject.SetActive(false),
                actionOnDestroy: s => { if (s != null) Destroy(s.gameObject); },
                collectionCheck: false,
                defaultCapacity: 16,
                maxSize: 32);
        }

        private void Start()
        {
            for (int i = 0; i < targetSporeCount; i++)
            {
                SpawnOne(initialBurst: true);
            }
        }

        private NutrientSpore CreateSpore()
        {
            GameObject root = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            root.name = "NutrientSpore";
            root.transform.SetParent(_container, false);
            root.transform.localScale = Vector3.one * 0.48f;

            SphereCollider col = root.GetComponent<SphereCollider>();
            col.isTrigger = true;
            col.radius = 0.85f;

            MeshRenderer mr = root.GetComponent<MeshRenderer>();
            if (goldMaterial != null) mr.sharedMaterial = goldMaterial;

            // Small orbiting ring accent
            GameObject halo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            halo.name = "Halo";
            halo.transform.SetParent(root.transform, false);
            halo.transform.localScale = new Vector3(1.25f, 0.14f, 1.25f);
            halo.transform.localRotation = Quaternion.Euler(18f, 35f, 12f);
            Destroy(halo.GetComponent<Collider>());
            if (cyanMaterial != null)
                halo.GetComponent<MeshRenderer>().sharedMaterial = cyanMaterial;

            return root.AddComponent<NutrientSpore>();
        }

        private void SpawnOne(bool initialBurst = false)
        {
            NutrientSpore spore = _pool.Get();
            Vector3 pos = PickSpawnPosition(initialBurst);
            bool isGoldenRare = Random.value < 0.25f;
            int value = isGoldenRare ? 4 : 2;

            MeshRenderer mr = spore.GetComponent<MeshRenderer>();
            if (mr != null)
                mr.sharedMaterial = isGoldenRare && cyanMaterial != null ? cyanMaterial : goldMaterial;

            spore.transform.localScale = Vector3.one * (isGoldenRare ? 0.58f : 0.46f);
            spore.Activate(pos, value, OnSporeCollected);
            _active.Add(spore);
        }

        private Vector3 PickSpawnPosition(bool initialBurst)
        {
            Vector3 heroPos = MicrobeController.Instance != null ? MicrobeController.Instance.transform.position : Vector3.zero;
            for (int attempt = 0; attempt < 12; attempt++)
            {
                float r = Mathf.Sqrt(Random.Range(0.08f, 1f)) * spawnRadius;
                float ang = Random.Range(0f, Mathf.PI * 2f);
                Vector3 candidate = new Vector3(Mathf.Cos(ang) * r, 0.52f, Mathf.Sin(ang) * r);
                float minHeroDist = initialBurst ? 2.2f : 3.2f;
                if (Vector3.Distance(candidate, heroPos) >= minHeroDist)
                    return candidate;
            }
            return new Vector3(3.5f, 0.52f, 3.5f);
        }

        private void OnSporeCollected(NutrientSpore spore)
        {
            _active.Remove(spore);
            _pool.Release(spore);
            StartCoroutine(RespawnAfterDelay());
        }

        private IEnumerator RespawnAfterDelay()
        {
            yield return new WaitForSeconds(respawnDelay);
            if (_active.Count < targetSporeCount)
                SpawnOne();
        }
    }
}
