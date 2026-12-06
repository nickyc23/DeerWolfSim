using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DeerWolfSim.Editor
{
    public static class HabitatResourceValidation
    {
        private const string Pending = "DeerWolfSim.ResourceValidation";
        private static double readyAt;
        private static string runtimeError;

        // Batch entry point: bake only resource prefabs, then validate in the real gameplay scene.
        public static void PrepareAndRun()
        {
            HabitatResourceSetup.Configure();
            Run();
        }

        public static void Run()
        {
            CheckRecovery();
            EditorSceneManager.OpenScene("Assets/Scenes/Main Scene.unity");
            SessionState.SetBool(Pending, true);
            EditorApplication.isPlaying = true;
        }

        [InitializeOnLoadMethod]
        private static void Resume()
        {
            if (!SessionState.GetBool(Pending, false)) return;
            readyAt = EditorApplication.timeSinceStartup + 4;
            runtimeError = null;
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
            if (EditorApplication.timeSinceStartup < readyAt) return;
            try
            {
                Require(EditorApplication.isPlaying, "Could not enter Play mode.");
                Require(runtimeError == null, runtimeError);
                CheckGeneratedResources();
                CheckPrefabs();
                CheckResourcePicking();
                Require(runtimeError == null, runtimeError);
                Debug.Log("RESOURCE VALIDATION PASSED: escalating recovery, unused-day recovery, partial use, empty calls, independent histories, large time steps, pause/speed, generated resources, visual depletion/refill, pond rays and rigidbody blocking.");
                Finish(0);
            }
            catch (Exception error) { Debug.LogException(error); Finish(1); }
        }

        internal static void CheckRuntimeResources()
        {
            CheckGeneratedResources();
            CheckPrefabs();
            CheckResourcePicking();
        }

        public static void CheckRecovery()
        {
            var state = new ResourceRegrowth(100, .25);
            Require(state.Consume(100, .25) == 100 && Near(state.RegrowAt, 1.25), "First recovery must last one full day.");
            Require(state.Consume(100, .5) == 0 && Near(state.RegrowAt, 1.25), "Repeated use of empty stock extended recovery.");
            state.Advance(1.249);
            Require(state.IsDepleted, "Regrowth occurred early.");
            state.Advance(1.25);
            Require(state.Amount == 100 && state.NextRecoveryDays == 2, "Empty days incorrectly reduced the penalty.");
            state.Consume(100, 1.25);
            Require(Near(state.RegrowAt, 3.25), "Second depletion must take two days.");
            state.Consume(100, 3.25);
            Require(Near(state.RegrowAt, 6.25) && state.NextRecoveryDays == 4, "Third depletion must take three days.");
            state.Advance(7.249);
            Require(state.NextRecoveryDays == 4, "A partial available day reduced the penalty.");
            state.Advance(7.25);
            Require(state.NextRecoveryDays == 3, "One unused available day did not reduce the penalty.");
            state.Consume(25, 7.5);
            Require(state.Amount == 75 && state.NextRecoveryDays == 3 && double.IsNaN(state.RegrowAt), "Partial use depleted or escalated stock.");
            state.Advance(8.25);
            Require(state.NextRecoveryDays == 3, "Partial consumption failed to restart the rest interval.");
            state.Advance(8.5);
            Require(state.NextRecoveryDays == 2 && state.Amount == 75, "Rest should reduce delay without refilling partial stock.");
            Require(state.Consume(200, 8.5) == 75 && Near(state.RegrowAt, 10.5), "Over-consumption or recovered delay incorrect.");
            state.Advance(100);
            Require(state.Amount == 100 && state.NextRecoveryDays == 1, "Large skipped time lost regrowth/rest or fell below one day.");
            var other = new ResourceRegrowth(100, 100);
            Require(other.NextRecoveryDays == 1, "Separate resources share recovery history.");
            bool rejected = false;
            try { state.Consume(float.NaN, 100); }
            catch (ArgumentOutOfRangeException) { rejected = true; }
            Require(rejected && state.Amount == 100, "Invalid consumption corrupted stock.");

            var clock = new SimulationClock(1, 23);
            var timed = new ResourceRegrowth(1, clock.TotalDays);
            timed.Consume(1, clock.TotalDays);
            clock.Advance(0, 360);
            timed.Advance(clock.TotalDays);
            Require(timed.IsDepleted, "Pause advanced regrowth.");
            clock.Advance(180, 360);
            clock.Advance(90, 180); // Change day length halfway through the same recovery.
            timed.Advance(clock.TotalDays);
            Require(!timed.IsDepleted && timed.NextRecoveryDays == 2, "Recovery used real seconds or calendar midnight instead of elapsed days.");
            Debug.Log("Resource calendar checks passed.");
        }

        private static void CheckGeneratedResources()
        {
            var habitat = Object.FindAnyObjectByType<PlaneHabitatGenerator>();
            var cycle = Object.FindAnyObjectByType<DayNightCycle>();
            Require(habitat != null && cycle != null, "Gameplay habitat/clock missing.");
            var resources = Object.FindObjectsByType<HabitatResource>(FindObjectsSortMode.None);
            Require(resources.Any(r => r.Kind == HabitatResource.ResourceKind.Grass)
                && resources.Any(r => r.Kind == HabitatResource.ResourceKind.Water), "Generator did not create both resource kinds.");
            Require(resources.All(r => r.HasClock && r.Amount == r.Capacity), "Generated resource did not bind to the gameplay clock.");
            foreach (var pond in resources.Where(r => r.Kind == HabitatResource.ResourceKind.Water))
            {
                Require(pond.GetComponentInChildren<MeshCollider>() != null, "Generated pond lost its collider.");
                Require(!habitat.CanPlaceAnimalAt(pond.transform.position, .3f), "Animal placement allowed the pond center.");
            }
            var grass = resources.First(r => r.Kind == HabitatResource.ResourceKind.Grass);
            grass.Deplete();
            cycle.Clock.Advance(1, 1);
            grass.Refresh();
            Require(!grass.IsDepleted && grass.NextRecoveryDays == 2, "Resource did not follow the actual gameplay clock.");
        }

        private static void CheckPrefabs()
        {
            foreach (string name in new[] { "GrassPatch", "WaterPool" })
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Prefabs/Habitat/{name}.prefab");
                var instance = Object.Instantiate(prefab, new Vector3(1000, 4, 1000), Quaternion.Euler(0, 37, 0));
                try
                {
                    instance.transform.localScale = new Vector3(1.2f, .8f, .9f);
                    var resource = instance.GetComponent<HabitatResource>();
                    var clock = new SimulationClock();
                    resource.BindClock(clock);
                    var renderer = name == "GrassPatch" ? instance.GetComponent<Renderer>()
                        : instance.transform.Find("Water Surface").GetComponent<Renderer>();
                    if (name == "WaterPool")
                    {
                        RenderPond(instance, "full");
                        CheckPondCollision(instance);
                    }
                    resource.Consume(25);
                    Require(Near(resource.Amount, 75) && renderer.enabled, "Partial consumption hid or emptied a resource.");
                    if (name == "WaterPool")
                    {
                        Require(Near(renderer.transform.localScale.x, Mathf.Sqrt(.75f)), "Pond water area did not track stock.");
                        RenderPond(instance, "partial");
                    }
                    resource.Deplete();
                    Require(resource.IsDepleted && instance.activeInHierarchy && !renderer.enabled, "Empty resource must hide its visual without disabling its timer.");
                    if (name == "WaterPool")
                    {
                        Require(instance.GetComponent<Renderer>().enabled && instance.transform.Find("Dry Pond Bed").GetComponent<Renderer>().enabled,
                            "Draining removed the bank or dry bed.");
                        Require(instance.GetComponentInChildren<MeshCollider>().enabled, "Empty pond lost its obstacle.");
                        RenderPond(instance, "empty");
                    }
                    clock.Advance(.999, 1);
                    resource.Refresh();
                    Require(resource.IsDepleted, "Visual refilled too early.");
                    clock.Advance(.0011, 1);
                    resource.Refresh();
                    Require(resource.Amount == resource.Capacity && renderer.enabled, "Resource did not reappear full.");
                    if (name == "WaterPool") Require(renderer.transform.localScale == Vector3.one, "Water did not restore its original scale.");
                }
                finally { Object.DestroyImmediate(instance); }
            }
        }

        private static void CheckPondCollision(GameObject pond)
        {
            var barrier = pond.GetComponentInChildren<MeshCollider>();
            Require(barrier.convex && !barrier.isTrigger, "Pond must be a solid obstacle.");
            // Ponds have their own layer now; verify both species actually avoid it.
            foreach (string name in new[] { "Deer_001", "Deer_002", "Wolf" })
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Prefabs/{name}.prefab");
                Component behavior = name == "Wolf" ? (Component)prefab.GetComponent<WolfBehavior>() : prefab.GetComponent<DeerBehavior>();
                int mask = new SerializedObject(behavior).FindProperty("obstacleLayer").intValue;
                Require((mask & (1 << barrier.gameObject.layer)) != 0, name + " does not avoid the pond layer.");
            }
            Physics.SyncTransforms();
            Vector3 center = pond.transform.position + Vector3.up * .5f;
            for (int i = 0; i < 16; i++)
            {
                Vector3 direction = Quaternion.Euler(0, i * 22.5f, 0) * Vector3.forward;
                Require(Physics.Raycast(center + direction * 8, -direction, out RaycastHit hit, 8, 1 << barrier.gameObject.layer)
                    && hit.collider == barrier, "An animal-height approach ray passed through pond water.");
            }
            // Check the entire water triangle interior from above, after rotation/scaling.
            var water = pond.transform.Find("Water Surface").GetComponent<MeshFilter>();
            Vector3[] vertices = water.sharedMesh.vertices;
            int[] triangles = water.sharedMesh.triangles;
            for (int i = 0; i < triangles.Length; i += 3)
            {
                Vector3 local = (vertices[triangles[i]] + vertices[triangles[i + 1]] + vertices[triangles[i + 2]]) / 3;
                Vector3 point = water.transform.TransformPoint(local);
                Require(barrier.Raycast(new Ray(point + Vector3.up * 8, Vector3.down), out _, 10), "Collider missed part of the water footprint.");
            }
            Require(barrier.bounds.max.y > pond.transform.position.y + 2.3f, "Pond obstacle was not raised above water.");
            var probe = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            var previousMode = Physics.simulationMode;
            try
            {
                probe.transform.localScale = Vector3.one * .6f;
                probe.transform.position = center + Vector3.forward * 7;
                var body = probe.AddComponent<Rigidbody>();
                body.useGravity = false;
                body.constraints = RigidbodyConstraints.FreezePositionX | RigidbodyConstraints.FreezePositionY | RigidbodyConstraints.FreezeRotation;
                body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                Physics.simulationMode = SimulationMode.Script;
                Physics.SyncTransforms();
                for (int i = 0; i < 150; i++)
                {
                    body.linearVelocity = Vector3.back * 8;
                    Physics.Simulate(.02f);
                }
                Require(body.position.z > center.z + 1, "A moving rigidbody crossed the pond collider.");
            }
            finally { Physics.simulationMode = previousMode; Object.DestroyImmediate(probe); }
        }

        private static void CheckResourcePicking()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Habitat/GrassPatch.prefab");
            var grass = Object.Instantiate(prefab, new Vector3(2000, 0, 2000), Quaternion.identity);
            var cameraObject = new GameObject("Resource picker test camera");
            try
            {
                var camera = cameraObject.AddComponent<Camera>();
                camera.transform.position = grass.transform.position + new Vector3(0, 6, -6);
                camera.transform.LookAt(grass.transform.position);
                camera.orthographic = true;
                camera.orthographicSize = 8;
                var resource = grass.GetComponent<HabitatResource>();
                resource.BindClock(new SimulationClock());
                var candidates = new[] { resource };
                Require(ResourceTestOverlay.TryBounds(resource, out Bounds bounds), "Grass has no selection bounds.");
                Vector2 point = camera.WorldToScreenPoint(bounds.center);
                Require(ResourceTestOverlay.Pick(camera, point, candidates) == resource, "Could not pick collider-free grass under the pointer.");
                Require(ResourceTestOverlay.Pick(camera, new Vector2(-50, -50), candidates) == null, "Picker selected outside the Game viewport.");
                resource.Deplete();
                Require(ResourceTestOverlay.Pick(camera, point, candidates) == resource, "Depleted grass could not be reselected.");
                camera.transform.Rotate(0, 180, 0);
                Require(ResourceTestOverlay.Pick(camera, point, candidates) == null, "Picker selected grass behind the camera.");
                Debug.Log("RESOURCE PICKER PASSED: collider-free grass, viewport bounds, depleted resources, behind-camera rejection.");
            }
            finally { Object.DestroyImmediate(cameraObject); Object.DestroyImmediate(grass); }
        }

        private static void RenderPond(GameObject pond, string state)
        {
            Directory.CreateDirectory("Logs/ResourceValidation");
            var cameraObject = new GameObject("Resource preview camera");
            var target = new RenderTexture(640, 480, 24);
            var pixels = new Texture2D(640, 480, TextureFormat.RGB24, false);
            var previous = RenderTexture.active;
            try
            {
                var camera = cameraObject.AddComponent<Camera>();
                camera.transform.position = pond.transform.position + new Vector3(6, 9, -8);
                camera.transform.LookAt(pond.transform.position);
                camera.orthographic = true;
                camera.orthographicSize = 4.5f;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(.22f, .28f, .2f);
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0, 0, 640, 480), 0, 0);
                pixels.Apply();
                File.WriteAllBytes($"Logs/ResourceValidation/pond-{state}.png", pixels.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = previous;
                Object.DestroyImmediate(cameraObject);
                Object.DestroyImmediate(pixels);
                target.Release();
                Object.DestroyImmediate(target);
            }
        }

        private static bool Near(double a, double b) => Math.Abs(a - b) < .00001;
        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
        private static void Finish(int code)
        {
            SessionState.SetBool(Pending, false);
            EditorApplication.update -= Tick;
            Application.logMessageReceived -= Capture;
            EditorApplication.Exit(code);
        }
    }
}
