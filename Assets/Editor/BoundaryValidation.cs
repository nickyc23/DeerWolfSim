using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DeerWolfSim.Editor
{
    public static class BoundaryValidation
    {
        private const string Pending = "DeerWolfSim.BoundaryValidation";
        private static IEnumerator<double> checks;
        private static double next, deadline;
        private static string runtimeError;

        public static void Run() => Begin("Main Scene");
        public static void RunSample() => Begin("SampleScene");

        private static void Begin(string scene)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            PlaneHabitatSetup.Validate();
            EditorSceneManager.OpenScene($"Assets/Scenes/{scene}.unity");
            SessionState.SetBool(Pending, true);
            EditorApplication.isPlaying = true;
        }

        [InitializeOnLoadMethod]
        private static void Resume()
        {
            if (!SessionState.GetBool(Pending, false)) return;
            checks = Checks();
            runtimeError = null;
            next = EditorApplication.timeSinceStartup + 3;
            deadline = next + 90;
            Application.targetFrameRate = 60;
            Application.SetStackTraceLogType(LogType.Log, StackTraceLogType.None);
            Application.logMessageReceived += Capture;
            EditorApplication.update += Tick;
        }

        private static void Capture(string message, string trace, LogType type)
        {
            if (type == LogType.Exception && trace.Contains("UnityEditor.Search.SearchDatabase")) return;
            if (type == LogType.Exception || type == LogType.Error || type == LogType.Assert) runtimeError = message;
        }

        private static void Tick()
        {
            try
            {
                Require(EditorApplication.timeSinceStartup < deadline, "Boundary checks timed out.");
                if (!EditorApplication.isPlaying || EditorApplication.timeSinceStartup < next) return;
                Require(runtimeError == null, runtimeError);
                if (checks.MoveNext()) next = EditorApplication.timeSinceStartup + checks.Current;
                else
                {
                    Debug.Log("Boundary validation passed: all eight options, grass/tree placement rules, scale, overlap, occlusion, four walls, terrain heights, edge/corner movement at 4x, bounds inheritance.");
                    Finish(0);
                }
            }
            catch (Exception error) { Debug.LogException(error); Finish(1); }
        }

        private static IEnumerator<double> Checks()
        {
            var placer = Object.FindAnyObjectByType<PlacePrefab>(FindObjectsInactive.Include);
            var habitat = Object.FindAnyObjectByType<PlaneHabitatGenerator>();
            Require(habitat != null && habitat.SpawnedCount > 0, "Main habitat failed to generate.");
            Require(habitat.GetComponentsInChildren<BoxCollider>().Length == 4, "Expected four runtime walls.");
            AnimalPlacementValidation.Check(placer, habitat);
            for (int id = 0; id < 8; id++)
            {
                GameObject animal = null;
                for (int attempt = 0; attempt < 1000 && animal == null; attempt++)
                    animal = placer.TryPlace(Prefab(id), id, 0,
                        new Ray(new Vector3(-65 + attempt % 50 * 2.6f, 100, -65 + attempt / 50 * 6.5f), Vector3.down));
                Require(animal != null, "Main Scene cannot place option " + id);
                CheckScale(animal, id);
                Require(animal.GetComponent<HabitatAnimalBounds>().boundary != null, "Placed animal has no boundary.");
                Require(placer.TryPlace(Prefab(id), id, 0, new Ray(animal.transform.position + Vector3.up * 30, Vector3.down)) == null,
                    "Ray placed through an animal.");
                animal.GetComponent<Rigidbody>().constraints = RigidbodyConstraints.FreezeAll;
            }

            // Exercise a real, elevated, sloped Unity Terrain without a PlaneHabitatGenerator.
            var data = new TerrainData { heightmapResolution = 33, size = new Vector3(64, 8, 64) };
            var heights = new float[33, 33];
            for (int z = 0; z < 33; z++) for (int x = 0; x < 33; x++) heights[z, x] = .1f + x / 80f;
            data.SetHeights(0, 0, heights);
            var terrainObject = Terrain.CreateTerrainGameObject(data);
            terrainObject.layer = LayerMask.NameToLayer("Ground");
            terrainObject.transform.position = new Vector3(1000, 17, 1000);
            var terrain = terrainObject.GetComponent<Terrain>();
            Physics.SyncTransforms();
            var animals = new List<GameObject>();
            for (int id = 0; id < 8; id++)
            {
                var ray = new Ray(new Vector3(1005 + id * 7, 100, 1032), Vector3.down);
                Require(Physics.Raycast(ray, out var hit, 200, LayerMask.GetMask("Ground")), "Terrain ray missed.");
                var animal = placer.TryPlace(Prefab(id), id, 0, hit);
                Require(animal != null, "Terrain cannot place option " + id);
                CheckScale(animal, id);
                Require(placer.TryPlace(Prefab(id), id, 0, hit) == null, "Terrain accepts overlapping animals.");
                animals.Add(animal);
            }
            var boundary = terrainObject.GetComponent<HabitatBoundary>();
            Require(boundary != null && terrainObject.GetComponentsInChildren<BoxCollider>().Length == 4, "Terrain walls missing/duplicated.");
            foreach (Vector3 direction in new[] { Vector3.left, Vector3.right, Vector3.back, Vector3.forward })
                Require(Physics.Raycast(new Vector3(1032, 22, 1032), direction, out var wallHit, 34, LayerMask.GetMask("Trees"))
                    && wallHit.collider.name.StartsWith("Habitat boundary"), "AI obstacle rays cannot see a terrain wall.");
            var obstacle = GameObject.CreatePrimitive(PrimitiveType.Cube);
            obstacle.layer = LayerMask.NameToLayer("Trees");
            obstacle.transform.position = new Vector3(1032, 30, 1050);
            Physics.SyncTransforms();
            Require(placer.TryPlace(Prefab(1), 1, 0, new Ray(new Vector3(1032, 100, 1050), Vector3.down)) == null,
                "Placement ray passed through a tree-layer obstacle.");
            Object.Destroy(obstacle);
            yield return .2;
            var controller = Object.FindAnyObjectByType<gameController>();
            controller.gameSpeed = 4;
            var directions = new[] { Vector3.left, Vector3.right, Vector3.back, Vector3.forward,
                new Vector3(-1, 0, -1), new Vector3(1, 0, -1), new Vector3(-1, 0, 1), new Vector3(1, 0, 1) };
            for (int i = 0; i < animals.Count; i++)
            {
                var animal = animals[i];
                var bounds = animal.GetComponent<HabitatAnimalBounds>();
                Vector3 outside = new Vector3(1032, 17, 1032) + directions[i] * 100;
                Vector3 start = boundary.Clamp(outside, bounds.radius + .1f);
                animal.transform.position = start;
                animal.GetComponent<Rigidbody>().position = start;
                if (animal.TryGetComponent<DeerBehavior>(out var deer))
                {
                    deer.canWander = false;
                    deer.bState = BehaviorState.Wandering;
                    deer.mState = MovementState.Running;
                    deer.targetTransform = outside;
                }
                if (animal.TryGetComponent<WolfBehavior>(out var wolf))
                {
                    wolf.canWander = false;
                    wolf.bState = BehaviorState.Wandering;
                    wolf.mState = MovementState.Running;
                    wolf.targetTransform = outside;
                }
            }
            for (int tick = 0; tick < 30; tick++)
            {
                yield return .1;
                foreach (var animal in animals)
                {
                    var bounds = animal.GetComponent<HabitatAnimalBounds>();
                    Vector3 position = animal.transform.position;
                    Require(position.x >= 1000 + bounds.radius - .01f && position.x <= 1064 - bounds.radius + .01f
                        && position.z >= 1000 + bounds.radius - .01f && position.z <= 1064 - bounds.radius + .01f
                        && Mathf.Abs(position.y - (terrain.SampleHeight(position) + 17)) < .05f,
                        "Animal escaped boundary or lost terrain height: " + animal.name);
                }
            }
            foreach (var animal in animals)
            {
                var bounds = animal.GetComponent<HabitatAnimalBounds>();
                Vector3 edgeDifference = boundary.Clamp(animal.transform.position, bounds.radius + .5f) - animal.transform.position;
                edgeDifference.y = 0;
                Require(edgeDifference.sqrMagnitude < .005f, "Animal stayed pinned to an edge instead of moving inward: " + animal.name);
            }
            // Inheritance must carry terrain bounds too, without requiring a plane generator.
            var offspring = Object.Instantiate(Prefab(3));
            offspring.transform.localScale = Vector3.one * .6f;
            HabitatAnimalBounds.Inherit(offspring, animals[0]);
            Require(offspring.GetComponent<HabitatAnimalBounds>().boundary == boundary, "Terrain inheritance lost boundary.");
            Object.Destroy(offspring);
            controller.gameSpeed = 1;
        }

        private static GameObject Prefab(int id) => AssetDatabase.LoadAssetAtPath<GameObject>(
            "Assets/Prefabs/" + (id < 4 ? (id == 2 || id == 3 ? "Deer_002" : "Deer_001") : "Wolf") + ".prefab");
        private static void CheckScale(GameObject animal, int id) => Require(Mathf.Approximately(animal.transform.localScale.x,
            id == 3 ? .6f : id == 7 ? .3f : id >= 4 ? .5f : 1), "Wrong animal scale for option " + id);
        private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
        private static void Finish(int code)
        {
            SessionState.EraseBool(Pending);
            EditorApplication.update -= Tick;
            Application.logMessageReceived -= Capture;
            EditorApplication.Exit(code);
        }
    }
}
