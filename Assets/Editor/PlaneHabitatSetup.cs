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
            generator.trees.prefabs = new[] {
                AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Forest/ObstacleTree_Type0.prefab"),
                AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Forest/ObstacleTree_Type4.prefab") };
            generator.plants.prefabs = new[] {
                AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Silver_Cats/Hand_Painted_Nature_Kit_LITE/Prefabs/Fern.prefab"),
                AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Silver_Cats/Hand_Painted_Nature_Kit_LITE/Prefabs/Plantain.prefab") };
            Selection.activeGameObject = plane;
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
                Require(Mathf.Abs(FindRoot(plane.scene).GetChild(0).GetComponent<Renderer>().bounds.max.y - 8) < 0.001f, "Pond top is not flush.");
                Debug.Log("Plane habitat validation passed: scaled/rotated bounds, density, grounding, spacing, seed, reservations, edges, existing colliders, zero density, flush ponds.");
            }
            finally
            {
                if (generator != null) generator.Clear();
                UnityEngine.Object.DestroyImmediate(plane);
                UnityEngine.Object.DestroyImmediate(prefab);
                UnityEngine.Object.DestroyImmediate(grass);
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
