using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DeerWolfSim.Editor
{
    // Batch-only validation of the merged gameplay scene; never saves test objects or state.
    public static class MainSaveIntegrationValidation
    {
        private const string Pending = "DeerWolfSim.MainSaveIntegrationValidation";
        private static IEnumerator<double> checks;
        private static double next, deadline;
        private static string runtimeError;

        public static void OpenMainScene() => EditorSceneManager.OpenScene("Assets/Scenes/Main Scene.unity");

        public static void Run() => Begin("Main Scene");
        public static void RunSample() => Begin("SampleScene");

        private static void Begin(string scene)
        {
            DayNightValidation.CheckClock();
            HabitatResourceValidation.CheckRecovery();
            EditorSceneManager.OpenScene($"Assets/Scenes/{scene}.unity");
            SessionState.SetString(Pending, scene);
            EditorApplication.isPlaying = true;
        }

        [InitializeOnLoadMethod]
        private static void Resume()
        {
            if (string.IsNullOrEmpty(SessionState.GetString(Pending, ""))) return;
            checks = Checks();
            next = EditorApplication.timeSinceStartup + 4;
            deadline = next + 150;
            runtimeError = null;
            Application.targetFrameRate = 60;
            Application.SetStackTraceLogType(LogType.Log, StackTraceLogType.None);
            Application.logMessageReceived += Capture;
            EditorApplication.update += Tick;
        }

        private static void Capture(string message, string trace, LogType type)
        {
            if (type == LogType.Exception && trace.Contains("UnityEditor.Search.SearchDatabase")) return;
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) runtimeError = message;
        }

        private static void Tick()
        {
            try
            {
                Require(EditorApplication.timeSinceStartup < deadline, "Merged scene validation timed out.");
                if (EditorApplication.timeSinceStartup < next) return;
                Require(EditorApplication.isPlaying, "Could not enter Play mode.");
                Require(runtimeError == null, runtimeError);
                if (checks.MoveNext()) next = EditorApplication.timeSinceStartup + checks.Current;
                else
                {
                    Debug.Log("MAINSAVE INTEGRATION PASSED: " + SessionState.GetString(Pending, "")
                        + "; partner walls only, physical boundary collisions, eight placement options/scales, overlap/pond rejection, camera follow (Main), hungry-wolf kill, resource recovery/picking, day/night audio and placement sounds.");
                    Finish(0);
                }
            }
            catch (Exception error) { Debug.LogException(error); Finish(1); }
        }

        private static IEnumerator<double> Checks()
        {
            CheckWalls();
            var habitat = Object.FindAnyObjectByType<PlaneHabitatGenerator>();
            var controller = Object.FindAnyObjectByType<gameController>();
            var placer = Object.FindAnyObjectByType<PlacePrefab>(FindObjectsInactive.Include);
            Require(habitat != null && controller != null && placer != null, "Gameplay components missing.");
            AnimalPlacementValidation.Check(placer, habitat);
            var placed = new List<GameObject>();
            for (int id = 0; id < 8; id++)
            {
                string name = id < 4 ? (id == 2 || id == 3 ? "Deer_002" : "Deer_001") : "Wolf";
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Prefabs/{name}.prefab");
                GameObject animal = null;
                Bounds ground = habitat.GetComponent<Renderer>().bounds;
                for (int attempt = 0; attempt < 900 && animal == null; attempt++)
                {
                    Vector3 point = new Vector3(Mathf.Lerp(ground.min.x + 3, ground.max.x - 3, (attempt % 30) / 29f),
                        ground.max.y + 30, Mathf.Lerp(ground.min.z + 3, ground.max.z - 3, (attempt / 30) / 29f));
                    animal = placer.TryPlace(prefab, id, 0, new Ray(point, Vector3.down));
                }
                Require(animal != null, "Could not place option " + id);
                placed.Add(animal);
                Require(Mathf.Approximately(animal.transform.localScale.x,
                    id == 3 ? .6f : id == 7 ? .3f : id >= 4 ? .5f : 1), "Partner stats-driven scale was lost for option " + id);
                animal.GetComponent<Rigidbody>().constraints = RigidbodyConstraints.FreezeAll;
                Require(placer.TryPlace(prefab, id, 0, new Ray(animal.transform.position + Vector3.up * 30, Vector3.down)) == null,
                    "Placement overlaps an animal.");
            }
            yield return .2;
            Require(Object.FindObjectsByType<MonoBehaviour>().All(b => b.GetType().Name != "HabitatAnimalBounds" && b.GetType().Name != "HabitatBoundary"),
                "Legacy clamping/walls were attached during placement.");
            if (SessionState.GetString(Pending, "") == "Main Scene")
            {
                var camera = Object.FindAnyObjectByType<CameraController>();
                Require(camera != null && Camera.main.transform.parent == camera.transform, "Partner's camera pivot/binding was lost.");
                Require(Camera.main.GetComponent<HabitatCamera>() == null, "Old and new camera controls are both active.");
                controller.selectedCreature = placed[0];
                controller.selectedStats = placed[0].GetComponent<animalStats>();
                controller.creatureSelected = true;
                yield return 2;
                Vector3 delta = camera.transform.position - placed[0].transform.position;
                delta.y = 0;
                Require(delta.magnitude < .6f && Camera.main.transform.localPosition.z > -12,
                    "Camera did not follow/zoom to the selected animal.");
                controller.DeselectCreature();
            }
            foreach (var animal in placed) Object.Destroy(animal);
            yield return .1;

            // Exercise partner hunting with frozen test animals away from the generated habitat.
            var deer = Spawn("Deer_001", 1, new Vector3(5000, 0, 5000), controller);
            var wolf = Spawn("Wolf", 4, new Vector3(5001, 0, 5000), controller);
            wolf.hunger = 60;
            yield return .5;
            Require(deer.isDead, "A hungry wolf no longer kills adjacent prey.");
            Object.Destroy(deer.gameObject);
            Object.Destroy(wolf.gameObject);
            yield return .1;

            HabitatResourceValidation.CheckRuntimeResources();
            yield return .1;
            // Share the existing real Play-mode checks, not a separate mock audio path.
            var audio = AudioValidation.Checks();
            while (audio.MoveNext()) yield return audio.Current;
        }

        public static void CheckWalls()
        {
            var boundary = Object.FindAnyObjectByType<GenerateBoundary>();
            Require(boundary != null, "Partner GenerateBoundary component is missing.");
            int layer = LayerMask.NameToLayer("Boundary");
            var walls = boundary.GetComponentsInChildren<Collider>().Where(c => c.gameObject.layer == layer).ToArray();
            Require(walls.Length == 4, "Expected exactly four partner boundary walls.");
            Require(Object.FindObjectsByType<MonoBehaviour>().All(b => b.GetType().Name != "HabitatBoundary" && b.GetType().Name != "HabitatAnimalBounds"),
                "Legacy boundary system is active.");
            var previousMode = Physics.simulationMode;
            try
            {
                Physics.simulationMode = SimulationMode.Script;
                foreach (var wall in walls)
                {
                    Require(wall.enabled && !wall.isTrigger, "Boundary wall is not solid.");
                    Vector3 outward = wall.bounds.center - boundary.transform.position;
                    outward.y = 0;
                    outward.Normalize();
                    Vector3 center = wall.bounds.center;
                    center.y = boundary.transform.position.y + .6f;
                    Require(wall.Raycast(new Ray(center - outward * 2, outward), out _, 4), "Wall missed an animal-height approach ray.");
                    var probe = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    try
                    {
                        probe.transform.localScale = Vector3.one * .6f;
                        probe.transform.position = center - outward * 2;
                        var body = probe.AddComponent<Rigidbody>();
                        body.useGravity = false;
                        body.constraints = RigidbodyConstraints.FreezePositionY | RigidbodyConstraints.FreezeRotation;
                        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                        Physics.SyncTransforms();
                        for (int i = 0; i < 40; i++)
                        {
                            body.linearVelocity = outward * 8;
                            Physics.Simulate(.02f);
                        }
                        Require(Vector3.Dot(body.position - center, outward) < .1f, "A moving body crossed a partner wall.");
                    }
                    finally { Object.DestroyImmediate(probe); }
                }
            }
            finally { Physics.simulationMode = previousMode; }
            Debug.Log("Partner boundary checks passed: exactly four walls, solid raycasts/collisions, no legacy clamping.");
        }

        private static animalStats Spawn(string name, int id, Vector3 position, gameController controller)
        {
            var animal = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Prefabs/{name}.prefab"), position, Quaternion.identity);
            var stats = animal.GetComponent<animalStats>();
            stats.Initialize(controller);
            stats.setStats(id);
            animal.transform.localScale = Vector3.one * stats.scale;
            animal.GetComponent<Rigidbody>().constraints = RigidbodyConstraints.FreezeAll;
            if (animal.TryGetComponent<DeerBehavior>(out var deer)) deer.canWander = false;
            if (animal.TryGetComponent<WolfBehavior>(out var wolf)) wolf.canWander = false;
            return stats;
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
        private static void Finish(int code)
        {
            SessionState.EraseString(Pending);
            EditorApplication.update -= Tick;
            Application.logMessageReceived -= Capture;
            EditorApplication.Exit(code);
        }
    }
}
