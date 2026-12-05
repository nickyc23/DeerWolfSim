using System;
using System.Collections.Generic;
using UnityEngine;

namespace DeerWolfSim
{
    // Spawns trees and plants on a flat plane and tracks occupied space.
    [DisallowMultipleComponent, RequireComponent(typeof(MeshFilter))]
    public sealed class PlaneHabitatGenerator : MonoBehaviour
    {
        [Serializable]
        public sealed class Population
        {
            public GameObject[] prefabs = Array.Empty<GameObject>();
            [Min(0)] public float per100SquareMeters = 4;
            public Vector2 scaleRange = new Vector2(0.8f, 1.2f);
            [Tooltip("Height above the plane for the bottom of each object. A small offset keeps water visible above the ground.")]
            [Min(0)] public float groundOffset;
        }

        public Population trees = new Population();
        public Population plants = new Population { per100SquareMeters = 12 };
        [Tooltip("Pond prefabs are placed first, with their bottoms above the plane so water and banks remain visible.")]
        public Population ponds = new Population { per100SquareMeters = 0.05f, groundOffset = 0.02f };
        [Tooltip("Enable to repeat a layout using Seed. Leave off for a fresh layout on each Play or regeneration.")]
        [SerializeField] private bool useFixedSeed = false;
        [SerializeField] private int seed = 12345;
        [Min(0)] [SerializeField] private float clearance = 0.15f;
        [Min(1)] [SerializeField] private int maximumObjects = 3000;
        [Min(1)] [SerializeField] private int attemptsPerObject = 30;
        [Tooltip("Existing collider layers that block placement. The plane itself is ignored.")]
        [SerializeField] private LayerMask blockingLayers = ~0;

        private struct Reservation
        {
            public GameObject owner;
            public Vector3 center;
            public float radius;
            public bool blocksAnimals;
        }
        private readonly List<Reservation> occupied = new List<Reservation>();
        private GameObject generatedRoot;
        private bool started;
        private Bounds meshBounds;
        private float width, depth, floor;
        public int SpawnedCount => generatedRoot == null ? 0 : generatedRoot.transform.childCount;
        public int LastGeneratedSeed { get; private set; }

        private void Start()
        {
            started = true;
            Generate();
            HabitatBoundary.ForGround(GetComponent<Collider>());
        }
        private void OnEnable()
        {
            if (Application.isPlaying && started) Generate();
        }
        private void OnDisable() => Clear();

        [ContextMenu("Generate Habitat")]
        public void Generate()
        {
            if (!ReadSurface()) return;
            Clear();
            generatedRoot = new GameObject("Generated Plane Habitat");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(generatedRoot, gameObject.scene);
            int nextSeed = seed;
            if (!useFixedSeed)
                do { nextSeed = Guid.NewGuid().GetHashCode(); } while (nextSeed == LastGeneratedSeed);
            LastGeneratedSeed = nextSeed;
            var random = new System.Random(LastGeneratedSeed);
            Physics.SyncTransforms();
            SpawnPopulation(ponds, random, false, true);
            SpawnPopulation(trees, random, true);
            SpawnPopulation(plants, random, false);
            Physics.SyncTransforms();
        }

        private bool ReadSurface()
        {
            var mesh = GetComponent<MeshFilter>().sharedMesh;
            if (mesh == null || Vector3.Dot(transform.up, Vector3.up) < 0.9999f
                || Mathf.Abs(Vector3.Dot(transform.right.normalized, transform.forward.normalized)) > 0.0001f)
            {
                Debug.LogError("Habitat generation requires a horizontal rectangular plane mesh.", this);
                return false;
            }
            meshBounds = mesh.bounds;
            width = transform.TransformVector(Vector3.right * meshBounds.size.x).magnitude;
            depth = transform.TransformVector(Vector3.forward * meshBounds.size.z).magnitude;
            floor = transform.TransformPoint(meshBounds.center).y;
            return width > 0.001f && depth > 0.001f;
        }

