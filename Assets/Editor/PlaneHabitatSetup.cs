using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DeerWolfSim.Editor
{
    public static class PlaneHabitatSetup
    {
        [MenuItem("Tools/Deer Wolf Sim/Create Plane Habitat Example")]
        public static void CreateExample()
        {
            var plane = GameObject.CreatePrimitive(PrimitiveType.Plane);
            Undo.RegisterCreatedObjectUndo(plane, "Create plane habitat");
            plane.name = "Plane Habitat";
            plane.transform.localScale = new Vector3(10, 1, 10);
            var generator = plane.AddComponent<PlaneHabitatGenerator>();
            PlaneHabitatAssets.Configure(generator);
            Selection.activeGameObject = plane;
        }

        // Explicit migration, also used by batch validation. The TerrainData asset is retained.
        [MenuItem("Tools/Deer Wolf Sim/Use Plane Habitat in Sample Scene")]
        public static void ConfigureSampleScene()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Stop Play before changing the habitat.");
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
            var terrain = UnityEngine.Object.FindFirstObjectByType<Terrain>();
            var generator = UnityEngine.Object.FindFirstObjectByType<PlaneHabitatGenerator>();
            if (terrain != null)
            {
                Vector3 size = terrain.terrainData.size;
                Vector3 center = terrain.transform.position + new Vector3(size.x / 2,
                    terrain.terrainData.GetInterpolatedHeight(0.5f, 0.5f), size.z / 2);
                var parent = terrain.transform.parent;
                foreach (var legacy in UnityEngine.Object.FindObjectsByType<ForestGenerator>(FindObjectsSortMode.None))
                    UnityEngine.Object.DestroyImmediate(legacy);
                UnityEngine.Object.DestroyImmediate(terrain.gameObject);
                var plane = GameObject.CreatePrimitive(PrimitiveType.Plane);
                plane.name = "Plane Habitat";
                plane.transform.SetParent(parent, true);
                plane.transform.position = center;
                plane.transform.localScale = new Vector3(size.x / 10, 1, size.z / 10);
                generator = plane.AddComponent<PlaneHabitatGenerator>();
                // Remove the old static water display and standalone tree, now generated across the plane.
                var wateringHole = GameObject.Find("WateringHole");
                if (wateringHole != null) UnityEngine.Object.DestroyImmediate(wateringHole);
                foreach (var root in scene.GetRootGameObjects())
                    if (root.name.StartsWith("Waterfall_Foam_Icosphere.", StringComparison.Ordinal)
                        || root.name == "Tree Type4 01") UnityEngine.Object.DestroyImmediate(root);
            }
            if (generator == null) throw new InvalidOperationException("SampleScene has no habitat surface.");
            PlaneHabitatAssets.Configure(generator);
            var camera = Camera.main;
            if (camera != null)
            {
                camera.transform.position = generator.transform.position + new Vector3(0, 145, -120);
                camera.transform.LookAt(generator.transform.position);
            }
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(scene);
        }

        public static void UpdateScenesAndValidate()
        {
            ConfigureSampleScene();
            // Update the existing example in place, preserving its camera and lighting.
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/PlaneHabitat.unity");
            var generator = UnityEngine.Object.FindFirstObjectByType<PlaneHabitatGenerator>();
            if (generator == null) throw new InvalidOperationException("PlaneHabitat scene is missing its generator.");
            PlaneHabitatAssets.Configure(generator);
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(scene);
            Validate();
            ValidateSavedScenes();
        }

        // Batch entry point creates a separate example scene and runs validation.
        public static void BuildExampleAndValidate()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            CreateExample();
            var camera = Camera.main;
            camera.transform.position = new Vector3(0, 85, -65);
            camera.transform.LookAt(Vector3.zero);
            EditorSceneManager.SaveScene(scene, "Assets/Scenes/PlaneHabitat.unity");
            Validate();
        }

        [MenuItem("Tools/Deer Wolf Sim/Validate Plane Habitat")]
        public static void Validate()
        {
            if (Application.isPlaying) throw new InvalidOperationException("Stop Play before validation.");
            var plane = GameObject.CreatePrimitive(PrimitiveType.Plane);
            var prefab = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var grass = new GameObject("Reservation test");
            PlaneHabitatGenerator generator = null;
            try
            {
                plane.transform.position = new Vector3(10000, 8, 10000);
                plane.transform.rotation = Quaternion.Euler(0, 37, 0);
                plane.transform.localScale = new Vector3(4, 1, 3);
                prefab.transform.position = new Vector3(-10000, 0, -10000);
                generator = plane.AddComponent<PlaneHabitatGenerator>();
                var settings = new SerializedObject(generator);
                settings.FindProperty("useFixedSeed").boolValue = true;
                settings.ApplyModifiedPropertiesWithoutUndo();
                generator.trees.prefabs = new[] { prefab };
                generator.trees.per100SquareMeters = 2;
                generator.trees.scaleRange = Vector2.one;
                generator.Generate();
                Require(generator.SpawnedCount == 24, "Density must use scaled plane area.");
                var root = FindRoot(plane.scene);
                var positions = new Vector3[root.childCount];
                for (int i = 0; i < root.childCount; i++)
                {
                    var item = root.GetChild(i);
                    positions[i] = item.position;
                    Require(Mathf.Abs(item.GetComponent<Renderer>().bounds.min.y - 8) < 0.001f, "Bottom must touch floor.");
                    Require(!generator.CanSpawnAt(item.position, 0.1f), "Generated trees must block grass.");
                    for (int j = 0; j < i; j++)
                        Require(Vector3.Distance(positions[i], positions[j]) >= Mathf.Sqrt(2), "Footprints overlap.");
                }
                generator.Generate();
                root = FindRoot(plane.scene);
                Require(root.childCount == positions.Length, "Regeneration count changed.");
                for (int i = 0; i < positions.Length; i++) Require(root.GetChild(i).position == positions[i], "Seed is not deterministic.");
                settings.Update();
                settings.FindProperty("useFixedSeed").boolValue = false;
                settings.ApplyModifiedPropertiesWithoutUndo();
                generator.Generate();
                Require(FindRoot(plane.scene).GetChild(0).position != positions[0], "Fresh layout matched the fixed layout.");
                Vector3 previous = FindRoot(plane.scene).GetChild(0).position;
                generator.Generate();
                Require(FindRoot(plane.scene).GetChild(0).position != previous, "Fresh generation repeated the previous layout.");
                generator.Clear();
                Vector3 center = plane.transform.position;
                Require(generator.TryReserve(grass, center, 1), "Free space rejected.");
                Require(!generator.CanSpawnAt(center, 0.2f), "Grass reservation did not block placement.");
                generator.Release(grass);
                Require(generator.CanSpawnAt(center, 0.2f), "Released space remained blocked.");
                Require(!generator.CanSpawnAt(plane.transform.TransformPoint(new Vector3(5, 0, 0)), 1), "Edge footprint escaped plane.");
                prefab.transform.position = center + Vector3.up * 0.5f;
                Physics.SyncTransforms();
                Require(!generator.CanSpawnAt(center, 0.2f), "Existing collider was ignored.");
                prefab.transform.position = new Vector3(-10000, 0, -10000);
                generator.trees.per100SquareMeters = 0;
                generator.Generate();
                Require(generator.SpawnedCount == 0, "Zero density spawned objects.");
                generator.ponds.prefabs = new[] { prefab };
                generator.ponds.per100SquareMeters = 0.1f;
                generator.Generate();
                Require(generator.SpawnedCount == 1, "Pond was not generated.");
                Require(Mathf.Abs(FindRoot(plane.scene).GetChild(0).GetComponent<Renderer>().bounds.min.y - 8.02f) < 0.001f, "Pond bottom must stay above the plane.");
                Debug.Log("Plane habitat validation passed: scaled/rotated bounds, density, grounding, spacing, seed, reservations, edges, existing colliders, zero density, visible ponds.");
            }
            finally
            {
                if (generator != null) generator.Clear();
                UnityEngine.Object.DestroyImmediate(plane);
                UnityEngine.Object.DestroyImmediate(prefab);
                UnityEngine.Object.DestroyImmediate(grass);
            }
        }

        [MenuItem("Tools/Deer Wolf Sim/Validate Saved Habitats")]
        public static void ValidateSavedScenes()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Stop Play before validation.");
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var previousScenes = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                foreach (string path in new[] { "Assets/Scenes/SampleScene.unity", "Assets/Scenes/PlaneHabitat.unity" })
                {
                    var scene = EditorSceneManager.OpenScene(path);
                    var generator = UnityEngine.Object.FindFirstObjectByType<PlaneHabitatGenerator>();
                    Require(generator != null && UnityEngine.Object.FindFirstObjectByType<Terrain>() == null,
                        $"{path}: expected plane habitat instead of Terrain.");
                    var settings = new SerializedObject(generator);
                    Require(!settings.FindProperty("useFixedSeed").boolValue, "Saved scene must default to fresh seeds.");
                    Require(generator.trees.prefabs.Length == 3 && generator.plants.prefabs.Length > 0
                        && generator.ponds.prefabs.Length > 0, "All three populations must be assigned.");
                    foreach (var tree in generator.trees.prefabs)
                        Require(tree != null && !tree.name.Contains("Type0 01"), "Bulky tree is still assigned.");
                    settings.FindProperty("useFixedSeed").boolValue = true;
                    settings.ApplyModifiedPropertiesWithoutUndo();
                    generator.Generate();
                    var root = FindRoot(scene);
                    Vector3 first = root.GetChild(0).position;
                    int trees = 0, grass = 0, ponds = 0, interiorTrees = 0;
                    var quadrants = new bool[4];
                    float floor = generator.transform.position.y;
                    foreach (Transform item in root)
                    {
                        Vector3 local = generator.transform.InverseTransformPoint(item.position);
                        if (item.CompareTag("Obstacle"))
                        {
                            trees++;
                            if (Mathf.Abs(local.x) < 2.5f && Mathf.Abs(local.z) < 2.5f) interiorTrees++;
                            quadrants[(local.x < 0 ? 0 : 1) + (local.z < 0 ? 0 : 2)] = true;
                            Require(item.GetComponentInChildren<Collider>() != null, "Tree collider missing.");
                        }
                        else if (item.name.StartsWith("GrassPatch", StringComparison.Ordinal)) grass++;
                        else if (item.name.StartsWith("WaterPool", StringComparison.Ordinal))
                        {
                            ponds++;
                            Require(item.GetComponent<Renderer>().bounds.min.y > floor, "Pool was buried below the plane.");
                            Require(!generator.CanSpawnAt(item.position, 0.1f), "Pond does not reserve space.");
                        }
                        foreach (var renderer in item.GetComponentsInChildren<Renderer>())
                            foreach (var material in renderer.sharedMaterials)
                                Require(material != null && material.shader != null && material.shader.isSupported,
                                    "A habitat material is missing or unsupported.");
                    }
                    Require(trees > 0 && grass > 0 && ponds > 0, "A population did not spawn.");
                    Require(interiorTrees > trees / 10 && Array.TrueForAll(quadrants, value => value),
                        "Trees must cover the interior and all four quadrants.");
                    generator.Generate();
                    Require(FindRoot(scene).GetChild(0).position == first, "Saved scene fixed seed changed.");
                    settings.Update();
                    settings.FindProperty("useFixedSeed").boolValue = false;
                    settings.ApplyModifiedPropertiesWithoutUndo();
                    generator.Generate();
                    int seed = generator.LastGeneratedSeed;
                    first = FindRoot(scene).GetChild(0).position;
                    generator.Generate();
                    Require(generator.LastGeneratedSeed != seed && FindRoot(scene).GetChild(0).position != first,
                        "Saved scene random generation repeated.");
                    generator.Clear();
                    Debug.Log($"SAVED_HABITAT_VALIDATION_PASSED: {path}: {trees} trees ({interiorTrees} in center), {grass} grass patches, {ponds} visible pools; full-map coverage, fixed and fresh seeds.");
                }
            }
            finally
            {
                // Batch mode can start without a loaded scene to restore.
                if (Array.Exists(previousScenes, scene => scene.isLoaded && scene.isActive))
                    EditorSceneManager.RestoreSceneManagerSetup(previousScenes);
                else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }
        }

        private static Transform FindRoot(UnityEngine.SceneManagement.Scene scene)
        {
            // Validation identifies the most recently created root in this scene.
            var roots = scene.GetRootGameObjects();
            for (int i = roots.Length - 1; i >= 0; i--)
                if (roots[i].name == "Generated Plane Habitat") return roots[i].transform;
            throw new InvalidOperationException("Generated habitat missing.");
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
