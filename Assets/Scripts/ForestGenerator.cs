using System;
using System.Collections.Generic;
using UnityEngine;

namespace DeerWolfSim
{
    [DisallowMultipleComponent]
    public sealed class ForestGenerator : MonoBehaviour
    {
        [SerializeField] private Terrain terrain;
        [Tooltip("Keep the hand-painted positions. Disable to generate a new forest at runtime.")]
        [SerializeField] private bool usePaintedLayout = true;
        [SerializeField] private List<GameObject> treePrefabs = new List<GameObject>();
        [SerializeField] private int seed = 12345;
        [Min(0)] [SerializeField] private float treesPer100SquareMeters = 2;
        [Min(0.5f)] [SerializeField] private float minimumSpacing = 4;
        [Range(0.01f, 0.5f)] [SerializeField] private float borderWidth = 0.18f;
        [SerializeField] private Vector2 scaleRange = new Vector2(0.8f, 1.2f);
        [Range(0, 90)] [SerializeField] private float maximumSlope = 35;
        [SerializeField] private Transform waterSource;
        [Min(0)] [SerializeField] private float waterClearance = 5;
        [Min(1)] [SerializeField] private int maximumTrees = 5000;

        private TerrainData originalData;
        private TerrainData runtimeData;
        private TerrainCollider terrainCollider;
        private TerrainData originalColliderData;
        private GameObject forestRoot;
        public int SpawnedTreeCount => forestRoot == null ? 0 : forestRoot.transform.childCount;

        private void OnEnable()
        {
            if (Application.isPlaying) Rebuild();
        }

        private void OnDisable() => Restore();

        // Works on a temporary TerrainData copy. The saved painted forest is never edited.
        public void Rebuild()
        {
            Restore();
            if (terrain == null || terrain.terrainData == null)
                throw new InvalidOperationException("Assign the habitat terrain first.");
            var available = treePrefabs.FindAll(prefab => prefab != null);
            if (!usePaintedLayout && available.Count == 0)
                throw new InvalidOperationException("Add at least one tree prefab before generating a forest.");

            originalData = terrain.terrainData;
            terrainCollider = terrain.GetComponent<TerrainCollider>();
            originalColliderData = terrainCollider == null ? null : terrainCollider.terrainData;
            runtimeData = Instantiate(originalData);
            runtimeData.name = originalData.name + " (runtime forest)";
            runtimeData.treeInstances = Array.Empty<TreeInstance>();
            terrain.terrainData = runtimeData;
            if (terrainCollider != null) terrainCollider.terrainData = runtimeData;
            forestRoot = new GameObject("Forest Obstacles");
            // A world-space root avoids inheriting scale from the manager object.
            try
            {
                if (usePaintedLayout) SpawnPainted();
                else SpawnRandom(available);
                Physics.SyncTransforms();
            }
            catch
            {
                Restore();
                throw;
            }
        }

        public void Restore()
        {
            if (terrain != null && originalData != null) terrain.terrainData = originalData;
            if (terrainCollider != null && runtimeData != null)
                terrainCollider.terrainData = originalColliderData;
            if (forestRoot != null)
            {
                forestRoot.SetActive(false);
                Dispose(forestRoot);
            }
            if (runtimeData != null) Dispose(runtimeData);
            forestRoot = null;
            runtimeData = null;
            originalData = null;
        }

        private static void Dispose(UnityEngine.Object value)
        {
            if (Application.isPlaying) Destroy(value);
            else DestroyImmediate(value);
        }

        private void SpawnPainted()
        {
            var prototypes = originalData.treePrototypes;
            foreach (var tree in originalData.treeInstances)
            {
                if (tree.prototypeIndex < 0 || tree.prototypeIndex >= prototypes.Length) continue;
                var prefab = prototypes[tree.prototypeIndex].prefab;
                if (prefab == null) continue;
                Vector3 position = terrain.transform.position + Vector3.Scale(tree.position, originalData.size);
                Spawn(prefab, position, tree.rotation * Mathf.Rad2Deg,
                    new Vector3(tree.widthScale, tree.heightScale, tree.widthScale));
            }
        }

