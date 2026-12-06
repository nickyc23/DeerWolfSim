using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace DeerWolfSim.Editor
{
    public static class ConsumptionValidation
    {
        const string Pending = "DeerWolfSim.ConsumptionValidation";
        static readonly string[] CorpseNames = { "MaleDeer", "FemaleDeer", "MaleWolf", "FemaleWolf" };
        static IEnumerator<double> checks;
        static double next, deadline;
        static string failure;
        static gameController controller;
        static DayNightCycle cycle;
        static int slot;

        // Explicit maintenance command; tests below never save prefab or scene changes.
        public static void RepairCorpseColliders()
        {
            foreach (string name in CorpseNames)
            {
                string path = "Assets/Prefabs/Corpses/" + name + "Corpse.prefab";
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    foreach (var shape in root.GetComponentsInChildren<MeshCollider>(true))
                        if (shape.sharedMesh == null) Object.DestroyImmediate(shape);
                    var animator = root.GetComponentInChildren<Animator>();
                    animator.Rebind();
                    animator.Update(0);
                    Bounds bounds = default;
                    bool first = true;
                    foreach (var renderer in root.GetComponentsInChildren<Renderer>())
                    {
                        // Renderer bounds already account for imported rig scale (the female deer
                        // uses a different FBX scale). Convert all corners to the collider's space.
                        var world = renderer.bounds;
                        for (int corner = 0; corner < 8; corner++)
                        {
                            var offset = Vector3.Scale(world.extents, new Vector3(
                                (corner & 1) == 0 ? -1 : 1, (corner & 2) == 0 ? -1 : 1, (corner & 4) == 0 ? -1 : 1));
                            var point = root.transform.InverseTransformPoint(world.center + offset);
                            if (first) { bounds = new Bounds(point, Vector3.zero); first = false; }
                            else bounds.Encapsulate(point);
                        }
                    }
                    Require(!first, "No corpse geometry to fit collider: " + name);
                    var box = root.GetComponent<BoxCollider>();
                    if (box == null) box = root.AddComponent<BoxCollider>();
                    box.center = bounds.center;
                    box.size = Vector3.Max(bounds.size, Vector3.one * .1f);
                    foreach (var child in root.GetComponentsInChildren<Transform>(true))
                        child.gameObject.layer = LayerMask.NameToLayer("Corpse");
                    // Restore the prefab's bind transforms; the runtime controller supplies the pose.
                    animator.Rebind();
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                    Debug.Log("Fitted corpse collider: " + name + " " + box.center + " / " + box.size);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
        }

        public static void Run()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SessionState.SetBool(Pending, true);
            EditorApplication.isPlaying = true;
        }
        public static void RunEditorSpeed()
        {
            SessionState.SetBool(Pending + ".SpeedOnly", true);
            Run();
        }
        public static void Build()
        {
            var scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray();
            Require(scenes.Contains("Assets/Scenes/Main Scene.unity"), "Main Scene is missing from build settings.");
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                scenes = scenes,
                locationPathName = "Logs/MergedMainBuild/DeerWolfSim.exe",
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.Development
            });
            Debug.Log($"MERGED MAIN BUILD: {report.summary.result}; errors={report.summary.totalErrors}; warnings={report.summary.totalWarnings}");
            EditorApplication.Exit(report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded ? 0 : 1);
        }
        [InitializeOnLoadMethod] static void Resume()
        {
            if (!SessionState.GetBool(Pending, false)) return;
            failure = null;
            Application.targetFrameRate = 60;
            checks = SessionState.GetBool(Pending + ".SpeedOnly", false) ? SpeedChecks() : Checks();
            next = EditorApplication.timeSinceStartup + 2;
            deadline = next + 120;
            Application.logMessageReceived += Capture;
            EditorApplication.update += Tick;
        }
        static void Capture(string message, string trace, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
                failure = message + "\n" + trace;
        }
        static void Tick()
        {
            if (!EditorApplication.isPlaying || EditorApplication.timeSinceStartup < next) return;
            try
            {
                Require(failure == null, failure);
                Require(EditorApplication.timeSinceStartup < deadline, "Consumption checks timed out.");
                if (checks.MoveNext()) { next = EditorApplication.timeSinceStartup + checks.Current; return; }
                Debug.Log(SessionState.GetBool(Pending + ".SpeedOnly", false)
                    ? "EDITOR SPEED VALIDATION PASSED: global 1x/2x/3x, calendar and hunger scaling, coroutine timing, reset, drag blocking, no player speed button."
                    : "CONSUMPTION VALIDATION PASSED: corpse removal, shared meals, hunting, missing food/water, calendar binding, UI callbacks, both gameplay scenes; no runtime errors.");
                Finish(0);
            }
            catch (Exception error) { Debug.LogException(error); Finish(1); }
        }
        static void Finish(int code)
        {
            SessionState.EraseBool(Pending);
            SessionState.EraseBool(Pending + ".SpeedOnly");
            EditorApplication.update -= Tick;
            Application.logMessageReceived -= Capture;
            EditorApplication.Exit(code);
        }
        static void Require(bool ok, string message) { if (!ok) throw new InvalidOperationException(message); }
        static IEnumerator WaitForSimulationSecond(Action completed)
        {
            yield return new WaitForSeconds(1);
            completed();
        }
        static IEnumerator<double> SpeedChecks()
        {
            controller = new GameObject("Speed test controller").AddComponent<gameController>();
            var host = new GameObject("Speed test calendar"); host.SetActive(false);
            cycle = host.AddComponent<DayNightCycle>();
            var settings = ScriptableObject.CreateInstance<DayNightSettings>();
            var serialized = new SerializedObject(cycle);
            serialized.FindProperty("settings").objectReferenceValue = settings;
            serialized.ApplyModifiedPropertiesWithoutUndo(); host.SetActive(true);
            var overlay = new GameObject("Speed test overlay").AddComponent<ResourceTestOverlay>();
            var animal = new GameObject("Metabolism probe").AddComponent<animalStats>();
            animal.Initialize(controller, cycle); animal.setStats(5);
            yield return .2;
            Require(cycle.GetComponentsInChildren<UnityEngine.UI.Button>(true).Length == 0, "Player speed control still exists.");
            foreach (float speed in new[] { 1f, 2f, 3f })
            {
                overlay.SetSimulationSpeed(speed);
                yield return .1;
                Require(controller.gameSpeed == speed && Time.timeScale == speed, "Controller did not apply global simulation speed.");
                float startTime = Time.time, realTime = Time.realtimeSinceStartup, hunger = animal.hunger;
                double calendar = cycle.TotalDays;
                yield return .5;
                float elapsed = Time.time - startTime;
                float realElapsed = Time.realtimeSinceStartup - realTime;
                Require(Mathf.Abs(elapsed / realElapsed - speed) < .2f, "Global simulation time did not scale.");
                Require(Math.Abs((cycle.TotalDays - calendar) * settings.secondsPerDay - elapsed) < .15,
                    "Calendar uses a separate multiplier or failed to follow simulation time.");
                Require(Mathf.Abs(hunger - animal.hunger - elapsed * 40f / 360f) < .025f, "Metabolism did not follow global speed.");
            }
            bool waited = false;
            controller.StartCoroutine(WaitForSimulationSecond(() => waited = true));
            yield return .15;
            Require(!waited, "Scaled wait completed too soon.");
            yield return .35;
            Require(waited, "Scaled wait failed to accelerate at 3x.");
            overlay.SetSimulationSpeed(1);
            yield return .1;
            Require(Time.timeScale == 1, "Reset failed.");
            overlay.SetSimulationSpeed(9);
            Require(controller.gameSpeed == 3, "Slider upper limit failed.");
            overlay.SetSimulationSpeed(-1);
            Require(controller.gameSpeed == 1, "Slider lower limit failed.");
            typeof(ResourceTestOverlay).GetField("pointerCaptured", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(overlay, true);
            Require(ResourceTestOverlay.BlocksPointer, "Dragging outside the overlay fails to block world input.");
            overlay.SetSimulationSpeed(3);
            yield return .1;
            overlay.enabled = false;
            Require(Time.timeScale == 1 && controller.gameSpeed == 1 && !ResourceTestOverlay.BlocksPointer, "Disabling tester leaked speed or pointer capture.");
            DayNightValidation.CheckClock();
        }
        static Vector3 Spot() => new Vector3(60 * slot++, 0, 0);
        static HabitatResource Resource(string path, Vector3 position)
        {
            var resource = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path), position, Quaternion.identity).GetComponent<HabitatResource>();
            resource.BindClock(cycle.Clock);
            return resource;
        }
        static animalStats Spawn(string name, int id, Vector3 position)
        {
            var root = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/" + name + ".prefab"), position, Quaternion.identity);
            var stats = root.GetComponent<animalStats>();
            stats.Initialize(controller); // The optional clock must resolve without a null reference.
            stats.setStats(id);
            root.transform.localScale = Vector3.one * stats.scale;
            root.GetComponent<Rigidbody>().constraints = RigidbodyConstraints.FreezeAll;
            if (root.TryGetComponent<WolfBehavior>(out var wolf)) wolf.canWander = false;
            if (root.TryGetComponent<DeerBehavior>(out var deer)) deer.canWander = false;
            return stats;
        }
        static IEnumerator<double> Checks()
        {
            Time.timeScale = 1;
            controller = new GameObject("Test controller").AddComponent<gameController>();
            controller.enabled = false;
            var host = new GameObject("Test calendar"); host.SetActive(false);
            cycle = host.AddComponent<DayNightCycle>();
            var settings = ScriptableObject.CreateInstance<DayNightSettings>(); settings.showClock = false;
            var serialized = new SerializedObject(cycle);
            serialized.FindProperty("settings").objectReferenceValue = settings;
            serialized.ApplyModifiedPropertiesWithoutUndo(); host.SetActive(true);
            DayNightValidation.CheckClock(); HabitatResourceValidation.CheckRecovery();
            var emptied = new List<HabitatResource>();
            foreach (string name in CorpseNames)
            {
                var corpse = Resource("Assets/Prefabs/Corpses/" + name + "Corpse.prefab", Spot());
                Require(corpse.GetComponent<BoxCollider>() != null && corpse.gameObject.layer == LayerMask.NameToLayer("Corpse"), "Corpse lacks usable collider/layer.");
                Require(corpse.Consume(25) == 25 && corpse.Amount == 75 && corpse.gameObject.activeSelf, "Partial meal removed corpse.");
                Require(corpse.Consume(100) == 75 && !corpse.gameObject.activeSelf, "Depleted corpse stayed active.");
                Require(corpse.Consume(100) == 0, "Second eater received spent food.");
                emptied.Add(corpse);
            }
            yield return .2;
            Require(emptied.All(c => c == null), "Consumed corpse was not destroyed.");
            var grass = Resource("Assets/Prefabs/Habitat/GrassPatch.prefab", Spot());
            var water = Resource("Assets/Prefabs/Habitat/WaterPool.prefab", Spot());
            grass.Consume(100); water.Consume(100);
            yield return .2;
            Require(grass != null && water != null && grass.IsDepleted && water.IsDepleted, "Regrowing resource destroyed.");
            cycle.Clock.Advance(1, 1); grass.Refresh(); water.Refresh();
            Require(!grass.IsDepleted && !water.IsDepleted, "Grass/water failed to regrow.");
            var position = Spot();
            var a = Spawn("Wolf", 5, position);
            var b = Spawn("Wolf", 6, position + Vector3.right * .2f);
            a.hunger = b.hunger = 60;
            var shared = Resource("Assets/Prefabs/Corpses/FemaleDeerCorpse.prefab", position);
            yield return 7;
            Require(shared == null, "Wolves did not detect, eat, and destroy corpse.");
            Require((a.hunger > 80) != (b.hunger > 80), "Shared corpse awarded zero or two meals.");
            var hungry = a.hunger < b.hunger ? a : b;
            var prey = Spawn("Deer_001", 1, hungry.transform.position + Vector3.right * .3f);
            yield return 4;
            Require(prey == null, "Wolf failed to hunt and replace deer after meal disappeared.");
            Object.Destroy(a.gameObject); Object.Destroy(b.gameObject);

            // Removing a target during the five-second coroutine must release the eater safely.
            var eaters = new List<animalStats>();
            var routines = new List<MonoBehaviour>();
            foreach (string name in new[] { "Wolf", "Deer_002" })
            foreach (string action in new[] { "Eat", "Drink" })
            {
                var animal = Spawn(name, name == "Wolf" ? 5 : 2, Spot());
                eaters.Add(animal);
                yield return .1; // Let Start initialize behavior fields before disabling automatic detection.
                MonoBehaviour behavior = name == "Wolf" ? (MonoBehaviour)animal.GetComponent<WolfBehavior>() : animal.GetComponent<DeerBehavior>();
                behavior.enabled = false;
                animal.hunger = animal.thirst = 60;
                var target = new GameObject("Temporary resource", typeof(BoxCollider));
                var resource = target.AddComponent<HabitatResource>(); resource.BindClock(cycle.Clock);
                behavior.GetType().GetField(action == "Eat" ? "isEating" : "isDrinking").SetValue(behavior, true);
                var routine = (IEnumerator)behavior.GetType().GetMethod(action, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(behavior, new object[] { target.GetComponent<Collider>() });
                behavior.StartCoroutine(routine);
                routines.Add(behavior);
                Object.Destroy(target);
            }
            yield return 6;
            foreach (var behavior in routines)
            {
                Require(!(bool)behavior.GetType().GetField("isEating").GetValue(behavior)
                    && !(bool)behavior.GetType().GetField("isDrinking").GetValue(behavior), "Missing target left animal stuck.");
            }
            Require(eaters.All(e => e.hunger < 61 && e.thirst < 61), "Missing resource awarded hunger/thirst.");
            var initialized = eaters[0]; int age = initialized.age;
            initialized.Initialize(controller, cycle); initialized.Initialize(controller, cycle);
            cycle.Clock.Advance(1, 1);
            Require(initialized.age == age + 1, "Clock binding lost or duplicated day event.");
            Require(initialized.matingTimer == 0, "Merged mating cooldown did not advance with the clock.");
            cycle.Clock.Advance(1, 1);
            Require(initialized.lookingForMate, "Merged mating cooldown did not enable mate seeking.");
            foreach (string scene in new[] { "Main Scene", "SampleScene" })
            {
                EditorSceneManager.LoadSceneInPlayMode("Assets/Scenes/" + scene + ".unity", new LoadSceneParameters(LoadSceneMode.Single));
                yield return 3;
                foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects())
                    foreach (var child in root.GetComponentsInChildren<Transform>(true))
                        Require(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(child.gameObject) == 0,
                            "Missing script in " + scene + ": " + child.name);
                if (scene == "Main Scene") Require(Object.FindAnyObjectByType<TitleFade>() != null, "Title screen script failed to load.");
                var tab = Object.FindAnyObjectByType<tabPage>();
                Require(tab != null, "Missing placement tab in " + scene);
                tab.screenOut = true;
                yield return .5;
                foreach (var button in Object.FindObjectsByType<panelButton>(FindObjectsInactive.Include, FindObjectsSortMode.None)) button.SelectCreature();
                tab.screenOut = false;
                var panel = Object.FindAnyObjectByType<statsPanel>();
                Require(panel != null, "Missing stats panel in " + scene);
                panel.ChangeName(); // No animal selected, including delayed input-field callbacks.
                yield return .5;
                Debug.Log("Scene smoke passed: " + scene);
            }
        }
    }
}
