using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DeerWolfSim.Editor
{
    // Run in a separate Unity batch process; these checks never save scene changes.
    public static class MergeValidation
    {
        private const string Pending = "DeerWolfSim.MergeValidation";
        private static IEnumerator<double> checks;
        private static double next;
        private static double deadline;
        private static string runtimeError;

        public static void RunSample() => Begin("SampleScene");
        public static void RunTest() => Begin("TestScene");
        public static void RunMain() => Begin("Main Scene");

        private static void Begin(string scene)
        {
            AnimalSceneSetup.Validate();
            EditorSceneManager.OpenScene($"Assets/Scenes/{scene}.unity");
            var panel = Object.FindAnyObjectByType<statsPanel>(FindObjectsInactive.Include);
            var serialized = new SerializedObject(panel);
            Require(serialized.FindProperty("childrenText").objectReferenceValue != null,
                scene + " children label is unassigned.");
            SessionState.SetString(Pending, scene);
            EditorApplication.isPlaying = true;
        }

        [InitializeOnLoadMethod]
        private static void Resume()
        {
            if (string.IsNullOrEmpty(SessionState.GetString(Pending, ""))) return;
            runtimeError = null;
            checks = Checks();
            next = EditorApplication.timeSinceStartup + 3;
            deadline = next + 120;
            Application.logMessageReceived += Capture;
            EditorApplication.update += Tick;
        }

        private static void Capture(string message, string trace, LogType type)
        {
            // Unity 6000.6 can throw in its editor search index on entering Play in batch mode.
            // Exclude only that editor stack; game exceptions still fail the run.
            if (type == LogType.Exception && trace.Contains("UnityEditor.Search.SearchDatabase"))
            {
                Debug.LogWarning("Validation: ignored Unity editor search-index exception (not a game script).");
                return;
            }
            if (type == LogType.Exception || type == LogType.Assert || type == LogType.Error)
                runtimeError = message;
        }

        private static void Tick()
        {
            try
            {
                Require(EditorApplication.timeSinceStartup < deadline, "Merge checks timed out.");
                if (!EditorApplication.isPlaying || EditorApplication.timeSinceStartup < next) return;
                Require(runtimeError == null, runtimeError);
                if (checks.MoveNext()) next = EditorApplication.timeSinceStartup + checks.Current;
                else
                {
                    Debug.Log("Merge validation passed: " + SessionState.GetString(Pending, "")
                        + ": stats UI, game speed, deer/wolf reproduction, family links, male/female/wolf growth, habitat inheritance, death during mating.");
                    Finish(0);
                }
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                Finish(1);
            }
        }

        private static IEnumerator<double> Checks()
        {
            Application.targetFrameRate = 60;
            Application.SetStackTraceLogType(LogType.Log, StackTraceLogType.None);
            var controller = Object.FindAnyObjectByType<gameController>();
            var habitat = Object.FindAnyObjectByType<PlaneHabitatGenerator>();
            var panel = Object.FindAnyObjectByType<statsPanel>(FindObjectsInactive.Include);
            var tab = Object.FindAnyObjectByType<tabPage>();
            Require(controller != null && panel != null && tab != null, "Scene UI missing.");
            Require(Mathf.Approximately(Time.timeScale, 1), "Initial game speed is incorrect.");
            controller.gameSpeed = 4;
            yield return .2;
            Require(Mathf.Approximately(Time.timeScale, 4), "Game speed does not update timeScale.");
            tab.screenOut = false;
            var female = Spawn("Deer_002", 2, new Vector3(-50, 0, 0), controller, habitat);
            var male = Spawn("Deer_001", 1, new Vector3(-49, 0, 0), controller, habitat);
            var sheWolf = Spawn("Wolf", 6, new Vector3(50, 0, 0), controller, habitat);
            var heWolf = Spawn("Wolf", 5, new Vector3(51, 0, 0), controller, habitat);
            yield return .5;

            controller.selectedCreature = female.gameObject;
            controller.selectedStats = female;
            panel.firstOut = false;
            panel.UpdateStatPanel(female);
            Require(new SerializedObject(panel).FindProperty("childrenText").objectReferenceValue != null,
                "Runtime children label missing.");

            foreach (var animal in new[] { female, male, sheWolf, heWolf }) animal.lookingForMate = true;
            yield return 2.5;
            Require(female.children.Count == 1 && male.children.Count == 1, "Deer mating did not create exactly one child.");
            Require(sheWolf.children.Count == 1 && heWolf.children.Count == 1, "Wolf mating did not create exactly one child.");
            foreach (var animal in new[] { female, male, sheWolf, heWolf }) animal.lookingForMate = false;
            var baby = female.children[0];
            var pup = sheWolf.children[0];
            Require(!baby.GetComponent<DeerBehavior>().isMating && !pup.GetComponent<WolfBehavior>().isMating,
                "Newborn inherited the parent's active mating state.");
            Require(baby.children.Count == 0 && pup.children.Count == 0 && baby.currentMate == null && pup.currentMate == null,
                "Newborn inherited the parent's family/mate state.");
            Require(baby.parents.Contains(female) && baby.parents.Contains(male), "Deer parent links missing.");
            Require(pup.parents.Contains(sheWolf) && pup.parents.Contains(heWolf), "Wolf parent links missing.");
            CheckBounds(baby, habitat, .66f);
            CheckBounds(pup, habitat, .35f);
            panel.firstOut = false;
            panel.UpdateStatPanel(female);

            // Exercise automatic replacement, not just the GrowUp method in isolation.
            baby.gender = 0;
            baby.hunger = 42;
            baby.thirst = 37;
            baby.age = 5;
            controller.selectedCreature = baby.gameObject;
            controller.selectedStats = baby;
            yield return .5;
            var adult = female.children[0];
            Require(baby == null && adult != null, "Male deer was not replaced during growth.");
            Require(adult.isMature && Mathf.Approximately(adult.scale, 1), "Adult deer maturity/scale incorrect.");
            Require(Mathf.Approximately(adult.hunger, 42) && Mathf.Approximately(adult.thirst, 37), "Growth lost needs values.");
            Require(male.children[0] == adult && adult.parents.Contains(male), "Growth broke family links.");
            Require(controller.selectedCreature == adult.gameObject && controller.selectedStats == adult,
                "Selected animal was lost during growth.");
            CheckBounds(adult, habitat, 1.1f);
            yield return .5;
            Require(female.children[0] == adult, "Adult deer repeatedly replaced itself.");

            var doe = Spawn("Deer_002", 3, new Vector3(-40, 0, 0), controller, habitat);
            doe.gender = 1;
            doe.age = 5;
            pup.age = 5;
            yield return .5;
            Require(Mathf.Approximately(doe.transform.localScale.x, 1), "Female deer failed to grow.");
            Require(Mathf.Approximately(pup.transform.localScale.x, .5f), "Wolf failed to grow.");
            CheckBounds(doe, habitat, 1.1f);
            CheckBounds(pup, habitat, .55f);

            // A death must cancel both partners' reproduction, including its delayed callback.
            var doomed = Spawn("Deer_001", 1, new Vector3(-19, 0, 0), controller, habitat);
            var survivor = Spawn("Deer_002", 2, new Vector3(-20, 0, 0), controller, habitat);
            yield return .5;
            doomed.lookingForMate = survivor.lookingForMate = true;
            yield return .25;
            Require(survivor.GetComponent<DeerBehavior>().isMating, "Death test pair did not start mating.");
            doomed.GetComponent<DeerBehavior>().Die();
            yield return 1.75;
            Require(survivor.children.Count == 0, "A child was born after a parent's death.");
            Require(survivor.currentMate == null && !survivor.GetComponent<DeerBehavior>().isMating,
                "Surviving mate remained stuck in mating.");
            Require(doomed.GetComponentInChildren<Animator>().GetCurrentAnimatorStateInfo(0).IsName("Dying"),
                "Death animation lost during integration.");

            if (habitat != null)
            {
                foreach (var animal in new[] { adult, doe, pup })
                    animal.transform.position = habitat.transform.position + Vector3.right * 500;
                yield return .25;
                foreach (var animal in new[] { adult, doe, pup })
                    Require((animal.transform.position - habitat.ClampToSurface(animal.transform.position,
                        animal.GetComponent<HabitatAnimalBounds>().radius)).sqrMagnitude < .001f,
                        $"Grown animal escaped habitat: {animal.nameTag}, transform {animal.transform.position}, body {animal.GetComponent<Rigidbody>().position}, expected {habitat.ClampToSurface(animal.transform.position, animal.GetComponent<HabitatAnimalBounds>().radius)}.");
                if (SessionState.GetString(Pending, "") == "SampleScene")
                    Require(Camera.main.GetComponent<HabitatCamera>().surface == habitat, "Camera lost its habitat.");
            }
            controller.gameSpeed = 1;
        }

        private static animalStats Spawn(string name, int id, Vector3 offset, gameController controller, PlaneHabitatGenerator habitat)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Prefabs/{name}.prefab");
            var instance = Object.Instantiate(prefab, (habitat != null ? habitat.transform.position : Vector3.zero) + offset, Quaternion.identity);
            var stats = instance.GetComponent<animalStats>();
            stats.Initialize(controller);
            stats.setStats(id);
            instance.transform.localScale = Vector3.one * stats.scale;
            // Keep the pair together so this tests mating rather than random navigation.
            instance.GetComponent<Rigidbody>().constraints = RigidbodyConstraints.FreezeAll;
            if (instance.TryGetComponent<DeerBehavior>(out var deer)) deer.canWander = false;
            if (instance.TryGetComponent<WolfBehavior>(out var wolf)) wolf.canWander = false;
            if (habitat != null)
            {
                var bounds = instance.AddComponent<HabitatAnimalBounds>();
                bounds.surface = habitat;
                bounds.RefreshRadius();
            }
            return stats;
        }

        private static void CheckBounds(animalStats animal, PlaneHabitatGenerator habitat, float radius)
        {
            var bounds = animal.GetComponent<HabitatAnimalBounds>();
            if (habitat == null) Require(bounds == null, "Legacy scene unexpectedly requires a habitat.");
            else Require(bounds != null && bounds.surface == habitat && Mathf.Abs(bounds.radius - radius) < .001f,
                "Birth/growth lost habitat or size-aware bounds.");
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