        // Grass respawns can use this to check for room before spawning.
        public bool CanSpawnAt(Vector3 position, float radius)
        {
            return ReadSurface() && IsFree(position, Mathf.Max(0.01f, radius), null);
        }

        // Animals may stand on grass and beneath foliage. Keep pond reservations,
        // but use the actual ground-level colliders for trees and other animals.
        public bool CanPlaceAnimalAt(Vector3 position, float radius)
        {
            return ReadSurface() && IsFree(position, Mathf.Max(0.01f, radius), null, true);
        }

        public Vector3 ClampToSurface(Vector3 position, float radius)
        {
            if (!ReadSurface()) return position;
            Vector3 local = transform.InverseTransformPoint(position);
            float marginX = Mathf.Min(radius * meshBounds.size.x / width, meshBounds.extents.x);
            float marginZ = Mathf.Min(radius * meshBounds.size.z / depth, meshBounds.extents.z);
            local.x = Mathf.Clamp(local.x, meshBounds.min.x + marginX, meshBounds.max.x - marginX);
            local.z = Mathf.Clamp(local.z, meshBounds.min.z + marginZ, meshBounds.max.z - marginZ);
            local.y = meshBounds.center.y;
            return transform.TransformPoint(local);
        }

        // Reserve space until the object is destroyed or Release is called.
        public bool TryReserve(GameObject owner, Vector3 position, float radius)
        {
            if (owner == null || !ReadSurface()) return false;
            radius = Mathf.Max(0.01f, radius);
            if (!IsFree(position, radius, owner)) return false;
            Release(owner);
            occupied.Add(new Reservation { owner = owner, center = position, radius = radius });
            return true;
        }

        public void Release(GameObject owner) => occupied.RemoveAll(item => item.owner == null || item.owner == owner);

        private bool IsFree(Vector3 position, float radius, GameObject ignore, bool forAnimal = false)
        {
            Vector3 local = transform.InverseTransformPoint(position);
            float margin = radius + Mathf.Max(0, clearance);
            float marginX = margin * meshBounds.size.x / width;
            float marginZ = margin * meshBounds.size.z / depth;
            if (local.x - marginX < meshBounds.min.x || local.x + marginX > meshBounds.max.x
                || local.z - marginZ < meshBounds.min.z || local.z + marginZ > meshBounds.max.z) return false;
            occupied.RemoveAll(item => item.owner == null);
            foreach (var item in occupied)
            {
                if (item.owner == ignore) continue;
                if (forAnimal && !item.blocksAnimals) continue;
                float distance = radius + item.radius + Mathf.Max(0, clearance);
                Vector2 delta = new Vector2(position.x - item.center.x, position.z - item.center.z);
                if (delta.sqrMagnitude < distance * distance) return false;
            }
            foreach (var collider in Physics.OverlapBox(new Vector3(position.x, floor + 0.5f, position.z),
                new Vector3(margin, 0.49f, margin), Quaternion.identity, blockingLayers, QueryTriggerInteraction.Ignore))
            {
                if (collider.gameObject == gameObject) continue;
                if (ignore != null && collider.transform.IsChildOf(ignore.transform)) continue;
                if (!forAnimal && generatedRoot != null && collider.transform.IsChildOf(generatedRoot.transform)) continue;
                return false;
            }
            return true;
        }

