using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DeerWolfSim.Editor
{
    public static class AnimalValidation
    {
        private const string Pending = "DeerWolfSim.AnimalValidation";
        private static int stage;
        private static double next;
        private static double deadline;
        private static readonly List<GameObject> animals = new List<GameObject>();
        private static string runtimeError;

        public static void RenderAndRun()
        {
            RenderPreviews();
            RunPlayChecks();
        }

        public static void RenderPreviews()
        {
            Directory.CreateDirectory("Logs/AnimalValidation");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientLight = new Color(.65f, .65f, .65f);
            var light = new GameObject("Preview Light").AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.4f;
            light.transform.rotation = Quaternion.Euler(45, -35, 0);
            var camera = new GameObject("Preview Camera").AddComponent<Camera>();
            camera.transform.position = new Vector3(3.4f, 1.8f, 3.2f);
            camera.transform.LookAt(new Vector3(0, .75f, .15f));
            camera.orthographic = true;
            camera.orthographicSize = 1.45f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.24f, .28f, .3f);
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            material.color = new Color(.3f, .38f, .28f);
            floor.GetComponent<Renderer>().sharedMaterial = material;
            foreach (string name in new[] { "Deer_001", "Deer_002" })
            {
                var instance = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Prefabs/{name}.prefab"));
                instance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                var animator = instance.GetComponentInChildren<Animator>();
                foreach (string action in new[] { "Idle", "Eat", "Die" })
                {
                    var clip = action == "Idle" ? animator.runtimeAnimatorController.animationClips.First(c => c.name.ToLowerInvariant().Contains("idle"))
                        : AssetDatabase.LoadAssetAtPath<AnimationClip>($"Assets/Animations/{name}_{action}.anim");
                    clip.SampleAnimation(animator.gameObject, action == "Die" ? clip.length : 0);
                    var head = instance.GetComponentsInChildren<Transform>().Single(t => t.name == "scull");
                    Debug.Log($"Preview {name} {action}: skull height {head.position.y:F3}");
                    if (action == "Eat") Require(head.position.y < .65f && head.position.y > .05f, "Eating must lower the head near the ground.");
                    var snapshots = new List<GameObject>();
                    foreach (var skin in instance.GetComponentsInChildren<SkinnedMeshRenderer>())
                    {
                        var mesh = Object.Instantiate(skin.sharedMesh);
                        mesh.vertices = AnimalSceneSetup.PosedWorldVertices(skin);
                        mesh.RecalculateNormals();
                        mesh.RecalculateBounds();
                        var snapshot = new GameObject("Pose", typeof(MeshFilter), typeof(MeshRenderer));
                        snapshot.GetComponent<MeshFilter>().sharedMesh = mesh;
                        snapshot.GetComponent<MeshRenderer>().sharedMaterials = skin.sharedMaterials;
                        snapshots.Add(snapshot);
                        skin.enabled = false;
                    }
                    SaveImage(camera, $"Logs/AnimalValidation/{name}_{action}.png");
                    foreach (var snapshot in snapshots)
                    {
                        Object.DestroyImmediate(snapshot.GetComponent<MeshFilter>().sharedMesh);
                        Object.DestroyImmediate(snapshot);
                    }
                }
                Object.DestroyImmediate(instance);
            }
            Object.DestroyImmediate(material);
        }

        private static void SaveImage(Camera camera, string path)
        {
            var target = new RenderTexture(960, 720, 24);
            camera.targetTexture = target;
            camera.Render();
            var previous = RenderTexture.active;
            RenderTexture.active = target;
            var texture = new Texture2D(960, 720, TextureFormat.RGB24, false);
            texture.ReadPixels(new Rect(0, 0, 960, 720), 0, 0);
            texture.Apply();
            File.WriteAllBytes(path, texture.EncodeToPNG());
            camera.targetTexture = null;
            RenderTexture.active = previous;
            Object.DestroyImmediate(texture);
            target.Release();
            Object.DestroyImmediate(target);
        }

        public static void RunPlayChecks()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
            SessionState.SetBool(Pending, true);
            EditorApplication.isPlaying = true;
        }

        [InitializeOnLoadMethod]
        private static void Resume()
        {
            if (!SessionState.GetBool(Pending, false)) return;
            Application.targetFrameRate = 60;
            Application.SetStackTraceLogType(LogType.Log, StackTraceLogType.None);
            stage = 0;
            next = EditorApplication.timeSinceStartup + 3;
            deadline = EditorApplication.timeSinceStartup + 90;
            runtimeError = null;
            animals.Clear();
            Application.logMessageReceived += CaptureError;
            EditorApplication.update += Tick;
        }

        private static void CaptureError(string message, string trace, LogType type)
        {
            if (type == LogType.Exception && trace.Contains("UnityEditor.Search.SearchDatabase"))
            {
                Debug.LogWarning("Validation: ignored Unity editor search-index exception (not a game script).");
                return;
            }
            if (type == LogType.Exception || type == LogType.Assert) runtimeError = message;
        }

        private static void Tick()
        {
            try
            {
                Require(EditorApplication.timeSinceStartup < deadline, "Play validation timed out.");
                if (!EditorApplication.isPlaying || EditorApplication.timeSinceStartup < next) return;
                Require(runtimeError == null, runtimeError);
                var habitat = Object.FindAnyObjectByType<PlaneHabitatGenerator>();
                if (stage == 0)
                {
                    Require(habitat.SpawnedCount > 0, "Habitat did not generate.");
                    var placer = Object.FindAnyObjectByType<PlacePrefab>(FindObjectsInactive.Include);
                    var tab = Object.FindAnyObjectByType<tabPage>();
                    tab.screenOut = true;
                    for (int id = 0; id < 8; id++)
                    {
                        string name = id < 4 ? (id == 2 || id == 3 ? "Deer_002" : "Deer_001") : "Wolf";
                        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Prefabs/{name}.prefab");
                        GameObject placed = null;
                        for (int attempt = 0; attempt < 500 && placed == null; attempt++)
                        {
                            // Keep wolves away from the deer while testing eating.
                            var position = habitat.transform.position + new Vector3(id < 4 ? -60 + id * 12 : 30 + (id - 4) * 12, 50, -70 + attempt % 100 * 1.4f);
                            if (!Physics.Raycast(position, Vector3.down, out var hit, 100, LayerMask.GetMask("Ground"))) continue;
                            placed = placer.TryPlace(prefab, id, 0, hit);
                            if (placed != null)
                            {
                                Physics.SyncTransforms();
                                Require(placer.TryPlace(prefab, id, 0, hit) == null, "Animals may not overlap when placed.");
                            }
                        }
                        Require(placed != null, $"Could not place animal option {id}.");
                        animals.Add(placed);
                        float expected = id == 3 ? .6f : id == 7 ? .3f : id >= 4 ? .5f : 1;
                        Require(Mathf.Approximately(placed.transform.localScale.x, expected), "Incorrect animal scale.");
                        Require(Mathf.Abs(placed.transform.position.y - habitat.transform.position.y) < .01f, "Animal not on habitat ground.");
                    }
                    next = EditorApplication.timeSinceStartup + 1;
                }
                else if (stage == 1)
                {
                    var placer = Object.FindAnyObjectByType<PlacePrefab>(FindObjectsInactive.Include);
                    Require(placer.gameObject.activeInHierarchy, "Animal panel did not enable placement.");
                    foreach (var animal in animals.Take(4)) animal.GetComponent<DeerBehavior>().StartEating();
                    next = EditorApplication.timeSinceStartup + 1;
                }
                else if (stage == 2)
                {
                    foreach (var animal in animals.Take(4))
                    {
                        Require(animal.GetComponentInChildren<Animator>().GetCurrentAnimatorStateInfo(0).IsName("Eating"), "Deer failed to enter Eating.");
                        var head = animal.GetComponentsInChildren<Transform>().Single(t => t.name == "scull");
                        Require(head.position.y - animal.transform.position.y < .65f * animal.transform.localScale.x, "Eating did not lower the animated skeleton.");
                        Require(animal.GetComponent<Rigidbody>().linearVelocity.sqrMagnitude < .001f, "Eating deer moved.");
                    }
                    var deer = animals[1].GetComponent<DeerBehavior>();
                    SaveSampleView();
                    deer.stopEating();
                    deer.bState = BehaviorState.Wandering;
                    deer.mState = MovementState.Walking;
                    deer.targetTransform = deer.transform.position + Vector3.forward * 6;
                    next = EditorApplication.timeSinceStartup + .75;
                }
                else if (stage == 3)
                {
                    Require(animals[1].GetComponentInChildren<Animator>().GetCurrentAnimatorStateInfo(0).IsName("Walking"), "Deer did not resume walking after eating.");
                    foreach (var animal in animals.Take(4)) animal.GetComponent<DeerBehavior>().Die();
                    next = EditorApplication.timeSinceStartup + 3;
                }
                else if (stage == 4)
                {
                    Require(animals.Take(4).All(animal => animal == null), "Dead deer must be replaced after their animation.");
                    var corpses = Object.FindObjectsByType<HabitatResource>(FindObjectsSortMode.None)
                        .Where(resource => resource.Kind == HabitatResource.ResourceKind.Meat).ToArray();
                    Require(corpses.Length >= 4, "Expected a corpse for each dead deer.");
                    foreach (var corpse in corpses)
                    {
                        Require(corpse.GetComponent<animalStats>() == null && !corpse.CanRegrow,
                            "Corpses must have no animal stats or regrowth.");
                        var animator = corpse.GetComponentInChildren<Animator>();
                        Require(Mathf.Approximately(animator.GetFloat("CorpseFrame"), .99f), "Corpse death pose is not locked.");
                    }
                    next = EditorApplication.timeSinceStartup + .25;
                }
                else
                {
                    MainSaveIntegrationValidation.CheckWalls();
                    Debug.Log("Play validation passed: eight spawn options, placement spacing, elevated ground, panel activation, eating, resume walking, death from walking/eating, held death pose, habitat boundary.");
                    Finish(0);
                    return;
                }
                stage++;
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                Finish(1);
            }
        }

        private static void Finish(int code)
        {
            SessionState.SetBool(Pending, false);
            EditorApplication.update -= Tick;
            Application.logMessageReceived -= CaptureError;
            EditorApplication.Exit(code);
        }

        private static void SaveSampleView()
        {
            var canvas = Object.FindAnyObjectByType<Canvas>();
            var camera = Camera.main;
            var oldMode = canvas.renderMode;
            var oldCamera = canvas.worldCamera;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = 1;
            Canvas.ForceUpdateCanvases();
            SaveImage(camera, "Logs/AnimalValidation/SampleSceneControls.png");
            canvas.renderMode = oldMode;
            canvas.worldCamera = oldCamera;
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
