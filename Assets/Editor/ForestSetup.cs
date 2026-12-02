using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DeerWolfSim.Editor
{
    public static class ForestSetup
    {
        // Explicit menu command; never changes scenes automatically on import.
        [MenuItem("Tools/Deer Wolf Sim/Set Up Forest Obstacles")]
        public static void Configure()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Stop Play Mode before running forest setup.");
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
            Require(UnityEngine.Object.FindFirstObjectByType<Terrain>() != null,
                "SampleScene now uses a plane habitat. Use Tools > Deer Wolf Sim > Use Plane Habitat in Sample Scene instead.");
            var tags = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var list = tags.FindProperty("tags");
            bool found = false;
            for (int i = 0; i < list.arraySize; i++) found |= list.GetArrayElementAtIndex(i).stringValue == "Obstacle";
            if (!found)
            {
                list.InsertArrayElementAtIndex(list.arraySize);
                list.GetArrayElementAtIndex(list.arraySize - 1).stringValue = "Obstacle";
                tags.ApplyModifiedPropertiesWithoutUndo();
            }
            if (!AssetDatabase.IsValidFolder("Assets/Prefabs/Forest")) AssetDatabase.CreateFolder("Assets/Prefabs", "Forest");
            var prefabs = new List<GameObject>();
            foreach (string type in new[] { "0", "3", "4", "5" })
            {
                string destination = $"Assets/Prefabs/Forest/ObstacleTree_Type{type}.prefab";
                var existing = AssetDatabase.LoadAssetAtPath<GameObject>(destination);
                if (existing != null) { prefabs.Add(existing); continue; }
                var source = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/BrokenVector/LowPolyTreePack/Prefabs/Tree Type{type} 01.prefab");
                var instance = UnityEngine.Object.Instantiate(source);
                instance.name = $"ObstacleTree_Type{type}";
                instance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                foreach (Transform child in instance.GetComponentsInChildren<Transform>(true)) child.gameObject.tag = "Obstacle";
                foreach (var mesh in instance.GetComponentsInChildren<MeshFilter>())
                    if (mesh.sharedMesh != null) mesh.gameObject.AddComponent<MeshCollider>().sharedMesh = mesh.sharedMesh;
                prefabs.Add(PrefabUtility.SaveAsPrefabAsset(instance, destination));
                UnityEngine.Object.DestroyImmediate(instance);
            }
            var manager = GameObject.Find("Environment");
            var generator = manager.GetComponent<ForestGenerator>();
            if (generator == null) generator = manager.AddComponent<ForestGenerator>();
            var config = new SerializedObject(generator);
            config.FindProperty("terrain").objectReferenceValue = GameObject.Find("HabitatTerrain").GetComponent<Terrain>();
            config.FindProperty("waterSource").objectReferenceValue = GameObject.Find("WateringHole").transform;
            var choices = config.FindProperty("treePrefabs");
            choices.arraySize = prefabs.Count;
            for (int i = 0; i < prefabs.Count; i++) choices.GetArrayElementAtIndex(i).objectReferenceValue = prefabs[i];
            config.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Validate();
        }

        [MenuItem("Tools/Deer Wolf Sim/Validate Forest Obstacles")]
        public static void Validate()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Stop Play Mode before running forest validation.");
            var sceneGenerator = UnityEngine.Object.FindFirstObjectByType<ForestGenerator>();
            if (sceneGenerator != null)
            {
                var sceneSettings = new SerializedObject(sceneGenerator);
                var sceneTerrain = (Terrain)sceneSettings.FindProperty("terrain").objectReferenceValue;
                var savedData = sceneTerrain.terrainData;
                try
                {
                    sceneGenerator.Rebuild();
                    if (sceneSettings.FindProperty("usePaintedLayout").boolValue)
                        Require(sceneGenerator.SpawnedTreeCount == savedData.treeInstanceCount, "Scene tree count changed.");
                    foreach (Transform tree in GameObject.Find("Forest Obstacles").transform)
                    {
                        Require(tree.CompareTag("Obstacle"), "Scene tree tag missing.");
                        bool solid = false;
                        foreach (var shape in tree.GetComponentsInChildren<Collider>())
                        {
                            Require(shape.CompareTag("Obstacle"), "Scene collider tag missing.");
                            solid |= shape.enabled && !shape.isTrigger;
                        }
                        Require(solid, "Scene tree collider missing.");
                    }
                    Debug.Log($"Scene forest verified: {sceneGenerator.SpawnedTreeCount} tagged, collidable trees.");
                }
                finally { sceneGenerator.Restore(); }
                Require(sceneTerrain.terrainData == savedData, "Scene terrain was not restored.");
            }
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Forest/ObstacleTree_Type4.prefab");
            Require(prefab != null && prefab.CompareTag("Obstacle") && prefab.GetComponent<Collider>() != null, "Prefab collider/tag missing.");
            var data = new TerrainData { heightmapResolution = 33, size = new Vector3(64, 20, 64) };
            data.treePrototypes = new[] { new TreePrototype { prefab = prefab } };
            data.SetTreeInstances(new[] { new TreeInstance { prototypeIndex = 0, position = new Vector3(0.1f, 0, 0.2f), widthScale = 1, heightScale = 1, color = Color.white, lightmapColor = Color.white } }, false);
            var terrainObject = Terrain.CreateTerrainGameObject(data);
            terrainObject.transform.position = new Vector3(2000, 7, 2000);
            var terrain = terrainObject.GetComponent<Terrain>();
            var manager = new GameObject("Forest validation");
            var pond = GameObject.CreatePrimitive(PrimitiveType.Cube);
            pond.transform.position = new Vector3(2005, 7, 2032);
            pond.transform.localScale = new Vector3(10, 2, 20);
            var generator = manager.AddComponent<ForestGenerator>();
            try
            {
                var settings = new SerializedObject(generator);
                settings.FindProperty("terrain").objectReferenceValue = terrain;
                settings.FindProperty("waterSource").objectReferenceValue = pond.transform;
                var choices = settings.FindProperty("treePrefabs");
                choices.arraySize = 1;
                choices.GetArrayElementAtIndex(0).objectReferenceValue = prefab;
                settings.ApplyModifiedPropertiesWithoutUndo();
                generator.Rebuild();
                Require(generator.SpawnedTreeCount == 1, "Painted tree was lost.");
                var root = GameObject.Find("Forest Obstacles");
                Require(Vector3.Distance(root.transform.GetChild(0).position, new Vector3(2006.4f, 7, 2012.8f)) < 0.001f, "Painted position changed.");
                Require(data.treeInstanceCount == 1 && terrain.terrainData.treeInstanceCount == 0, "Original tree data changed or duplicate native trees remain.");
                generator.Restore();
                Require(terrain.terrainData == data && terrainObject.GetComponent<TerrainCollider>().terrainData == data, "Terrain restoration failed.");
                settings.Update();
                settings.FindProperty("usePaintedLayout").boolValue = false;
                settings.FindProperty("treesPer100SquareMeters").floatValue = 1;
                settings.ApplyModifiedPropertiesWithoutUndo();
                generator.Rebuild();
                int count = generator.SpawnedTreeCount;
                Require(count == 24, "Unexpected density target.");
                root = GameObject.Find("Forest Obstacles");
                var positions = new List<Vector3>();
                foreach (Transform tree in root.transform)
                {
                    Require(tree.CompareTag("Obstacle"), "Tree not tagged.");
                    Require(tree.GetComponent<Collider>() != null, "Tree not collidable.");
                    Require(Mathf.Abs(tree.position.y - 7) < 0.001f, "Terrain height offset lost.");
                    Require(!(tree.position.x >= 1995 && tree.position.x <= 2015 && tree.position.z >= 2017 && tree.position.z <= 2047), "Tree spawned in water clearance.");
                    foreach (Vector3 previous in positions) Require(Vector3.Distance(previous, tree.position) >= 3.999f, "Tree spacing violated.");
                    positions.Add(tree.position);
                }
                var collider = root.transform.GetChild(0).GetComponent<Collider>();
                Bounds bounds = collider.bounds;
                Require(collider.Raycast(new Ray(bounds.center + Vector3.up * (bounds.extents.y + 2), Vector3.down), out _, bounds.size.y + 4), "Tree collider raycast failed.");
                generator.Rebuild();
                root = GameObject.Find("Forest Obstacles");
                Require(generator.SpawnedTreeCount == count, "Seed changed tree count.");
                for (int i = 0; i < count; i++) Require(root.transform.GetChild(i).position == positions[i], "Seed is not deterministic.");
                settings.Update();
                settings.FindProperty("treesPer100SquareMeters").floatValue = 0;
                settings.ApplyModifiedPropertiesWithoutUndo();
                generator.Rebuild();
                Require(generator.SpawnedTreeCount == 0, "Zero density should produce no trees.");
                Debug.Log("FOREST_VALIDATION_PASSED: painted preservation, terrain restoration, density, spacing, pond exclusion, tags, collision, deterministic seed, zero density.");
            }
            finally
            {
                generator.Restore();
                UnityEngine.Object.DestroyImmediate(manager);
                UnityEngine.Object.DestroyImmediate(terrainObject);
                UnityEngine.Object.DestroyImmediate(pond);
                UnityEngine.Object.DestroyImmediate(data);
            }
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