        private void SpawnPopulation(Population population, System.Random random, bool obstacle, bool blocksAnimals = false)
        {
            if (population == null || population.prefabs == null) return;
            var choices = new List<GameObject>();
            foreach (var prefab in population.prefabs) if (prefab != null) choices.Add(prefab);
            if (choices.Count == 0) return;
            float area = width * depth;
            float density = Mathf.Max(0, population.per100SquareMeters);
            int requested = Mathf.FloorToInt(Mathf.Min(50000, area * density / 100));
            int remaining = Mathf.Clamp(maximumObjects, 1, 50000) - SpawnedCount;
            int target = Mathf.Min(remaining, requested);
            int attemptLimit = target * Mathf.Clamp(attemptsPerObject, 1, 100);
            int placed = 0;
            for (int attempt = 0; placed < target && attempt < attemptLimit; attempt++)
            {
                var prefab = choices[random.Next(choices.Count)];
                var instance = Instantiate(prefab, Vector3.zero, Quaternion.Euler(0, (float)random.NextDouble() * 360, 0), generatedRoot.transform);
                float low = Mathf.Max(0.01f, Mathf.Min(population.scaleRange.x, population.scaleRange.y));
                float high = Mathf.Max(low, Mathf.Max(population.scaleRange.x, population.scaleRange.y));
                instance.transform.localScale = prefab.transform.localScale * Mathf.Lerp(low, high, (float)random.NextDouble());
                if (!GetBounds(instance, out Bounds bounds))
                {
                    Dispose(instance);
                    continue;
                }
                float radius = new Vector2(bounds.extents.x, bounds.extents.z).magnitude;
                Vector3 local = new Vector3(Mathf.Lerp(meshBounds.min.x, meshBounds.max.x, (float)random.NextDouble()),
                    meshBounds.center.y, Mathf.Lerp(meshBounds.min.z, meshBounds.max.z, (float)random.NextDouble()));
                Vector3 position = transform.TransformPoint(local);
                if (!IsFree(position, radius, instance))
                {
                    Dispose(instance);
                    continue;
                }
                // A plane cannot expose water buried below it. Ground the whole pond,
                // including its banks, and lift its bottom by the configured offset.
                instance.transform.position += new Vector3(position.x - bounds.center.x,
                    floor + Mathf.Max(0, population.groundOffset) - bounds.min.y, position.z - bounds.center.z);
                if (obstacle)
                {
                    int treeLayer = LayerMask.NameToLayer("Trees");
                    foreach (Transform child in instance.GetComponentsInChildren<Transform>(true))
                    {
                        child.gameObject.tag = "Obstacle";
                        if (treeLayer >= 0) child.gameObject.layer = treeLayer;
                    }
                    bool solid = false;
                    foreach (var collider in instance.GetComponentsInChildren<Collider>()) solid |= collider.enabled && !collider.isTrigger;
                    if (!solid)
                        foreach (var filter in instance.GetComponentsInChildren<MeshFilter>())
                            if (filter.sharedMesh != null) filter.gameObject.AddComponent<MeshCollider>().sharedMesh = filter.sharedMesh;
                }
                occupied.Add(new Reservation { owner = instance, center = position, radius = radius, blocksAnimals = blocksAnimals });
                placed++;
            }
            if (placed < target) Debug.LogWarning($"Habitat placed {placed}/{target} objects in a population; available space limited placement.", this);
        }

        private static bool GetBounds(GameObject instance, out Bounds bounds)
        {
            Physics.SyncTransforms();
            bounds = default;
            bool found = false;
            foreach (var renderer in instance.GetComponentsInChildren<Renderer>())
            {
                if (!found) bounds = renderer.bounds;
                else bounds.Encapsulate(renderer.bounds);
                found = true;
            }
            foreach (var collider in instance.GetComponentsInChildren<Collider>())
            {
                if (!collider.enabled || collider.isTrigger) continue;
                if (!found) bounds = collider.bounds;
                else bounds.Encapsulate(collider.bounds);
                found = true;
            }
            return found;
        }

        public void Clear()
        {
            if (generatedRoot != null) Dispose(generatedRoot);
            generatedRoot = null;
            occupied.Clear();
        }

        private static void Dispose(GameObject value)
        {
            value.SetActive(false);
            // Destroy runs at the end of the frame, so stop counting this object now.
            value.transform.SetParent(null);
            if (Application.isPlaying) Destroy(value);
            else DestroyImmediate(value);
        }
    }
}