        private void SpawnRandom(List<GameObject> available)
        {
            var random = new System.Random(seed);
            var size = originalData.size;
            float border = Mathf.Clamp(borderWidth, 0.01f, 0.5f);
            float area = size.x * size.z * (1 - Mathf.Pow(1 - 2 * border, 2));
            int target = Mathf.Clamp(Mathf.RoundToInt(area * Mathf.Max(0, treesPer100SquareMeters) / 100), 0, Mathf.Clamp(maximumTrees, 1, 50000));
            float spacing = Mathf.Max(0.5f, minimumSpacing);
            var cells = new Dictionary<Vector2Int, Vector3>();
            Bounds? pond = GetWaterBounds();
            int attempts = 0;
            while (SpawnedTreeCount < target && attempts++ < target * 40)
            {
                float x = (float)random.NextDouble();
                float z = (float)random.NextDouble();
                if (x > border && x < 1 - border && z > border && z < 1 - border) continue;
                if (originalData.GetSteepness(x, z) > maximumSlope) continue;
                Vector3 position = terrain.transform.position + new Vector3(x * size.x, 0, z * size.z);
                position.y = terrain.SampleHeight(position) + terrain.transform.position.y;
                if (pond.HasValue && position.x >= pond.Value.min.x && position.x <= pond.Value.max.x
                    && position.z >= pond.Value.min.z && position.z <= pond.Value.max.z) continue;
                // Cell diagonal equals spacing, so at most one accepted point fits in each cell.
                float cellSize = spacing / Mathf.Sqrt(2);
                var cell = new Vector2Int(Mathf.FloorToInt(position.x / cellSize), Mathf.FloorToInt(position.z / cellSize));
                bool blocked = cells.ContainsKey(cell);
                for (int dx = -2; dx <= 2 && !blocked; dx++)
                    for (int dz = -2; dz <= 2 && !blocked; dz++)
                        if (cells.TryGetValue(cell + new Vector2Int(dx, dz), out Vector3 other))
                            blocked = new Vector2(position.x - other.x, position.z - other.z).sqrMagnitude < spacing * spacing;
                if (blocked) continue;
                cells.Add(cell, position);
                float low = Mathf.Max(0.01f, Mathf.Min(scaleRange.x, scaleRange.y));
                float high = Mathf.Max(low, Mathf.Max(scaleRange.x, scaleRange.y));
                float scale = Mathf.Lerp(low, high, (float)random.NextDouble());
                Spawn(available[random.Next(available.Count)], position, (float)random.NextDouble() * 360, Vector3.one * scale);
            }
            if (SpawnedTreeCount < target)
                Debug.LogWarning($"Placed {SpawnedTreeCount}/{target} trees. Spacing, slopes, or pond clearance limited placement.", this);
        }

        private Bounds? GetWaterBounds()
        {
            if (waterSource == null) return null;
            var bounds = new Bounds(waterSource.position, Vector3.zero);
            var renderers = waterSource.GetComponentsInChildren<Renderer>();
            if (renderers.Length > 0)
            {
                bounds = renderers[0].bounds;
                foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            }
            bounds.Expand(Mathf.Max(0, waterClearance) * 2);
            return bounds;
        }

        private void Spawn(GameObject prefab, Vector3 position, float yaw, Vector3 scale)
        {
            GameObject tree = Instantiate(prefab, position, Quaternion.Euler(0, yaw, 0), forestRoot.transform);
            tree.transform.localScale = Vector3.Scale(prefab.transform.localScale, scale);
            foreach (Transform child in tree.GetComponentsInChildren<Transform>(true)) child.gameObject.tag = "Obstacle";
            // Covers future prefab varieties too. Existing solid colliders are preserved.
            bool hasSolidCollider = false;
            foreach (var collider in tree.GetComponentsInChildren<Collider>())
                hasSolidCollider |= collider.enabled && !collider.isTrigger;
            if (!hasSolidCollider)
                foreach (var mesh in tree.GetComponentsInChildren<MeshFilter>())
                    if (mesh.sharedMesh != null)
                        mesh.gameObject.AddComponent<MeshCollider>().sharedMesh = mesh.sharedMesh;
        }
    }
}
