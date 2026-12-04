using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;
using Object = UnityEngine.Object;

namespace DeerWolfSim.Editor
{
    public static class AnimalSceneSetup
    {
        [MenuItem("Tools/Deer Wolf Sim/Build Deer Animations and Sample Controls")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play before setup.");
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            foreach (string name in new[] { "Deer_001", "Deer_002" }) BuildDeer(name);
            ConfigureSample();
            AssetDatabase.SaveAssets();
            Validate();
        }

        private static void BuildDeer(string name)
        {
            string path = $"Assets/Prefabs/{name}.prefab";
            var instance = PrefabUtility.LoadPrefabContents(path);
            var originalBones = instance.GetComponentsInChildren<Transform>();
            var originalPositions = originalBones.Select(t => t.localPosition).ToArray();
            var originalRotations = originalBones.Select(t => t.localRotation).ToArray();
            var originalScales = originalBones.Select(t => t.localScale).ToArray();
            try
            {
                instance.transform.position = Vector3.zero;
                var animator = instance.GetComponentInChildren<Animator>();
                var existing = animator.runtimeAnimatorController.animationClips;
                var idle = existing.First(c => c.name.ToLowerInvariant().Contains("idle"));
                var walk = existing.First(c => c.name.ToLowerInvariant().Contains("walk"));
                var run = existing.First(c => c.name.ToLowerInvariant().Contains("run"));
                var eat = BuildClip(instance, animator, idle, name + "_Eat", false);
                var die = BuildClip(instance, animator, idle, name + "_Die", true);
                string controllerPath = $"Assets/Animations/{name}.controller";
                var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
                if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
                var machine = controller.layers[0].stateMachine;
                foreach (var transition in machine.anyStateTransitions) machine.RemoveAnyStateTransition(transition);
                foreach (var state in machine.states) machine.RemoveState(state.state);
                controller.parameters = Array.Empty<AnimatorControllerParameter>();
                controller.AddParameter("MoveState", AnimatorControllerParameterType.Int);
                controller.AddParameter("IsEating", AnimatorControllerParameterType.Bool);
                controller.AddParameter("IsDead", AnimatorControllerParameterType.Bool);
                var dying = machine.AddState("Dying", new Vector3(500, 240));
                dying.motion = die;
                var deathTransition = machine.AddAnyStateTransition(dying);
                ConfigureTransition(deathTransition, .12f);
                deathTransition.AddCondition(AnimatorConditionMode.If, 0, "IsDead");
                var eating = machine.AddState("Eating", new Vector3(250, 240));
                eating.motion = eat;
                var eatTransition = machine.AddAnyStateTransition(eating);
                ConfigureTransition(eatTransition, .35f);
                eatTransition.AddCondition(AnimatorConditionMode.IfNot, 0, "IsDead");
                eatTransition.AddCondition(AnimatorConditionMode.If, 0, "IsEating");
                var clips = new[] { idle, walk, run };
                var names = new[] { "Idle", "Walking", "Running" };
                for (int i = 0; i < clips.Length; i++)
                {
                    var state = machine.AddState(names[i], new Vector3(180 + i * 220, 50));
                    state.motion = clips[i];
                    if (i == 0) machine.defaultState = state;
                    var transition = machine.AddAnyStateTransition(state);
                    ConfigureTransition(transition, .2f);
                    transition.AddCondition(AnimatorConditionMode.IfNot, 0, "IsDead");
                    transition.AddCondition(AnimatorConditionMode.IfNot, 0, "IsEating");
                    transition.AddCondition(AnimatorConditionMode.Equals, i, "MoveState");
                }
                animator.runtimeAnimatorController = controller;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                for (int i = 0; i < originalBones.Length; i++)
                {
                    originalBones[i].localPosition = originalPositions[i];
                    originalBones[i].localRotation = originalRotations[i];
                    originalBones[i].localScale = originalScales[i];
                }
                PrefabUtility.SaveAsPrefabAsset(instance, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(instance); }
        }

        private static void ConfigureTransition(AnimatorStateTransition transition, float duration)
        {
            transition.hasExitTime = false;
            transition.hasFixedDuration = true;
            transition.duration = duration;
            transition.canTransitionToSelf = false;
        }

        private static AnimationClip BuildClip(GameObject instance, Animator animator, AnimationClip idle, string name, bool death)
        {
            string path = $"Assets/Animations/{name}.anim";
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (clip == null)
            {
                clip = new AnimationClip();
                AssetDatabase.CreateAsset(clip, path);
            }
            clip.ClearCurves();
            clip.name = name;
            clip.frameRate = 30;
            float[] times = death ? new[] { 0f, .3f, .65f, 1f, 1.4f, 1.75f, 2.2f }
                : new[] { 0f, .4f, .8f, 1.2f, 1.6f, 2f, 2.4f };
            var bones = animator.GetComponentsInChildren<Transform>().Where(t => t != animator.transform).ToArray();
            var positions = new Vector3[bones.Length, times.Length];
            var rotations = new Quaternion[bones.Length, times.Length];
            var scales = new Vector3[bones.Length];
            for (int frame = 0; frame < times.Length; frame++)
            {
                idle.SampleAnimation(animator.gameObject, 0);
                Transform Find(string bone) => bones.First(t => t.name == bone);
                if (death)
                {
                    float progress = Mathf.SmoothStep(0, 1, Mathf.Min(1, times[frame] / 1.75f));
                    // Fold the legs, then settle on the side. Only the skeleton moves.
                    foreach (var bone in bones.Where(t => t.name.StartsWith("front_thigh.")))
                        bone.localRotation *= Quaternion.Euler(-22 * progress, 0, 0);
                    foreach (var bone in bones.Where(t => t.name.StartsWith("thigh.")))
                        bone.localRotation *= Quaternion.Euler(28 * progress, 0, 0);
                    Find("spine.006").rotation = Quaternion.AngleAxis(25 * progress, Vector3.right) * Find("spine.006").rotation;
                    var root = Find("Root");
                    root.rotation = Quaternion.AngleAxis(88 * progress, Vector3.forward) * root.rotation;
                    // Ground the posed mesh rather than rotating the collider through the floor.
                    float minY = float.PositiveInfinity;
                    foreach (var renderer in instance.GetComponentsInChildren<SkinnedMeshRenderer>())
                    {
                        foreach (var vertex in PosedWorldVertices(renderer)) minY = Mathf.Min(minY, vertex.y);
                    }
                    if (!float.IsInfinity(minY)) root.position += Vector3.up * (instance.transform.position.y - minY + .015f);
                }
                else
                {
                    float bob = Mathf.Cos(times[frame] / 2.4f * Mathf.PI * 6);
                    var neck = Find("spine.006");
                    neck.rotation = Quaternion.AngleAxis(112 + 4 * bob, Vector3.right) * neck.rotation;
                    var upperNeck = Find("spine.007");
                    upperNeck.rotation = Quaternion.AngleAxis(18, Vector3.right) * upperNeck.rotation;
                    var head = Find("scull");
                    head.rotation = Quaternion.AngleAxis(16 - 3 * bob, Vector3.right) * head.rotation;
                }
                for (int b = 0; b < bones.Length; b++)
                {
                    positions[b, frame] = bones[b].localPosition;
                    rotations[b, frame] = bones[b].localRotation;
                    scales[b] = bones[b].localScale;
                }
            }
            string[] axes = { "x", "y", "z", "w" };
            for (int b = 0; b < bones.Length; b++)
            {
                string bonePath = AnimationUtility.CalculateTransformPath(bones[b], animator.transform);
                for (int axis = 0; axis < 4; axis++)
                {
                    var keys = new Keyframe[times.Length];
                    for (int f = 0; f < times.Length; f++) keys[f] = new Keyframe(times[f], rotations[b, f][axis]);
                    clip.SetCurve(bonePath, typeof(Transform), "localRotation." + axes[axis], new AnimationCurve(keys));
                    if (axis == 3) continue;
                    for (int f = 0; f < times.Length; f++) keys[f] = new Keyframe(times[f], positions[b, f][axis]);
                    clip.SetCurve(bonePath, typeof(Transform), "localPosition." + axes[axis], new AnimationCurve(keys));
                    clip.SetCurve(bonePath, typeof(Transform), "localScale." + axes[axis], AnimationCurve.Constant(0, times.Last(), scales[b][axis]));
                }
            }
            clip.EnsureQuaternionContinuity();
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = !death;
            settings.loopBlend = !death;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            EditorUtility.SetDirty(clip);
            return clip;
        }

        private static void ConfigureSample()
        {
            var sample = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
            var habitat = Object.FindAnyObjectByType<PlaneHabitatGenerator>();
            if (habitat == null) throw new InvalidOperationException("SampleScene needs its plane habitat.");
            if (Object.FindAnyObjectByType<gameController>() == null)
            {
                var test = EditorSceneManager.OpenScene("Assets/Scenes/TestScene.unity", OpenSceneMode.Additive);
                foreach (string rootName in new[] { "Canvas", "EventSystem", "Game Controller" })
                {
                    var root = test.GetRootGameObjects().Single(o => o.name == rootName);
                    SceneManager.MoveGameObjectToScene(root, sample);
                }
                EditorSceneManager.CloseScene(test, true);
            }
            SceneManager.SetActiveScene(sample);
            habitat.gameObject.layer = LayerMask.NameToLayer("Ground");
            var camera = Camera.main;
            var controls = camera.GetComponent<HabitatCamera>() ?? camera.gameObject.AddComponent<HabitatCamera>();
            controls.surface = habitat;
            camera.transform.position = habitat.transform.position + new Vector3(0, 36, -27);
            camera.transform.LookAt(habitat.transform.position);
            var canvas = Object.FindAnyObjectByType<Canvas>();
            if (canvas.transform.Find("Controls Hint") == null)
            {
                var hint = new GameObject("Controls Hint", typeof(RectTransform), typeof(TextMeshProUGUI));
                hint.transform.SetParent(canvas.transform, false);
                var rect = hint.GetComponent<RectTransform>();
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
                rect.anchoredPosition = new Vector2(24, -20);
                rect.sizeDelta = new Vector2(1050, 70);
                var text = hint.GetComponent<TextMeshProUGUI>();
                text.text = "Tab: animals    Click: place / select    Scroll: zoom    WASD: pan";
                text.fontSize = 24;
                text.color = Color.white;
                text.raycastTarget = false;
            }
            EditorSceneManager.SaveScene(sample);
        }

        public static void Validate()
        {
            foreach (string name in new[] { "Deer_001", "Deer_002" })
            {
                var instance = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Prefabs/{name}.prefab"));
                try
                {
                    var animator = instance.GetComponentInChildren<Animator>();
                    foreach (string action in new[] { "Eat", "Die" })
                    {
                        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>($"Assets/Animations/{name}_{action}.anim");
                        Require(clip != null && clip.length > 2, "Missing or empty deer clip.");
                        foreach (var binding in AnimationUtility.GetCurveBindings(clip))
                            Require(animator.transform.Find(binding.path) != null, $"Unbound curve: {name}: {binding.path}");
                        Require(AnimationUtility.GetAnimationClipSettings(clip).loopTime == (action == "Eat"), "Incorrect looping.");
                    }
                    Require(animator.runtimeAnimatorController.animationClips.Length == 5, "Expected five animation states.");
                }
                finally { Object.DestroyImmediate(instance); }
            }
            EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
            Require(Object.FindAnyObjectByType<gameController>() != null, "Sample controller missing.");
            Require(Object.FindAnyObjectByType<EventSystem>() != null, "Sample event system missing.");
            Require(Object.FindObjectsByType<panelButton>(FindObjectsInactive.Include).Length == 8, "Expected eight animal buttons.");
            var habitat = Object.FindAnyObjectByType<PlaneHabitatGenerator>();
            Require(habitat.gameObject.layer == LayerMask.NameToLayer("Ground"), "Habitat must accept placement raycasts.");
            Require(Camera.main.GetComponent<HabitatCamera>().surface == habitat, "Camera surface missing.");
            Debug.Log("Animal setup validation passed: both rigs, four clips, five states per deer, SampleScene UI, ground and camera.");
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }

        // Evaluate the imported bind poses directly so centimeter and meter rigs
        // use the same world-space grounding calculation during asset authoring.
        public static Vector3[] PosedWorldVertices(SkinnedMeshRenderer renderer)
        {
            var mesh = renderer.sharedMesh;
            var vertices = mesh.vertices;
            var weights = mesh.boneWeights;
            var matrices = renderer.bones.Select((bone, i) => bone.localToWorldMatrix * mesh.bindposes[i]).ToArray();
            for (int i = 0; i < vertices.Length; i++)
            {
                var v = vertices[i];
                var w = weights[i];
                vertices[i] = matrices[w.boneIndex0].MultiplyPoint3x4(v) * w.weight0
                    + matrices[w.boneIndex1].MultiplyPoint3x4(v) * w.weight1
                    + matrices[w.boneIndex2].MultiplyPoint3x4(v) * w.weight2
                    + matrices[w.boneIndex3].MultiplyPoint3x4(v) * w.weight3;
            }
            return vertices;
        }
    }
}
