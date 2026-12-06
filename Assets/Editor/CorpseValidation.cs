using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;
using TMPro;
using UnityEngine.UI;
using System.Reflection;

namespace DeerWolfSim.Editor
{
    // Batch entry point: -executeMethod DeerWolfSim.Editor.CorpseValidation.Run
    public static class CorpseValidation
    {
        private const string Pending = "DeerWolfSim.CorpseValidation";
        private static int stage;
        private static double next, deadline;
        private static string failure;
        private static gameController controller;
        private static animalStats parent, child;
        private static statsPanel panel;
        private static TMP_Text familyLabel;
        private static readonly List<animalStats> victims = new List<animalStats>();
        private static readonly List<Transform> holders = new List<Transform>();
        private static readonly List<Vector3> positions = new List<Vector3>();
        private static readonly List<Quaternion> rotations = new List<Quaternion>();
        private static readonly List<Vector3> scales = new List<Vector3>();

        public static void Run()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SessionState.SetBool(Pending, true);
            EditorApplication.isPlaying = true;
        }

        [InitializeOnLoadMethod]
        private static void Resume()
        {
            if (!SessionState.GetBool(Pending, false)) return;
            stage = 0;
            next = EditorApplication.timeSinceStartup + 2;
            deadline = next + 45;
            failure = null;
            Application.logMessageReceived += Capture;
            EditorApplication.update += Tick;
        }

        private static void Capture(string message, string trace, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
                failure = message + "\n" + trace;
        }

        private static void Tick()
        {
            if (!EditorApplication.isPlaying || EditorApplication.timeSinceStartup < next) return;
            try
            {
                Require(failure == null, failure);
                Require(EditorApplication.timeSinceStartup < deadline, "Death test timed out.");
                if (stage == 0)
                {
                    controller = new GameObject("Controller").AddComponent<gameController>();
                    controller.enabled = false;
                    parent = new GameObject("Surviving parent").AddComponent<animalStats>();
                    child = new GameObject("Surviving child").AddComponent<animalStats>();
                    parent.enabled = child.enabled = false;
                    string[] names = { "Deer_001", "Deer_002", "Wolf", "Wolf", "Deer_002", "Wolf" };
                    int[] ids = { 1, 2, 5, 6, 3, 7 };
                    for (int i = 0; i < names.Length; i++)
                    {
                        var holder = new GameObject("Case " + i).transform;
                        holder.position = new Vector3(i * 50, 2, 0);
                        holder.rotation = Quaternion.Euler(0, 31, 0);
                        holder.localScale = new Vector3(1.2f, 1.1f, .9f);
                        holders.Add(holder);
                        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/" + names[i] + ".prefab");
                        var animal = Object.Instantiate(prefab, holder);
                        animal.transform.localPosition = new Vector3(1, 0, 2);
                        animal.transform.localRotation = Quaternion.Euler(0, 47, 0);
                        var stats = animal.GetComponent<animalStats>();
                        stats.Initialize(controller);
                        stats.setStats(ids[i]);
                        if (i >= 4) stats.gender = 1;
                        animal.transform.localScale = Vector3.one * stats.scale;
                        animal.GetComponent<Rigidbody>().constraints = RigidbodyConstraints.FreezeAll;
                        stats.parents.Add(parent);
                        stats.parents.Add(null);
                        stats.children.Add(child);
                        stats.children.Add(null);
                        parent.children.Add(stats);
                        child.parents.Add(stats);
                        victims.Add(stats);
                    }
                    panel = new GameObject("Test stats panel", typeof(RectTransform)).AddComponent<statsPanel>();
                    panel.enabled = false;
                    panel.firstOut = true;
                    foreach (string field in new[] { "parentText", "childrenText", "ageText", "healthText", "hungerText", "thirstText" })
                    {
                        var label = new GameObject(field, typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
                        typeof(statsPanel).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(panel, label);
                        if (field == "childrenText") familyLabel = label;
                    }
                    foreach (string field in new[] { "HealthBar", "HungerBar", "ThirstBar" })
                        typeof(statsPanel).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(panel,
                            new GameObject(field, typeof(RectTransform)).AddComponent<Image>());
                    parent.children.Add(null);
                    panel.UpdateStatPanel(parent);
                    Require(familyLabel.text.Contains(victims[0].nameTag), "Living child missing from menu.");
                    // Cover surviving mate references for both deer and wolves.
                    victims[0].currentMate = parent;
                    parent.currentMate = victims[0];
                    victims[2].currentMate = child;
                    child.currentMate = victims[2];
                    next = EditorApplication.timeSinceStartup + .5;
                }
                else if (stage == 1)
                {
                    controller.selectedCreature = victims[0].gameObject;
                    controller.selectedStats = victims[0];
                    controller.creatureSelected = true;
                    foreach (var stats in victims)
                    {
                        positions.Add(stats.transform.position);
                        rotations.Add(stats.transform.rotation);
                        scales.Add(stats.transform.lossyScale);
                        stats.Die();
                        stats.Die(); // Duplicate requests must still produce only one corpse.
                    }
                    next = EditorApplication.timeSinceStartup + .5;
                }
                else if (stage == 2)
                {
                    foreach (var stats in victims.Where(v => v != null && v.species == "Wolf"))
                    {
                        var animator = stats.GetComponent<Animator>();
                        var state = animator.GetCurrentAnimatorStateInfo(0);
                        Require(state.IsName("Dying") && state.normalizedTime > 0 && state.normalizedTime < 1,
                            "Wolf must play its death animation before replacement.");
                        Require(stats.GetComponent<Rigidbody>().isKinematic, "Dying wolf must stop moving.");
                        var clip = animator.GetCurrentAnimatorClipInfo(0)[0].clip;
                        var configuredDelay = new SerializedObject(stats).FindProperty("corpseDelay").floatValue;
                        Require(!clip.isLooping && configuredDelay >= clip.length + .1f, "Wolf corpse appears before its death animation finishes.");
                        Debug.Log("Wolf death clip length: " + clip.length);
                        // Movement requests must not interrupt or restart the death state.
                        animator.SetInteger("MoveState", 2);
                    }
                    Require(victims.Count(v => v != null && v.species == "Wolf") == 3, "Wolf replaced before animation.");
                    next = EditorApplication.timeSinceStartup + 1.4;
                }
                else if (stage == 3)
                {
                    foreach (var stats in victims.Where(v => v != null && v.species == "Wolf"))
                    {
                        var state = stats.GetComponent<Animator>().GetCurrentAnimatorStateInfo(0);
                        Require(state.IsName("Dying") && state.normalizedTime >= 1, "Wolf did not finish and hold its death animation.");
                    }
                    next = EditorApplication.timeSinceStartup + 2;
                }
                else
                {
                    Require(victims.All(v => v == null), "A dead animal was not destroyed.");
                    Require(parent.children.Count == 0 && child.parents.Count == 0, "Dead family references remain.");
                    Require(parent.currentMate == null && child.currentMate == null, "Surviving mate reference was not cleared.");
                    panel.UpdateStatPanel(parent);
                    Require(!familyLabel.text.Contains("Deer #") && !familyLabel.text.Contains("Wolf #"), "Open family menu did not remove dead relatives.");
                    Require(controller.selectedCreature == null && controller.selectedStats == null && !controller.creatureSelected,
                        "Dead animal selection was not cleared.");
                    string[] expected = { "MaleDeer", "FemaleDeer", "MaleWolf", "FemaleWolf", "FemaleDeer", "FemaleWolf" };
                    for (int i = 0; i < holders.Count; i++)
                    {
                        Require(holders[i].childCount == 1, "Expected exactly one corpse per animal.");
                        var corpse = holders[i].GetChild(0);
                        Require(corpse.name.StartsWith(expected[i] + "Corpse"), "Wrong sex/species corpse.");
                        Require(Vector3.Distance(corpse.position, positions[i]) < .001f, "Position changed.");
                        Require(Quaternion.Angle(corpse.rotation, rotations[i]) < .01f, "Rotation changed.");
                        Require(Vector3.Distance(corpse.lossyScale, scales[i]) < .001f, "World scale changed.");
                        Require(corpse.GetComponent<animalStats>() == null && corpse.GetComponent<DeerBehavior>() == null && corpse.GetComponent<WolfBehavior>() == null,
                            "Corpse has live animal components.");
                        var resource = corpse.GetComponent<HabitatResource>();
                        Require(resource != null && !resource.CanRegrow && resource.Kind == HabitatResource.ResourceKind.Meat, "Invalid corpse resource.");
                        var clock = new SimulationClock();
                        resource.BindClock(clock);
                        Require(resource.Consume(25) == 25 && resource.Amount == 75, "Partial consumption failed.");
                        resource.Consume(100);
                        clock.Advance(100, 1);
                        resource.Refresh();
                        Require(resource.IsDepleted && corpse.GetComponentsInChildren<Renderer>().All(r => !r.enabled), "Corpse regrew or stayed visible.");
                    }
                    Debug.Log("CORPSE VALIDATION PASSED: wolf death animation playback, six replacements, transforms, family cleanup, open stats menu, mates, selection, one-shot spawning, and permanent depletion.");
                    Finish(0);
                    return;
                }
                stage++;
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                Finish(1);
            }
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }

        private static void Finish(int code)
        {
            SessionState.EraseBool(Pending);
            EditorApplication.update -= Tick;
            Application.logMessageReceived -= Capture;
            EditorApplication.Exit(code);
        }
    }
}
